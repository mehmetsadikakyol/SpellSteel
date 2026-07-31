using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
// UnityEngine.AudioSettings ile çakışmayı önlemek için alias (ikisi de 'AudioSettings' adında).
using AudioSettings = ForgeOfMagic.Core.AudioSettings;
using DisplaySettings = ForgeOfMagic.Core.DisplaySettings;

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

        [Header("Display Mode (SADECE desktop — WebGL'de otomatik gizlenir)")]
        [Tooltip("Satırın tamamı (label + dropdown container). WebGL build'de SetActive(false) yapılır.")]
        public GameObject displayModeRow;
        [Tooltip("TMP Dropdown. Seçenekler koddan doldurulur: Fullscreen, Windowed. Varsayılan Fullscreen.")]
        public TMP_Dropdown displayModeDropdown;

        [Header("Window Size (opsiyonel — windowed çözünürlüğü)")]
        [Tooltip("Satırın tamamı (label + dropdown). WebGL'de gizlenir.")]
        public GameObject windowedResRow;
        [Tooltip("TMP Dropdown. Ekrana sığan 16:9 boyutlar koddan doldurulur. Fullscreen'de pasifleşir.")]
        public TMP_Dropdown windowedResDropdown;

        List<Vector2Int> _winOptions;   // windowedResDropdown index → çözünürlük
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

            _wiring = false;
            UpdateLabels();
        }

        // Display Mode + Window Size dropdown'ları: sadece desktop'ta; WebGL build'de satırlar gizlenir.
        void InitDisplayMode()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (displayModeRow  != null) displayModeRow.SetActive(false);
            if (windowedResRow  != null) windowedResRow.SetActive(false);
#else
            if (displayModeRow != null) displayModeRow.SetActive(true);
            if (displayModeDropdown != null)
            {
                displayModeDropdown.onValueChanged.RemoveListener(OnDisplayModeChanged);
                displayModeDropdown.ClearOptions();
                displayModeDropdown.AddOptions(new List<string> { "Fullscreen", "Windowed" });
                displayModeDropdown.value = DisplaySettings.IsFullscreen ? 0 : 1;   // 0 = Fullscreen, 1 = Windowed
                displayModeDropdown.RefreshShownValue();
                displayModeDropdown.onValueChanged.AddListener(OnDisplayModeChanged);
            }

            if (windowedResRow != null) windowedResRow.SetActive(true);
            if (windowedResDropdown != null)
            {
                _winOptions = DisplaySettings.WindowedOptions();
                windowedResDropdown.onValueChanged.RemoveListener(OnWindowedResChanged);
                windowedResDropdown.ClearOptions();
                var labels = new List<string>();
                int sel = 0; var cur = DisplaySettings.WindowedResolution;
                for (int i = 0; i < _winOptions.Count; i++)
                {
                    labels.Add($"{_winOptions[i].x} × {_winOptions[i].y}");
                    if (_winOptions[i] == cur) sel = i;
                }
                windowedResDropdown.AddOptions(labels);
                windowedResDropdown.value = sel;
                windowedResDropdown.RefreshShownValue();
                windowedResDropdown.onValueChanged.AddListener(OnWindowedResChanged);
                windowedResDropdown.interactable = !DisplaySettings.IsFullscreen;   // sadece windowed'da anlamlı
            }
#endif
        }

        void OnDisplayModeChanged(int index)
        {
            if (_wiring) return;
            DisplaySettings.SetFullscreen(index == 0);   // index 0 = Fullscreen, 1 = Windowed
            if (windowedResDropdown != null) windowedResDropdown.interactable = !DisplaySettings.IsFullscreen;
        }

        void OnWindowedResChanged(int index)
        {
            if (_wiring) return;
            if (_winOptions != null && index >= 0 && index < _winOptions.Count)
                DisplaySettings.WindowedResolution = _winOptions[index];   // windowed'daysa canlı uygular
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
