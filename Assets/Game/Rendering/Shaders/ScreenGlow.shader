Shader "UI/ScreenGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        [HDR] _EmissionColor ("Glow Color", Color) = (1.45, 0.7, 2.4, 1)
        _CoreWidth ("Luminous Edge Width", Range(0.002, 0.02)) = 0.009
        _GlowRadius ("Halo Radius", Range(0.02, 0.12)) = 0.1
        _GlowStrength ("Halo Strength", Range(0, 0.5)) = 0.25
        _CornerRadius ("Corner Radius", Range(0, 0.06)) = 0.015
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Back
        ZTest LEqual
        ZWrite Off
        Blend One One
        ColorMask RGB

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _EmissionColor;
                float _CoreWidth;
                float _GlowRadius;
                float _GlowStrength;
                float _CornerRadius;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // The bezel starts at UV 0..1. The RawImage extends its geometry and UVs together.
                float2 corner = abs(input.uv - 0.5) - (0.5 - _CornerRadius);
                float edge = length(max(corner, 0.0)) + min(max(corner.x, corner.y), 0.0) - _CornerRadius;
                float antialias = fwidth(edge);
                float core = 1.0 - smoothstep(_CoreWidth * 0.2, _CoreWidth + antialias, abs(edge));
                float halo = 1.0 - smoothstep(0.0, _GlowRadius, edge);
                halo = halo * halo * smoothstep(-_CoreWidth * 1.8, 0.0, edge);
                half3 emission = _EmissionColor.rgb * input.color.rgb * input.color.a;
                return half4(emission * (core + halo * _GlowStrength), 0.0);
            }
            ENDHLSL
        }
    }
}
