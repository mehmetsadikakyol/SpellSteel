using System.Collections.Generic;
using UnityEngine;

namespace ForgeOfMagic.Core
{
    // Ekran modu tercihi: Fullscreen (varsayılan) / Windowed + windowed çözünürlük seçimi.
    // SADECE desktop standalone (Mac/Windows) build'inde anlamlı; WebGL'de no-op (tarayıcı yönetir),
    // Editor'de no-op (Game view'ı bozmasın). Tümü PlayerPrefs'e kaydedilir; oyun açılışında
    // RuntimeInitializeOnLoadMethod ile otomatik uygulanır → pencere ilk sahne yüklenmeden doğru açılır.
    public static class DisplaySettings
    {
        const string MODE_KEY  = "display_mode";    // 1 = Fullscreen, 0 = Windowed
        const string WIN_W_KEY = "display_win_w";
        const string WIN_H_KEY = "display_win_h";
        const int    DEFAULT_MODE = 1;              // varsayılan: fullscreen

        // Windowed çözünürlük adayları (16:9). Ekrana sığmayanlar Settings listesinde otomatik elenir.
        static readonly Vector2Int[] WINDOWED_CANDIDATES =
        {
            new Vector2Int(1280, 720),
            new Vector2Int(1600, 900),
            new Vector2Int(1920, 1080),
            new Vector2Int(2560, 1440),
        };

        // 1 = Fullscreen, 0 = Windowed
        public static int Mode
        {
            get => PlayerPrefs.GetInt(MODE_KEY, DEFAULT_MODE);
            set { PlayerPrefs.SetInt(MODE_KEY, value == 0 ? 0 : 1); PlayerPrefs.Save(); Apply(); }
        }

        public static bool IsFullscreen => Mode == 1;
        public static void SetFullscreen(bool fullscreen) => Mode = fullscreen ? 1 : 0;

        static int DisplayW => Display.main != null ? Display.main.systemWidth  : Screen.currentResolution.width;
        static int DisplayH => Display.main != null ? Display.main.systemHeight : Screen.currentResolution.height;

        // Ekrana sığan windowed adayları (küçükten büyüğe). Native'e çok yakın olanlar elenir (pencere anlam taşısın).
        public static List<Vector2Int> WindowedOptions()
        {
            int dw = DisplayW, dh = DisplayH;
            var list = new List<Vector2Int>();
            foreach (var r in WINDOWED_CANDIDATES)
                if (r.x <= dw * 0.98f && r.y <= dh * 0.92f) list.Add(r);
            if (list.Count == 0)   // çok küçük ekran: %80 fallback (16:9)
            {
                int w = Mathf.Max(800, Mathf.RoundToInt(dw * 0.8f));
                list.Add(new Vector2Int(w, Mathf.RoundToInt(w * 9f / 16f)));
            }
            return list;
        }

        // Kayıtlı windowed çözünürlük; geçersiz/yoksa sığan en büyük aday.
        public static Vector2Int WindowedResolution
        {
            get
            {
                var opts = WindowedOptions();
                int w = PlayerPrefs.GetInt(WIN_W_KEY, 0), h = PlayerPrefs.GetInt(WIN_H_KEY, 0);
                if (w > 0 && h > 0)
                    foreach (var r in opts) if (r.x == w && r.y == h) return r;
                return opts[opts.Count - 1];   // varsayılan: sığan en büyük
            }
            set
            {
                PlayerPrefs.SetInt(WIN_W_KEY, value.x);
                PlayerPrefs.SetInt(WIN_H_KEY, value.y);
                PlayerPrefs.Save();
                if (Mode == 0) Apply();   // sadece windowed'dayken canlı uygula
            }
        }

        // Oyun açılışında kayıtlı tercihi uygula (ilk sahne yüklenmeden, bir kez). Hiçbir yere bağlamak gerekmez.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyOnBoot() => Apply();

        static void Apply()
        {
#if UNITY_STANDALONE && !UNITY_EDITOR
            if (Mode == 1)
            {
                // Borderless fullscreen (masaüstü çözünürlüğü) — Mac/Windows'ta en uyumlu, alt-tab dostu mod.
                Screen.SetResolution(DisplayW, DisplayH, FullScreenMode.FullScreenWindow);
            }
            else
            {
                var r = WindowedResolution;
                Screen.SetResolution(r.x, r.y, FullScreenMode.Windowed);
            }
#endif
        }
    }
}
