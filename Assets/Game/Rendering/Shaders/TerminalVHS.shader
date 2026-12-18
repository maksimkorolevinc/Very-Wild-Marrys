Shader "UI/TerminalVHS"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (0.12, 0.66, 0.53, 1)
        _Opacity ("Strength", Range(0,1)) = 0.2
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha, SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float4 local : TEXCOORD1; half4 color : COLOR; };
            half4 _Color;
            float _Opacity;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                o.local = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float scanLine = pow(0.5 + 0.5 * sin(i.uv.y * 1250), 8) * 0.19;
                float grainSeed = dot(floor(i.uv * float2(720, 540)), float2(12.9898, 78.233)) + floor(_Time.y * 18);
                float grain = frac(sin(grainSeed) * 43758.5453) * 0.08;
                float band = pow(saturate(1 - abs(frac(i.uv.y + _Time.y * 0.035) - 0.5) * 14), 3) * 0.13;
                float tapeAlpha = saturate((scanLine + grain + band) * _Opacity) * _Color.a;

                half3 tape = i.color.rgb * _Color.rgb * tapeAlpha;
                half4 color = half4(tape, tapeAlpha) * i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                color *= UnityGet2DClipping(i.local.xy, _ClipRect);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
