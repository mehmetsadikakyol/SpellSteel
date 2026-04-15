using UnityEngine;
using UnityEngine.UI;

namespace ForgeOfMagic.Board
{
    public enum SaberPreset { Burning, Electric, Fusion, Haze, Neon, Patronus }

    /// <summary>
    /// Attaches a SaberBurning shader-driven glow to a minion card.
    /// Add this component to the MinionView GameObject (alongside MinionView).
    /// Assign the SaberBurning material and choose a preset in the inspector.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SaberGlowController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Material created from the ForgeOfMagic/SaberBurning shader")]
        public Material saberMaterial;

        [Header("Config")]
        public SaberPreset preset = SaberPreset.Burning;

        [Tooltip("Extra pixels on each side for the glow to extend beyond the card border")]
        public float glowPaddingPx = 28f;

        // ── Shader property IDs ───────────────────────────────────────────
        static readonly int ID_GlowColor      = Shader.PropertyToID("_GlowColor");
        static readonly int ID_GlowIntensity  = Shader.PropertyToID("_GlowIntensity");
        static readonly int ID_GlowRadius     = Shader.PropertyToID("_GlowRadius");
        static readonly int ID_GlowContrast   = Shader.PropertyToID("_GlowContrast");
        static readonly int ID_GlowBrightness = Shader.PropertyToID("_GlowBrightness");
        static readonly int ID_NoiseScale     = Shader.PropertyToID("_NoiseScale");
        static readonly int ID_NoiseSpeed     = Shader.PropertyToID("_NoiseSpeed");
        static readonly int ID_NoiseAR        = Shader.PropertyToID("_NoiseAR");
        static readonly int ID_GlowWindDir    = Shader.PropertyToID("_GlowWindDir");
        static readonly int ID_GlowDistAmt    = Shader.PropertyToID("_GlowDistAmt");
        static readonly int ID_CoreIntensity  = Shader.PropertyToID("_CoreIntensity");
        static readonly int ID_CoreRadius     = Shader.PropertyToID("_CoreRadius");
        static readonly int ID_CoreContrast   = Shader.PropertyToID("_CoreContrast");
        static readonly int ID_CoreNoiseScale = Shader.PropertyToID("_CoreNoiseScale");
        static readonly int ID_CoreNoiseSpeed = Shader.PropertyToID("_CoreNoiseSpeed");
        static readonly int ID_CoreNoiseAR    = Shader.PropertyToID("_CoreNoiseAR");
        static readonly int ID_CoreWindDir    = Shader.PropertyToID("_CoreWindDir");
        static readonly int ID_CoreDistAmt    = Shader.PropertyToID("_CoreDistAmt");
        static readonly int ID_PadU           = Shader.PropertyToID("_PadU");
        static readonly int ID_PadV           = Shader.PropertyToID("_PadV");
        static readonly int ID_Transparency   = Shader.PropertyToID("_Transparency");

        // ── Runtime ──────────────────────────────────────────────────────
        RectTransform _cardRT;
        RectTransform _glowRT;
        Image         _glowImage;
        Material      _matInstance;
        bool          _isActive;
        SaberPreset   _appliedPreset;

        // ─────────────────────────────────────────────────────────────────

        void Awake()
        {
            _cardRT = GetComponent<RectTransform>();
            BuildGlowImage();
        }

        void BuildGlowImage()
        {
            if (saberMaterial == null)
            {
                Debug.LogWarning("[SaberGlowController] No material assigned.");
                return;
            }

            var go             = new GameObject("SaberGlow");
            go.transform.SetParent(transform, false);

            _glowRT            = go.AddComponent<RectTransform>();
            _glowRT.pivot      = new Vector2(0.5f, 0.5f);
            _glowRT.anchorMin  = new Vector2(0.5f, 0.5f);
            _glowRT.anchorMax  = new Vector2(0.5f, 0.5f);
            _glowRT.anchoredPosition = Vector2.zero;

            _glowImage               = go.AddComponent<Image>();
            _matInstance             = Instantiate(saberMaterial);
            _glowImage.material      = _matInstance;
            _glowImage.color         = Color.white;
            _glowImage.raycastTarget = false;

            go.transform.SetSiblingIndex(0);

            _isActive = false;
            _glowImage.gameObject.SetActive(false);

            ApplyPreset(preset);
        }

