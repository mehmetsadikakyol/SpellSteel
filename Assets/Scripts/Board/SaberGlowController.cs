using UnityEngine;
using UnityEngine.UI;

namespace ForgeOfMagic.Board
{
    public enum SaberPreset { Burning, Electric, Fusion, Haze, Neon, Patronus, SpellDamage, SpellBuff, SpellDebuff, SpellRegen }

    /// <summary>
    /// Multi-pass saber glow effect — faithful port of AVESaberRenderer pipeline.
    /// Attach to a MinionView or HeroView GameObject alongside a RectTransform.
    /// Assign saberEffectMaterial (ForgeOfMagic/SaberEffect shader).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SaberGlowController : MonoBehaviour
    {
        // ── Inspector ────────────────────────────────────────────────────
        [Header("References")]
        public Material saberEffectMaterial;

        [Header("Config")]
        public SaberPreset preset       = SaberPreset.Burning;
        public float       glowPaddingPx = 28f;

        // ── Preset data ───────────────────────────────────────────────────
        struct PresetData
        {
            // Color
            public Color  color;

            // Core layer
            public float coreIntensity;       // passed as-is to _GlowIntensity
            public float coreRadius;          // UV space
            public float coreBrightness;
            public float coreContrast;
            public float coreSaturation;
            public bool  coreSameHighlight;
            public float coreDistortion;      // distortionAmount * 0.01
            public int   coreDistType;        // 1=fbm, 2=pattern, 4=fluid, 0=none
            public int   coreNoiseComplexity;
            public float coreNoiseScale;
            public float coreNoiseAR;
            public float coreNoiseSpeed;
            public Vector2 coreWindDir;

            // Glow layer
            public float glowIntensity;
            public float glowRadius;
            public float glowBrightness;
            public float glowContrast;
            public float glowSaturation;
            public bool  glowSameHighlight;
            public float glowDistortion;
            public int   glowDistType;        // 1=fbm, 2=pattern, 4=fluid, 0=none
            public int   glowNoiseComplexity;
            public float glowNoiseScale;
            public float glowNoiseAR;
            public float glowNoiseSpeed;
            public Vector2 glowWindDir;
            public bool  glowCompositeDistort;

            // Composite core
            public float compositeContrast;
            public bool  drawCoreOver;
        }

        // ── Shader property IDs ───────────────────────────────────────────
        static readonly int ID_MainTex         = Shader.PropertyToID("_MainTex");
        static readonly int ID_PadU            = Shader.PropertyToID("_PadU");
        static readonly int ID_PadV            = Shader.PropertyToID("_PadV");
        static readonly int ID_ActiveChannels  = Shader.PropertyToID("_ActiveChannels");
        static readonly int ID_RadiusCore      = Shader.PropertyToID("_RadiusCore");
        static readonly int ID_RadiusGlow      = Shader.PropertyToID("_RadiusGlow");
        static readonly int ID_RadiusComp      = Shader.PropertyToID("_RadiusComp");
        static readonly int ID_GlowIntensity   = Shader.PropertyToID("_GlowIntensity");
        static readonly int ID_Brightness      = Shader.PropertyToID("_Brightness");
        static readonly int ID_Contrast        = Shader.PropertyToID("_Contrast");
        static readonly int ID_Saturation      = Shader.PropertyToID("_Saturation");
        static readonly int ID_GlowColor       = Shader.PropertyToID("_GlowColor");
        static readonly int ID_SameHighlight   = Shader.PropertyToID("_SameHighlight");
        static readonly int ID_Transparency    = Shader.PropertyToID("_Transparency");
        static readonly int ID_Distortion      = Shader.PropertyToID("_Distortion");
        static readonly int ID_DistType        = Shader.PropertyToID("_DistType");
        static readonly int ID_NoiseScale      = Shader.PropertyToID("_NoiseScale");
        static readonly int ID_NoiseAR         = Shader.PropertyToID("_NoiseAR");
        static readonly int ID_NoiseSpeed      = Shader.PropertyToID("_NoiseSpeed");
        static readonly int ID_NoiseComplexity = Shader.PropertyToID("_NoiseComplexity");
        static readonly int ID_WindDir         = Shader.PropertyToID("_WindDir");
        static readonly int ID_Distort         = Shader.PropertyToID("_Distort");
        static readonly int ID_SaberTime       = Shader.PropertyToID("_SaberTime");
        static readonly int ID_TexSize         = Shader.PropertyToID("_TexSize");

        // ── Runtime ──────────────────────────────────────────────────────
        RectTransform _cardRT;
        RectTransform _glowRT;
        RawImage      _rawImage;
        Material      _mat;           // per-instance copy

        RenderTexture _sdfRT;
        RenderTexture _coreGlowRT;
        RenderTexture _glowGlowRT;
        RenderTexture _outputRT;

        PresetData    _pd;
        bool          _isActive;
        float         _saberTime;     // accumulated frame time (frameIdx * 0.01 equivalent)
        Vector2       _lastCardSize;  // tracks actual card RT size for change detection

        // ─────────────────────────────────────────────────────────────────

        void Awake()
        {
            _cardRT = GetComponent<RectTransform>();
            if (saberEffectMaterial == null)
            {
                Debug.LogWarning("[SaberGlowController] No material assigned.");
                return;
            }
            if (saberEffectMaterial.passCount < 4)
            {
                Debug.LogError($"[SaberGlowController] '{saberEffectMaterial.name}' has only {saberEffectMaterial.passCount} pass(es). Needs ForgeOfMagic/SaberEffect (4-pass). Did you assign SaberSimple by mistake?");
                return;
            }
            _mat = Instantiate(saberEffectMaterial);
            BuildGlowImage();
            LoadPreset(preset);
        }

        void BuildGlowImage()
        {
            var go     = new GameObject("SaberGlow");
            go.transform.SetParent(transform, false);
            go.transform.SetSiblingIndex(0);

            _glowRT              = go.AddComponent<RectTransform>();
            _glowRT.pivot        = new Vector2(0.5f, 0.5f);
            _glowRT.anchorMin    = new Vector2(0.5f, 0.5f);
            _glowRT.anchorMax    = new Vector2(0.5f, 0.5f);
            _glowRT.anchoredPosition = Vector2.zero;

            _rawImage                = go.AddComponent<RawImage>();
            _rawImage.raycastTarget  = false;
            _rawImage.maskable       = false;   // don't clip to parent RectMask2D
            _rawImage.color          = Color.white;
            go.SetActive(false);
        }

        // ── RenderTexture management ──────────────────────────────────────

        void EnsureRTs(int w, int h)
        {
            if (_outputRT != null && _outputRT.width == w && _outputRT.height == h)
                return;

            ReleaseRTs();
            _sdfRT      = CreateRT(w, h);
            _coreGlowRT = CreateRT(w, h);
            _glowGlowRT = CreateRT(w, h);
            _outputRT   = CreateRT(w, h);

            _rawImage.texture = _outputRT;
        }

        static RenderTexture CreateRT(int w, int h)
        {
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBFloat);
            rt.filterMode = FilterMode.Bilinear;
            rt.Create();
            return rt;
        }

