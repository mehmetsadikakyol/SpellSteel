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

        public void Setup(int position, string username, int rankPoints, bool isMe)
        {
            if (positionText) positionText.text = "#" + position;
            if (usernameText) usernameText.text = username;
            if (rankText)     rankText.text     = rankPoints.ToString();
            if (highlight)    highlight.SetActive(isMe);
        }
    }
}
