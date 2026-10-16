using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ForgeOfMagic.MainMenu
{
    // Sıralama tablosunda tek satır. Prefab kur: position/username/rank text (+ opsiyonel kendi-satır vurgusu + lig ikonu).
    public class LeaderboardRowView : MonoBehaviour
    {
        public TextMeshProUGUI positionText;   // "#1"
        public TextMeshProUGUI usernameText;
        public TextMeshProUGUI rankText;       // rank_points
        public GameObject      highlight;      // opsiyonel — kendi satırın vurgusu
        public Image           leagueIcon;     // opsiyonel — o oyuncunun lig rozeti (ÜST/icon katmanı)
        public Image           leagueGlow;     // opsiyonel — lig rozeti ALT/glow katmanı (icon'un arkasına koy)
        public Button          button;         // opsiyonel — satıra (veya isme) basınca o oyuncunun profilini aç

        string _userId, _username;
        Action<string, string> _onClick;

        void Awake()
        {
            // Uzun username alt satıra GEÇMESİN → tek satır + sığmazsa fontu küçült (TMP auto-size).
            if (usernameText != null)
            {
                usernameText.enableWordWrapping = false;   // tek satır (deprecated değil, 2022.3'te geçerli)
                if (!usernameText.enableAutoSizing)         // prefab autosize kurmadıysa: mevcut fontu MAX al, alt sınır ver
                {
                    usernameText.fontSizeMax     = usernameText.fontSize;
                    usernameText.fontSizeMin     = Mathf.Max(6f, usernameText.fontSize * 0.4f);
                    usernameText.enableAutoSizing = true;
                }
            }
        }

        public void Setup(int position, string userId, string username, int rankPoints, bool isMe,
                          Sprite leagueSprite = null, Sprite leagueGlowSprite = null, Action<string, string> onClick = null)
        {
            if (positionText) positionText.text = "#" + position;
            if (usernameText) usernameText.text = username;
            if (rankText)     rankText.text     = rankPoints.ToString();
            if (highlight)    highlight.SetActive(isMe);
            // Lig rozeti: sprite verildiyse göster, yoksa gizle (prefab'da Image bağlı değilse no-op).
            if (leagueIcon) { if (leagueSprite     != null) leagueIcon.sprite = leagueSprite; leagueIcon.enabled = leagueSprite != null; }
            if (leagueGlow) { if (leagueGlowSprite != null) leagueGlow.sprite = leagueGlowSprite; leagueGlow.enabled = leagueGlowSprite != null; }

            _userId   = userId;
            _username = username;
            _onClick  = onClick;
            if (button)
            {
                button.onClick.RemoveAllListeners();
                bool clickable = onClick != null && !string.IsNullOrEmpty(userId);
                button.interactable = clickable;
                // Satır runtime'da Instantiate → UISoundManager Start oto-hook'una yakalanmaz, click sesini elle çal.
                if (clickable) button.onClick.AddListener(() => { UISoundManager.Instance?.PlayClick(); _onClick(_userId, _username); });
            }
        }
    }
}
