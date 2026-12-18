Shader "Hidden/ScreenSpaceCavity"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "ScreenSpaceCavity"

            HLSLPROGRAM
            #pragma vertex   Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _DEBUG_CAVITY _DEBUG_CURVATURE _DEBUG_BOTH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(ScreenSpaceCavityParams)
                // Cavity
                float  _CavityRadius;
                float  _CavityIntensity;
                half4  _CavityColor;
                int    _CavitySamples;

                // Curvature
                float  _CurvatureIntensity;
                half4  _CurvatureHighlightColor;
                half4  _CurvatureValleyColor;

                // Low-poly hand-drawn outline
                float  _OutlineEnabled;
                half4  _OutlineColor;
                float  _OutlineThickness;
                float  _OutlineDepthThreshold;
                float  _OutlineNormalThreshold;
                float  _OutlineWobble;
                float  _OutlineWobbleScale;
                float  _OutlineInkVariation;

                // Distance fade
                float  _FadeStart;
                float  _FadeEnd;
            CBUFFER_END

            // Blit.hlsl provides:
            // - Vert() vertex function that outputs float2 texcoord in Varyings.texcoord
            // - TEXTURE2D_X(_BlitTexture) / SAMPLER(sampler_BlitTexture)
            // - _BlitTexture_TexelSize

            float GetLinearDepth(float2 uv)
            {
                float rawDepth = SampleSceneDepth(uv);
                return LinearEyeDepth(rawDepth, _ZBufferParams);
            }

            float3 GetNormal(float2 uv)
            {
                return SampleSceneNormals(uv);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half ComputeOutline(float2 uv, float3 centerNormal, float centerDepth)
            {
                if (_OutlineEnabled < 0.5)
                    return 0.0h;

                float2 pixel = uv * _ScreenParams.xy;
                float coarse = Hash21(floor(pixel / max(_OutlineWobbleScale, 1.0)));
                float fine   = Hash21(floor(pixel * 0.5 + 17.0));

                // Slightly uneven pixel radius gives the contour a hand-inked feel,
                // but keeps it screen-space stable (important for sharp low-poly meshes).
                float radius = max(0.5, _OutlineThickness + (coarse * 2.0 - 1.0) * _OutlineWobble);
                float2 texel = _BlitTexture_TexelSize.xy * radius;

                float dL = GetLinearDepth(clamp(uv + float2(-texel.x, 0), 0.001, 0.999));
                float dR = GetLinearDepth(clamp(uv + float2( texel.x, 0), 0.001, 0.999));
                float dD = GetLinearDepth(clamp(uv + float2(0, -texel.y), 0.001, 0.999));
                float dU = GetLinearDepth(clamp(uv + float2(0,  texel.y), 0.001, 0.999));

                float3 nL = GetNormal(clamp(uv + float2(-texel.x, 0), 0.001, 0.999));
                float3 nR = GetNormal(clamp(uv + float2( texel.x, 0), 0.001, 0.999));
                float3 nD = GetNormal(clamp(uv + float2(0, -texel.y), 0.001, 0.999));
                float3 nU = GetNormal(clamp(uv + float2(0,  texel.y), 0.001, 0.999));

                // Relative depth jump = stable contour thickness across distance.
                float depthScale = max(centerDepth, 0.25);
                float depthDelta =
                    max(max(abs(centerDepth - dL), abs(centerDepth - dR)),
                        max(abs(centerDepth - dD), abs(centerDepth - dU))) / depthScale;

                // This is what makes sharp low-poly creases readable without
                // painting whole faces black.
                float normalDelta =
                    max(max(1.0 - saturate(dot(centerNormal, nL)),
                            1.0 - saturate(dot(centerNormal, nR))),
                        max(1.0 - saturate(dot(centerNormal, nD)),
                            1.0 - saturate(dot(centerNormal, nU))));

                float depthEdge = smoothstep(
                    _OutlineDepthThreshold,
                    _OutlineDepthThreshold * 1.8,
                    depthDelta);

                float normalEdge = smoothstep(
                    _OutlineNormalThreshold,
                    _OutlineNormalThreshold * 1.55,
                    normalDelta);

                half edge = (half)saturate(max(depthEdge, normalEdge));

                // Tiny ink-density variation: visible up close, but not noisy.
                half inkDensity = (half)saturate(1.0 - (fine - 0.5) * _OutlineInkVariation);
                return edge * inkDensity;
            }

            // Cavity: compare center normal against neighbors in a golden-angle ring
            half ComputeCavity(float2 uv, float3 centerNormal, float centerDepth)
            {
                float2 texelSize = _BlitTexture_TexelSize.xy;
                float  radiusPx  = _CavityRadius;
                half   cavity    = 0.0;

                // Adaptive radius: scale inversely with depth
                float depthScale = clamp(1.0 / (centerDepth * 0.1 + 1.0), 0.1, 1.0);
                radiusPx *= depthScale;

                int samples = _CavitySamples;

                for (int i = 0; i < samples; i++)
                {
                    // Golden angle distribution for uniform coverage
                    float angle  = (float)i * 2.39996323;
                    float radius = radiusPx * ((float)(i + 1) / (float)samples);

                    float2 offset   = float2(cos(angle), sin(angle)) * radius * texelSize;
                    float2 sampleUV = clamp(uv + offset, 0.001, 0.999);

                    float3 sampleNormal = GetNormal(sampleUV);
                    float  sampleDepth  = GetLinearDepth(sampleUV);

                    // Normal divergence → cavity
                    half normalDiff = 1.0 - saturate(dot(centerNormal, sampleNormal));

                    // Depth-aware weighting to avoid halos at big depth jumps
                    float depthDiff   = abs(centerDepth - sampleDepth);
                    float depthWeight = 1.0 - saturate(depthDiff / (centerDepth * 0.05 + 0.01));

                    cavity += normalDiff * depthWeight;
                }

                return cavity / (half)samples;
            }

            // Curvature: Laplacian of depth → convex/concave
            half ComputeCurvature(float2 uv, float centerDepth)
            {
                float2 texelSize = _BlitTexture_TexelSize.xy;

                float dL = GetLinearDepth(uv + float2(-texelSize.x, 0));
                float dR = GetLinearDepth(uv + float2( texelSize.x, 0));
                float dU = GetLinearDepth(uv + float2(0,  texelSize.y));
                float dD = GetLinearDepth(uv + float2(0, -texelSize.y));

                float laplacian = (dL + dR + dU + dD) - 4.0 * centerDepth;
                laplacian /= (centerDepth * 0.01 + 0.001);

                return (half)clamp(laplacian, -1.0, 1.0);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.texcoord;

                // Scene color from the blit source
                half4  sceneColor   = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float3 centerNormal = GetNormal(uv);
                float  centerDepth  = GetLinearDepth(uv);

                // ── Cavity
                half cavityMask = saturate(ComputeCavity(uv, centerNormal, centerDepth) * _CavityIntensity);

                // ── Curvature
                half curvatureRaw = ComputeCurvature(uv, centerDepth);
                half convex  = saturate( curvatureRaw * _CurvatureIntensity);
                half concave = saturate(-curvatureRaw * _CurvatureIntensity);

                // ── Low-poly outline
                half outlineMask = ComputeOutline(uv, centerNormal, centerDepth);

                // ── Distance fade
                half fadeFactor = 1.0 - saturate((centerDepth - _FadeStart) / max(_FadeEnd - _FadeStart, 0.001));
                cavityMask *= fadeFactor;
                convex     *= fadeFactor;
                concave    *= fadeFactor;
                outlineMask *= fadeFactor;

                // ── Debug views
                #if defined(_DEBUG_CAVITY)
                    return half4(1.0 - cavityMask, 1.0 - cavityMask, 1.0 - cavityMask, 1.0);
                #elif defined(_DEBUG_CURVATURE)
                    return half4(concave, convex, 0.0, 1.0);
                #elif defined(_DEBUG_BOTH)
                    return half4(1.0 - cavityMask + concave, 1.0 - cavityMask + convex, 1.0 - cavityMask, 1.0);
                #endif

                // ── Composite onto scene
                // Cavity: darken creases
                half3 result = lerp(sceneColor.rgb, _CavityColor.rgb, cavityMask);

                // Curvature: brighten ridges, darken valleys
                result = lerp(result, result * _CurvatureValleyColor.rgb, concave);
                result += _CurvatureHighlightColor.rgb * convex;

                // Draw last so the ink stays crisp over cavity/curvature.
                result = lerp(result, _OutlineColor.rgb, outlineMask * _OutlineColor.a);

                return half4(result, sceneColor.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
