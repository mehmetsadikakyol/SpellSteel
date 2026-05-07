// SaberSimple.shader — URP, single-pass glow border
// No RenderTextures, no multi-pass. Attach as material to a UI Image.
// Noise types: 0=none  1=fbm  2=pattern(domain-warp)  3=turbulence(ridges)  4=ripple(radial waves)
// Color gradient: _GlowColor (border) → _SecondaryColor (outer edge)

Shader "ForgeOfMagic/SaberSimple"
{
    Properties
    {
        _GlowColor      ("Color (border)",        Color)  = (1, 0.4, 0, 1)
        _SecondaryColor ("Secondary Color (edge)", Color)  = (1, 0.4, 0, 1)
        _CoreIntensity  ("Core Intensity",        Float)  = 15.0
        _CoreRadius     ("Core Radius (UV)",      Float)  = 0.012
        _CoreContrast   ("Core Contrast",         Float)  = 6.28
        _GlowIntensity  ("Glow Intensity",        Float)  = 9.5
        _GlowRadius     ("Glow Radius (UV)",      Float)  = 0.08
        _GlowContrast   ("Glow Contrast",         Float)  = 4.89
        _GlowBrightness ("Glow Brightness",       Float)  = 0.65
        _NoiseAmount    ("Noise Amount",          Float)  = 0.06
        _NoiseSpeed     ("Noise Speed",           Float)  = 0.40
        _NoiseScale     ("Noise Scale",           Float)  = 9.0
        // 0=none  1=fbm  2=pattern  3=turbulence  4=ripple
        _NoiseType      ("Noise Type",            Float)  = 2
        _WindDir        ("Wind Dir (XY)",         Vector) = (0, 1, 0, 0)
        _PadU           ("Pad U",                 Float)  = 0.10
        _PadV           ("Pad V",                 Float)  = 0.07
        // Assign the card frame sprite texture → glow follows its alpha outline
        // Leave unset (white) to fall back to rectangle SDF
        _CardTex        ("Card Alpha Texture",    2D)    = "black"{}

        [HideInInspector] _SrcBlend         ("",Float) = 5   // SrcAlpha
        [HideInInspector] _DstBlend         ("",Float) = 10  // OneMinusSrcAlpha
        [HideInInspector] _MainTex          ("",2D)    = "white"{}
        [HideInInspector] _Color            ("",Color) = (1,1,1,1)
        [HideInInspector] _StencilComp      ("",Float) = 8
        [HideInInspector] _Stencil          ("",Float) = 0
        [HideInInspector] _StencilOp        ("",Float) = 0
        [HideInInspector] _StencilWriteMask ("",Float) = 255
        [HideInInspector] _StencilReadMask  ("",Float) = 255
        [HideInInspector] _ColorMask        ("",Float) = 15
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
        Blend    [_SrcBlend] [_DstBlend]
        ColorMask [_ColorMask]

        Pass
        {
            Name "SaberSimple"

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma target   3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _GlowColor;
                float4 _SecondaryColor;
                float  _CoreIntensity, _CoreRadius, _CoreContrast;
                float  _GlowIntensity, _GlowRadius, _GlowContrast, _GlowBrightness;
                float  _NoiseAmount, _NoiseSpeed, _NoiseScale, _NoiseType;
                float4 _WindDir;
                float  _PadU, _PadV;
                float4 _MainTex_ST;
                float4 _CardTex_ST;
                float4 _Color;
            CBUFFER_END

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_CardTex);  SAMPLER(sampler_CardTex);

            // ── Perlin 3D cnoise ──────────────────────────────────────────
            float3 _m3(float3 x){return x-floor(x*(1.0/289.0))*289.0;}
            float4 _m4(float4 x){return x-floor(x*(1.0/289.0))*289.0;}
            float4 _pm(float4 x){return _m4(((x*34.0)+1.0)*x);}
            float4 _ti(float4 r){return 1.79284291400159-0.85373472095314*r;}
            float3 _fd(float3 t){return t*t*t*(t*(t*6.0-15.0)+10.0);}

            float cnoise(float3 P)
            {
                float3 Pi0=floor(P), Pi1=Pi0+1.0;
                Pi0=_m3(Pi0); Pi1=_m3(Pi1);
                float3 Pf0=frac(P), Pf1=Pf0-1.0;
                float4 ix=float4(Pi0.x,Pi1.x,Pi0.x,Pi1.x);
                float4 iy=float4(Pi0.y,Pi0.y,Pi1.y,Pi1.y);
                float4 iz0=Pi0.zzzz, iz1=Pi1.zzzz;
                float4 ixy=_pm(_pm(ix)+iy);
                float4 ixy0=_pm(ixy+iz0), ixy1=_pm(ixy+iz1);
                float4 gx0=ixy0/7.0, gy0=frac(floor(gx0)/7.0)-0.5;
                gx0=frac(gx0);
                float4 gz0=0.5-abs(gx0)-abs(gy0);
                float4 sz0=step(gz0,(float4)0);
                gx0-=sz0*(step((float4)0,gx0)-0.5); gy0-=sz0*(step((float4)0,gy0)-0.5);
                float4 gx1=ixy1/7.0, gy1=frac(floor(gx1)/7.0)-0.5;
                gx1=frac(gx1);
                float4 gz1=0.5-abs(gx1)-abs(gy1);
                float4 sz1=step(gz1,(float4)0);
                gx1-=sz1*(step((float4)0,gx1)-0.5); gy1-=sz1*(step((float4)0,gy1)-0.5);
                float3 g000=float3(gx0.x,gy0.x,gz0.x), g100=float3(gx0.y,gy0.y,gz0.y);
                float3 g010=float3(gx0.z,gy0.z,gz0.z), g110=float3(gx0.w,gy0.w,gz0.w);
                float3 g001=float3(gx1.x,gy1.x,gz1.x), g101=float3(gx1.y,gy1.y,gz1.y);
                float3 g011=float3(gx1.z,gy1.z,gz1.z), g111=float3(gx1.w,gy1.w,gz1.w);
                float4 n0=_ti(float4(dot(g000,g000),dot(g010,g010),dot(g100,g100),dot(g110,g110)));
                g000*=n0.x; g010*=n0.y; g100*=n0.z; g110*=n0.w;
                float4 n1=_ti(float4(dot(g001,g001),dot(g011,g011),dot(g101,g101),dot(g111,g111)));
                g001*=n1.x; g011*=n1.y; g101*=n1.z; g111*=n1.w;
                float3 f=_fd(Pf0);
                float4 nz=lerp(
                    float4(dot(g000,Pf0),dot(g100,float3(Pf1.x,Pf0.y,Pf0.z)),
                           dot(g010,float3(Pf0.x,Pf1.y,Pf0.z)),dot(g110,float3(Pf1.xy,Pf0.z))),
                    float4(dot(g001,float3(Pf0.xy,Pf1.z)),dot(g101,float3(Pf1.x,Pf0.y,Pf1.z)),
                           dot(g011,float3(Pf0.x,Pf1.yz)),dot(g111,Pf1)),
                    f.z);
                float2 nyz=lerp(nz.xy,nz.zw,f.y);
                return 2.2*lerp(nyz.x,nyz.y,f.x);
            }

            // ── Noise variants ────────────────────────────────────────────

            // type 1: smooth fbm
            float fbm2(float3 p)
            {
                float v=0.0, a=0.5;
                float3 sh=float3(100,100,100);
                v+=a*cnoise(p); p=p*2.0+sh; a*=0.5;
                v+=a*cnoise(p);
                return v;
            }

            // type 2: domain-warped pattern (fire/smoke tongues)
            float pattern2(float3 p, float spd)
            {
                float3 q=float3(fbm2(p+float3(0,0,spd)),fbm2(p+float3(5.2,1.3,spd)),0);
                float3 r=float3(fbm2(p+4.0*q+float3(1.7,9.2,spd)),fbm2(p+4.0*q+float3(8.3,2.8,spd)),0);
                return fbm2(p+4.0*r);
            }

            // type 3: turbulence — abs(fbm) creates sharp bright ridges (lava cracks, lightning veins)
            float turbulence(float3 p)
            {
                float v=0.0, a=0.5;
                float3 sh=float3(100,100,100);
                v+=a*abs(cnoise(p)); p=p*2.0+sh; a*=0.5;
                v+=a*abs(cnoise(p));
                return v * 2.0 - 0.5; // remap so mean ≈ 0, same range as fbm2
            }

            // type 4: radial ripple — concentric animated waves + light fbm warp
            float ripple(float2 uv, float3 p, float t, float speed, float scale)
            {
                float2  center = uv - 0.5;
                float   r      = length(center) * scale * 6.0;
                float   wave   = sin(r - t * speed * 4.0) * 0.35;  // travelling wave
                float   warp   = fbm2(p * 0.4) * 0.3;              // organic warp
                return wave + warp;
            }

            // ── Box SDF (fallback) ────────────────────────────────────────
            float boxSDF(float2 uv, float padU, float padV)
            {
                float2 q=uv-0.5;
                float2 h=float2(0.5-padU, 0.5-padV);
                float2 d=abs(q)-h;
                return length(max(d,0.0))+min(max(d.x,d.y),0.0);
            }

            // ── Alpha SDF ─────────────────────────────────────────────────
            // Samples _CardTex alpha to find the nearest edge.
            // Steps in glow-UV space using fwidth() for screen-adaptive step size.
            // Returns signed distance in glow-UV units (negative = inside card).
            float alphaSDF(float2 glowUV)
            {
                // Remap glow UV [0,1] → card UV [0,1]
                float2 scale   = max(float2(1.0-2.0*_PadU, 1.0-2.0*_PadV), 0.0001);
                float2 cardUV  = (glowUV - float2(_PadU, _PadV)) / scale;

                float  ca      = SAMPLE_TEXTURE2D(_CardTex, sampler_CardTex, saturate(cardUV)).a;
                bool   inside  = ca > 0.5;

                // Adaptive step: ~2 screen pixels per step in glow UV space
                float2 pixStep = fwidth(glowUV) * 2.0;
                float  stepLen = length(pixStep);

                float minDist = 1.0; // cap at 1.0 (full UV width)

                // 8 directions, up to 20 steps each, early-exit on edge crossing
                const float ANGLE_STEP = 0.78539816; // PI/4
                for (int i = 0; i < 8; i++)
                {
                    float  ang = float(i) * ANGLE_STEP;
                    float2 dir = float2(cos(ang), sin(ang));
                    for (int k = 1; k <= 20; k++)
                    {
                        float2 sGlow = glowUV + dir * pixStep * float(k);
                        float2 sCard = (sGlow - float2(_PadU, _PadV)) / scale;
                        float  sa    = SAMPLE_TEXTURE2D(_CardTex, sampler_CardTex, saturate(sCard)).a;
                        if ((sa > 0.5) != inside)
                        {
                            float d = stepLen * (float(k) - 0.5);
                            if (d < minDist) minDist = d;
                            break;
                        }
                    }
                }

                return inside ? -minDist : minDist;
            }

            // ── Glow formula ──────────────────────────────────────────────
            float saberGlow(float dist, float intensity, float radius)
            {
                return intensity * -log(max(0.0001, smoothstep(0.0, max(0.0001,radius), dist)));
            }

            // ── Vertex ────────────────────────────────────────────────────
            struct Attributes
            {
                float4 posOS : POSITION;
                float2 uv   : TEXCOORD0;
                float4 color: COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 posHCS : SV_POSITION;
                float2 uv    : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings O;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(O);
                O.posHCS = TransformObjectToHClip(IN.posOS.xyz);
                O.uv     = TRANSFORM_TEX(IN.uv, _MainTex);
                O.color  = IN.color * _Color;
                return O;
            }

            // ── Fragment ──────────────────────────────────────────────────
            float4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float  t  = _Time.y;

                // Use alpha SDF when card texture is assigned (not the default black tex).
                // Detect: sample center — if pure black (default), fall back to boxSDF.
                float4 cardCenter = SAMPLE_TEXTURE2D(_CardTex, sampler_CardTex, float2(0.5,0.5));
                float rawSDF = (cardCenter.a > 0.01)
                    ? alphaSDF(uv)
                    : boxSDF(uv, _PadU, _PadV);

                // ── Noise ─────────────────────────────────────────────────
                float2 wind = _WindDir.xy * t * _NoiseSpeed;
                float3 p    = float3((uv.x + wind.x) * _NoiseScale,
                                     (uv.y + wind.y) * _NoiseScale,
                                      t * _NoiseSpeed);
                float noise = 0.0;

                if      (_NoiseType >= 3.5)  // 4: ripple
                    noise = ripple(uv, p, t, _NoiseSpeed, _NoiseScale);
                else if (_NoiseType >= 2.5)  // 3: turbulence
                    noise = turbulence(p);
                else if (_NoiseType >= 1.5)  // 2: pattern
                    noise = pattern2(p, t * _NoiseSpeed * 0.5);
                else if (_NoiseType >= 0.5)  // 1: fbm
                    noise = fbm2(p);
                // 0: no noise

                float dist = abs(rawSDF + noise * _NoiseAmount);

                // ── Core: thin bright ring ────────────────────────────────
                float cRaw  = saberGlow(dist, _CoreIntensity, _CoreRadius);
                float cMask = saturate(pow(cRaw, 1.0 / max(0.001, _CoreContrast)));

                // ── Glow: wide soft halo ──────────────────────────────────
                float gRaw  = saberGlow(dist, _GlowIntensity, _GlowRadius);
                float gMask = pow(saturate(gRaw), 1.0 / max(0.001, _GlowContrast)) * _GlowBrightness;

                // ── Color gradient: border → edge ─────────────────────────
                // t=0 at border (dist=0), t=1 at glow radius edge
                float  colorT   = smoothstep(0.0, max(0.0001, _GlowRadius), dist);
                float4 glowCol  = lerp(_GlowColor, _SecondaryColor, colorT);
                // alpha channel of the gradient modulates glow strength at each point
                float  glowAlpha = glowCol.a;

                // ── Combine ───────────────────────────────────────────────
                float3 coreHighlight = lerp(glowCol.rgb * 1.5, float3(1,1,1), 0.75);
                float3 col = saturate(glowCol.rgb * gMask + coreHighlight * cMask);

                float alpha = saturate((gMask + cMask * 2.0) * glowAlpha) * IN.color.a;
                return float4(col, alpha);
            }

            ENDHLSL
        }
    }

    FallBack "Hidden/InternalErrorShader"
}
