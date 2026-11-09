using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
// UnityEngine.AudioSettings ile çakışmayı önlemek için alias (ikisi de 'AudioSettings' adında).
using AudioSettings = ForgeOfMagic.Core.AudioSettings;
using DisplaySettings = ForgeOfMagic.Core.DisplaySettings;
using GameplaySettings = ForgeOfMagic.Core.GameplaySettings;

namespace ForgeOfMagic.MainMenu
{
    // Settings menüsü: iki slider — Music Volume ve Sound Effects Volume (0..100, varsayılan 100, 0 = mute).
    // Slider değeri AudioSettings'e 0..1 olarak yazılır (kalıcı, PlayerPrefs). Panel açılınca kayıtlı değerler yüklenir.
    //
    // KURULUM: Settings paneline bu script'i ekle. İki UI Slider oluştur (min 0, max 100, whole numbers açık),
    // musicSlider / sfxSlider'a bağla. İstersen yüzde göstermek için iki TMP text (musicValueText / sfxValueText).
    public class SettingsPanelView : MonoBehaviour
    {
        [Header("Sliders (min 0, max 100)")]
        public Slider musicSlider;
        public Slider sfxSlider;

        [Header("Değer etiketi (opsiyonel — '100' / '%100')")]
        public TextMeshProUGUI musicValueText;
        public TextMeshProUGUI sfxValueText;
        [Tooltip("Etikette değerden önce/sonra metin. Örn suffix '%' → '100%'. Prefix '' bırak.")]
        public string valuePrefix = "";
        public string valueSuffix = "";

        [Header("Link Email (ayrı overlay'deki panel — trigger butonu bu panelde)")]
        [Tooltip("Settings açılınca RefreshTrigger() çağrılır → 'Link Email' butonunun görünürlüğü güncellenir (overlay inactive olsa bile).")]
        public LinkEmailPanelView linkEmailPanel;
        [Tooltip("Settings açılınca RefreshTrigger() → 'Link Steam' butonunun görünürlüğü (Steam platformu + hesap steam-bağlı değilse).")]
        public LinkSteamPanelView linkSteamPanel;

        [Header("Display Mode (SADECE desktop — WebGL'de otomatik gizlenir)")]
        [Tooltip("Satırın tamamı (label + dropdown container). WebGL build'de SetActive(false) yapılır.")]
        public GameObject displayModeRow;
        [Tooltip("TMP Dropdown (tek). Seçenekler koddan dolar: Fullscreen / Windowed 1920×1080 / 1600×900 / 1280×720.")]
        public TMP_Dropdown displayModeDropdown;

        [Header("Frame Rate (SADECE mobil — iOS/Android; desktop/WebGL'de otomatik gizlenir)")]
        [Tooltip("Satırın tamamı (label + dropdown). Mobilde gösterilir; desktop/WebGL'de SetActive(false). Çözünürlük satırının mobil karşılığı.")]
        public GameObject fpsRow;
        [Tooltip("TMP Dropdown: 30 FPS / 60 FPS. Seçenekler koddan dolar (DisplaySettings.FpsOptions).")]
        public TMP_Dropdown fpsDropdown;

        [Header("Auto End Turn (hamle kalmayınca turu otomatik bitir — checkbox, varsayılan KAPALI)")]
        [Tooltip("UI Toggle. Açıkken: oynanacak hamle kalmayınca 3-2-1 geri sayımıyla tur otomatik biter. Kapalıyken: oyuncu turu elle bitirir.")]
        public Toggle autoEndTurnToggle;

        bool _wiring;   // slider/dropdown'ı koddan set ederken onValueChanged geri-tetiklemesini yok say