        // ── Preset data ───────────────────────────────────────────────────

        void ApplyPreset(SaberPreset p)
        {
            if (_matInstance == null) return;
            _appliedPreset = p;

            switch (p)
            {
                case SaberPreset.Burning:
                    // Orange-red fire, high domain-warping, upward wind
                    // Source: SaberEffect.cpp fillPresetSpesificParams presets==0
                    _matInstance.SetColor (ID_GlowColor,      new Color(1f, 0.4f, 0f, 1f));   // #FF6600
                    _matInstance.SetFloat (ID_GlowIntensity,  9.55f);
                    _matInstance.SetFloat (ID_GlowRadius,     0.042f);
                    _matInstance.SetFloat (ID_GlowContrast,   4.89f);
                    _matInstance.SetFloat (ID_GlowBrightness, 0.65f);
                    _matInstance.SetFloat (ID_NoiseScale,     9.27f);
                    _matInstance.SetFloat (ID_NoiseSpeed,     0.40f);
                    _matInstance.SetFloat (ID_NoiseAR,        1.37f);
                    _matInstance.SetVector(ID_GlowWindDir,    new Vector4(0f, 1.03f, 0f, 0f));
                    _matInstance.SetFloat (ID_GlowDistAmt,    0.06f);
                    _matInstance.SetFloat (ID_CoreIntensity,  15.10f);
                    _matInstance.SetFloat (ID_CoreRadius,     0.007f);
                    _matInstance.SetFloat (ID_CoreContrast,   6.28f);
                    _matInstance.SetFloat (ID_CoreNoiseScale, 32.5f);
                    _matInstance.SetFloat (ID_CoreNoiseSpeed, 0.0049f);
                    _matInstance.SetFloat (ID_CoreNoiseAR,    1.26f);
                    _matInstance.SetVector(ID_CoreWindDir,    new Vector4(0.918f, 0.94f, 0f, 0f));
                    _matInstance.SetFloat (ID_CoreDistAmt,    0.018f);
                    break;

                case SaberPreset.Electric:
                    // Cyan-blue lightning, tight sharp core, minimal outer glow, high-freq noise
                    // Source: SaberEffect.cpp fillPresetSpesificParams presets==1
                    _matInstance.SetColor (ID_GlowColor,      new Color(0.004f, 0.706f, 1f, 1f)); // #01B4FF
                    _matInstance.SetFloat (ID_GlowIntensity,  23.11f);
                    _matInstance.SetFloat (ID_GlowRadius,     0.055f);
                    _matInstance.SetFloat (ID_GlowContrast,   2.25f);
                    _matInstance.SetFloat (ID_GlowBrightness, 0.18f);  // orig=0, tweaked slightly visible
                    _matInstance.SetFloat (ID_NoiseScale,     38.93f); // high-freq = jittery electric
                    _matInstance.SetFloat (ID_NoiseSpeed,     0.055f);
                    _matInstance.SetFloat (ID_NoiseAR,        0.983f);
                    _matInstance.SetVector(ID_GlowWindDir,    new Vector4(0f, 1.032f, 0f, 0f));
                    _matInstance.SetFloat (ID_GlowDistAmt,    0.012f);
                    _matInstance.SetFloat (ID_CoreIntensity,  18.34f);
                    _matInstance.SetFloat (ID_CoreRadius,     0.007f);
                    _matInstance.SetFloat (ID_CoreContrast,   7.39f);
                    _matInstance.SetFloat (ID_CoreNoiseScale, 69.29f);
                    _matInstance.SetFloat (ID_CoreNoiseSpeed, 0.0018f);
                    _matInstance.SetFloat (ID_CoreNoiseAR,    1.013f);
                    _matInstance.SetVector(ID_CoreWindDir,    new Vector4(0.9187f, 0.9401f, 0f, 0f));
                    _matInstance.SetFloat (ID_CoreDistAmt,    0.006f);
                    break;

                case SaberPreset.Fusion:
                    // Warm amber-orange, medium distortion, downward wind, balanced glow+core
                    // Source: SaberEffect.cpp fillPresetSpesificParams presets==2
                    _matInstance.SetColor (ID_GlowColor,      new Color(1f, 0.612f, 0f, 1f));    // #FF9C00
                    _matInstance.SetFloat (ID_GlowIntensity,  3.42f);
                    _matInstance.SetFloat (ID_GlowRadius,     0.10f);
                    _matInstance.SetFloat (ID_GlowContrast,   3.98f);
                    _matInstance.SetFloat (ID_GlowBrightness, 0.72f);
                    _matInstance.SetFloat (ID_NoiseScale,     12.19f);
                    _matInstance.SetFloat (ID_NoiseSpeed,     0.169f);
                    _matInstance.SetFloat (ID_NoiseAR,        1.047f);
                    _matInstance.SetVector(ID_GlowWindDir,    new Vector4(0f, -0.771f, 0f, 0f)); // downward
                    _matInstance.SetFloat (ID_GlowDistAmt,    0.04f);
                    _matInstance.SetFloat (ID_CoreIntensity,  18.34f);
                    _matInstance.SetFloat (ID_CoreRadius,     0.018f);
                    _matInstance.SetFloat (ID_CoreContrast,   1.68f);  // softer core than electric
                    _matInstance.SetFloat (ID_CoreNoiseScale, 100f);
                    _matInstance.SetFloat (ID_CoreNoiseSpeed, 0.0005f);
                    _matInstance.SetFloat (ID_CoreNoiseAR,    1.013f);
                    _matInstance.SetVector(ID_CoreWindDir,    new Vector4(0.9187f, 0.9401f, 0f, 0f));
                    _matInstance.SetFloat (ID_CoreDistAmt,    0.002f);
                    break;

                case SaberPreset.Haze:
                    // Soft cyan-blue atmospheric mist, wide diffuse glow, very low contrast
                    // Source: SaberEffect.cpp fillPresetSpesificParams presets==3
                    _matInstance.SetColor (ID_GlowColor,      new Color(0f, 0.8f, 1f, 1f));      // #00CCFF
                    _matInstance.SetFloat (ID_GlowIntensity,  8.74f);
                    _matInstance.SetFloat (ID_GlowRadius,     0.14f);  // very wide glow
                    _matInstance.SetFloat (ID_GlowContrast,   1.26f);  // very soft/diffuse
                    _matInstance.SetFloat (ID_GlowBrightness, 0.13f);
                    _matInstance.SetFloat (ID_NoiseScale,     2.49f);  // very low freq = large clouds
                    _matInstance.SetFloat (ID_NoiseSpeed,     0.452f);
                    _matInstance.SetFloat (ID_NoiseAR,        1.002f);
                    _matInstance.SetVector(ID_GlowWindDir,    new Vector4(0f, 0.088f, 0f, 0f));  // barely moving
                    _matInstance.SetFloat (ID_GlowDistAmt,    0.08f);  // high but soft (fbm type in orig)
                    _matInstance.SetFloat (ID_CoreIntensity,  18.34f);
                    _matInstance.SetFloat (ID_CoreRadius,     0.005f);
                    _matInstance.SetFloat (ID_CoreContrast,   1.21f);
                    _matInstance.SetFloat (ID_CoreNoiseScale, 56.68f);
                    _matInstance.SetFloat (ID_CoreNoiseSpeed, 0.0005f);
                    _matInstance.SetFloat (ID_CoreNoiseAR,    1.013f);
                    _matInstance.SetVector(ID_CoreWindDir,    new Vector4(0.9187f, 0.9401f, 0f, 0f));
                    _matInstance.SetFloat (ID_CoreDistAmt,    0.0f);   // no core distortion
                    break;

                case SaberPreset.Neon:
                    // Hot pink/magenta, clean smooth border, NO noise distortion (noiseComplexity=0)
                    // Very high brightness, crisp glow — classic neon sign look
                    // Source: SaberEffect.cpp fillPresetSpesificParams presets==4
                    _matInstance.SetColor (ID_GlowColor,      new Color(1f, 0f, 0.424f, 1f));    // #FF006C
                    _matInstance.SetFloat (ID_GlowIntensity,  1.90f);
                    _matInstance.SetFloat (ID_GlowRadius,     0.12f);
                    _matInstance.SetFloat (ID_GlowContrast,   4.49f);
                    _matInstance.SetFloat (ID_GlowBrightness, 1.84f);  // brightest of all presets
                    _matInstance.SetFloat (ID_NoiseScale,     12.19f);
                    _matInstance.SetFloat (ID_NoiseSpeed,     0.169f);
                    _matInstance.SetFloat (ID_NoiseAR,        1.047f);
                    _matInstance.SetVector(ID_GlowWindDir,    new Vector4(0f, -0.771f, 0f, 0f));
                    _matInstance.SetFloat (ID_GlowDistAmt,    0.0f);   // noiseComplexity=0 → no distortion
                    _matInstance.SetFloat (ID_CoreIntensity,  18.34f);
                    _matInstance.SetFloat (ID_CoreRadius,     0.010f);
                    _matInstance.SetFloat (ID_CoreContrast,   6.55f);
                    _matInstance.SetFloat (ID_CoreNoiseScale, 100f);
                    _matInstance.SetFloat (ID_CoreNoiseSpeed, 0.0005f);
                    _matInstance.SetFloat (ID_CoreNoiseAR,    1.013f);
                    _matInstance.SetVector(ID_CoreWindDir,    new Vector4(0.9187f, 0.9401f, 0f, 0f));
                    _matInstance.SetFloat (ID_CoreDistAmt,    0.0f);   // noiseComplexity=0 → no distortion
                    break;

                case SaberPreset.Patronus:
                    // Soft teal/ghost-blue, wide diffuse halo, very low contrast = ethereal mist
                    // Source: SaberEffect.cpp fillPresetSpesificParams presets==5
                    _matInstance.SetColor (ID_GlowColor,      new Color(0.455f, 0.710f, 0.702f, 1f)); // #74B5B3
                    _matInstance.SetFloat (ID_GlowIntensity,  11.39f);
                    _matInstance.SetFloat (ID_GlowRadius,     0.11f);
                    _matInstance.SetFloat (ID_GlowContrast,   1.31f);  // very diffuse like a ghost
                    _matInstance.SetFloat (ID_GlowBrightness, 0.38f);
                    _matInstance.SetFloat (ID_NoiseScale,     12.38f);
                    _matInstance.SetFloat (ID_NoiseSpeed,     0.179f);
                    _matInstance.SetFloat (ID_NoiseAR,        1.002f);
                    _matInstance.SetVector(ID_GlowWindDir,    new Vector4(0f, -0.771f, 0f, 0f));
                    _matInstance.SetFloat (ID_GlowDistAmt,    0.01f);  // very low (5 raw in original)
                    _matInstance.SetFloat (ID_CoreIntensity,  18.34f);
                    _matInstance.SetFloat (ID_CoreRadius,     0.016f);
                    _matInstance.SetFloat (ID_CoreContrast,   1.21f);
                    _matInstance.SetFloat (ID_CoreNoiseScale, 56.68f);
                    _matInstance.SetFloat (ID_CoreNoiseSpeed, 0.0005f);
                    _matInstance.SetFloat (ID_CoreNoiseAR,    1.013f);
                    _matInstance.SetVector(ID_CoreWindDir,    new Vector4(0.9187f, 0.9401f, 0f, 0f));
                    _matInstance.SetFloat (ID_CoreDistAmt,    0.0f);   // no core distortion
                    break;
            }
        }

