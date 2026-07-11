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

        [Header("Email doğrulama (+500 gold)")]
        public Button          verifyEmailButton;   // basınca doğrulama maili gönderir; zaten doğrulanmışsa gizlenir

        [Header("Preview (opsiyonel — art'a tıklayınca)")]
        public GameObject previewPanel;
        public CardView   previewCard;
        public Button     previewCloseButton;

        long _nextRefreshMs;
        MarketResponse _market;
        string Token => PlayerSession.Instance?.Token;

        void OnEnable()
        {
            WireButton(closeButton, OnBackClicked);
            WireButton(previewCloseButton, HidePreview);
            WireButton(verifyEmailButton, OnVerifyEmailClicked);
            if (previewPanel) previewPanel.SetActive(false);
            LoadMarket();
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
            ApiClient.Instance.SendActivationEmail(token,
                () => {
                    SetError("Verification email sent! Open the link in your inbox to get +500 gold.");
                    if (verifyEmailButton) verifyEmailButton.gameObject.SetActive(false);   // token pending → tekrar mail atma
                },
                err => SetError(ParseError(err)));
        }

        // ── Market yükle ──────────────────────────────
        public void LoadMarket()
        {
            SetError("");
            // Veri gelene kadar tüm slotları GİZLE — boş/placeholder prefab görünmesin (RenderSlots kart gelince açar).
            if (slotViews != null)
                foreach (var v in slotViews) if (v != null) v.gameObject.SetActive(false);

            var token = Token;
            if (string.IsNullOrEmpty(token)) { SetError("Log in to access the market."); return; }

            ApiClient.Instance.GetMarket(token, m =>
            {
                _market = m;
                _nextRefreshMs = m.nextRefreshMs;
                if (goldText) goldText.text = m.gold.ToString();
                // Buton yalnızca: doğrulanmamış VE bekleyen geçerli token yok → görünür (token bitene kadar spam engeli).
                if (verifyEmailButton) verifyEmailButton.gameObject.SetActive(!m.is_email_verified && !m.activation_pending);
                RenderSlots();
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
            }, err => SetError(ParseError(err)));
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
