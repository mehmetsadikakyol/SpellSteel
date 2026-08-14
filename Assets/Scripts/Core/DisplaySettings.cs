using UnityEngine;

namespace ForgeOfMagic.Core
{
    // Ekran modu tercihi: TEK dropdown, 4 seçenek — Fullscreen + 3 windowed çözünürlük.
    // SADECE desktop standalone (Mac/Windows) build'inde anlamlı; WebGL'de no-op (tarayıcı yönetir),
    // Editor'de no-op (Game view'ı bozmasın). PlayerPrefs'e kaydedilir; oyun açılışında
    // RuntimeInitializeOnLoadMethod ile otomatik uygulanır → pencere ilk sahne yüklenmeden doğru açılır.
    public static class DisplaySettings
    {
        const string KEY     = "display_option";   // Options index'i
        const int    DEFAULT = 0;                   // varsayılan: Fullscreen

        public readonly struct Option
        {
            public readonly string Label;
            public readonly bool   Fullscreen;
            public readonly int    W, H;            // windowed çözünürlük (fullscreen'de kullanılmaz)
            public Option(string label, bool fullscreen, int w, int h) { Label = label; Fullscreen = fullscreen; W = w; H = h; }
        }

        // TEK dropdown'ın 4 seçeneği — tek kaynak. Settings UI bu listeden dolar.
        public static readonly Option[] Options =
        {
            new Option("Fullscreen",           true,  0,    0),
            new Option("Windowed 2560 × 1440", false, 2560, 1440),
            new Option("Windowed 1920 × 1080", false, 1920, 1080),
            new Option("Windowed 1600 × 900",  false, 1600, 900),
            new Option("Windowed 1280 × 720",  false, 1280, 720),
        };

        public static int Selected
        {
            get { int i = PlayerPrefs.GetInt(KEY, DEFAULT); return (i < 0 || i >= Options.Length) ? DEFAULT : i; }
            set
            {
                int i = Mathf.Clamp(value, 0, Options.Length - 1);
                PlayerPrefs.SetInt(KEY, i);
                PlayerPrefs.Save();
                Apply();
            }
        }

        // Seçili mod fullscreen mi? (Exit Game butonu gibi mod-bağımlı UI için.)
        public static bool IsFullscreen => Options[Selected].Fullscreen;

        // Oyun açılışında kayıtlı tercihi uygula (ilk sahne yüklenmeden, bir kez). Hiçbir yere bağlamak gerekmez.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyOnBoot()
        {
#if UNITY_ANDROID || UNITY_IOS
            // Mobilde oyun sırasında (uzun düşünme turları) ekran uykuya geçip kararmasın.
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
#endif
            Apply();
        }

        static int DisplayW => Display.main != null ? Display.main.systemWidth  : Screen.currentResolution.width;
        static int DisplayH => Display.main != null ? Display.main.systemHeight : Screen.currentResolution.height;

        static void Apply()
        {
#if UNITY_STANDALONE && !UNITY_EDITOR
            var o = Options[Selected];
            if (o.Fullscreen)
            {
                // Borderless fullscreen (masaüstü çözünürlüğü) — Mac/Windows'ta en uyumlu, alt-tab dostu mod.
                Screen.SetResolution(DisplayW, DisplayH, FullScreenMode.FullScreenWindow);
            }
            else
            {
                Screen.SetResolution(o.W, o.H, FullScreenMode.Windowed);
            }
#endif
        }
    }
}
