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

        /// <summary>
        /// cardFrame'in baked SDF texture'ı (Tools ▸ Spellsteel ▸ SDF Baker ile üret).
        /// Shader bunu 1 sample okur — eski per-piksel ~400-sample alfa-araması yerine. Atanmazsa glow çalışmaz.
        /// </summary>
        public Texture2D cardFrameSdf;

        [Header("Layout")]
        public bool  startActive = false;
        public float kBase    = 60f;
        public float paddingX = 28f;
        public float paddingY = 28f;

        [Header("Hierarchy")]
        [Tooltip("Glow bu Transform'un HEMEN ARDINA yerleşir (aynı parent'ta kardeş olmalı). Ör. hero'da PortraitMask ver → " +
                 "glow PortraitMask ile PortraitBorder arasına oturur (border ayrı katman, glow'un ÜSTÜNDE kalır). " +
                 "Boşsa index 0 = kart içeriğinin ARKASI (minion/kart için eski davranış).")]
        public Transform placeGlowAfter;

        [Header("Blend Mode")]
        public GlowBlendMode blendMode = GlowBlendMode.Normal;

        [Header("Preset Override (opsiyonel — SADECE bu instance)")]
        // ReadyToAttack + Spell* preset'leri hero VE minion'da paylaşılıyor. Apply metodunu değiştirmek minion'ları da bozar.
        // Bunun yerine: hero saber'larında overridePreset=TRUE → hangi preset uygulanırsa uygulansın blend/radius bununla EZİLİR.
        // Minion saber'ları override kapalı → preset'in orijinal değerlerini kullanır (etkilenmez).
        public bool          overridePreset     = false;
        public GlowBlendMode overrideBlend      = GlowBlendMode.Additive;
        [Range(0f, 1f)] public float overrideCoreRadius = 0.01f;
        [Range(0f, 1f)] public float overrideGlowRadius = 0.05f;

        [Header("Color")]
        public Color coreColor      = Color.white;
        public Color glowColor      = new Color(1f, 0.4f, 0f);
        public Color secondaryColor = new Color(1f, 0.4f, 0f); // same = no gradient

        [Header("Glow")]
        [Range(0f, 1f)] public float coreRadius = 0.012f;
        [Range(0f, 1f)] public float glowRadius = 0.08f;
        [Range(0f, 1f)]        public float glowAlpha  = 1f;

        [Header("Shape (per-corner rounded box, UV)")]
        public bool useLegacyShape = false;   // true = eski _CardTex alfa-arama sistemi (menüdeki düzensiz şekiller; perf sorunu yok)
        [Range(0.1f, 1.5f)] public float boxScaleX = 1f;   // kutu eni  (1 = kart bölgesi)
        [Range(0.1f, 1.5f)] public float boxScaleY = 1f;   // kutu boyu (1 = kart bölgesi)
        [Range(0f, 0.5f)] public float cornerTR = 0.06f;
        [Range(0f, 0.5f)] public float cornerBR = 0.06f;
        [Range(0f, 0.5f)] public float cornerTL = 0.06f;
        [Range(0f, 0.5f)] public float cornerBL = 0.06f;

        [Header("Noise")]
        [Range(0, 4)]     public int   noiseType = 2;   // 0=none  1=fbm  2=pattern  3=turbulence  4=ripple
        [Range(0f, 0.3f)] public float noiseAmount = 0.06f;
        [Range(0f, 3f)]   public float noiseSpeed = 0.4f;
        [Range(1f, 20f)]  public float noiseScale = 9.0f;
        public Vector2 windDir = new Vector2(0f, 1.03f);

        // ── Shader property IDs ───────────────────────────────────────────
        static readonly int ID_SrcBlend       = Shader.PropertyToID("_SrcBlend");
        static readonly int ID_DstBlend       = Shader.PropertyToID("_DstBlend");
        static readonly int ID_CoreColor      = Shader.PropertyToID("_CoreColor");
        static readonly int ID_GlowColor      = Shader.PropertyToID("_GlowColor");
        static readonly int ID_SecondaryColor = Shader.PropertyToID("_SecondaryColor");
        static readonly int ID_CoreRadius     = Shader.PropertyToID("_CoreRadius");
        static readonly int ID_GlowRadius     = Shader.PropertyToID("_GlowRadius");
        static readonly int ID_GlowAlpha      = Shader.PropertyToID("_GlowAlpha");
        static readonly int ID_CornerTR       = Shader.PropertyToID("_CornerTR");
        static readonly int ID_CornerBR       = Shader.PropertyToID("_CornerBR");
        static readonly int ID_CornerTL       = Shader.PropertyToID("_CornerTL");
        static readonly int ID_CornerBL       = Shader.PropertyToID("_CornerBL");
        static readonly int ID_BoxScaleX      = Shader.PropertyToID("_BoxScaleX");
        static readonly int ID_BoxScaleY      = Shader.PropertyToID("_BoxScaleY");
        static readonly int ID_Aspect         = Shader.PropertyToID("_Aspect");
        static readonly int ID_UseLegacy      = Shader.PropertyToID("_UseLegacy");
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

            // Legacy şekil: eski alfa-arama için çerçeve sprite'ının texture'ını ver (analitik modda kullanılmaz).
            if (useLegacyShape && cardFrame != null)
                _mat.SetTexture(ID_CardTex, cardFrame.texture);


            var go = new GameObject("SaberGlowSimple");
            go.transform.SetParent(transform, false);
            // Hiyerarşi sırası (= render sırası): placeGlowAfter verilmişse onun HEMEN ARDINA (ör. PortraitMask sonrası,
            // PortraitBorder öncesi). Yoksa index 0 = kart içeriğinin arkası (eski davranış). SetSiblingIndex her build/Awake'te
            // uygulanır → editörde elle sürüklemek YETMEZ, bu alan şart.
            if (placeGlowAfter != null && placeGlowAfter.parent == transform)
                go.transform.SetSiblingIndex(placeGlowAfter.GetSiblingIndex() + 1);
            else
                go.transform.SetSiblingIndex(0);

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
            if (startActive) SetActive(true);
        }

        void LateUpdate()
        {
            if (_mat == null || _glowImage == null) return;

            // SetActive, _glowImage henüz oluşmadan çağrılmış olabilir — her frame sync et
            if (_glowImage.gameObject.activeSelf != _isActive)
                _glowImage.gameObject.SetActive(_isActive);

            if (!_isActive) return;

            // Preset override (hero): Apply* preset'i ne set ettiyse, bu instance'ta blend/radius'u EZ. Paylaşılan preset'leri
            // bozmadan sadece hero saber'larını additive + verilen radius yapmayı sağlar. Minion'larda overridePreset=false → no-op.
            if (overridePreset)
            {
                blendMode  = overrideBlend;
                coreRadius = overrideCoreRadius;
                glowRadius = overrideGlowRadius;
            }

            var cardSize = _cardRT.rect.size;

            // Overlay margin: always extends enough to show outward glow.
            // Base 28px so the overlay has room even when padding is 0 or negative.
            float kBase = this.kBase;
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
                _mat.SetFloat(ID_Aspect, glowSize.y / Mathf.Max(glowSize.x, 1f));   // fiziksel oran → uniform glow kalınlığı
            }

            if (blendMode != _lastBlendMode)
            {
                _lastBlendMode = blendMode;
                // Additive: SrcAlpha(5) + One(1) — bright on dark, invisible on bright
                // Normal:   SrcAlpha(5) + OneMinusSrcAlpha(10) — visible on any background
                _mat.SetFloat(ID_SrcBlend, 5f);
                _mat.SetFloat(ID_DstBlend, blendMode == GlowBlendMode.Additive ? 1f : 10f);
            }

            _mat.SetColor(ID_CoreColor,      coreColor);
            _mat.SetColor(ID_GlowColor,      glowColor);
            _mat.SetColor(ID_SecondaryColor, secondaryColor);
            _mat.SetFloat(ID_CoreRadius,     coreRadius);
            _mat.SetFloat(ID_GlowRadius,     glowRadius);
            _mat.SetFloat(ID_GlowAlpha,      glowAlpha);
            _mat.SetFloat(ID_CornerTR,       cornerTR);
            _mat.SetFloat(ID_CornerBR,       cornerBR);
            _mat.SetFloat(ID_CornerTL,       cornerTL);
            _mat.SetFloat(ID_CornerBL,       cornerBL);
            _mat.SetFloat(ID_BoxScaleX,      boxScaleX);
            _mat.SetFloat(ID_BoxScaleY,      boxScaleY);
            _mat.SetFloat(ID_UseLegacy,      useLegacyShape ? 1f : 0f);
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

        /// <summary>Runtime'da glow'un baked SDF texture'ını değiştir (yeni çerçeve şekli yüklenince).</summary>
        public void SetCardFrame(Texture2D sdf)
        {
            cardFrameSdf = sdf;
            if (_mat != null && sdf != null)
                _mat.SetTexture(ID_CardTex, sdf);
        }

        public void ApplyReadyToAttackPreset()
        {
            blendMode      = GlowBlendMode.Normal;
            glowColor      = new Color(0.404f, 1f, 0.043f, 1f);
            secondaryColor = new Color(0.227f, 0.659f, 0.129f, 1f);
            coreRadius = 0.028f; glowRadius = 0.082f; glowAlpha = 1f;
            noiseType = 1; noiseAmount = 0.066f; noiseSpeed = 0.11f;
            noiseScale = 9.6f; windDir = new Vector2(0.5f, -0.7f);
        }

        public void ApplyHeroAttackablePreset()
        {
            blendMode      = GlowBlendMode.Normal;
            glowColor      = new Color(1f, 0f, 0f, 1f);
            secondaryColor = new Color(1f, 0.420f, 0.361f, 0.251f);
            coreRadius = 0.03f; glowRadius = 0.101f; glowAlpha = 1f;
            noiseType = 1; noiseAmount = 0.07f; noiseSpeed = 0.15f;
            noiseScale = 8f; windDir = new Vector2(0.2f, 0.7f);
        }

        public void ApplyMinionAttackablePreset()
        {
            blendMode      = GlowBlendMode.Normal;
            glowColor      = new Color(1f, 0f, 0f, 1f);
            secondaryColor = new Color(1f, 0.420f, 0.361f, 0.251f);
            coreRadius = 0.03f; glowRadius = 0.101f; glowAlpha = 1f;
            noiseType = 1; noiseAmount = 0.07f; noiseSpeed = 0.15f;
            noiseScale = 8f; windDir = new Vector2(0.2f, 0.7f);
        }

        public void ApplyMinionSelectedPreset()
        {
            blendMode      = GlowBlendMode.Additive;
            glowColor      = new Color(1f, 0.765f, 0f, 1f);
            secondaryColor = new Color(1f, 0.212f, 0f, 0.314f);
            coreRadius = 0.038f; glowRadius = 0.077f; glowAlpha = 1f;
            noiseType = 3; noiseAmount = 0.081f; noiseSpeed = 0.14f;
            noiseScale = 10.8f; windDir = new Vector2(0.2f, -0.7f);
        }


        public void ApplyBoardOverlayPreset()
        {
            blendMode      = GlowBlendMode.Additive;
            glowColor      = new Color(0.020f, 0.392f, 0.631f, 1f);
            secondaryColor = new Color(0f, 0.200f, 0.416f, 1f);
            coreRadius = 0.003f; glowRadius = 0.043f; glowAlpha = 1f;
            noiseType = 1; noiseAmount = 0.007f; noiseSpeed = 0.3f;
            noiseScale = 1f; windDir = new Vector2(0.2f, -0.7f);
        }

        public void ApplyCardPlayablePreset()
        {
            blendMode      = GlowBlendMode.Normal;
            glowColor      = new Color(0f, 0.969f, 1f, 1f);
            secondaryColor = new Color(0.165f, 0.494f, 1f, 1f);
            coreRadius = 0.02f; glowRadius = 0.06f; glowAlpha = 1f;
            noiseType = 1; noiseAmount = 0.05f; noiseSpeed = 0.1f;
            noiseScale = 3f; windDir = new Vector2(0.3f, 0.6f);
        }

        public void ApplySpellDamagePreset()
        {
            blendMode      = GlowBlendMode.Normal;
            glowColor      = new Color(1f, 0.310f, 0.275f, 1f);
            secondaryColor = new Color(1f, 0.2f, 0.2f, 0.4f);
            coreRadius = 0.03f; glowRadius = 0.1f; glowAlpha = 0f;
            noiseType = 1; noiseAmount = 0.05f; noiseSpeed = 0.2f;
            noiseScale = 8f; windDir = new Vector2(0f, 0.5f);
        }

        public void ApplySpellBuffPreset()
        {
            blendMode      = GlowBlendMode.Normal;
            glowColor      = new Color(0.275f, 0.878f, 1f, 1f);
            secondaryColor = new Color(0.1f, 0.6f, 1f, 0.4f);
            coreRadius = 0.03f; glowRadius = 0.1f; glowAlpha = 0f;
            noiseType = 1; noiseAmount = 0.05f; noiseSpeed = 0.2f;
            noiseScale = 8f; windDir = new Vector2(0f, 0.5f);
        }

        public void ApplySpellDebuffPreset()
        {
            blendMode      = GlowBlendMode.Normal;
            glowColor      = new Color(1f, 0.310f, 0.275f, 1f);
            secondaryColor = new Color(1f, 0.2f, 0.2f, 0.4f);
            coreRadius = 0.03f; glowRadius = 0.101f; glowAlpha = 0f;
            noiseType = 1; noiseAmount = 0.07f; noiseSpeed = 0.15f;
            noiseScale = 8f; windDir = new Vector2(0.2f, 0.7f);
        }

        public void ApplySpellRegenPreset()
        {
            blendMode      = GlowBlendMode.Normal;
            glowColor      = new Color(0.553f, 1f, 0.275f, 1f);
            secondaryColor = new Color(0.3f, 0.8f, 0.1f, 0.4f);
            coreRadius = 0.028f; glowRadius = 0.082f; glowAlpha = 0f;
            noiseType = 1; noiseAmount = 0.066f; noiseSpeed = 0.11f;
            noiseScale = 9.6f; windDir = new Vector2(0.5f, -0.7f);
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }
    }
}
