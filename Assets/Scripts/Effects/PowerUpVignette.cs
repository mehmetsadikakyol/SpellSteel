using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ForgeOfMagic.Effects
{
    // Mythic kart sahaya inince "power-up" anı: arka karartma + vignette + merkezde sıcak altın radial parıltı + kısa flash.
    // Kamera shake ile BİRLİKTE tetiklenir (BoardController.ShakeForRarity, mythic dalı). Overlay runtime'da kurulur,
    // dokular prosedürel üretilir (art asset gerekmez). dim/vignette/flash full-screen; GLOW oynanan unit'in ekran
    // konumunu takip eder (Play'e geçilen focus RectTransform). Kendi ScreenSpaceOverlay canvas'ında (raycaster YOK)
    // → input'u bloklamaz, çözünürlükten bağımsız. Wiring: CameraShake ile aynı objeye ekle.
    public class PowerUpVignette : MonoBehaviour
    {
        public static PowerUpVignette Instance { get; private set; }

        public enum GlowBlend { Normal, Additive }   // Normal = yumuşak alfa; Additive = daha canlı/parlak

        [Header("Tepe alfalar (0..1)")]
        public float dimAlpha      = 0.5f;    // tüm ekranı karartan düz siyah katman
        public float vignetteAlpha = 0.85f;   // kenarları karartan radial vignette
        public float glowAlpha     = 0.8f;    // merkezdeki parıltı
        public float flashAlpha    = 0.4f;    // ilk ani parlama

        [Header("Glow ince ayar")]
        public Color     glowColor     = new Color(1f, 0.85f, 0.45f, 1f);   // parıltı rengi (sıcak altın)
        public GlowBlend glowBlend     = GlowBlend.Normal;                  // Additive = daha parlak power-up
        public float     glowSizeFactor = 1.5f;                             // glow çapı ≈ bu × ekran yüksekliği

        [Header("Süreler (sn)")]
        public float riseTime = 0.12f;
        public float holdTime = 0.25f;
        public float fallTime = 0.6f;

        Image _dim, _vignette, _glow, _flash;
        RectTransform _glowRT;
        GameObject _root;
        Coroutine _co;
        RectTransform _focus;
        Vector2 _lastGlow;
        bool _haveGlow;
        Material _additiveMat;
        static Sprite _white;

        void Awake()
        {
            Instance = this;
            Build();
            _root.SetActive(false);
        }

        // Mythic kart inince çağrılır. focus = oynanan minyonun RectTransform'u → glow onun ekran konumunu takip eder
        // (null → ekran ortası). focus yok olunca (uçan kart destroy) glow son konumda (indiği slotta) kalır.
        // Çalışırken tekrar gelirse baştan oynatır (zararsız).
        public void Play(RectTransform focus = null)
        {
            if (_root == null) Build();   // sahne değişiminde kök overlay yok olduysa yeniden kur
            _focus = focus;
            _haveGlow = false;
            _root.SetActive(true);
            _glow.material = glowBlend == GlowBlend.Additive ? AdditiveMaterial() : null;   // null → default UI (Normal)
            if (_co != null) StopCoroutine(_co);
            _co = StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            float rise = Mathf.Max(0.01f, riseTime), hold = Mathf.Max(0f, holdTime), fall = Mathf.Max(0.01f, fallTime);
            float total = rise + hold + fall, t = 0f;
            while (t < total)
            {
                t += Time.unscaledDeltaTime;
                float env = t < rise ? t / rise
                          : t < rise + hold ? 1f
                          : Mathf.Max(0f, 1f - (t - rise - hold) / fall);
                float eased = env * env * (3f - 2f * env);

                SetA(_dim, dimAlpha * eased);
                SetA(_vignette, vignetteAlpha * eased);
                UpdateGlowTransform();   // glow her frame oynanan unit'i (ya da son konumunu) takip eder
                float pulse = 1f + 0.12f * Mathf.Sin(t * 18f);   // tutma fazında parıltı hafif nabız atar
                _glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, Mathf.Clamp01(glowAlpha * eased * pulse));
                float flash = t < rise ? t / rise : Mathf.Max(0f, 1f - (t - rise) / (rise * 1.5f));
                SetA(_flash, flashAlpha * flash);
                yield return null;
            }
            SetA(_dim, 0f); SetA(_vignette, 0f); SetA(_glow, 0f); SetA(_flash, 0f);
            _root.SetActive(false);
            _co = null;
        }

        static void SetA(Image img, float a)
        {
            var c = img.color; c.a = Mathf.Clamp01(a); img.color = c;
        }

        void UpdateGlowTransform()
        {
            Vector2 gp;
            if (_focus != null)        { gp = ScreenOf(_focus); _lastGlow = gp; _haveGlow = true; }   // Unity: destroy olunca _focus == null (fake-null)
            else if (_haveGlow)        gp = _lastGlow;
            else                       gp = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float s = Screen.height * glowSizeFactor;
            _glowRT.sizeDelta = new Vector2(s, s);
            _glowRT.position  = new Vector3(gp.x, gp.y, 0f);   // overlay canvas (scaler yok) → .position = ekran pikseli
        }

        static Vector2 ScreenOf(RectTransform rt)
        {
            var c = rt.GetComponentInParent<Canvas>();
            Camera cam = (c != null && c.renderMode != RenderMode.ScreenSpaceOverlay) ? c.worldCamera : null;
            return RectTransformUtility.WorldToScreenPoint(cam, rt.position);
        }

        // Additive glow material'ı (Resources'taki custom UI shader'dan). Yüklenemezse null → Play Normal'e düşer.
        Material AdditiveMaterial()
        {
            if (_additiveMat == null)
            {
                var sh = Resources.Load<Shader>("ForgeOfMagicUIAdditive");
                if (sh != null) _additiveMat = new Material(sh);
            }
            return _additiveMat;
        }

        void Build()
        {
            _root = new GameObject("PowerUpOverlay");
            // Sahne KÖKÜNDE bırak (başka Canvas'ın ALTINA parent'lanmasın): nested canvas'ta Unity renderMode + sortingOrder'ı
            // yok sayar ve ekran-pikseli konumlandırma bozulur (glow hep merkeze düşer). Kök overlay her wiring'de doğru çalışır.
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode  = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;   // HUD dahil her şeyin üstünde

            _dim      = FullscreenImage(canvas.transform, "Dim",      Color.black,                      White());
            _vignette = FullscreenImage(canvas.transform, "Vignette", Color.white,                      VignetteSprite());
            _glow     = CenteredImage(canvas.transform,   "Glow",                                       GlowSprite());
            _glowRT   = _glow.rectTransform;
            _flash    = FullscreenImage(canvas.transform, "Flash",    new Color(1f, 0.95f, 0.8f),       White());
            SetA(_dim, 0f); SetA(_vignette, 0f); SetA(_glow, 0f); SetA(_flash, 0f);
        }

        static Image FullscreenImage(Transform parent, string name, Color color, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = color; img.sprite = sprite; img.raycastTarget = false;
            return img;
        }

        // Merkez-ankrajlı, konumu/boyutu runtime'da ayarlanan katman (glow: oynanan unit'e oturur).
        static Image CenteredImage(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            var img = go.GetComponent<Image>();
            img.color = Color.white; img.sprite = sprite; img.raycastTarget = false;
            return img;
        }

        // UI Image sprite'sız render ETMEZ → düz renkli katmanlar (dim/flash) için 1×1 beyaz sprite.
        static Sprite White()
        {
            if (_white == null)
            {
                var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                tex.SetPixel(0, 0, Color.white); tex.Apply();
                _white = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            }
            return _white;
        }

        // Merkezi şeffaf, kenarları/köşeleri siyah radial vignette.
        static Sprite VignetteSprite() =>
            RadialSprite(256, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 1f), 0.30f, 1.0f, 1.6f);

        // Beyaz alfa-maskesi (merkez opak → kenar şeffaf); renk Image.color (glowColor) ile verilir → Inspector'dan ayarlanır.
        static Sprite GlowSprite() =>
            RadialSprite(256, new Color(1f, 1f, 1f, 1f), new Color(1f, 1f, 1f, 0f), 0f, 0.62f, 1.5f);

        // Merkezden normalize uzaklık inner..outer arası t'ye maplenir (power ile eğrilir); renk+alfa center→edge lerp.
        static Sprite RadialSprite(int size, Color center, Color edge, float inner, float outer, float power)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = size / 2f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float t = Mathf.Pow(Mathf.Clamp01((d - inner) / Mathf.Max(0.0001f, outer - inner)), power);
                    px[y * size + x] = Color.Lerp(center, edge, t);
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
