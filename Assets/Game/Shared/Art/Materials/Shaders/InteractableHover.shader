// -----------------------------------------------------------------------------
// NOTE
// -----------------------------------------------------------------------------
// Этот shader теперь является ТОЛЬКО configuration carrier для Hover.mat.
// HoverHighlightManager читает из материала цвет / ширину / opacity / softness,
// но сам material больше НЕ добавляется к Renderer объекта.
//
// Реальная отрисовка происходит через:
//   Assets/Rendering/HoverOutline/HoverMask.shader
//   Assets/Rendering/HoverOutline/HoverComposite.shader
//   HoverOutlineFeature
//
// Такой подход и даёт ровный rounded screen-space silhouette через стены.
Shader "Custom/InteractableHover"
{
    Properties
    {
        [Header(OUTLINE)]
        _HighlightColor ("Color", Color) = (0.12, 1.0, 0.30, 1.0)
        _OutlineWidth ("Thickness (pixels)", Range(0.5, 16.0)) = 4.5
        _OutlineOpacity ("Opacity", Range(0.0, 1.0)) = 1.0
        _OutlineSoftness ("Rounded Edge Softness", Range(0.0, 1.0)) = 0.8

        [Header(HIGHLIGHT)]
        _FillOpacity ("Surface Glow", Range(0.0, 0.25)) = 0.06
        _HighlightIntensity ("Fade / Intensity", Range(0.0, 2.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ConfigurationOnly"
            ColorMask 0
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
