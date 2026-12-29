Shader "AnamorphAR/SunflowerViewFade"
{
    Properties
    {
        _MainTex ("Sunflower", 2D) = "white" {}
        _FadeLow ("Fade low", Float) = -0.55
        _FadeHigh ("Fade high", Float) = 0.05
        _Frequency ("Frequency", Float) = 13
        _Surface ("Surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        ZWrite On
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _FadeLow;
                float _FadeHigh;
                float _Frequency;
                float _Surface;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 decoy : TEXCOORD1;
                float4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float2 decoy : TEXCOORD2;
                float2 phaseTier : TEXCOORD3;
            };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionOS = input.positionOS.xyz;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.decoy = input.decoy;
                o.phaseTier = input.color.rg;
                return o;
            }
            float smoother(float x)
            {
                return x*x*x*(x*(x*6-15)+10);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 eye = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 ray = normalize(eye - input.positionOS);
                float3 answer = normalize(float3(0,0,18) - input.positionOS);
                float alignment = dot(ray, answer);
                float keep = smoother(saturate((alignment-cos(radians(24.0))) /
                    (cos(radians(4.0))-cos(radians(24.0)))));
                float wave = sin(dot(ray, normalize(float3(.73,.41,.55))) * _Frequency
                    + input.phaseTier.x * 6.2831853);
                float visible = smoother(saturate((wave-_FadeLow)/(_FadeHigh-_FadeLow)));
                visible = _Surface > 1.5 ? visible * (1-keep) : max(visible, keep);
                // Screen-door transparency retains depth ordering on mobile.
                float2 pixel = floor(input.positionCS.xy);
                float threshold = frac(52.9829189 * frac(dot(pixel, float2(.06711056,.00583715))));
                clip(visible - threshold - 0.0001);
                float tier = input.phaseTier.y;
                float inner = lerp(2.0,9.0,tier);
                float outer = lerp(13.0,32.0,tier);
                float reveal = smoother(saturate((alignment-cos(radians(outer))) /
                    (cos(radians(inner))-cos(radians(outer)))));
                half4 original = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half4 pattern = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.decoy);
                return half4(_Surface < 0.5 ? lerp(pattern.rgb, original.rgb, reveal) : pattern.rgb, 1);
            }
            ENDHLSL
        }
    }
}
