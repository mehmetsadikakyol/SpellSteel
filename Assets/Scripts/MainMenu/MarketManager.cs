using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;
using ForgeOfMagic.Board;   // CardView (büyük preview)

namespace ForgeOfMagic.MainMenu
{
    // Günlük market controller. marketPanel root'una ekle, alanları Inspector'da bağla.
    // 5 SABİT slot (slot1..5 sırayla). Market backend'te üretilip kaydedilir; client sadece gösterir + satın alır.
    public class MarketManager : MonoBehaviour
    {
        [Header("Slots — 5 sabit (slot 1..5 sırayla bağla)")]
        public MarketCardView[] slotViews;

        [Header("UI")]
        public TextMeshProUGUI goldText;
        public TextMeshProUGUI refreshTimerText;   // "Refreshes in 12:34:56"
        public TextMeshProUGUI errorText;          // opsiyonel
        public Button          closeButton;        // market → ana menü
        public GameObject      mainMenuPanel;
        public Button          rerollButton;       // 100 gold ile marketi yeniden üret (OnEnable'da Reroll'a otomatik bağlanır)

        [Header("Email doğrulama (+500 gold)")]
        public Button          verifyEmailButton;   // basınca doğrulama maili gönderir; zaten doğrulanmışsa gizlenir
        public GameObject      activationDialog;    // doğrulama OYUN AÇIKKEN tamamlanınca gösterilir (UI'ı SEN ekle, kapalı başlat)

        [Header("Preview (opsiyonel — art'a tıklayınca)")]
        public GameObject previewPanel;
        public CardView   previewCard;
        public Button     previewCloseButton;
        [Tooltip("Tam-ekran şeffaf Button (kartın ARKASINA koy). Kart dışında herhangi bir yere basınca preview kapanır.")]
        public Button     previewBackdrop;

        [Header("Reward reveal (opsiyonel — kart satın alınca 'piyango' animasyonu)")]
        public MarketRewardView rewardView;

        [Header("Luck chest (6. slot — ırk-temelli)")]
        [Tooltip("Düz 2D slot. luckChest null ise (eski server) gizlenir.")]
        public ChestSlotView chestSlot;
        [Tooltip("Tam-ekran açılış sekansı (tap → 3D burst → kart reveal).")]
        public ChestOpenView chestOpenView;

        long _nextRefreshMs;
        MarketResponse _market;
        string Token => PlayerSession.Instance?.Token;

        // Verify'a basıldıysa TRUE; oyun AÇIK kalırken kullanıcı maildeki linke tıklayınca poll yakalayıp dialog gösterir.
        // static → market kapanıp açılınca korunur; oyun tamamen kapanınca (sayfa reload) sıfırlanır → kapalı oyunda dialog YOK (istenen).
        static bool _awaitingActivation;
        Coroutine   _activationPoll;
        bool        _rerolling;   // reroll isteği uçarken TRUE → çift tık = çift harcama engellenir
        bool        _opening;     // chest açma isteği uçarken TRUE → çift tık = çift harcama engellenir

        void OnEnable()
        {
            WireButton(closeButton, OnBackClicked);
            WireButton(previewCloseButton, HidePreview);
            WireButton(previewBackdrop, HidePreview);   // kart dışına (backdrop) tıklayınca kapat
            WireButton(verifyEmailButton, OnVerifyEmailClicked);
            WireButton(rerollButton, Reroll);
            if (previewPanel) previewPanel.SetActive(false);
            if (activationDialog) activationDialog.SetActive(false);
            LoadMarket();
            if (_awaitingActivation) StartActivationPoll();   // Verify'a basılmıştı, hâlâ bekliyoruz → poll'a devam
        }

        void OnDisable()
        {
            _activationPoll = null;   // Unity coroutine'i disable'da durdurur; ref'i temizle ki tekrar açılınca başlayabilsin
        }

        // Close butonuna bağla — BattleMenuManager.OnBackClicked ile BİREBİR aynı.
        // MarketManager MarketPanel root'unda → gameObject.SetActive(false) tüm paneli kapatır; ShowMainMenu ana menüyü açar + gold'u tazeler.
        public void OnBackClicked()
        {
            gameObject.SetActive(false);
            FindFirstObjectByType<MainMenuManager>()?.ShowMainMenu();
        }

        // ── Email doğrulama (+500 gold) ───────────────
        // Butona basınca sunucu aktivasyon linki maille; kullanıcı link'e tıklayınca is_email_verified=TRUE olup
        // +500 gold alır (server, idempotent). Doğrulama sonrası markete dönünce LoadMarket butonu gizler + gold'u tazeler.
        void OnVerifyEmailClicked()
        {
            SetError("");
            var token = Token;
            if (string.IsNullOrEmpty(token)) { SetError("Log in first."); return; }
            // Basar basmaz gizle — cevabı BEKLEME (kullanıcı iki kez basmasın / anında geri bildirim).
            if (verifyEmailButton) verifyEmailButton.gameObject.SetActive(false);
            ApiClient.Instance.SendActivationEmail(token,
                () => {
                    SetError("Verification email sent! Open the link in your inbox to get +500 gold.");
                    _awaitingActivation = true;
                    StartActivationPoll();   // oyun AÇIK kaldıkça aktivasyonu yakala → dialog
                },
                err => {
                    SetError(ParseError(err));
                    if (verifyEmailButton) verifyEmailButton.gameObject.SetActive(true);   // hata → butonu geri getir (tekrar denesin)
                });
        }

