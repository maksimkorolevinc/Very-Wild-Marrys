Shader "Very Wild Berries/Sandbox/SemiToon Stylized"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)

        [Header(Stylized Shading)]
        _ShadowTint ("Shadow Tint", Color) = (0.64, 0.65, 0.78, 1)
        _RampThreshold ("Ramp Threshold", Range(0.0, 1.0)) = 0.48
        _RampSmoothness ("Ramp Smoothness", Range(0.01, 0.5)) = 0.22
        _DirectLightStrength ("Direct Light Strength", Range(0.0, 2.0)) = 0.95
        _GIStrength ("GI / Lightmap Strength", Range(0.0, 2.0)) = 1.0
        _AOStrength ("Stylized AO Strength", Range(0.0, 1.0)) = 0.55

        [Header(Stylized Specular)]
        _SpecularColor ("Specular Color", Color) = (1, 0.98, 0.94, 1)
        _SpecularStrength ("Specular Strength", Range(0.0, 1.0)) = 0.08
        _SpecularSize ("Specular Size", Range(0.005, 0.35)) = 0.06
        _SpecularSmoothness ("Specular Smoothness", Range(0.005, 0.25)) = 0.05

        [Header(Stylized Rim)]
        _RimColor ("Rim Color", Color) = (0.95, 0.97, 1.0, 1)
        _RimStrength ("Rim Strength", Range(0.0, 0.8)) = 0.14
        _RimPower ("Rim Power", Range(1.0, 8.0)) = 3.5

        [Header(Emission)]
        [Toggle(_EMISSION_ON)] _UseEmission ("Enable Emission", Float) = 0
        _EmissionMap ("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)

        [Header(Surface Options)]
        [Toggle(_USE_VERTEX_COLOR)] _UseVertexColor ("Use Vertex Color", Float) = 0
        [Toggle(_MIRROR_SHEEN)] _UseMirrorSheen ("Stylized Mirror Sheen", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #pragma shader_feature_local _EMISSION_ON
            #pragma shader_feature_local _USE_VERTEX_COLOR
            #pragma shader_feature_local _MIRROR_SHEEN

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _EmissionMap_ST;
                half4 _BaseColor;
                half4 _ShadowTint;
                half _RampThreshold;
                half _RampSmoothness;
                half _DirectLightStrength;
                half _GIStrength;
                half _AOStrength;
                half4 _SpecularColor;
                half _SpecularStrength;
                half _SpecularSize;
                half _SpecularSmoothness;
                half4 _RimColor;
                half _RimStrength;
                half _RimPower;
                half4 _EmissionColor;
                half _UseEmission;
                half _UseVertexColor;
                half _UseMirrorSheen;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 3);
                half fogFactor : TEXCOORD4;
                half4 color : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = NormalizeNormalPerVertex(normInputs.normalWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);

                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                OUTPUT_SH(output.normalWS, output.vertexSH);

                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                output.color = input.color;
                return output;
            }

            half StylizedRamp(half ndotl, half threshold, half smoothness)
            {
                half halfLambert = ndotl * 0.5h + 0.5h;
                return smoothstep(threshold - smoothness, threshold + smoothness, halfLambert);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 baseColor = tex.rgb * _BaseColor.rgb;
                #if defined(_USE_VERTEX_COLOR)
                    baseColor *= input.color.rgb;
                #endif

                #if defined(_DBUFFER)
                    ApplyDecalToBaseColor(input.positionCS, baseColor);
                #endif

                half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                half3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));

                // Baked GI (lightmap) or Light Probes (SH)
                half4 shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
                half3 bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, normalWS) * _GIStrength;

                // Soft chromatic shadow tint only on deep GI regions, preserving mid-tone indoor material fidelity
                half giLum = dot(bakedGI, half3(0.299h, 0.587h, 0.114h));
                half giTone = smoothstep(0.02h, 0.42h, giLum);
                half3 gentleGiTint = lerp(half3(1.0h, 1.0h, 1.0h), _ShadowTint.rgb, 0.35h);
                half3 styledGI = bakedGI * lerp(gentleGiTint, half3(1.0h, 1.0h, 1.0h), giTone);

                // Crisp stylized contact AO: real depth in floor/corner crevices without muddying open faces
                half directAO = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float2 normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(normalizedScreenSpaceUV);
                    half aoRaw = saturate(aoFactor.indirectAmbientOcclusion);
                    half aoVal = lerp(1.0h, aoRaw, _AOStrength);
                    styledGI *= lerp(half3(0.24h, 0.26h, 0.36h), half3(1.0h, 1.0h, 1.0h), aoVal);
                    directAO = lerp(1.0h, saturate(aoFactor.directAmbientOcclusion), _AOStrength);
                #endif

                // Main directional light with soft semi-toon ramp
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, shadowMask);

                half mainNdotL = dot(normalWS, mainLight.direction);
                half mainRamp = StylizedRamp(mainNdotL, _RampThreshold, _RampSmoothness);
                half mainShadow = smoothstep(0.04h, 0.96h, mainLight.distanceAttenuation * mainLight.shadowAttenuation);
                half mainLit = mainRamp * mainShadow;

                // Lift shadow side subtly with shadow tint so sunlit exteriors never look dead gray
                half3 mainLightContrib = mainLight.color * (mainLit * _DirectLightStrength * directAO);

                // Additional lights (point / spot): clean Lambertian-rooted ramp so 3D faces & cast shadows separate clearly
                half3 addLightContrib = half3(0.0h, 0.0h, 0.0h);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalWS = normalWS;
                    inputData.viewDirectionWS = viewDirWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light addLight = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                        half addNdotL = dot(normalWS, addLight.direction);
                        half addRamp = smoothstep(0.02h, 0.58h, addNdotL);
                        half addAtten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                        addLightContrib += addLight.color * (addRamp * addAtten * 0.95h * directAO);
                    LIGHT_LOOP_END
                #endif

                // Subtle stylized specular highlight
                half3 halfVec = SafeNormalize(mainLight.direction + viewDirWS);
                half NdotH = saturate(dot(normalWS, halfVec));
                half specEdge = 1.0h - _SpecularSize;
                half specMask = smoothstep(specEdge, specEdge + _SpecularSmoothness, NdotH);
                half3 specContrib = _SpecularColor.rgb * mainLight.color * (specMask * _SpecularStrength * mainLit);

                // Subtle stylized rim light
                half fresnel = pow(1.0h - saturate(dot(normalWS, viewDirWS)), _RimPower);
                half rimMask = smoothstep(0.32h, 0.78h, fresnel);
                half rimGate = saturate(mainLit * 0.55h + saturate(normalWS.y * 0.5h + 0.5h) * 0.45h + saturate(giLum) * 0.25h);
                half3 rimContrib = _RimColor.rgb * (rimMask * rimGate * _RimStrength);

                // Emission
                half3 emission = half3(0.0h, 0.0h, 0.0h);
                #if defined(_EMISSION_ON)
                    half3 emTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;
                    emission = emTex * _EmissionColor.rgb;
                #endif

                // Optional subtle cartoon diagonal mirror reflection sheen
                #if defined(_MIRROR_SHEEN)
                    half diag = input.uv.x * 0.72h + input.uv.y * 0.68h + dot(viewDirWS, normalWS) * 0.08h;
                    half stripe1 = smoothstep(0.50h, 0.52h, diag) * (1.0h - smoothstep(0.64h, 0.66h, diag));
                    half stripe2 = smoothstep(0.71h, 0.725h, diag) * (1.0h - smoothstep(0.76h, 0.775h, diag));
                    half sheen = saturate(stripe1 * 0.45h + stripe2 * 0.35h);
                    half gradV = lerp(0.90h, 1.06h, saturate(input.uv.y));
                    baseColor = baseColor * gradV + half3(0.24h, 0.27h, 0.30h) * sheen;
                #endif

                half3 finalColor = baseColor * (styledGI + mainLightContrib + addLightContrib) + specContrib + rimContrib + emission;
                finalColor = MixFog(finalColor, input.fogFactor);
                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif

                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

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
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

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

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }

            Cull Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex MetaVert
            #pragma fragment MetaFrag
            #pragma shader_feature_local _EMISSION_ON
            #pragma shader_feature_local _USE_VERTEX_COLOR
            #pragma shader_feature_local _MIRROR_SHEEN

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _EmissionMap_ST;
                half4 _BaseColor;
                half4 _ShadowTint;
                half _RampThreshold;
                half _RampSmoothness;
                half _DirectLightStrength;
                half _GIStrength;
                half _AOStrength;
                half4 _SpecularColor;
                half _SpecularStrength;
                half _SpecularSize;
                half _SpecularSmoothness;
                half4 _RimColor;
                half _RimStrength;
                half _RimPower;
                half4 _EmissionColor;
                half _UseEmission;
                half _UseVertexColor;
                half _UseMirrorSheen;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
            };

            Varyings MetaVert(Attributes input)
            {
                Varyings output;
                output.positionCS = UnityMetaVertexPosition(input.positionOS.xyz, input.uv1, input.uv2);
                output.uv = TRANSFORM_TEX(input.uv0, _BaseMap);
                output.color = input.color;
                return output;
            }

            half4 MetaFrag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = tex.rgb * _BaseColor.rgb;
                #if defined(_USE_VERTEX_COLOR)
                    albedo *= input.color.rgb;
                #endif

                half3 emission = half3(0.0h, 0.0h, 0.0h);
                #if defined(_EMISSION_ON)
                    half3 emTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;
                    emission = emTex * _EmissionColor.rgb;
                #endif

                MetaInput metaInput = (MetaInput)0;
                metaInput.Albedo = albedo;
                metaInput.Emission = emission;
                return UnityMetaFragment(metaInput);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
