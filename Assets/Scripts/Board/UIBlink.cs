using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ForgeOfMagic.Board
{
    // Aktifken hedef Graphic'in alpha'sını yumuşak (sin) nabız gibi yakıp-söndürür. Connection-problem panelindeki
    // WiFi ikonuna ekle → panel açılınca (OnEnable) otomatik başlar, kapanınca (OnDisable) durur ve görünür bırakır.
    // "Reconnect otomatik deneniyor" hissi için — period BÜYÜK = daha yavaş nabız.
    [RequireComponent(typeof(Graphic))]
    public class UIBlink : MonoBehaviour
    {
        [Range(0f, 1f)] public float minAlpha = 0.3f;
        [Range(0f, 1f)] public float maxAlpha = 1f;
        public float period = 1.4f;   // bir tam yak-söndür döngüsü (s). Büyüt → yavaşlar.

        Graphic _g;

        void Awake() => _g = GetComponent<Graphic>();

        void OnEnable()
        {
            if (_g == null) _g = GetComponent<Graphic>();
            StartCoroutine(Blink());
        }

        void OnDisable()
        {
            StopAllCoroutines();
            SetAlpha(maxAlpha);   // panel tekrar açılana kadar tam görünür kalsın
        }

        IEnumerator Blink()
        {
            float t = 0f;
            float p = Mathf.Max(0.05f, period);
            while (true)
            {
                t += Time.unscaledDeltaTime;   // timeScale 0 olsa bile çalışsın
                float u = Mathf.Sin(t / p * Mathf.PI * 2f) * 0.5f + 0.5f;   // 0..1..0 yumuşak
                SetAlpha(Mathf.Lerp(minAlpha, maxAlpha, u));
                yield return null;
            }
        }

        void SetAlpha(float a)
        {
            if (_g == null) return;
            var c = _g.color; c.a = a; _g.color = c;
        }
    }
}