        // ── Size management ───────────────────────────────────────────────

        void UpdateGlowSize()
        {
            if (_glowRT == null || _matInstance == null) return;
            var  cardSize = _cardRT.rect.size;
            var  glowSize = cardSize + Vector2.one * (glowPaddingPx * 2f);
            _glowRT.sizeDelta = glowSize;
            _matInstance.SetFloat(ID_PadU, glowPaddingPx / glowSize.x);
            _matInstance.SetFloat(ID_PadV, glowPaddingPx / glowSize.y);
        }

        void LateUpdate()
        {
            if (!_isActive || _glowRT == null) return;
            var expected = _cardRT.rect.size + Vector2.one * (glowPaddingPx * 2f);
            if (_glowRT.sizeDelta != expected) UpdateGlowSize();
        }

        // ── Public API ────────────────────────────────────────────────────

        public void SetActive(bool active)
        {
            _isActive = active;
            if (_glowImage == null) return;
            if (active) { UpdateGlowSize(); _glowImage.gameObject.SetActive(true); }
            else        { _glowImage.gameObject.SetActive(false); }
        }

        public void SetPreset(SaberPreset p)
        {
            preset = p;
            ApplyPreset(p);
        }

        public bool IsActive => _isActive;

        void OnDestroy()
        {
            if (_matInstance != null) Destroy(_matInstance);
        }
    }
}
