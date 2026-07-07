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

        [Header("Başarı mesajı (opsiyonel — checkout bitince popup)")]
        public GameObject      successPanel;   // "Purchase successful" popup — başta KAPALI
        public TextMeshProUGUI successText;

        [Header("Package slots — 3 (sırayla 500/1000/2500)")]
        public PackageSlot[] slots;

        bool _wired;
        int  _pendingGold;   // tıklanan paketin gold'u → başarı mesajında "+X Gold" göster
        string Token  => PlayerSession.Instance?.Token;
        string UserId => PlayerSession.Instance?.UserId;

        void OnEnable()
        {
            if (!_wired) { WireButton(closeButton, Close); _wired = true; }
            PaddleBridge.OnCheckoutCompleted += OnPurchased;
            LoadPackages();
        }
        void OnDisable() { PaddleBridge.OnCheckoutCompleted -= OnPurchased; }

        // Market'teki "Buy Gold" butonunun onClick'ine bağla (Inspector).
        public void Open()  { if (panel) panel.SetActive(true);  else gameObject.SetActive(true); }
        public void Close() { if (panel) panel.SetActive(false); else gameObject.SetActive(false); }

        void LoadPackages()
        {
            SetStatus("");
            var token = Token;
            if (string.IsNullOrEmpty(token)) { SetStatus("Log in to buy gold."); return; }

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
            string msg = gold > 0 ? $"Purchase successful!\n+{gold} Gold added 🎉" : "Purchase successful! 🎉";
            if (successPanel != null)
            {
                successPanel.SetActive(true);
                if (successText) successText.text = msg;
            }
            SetStatus(msg);
            UISoundManager.Instance?.PlayClick();
        }

        // Gold webhook'la async eklenir → bakiyeyi birkaç kez tazele; sonunda başarı popup'ını gizle.
        IEnumerator RefreshGoldRepeated()
        {
            for (int i = 0; i < 3; i++)   // 0s / 2s / 4s
            {
                FindFirstObjectByType<PlayerInfoBar>()?.Refresh();
                var mkt = FindFirstObjectByType<MarketManager>();
                if (mkt != null) mkt.LoadMarket();
                yield return new WaitForSeconds(2f);
            }
            if (successPanel != null) successPanel.SetActive(false);   // ~6s sonra popup'ı kapat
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
