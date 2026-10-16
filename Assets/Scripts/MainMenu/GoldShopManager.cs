using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Gold satın alma paneli. Market'teki "Buy Gold" butonu Open()'ı çağırır → panel açılır, /gold-packages'tan
    // 3 paket gelir, tıklayınca Paddle checkout açılır. Ödeme bitince PaddleBridge event'i → gold bakiyesi tazelenir.
    public class GoldShopManager : MonoBehaviour
    {
        [Serializable]
        public class PackageSlot
        {
            public Button          button;
            public TextMeshProUGUI goldText;    // "500"
            public TextMeshProUGUI priceText;   // "$2.99"
        }

        [Header("Panel")]
        public GameObject      panel;          // gold shop paneli (başta KAPALI); boşsa bu GameObject kullanılır
        public Button          closeButton;
        public TextMeshProUGUI statusText;     // opsiyonel (durum/hata)
        public GameObject      cardItemsPanel; // Buy Gold açılınca GİZLE, close'da geri GÖSTER (market kart paneli) — opsiyonel

        [Tooltip("Steam build'de giriş yoksa 'önce Steam login' mesajının gösterileceği text (opsiyonel — boşsa Market'in errorText'i kullanılır).")]
        public TextMeshProUGUI steamRequiredText;

        [Header("Sonuç mesajı (opsiyonel — başarı VEYA iptal/hata popup)")]
        public GameObject      successPanel;        // sonuç popup'ı (başarı/başarısız aynı panel) — başta KAPALI
        public TextMeshProUGUI successText;
        public Button          successCloseButton;  // popup'ı kapat + gold'u tazele
        public TextMeshProUGUI goldText;            // güncellenecek gold text (PlayerInfoBar'daki) — Inspector'da bağla
        [Tooltip("Satın alma başarılı olup success paneli açılınca çalınacak altın sesi. Inspector'dan bağla.")]
        public AudioClip       goldSuccessSound;    // success panel açılınca çalar (SFX kanalı)

        [Header("Package slots — 4 (sırayla 500/1000/2500/5000)")]
        public PackageSlot[] slots;

        bool _wired;
        int  _pendingGold;   // tıklanan paketin gold'u → başarı mesajında "+X Gold" göster
        string Token  => PlayerSession.Instance?.Token;
        string UserId => PlayerSession.Instance?.UserId;

        void OnEnable()
        {
            if (!_wired) { WireButton(closeButton, Close); WireButton(successCloseButton, CloseSuccess); _wired = true; }
            PaddleBridge.OnCheckoutCompleted += OnPurchased;
            PaddleBridge.OnCheckoutFailed    += OnFailed;
            LoadPackages();
        }
        void OnDisable()
        {
            PaddleBridge.OnCheckoutCompleted -= OnPurchased;
            PaddleBridge.OnCheckoutFailed    -= OnFailed;
        }

        // Market'teki "Buy Gold" butonunun onClick'ine bağla (Inspector).
        public void Open()
        {
            // Steam desktop build'de (SteamMode) Steam ile giriş YOKSA panel açma, "önce Steam login" mesajı göster.
            // Steam microtxn steam_id ister → guest/email hesabı satın alamaz. WebGL/Paddle bundan etkilenmez.
            if (SteamMode && !(PlayerSession.Instance != null && PlayerSession.Instance.SteamAuthed))
            {
                ShowGateMessage("Please sign in with Steam to buy gold.");
                return;
            }

            if (cardItemsPanel) cardItemsPanel.SetActive(false);   // market kart panelini gizle
            if (panel) panel.SetActive(true); else gameObject.SetActive(true);
        }

        // Buy Gold gate mesajı: önce serialized steamRequiredText, yoksa Market'in errorText'i (o sayfadaki mevcut hata alanı).
        void ShowGateMessage(string msg)
        {
            if (steamRequiredText != null) { steamRequiredText.text = msg; return; }
            var mkt = FindFirstObjectByType<MarketManager>();
            if (mkt != null && mkt.errorText != null) mkt.errorText.text = msg;
        }
        public void Close()
        {
            if (panel) panel.SetActive(false); else gameObject.SetActive(false);
            if (cardItemsPanel) cardItemsPanel.SetActive(true);    // market kart panelini geri göster
        }

        // Ödeme yolu build'e göre: Steam desktop → Steam MicroTxn; Android → Google Play Billing; iOS → Apple App Store;
        // aksi (WebGL) → Paddle. Dördü de platform-özel + birbirinden bağımsız → ayrım temiz, birbirini bozmaz.
        bool SteamMode => SteamAuthManager.Instance != null && SteamAuthManager.Instance.IsAvailable;
        bool PlayMode  => PlayBillingManager.Instance != null && PlayBillingManager.Instance.IsAvailable;
        bool AppleMode => AppStoreBillingManager.Instance != null && AppStoreBillingManager.Instance.IsAvailable;

        void LoadPackages()
        {
            SetStatus("");
            var token = Token;
            if (string.IsNullOrEmpty(token)) { SetStatus("Log in to buy gold."); return; }

            if      (SteamMode) LoadSteamPackages(token);
            else if (PlayMode)  LoadPlayPackages(token);
            else if (AppleMode) LoadApplePackages(token);
#if UNITY_IOS
            // iOS: Apple IAP yoksa HİÇBİR ŞEY yapma — Paddle (dış web ödemesi) App Store 3.1.1 ihlali. Sessizce çalışma.
            else { /* no-op: ne Paddle ne log */ }
#else
            else                LoadPaddlePackages(token);
#endif
        }

        void LoadPaddlePackages(string token)
        {
            ApiClient.Instance.GetGoldPackages(token, pkgs =>
            {
                if (slots == null) return;
                for (int i = 0; i < slots.Length; i++)
                {
                    var s = slots[i];
                    if (s == null || s.button == null) continue;
                    if (i < pkgs.Count)
                    {
                        var p = pkgs[i];
                        s.button.gameObject.SetActive(true);
                        if (s.goldText)  s.goldText.text  = p.gold.ToString();
                        if (s.priceText) s.priceText.text = "$" + p.usd;
                        var pid = p.priceId;   // closure için kopya
                        var g   = p.gold;
                        s.button.onClick.RemoveAllListeners();
                        s.button.onClick.AddListener(() => Buy(pid, g));
                    }
                    else s.button.gameObject.SetActive(false);
                }
            }, err => SetStatus("Failed to load: " + err));
        }

        void LoadSteamPackages(string token)
        {
            ApiClient.Instance.GetSteamGoldPackages(token, pkgs =>
            {
                if (slots == null) return;
                for (int i = 0; i < slots.Length; i++)
                {
                    var s = slots[i];
                    if (s == null || s.button == null) continue;
                    if (i < pkgs.Count)
                    {
                        var p = pkgs[i];
                        s.button.gameObject.SetActive(true);
                        if (s.goldText)  s.goldText.text  = p.gold.ToString();
                        if (s.priceText) s.priceText.text = "$" + p.usd;
                        var itemId = p.itemId;   // closure için kopya
                        var g      = p.gold;
                        s.button.onClick.RemoveAllListeners();
                        s.button.onClick.AddListener(() => BuySteam(itemId, g));
                    }
                    else s.button.gameObject.SetActive(false);
                }
            }, err => SetStatus("Failed to load: " + err));
        }

        void LoadPlayPackages(string token)
        {
            ApiClient.Instance.GetPlayGoldPackages(token, pkgs =>
            {
                if (slots == null) return;
                for (int i = 0; i < slots.Length; i++)
                {
                    var s = slots[i];
                    if (s == null || s.button == null) continue;
                    if (i < pkgs.Count)
                    {
                        var p = pkgs[i];
                        s.button.gameObject.SetActive(true);
                        if (s.goldText)  s.goldText.text  = p.gold.ToString();
                        // Store'un yerelleştirilmiş fiyatı varsa onu göster (doğru para birimi), yoksa server usd'ye düş.
                        var localized = PlayBillingManager.Instance?.GetLocalizedPrice(p.productId);
                        if (s.priceText) s.priceText.text = !string.IsNullOrEmpty(localized) ? localized : "$" + p.usd;
                        var pid = p.productId;   // closure için kopya
                        var g   = p.gold;
                        s.button.onClick.RemoveAllListeners();
                        s.button.onClick.AddListener(() => BuyPlay(pid, g));
                    }
                    else s.button.gameObject.SetActive(false);
                }
            }, err => SetStatus("Failed to load: " + err));
        }

        void LoadApplePackages(string token)
        {
            ApiClient.Instance.GetAppleGoldPackages(token, pkgs =>
            {
                if (slots == null) return;
                for (int i = 0; i < slots.Length; i++)
                {
                    var s = slots[i];
                    if (s == null || s.button == null) continue;
                    if (i < pkgs.Count)
                    {
                        var p = pkgs[i];
                        s.button.gameObject.SetActive(true);
                        if (s.goldText)  s.goldText.text  = p.gold.ToString();
                        // Store'un yerelleştirilmiş fiyatı varsa onu göster (doğru para birimi), yoksa server usd'ye düş.
                        var localized = AppStoreBillingManager.Instance?.GetLocalizedPrice(p.productId);
                        if (s.priceText) s.priceText.text = !string.IsNullOrEmpty(localized) ? localized : "$" + p.usd;
                        var pid = p.productId;   // closure için kopya
                        var g   = p.gold;
                        s.button.onClick.RemoveAllListeners();
                        s.button.onClick.AddListener(() => BuyApple(pid, g));
                    }
                    else s.button.gameObject.SetActive(false);
                }
            }, err => SetStatus("Failed to load: " + err));
        }

        // Apple App Store satın alma: App Store UI'de öder → server doğrular → gold. onGranted yeni bakiyeyi verir.
        void BuyApple(string productId, int gold)
        {
            UISoundManager.Instance?.PlayClick();
            if (AppStoreBillingManager.Instance == null || !AppStoreBillingManager.Instance.IsAvailable)
            { SetStatus("Purchases are not available."); return; }

            _pendingGold = gold;
            SetStatus("Confirm the purchase…");
            AppStoreBillingManager.Instance.Buy(productId,
                onGranted: resources =>
                {
                    ShowSuccess(gold);
                    if (goldText) goldText.text = resources.ToString();   // sunucudan gelen kesin bakiye
                    RefreshGold();
                },
                onError: err => OnFailed(err != null && err.ToLower().Contains("cancel") ? "cancelled" : "error"));
        }

        // Google Play satın alma: Play Billing → kullanıcı Google UI'de öder → server doğrular → gold. onGranted yeni bakiyeyi verir.
        void BuyPlay(string productId, int gold)
        {
            UISoundManager.Instance?.PlayClick();
            if (PlayBillingManager.Instance == null || !PlayBillingManager.Instance.IsAvailable)
            { SetStatus("Purchases are not available."); return; }

            _pendingGold = gold;
            SetStatus("Confirm the purchase…");
            PlayBillingManager.Instance.Buy(productId,
                onGranted: resources =>
                {
                    ShowSuccess(gold);
                    if (goldText) goldText.text = resources.ToString();   // sunucudan gelen kesin bakiye
                    RefreshGold();
                },
                onError: err => OnFailed(err != null && err.ToLower().Contains("cancel") ? "cancelled" : "error"));
        }

        // Steam satın alma: server init → Steam overlay onayı → finalize → gold. onGranted yeni bakiyeyi verir.
        void BuySteam(int itemId, int gold)
        {
            UISoundManager.Instance?.PlayClick();
            if (SteamAuthManager.Instance == null || !SteamAuthManager.Instance.IsAvailable)
            { SetStatus("Steam is not available."); return; }

            _pendingGold = gold;
            SetStatus("Confirm the purchase in Steam…");
            SteamAuthManager.Instance.BuyGold(itemId,
                onGranted: resources =>
                {
                    ShowSuccess(gold);
                    if (goldText) goldText.text = resources.ToString();   // sunucudan gelen kesin bakiye
                    RefreshGold();
                },
                onError: err => OnFailed(err != null && err.ToLower().Contains("cancel") ? "cancelled" : "error"));
        }

        void Buy(string priceId, int gold)
        {
            UISoundManager.Instance?.PlayClick();
            var uid = UserId;
            if (string.IsNullOrEmpty(uid)) { SetStatus("Log in first."); return; }
            _pendingGold = gold;
            SetStatus("Opening checkout…");
            PaddleBridge.Instance?.OpenCheckout(priceId, uid);
        }

        // checkout.completed → ödeme başarılı. HEMEN net mesaj göster (gold refresh'i bekleme), sonra bakiyeyi tazele.
        void OnPurchased()
        {
            ShowSuccess(_pendingGold);
            StopAllCoroutines();
            StartCoroutine(RefreshGoldRepeated());
        }

        // Belirgin başarı geri bildirimi — panel varsa popup, yoksa statusText. +X Gold gösterir.
        void ShowSuccess(int gold)
        {
            string msg = gold > 0 ? $"Purchase successful!\n+{gold} Gold added." : "Purchase successful!";
            if (successPanel != null)
            {
                successPanel.SetActive(true);
                if (successText) successText.text = msg;
            }
            SetStatus(msg);
            // Success paneli açılınca altın sesi (generic click yerine — asıl geri bildirim bu). Clip null ise sessiz.
            UISoundManager.Instance?.PlayClip(goldSuccessSound);
        }

        // checkout.closed (iptal) / checkout.error → aynı panelde "gerçekleşmedi" mesajı. Gold verilmez, refresh yok.
        void OnFailed(string reason)
        {
            StopAllCoroutines();
            string msg = reason == "error"
                ? "Purchase not completed.\nAn error occurred."
                : "Purchase not completed.";   // cancelled
            if (successPanel != null) { successPanel.SetActive(true); if (successText) successText.text = msg; }
            SetStatus(msg);
        }

        // Gold webhook'la async eklenir → bakiyeyi birkaç kez tazele. Popup auto-kapanmaz; kullanıcı close ile kapatır.
        IEnumerator RefreshGoldRepeated()
        {
            for (int i = 0; i < 3; i++)   // 0s / 2s / 4s
            {
                RefreshGold();
                yield return new WaitForSeconds(2f);
            }
        }

        // Success popup'ının close butonu → popup'ı kapat + gold'u tazele.
        public void CloseSuccess()
        {
            if (successPanel != null) successPanel.SetActive(false);
            RefreshGold();
        }

        // Bağlı goldText'i (GetMe) + PlayerInfoBar + market'i güncel gold ile tazele.
        void RefreshGold()
        {
            var token = Token;
            if (!string.IsNullOrEmpty(token) && goldText != null)
                ApiClient.Instance?.GetMe(token, resp => { if (resp?.user != null && goldText) goldText.text = resp.user.resources.ToString(); });
            FindFirstObjectByType<PlayerInfoBar>()?.Refresh();
            var mkt = FindFirstObjectByType<MarketManager>();
            if (mkt != null) mkt.LoadMarket();
        }

        void SetStatus(string m) { if (statusText) statusText.text = m; }

        static void WireButton(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b == null) return;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => UISoundManager.Instance?.PlayClick());
            b.onClick.AddListener(action);
        }
    }
}
