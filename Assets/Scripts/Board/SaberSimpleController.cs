using UnityEngine;
using UnityEngine.UI;

namespace ForgeOfMagic.Board
{
    public enum GlowBlendMode { Normal, Additive }

    /// <summary>
    /// Single-pass saber glow — simpler alternative to SaberGlowController.
    /// No RenderTextures. Attach to MinionView/HeroView, assign saberSimpleMaterial.
    /// The material must use the ForgeOfMagic/SaberSimple shader.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SaberSimpleController : MonoBehaviour
    {
        // ── Inspector ────────────────────────────────────────────────────
        [Header("References")]
        public Material saberSimpleMaterial;
        /// <summary>
        /// Assign your card frame sprite here. The glow will follow its alpha outline.
        /// Leave empty to fall back to rectangle glow.
        /// </summary>
        public Sprite cardFrame;

        [Header("Layout")]
        // Positive → glow extends outside card border.  Negative → glow moves inside.
        // X = horizontal, Y = vertical. Independent control.
        public float paddingX = 28f;
        public float paddingY = 28f;

        [Header("Blend Mode")]
        public GlowBlendMode blendMode = GlowBlendMode.Normal;

        [Header("Color")]
        public Color glowColor      = new Color(1f, 0.4f, 0f);
        public Color secondaryColor = new Color(1f, 0.4f, 0f); // same = no gradient

        [Header("Core (thin bright ring)")]
        [Range(0f, 30f)]  public float coreIntensity = 15f;
        [Range(0.001f, 0.15f)] public float coreRadius = 0.012f;
        [Range(0.5f, 12f)] public float coreContrast = 6.28f;

        [Header("Glow (wide soft halo)")]
        [Range(0f, 30f)]  public float glowIntensity = 9.5f;
        [Range(0.01f, 0.4f)] public float glowRadius = 0.08f;
        [Range(0.5f, 12f)] public float glowContrast = 4.89f;
        [Range(0f, 5f)]   public float glowBrightness = 0.65f;

        [Header("Noise")]
        [Range(0, 4)]     public int   noiseType = 2;   // 0=none  1=fbm  2=pattern  3=turbulence  4=ripple
        [Range(0f, 0.3f)] public float noiseAmount = 0.06f;
        [Range(0f, 3f)]   public float noiseSpeed = 0.4f;
        [Range(1f, 20f)]  public float noiseScale = 9.0f;
        public Vector2 windDir = new Vector2(0f, 1.03f);

        // ── Shader property IDs ───────────────────────────────────────────
        static readonly int ID_SrcBlend       = Shader.PropertyToID("_SrcBlend");
        static readonly int ID_DstBlend       = Shader.PropertyToID("_DstBlend");
        static readonly int ID_GlowColor      = Shader.PropertyToID("_GlowColor");
        static readonly int ID_SecondaryColor = Shader.PropertyToID("_SecondaryColor");
        static readonly int ID_CoreIntensity  = Shader.PropertyToID("_CoreIntensity");
        static readonly int ID_CoreRadius     = Shader.PropertyToID("_CoreRadius");
        static readonly int ID_CoreContrast   = Shader.PropertyToID("_CoreContrast");
        static readonly int ID_GlowIntensity  = Shader.PropertyToID("_GlowIntensity");
        static readonly int ID_GlowRadius     = Shader.PropertyToID("_GlowRadius");
        static readonly int ID_GlowContrast   = Shader.PropertyToID("_GlowContrast");
        static readonly int ID_GlowBrightness = Shader.PropertyToID("_GlowBrightness");
        static readonly int ID_NoiseType      = Shader.PropertyToID("_NoiseType");
        static readonly int ID_NoiseAmount    = Shader.PropertyToID("_NoiseAmount");
        static readonly int ID_NoiseSpeed     = Shader.PropertyToID("_NoiseSpeed");
        static readonly int ID_NoiseScale     = Shader.PropertyToID("_NoiseScale");
        static readonly int ID_WindDir        = Shader.PropertyToID("_WindDir");
        static readonly int ID_PadU           = Shader.PropertyToID("_PadU");
        static readonly int ID_PadV           = Shader.PropertyToID("_PadV");
        static readonly int ID_CardTex        = Shader.PropertyToID("_CardTex");

        // ── Runtime ──────────────────────────────────────────────────────
        RectTransform _cardRT;
        RectTransform _glowRT;
        Image         _glowImage;
        Material      _mat;
        Vector2       _lastCardSize   = Vector2.one * -1f;
        bool          _isActive;
        GlowBlendMode _lastBlendMode  = (GlowBlendMode)(-1);

        // ─────────────────────────────────────────────────────────────────

        void Awake()
        {
            _cardRT = GetComponent<RectTransform>();
            if (saberSimpleMaterial == null)
            {
                Debug.LogWarning("[SaberSimple] No material assigned.");
                return;
            }
            _mat = Instantiate(saberSimpleMaterial);

            if (cardFrame != null)
                _mat.SetTexture(ID_CardTex, cardFrame.texture);

            var go = new GameObject("SaberGlowSimple");
            go.transform.SetParent(transform, false);
            go.transform.SetSiblingIndex(0);    // render behind card content

            _glowRT              = go.AddComponent<RectTransform>();
            _glowRT.pivot        = new Vector2(0.5f, 0.5f);
            _glowRT.anchorMin    = new Vector2(0.5f, 0.5f);
            _glowRT.anchorMax    = new Vector2(0.5f, 0.5f);
            _glowRT.anchoredPosition = Vector2.zero;

            _glowImage               = go.AddComponent<Image>();
            _glowImage.material      = _mat;
            _glowImage.raycastTarget = false;
            _glowImage.maskable      = false;   // don't clip to parent RectMask2D
            _glowImage.color         = Color.white;
            go.SetActive(false);
        }

        void LateUpdate()
        {
            if (_mat == null || _glowImage == null) return;

            // SetActive, _glowImage henüz oluşmadan çağrılmış olabilir — her frame sync et
            if (_glowImage.gameObject.activeSelf != _isActive)
                _glowImage.gameObject.SetActive(_isActive);

            if (!_isActive) return;

            var cardSize = _cardRT.rect.size;

            // Overlay margin: always extends enough to show outward glow.
            // Base 28px so the overlay has room even when padding is 0 or negative.
            const float kBase = 28f;
            float marginX = Mathf.Max(paddingX, 0f) + kBase;
            float marginY = Mathf.Max(paddingY, 0f) + kBase;
            var glowSize = new Vector2(cardSize.x + marginX * 2f, cardSize.y + marginY * 2f);

            if (_lastCardSize != cardSize)
            {
                _lastCardSize     = cardSize;
                _glowRT.sizeDelta = glowSize;

                // padU/padV: fraction of glow UV that sits "outside" the card border.
                // paddingX=0  → border exactly at card edge (margin/glowW from edge).
                // paddingX>0  → border shifts outward (padU shrinks).
                // paddingX<0  → border shifts inward  (padU grows).
                float padU = Mathf.Clamp((marginX - paddingX) / Mathf.Max(glowSize.x, 1f), 0.01f, 0.49f);
                float padV = Mathf.Clamp((marginY - paddingY) / Mathf.Max(glowSize.y, 1f), 0.01f, 0.49f);
                _mat.SetFloat(ID_PadU, padU);
                _mat.SetFloat(ID_PadV, padV);
            }

            if (blendMode != _lastBlendMode)
            {
                _lastBlendMode = blendMode;
                // Additive: SrcAlpha(5) + One(1) — bright on dark, invisible on bright
                // Normal:   SrcAlpha(5) + OneMinusSrcAlpha(10) — visible on any background
                _mat.SetFloat(ID_SrcBlend, 5f);
                _mat.SetFloat(ID_DstBlend, blendMode == GlowBlendMode.Additive ? 1f : 10f);
            }

            _mat.SetColor(ID_GlowColor,      glowColor);
            _mat.SetColor(ID_SecondaryColor, secondaryColor);
            _mat.SetFloat(ID_CoreIntensity,  coreIntensity);
            _mat.SetFloat(ID_CoreRadius,     coreRadius);
            _mat.SetFloat(ID_CoreContrast,   coreContrast);
            _mat.SetFloat(ID_GlowIntensity,  glowIntensity);
            _mat.SetFloat(ID_GlowRadius,     glowRadius);
            _mat.SetFloat(ID_GlowContrast,   glowContrast);
            _mat.SetFloat(ID_GlowBrightness, glowBrightness);
            _mat.SetFloat(ID_NoiseType,      noiseType);
            _mat.SetFloat(ID_NoiseAmount,    noiseAmount);
            _mat.SetFloat(ID_NoiseSpeed,     noiseSpeed);
            _mat.SetFloat(ID_NoiseScale,     noiseScale);
            _mat.SetVector(ID_WindDir, new Vector4(windDir.x, windDir.y, 0, 0));
        }

        // ── Public API ────────────────────────────────────────────────────

        public void SetActive(bool active)
        {
            _isActive = active;
            if (_glowImage == null) return;
            _glowImage.gameObject.SetActive(active);
            if (active) _lastCardSize = Vector2.one * -1f; // force padU/padV recalc
        }

        public void SetGlowAlpha(float a)
        {
            if (_glowImage == null) return;
            var c = _glowImage.color;
            _glowImage.color = new Color(c.r, c.g, c.b, a);
        }

        /// <summary>Quick preset loader — call after SetActive(true) if desired.</summary>
        /// <summary>Set card frame texture at runtime (e.g. after loading a new card).</summary>
        public void SetCardFrame(Sprite sprite)
        {
            cardFrame = sprite;
            if (_mat != null && sprite != null)
                _mat.SetTexture(ID_CardTex, sprite.texture);
        }

        public void ApplyReadyToAttackPreset()
        {
            glowColor      = new Color(0.118f, 1f, 0.122f);
            secondaryColor = new Color(0f, 1f, 0.851f);
            coreIntensity  = 7.3f;  coreRadius  = 0.014f; coreContrast  = 9.1f;
            glowIntensity  = 2.4f;  glowRadius  = 0.05f;  glowContrast  = 2.3f;
            glowBrightness = 1f;
            noiseType = 4; noiseAmount = 0.168f; noiseSpeed = 0.81f;
            noiseScale = 12.6f; windDir = new Vector2(0.5f, -0.7f);
        }

        public void ApplyHeroAttackablePreset()
        {
            glowColor      = new Color(0.098f, 0.404f, 1f);
            secondaryColor = new Color(0.376f, 0.129f, 0.706f);
            coreIntensity  = 30f;   coreRadius  = 0.009f; coreContrast  = 2f;
            glowIntensity  = 12.4f; glowRadius  = 0.07f;  glowContrast  = 4.89f;
            glowBrightness = 1f;
            noiseType = 3; noiseAmount = 0.149f; noiseSpeed = 0.48f;
            noiseScale = 15.7f; windDir = new Vector2(0.1f, -0.2f);
        }

        public void ApplyMinionAttackablePreset()
        {
            glowColor      = new Color(1f, 0.15f, 0.05f);
            secondaryColor = new Color(0.5f, 0f, 0f);
            coreIntensity  = 1.4f;  coreRadius  = 0.029f; coreContrast  = 1.1f;
            glowIntensity  = 30f;   glowRadius  = 0.112f; glowContrast  = 4.4f;
            glowBrightness = 0.784f;
            noiseType = 1; noiseAmount = 0.086f; noiseSpeed = 0.19f;
            noiseScale = 10.1f; windDir = new Vector2(0.2f, 0.7f);
        }

        public void ApplyMinionSelectedPreset()
        {
            glowColor      = new Color(1f, 0.85f, 0f);
            secondaryColor = new Color(1f, 0.45f, 0f);
            coreIntensity  = 0.8f;  coreRadius  = 0.017f; coreContrast  = 1.5f;
            glowIntensity  = 20f;   glowRadius  = 0.073f; glowContrast  = 5.9f;
            glowBrightness = 0.811f;
            noiseType = 3; noiseAmount = 0.081f; noiseSpeed = 0.14f;
            noiseScale = 10.8f; windDir = new Vector2(0.2f, -0.7f);
        }

        public void ApplyBurningPreset()
        {
            glowColor      = new Color(1f, 0.4f, 0f);
            secondaryColor = new Color(1f, 0.05f, 0f);   // orange → deep red at edge
            coreIntensity  = 15f;   coreRadius  = 0.012f; coreContrast  = 6.28f;
            glowIntensity  = 9.5f;  glowRadius  = 0.08f;  glowContrast  = 4.89f;
            glowBrightness = 0.65f;
            noiseType = 2; noiseAmount = 0.06f; noiseSpeed = 0.40f;
            noiseScale = 9.27f; windDir = new Vector2(0f, 1.03f);
        }

        public void ApplyElectricPreset()
        {
            glowColor      = new Color(0.5f, 0.85f, 1f);
            secondaryColor = new Color(0.1f, 0.2f, 1f);  // cyan → deep blue at edge
            coreIntensity  = 18f;   coreRadius  = 0.010f; coreContrast  = 5.0f;
            glowIntensity  = 23f;   glowRadius  = 0.12f;  glowContrast  = 3.5f;
            glowBrightness = 0.80f;
            noiseType = 3; noiseAmount = 0.05f; noiseSpeed = 0.60f; // turbulence = lightning ridges
            noiseScale = 12f; windDir = new Vector2(0f, -0.77f);
        }

        public void ApplyNeonPreset()
        {
            glowColor      = new Color(0.2f, 1f, 0.6f);
            secondaryColor = new Color(0.2f, 1f, 0.6f);  // same = no gradient
            coreIntensity  = 18f;   coreRadius  = 0.018f; coreContrast  = 4.0f;
            glowIntensity  = 2.0f;  glowRadius  = 0.25f;  glowContrast  = 2.5f;
            glowBrightness = 1.0f;
            noiseType = 0; noiseAmount = 0f; noiseSpeed = 0f;
            noiseScale = 9f; windDir = Vector2.zero;
        }

        public void ApplyLavaPreset()
        {
            glowColor      = new Color(1f, 0.6f, 0f);
            secondaryColor = new Color(0.6f, 0f, 0f);    // orange → dark red
            coreIntensity  = 20f;   coreRadius  = 0.008f; coreContrast  = 8.0f;
            glowIntensity  = 8.0f;  glowRadius  = 0.10f;  glowContrast  = 3.0f;
            glowBrightness = 0.70f;
            noiseType = 3; noiseAmount = 0.08f; noiseSpeed = 0.15f; // turbulence = crack veins
            noiseScale = 11f; windDir = new Vector2(0f, 0.3f);
        }

        public void ApplyBoardOverlayPreset()
        {
            glowColor      = new Color(0f, 0.835f, 1f);
            secondaryColor = new Color(0.039f, 0.051f, 0.725f);
            coreIntensity  = 2.4f;  coreRadius  = 0.002f; coreContrast  = 1.5f;
            glowIntensity  = 20f;   glowRadius  = 0.01f;  glowContrast  = 12f;
            glowBrightness = 1f;
            noiseType = 1; noiseAmount = 0.003f; noiseSpeed = 0.3f;
            noiseScale = 15.5f; windDir = new Vector2(0.2f, -0.7f);
        }

        public void ApplyRipplePreset()
        {
            glowColor      = new Color(0.3f, 0.8f, 1f);
            secondaryColor = new Color(0f, 0.2f, 0.8f);  // light blue → deep blue
            coreIntensity  = 12f;   coreRadius  = 0.014f; coreContrast  = 5.0f;
            glowIntensity  = 7.0f;  glowRadius  = 0.12f;  glowContrast  = 3.5f;
            glowBrightness = 0.75f;
            noiseType = 4; noiseAmount = 0.07f; noiseSpeed = 0.35f; // ripple = water/magic waves
            noiseScale = 8f; windDir = Vector2.zero;
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }
    }
}
