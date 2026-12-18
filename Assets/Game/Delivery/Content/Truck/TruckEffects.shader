Shader "Very Wild Berries/Truck Effects"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1,1,1,1)
        [Toggle] _Puff ("Dust Puff", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }

        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #pragma vertex Vert
            #pragma fragment Frag

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Puff;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color * _BaseColor;
                output.uv = input.uv;
                return output;
            }

            float Merge(float a, float b)
            {
                float overlap = max(0.12 - abs(a - b), 0.0);
                return min(a, b) - overlap * overlap * 2.08333;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Puff < 0.5)
                {
                    float edge = 1.0 - smoothstep(0.19, 0.50, abs(input.uv.y - 0.5));
                    float tread = 0.82 + 0.18 * smoothstep(-0.2, 0.5,
                        sin(22.0 * input.uv.x + 7.0 * abs(input.uv.y - 0.5)));
                    return half4(input.color.rgb, input.color.a * edge * tread);
                }

                float2 coordinate = input.uv * 2.0 - 1.0;
                float middle = length(coordinate - float2(-0.08, 0.18)) - 0.59;
                float left = length(coordinate - float2(-0.46, -0.15)) - 0.40;
                float right = length(coordinate - float2(0.41, -0.10)) - 0.43;
                float bottom = length(coordinate - float2(0.00, -0.29)) - 0.40;
                float shape = Merge(Merge(middle, left), Merge(right, bottom));
                float coverage = 1.0 - smoothstep(-0.018, 0.049, shape);
                float rim = smoothstep(-0.15, -0.064, shape);
                float light = smoothstep(-0.19, -0.08, coordinate.y + 0.11 * cos(coordinate.x * 5.4));
                half3 shade = input.color.rgb * lerp(0.58, 1.0, light) * (1.0 - rim * 0.33);
                return half4(shade, input.color.a * coverage);
            }
            ENDHLSL
        }
    }
}
