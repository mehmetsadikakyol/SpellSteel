using UnityEngine;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Tüm menülerde görünen kalıcı oyuncu barı: username + gold + score.
    // MainMenuScene'de panellerin DIŞINA koy (her zaman aktif, en üstte) → tüm menülerde görünür.
    // Alanları Inspector'da bağla. Gold/score ikonlarını 'loggedInOnlyGroup' altına koy (guest'te gizlenir).
    public class PlayerInfoBar : MonoBehaviour
    {
        public static PlayerInfoBar Instance { get; private set; }

        public TextMeshProUGUI usernameText;   // = session.Username
        public TextMeshProUGUI goldText;       // = resources
        public TextMeshProUGUI scoreText;      // = rank_points
        [Tooltip("Gold+score ikon/text'lerini bunun altına koy — guest'te tamamı gizlenir (opsiyonel).")]
        public GameObject      loggedInOnlyGroup;

        void Awake() { Instance = this; }
        void OnEnable() { Refresh(); }   // sahne yüklenince (oyun sonrası dahil) otomatik tazele

        // Username session'dan; gold/score /auth/me'den. Login veya oyun sonrası tekrar çağır.
        public void Refresh()
        {
            var session = PlayerSession.Instance;
            if (usernameText)
            {
                usernameText.text = session != null ? session.Username : "";
                FitOneLine(usernameText);   // uzun isim 2. satıra düşmesin, küçülsün
            }

            var token = session != null ? session.Token : null;
            bool loggedIn = !string.IsNullOrEmpty(token);
            if (loggedInOnlyGroup) loggedInOnlyGroup.SetActive(loggedIn);   // guest → gold/score gizli
            if (!loggedIn) return;

            ApiClient.Instance?.GetMe(token, resp =>
            {
                if (resp == null || resp.user == null) return;
                ForgeOfMagic.Core.PlayerSession.Instance?.SetUserId(resp.user.id);   // Paddle için userId backfill
                ForgeOfMagic.Core.PlayerSession.Instance?.SetGamesPlayed(resp.user.games_played);   // tutorial oto-tetiği için
                if (goldText)  goldText.text  = resp.user.resources.ToString();     // gold
                if (scoreText) scoreText.text = resp.user.rank_points.ToString();   // score
            });
        }

        static void FitOneLine(TextMeshProUGUI t)
        {
            if (t == null) return;
            t.enableWordWrapping = false;
            if (!t.enableAutoSizing)
            {
                float baseSize = t.fontSize;
                t.enableAutoSizing = true;
                t.fontSizeMax = baseSize;
                t.fontSizeMin = Mathf.Max(8f, baseSize * 0.5f);
            }
        }
    }
}
