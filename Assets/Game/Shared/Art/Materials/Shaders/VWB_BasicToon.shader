Shader "Very Wild Berries/Basic Toon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Main Texture", 2D) = "white" {}
        [HideInInspector] _MainTex ("Legacy Main Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1,1,1,1)

        _1st_ShadeColor ("First Shade Color", Color) = (0.72,0.72,0.72,1)
        _2nd_ShadeColor ("Second Shade Color", Color) = (0.45,0.45,0.45,1)
        _1st_ShadeColor_Step ("First Shade Step", Range(0,1)) = 0.5
        _2nd_ShadeColor_Step ("Second Shade Step", Range(0,1)) = 0.25
        _ShadeFeather ("Shade Feather", Range(0.001,0.25)) = 0.03

        [HideInInspector] _Cutoff ("Cutoff", Range(0,1)) = 0
        [Toggle] _UseOutline ("Hand-Drawn Outline", Float) = 1
        _Outline_Color ("Outline Color", Color) = (0.035,0.025,0.02,1)
        _OutlineWidth ("Outline Thickness", Range(0.01,0.45)) = 0.16
        _OutlineSoftness ("Outline Softness", Range(0.001,0.2)) = 0.035
        _OutlineWobble ("Hand-Drawn Wobble", Range(0,0.25)) = 0.07
        _OutlineWobbleScale ("Wobble Scale", Range(0.1,30)) = 7
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Opaque"
            "Queue"="Geometry"
            "UniversalMaterialType"="Unlit"
        }
        LOD 100

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode"="UniversalForwardOnly" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _1st_ShadeColor;
                half4 _2nd_ShadeColor;
                half _1st_ShadeColor_Step;
                half _2nd_ShadeColor_Step;
                half _ShadeFeather;
                half _Cutoff;
                half _UseOutline;
                half4 _Outline_Color;
                half _OutlineWidth;
                half _OutlineSoftness;
                half _OutlineWobble;
                half _OutlineWobbleScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS);

                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = NormalizeNormalPerVertex(nrm.normalWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 baseColor = tex.rgb * _BaseColor.rgb;

                half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half ndotl = saturate(dot(normalWS, mainLight.direction));
                half lightValue = ndotl * mainLight.distanceAttenuation * mainLight.shadowAttenuation;
                half feather = max(_ShadeFeather, 0.001h);

                half band2 = smoothstep(
                    _2nd_ShadeColor_Step - feather,
                    _2nd_ShadeColor_Step + feather,
                    lightValue);

                half band1 = smoothstep(
                    _1st_ShadeColor_Step - feather,
                    _1st_ShadeColor_Step + feather,
                    lightValue);

                half3 dark = baseColor * _2nd_ShadeColor.rgb;
                half3 mid = baseColor * _1st_ShadeColor.rgb;
                half3 lit = baseColor;

                half3 toon = lerp(dark, mid, band2);
                toon = lerp(toon, lit, band1);

                half3 ambient = SampleSH(normalWS) * baseColor * 0.35h;
                half3 color = max(toon * mainLight.color, ambient);

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFrag(Varyings input) : SV_Target0
            {
                half3 n = normalize(input.normalWS);

                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(n);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = half3(PackFloat2To888(remappedOctNormalWS));
                    return half4(packedNormalWS, 0.0h);
                #else
                    return half4(NormalizeNormalPerPixel(n), 0.0h);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
