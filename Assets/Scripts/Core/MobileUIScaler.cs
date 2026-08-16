using UnityEngine;

namespace ForgeOfMagic.Core
{
    // Mobil (Android/iOS) UI ölçekleme. Bu element'in localScale'ini verilen değere set eder → element VE altındaki
    // TÜM hiyerarşi (metin/font, buton, dropdown, slider, spacing…) orantılı büyür. Tek tek font/size ayarı GEREKMEZ.
    // Desktop (Windows/Mac standalone), WebGL ve EDİTÖR'de HİÇBİR etkisi yoktur → masaüstü tasarımı olduğu gibi kalır.
    //
    // Kullanım: mobilde küçük kalan bir UI element'ine ekle (ör. Settings paneli, End Turn butonu, Language dropdown
    // container'ı), Scale'i Inspector'dan gir (1 = değişiklik yok, 1.25 = %25 büyüt).
    //
    // NOT (pivot): localScale pivot etrafında büyütür. Ortalı paneller (pivot=center, anchor=center) temiz kalır
    // (merkezde büyür). Kenara sabitli element'ler (ör. köşedeki End Turn) pivot/anchor yönünde büyür — modest
    // ölçeklerde (≤1.3) sorun olmaz. Bir element ekrandan taşarsa scale'i düşür VEYA bir iç container'a uygula.
    [DisallowMultipleComponent]
    public class MobileUIScaler : MonoBehaviour
    {
        [Tooltip("Mobilde uygulanacak ölçek. 1 = değişiklik yok, 1.25 = %25 büyüt. Desktop/WebGL/editörde etkisiz.")]
        [Min(0.1f)] public float scale = 1.25f;

        void Awake()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            // Mutlak set (çarpma değil) → tekrar çağrılsa bile birikmez (idempotent).
            transform.localScale = new Vector3(scale, scale, 1f);
#endif
        }
    }
}
