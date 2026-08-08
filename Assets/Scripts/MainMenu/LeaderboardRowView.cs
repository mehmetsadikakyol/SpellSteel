using UnityEngine;
using TMPro;

namespace ForgeOfMagic.MainMenu
{
    // Sıralama tablosunda tek satır. Prefab kur: position/username/rank text (+ opsiyonel kendi-satır vurgusu).
    public class LeaderboardRowView : MonoBehaviour
    {
        public TextMeshProUGUI positionText;   // "#1"
        public TextMeshProUGUI usernameText;
        public TextMeshProUGUI rankText;       // rank_points
        public GameObject      highlight;      // opsiyonel — kendi satırın vurgusu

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

        public void Setup(int position, string username, int rankPoints, bool isMe)
        {
            if (positionText) positionText.text = "#" + position;
            if (usernameText) usernameText.text = username;
            if (rankText)     rankText.text     = rankPoints.ToString();
            if (highlight)    highlight.SetActive(isMe);
        }
    }
}