        // Oyun AÇIK + Verify'a basılmış iken aktivasyonu bekle. Kullanıcı maildeki linke tıklayınca is_email_verified
        // TRUE olur → dialog + gold tazele. Oyun kapalıysa poll çalışmaz → kullanıcı bir şey görmez (istenen davranış).
        void StartActivationPoll()
        {
            if (_activationPoll == null && isActiveAndEnabled)
                _activationPoll = StartCoroutine(ActivationPollRoutine());
        }

        System.Collections.IEnumerator ActivationPollRoutine()
        {
            while (_awaitingActivation)
            {
                yield return new WaitForSeconds(4f);
                var token = Token;
                if (string.IsNullOrEmpty(token)) break;
                ApiClient.Instance.GetMe(token, me =>
                {
                    if (me?.user != null && me.user.is_email_verified)
                        OnActivationDetected(me.user.resources);
                }, _ => { });
            }
            _activationPoll = null;
        }

        // Doğrulama tamamlandı (oyun açıkken) → dialog göster + gold tazele + Verify butonunu gizle. Tek sefer.
        void OnActivationDetected(int newGold)
        {
            if (!_awaitingActivation) return;
            _awaitingActivation = false;
            if (activationDialog)  activationDialog.SetActive(true);   // "Email Verified! +500 Gold" — UI'ı SEN kur (OK butonu → SetActive(false))
            if (goldText)          goldText.text = newGold.ToString();
            if (verifyEmailButton) verifyEmailButton.gameObject.SetActive(false);
            SetError("");
        }

        // ── Market yükle ──────────────────────────────
        public void LoadMarket()
        {
            SetError("");
            // Veri gelene kadar tüm slotları GİZLE — boş/placeholder prefab görünmesin (RenderSlots kart gelince açar).
            if (slotViews != null)
                foreach (var v in slotViews) if (v != null) v.gameObject.SetActive(false);
            if (chestSlot != null) chestSlot.gameObject.SetActive(false);   // veri gelene kadar gizle (eski server'da hiç açılmaz)
            // Verify butonunu da veri gelene kadar GİZLE → doğrulanmış kullanıcı butonu HİÇ görmesin (flash yok).
            // GetMarket cevabında SADECE doğrulanmamış + pending-değil ise geri açılır.
            if (verifyEmailButton) verifyEmailButton.gameObject.SetActive(false);

            var token = Token;
            if (string.IsNullOrEmpty(token)) { SetError("Log in to access the market."); return; }

            ApiClient.Instance.GetMarket(token, m =>
            {
                _market = m;
                _nextRefreshMs = m.nextRefreshMs;
                if (goldText) goldText.text = m.gold.ToString();
                // Verify Email (+500 gold): hesabın EMAIL'i VARSA (email-register VEYA sonradan link-email) + doğrulanmamış +
                // bekleyen gönderim yoksa göster. Login yöntemine (Steam/GP) BAKMAZ → external kullanıcı email bağlarsa da görür.
                // Email'siz saf provider hesabında has_email=false → gizli (verify anlamsız).
                if (verifyEmailButton) verifyEmailButton.gameObject.SetActive(m.has_email && !m.is_email_verified && !m.activation_pending);
                // Verify'a basmıştık ve bu arada doğrulanmış (ör. market kapalıyken link'e tıklandı, şimdi açıldı) → dialog
                if (_awaitingActivation && m.is_email_verified) OnActivationDetected(m.gold);
                RenderSlots();
                RenderChest();
            }, err => SetError("Failed to load market: " + err));
        }

        void RenderSlots()
        {
            if (slotViews == null || _market?.cards == null) return;
            for (int i = 0; i < slotViews.Length; i++)
            {
                var view = slotViews[i];
                if (view == null) continue;
                int slotNo = i + 1;
                var card = _market.cards.Find(c => c.slot == slotNo);
                if (card != null)
                {
                    view.gameObject.SetActive(true);
                    view.Setup(card, OnBuy, ShowPreview);
                }
                else view.gameObject.SetActive(false);   // o slot bugün boş (çok nadir edge)
            }
        }

