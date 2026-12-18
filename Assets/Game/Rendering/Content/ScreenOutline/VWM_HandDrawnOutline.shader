Shader "Very Wild Marry's/Hand Drawn Screen Outline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (0.035, 0.025, 0.02, 1)
        _Thickness ("Thickness", Range(0.5, 4.0)) = 1.35
        _DepthThreshold ("Depth Threshold", Range(0.0001, 0.05)) = 0.0025
        _NormalThreshold ("Normal Threshold", Range(0.01, 1.0)) = 0.18
        _WobbleStrength ("Hand Drawn Wobble", Range(0, 1)) = 0.22
        _WobbleScale ("Wobble Scale", Range(1, 64)) = 18
        _InkVariation ("Ink Variation", Range(0, 0.5)) = 0.12
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Opaque"
        }

        Pass
        {
            Name "HandDrawnOutline"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float4 _OutlineColor;
            float _Thickness;
            float _DepthThreshold;
            float _NormalThreshold;
            float _WobbleStrength;
            float _WobbleScale;
            float _InkVariation;

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float EdgeAt(float2 uv, float2 pixelOffset)
            {
                float centerDepth = SampleSceneDepth(uv);
                float3 centerNormal = SampleSceneNormals(uv);

                float2 texel = _BlitTexture_TexelSize.xy * pixelOffset;

                float dL = SampleSceneDepth(uv + float2(-texel.x, 0));
                float dR = SampleSceneDepth(uv + float2( texel.x, 0));
                float dD = SampleSceneDepth(uv + float2(0, -texel.y));
                float dU = SampleSceneDepth(uv + float2(0,  texel.y));

                float3 nL = SampleSceneNormals(uv + float2(-texel.x, 0));
                float3 nR = SampleSceneNormals(uv + float2( texel.x, 0));
                float3 nD = SampleSceneNormals(uv + float2(0, -texel.y));
                float3 nU = SampleSceneNormals(uv + float2(0,  texel.y));

                float depthDelta =
                    max(max(abs(centerDepth - dL), abs(centerDepth - dR)),
                        max(abs(centerDepth - dD), abs(centerDepth - dU)));

                float normalDelta =
                    max(max(1.0 - saturate(dot(centerNormal, nL)),
                            1.0 - saturate(dot(centerNormal, nR))),
                        max(1.0 - saturate(dot(centerNormal, nD)),
                            1.0 - saturate(dot(centerNormal, nU))));

                float depthEdge = smoothstep(_DepthThreshold, _DepthThreshold * 2.25, depthDelta);
                float normalEdge = smoothstep(_NormalThreshold, _NormalThreshold * 1.65, normalDelta);

                return saturate(max(depthEdge, normalEdge));
            }

            half4 Frag(Varyings input) : SV_Target0
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                // Pixel-stable wobble so lines feel hand drawn but do not swim wildly.
                float2 pixel = uv * _ScreenParams.xy;
                float coarseNoise = Hash21(floor(pixel / max(_WobbleScale, 1.0)));
                float fineNoise = Hash21(floor(pixel * 0.5 + 17.0));
                float wobble = (coarseNoise * 2.0 - 1.0) * _WobbleStrength;

                float thickness = max(0.5, _Thickness + wobble);
                float edge = EdgeAt(uv, thickness.xx);

                // Tiny density variation keeps the line from looking digitally uniform.
                float density = saturate(1.0 - (fineNoise - 0.5) * _InkVariation);
                edge *= density;

                // Diagnostic: solid magenta proves the fullscreen pass is executing.
                return half4(1, 0, 1, 1);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
