using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Sıralama ekranı (top 10 + kendi sıran). 10 kullanıcı Diamond'a gelmeden sunucu {available:false} → "kilitli" mesajı.
    // Season panelinin İÇİNDE bir bölüm. SeasonManager, leaderboardAvailable ise Open() (yükle+göster), değilse Close() (gizle).
    public class LeaderboardView : MonoBehaviour
    {
        [Header("Panel")]
        public GameObject panel;
        public Button     closeButton;

        [Header("List")]
        public RectTransform      rowContainer;   // ScrollRect Content
        public LeaderboardRowView rowPrefab;

        [Header("League Icons")]
        // 7 lig (League I..Legend), SeasonManager/ProfilePanel ile AYNI sıra + sprite'lar. Index = rankPoints/500 (cap 6).
        public Sprite[] leagueSprites;
        public Sprite[] leagueGlowSprites;   // opsiyonel — 7 glow, aynı sıra (2 katmanlı rozet)

        [Header("Self / states")]
        public TextMeshProUGUI myPositionText;      // "You: #123 · 1234"
        public GameObject      loadingIndicator;    // opsiyonel

        [Header("Player profile (satıra tıkla → o oyuncunun profili)")]
        public ProfilePanelView targetProfile;      // başka oyuncu profili overlay'i (profil panelinin target kopyası)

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

        // Leaderboard satırına tıklanınca o oyuncunun profilini overlay olarak aç (backdrop + close ile kapanır).
        void OpenProfile(string userId, string username)
        {
            if (targetProfile == null || string.IsNullOrEmpty(userId)) return;
            targetProfile.OpenForUser(userId, username);
        }

        // rankPoints → lig rozeti sprite'ı. Index = rankPoints/500, [0..6] clamp (server leagueOf ile aynı; Legend=3000+).
        Sprite LeagueSpriteFor(int rankPoints, Sprite[] arr)
        {
            if (arr == null || arr.Length == 0) return null;
            int i = Mathf.Clamp(rankPoints / 500, 0, 6);
            return i < arr.Length ? arr[i] : null;
        }

        void Render(LeaderboardResponse lb)
        {
            foreach (var r in _rows) if (r) Destroy(r.gameObject);
            _rows.Clear();

            if (lb == null || !lb.available) { Close(); return; }   // 10 Diamond yoksa paneli gizle (server tekrar doğrular)

            int myPos = lb.me != null ? lb.me.position : -1;
            if (lb.top != null && rowPrefab != null && rowContainer != null)
                foreach (var e in lb.top)
                {
                    var row = Instantiate(rowPrefab, rowContainer);
                    row.Setup(e.position, e.userId, e.username, e.rankPoints, e.position == myPos,
                        LeagueSpriteFor(e.rankPoints, leagueSprites), LeagueSpriteFor(e.rankPoints, leagueGlowSprites), OpenProfile);
                    _rows.Add(row);
                }

            // Kendi sıra satırı SADECE Diamond'daysan (server me gönderdiyse). Değilse me=null → JsonUtility boş nesne (position 0) → gizle.
            bool showMe = lb.me != null && lb.me.position > 0;
            if (myPositionText)
            {
                myPositionText.gameObject.SetActive(showMe);
                if (showMe) myPositionText.text = $"You: #{lb.me.position} · {lb.me.rankPoints}";
            }
        }
    }
}
