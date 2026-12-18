Shader "Custom/BoxScanPulse"
{
    Properties
    {
        [Header(Pulse Settings)]
        _PulseActive ("Pulse Active", Float) = 0
        _PulseColor ("Pulse Color", Color) = (1, 0.8, 0, 1)
        _PulseSpeed ("Pulse Speed", Float) = 3.0
        _PulseIntensity ("Pulse Intensity", Range(0, 2)) = 0.5
        _FresnelPower ("Fresnel Power", Float) = 2.0

        [Header(Success Flash)]
        _FlashAmount ("Flash Amount", Range(0, 1)) = 0
        _FlashColor ("Flash Color", Color) = (0, 1, 0.3, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "ScanPulseOverlay"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 viewDirWS  : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float _PulseActive;
                half4 _PulseColor;
                float _PulseSpeed;
                float _PulseIntensity;
                float _FresnelPower;
                float _FlashAmount;
                half4 _FlashColor;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.normalWS   = normInputs.normalWS;
                OUT.viewDirWS  = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Fresnel rim
                float fresnel = pow(1.0 - saturate(dot(normalize(IN.normalWS), normalize(IN.viewDirWS))), _FresnelPower);

                // Pulse glow (sin wave 0..1)
                float pulse = (sin(_Time.y * _PulseSpeed) + 1.0) * 0.5;
                half3 pulseGlow = _PulseColor.rgb * fresnel * pulse * _PulseIntensity * _PulseActive;

                // Success flash (uniform green tint, no fresnel needed)
                half3 flashGlow = _FlashColor.rgb * _FlashAmount;

                half3 finalColor = pulseGlow + flashGlow;

                // Discard fully transparent pixels to avoid z-fighting
                half totalIntensity = dot(finalColor, half3(0.299, 0.587, 0.114));
                if (totalIntensity < 0.001) discard;

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
