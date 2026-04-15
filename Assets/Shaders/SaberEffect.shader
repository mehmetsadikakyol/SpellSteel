// SaberEffect.shader — Universal Render Pipeline
// Faithful port of AVESaberRenderer multi-pass pipeline.
// Pass 0: SDF   — analytical box SDF → RGB dist
// Pass 1: Glow  — BCH matrices + gradient, Blend Off (writes to intermediate RT)
// Pass 2: Disp  — noise displacement, Blend One OneMinusSrcAlpha (composites onto output)
// Pass 3: GlowB — same as Glow, Blend One OneMinusSrcAlpha (composite glow directly to output)

Shader "ForgeOfMagic/SaberEffect"
{
    Properties
    {
        _MainTex         ("Source",              2D)         = "white" {}
        // SDF
        _PadU            ("Pad U",               Float)      = 0.10
        _PadV            ("Pad V",               Float)      = 0.07
        // Glow
        _ActiveChannels  ("Active Channels",     Vector)     = (1,0,0,0)
        _RadiusCore      ("Radius Core",         Float)      = 0.007
        _RadiusGlow      ("Radius Glow",         Float)      = 0.042
        _RadiusComp      ("Radius Comp",         Float)      = 0.10
        _GlowIntensity   ("Glow Intensity",      Float)      = 1.51
        _Brightness      ("Brightness",          Float)      = 1.0
        _Contrast        ("Contrast",            Float)      = 1.0
        _Saturation      ("Saturation",          Float)      = 1.0
        _GlowColor       ("Color",               Color)      = (1,0.4,0,1)
        _SameHighlight   ("Same Highlight",      Float)      = 0
        _Transparency    ("Transparency",        Range(0,1)) = 1.0
        // Displacement
        _Distortion      ("Distortion",          Float)      = 0.018
        _NoiseScale      ("Noise Scale",         Float)      = 9.27
        _NoiseAR         ("Noise AR",            Float)      = 1.37
        _NoiseSpeed      ("Noise Speed",         Float)      = 0.40
        _NoiseComplexity ("Noise Complexity",    Float)      = 2
        _WindDir         ("Wind Dir",            Vector)     = (0,1.03,0,0)
        _DistType        ("Dist Type (1=fbm 2=pattern 4=fluid)", Float) = 1
        _Distort         ("Distort",             Float)      = 1
        _SaberTime       ("Saber Time",          Float)      = 0
        _TexSize         ("Tex Size",            Vector)     = (256,400,0,0)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True"
               "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        ZWrite Off
        ZTest Always

        // ─── Shared code ────────────────────────────────────────────────────
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float  _PadU, _PadV;
            float4 _ActiveChannels;
            float  _RadiusCore, _RadiusGlow, _RadiusComp;
            float  _GlowIntensity;
            float  _Brightness, _Contrast, _Saturation;
            float4 _GlowColor;
            float  _SameHighlight;
            float  _Transparency;
            float  _Distortion;
            float  _DistType;
            float  _NoiseScale, _NoiseAR, _NoiseSpeed, _NoiseComplexity;
            float4 _WindDir;
            float  _Distort;
            float  _SaberTime;
            float4 _TexSize;
        CBUFFER_END

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; };
        struct Varyings   { float4 posHCS : SV_POSITION; float2 uv : TEXCOORD0; };

        Varyings vert(Attributes IN)
        {
            Varyings O;
            O.posHCS = TransformObjectToHClip(IN.pos.xyz);
            O.uv     = TRANSFORM_TEX(IN.uv, _MainTex);
            return O;
        }

        // ── Analytical box SDF ────────────────────────────────────────────
        float boxSDF(float2 uv, float padU, float padV)
        {
            float2 q    = uv - 0.5;
            float2 half = float2(0.5 - padU, 0.5 - padV);
            float2 d    = abs(q) - half;
            return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
        }

        // ── Classic Perlin 3D cnoise ──────────────────────────────────────
        float3 _m289f3(float3 x){return x-floor(x*(1.0/289.0))*289.0;}
        float4 _m289f4(float4 x){return x-floor(x*(1.0/289.0))*289.0;}
        float4 _perm(float4 x){return _m289f4(((x*34.0)+1.0)*x);}
        float4 _tis(float4 r){return 1.79284291400159-0.85373472095314*r;}
        float3 _pfade(float3 t){return t*t*t*(t*(t*6.0-15.0)+10.0);}

        float cnoise(float3 P)
        {
            float3 Pi0=floor(P),Pi1=Pi0+1.0;
            Pi0=_m289f3(Pi0);Pi1=_m289f3(Pi1);
            float3 Pf0=frac(P),Pf1=Pf0-1.0;
            float4 ix=float4(Pi0.x,Pi1.x,Pi0.x,Pi1.x);
            float4 iy=float4(Pi0.y,Pi0.y,Pi1.y,Pi1.y);
            float4 iz0=Pi0.zzzz,iz1=Pi1.zzzz;
            float4 ixy=_perm(_perm(ix)+iy);
            float4 ixy0=_perm(ixy+iz0),ixy1=_perm(ixy+iz1);
            float4 gx0=ixy0/7.0,gy0=frac(floor(gx0)/7.0)-0.5;
            gx0=frac(gx0);float4 gz0=0.5-abs(gx0)-abs(gy0);
            float4 sz0=step(gz0,(float4)0);
            gx0-=sz0*(step((float4)0,gx0)-0.5);gy0-=sz0*(step((float4)0,gy0)-0.5);
            float4 gx1=ixy1/7.0,gy1=frac(floor(gx1)/7.0)-0.5;
            gx1=frac(gx1);float4 gz1=0.5-abs(gx1)-abs(gy1);
            float4 sz1=step(gz1,(float4)0);
            gx1-=sz1*(step((float4)0,gx1)-0.5);gy1-=sz1*(step((float4)0,gy1)-0.5);
            float3 g000=float3(gx0.x,gy0.x,gz0.x),g100=float3(gx0.y,gy0.y,gz0.y);
            float3 g010=float3(gx0.z,gy0.z,gz0.z),g110=float3(gx0.w,gy0.w,gz0.w);
            float3 g001=float3(gx1.x,gy1.x,gz1.x),g101=float3(gx1.y,gy1.y,gz1.y);
            float3 g011=float3(gx1.z,gy1.z,gz1.z),g111=float3(gx1.w,gy1.w,gz1.w);
            float4 n0=_tis(float4(dot(g000,g000),dot(g010,g010),dot(g100,g100),dot(g110,g110)));
            g000*=n0.x;g010*=n0.y;g100*=n0.z;g110*=n0.w;
            float4 n1=_tis(float4(dot(g001,g001),dot(g011,g011),dot(g101,g101),dot(g111,g111)));
            g001*=n1.x;g011*=n1.y;g101*=n1.z;g111*=n1.w;
            float3 f=_pfade(Pf0);
            float4 nz=lerp(float4(dot(g000,Pf0),dot(g100,float3(Pf1.x,Pf0.y,Pf0.z)),
                                  dot(g010,float3(Pf0.x,Pf1.y,Pf0.z)),dot(g110,float3(Pf1.xy,Pf0.z))),
                           float4(dot(g001,float3(Pf0.xy,Pf1.z)),dot(g101,float3(Pf1.x,Pf0.y,Pf1.z)),
                                  dot(g011,float3(Pf0.x,Pf1.yz)),dot(g111,Pf1)),f.z);
            float2 nyz=lerp(nz.xy,nz.zw,f.y);
            return 2.2*lerp(nyz.x,nyz.y,f.x);
        }

        // ── FBM — 8 octaves, no shift (exact match to original GLSL OCTAVES=8, break commented out)
        float fbm(float3 p)
        {
            float v=0.0, a=0.5;
            // No shift between octaves — matches original `st *= 2.` only
            v+=a*cnoise(p); p*=2.0; a*=0.5;
            v+=a*cnoise(p); p*=2.0; a*=0.5;
            v+=a*cnoise(p); p*=2.0; a*=0.5;
            v+=a*cnoise(p); p*=2.0; a*=0.5;
            v+=a*cnoise(p); p*=2.0; a*=0.5;
            v+=a*cnoise(p); p*=2.0; a*=0.5;
            v+=a*cnoise(p); p*=2.0; a*=0.5;
            v+=a*cnoise(p);
            return v;
        }

        // ── 2D value noise helpers (for pattern) ──────────────────────────
        float _h2(float2 p){float3 p3=frac(float3(p.xyx)*0.13);p3+=dot(p3,p3.yzx+3.333);return frac((p3.x+p3.y)*p3.z);}
        float _n2(float2 s)
        {
            float2 i=floor(s),f=frac(s);
            float a=_h2(i),b=_h2(i+float2(1,0)),c=_h2(i+float2(0,1)),d=_h2(i+float2(1,1));
            float2 u=f*f*(3.0-2.0*f);
            return lerp(a,b,u.x)+(c-a)*u.y*(1.0-u.x)+(d-b)*u.x*u.y;
        }
        float _fbm2(float2 s)
        {
            float v=0,a=0.5;
            v+=a*_n2(s);s*=2;a*=0.5;
            v+=a*_n2(s);s*=2;a*=0.5;
            v+=a*_n2(s);
            return v;
        }

        // ── Pattern (domain-warping) ──────────────────────────────────────
        float pattern(float3 p)
        {
            float2 q=float2(_fbm2(p.xy),_fbm2(p.xy+float2(5.2,1.3)));
            float2 r=float2(_fbm2(p.xy+4.0*q+float2(1.7,9.2)),
                            _fbm2(p.xy+4.0*q+float2(8.3,2.8)));
            return fbm(float3(p.xy+r,p.z));
        }

        // ── 3D value noise for fluid (uses hash, not cnoise) ─────────────
        float _h1(float p){p=frac(p*0.011);p*=p+7.5;p*=p+p;return frac(p);}
        float _n3(float3 x)
        {
            float3 step3=float3(110,241,171);
            float3 i=floor(x),f=frac(x);
            float n=dot(i,step3);
            float3 u=f*f*(3.0-2.0*f);
            return lerp(
                lerp(lerp(_h1(n+dot(step3,float3(0,0,0))),_h1(n+dot(step3,float3(1,0,0))),u.x),
                     lerp(_h1(n+dot(step3,float3(0,1,0))),_h1(n+dot(step3,float3(1,1,0))),u.x),u.y),
                lerp(lerp(_h1(n+dot(step3,float3(0,0,1))),_h1(n+dot(step3,float3(1,0,1))),u.x),
                     lerp(_h1(n+dot(step3,float3(0,1,1))),_h1(n+dot(step3,float3(1,1,1))),u.x),u.y),u.z);
        }
        // fluid: complexity controls iteration count (matches original, break IS active)
        float fluid(float3 x, int complexity)
        {
            float v=0.0,a=0.5;
            for(int i=0;i<8;++i)
            {
                v+=a*_n3(float3(x.x+_n3(x),x.y+_n3(x),x.z));
                x=x*2.0;
                a*=0.5;
                if(complexity==i) break;
            }
            return v-0.5;
        }

        // ── calculateDistortion — exact port of GLSL original ─────────────
        // type: 1=fbm, 2=pattern, 4=fluid, else=0 (no distortion)
        float2 calcDisp(float2 uv, float type, float scale, float time,
                        float ar, float2 wind, float speed, int complexity)
        {
            float2 res=float2(uv.x,uv.y*ar)+wind*time*0.4;
            float x=0;
            if     (type>=3.5) x=fluid(float3(res*scale,time*speed),complexity);  // type==4
            else if(type>=1.5) x=pattern(float3(res*scale,time*speed));            // type==2
            else if(type>=0.5) x=fbm(float3(res*scale,time*speed));               // type==1
            // else x=0 (type==0 or other)
            return float2(x,x);
        }

        // ── Color matrices (match GLSL: brightnessMatrix * contrastMatrix * satMatrix * color) ──
        float3 applyBCS(float3 col, float bright, float cont, float sat)
        {
            // Saturation
            float3 lum=float3(0.3086,0.6094,0.0820);
            float oms=1.0-sat;
            col=float3(dot(col,float3(lum.x*oms+sat,lum.y*oms,lum.z*oms)),
                       dot(col,float3(lum.x*oms,lum.y*oms+sat,lum.z*oms)),
                       dot(col,float3(lum.x*oms,lum.y*oms,lum.z*oms+sat)));
            // Contrast
            float t=(1.0-cont)/2.0;
            col=col*cont+t;
            // Brightness
            col+=bright;
            return col;
        }

        // ── Gradient: black → inputColor → highlightColor ─────────────────
        float3 saber_gradient(float3 inputColor, float3 highlight, float grad)
        {
            float3 o=lerp(float3(0,0,0),highlight,grad);
            float u=1.0-abs(grad*2.0-1.0);
            return lerp(o,inputColor,u);
        }

        // ── Glow computation (shared by Pass 1 and Pass 3) ────────────────
        float4 computeGlow(float2 uv)
        {
            float3 samp=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).xyz
                        *_ActiveChannels.xyz;
            float dist=samp.r+samp.g+samp.b;

            float radius=dot(float3(_RadiusCore,_RadiusGlow,_RadiusComp),
                             _ActiveChannels.xyz);
            // Original: smoothstep(0, radius/1000, dist) — radius stored as radiusX*7
            dist=smoothstep(0.0,radius/1000.0,dist);
            dist=_GlowIntensity*-log(max(0.0001,dist));

            float3 baseCol=applyBCS(_GlowColor.rgb,_Brightness,_Contrast,_Saturation);
            float3 highlight=_SameHighlight>0.5?baseCol:float3(1,1,1);
            float3 col=saber_gradient(baseCol,highlight,saturate(dist));

            float alpha=saturate(dist)*_Transparency;
            return float4(col,alpha);
        }
        ENDHLSL

        // ══════════════════════════════════════════════════════════════════
        // Pass 0: SDF — analytical box SDF → RGB = abs(dist)
        // ══════════════════════════════════════════════════════════════════
        Pass
        {
            Name "SDF"
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragSDF
            #pragma target 3.0

            float4 fragSDF(Varyings IN) : SV_Target
            {
                // Normalize to 720px reference space (matches original: dist = length(sdf*texSize/720))
                float d=abs(boxSDF(IN.uv,_PadU,_PadV))*_TexSize.x/720.0;
                return float4(d,d,d,1.0);
            }
            ENDHLSL
        }

        // ══════════════════════════════════════════════════════════════════
        // Pass 1: Glow — writes to intermediate RT (replace)
        // ══════════════════════════════════════════════════════════════════
        Pass
        {
            Name "Glow"
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragGlow
            #pragma target 3.0

            float4 fragGlow(Varyings IN) : SV_Target
            {
                return computeGlow(IN.uv);
            }
            ENDHLSL
        }

        // ══════════════════════════════════════════════════════════════════
        // Pass 2: Displace — fbm displacement, composites onto outputRT
        // Blend ONE + ONE_MINUS_SRC_ALPHA  (matches AVESaberRenderer blend)
        // ══════════════════════════════════════════════════════════════════
        Pass
        {
            Name "Displace"
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDisplace
            #pragma target 3.0

            float4 fragDisplace(Varyings IN) : SV_Target
            {
                float2 uv=IN.uv;
                float  time=_SaberTime;
                float  speed=_NoiseSpeed*_NoiseScale;

                // Proportional displacement: original ran at >=720px, we may be smaller
                float2 ratio=_TexSize.xy/720.0;
                float2 glowDist=_Distortion/ratio;

                float2 newUV=(((uv*2.0-1.0)*ratio)+1.0)/2.0;
                int comp=(int)_NoiseComplexity;
                float2 disp=calcDisp(newUV,_DistType,_NoiseScale,time,_NoiseAR,
                                     _WindDir.xy,speed,comp)*glowDist;

                float4 color;
                if(_Distort>0.5)
                {
                    color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+disp);
                }
                else
                {
                    color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                    float a=glowDist.x>0.0001?disp.x/glowDist.x:0;
                    float b=glowDist.y>0.0001?disp.y/glowDist.y:0;
                    color*=lerp(saturate(length(float2(a,b))*5.0)*0.5,0.5,_Distortion);
                }
                color*=_Transparency;
                return color;
            }
            ENDHLSL
        }

        // ══════════════════════════════════════════════════════════════════
        // Pass 3: GlowBlend — same as Glow but composites onto outputRT
        // Used for the composite core glow pass
        // ══════════════════════════════════════════════════════════════════
        Pass
        {
            Name "GlowBlend"
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragGlowBlend
            #pragma target 3.0

            float4 fragGlowBlend(Varyings IN) : SV_Target
            {
                return computeGlow(IN.uv);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/InternalErrorShader"
}
