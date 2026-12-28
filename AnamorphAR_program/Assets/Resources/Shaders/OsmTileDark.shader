// OSM 圖磚的深色主題：反轉顏色 → 色相旋轉 180° → 降低飽和度 → 把黑色抬到遊戲的深藍色。
// 架構同 UI/Default（保留 Stencil 與 RectMask2D，圓角 Mask 才能正確裁切）。
// 放在 Resources：由 MapboxTileLayer 執行時載入，一定會包進 iOS／Android 版本。
Shader "FirstLight/OsmTileDark"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Saturation ("Saturation", Range(0, 1)) = 0.45
        // 用 Vector 存 sRGB 數值，避免 Linear 專案自動轉換
        _Shadow ("Darkest color (sRGB)", Vector) = (0.055, 0.094, 0.188, 0)
        _Brightness ("Brightness", Range(0, 1)) = 0.95
        _Lift ("Dark contrast (lower = brighter)", Range(0.3, 1)) = 0.62

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float4 _ClipRect;
            half _Saturation, _Brightness, _Lift;
            half4 _Shadow;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            half3 DarkMap(half3 c)
            {
                c = 1 - c;
                // 色相旋轉 180°（與 CSS hue-rotate(180deg) 相同的矩陣），道路與公園保留接近原本的色調
                c = saturate(half3(
                    dot(c, half3(-0.574, 1.430, 0.144)),
                    dot(c, half3( 0.426, 0.430, 0.144)),
                    dot(c, half3( 0.426, 1.430, -0.856))));
                half luma = dot(c, half3(0.213, 0.715, 0.072));
                c = lerp(luma.xxx, c, _Saturation);
                c = pow(max(c, 0.0001), _Lift); // 拉開暗部：白色道路反轉後才能和街區分開
                return lerp(_Shadow.rgb, half3(1, 1, 1), c * _Brightness);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half4 color = tex2D(_MainTex, i.texcoord);
                // 反轉要在 sRGB 數值上做；Linear 專案取樣後是線性值，需來回轉換
                #ifdef UNITY_COLORSPACE_GAMMA
                color.rgb = DarkMap(color.rgb);
                #else
                color.rgb = GammaToLinearSpace(DarkMap(LinearToGammaSpace(color.rgb)));
                #endif
                color *= i.color;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