        void OnEnable()
        {
            AudioSettings.Ensure();   // manager yoksa oluştur (kayıtlı değerler okunur)
            _wiring = true;

            if (musicSlider != null)
            {
                musicSlider.minValue = 0; musicSlider.maxValue = 100; musicSlider.wholeNumbers = true;
                musicSlider.value = Mathf.Round(AudioSettings.Music * 100f);
                musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
                musicSlider.onValueChanged.AddListener(OnMusicChanged);
            }
            if (sfxSlider != null)
            {
                sfxSlider.minValue = 0; sfxSlider.maxValue = 100; sfxSlider.wholeNumbers = true;
                sfxSlider.value = Mathf.Round(AudioSettings.Sfx * 100f);
                sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
                sfxSlider.onValueChanged.AddListener(OnSfxChanged);
            }

            InitDisplayMode();
            InitFps();

            if (autoEndTurnToggle != null)
            {
                autoEndTurnToggle.onValueChanged.RemoveListener(OnAutoEndTurnChanged);
                autoEndTurnToggle.isOn = GameplaySettings.AutoEndTurn;
                autoEndTurnToggle.onValueChanged.AddListener(OnAutoEndTurnChanged);
            }

            _wiring = false;
            UpdateLabels();

            // Settings her açıldığında 'Link Email' trigger'ını tazele (overlay inactive olduğu için kendi OnEnable'ı koşmaz).
            if (linkEmailPanel != null) linkEmailPanel.RefreshTrigger();
            if (linkSteamPanel != null) linkSteamPanel.RefreshTrigger();
        }

        // Display Mode dropdown (TEK): Fullscreen + 3 windowed çözünürlük. WebGL VE mobilde (Android/iOS) satır
        // gizlenir — o platformlarda hep fullscreen + sabit çözünürlük, seçim anlamsız. Windows/Mac (standalone)
        // ve editörde görünür.
        void InitDisplayMode()
        {
#if (UNITY_WEBGL || UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (displayModeRow != null) displayModeRow.SetActive(false);
#else
            if (displayModeRow != null) displayModeRow.SetActive(true);
            if (displayModeDropdown != null)
            {
                displayModeDropdown.onValueChanged.RemoveListener(OnDisplayModeChanged);
                displayModeDropdown.ClearOptions();
                var labels = new List<string>();
                foreach (var o in DisplaySettings.Options) labels.Add(o.Label);
                displayModeDropdown.AddOptions(labels);
                displayModeDropdown.value = DisplaySettings.Selected;
                displayModeDropdown.RefreshShownValue();
                displayModeDropdown.onValueChanged.AddListener(OnDisplayModeChanged);
            }
#endif
        }

        void OnDisplayModeChanged(int index)
        {
            if (_wiring) return;
            DisplaySettings.Selected = index;   // 0 = Fullscreen, 1-3 = windowed çözünürlükler
        }

        // FPS dropdown — çözünürlüğün TERSİ: SADECE mobilde (iOS/Android) görünür, desktop/WebGL'de gizli
        // (orada çözünürlük ayarı var). 30 / 60 FPS. Masaüstü çözünürlük ayarının mobil karşılığı.
        void InitFps()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (fpsRow != null) fpsRow.SetActive(true);
            if (fpsDropdown != null)
            {
                fpsDropdown.onValueChanged.RemoveListener(OnFpsChanged);
                fpsDropdown.ClearOptions();
                var labels = new List<string>();
                foreach (var f in DisplaySettings.FpsOptions) labels.Add($"{f} FPS");
                fpsDropdown.AddOptions(labels);
                fpsDropdown.value = Mathf.Max(0, System.Array.IndexOf(DisplaySettings.FpsOptions, DisplaySettings.TargetFps));
                fpsDropdown.RefreshShownValue();
                fpsDropdown.onValueChanged.AddListener(OnFpsChanged);
            }
#else
            if (fpsRow != null) fpsRow.SetActive(false);
#endif
        }

        void OnFpsChanged(int index)
        {
            if (_wiring) return;
            if (index >= 0 && index < DisplaySettings.FpsOptions.Length)
                DisplaySettings.TargetFps = DisplaySettings.FpsOptions[index];
        }

        void OnAutoEndTurnChanged(bool on)
        {
            if (_wiring) return;
            GameplaySettings.AutoEndTurn = on;
        }

        void OnMusicChanged(float v)
        {
            if (_wiring) return;
            AudioSettings.Ensure().SetMusic01(v / 100f);
            UpdateLabels();
        }

        void OnSfxChanged(float v)
        {
            if (_wiring) return;
            AudioSettings.Ensure().SetSfx01(v / 100f);
            UpdateLabels();
        }

        void UpdateLabels()
        {
            if (musicValueText != null && musicSlider != null)
                musicValueText.text = $"{valuePrefix}{Mathf.RoundToInt(musicSlider.value)}{valueSuffix}";
            if (sfxValueText != null && sfxSlider != null)
                sfxValueText.text = $"{valuePrefix}{Mathf.RoundToInt(sfxSlider.value)}{valueSuffix}";
        }
    }
}
