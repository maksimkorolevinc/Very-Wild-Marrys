Shader "Custom/LowPolyCavity"
{
    Properties
    {
        [MainTexture] _BaseMap("Palette (Base Map)", 2D) = "white" {}
        [NoScaleOffset] _EmissionMap("Emission Map", 2D) = "black" {}
        
        [Space(10)]
        [HDR] _EdgeColor("Edge Color", Color) = (1, 1, 1, 1)
        _EdgeStrength("Edge Strength", Range(0, 10)) = 5.0
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Opaque" 
            "RenderPipeline" = "UniversalPipeline" 
            "Queue" = "Geometry" 
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            // Подключаем библиотеки URP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS  : SV_POSITION;
                float3 positionWS   : TEXCOORD1;
                float3 normalWS     : NORMAL;
                float2 uv           : TEXCOORD0;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _EdgeColor;
                float _EdgeStrength;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                // Трансформации координат
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionHCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 1. Читаем текстуры (палитра и свечение)
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv);

                // 2. Вычисление граней (Cavity/Edges) через производные экрана
                float3 normalWS = normalize(input.normalWS);
                float3 ddxNormal = ddx(normalWS);
                float3 ddyNormal = ddy(normalWS);
                float edge = length(abs(ddxNormal) + abs(ddyNormal));
                float edgeMask = saturate(edge * _EdgeStrength);

                // 3. Базовое освещение URP (Главный свет + Окружение)
                Light mainLight = GetMainLight();
                half NdotL = saturate(dot(normalWS, mainLight.direction));
                
                // Считаем диффузный свет с учетом теней
                half3 diffuse = mainLight.color * NdotL * mainLight.distanceAttenuation * mainLight.shadowAttenuation;
                // Считаем отраженный свет окружения (чтобы тени не были черными)
                half3 ambient = SampleSH(normalWS);
                
                half3 finalColor = albedo.rgb * (diffuse + ambient);

                // 4. Накладываем цвет граней и карту свечения
                finalColor = lerp(finalColor, _EdgeColor.rgb, edgeMask);
                finalColor += emission.rgb;

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        // Подтягиваем проходы теней и глубины из стандартного шейдера URP,
        // чтобы этот шейдер правильно работал с SSAO и отбрасывал тени.
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
}