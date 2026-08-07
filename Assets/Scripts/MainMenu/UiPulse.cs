using UnityEngine;

namespace ForgeOfMagic.MainMenu
{
    // Kod tabanlı "yanıp sönme"/pulse — bu objeyi (ör. Claim butonu) ölçek ve/veya alfa olarak yumuşak pulse eder.
    // Bağımsız, saber gerektirmez. Obje AKTİF olduğu sürece çalışır (Claim butonu zaten sadece alınabilirken aktif).
    // End Turn saber blink'iyle aynı cosine ease-in-out (0→1→0 yumuşak).
    public class UiPulse : MonoBehaviour
    {
        [Tooltip("Tam pulse/saniye (0→1→0). Küçük = yavaş.")]
        public float speed = 1.2f;

        [Header("Ölçek pulse")]
        public bool  pulseScale = true;
        [Tooltip("En küçük ölçek çarpanı (obje editördeki ölçeğine göre).")]
        public float scaleMin = 1.0f;
        [Tooltip("En büyük ölçek çarpanı.")]
        public float scaleMax = 1.08f;

        [Header("Alfa pulse (CanvasGroup gerekir)")]
        public bool        pulseAlpha = false;
        public CanvasGroup canvasGroup;
        [Range(0f, 1f)] public float alphaMin = 0.55f;
        [Range(0f, 1f)] public float alphaMax = 1f;

        Vector3 _baseScale;

        void Awake()
        {
            _baseScale = transform.localScale;
            if (pulseAlpha && canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        }

        void OnDisable()
        {
            // kapanınca baz duruma dön (donmuş ara değer kalmasın)
            transform.localScale = _baseScale;
            if (canvasGroup != null) canvasGroup.alpha = alphaMax;
        }

        void Update()
        {
            float phase = (Time.unscaledTime * speed) % 1f;
            float t     = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);   // 0→1→0 ease-in-out (End Turn blink ile aynı)
            if (pulseScale)                          transform.localScale = _baseScale * Mathf.Lerp(scaleMin, scaleMax, t);
            if (pulseAlpha && canvasGroup != null)   canvasGroup.alpha    = Mathf.Lerp(alphaMin, alphaMax, t);
        }
    }
}