        void ReleaseRTs()
        {
            SafeRelease(ref _sdfRT);
            SafeRelease(ref _coreGlowRT);
            SafeRelease(ref _glowGlowRT);
            SafeRelease(ref _outputRT);
        }

        static void SafeRelease(ref RenderTexture rt)
        {
            if (rt == null) return;
            rt.Release();
            Destroy(rt);
            rt = null;
        }

        static void ClearRT(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, Color.clear);
            RenderTexture.active = prev;
        }

        // ── Update ────────────────────────────────────────────────────────

        void LateUpdate()
        {
            if (!_isActive || _mat == null) return;

            // Accumulate time exactly as frameIdx * 0.01 would at ~60 fps
            _saberTime += Time.deltaTime * 0.6f;

            var  cardSize  = _cardRT.rect.size;
            var  glowSize  = cardSize + Vector2.one * (glowPaddingPx * 2f);
            int  w         = Mathf.Max(1, Mathf.RoundToInt(glowSize.x));
            int  h         = Mathf.Max(1, Mathf.RoundToInt(glowSize.y));

            // Use actual card size for change detection (not glowRT.sizeDelta)
            // so that padU/padV self-correct when layout resolves after activation.
            if (_lastCardSize != cardSize)
            {
                _lastCardSize     = cardSize;
                _glowRT.sizeDelta = glowSize;
                // Clamp to 0.45 to prevent degenerate SDF when size is zero
                float padU = Mathf.Min(glowPaddingPx / Mathf.Max(glowSize.x, 1f), 0.45f);
                float padV = Mathf.Min(glowPaddingPx / Mathf.Max(glowSize.y, 1f), 0.45f);
                _mat.SetFloat(ID_PadU, padU);
                _mat.SetFloat(ID_PadV, padV);
            }

            EnsureRTs(w, h);

            _mat.SetFloat(ID_SaberTime, _saberTime);
            _mat.SetVector(ID_TexSize, new Vector4(w, h, 0, 0));

            // ── Pass 0: SDF ──────────────────────────────────────────
            ClearRT(_sdfRT);
            Graphics.Blit(null, _sdfRT, _mat, 0);

            // Radii: coreRadius stored as coreHaloSize*coreSize*7 (pre-scaled, shader /1000).
            // glowRadius stored as raw haloSize; dynamic formula scales with texture.
            float glowRadiusShader = Mathf.Max(_pd.glowRadius, 5f) * 0.01f * Mathf.Min(w, h) * 0.09f * 7f;
            const float compRadiusShader = 3.5f; // radiusComposite(0.5) * 7

            // ── Pass 1a: Core Glow → coreGlowRT ─────────────────────
            SetGlowUniforms(_pd.coreIntensity, _pd.coreRadius, _pd.coreBrightness,
                            _pd.coreContrast,  _pd.coreSaturation, _pd.coreSameHighlight,
                            new Vector4(1, 0, 0, 0));
            ClearRT(_coreGlowRT);
            Graphics.Blit(_sdfRT, _coreGlowRT, _mat, 1);

            // ── Pass 2a: Core Displacement → outputRT (first, clear first) ──
            SetDisplaceUniforms(_pd.coreDistortion, _pd.coreDistType,
                                _pd.coreNoiseScale, _pd.coreNoiseAR,
                                _pd.coreNoiseSpeed, _pd.coreNoiseComplexity,
                                _pd.coreWindDir, true);
            ClearRT(_outputRT);
            Graphics.Blit(_coreGlowRT, _outputRT, _mat, 2);

            // ── Pass 1b: Glow Glow → glowGlowRT ─────────────────────
            SetGlowUniforms(_pd.glowIntensity, glowRadiusShader, _pd.glowBrightness,
                            _pd.glowContrast,  _pd.glowSaturation, _pd.glowSameHighlight,
                            new Vector4(0, 1, 0, 0));
            ClearRT(_glowGlowRT);
            Graphics.Blit(_sdfRT, _glowGlowRT, _mat, 1);

            // ── Pass 2b: Glow Displacement → outputRT (additive) ────
            SetDisplaceUniforms(_pd.glowDistortion, _pd.glowDistType,
                                _pd.glowNoiseScale, _pd.glowNoiseAR,
                                _pd.glowNoiseSpeed, _pd.glowNoiseComplexity,
                                _pd.glowWindDir, _pd.glowCompositeDistort);
            Graphics.Blit(_glowGlowRT, _outputRT, _mat, 2);

            // ── Pass 3: Composite core glow → outputRT ───────────────
            // glowIntensity=0.2, haloIntensity=100 → 0.2*0.1=0.02; radiusComposite=0.5*7=3.5
            if (!_pd.glowCompositeDistort || _pd.drawCoreOver)
            {
                SetGlowUniforms(0.02f, compRadiusShader, _pd.coreBrightness,
                                _pd.compositeContrast, _pd.coreSaturation,
                                _pd.glowSameHighlight, new Vector4(0, 0, 1, 0));
                Graphics.Blit(_sdfRT, _outputRT, _mat, 3);
            }
        }

        void SetGlowUniforms(float intensity, float radius, float bright, float cont,
                             float sat, bool sameHighlight, Vector4 activeChannels)
        {
            _mat.SetVector(ID_ActiveChannels, activeChannels);
            // All three radius slots are set to the same value;
            // the shader picks the one that corresponds to the active channel.
            _mat.SetFloat (ID_RadiusCore,     radius);
            _mat.SetFloat (ID_RadiusGlow,     radius);
            _mat.SetFloat (ID_RadiusComp,     radius);
            _mat.SetFloat (ID_GlowIntensity,  intensity);
            _mat.SetFloat (ID_Brightness,     bright);
            _mat.SetFloat (ID_Contrast,       cont);
            _mat.SetFloat (ID_Saturation,     sat);
            _mat.SetColor (ID_GlowColor,      _pd.color);
            _mat.SetFloat (ID_SameHighlight,  sameHighlight ? 1f : 0f);
            _mat.SetFloat (ID_Transparency,   1f);
        }

        void SetDisplaceUniforms(float distortion, int distType, float noiseScale, float noiseAR,
                                 float noiseSpeed, int noiseComplexity, Vector2 windDir, bool distort)
        {
            _mat.SetFloat (ID_Distortion,      distortion);
            _mat.SetFloat (ID_DistType,        distType);
            _mat.SetFloat (ID_NoiseScale,      noiseScale);
            _mat.SetFloat (ID_NoiseAR,         noiseAR);
            _mat.SetFloat (ID_NoiseSpeed,      noiseSpeed);
            _mat.SetFloat (ID_NoiseComplexity, noiseComplexity);
            _mat.SetVector(ID_WindDir,         new Vector4(windDir.x, windDir.y, 0, 0));
            _mat.SetFloat (ID_Distort,         distort ? 1f : 0f);
            _mat.SetFloat (ID_Transparency,    1f);
        }

        // ── Preset loading ────────────────────────────────────────────────

        void LoadPreset(SaberPreset p)
        {
            preset = p;
            // Formula summary (from AVESaberRenderer.cpp + SaberEffect.cpp):
            //   coreIntensity  = coreHaloIntensity * 0.1          (line 1189: glowIntensity*0.1 to shader)
            //   glowIntensity  = glowGlowIntensity * 0.1
            //   coreRadius     = coreHaloSize * coreSize(2.4) * 7  (stored pre-scaled; shader does /1000)
            //   glowRadius     = raw haloSize value                 (LateUpdate computes max(v,5)*0.01*min(w,h)*0.09*7)
            //   coreDistortion = coreDistortionAmount*0.01          (core always distort=true, default amount=8)
            //   glowDistortion = distort? amount*0.01 : 1.01-amount*0.01  (default amount=50)
            switch (p)
            {
                case SaberPreset.Burning:
                    // SaberEffect.cpp presets==0: glowCompositeDistort=false, haloSize=0.85
                    // glowDistType=2(pattern) used with distort=false → brightness modulation by noise
                    _pd = new PresetData
                    {
                        color                = new Color(1f, 0.4f, 0f),
                        coreIntensity        = 1.51f,   // coreHaloIntensity(15.1)*0.1
                        coreRadius           = 14.28f,  // coreHaloSize(0.85)*coreSize(2.4)*7
                        coreBrightness       = 1.01f,
                        coreContrast         = 6.28f,
                        coreSaturation       = 1.00f,
                        coreSameHighlight    = false,
                        coreDistortion       = 0.018f,   // default coreDistortionAmount(8)*0.01
                        coreDistType         = 1,
                        coreNoiseComplexity  = 2,
                        coreNoiseScale       = 32.5f,
                        coreNoiseAR          = 1.26f,
                        coreNoiseSpeed       = 0.0049f,
                        coreWindDir          = new Vector2(0.918f, 0.94f),
                        glowIntensity        = 0.955f,  // glowGlowIntensity(9.55)*0.1
                        glowRadius           = 0.85f,   // raw haloSize → LateUpdate applies formula
                        glowBrightness       = 0.65f,
                        glowContrast         = 4.89f,
                        glowSaturation       = 0.99f,
                        glowSameHighlight    = false,
                        glowDistortion       = 0.051f,   // distort=false: 1.01-default(50)*0.01
                        glowDistType         = 2,       // pattern — modulates brightness, creates fire tongues
                        glowNoiseComplexity  = 2,
                        glowNoiseScale       = 9.27f,
                        glowNoiseAR          = 1.37f,
                        glowNoiseSpeed       = 0.40f,
                        glowWindDir          = new Vector2(0f, 1.03f),
                        glowCompositeDistort = false,
                        compositeContrast    = 1.67f,
                        drawCoreOver         = false,
                    };
                    break;

                case SaberPreset.Electric:
                    // SaberEffect.cpp presets==1: glowCompositeDistort=true, haloSize=3.624
                    // glowBrightness=0 → outer glow layer invisible; effect is pure core ring
                    _pd = new PresetData
                    {
                        color                = new Color(0.004f, 0.706f, 1f),
                        coreIntensity        = 1.834f,  // coreHaloIntensity(18.34)*0.1
                        coreRadius           = 11.27f,  // coreHaloSize(0.671)*2.4*7
                        coreBrightness       = 4.03f,
                        coreContrast         = 7.39f,
                        coreSaturation       = 1.00f,
                        coreSameHighlight    = false,
                        coreDistortion       = 0.018f,
                        coreDistType         = 1,
                        coreNoiseComplexity  = 2,
                        coreNoiseScale       = 69.29f,
                        coreNoiseAR          = 1.013f,
                        coreNoiseSpeed       = 0.0018f,
                        coreWindDir          = new Vector2(0.9187f, 0.9401f),
                        glowIntensity        = 2.311f,  // glowGlowIntensity(23.11)*0.1
                        glowRadius           = 3.624f,  // raw haloSize
                        glowBrightness       = 0f,
                        glowContrast         = 2.25f,
                        glowSaturation       = 1.00f,
                        glowSameHighlight    = false,
                        glowDistortion       = 0.05f,    // distort=true: default(50)*0.01
                        glowDistType         = 0,
                        glowNoiseComplexity  = 2,
                        glowNoiseScale       = 38.93f,
                        glowNoiseAR          = 0.983f,
                        glowNoiseSpeed       = 0.055f,
                        glowWindDir          = new Vector2(0f, 1.032f),
                        glowCompositeDistort = true,
                        compositeContrast    = 2.25f,
                        drawCoreOver         = false,
                    };
                    break;

                case SaberPreset.Fusion:
                    // SaberEffect.cpp presets==2: glowCompositeDistort=true, haloSize=81.762
                    _pd = new PresetData
                    {
                        color                = new Color(1f, 0.612f, 0f),
                        coreIntensity        = 1.834f,  // coreHaloIntensity(18.34)*0.1
                        coreRadius           = 70.63f,  // coreHaloSize(4.204)*2.4*7
                        coreBrightness       = 1.18f,
                        coreContrast         = 1.68f,
                        coreSaturation       = 1.07f,
                        coreSameHighlight    = true,
                        coreDistortion       = 0.08f,
                        coreDistType         = 1,
                        coreNoiseComplexity  = 2,
                        coreNoiseScale       = 100f,
                        coreNoiseAR          = 1.013f,
                        coreNoiseSpeed       = 0.0005f,
                        coreWindDir          = new Vector2(0.9187f, 0.9401f),
                        glowIntensity        = 0.342f,  // glowGlowIntensity(3.42)*0.1
                        glowRadius           = 81.762f, // raw haloSize
                        glowBrightness       = 0.72f,
                        glowContrast         = 3.98f,
                        glowSaturation       = 1.01f,
                        glowSameHighlight    = true,
                        glowDistortion       = 0.5f,    // distort=true: 50*0.01
                        glowDistType         = 0,
                        glowNoiseComplexity  = 3,
                        glowNoiseScale       = 12.19f,
                        glowNoiseAR          = 1.047f,
                        glowNoiseSpeed       = 0.169f,
                        glowWindDir          = new Vector2(0f, -0.771f),
                        glowCompositeDistort = true,
                        compositeContrast    = 1.68f,
                        drawCoreOver         = true,
                    };
                    break;

                case SaberPreset.Haze:
                    // SaberEffect.cpp presets==3: glowCompositeDistort=false, haloSize=18.569
                    _pd = new PresetData
                    {
                        color                = new Color(0f, 0.8f, 1f),
                        coreIntensity        = 1.834f,  // coreHaloIntensity(18.34)*0.1
                        coreRadius           = 3.36f,   // coreHaloSize(0.2)*2.4*7
                        coreBrightness       = 0f,
                        coreContrast         = 1.21f,
                        coreSaturation       = 1.18f,
                        coreSameHighlight    = false,
                        coreDistortion       = 0.08f,
                        coreDistType         = 1,
                        coreNoiseComplexity  = 4,
                        coreNoiseScale       = 56.68f,
                        coreNoiseAR          = 1.013f,
                        coreNoiseSpeed       = 0.0005f,
                        coreWindDir          = new Vector2(0.9187f, 0.9401f),
                        glowIntensity        = 0.874f,  // glowGlowIntensity(8.74)*0.1
                        glowRadius           = 18.569f, // raw haloSize
                        glowBrightness       = 0.13f,
                        glowContrast         = 1.26f,
                        glowSaturation       = 2.00f,
                        glowSameHighlight    = false,
                        glowDistortion       = 0.51f,   // distort=false: 1.01-50*0.01
                        glowDistType         = 0,
                        glowNoiseComplexity  = 3,
                        glowNoiseScale       = 2.49f,
                        glowNoiseAR          = 1.002f,
                        glowNoiseSpeed       = 0.452f,
                        glowWindDir          = new Vector2(0f, 0.088f),
                        glowCompositeDistort = false,
                        compositeContrast    = 1.21f,
                        drawCoreOver         = false,
                    };
                    break;

                case SaberPreset.Neon:
                    // SaberEffect.cpp presets==4: glowCompositeDistort=true, haloSize=81.762
                    // coreDistType=0: clean ring, no organic distortion
                    _pd = new PresetData
                    {
                        color                = new Color(1f, 0f, 0.424f),
                        coreIntensity        = 1.834f,  // coreHaloIntensity(18.34)*0.1
                        coreRadius           = 24.60f,  // coreHaloSize(1.464)*2.4*7
                        coreBrightness       = 2.56f,
                        coreContrast         = 6.55f,
                        coreSaturation       = 1.07f,
                        coreSameHighlight    = true,
                        coreDistortion       = 0.0f,    // coreDistType=0 → no noise anyway
                        coreDistType         = 0,
                        coreNoiseComplexity  = 0,
                        coreNoiseScale       = 100f,
                        coreNoiseAR          = 1.013f,
                        coreNoiseSpeed       = 0.0005f,
                        coreWindDir          = new Vector2(0.9187f, 0.9401f),
                        glowIntensity        = 0.190f,  // glowGlowIntensity(1.896)*0.1
                        glowRadius           = 81.762f, // raw haloSize
                        glowBrightness       = 1.84f,
                        glowContrast         = 4.49f,
                        glowSaturation       = 1.01f,
                        glowSameHighlight    = true,
                        glowDistortion       = 0.5f,    // distort=true: 50*0.01
                        glowDistType         = 0,
                        glowNoiseComplexity  = 0,
                        glowNoiseScale       = 12.19f,
                        glowNoiseAR          = 1.047f,
                        glowNoiseSpeed       = 0.169f,
                        glowWindDir          = new Vector2(0f, -0.771f),
                        glowCompositeDistort = true,
                        compositeContrast    = 6.55f,
                        drawCoreOver         = false,
                    };
                    break;

                case SaberPreset.Patronus:
                    // SaberEffect.cpp presets==5: glowCompositeDistort=true, haloSize=18.569
                    _pd = new PresetData
                    {
                        color                = new Color(0.455f, 0.710f, 0.702f),
                        coreIntensity        = 1.834f,  // coreHaloIntensity(18.34)*0.1
                        coreRadius           = 17.64f,  // coreHaloSize(1.050)*2.4*7
                        coreBrightness       = 2.72f,
                        coreContrast         = 1.21f,
                        coreSaturation       = 1.18f,
                        coreSameHighlight    = true,
                        coreDistortion       = 0.08f,
                        coreDistType         = 1,
                        coreNoiseComplexity  = 0,
                        coreNoiseScale       = 56.68f,
                        coreNoiseAR          = 1.013f,
                        coreNoiseSpeed       = 0.0005f,
                        coreWindDir          = new Vector2(0.9187f, 0.9401f),
                        glowIntensity        = 1.139f,  // glowGlowIntensity(11.39)*0.1
                        glowRadius           = 18.569f, // raw haloSize
                        glowBrightness       = 0.38f,
                        glowContrast         = 1.31f,
                        glowSaturation       = 1.38f,
                        glowSameHighlight    = false,
                        glowDistortion       = 0.5f,    // distort=true: 50*0.01
                        glowDistType         = 0,
                        glowNoiseComplexity  = 2,
                        glowNoiseScale       = 12.38f,
                        glowNoiseAR          = 1.002f,
                        glowNoiseSpeed       = 0.179f,
                        glowWindDir          = new Vector2(0f, -0.771f),
                        glowCompositeDistort = true,
                        compositeContrast    = 1.21f,
                        drawCoreOver         = false,
                    };
                    break;
            }
        }

        // ── Public API ────────────────────────────────────────────────────

        public void SetActive(bool active)
        {
            _isActive = active;
            if (_rawImage == null) return;
            _rawImage.gameObject.SetActive(active);
            if (!active) return;
            // Ensure size is correct on activate — force LateUpdate to recalculate
            _lastCardSize = Vector2.one * -1f; // invalidate cache so LateUpdate re-evaluates immediately
        }

        public void SetPreset(SaberPreset p)
        {
            LoadPreset(p);
        }

        public bool IsActive => _isActive;

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
            ReleaseRTs();
        }
    }
}
