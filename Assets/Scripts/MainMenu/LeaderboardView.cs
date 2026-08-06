using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Sıralama ekranı (top 10 + kendi sıran). 10 kullanıcı Diamond'a gelmeden sunucu {available:false} → "kilitli" mesajı.
    // SeasonManager.leaderboardButton bunu Open() eder; panel kendi kapanış butonuna sahip.
    public class LeaderboardView : MonoBehaviour
    {
        [Header("Panel")]
        public GameObject panel;
        public Button     closeButton;

        [Header("List")]
        public RectTransform      rowContainer;   // ScrollRect Content
        public LeaderboardRowView rowPrefab;

        [Header("Self / states")]
        public TextMeshProUGUI myPositionText;      // "You: #123 · 1234"
        public GameObject      unavailableMessage;  // 10 Diamond'a gelmeden
        public GameObject      loadingIndicator;    // opsiyonel

        readonly List<LeaderboardRowView> _rows = new();
        string Token => PlayerSession.Instance?.Token;

        void Awake()
        {
            if (closeButton) closeButton.onClick.AddListener(Close);
            if (panel) panel.SetActive(false);
        }

        public void Open()
        {
            if (panel) panel.SetActive(true);
            if (unavailableMessage) unavailableMessage.SetActive(false);
            if (loadingIndicator)   loadingIndicator.SetActive(true);
            if (string.IsNullOrEmpty(Token)) return;

            ApiClient.Instance?.GetLeaderboard(Token, lb =>
            {
                if (loadingIndicator) loadingIndicator.SetActive(false);
                Render(lb);
            }, err =>
            {
                if (loadingIndicator) loadingIndicator.SetActive(false);
                Debug.LogWarning($"[Leaderboard] load failed: {err}");
            });
        }

        public void Close()
        {
            if (panel) panel.SetActive(false);
        }

        void Render(LeaderboardResponse lb)
        {
            foreach (var r in _rows) if (r) Destroy(r.gameObject);
            _rows.Clear();

            if (lb == null || !lb.available)
            {
                if (unavailableMessage) unavailableMessage.SetActive(true);
                if (myPositionText) myPositionText.text = "";
                return;
            }
            if (unavailableMessage) unavailableMessage.SetActive(false);

            int myPos = lb.me != null ? lb.me.position : -1;
            if (lb.top != null && rowPrefab != null && rowContainer != null)
                foreach (var e in lb.top)
                {
                    var row = Instantiate(rowPrefab, rowContainer);
                    row.Setup(e.position, e.username, e.rankPoints, e.position == myPos);
                    _rows.Add(row);
                }

            if (myPositionText)
                myPositionText.text = lb.me != null ? $"You: #{lb.me.position} · {lb.me.rankPoints}" : "";
        }
    }
}
