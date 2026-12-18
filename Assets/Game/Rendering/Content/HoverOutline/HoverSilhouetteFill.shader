Shader "Hidden/VWM/HoverSilhouetteFill"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ResolveOuterSilhouette"

            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            StructuredBuffer<uint2> _HoverLineExtents;
            float _HoverMaskHeight;

            float4 Vert(uint vertex : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(vertex);
            }

            half Frag(float4 position : SV_POSITION) : SV_Target
            {
                uint2 pixel = (uint2)position.xy;
                uint2 row = _HoverLineExtents[pixel.y];
                uint2 column = _HoverLineExtents[(uint)_HoverMaskHeight + pixel.x];

                // A hole has coverage on both sides on its row and its column.
                return (pixel.x >= row.x && pixel.x < row.y &&
                        pixel.y >= column.x && pixel.y < column.y) ? 1.0h : 0.0h;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
