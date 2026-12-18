Shader "UI/SurveillanceCCTV"
{
    Properties
    {
        [PerRendererData] _MainTex ("Feed Texture", 2D) = "black" {}
        _Color ("Tint", Color) = (0.94, 0.96, 0.94, 1)
        _Contrast ("Contrast", Range(0.8, 2.2)) = 1.28
        _Brightness ("Brightness", Range(-0.3, 0.3)) = 0.03
        _BarrelDistortion ("Fisheye Distortion", Range(0, 0.35)) = 0.13
        _VignetteStrength ("Vignette Strength", Range(0, 1.5)) = 0.82
        _ScanlineStrength ("Scanline Strength", Range(0, 0.5)) = 0.16
        _GrainStrength ("Grain Strength", Range(0, 0.4)) = 0.11
        _TrackingStrength ("VHS Tracking Line", Range(0, 1)) = 0.72
        _StaticBurst ("Channel Switch Static", Range(0, 1)) = 0.0
        _EffectTime ("Effect Time", Float) = 0.0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 localPos : TEXCOORD1;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Contrast;
            float _Brightness;
            float _BarrelDistortion;
            float _VignetteStrength;
            float _ScanlineStrength;
            float _GrainStrength;
            float _TrackingStrength;
            float _StaticBurst;
            float _EffectTime;
            float4 _ClipRect;

            float hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.localPos = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _EffectTime > 0.0001 ? _EffectTime : _Time.y;

                // Subtle wide-angle CCTV fisheye barrel distortion with auto-zoom to fill edges cleanly
                float2 centered = i.uv * 2.0 - 1.0;
                float r2 = dot(centered, centered);
                float zoom = 1.0 / (1.0 + _BarrelDistortion * 1.15);
                float2 warpedCentered = centered * zoom * (1.0 + _BarrelDistortion * r2);
                float2 uv = warpedCentered * 0.5 + 0.5;

                // Mask outside barrel edges cleanly
                float edgeMask = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);

                // VHS horizontal tracking band (reference photo style: bright jagged horizontal tape interference)
                float bandCenter = frac(0.24 - t * 0.045);
                float bandDist = abs(uv.y - bandCenter);
                float bandProfile = saturate(1.0 - bandDist / 0.026);
                bandProfile = bandProfile * bandProfile;

                // Second fainter rolling tape line
                float band2Center = frac(0.72 + t * 0.021);
                float band2Profile = saturate(1.0 - abs(uv.y - band2Center) / 0.014);
                band2Profile *= band2Profile * 0.55;

                float totalBand = saturate(bandProfile + band2Profile) * _TrackingStrength;

                // Horizontal VHS tape tear jitter inside tracking band + subtle line wobble
                float rowSeed = floor(uv.y * 240.0) + floor(t * 24.0) * 19.37;
                float rowJitter = (hash11(rowSeed) - 0.5) * 0.045 * totalBand;
                float subtleWobble = sin(uv.y * 42.0 + t * 14.0) * 0.0008;
                float2 sampleUV = saturate(float2(uv.x + rowJitter + subtleWobble, uv.y));

                // Sample feed with tiny analog horizontal smear (VHS chroma/luma softness)
                float3 cCenter = tex2D(_MainTex, sampleUV).rgb;
                float3 cLeft = tex2D(_MainTex, saturate(sampleUV + float2(-0.0022, 0.0))).rgb;
                float3 cRight = tex2D(_MainTex, saturate(sampleUV + float2(0.0022, 0.0))).rgb;
                float3 rgb = cCenter * 0.62 + (cLeft + cRight) * 0.19;

                // Monochrome CCTV / IR-style luminance conversion
                float luma = dot(rgb, float3(0.299, 0.587, 0.114));

                // High-contrast security cam tone curve
                luma = saturate((luma - 0.5) * _Contrast + 0.5 + _Brightness);
                // Slight highlight lift & shadow crush
                luma = smoothstep(0.02, 0.96, luma);

                // Subtle CRT / interlaced scanlines
                float scan = 0.5 + 0.5 * sin(uv.y * 540.0);
                luma *= (1.0 - _ScanlineStrength * scan);

                // Animated fine film grain / sensor static
                float2 grainCoord = floor(i.uv * float2(380.0, 220.0)) + floor(t * 22.0) * float2(17.1, 31.7);
                float grain = (hash12(grainCoord) - 0.5) * 2.0;
                luma += grain * _GrainStrength;

                // Bright white snow speckles along the VHS tracking tear (like the reference image!)
                float2 tearCoord = floor(float2(i.uv.x * 260.0, i.uv.y * 180.0)) + floor(t * 30.0) * float2(7.3, 13.1);
                float tearNoise = hash12(tearCoord);
                float tearWhite = smoothstep(0.32, 0.92, tearNoise) * totalBand;
                luma = lerp(luma, 0.96, saturate(tearWhite * 0.92));

                // Subtle exposure flicker
                float flicker = 1.0 + (hash11(floor(t * 15.0)) - 0.5) * 0.025;
                luma *= flicker;

                // Channel switch snow static burst
                if (_StaticBurst > 0.001)
                {
                    float2 burstCoord = floor(i.uv * float2(240.0, 140.0)) + floor(t * 48.0) * float2(29.3, 11.7);
                    float burstNoise = hash12(burstCoord);
                    luma = lerp(luma, burstNoise, saturate(_StaticBurst));
                }

                // Strong CCTV corner vignette (darkens corners like reference)
                float vignette = saturate(1.0 - r2 * 0.42 * _VignetteStrength);
                vignette = pow(vignette, 1.35);
                luma *= vignette * edgeMask;

                fixed4 col = fixed4(saturate(luma) * i.color.rgb, i.color.a);

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.localPos.xy, _ClipRect);
                #endif

                return col;
            }
            ENDCG
        }
    }
}
