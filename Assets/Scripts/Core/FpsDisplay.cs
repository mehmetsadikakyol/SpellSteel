using UnityEngine;

namespace ForgeOfMagic.Core
{
    // Performans ölçümü için basit FPS / frame-time overlay. OnGUI ile çizer → ayrı UI/Canvas kurulumu GEREKMEZ,
    // sadece bu bileşeni bir GameObject'e ekle. Inspector'dan bileşenin enable kutusuyla VEYA 'show' ile aç/kapat
    // (runtime'da da çevrilebilir). Font ekran yüksekliğine göre ölçeklenir → mobilde okunur. 'worst' = son 1 sn
    // içindeki EN KÖTÜ (en düşük) anlık FPS → animasyon takılmalarını/hitch'leri yakalamak için. Release'de kapat.
    // NOT: metin saniyede ~4 kez üretilir (her frame string allocate ETMEZ) → tool'un kendi GC'si ölçümü bozmasın.
    [DisallowMultipleComponent]
    public class FpsDisplay : MonoBehaviour
    {
        [Tooltip("Overlay'i göster/gizle. Bileşeni disable etmekle aynı ama runtime'da da çevrilebilir.")]
        public bool  show = true;
        [Tooltip("FPS yumuşatma süresi (sn). Büyük = daha stabil sayı, küçük = daha tepkisel.")]
        public float smoothing = 0.5f;
        [Tooltip("Köşe: 0=sol-üst, 1=sağ-üst, 2=sol-alt, 3=sağ-alt.")]
        [Range(0, 3)] public int corner = 1;
        [Tooltip("Font boyutu = ekran yüksekliği × bu oran (mobil-okunur). 0.028 ≈ %2.8.")]
        public float fontScale = 0.028f;

        float      _smoothFps;
        float      _worst = float.MaxValue;   // bu pencerenin en düşük anlık FPS'i
        float      _worstTimer;
        float      _textTimer;
        GUIStyle   _style;
        readonly GUIContent _content = new GUIContent(" ");

        void OnEnable() { _smoothFps = 0f; _worst = float.MaxValue; _worstTimer = 0f; _textTimer = 1f; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            float fps = 1f / dt;
            float k   = smoothing > 0f ? Mathf.Clamp01(dt / smoothing) : 1f;
            _smoothFps = _smoothFps <= 0f ? fps : Mathf.Lerp(_smoothFps, fps, k);

            if (fps < _worst) _worst = fps;
            _worstTimer += dt;
            if (_worstTimer >= 1f) { _worst = fps; _worstTimer = 0f; }   // pencereyi saniyede bir sıfırla

            _textTimer += dt;
            if (_textTimer >= 0.25f)
            {
                _textTimer = 0f;
                _content.text = $"{_smoothFps:F0} FPS   {1000f / Mathf.Max(1f, _smoothFps):F1} ms   worst {_worst:F0}";
            }
        }

        void OnGUI()
        {
            if (!show) return;

            int fontSize = Mathf.Max(10, Mathf.RoundToInt(Screen.height * fontScale));
            if (_style == null) _style = new GUIStyle();
            _style.fontSize         = fontSize;
            _style.fontStyle        = FontStyle.Bold;
            _style.normal.textColor = _smoothFps >= 55f ? Color.green : _smoothFps >= 30f ? Color.yellow : Color.red;

            Vector2 size = _style.CalcSize(_content);
            float   pad  = fontSize * 0.4f;
            float   x    = (corner == 1 || corner == 3) ? Screen.width  - size.x - pad : pad;
            float   y    = (corner == 2 || corner == 3) ? Screen.height - size.y - pad : pad;

            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(new Rect(x - pad * 0.5f, y - pad * 0.25f, size.x + pad, size.y + pad * 0.5f), Texture2D.whiteTexture);
            GUI.color = prev;
            GUI.Label(new Rect(x, y, size.x, size.y), _content, _style);
        }
    }
}
