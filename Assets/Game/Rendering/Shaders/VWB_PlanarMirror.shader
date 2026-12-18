Shader "VWB/PlanarMirror"
{
    Properties
    {
        _ReflectionTex ("Reflection Texture", 2D) = "black" {}
        _Tint ("Glass Tint", Color) = (0.93, 0.97, 1.0, 1.0)
        _FallbackColor ("Fallback Color", Color) = (0.64, 0.74, 0.82, 1.0)
        _ReflectionStrength ("Reflection Strength", Range(0, 1)) = 0.93
        _FresnelStrength ("Fresnel Edge Sheen", Range(0, 0.5)) = 0.14
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 3.5
        _SheenStrength ("Stylized Diagonal Sheen", Range(0, 0.25)) = 0.055
        _HasReflection ("Has Reflection", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _FallbackColor;
                half _ReflectionStrength;
                half _FresnelStrength;
                half _FresnelPower;
                half _SheenStrength;
                half _HasReflection;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.screenPos = ComputeScreenPos(posInputs.positionCS);
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = NormalizeNormalPerVertex(normInputs.normalWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                half3 refl = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, saturate(screenUV)).rgb;

                half3 baseCol = lerp(_FallbackColor.rgb, refl * _Tint.rgb, saturate(_HasReflection * _ReflectionStrength));

                // Subtle Fresnel glass edge gloss
                float3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));
                float ndotv = saturate(dot(normalize(IN.normalWS), viewDirWS));
                half fresnel = pow(1.0 - ndotv, _FresnelPower) * _FresnelStrength;

                // Subtle stylized comic diagonal sheen across glass surface
                float diag = IN.uv.x * 0.72 + IN.uv.y * 0.42;
                half band1 = smoothstep(0.50, 0.56, diag) * (1.0 - smoothstep(0.62, 0.68, diag));
                half band2 = smoothstep(0.71, 0.74, diag) * (1.0 - smoothstep(0.77, 0.80, diag)) * 0.55;
                half sheen = (band1 + band2) * _SheenStrength;

                half3 finalCol = baseCol + half3(0.92, 0.96, 1.0) * (fresnel + sheen);
                return half4(finalCol, 1.0);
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
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings DepthOnlyVertex(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthOnlyFragment(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings DepthNormalsVertex(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(IN.normalOS));
                return OUT;
            }

            half4 DepthNormalsFragment(Varyings IN) : SV_Target
            {
                float3 n = NormalizeNormalPerPixel(IN.normalWS);
                return half4(n * 0.5 + 0.5, 0.0);
            }
            ENDHLSL
        }
    }
}
