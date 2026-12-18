Shader "Very Wild Berries/Toon Lava"
{
    Properties
    {
        _CrustColor ("Cooling Rim", Color) = (0.36,0.058,0.073,1)
        _LavaColor ("Molten Orange", Color) = (1,0.38,0.065,1)
        _HotColor ("Hot Gold", Color) = (1,0.91,0.53,1)
        _GlowIntensity ("Hot Stream Glow", Range(0,3)) = 1.15
        _FlowScale ("Flow Scale", Range(0.4,3)) = 1.35
        _FlowSpeed ("Flow Speed", Range(0,2)) = 0.84
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _CrustColor;
            half4 _LavaColor;
            half4 _HotColor;
            float _GlowIntensity, _FlowScale, _FlowSpeed;
        CBUFFER_END
        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            half3 normalWS : TEXCOORD0;
            float2 puddle : TEXCOORD1;
            float radius : TEXCOORD2;
            float phase : TEXCOORD3;
        };

        float2 Turn(float2 coordinate, float sine, float cosine)
        {
            return float2(coordinate.x * cosine - coordinate.y * sine, coordinate.x * sine + coordinate.y * cosine);
        }

        Varyings Vert(Attributes input)
        {
            Varyings output;
            float2 origin = TransformObjectToWorld(float3(0,0,0)).xz;
            float phase = frac(dot(origin, float2(0.1031,0.1379))) * TWO_PI;
            float sine, cosine;
            sincos(phase, sine, cosine);

            float3 position = input.positionOS;
            float edge = input.uv.x;
            float time = _Time.y * _FlowSpeed;
            float wave = sin(dot(position.xz, float2(4.7,-3.9)) - time * 2.1 + phase);
            position.xz *= 1.0 + 0.029 * edge * edge * wave;
            position.y += 0.008 * (1.0 - edge) * wave;
            position.xz = Turn(position.xz, sine, cosine);

            float3 normal = input.normalOS;
            normal.xz = Turn(normal.xz, sine, cosine);
            output.positionCS = TransformObjectToHClip(position);
            output.normalWS = TransformObjectToWorldNormal(normal);
            output.puddle = input.positionOS.xz;
            output.radius = edge;
            output.phase = phase;
            return output;
        }
        ENDHLSL
        Pass
        {
            Name "ToonLava"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            float Flow(float2 coordinate, float time, float phase)
            {
                float2 flow = Turn(coordinate * _FlowScale, 0.54, 0.84);
                flow += float2(sin(flow.y * 3.6 + time * 0.8 + phase),
                               sin(flow.x * 4.5 - time * 0.73)) * 0.28;
                return 0.58 * sin(flow.y * 7.2 + sin(flow.x * 3.7) - time * 1.4 + phase)
                    + 0.29 * cos(flow.x * 6.1 - flow.y * 1.6 + time * 0.66)
                    + 0.16 * sin(dot(flow, float2(8.2,5.4)) - time * 1.15);
            }

            half3 Bubbles(half3 lava, float2 coordinate, float time, float phase, float interior)
            {
                float2 cells = coordinate * 2.7 + float2(0.19,0.31);
                float seed = frac(sin(dot(floor(cells), float2(19.7,71.1)) + phase) * 14327.21);
                float age = frac(time * 0.47 + seed);
                float visibility = step(0.46, seed) * smoothstep(0.02, 0.24, age)
                    * (1.0 - smoothstep(0.70, 0.93, age)) * interior;
                float2 jitter = (frac(seed * float2(13.17,21.73)) - 0.5) * 0.27;
                float2 bubble = frac(cells) - 0.5 - jitter;
                float size = lerp(0.08, 0.24, smoothstep(0.02, 0.69, age));
                float distanceToBubble = length(bubble);
                float edge = 1.0 - smoothstep(size * 0.90, size, distanceToBubble);
                float dome = 1.0 - smoothstep(size * 0.64, size * 0.83, distanceToBubble);
                float glint = 1.0 - smoothstep(size * 0.18, size * 0.31,
                    length(bubble - size * float2(-0.27,0.29)));
                half3 shine = lerp(_LavaColor.rgb * 0.48, _HotColor.rgb, dome);
                shine += glint * (0.28 + _HotColor.rgb * 1.35);
                return lerp(lava, shine, visibility * edge);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float time = _Time.y * _FlowSpeed;
                float heat = Flow(input.puddle, time, input.phase);
                float antialias = max(fwidth(heat) * 0.65, 0.036);
                float molten = smoothstep(-0.33 - antialias, -0.33 + antialias, heat);
                float streak = smoothstep(0.18 - antialias, 0.18 + antialias, heat);
                float core = smoothstep(0.57 - antialias, 0.57 + antialias, heat);

                half3 lava = lerp(_LavaColor.rgb * half3(0.70,0.27,0.38), _LavaColor.rgb, molten);
                lava = lerp(lava, lerp(_LavaColor.rgb, _HotColor.rgb, 0.54), streak);
                lava = lerp(lava, _HotColor.rgb * (1.0 + _GlowIntensity), core);
                float shine = smoothstep(0.79 - antialias, 0.82 + antialias, heat);
                lava += _HotColor.rgb * (0.43 * shine);

                float rim = input.radius + heat * 0.052;
                lava = Bubbles(lava, input.puddle, time, input.phase, 1.0 - smoothstep(0.73, 0.91, rim));
                float highlight = smoothstep(0.71, 0.77, rim) * (1.0 - smoothstep(0.81, 0.86, rim)) * molten;
                lava += _HotColor.rgb * (highlight * 0.28);
                half3 edge = lerp(_LavaColor.rgb * 0.60, _CrustColor.rgb, smoothstep(0.90, 1.0, input.radius));
                lava = lerp(lava, edge, smoothstep(0.80, 0.99, rim));
                return half4(lava, 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            half4 FragDepth():SV_Target{return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragNormals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            void FragNormals(Varyings input, out half4 normals:SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                ,out uint layers:SV_Target1
            #endif
            )
            {
                float3 normal=normalize(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormal=PackNormalOctQuadEncode(normal);
                normals=half4(PackFloat2To888(saturate(octNormal*0.5+0.5)),0);
            #else
                normals=half4(normal,0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                layers=EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }
}
