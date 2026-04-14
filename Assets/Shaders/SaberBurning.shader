// SaberBurning.shader — Universal Render Pipeline
// Ported from SaberShader.metal (Funimate/AVE). "Burning" preset.
// Orange-red fire glow around UI rectangle border using analytical SDF + domain-warping noise.

Shader "ForgeOfMagic/SaberBurning"
{
    Properties
    {
        _GlowColor       ("Glow Color",           Color)      = (1, 0.4, 0, 1)
        _GlowIntensity   ("Glow Intensity",        Float)      = 9.55
        _GlowRadius      ("Glow Radius (UV)",       Float)      = 0.085
        _GlowContrast    ("Glow Contrast",          Float)      = 4.89
        _GlowBrightness  ("Glow Brightness",        Float)      = 0.65
        _NoiseScale      ("Glow Noise Scale",       Float)      = 9.27
        _NoiseSpeed      ("Glow Noise Speed",       Float)      = 0.40
        _NoiseAR         ("Glow Noise AspectRatio", Float)      = 1.37
        _GlowWindDir     ("Glow Wind (XY)",         Vector)     = (0, 1.03, 0, 0)
        _GlowDistAmt     ("Glow Distort Amount",    Float)      = 0.06

        _CoreIntensity   ("Core Intensity",         Float)      = 15.10
        _CoreRadius      ("Core Radius (UV)",        Float)      = 0.014
        _CoreContrast    ("Core Contrast",           Float)      = 6.28
        _CoreNoiseScale  ("Core Noise Scale",        Float)      = 32.5
        _CoreNoiseSpeed  ("Core Noise Speed",        Float)      = 0.0049
        _CoreNoiseAR     ("Core Noise AspectRatio",  Float)      = 1.26
        _CoreWindDir     ("Core Wind (XY)",          Vector)     = (0.918, 0.94, 0, 0)
        _CoreDistAmt     ("Core Distort Amount",     Float)      = 0.018

        _PadU            ("Padding U",               Float)      = 0.10
        _PadV            ("Padding V",                Float)      = 0.07
        _Transparency    ("Transparency",             Range(0,1)) = 1.0

        [HideInInspector] _MainTex          ("MainTex",           2D)    = "white" {}
        [HideInInspector] _Color            ("Tint",              Color) = (1,1,1,1)
        [HideInInspector] _StencilComp      ("Stencil Comparison",Float) = 8
        [HideInInspector] _Stencil          ("Stencil ID",        Float) = 0
        [HideInInspector] _StencilOp        ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask",Float) = 255
        [HideInInspector] _StencilReadMask  ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask        ("Color Mask",        Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"             = "Transparent"
            "IgnoreProjector"   = "True"
            "RenderType"        = "Transparent"
            "PreviewType"       = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref       [_Stencil]
            Comp      [_StencilComp]
            Pass      [_StencilOp]
            ReadMask  [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull     Off
        ZWrite   Off
        ZTest    [unity_GUIZTestMode]
        Blend    SrcAlpha One
        ColorMask [_ColorMask]

        Pass
        {
            Name "SaberBurning"

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma target   3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _GlowColor;
                float  _GlowIntensity;
                float  _GlowRadius;
                float  _GlowContrast;
                float  _GlowBrightness;
                float  _NoiseScale;
                float  _NoiseSpeed;
                float  _NoiseAR;
                float4 _GlowWindDir;
                float  _GlowDistAmt;
                float  _CoreIntensity;
                float  _CoreRadius;
                float  _CoreContrast;
                float  _CoreNoiseScale;
                float  _CoreNoiseSpeed;
                float  _CoreNoiseAR;
                float4 _CoreWindDir;
                float  _CoreDistAmt;
                float  _PadU;
                float  _PadV;
                float  _Transparency;
                float4 _MainTex_ST;
                float4 _Color;
            CBUFFER_END

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // ─────────────────────────────────────────────────────────────
            //  Classic Perlin 3D noise — direct port from SaberShader.metal
            // ─────────────────────────────────────────────────────────────
            float3 _m289f3(float3 x) { return x - floor(x * (1.0/289.0)) * 289.0; }
            float4 _m289f4(float4 x) { return x - floor(x * (1.0/289.0)) * 289.0; }
            float4 _perm(float4 x)   { return _m289f4(((x * 34.0) + 1.0) * x); }
            float4 _tis (float4 r)   { return 1.79284291400159 - 0.85373472095314 * r; }
            float3 _fade(float3 t)   { return t*t*t*(t*(t*6.0-15.0)+10.0); }

            float cnoise(float3 P)
            {
                float3 Pi0 = floor(P), Pi1 = Pi0 + 1.0;
                Pi0 = _m289f3(Pi0); Pi1 = _m289f3(Pi1);
                float3 Pf0 = frac(P), Pf1 = Pf0 - 1.0;

                float4 ix = float4(Pi0.x, Pi1.x, Pi0.x, Pi1.x);
                float4 iy = float4(Pi0.y, Pi0.y, Pi1.y, Pi1.y);
                float4 iz0 = Pi0.zzzz, iz1 = Pi1.zzzz;

                float4 ixy  = _perm(_perm(ix) + iy);
                float4 ixy0 = _perm(ixy + iz0);
                float4 ixy1 = _perm(ixy + iz1);

                float4 gx0 = ixy0 / 7.0;
                float4 gy0 = frac(floor(gx0) / 7.0) - 0.5;
                gx0 = frac(gx0);
                float4 gz0 = 0.5 - abs(gx0) - abs(gy0);
                float4 sz0 = step(gz0, (float4)0);
                gx0 -= sz0 * (step((float4)0, gx0) - 0.5);
                gy0 -= sz0 * (step((float4)0, gy0) - 0.5);

                float4 gx1 = ixy1 / 7.0;
                float4 gy1 = frac(floor(gx1) / 7.0) - 0.5;
                gx1 = frac(gx1);
                float4 gz1 = 0.5 - abs(gx1) - abs(gy1);
                float4 sz1 = step(gz1, (float4)0);
                gx1 -= sz1 * (step((float4)0, gx1) - 0.5);
                gy1 -= sz1 * (step((float4)0, gy1) - 0.5);

                float3 g000 = float3(gx0.x, gy0.x, gz0.x);
                float3 g100 = float3(gx0.y, gy0.y, gz0.y);
                float3 g010 = float3(gx0.z, gy0.z, gz0.z);
                float3 g110 = float3(gx0.w, gy0.w, gz0.w);
                float3 g001 = float3(gx1.x, gy1.x, gz1.x);
                float3 g101 = float3(gx1.y, gy1.y, gz1.y);
                float3 g011 = float3(gx1.z, gy1.z, gz1.z);
                float3 g111 = float3(gx1.w, gy1.w, gz1.w);

                float4 n0 = _tis(float4(dot(g000,g000), dot(g010,g010), dot(g100,g100), dot(g110,g110)));
                g000 *= n0.x; g010 *= n0.y; g100 *= n0.z; g110 *= n0.w;
                float4 n1 = _tis(float4(dot(g001,g001), dot(g011,g011), dot(g101,g101), dot(g111,g111)));
                g001 *= n1.x; g011 *= n1.y; g101 *= n1.z; g111 *= n1.w;

                float3 f = _fade(Pf0);
                float4 nz = lerp(
                    float4(dot(g000, Pf0),
                           dot(g100, float3(Pf1.x, Pf0.y, Pf0.z)),
                           dot(g010, float3(Pf0.x, Pf1.y, Pf0.z)),
                           dot(g110, float3(Pf1.xy, Pf0.z))),
                    float4(dot(g001, float3(Pf0.xy, Pf1.z)),
                           dot(g101, float3(Pf1.x, Pf0.y, Pf1.z)),
                           dot(g011, float3(Pf0.x, Pf1.yz)),
                           dot(g111, Pf1)),
                    f.z);
                float2 nyz = lerp(nz.xy, nz.zw, f.y);
                return 2.2 * lerp(nyz.x, nyz.y, f.x);
            }

            // ── FBM — 2 octaves ───────────────────────────────────────────
            float fbm2(float3 p)
            {
                float v = 0.0, a = 0.5;
                float3 shift = float3(100, 100, 100);
                v += a * cnoise(p); p = p * 2.0 + shift; a *= 0.5;
                v += a * cnoise(p);
                return v;
            }

            // ── Pattern / domain-warping — 2 octaves ──────────────────────
            float pattern2(float3 p, float speed)
            {
                float3 q = float3(fbm2(p + float3(0.0, 0.0, speed)),
                                  fbm2(p + float3(5.2, 1.3, speed)),
                                  0.0);
                float3 r = float3(fbm2(p + 4.0*q + float3(1.7, 9.2, speed)),
                                  fbm2(p + 4.0*q + float3(8.3, 2.8, speed)),
                                  0.0);
                return fbm2(p + 4.0 * r);
            }

            // ── Analytical rectangle border SDF ───────────────────────────
            float rectBorderSDF(float2 uv, float padU, float padV)
            {
                float2 q        = uv - 0.5;
                float2 halfCard = float2(0.5 - padU, 0.5 - padV);
                float2 d        = abs(q) - halfCard;
                return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
            }

            // ── Glow formula from SaberShader.metal ───────────────────────
            float saberGlow(float sdfAbs, float intensity, float radius)
            {
                return intensity * -log(max(0.0001, smoothstep(0.0, radius, sdfAbs)));
            }

            // ── Vertex ────────────────────────────────────────────────────
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float4 color       : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv          = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color       = IN.color * _Color;
                return OUT;
            }

            // ── Fragment ──────────────────────────────────────────────────
            float4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float  t  = _Time.y;

                float baseSDF = rectBorderSDF(uv, _PadU, _PadV);

                // Glow: domain-warping (pattern), windDir=(0,1.03) → flames drift upward
                float2 gWind  = _GlowWindDir.xy * t * _NoiseSpeed;
                float3 gCoord = float3((uv.x + gWind.x) * _NoiseScale * _NoiseAR,
                                       (uv.y + gWind.y) * _NoiseScale,
                                        t * _NoiseSpeed * 0.25);
                float  gNoise = pattern2(gCoord, t * _NoiseSpeed * 0.5);
                float  gSDF   = abs(baseSDF + gNoise * _GlowDistAmt);

                // Core: fbm, very slow movement
                float2 cWind  = _CoreWindDir.xy * t * _CoreNoiseSpeed;
                float3 cCoord = float3((uv.x + cWind.x) * _CoreNoiseScale * _CoreNoiseAR,
                                       (uv.y + cWind.y) * _CoreNoiseScale,
                                        t * _CoreNoiseSpeed);
                float  cNoise = fbm2(cCoord);
                float  cSDF   = abs(baseSDF + cNoise * _CoreDistAmt);

                // Glow mask (contrast=4.89, brightness=0.65)
                float gRaw  = saberGlow(gSDF, _GlowIntensity, _GlowRadius);
                float gMask = pow(saturate(gRaw), 1.0 / max(0.001, _GlowContrast)) * _GlowBrightness;

                // Core mask (contrast=6.28)
                float cRaw  = saberGlow(cSDF, _CoreIntensity, _CoreRadius);
                float cMask = saturate(pow(cRaw, 1.0 / max(0.001, _CoreContrast)));

                // Combine: orange glow + white-hot core
                float3 col = saturate(_GlowColor.rgb * gMask +
                                      lerp(_GlowColor.rgb * 1.5, float3(1,1,1), 0.75) * cMask);

                float alpha = saturate(gMask + cMask * 2.0) * _Transparency * IN.color.a;
                return float4(col, alpha);
            }

            ENDHLSL
        }
    }

    FallBack "Hidden/InternalErrorShader"
}
