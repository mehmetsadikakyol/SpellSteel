using UnityEngine;
using UnityEngine.UI;
using TMPro;
// UnityEngine.AudioSettings ile çakışmayı önlemek için alias (ikisi de 'AudioSettings' adında).
using AudioSettings = ForgeOfMagic.Core.AudioSettings;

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

        bool _wiring;   // slider'ları koddan set ederken onValueChanged geri-tetiklemesini yok say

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

            _wiring = false;
            UpdateLabels();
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