        // ── Luck chest (6. slot) ──────────────────────
        // luckChest null VEYA race boş ise (eski server / özellik kapalı) slot gizlenir → eski-server koruması.
        // (JsonUtility bilinmeyen alanı null bırakabilir ya da boş instance verebilir; iki durumu da yakalar.)
        void RenderChest()
        {
            if (chestSlot == null) return;
            if (_market?.luckChest == null || string.IsNullOrEmpty(_market.luckChest.race))
            {
                chestSlot.gameObject.SetActive(false);
                return;
            }
            chestSlot.gameObject.SetActive(true);
            chestSlot.Setup(_market.luckChest, OnOpenChest);
        }

        // Satın al = aç: server tap sırası + final yıldız + kartı belirler; başarılı → gold tazele + slot claimed +
        // tam-ekran açılış sekansı (ChestOpenView). _opening guard çift-harcamayı engeller.
        void OnOpenChest(LuckChest chest)
        {
            SetError("");
            UISoundManager.Instance?.PlayClick();
            if (chest == null || chest.opened || _opening) return;
            var token = Token;
            if (string.IsNullOrEmpty(token)) return;
            _opening = true;
            ApiClient.Instance.OpenChest(token, res =>
            {
                _opening = false;
                if (res == null || !res.ok) { SetError(res?.error ?? "Chest open failed"); return; }
                if (goldText) goldText.text = res.gold.ToString();
                chestSlot?.MarkOpened();
                chestOpenView?.Play(res);
            }, err => { _opening = false; SetError(ParseError(err)); });
        }

        // ── Satın al ──────────────────────────────────
        void OnBuy(MarketCard card)
        {
            SetError("");
            UISoundManager.Instance?.PlayClick();
            if (card == null || card.purchased) return;
            var token = Token;
            if (string.IsNullOrEmpty(token)) return;

            ApiClient.Instance.BuyMarketCard(token, card.slot, res =>
            {
                if (res == null || !res.ok) { SetError(res?.error ?? "Purchase failed"); return; }
                if (goldText) goldText.text = res.gold.ToString();
                var view = Array.Find(slotViews, v => v != null && v.Card != null && v.Card.slot == card.slot);
                view?.MarkPurchased();   // sold: buy gizli + grayscale
                rewardView?.Play(card);  // "piyango kazandın" reveal animasyonu (overlay + glow + ses)
            }, err => SetError(ParseError(err)));
        }

        // ── Reroll (100 gold) ─────────────────────────
        // rerollButton'a otomatik bağlı (OnEnable → WireButton). 100 gold karşılığı bugünün marketini yeniden hesaplar:
        // server gold'u düşer + yeni 5 kart üretir; başarılı → LoadMarket ile market baştan yüklenir (yeni kartlar + gold
        // + geri sayım tazelenir). Gold yetmezse errorText'e "Not enough gold". _rerolling guard çift-harcamayı engeller.
        public void Reroll()
        {
            if (_rerolling) return;
            SetError("");
            var token = Token;
            if (string.IsNullOrEmpty(token)) { SetError("Log in first."); return; }
            _rerolling = true;
            if (rerollButton) rerollButton.interactable = false;
            ApiClient.Instance.RerollMarket(token,
                _   => { _rerolling = false; if (rerollButton) rerollButton.interactable = true; LoadMarket(); },
                err => { _rerolling = false; if (rerollButton) rerollButton.interactable = true; SetError(ParseError(err)); });
        }

        // ── Preview (deck builder ile aynı) ───────────
        void ShowPreview(MarketCard card)
        {
            UISoundManager.Instance?.PlayClick();
            if (previewCard == null || previewPanel == null) return;
            previewPanel.SetActive(true);
            previewCard.Setup(card, 0);
            if (previewCard.artImage != null && !string.IsNullOrEmpty(card.thumb_image_url))
                ImageLoader.Instance?.LoadImage(card.thumb_image_url, previewCard.artImage);
            if (previewCard.cardButton != null)
            {
                previewCard.cardButton.onClick.RemoveAllListeners();
                previewCard.cardButton.onClick.AddListener(HidePreview);
            }
        }

        void HidePreview() { if (previewPanel) previewPanel.SetActive(false); }

        // ── Geri sayım ────────────────────────────────
        void Update()
        {
            if (_nextRefreshMs <= 0) return;
            long remaining = _nextRefreshMs - NowMs();
            if (remaining <= 0) { _nextRefreshMs = 0; LoadMarket(); return; }   // yeni gün → yeniden yükle
            if (refreshTimerText != null)
            {
                var ts = TimeSpan.FromMilliseconds(remaining);
                refreshTimerText.text = $"{(int)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00}";
            }
        }

        static long NowMs()
            => (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;

        // ── Yardımcılar ───────────────────────────────
        void SetError(string m) { if (errorText) errorText.text = m; }

        static string ParseError(string json)
        {
            if (string.IsNullOrEmpty(json)) return "Error";
            try { var r = JsonUtility.FromJson<BuyResult>(json); if (!string.IsNullOrEmpty(r?.error)) return r.error; } catch { }
            return json;
        }

        static void WireButton(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b == null) return;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => UISoundManager.Instance?.PlayClick());
            b.onClick.AddListener(action);
        }
    }
}
