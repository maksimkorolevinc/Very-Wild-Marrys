Shader "Hidden/VWM/HoverComposite"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "HoverComposite"

            ZWrite Off
            ZTest Always
            Cull Off
            ColorMask RGB
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_HoverMask);

            float4 _HoverClipRect;
            float2 _HoverMaskTexelSize;
            half4 _OutlineColor;
            float4 _OutlineParameters; // Width in pixels, opacity, softness, intensity.
            float _FillOpacity;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(uint vertex : SV_VertexID)
            {
                const uint corners[6] = { 0, 1, 2, 2, 1, 3 };
                uint corner = corners[vertex];
                float2 uv = float2(corner & 1, corner >> 1);
                float2 clip = lerp(_HoverClipRect.xy, _HoverClipRect.zw, uv);
                clip.y *= _ProjectionParams.x;
                uv.y = (uv.y - 0.5) * _ProjectionParams.x + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1.0 - uv.y;
                #endif

                Varyings output;
                output.positionCS = float4(clip, UNITY_NEAR_CLIP_VALUE, 1.0);
                output.uv = uv;
                return output;
            }

            float SampleMask(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_HoverMask, sampler_LinearClamp, uv).r;
            }

            float CircularDilate(float2 uv)
            {
                const int radius = 5;
                float2 texel = _HoverMaskTexelSize * (_OutlineParameters.x / radius);
                float maximum = 0.0;
                [unroll]
                for (int y = -radius; y <= radius; y++)
                {
                    [unroll]
                    for (int x = -radius; x <= radius; x++)
                    {
                        if (x * x + y * y <= radius * radius)
                            maximum = max(maximum, SampleMask(uv + float2(x, y) * texel));
                    }
                }
                return maximum;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float centerMask = SampleMask(input.uv);
                float outline = 0.0;
                // Fully covered pixels only need tint, regardless of neighboring coverage.
                [branch]
                if (centerMask < 0.999)
                {
                    float rawOutline = saturate(CircularDilate(input.uv) - centerMask);
                    float softness = _OutlineParameters.z;
                    outline = smoothstep(lerp(0.35, 0.04, softness), lerp(0.80, 0.55, softness), rawOutline);
                }

                float intensity = _OutlineParameters.w;
                float outlineAlpha = saturate(outline * _OutlineColor.a * _OutlineParameters.y * saturate(intensity));
                float fillAlpha = saturate(centerMask * _FillOpacity * saturate(intensity));
                // Both layers use the same RGB, so one blend reproduces tint followed by the outline.
                return half4(_OutlineColor.rgb * intensity, outlineAlpha + fillAlpha * (1.0 - outlineAlpha));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
