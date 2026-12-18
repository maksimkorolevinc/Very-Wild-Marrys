Shader "Hidden/VWM/HoverMask"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "HoverMask"

            Cull Back
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _VWMHoverCrop;

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 position = TransformObjectToHClip(input.positionOS);
                float2 bias = _VWMHoverCrop.zw;
                bias.y *= _ProjectionParams.x;
                position.xy = position.xy * _VWMHoverCrop.xy + position.w * bias;
                return position;
            }

            half Frag() : SV_Target
            {
                // All selected front faces contribute the same coverage. Scene depth is irrelevant.
                return 1.0h;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
