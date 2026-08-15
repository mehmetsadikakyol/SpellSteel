using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ForgeOfMagic.MainMenu
{
    // Menü butonları için tek noktadan: bir butona tıklanınca
    //   (1) click sesi çalar,
    //   (2) EventSystem seçimini temizler → buton "Selected" highlight'ında TAKILI KALMAZ (ör. Sign Up düğmesi).
    // MainMenuScene'e tek bir GameObject olarak eklenir; sahnedeki tüm butonları (gizli panellerdekiler dahil)
    // otomatik hook'lar — her butona ayrı component/elle bağlama GEREKMEZ.
    public class UISoundManager : MonoBehaviour
    {
        public static UISoundManager Instance { get; private set; }

        [Tooltip("Boşsa Resources/ButtonClick yüklenir.")]
        public AudioClip buttonClickClip;
        [Range(0f, 1f)] public float volume = 0.7f;

        AudioSource _src;

        void Awake() { Instance = this; }

        // Runtime'da oluşturulan butonlar (deck-builder kartları gibi) Start'taki oto-hook'a yakalanmaz;
        // onlar için bu çağrılır — menü click sesini çalar.
        public void PlayClick()
        {
            if (buttonClickClip != null && _src != null) _src.PlayOneShot(buttonClickClip, volume);
        }

        // Menü SFX kanalından rastgele bir clip çal (ör. gold satın alma başarı sesi). _src SFX seviyesine bağlı.
        // clip null ise sessiz (güvenli). _src Start'ta oluşur → çok erken çağrıda no-op.
        public void PlayClip(AudioClip clip)
        {
            if (clip != null && _src != null) _src.PlayOneShot(clip, volume);
        }

        void Start()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            ForgeOfMagic.Core.AudioSettings.RegisterSfx(_src);   // menü click sesi → SFX seviyesine bağlı
            if (buttonClickClip == null) buttonClickClip = Resources.Load<AudioClip>("ButtonClick");

            // Sahnedeki TÜM butonlar — başlangıçta gizli panellerdekiler (login/register) dahil.
            var buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var b in buttons)
                b.onClick.AddListener(OnAnyButtonClick);
        }

        // Buton click event'i sırasında çalışır (kullanıcı jesti → WebGL'de ses anında çalar, autoplay engeli yok).
        void OnAnyButtonClick()
        {
            if (buttonClickClip != null && _src != null) _src.PlayOneShot(buttonClickClip, volume);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
