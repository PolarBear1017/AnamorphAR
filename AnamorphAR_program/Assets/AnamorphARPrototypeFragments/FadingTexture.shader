Shader "AnamorphAR/Prototype/FadingTexture"
{
    Properties
    {
        _MainTex ("Earth texture", 2D) = "white" {}
        _SecondTex ("Second image", 2D) = "white" {}
        _Projected ("Project textures from answer cameras", Float) = 0
        _DualEnabled ("Second view enabled", Float) = 0
        _ProjectDistance ("Projection distance", Float) = 24.5
        _ImageRadius ("Image radius", Float) = 4
        _BaseColor ("Side plain color", Color) = (0.04,0.065,0.09,1)
        _Surface ("Front = 0, Side = 1", Float) = 0
        _Variant ("Plain = 0, Static = 1, Fade = 2", Float) = 0
        _TextureStrength ("Texture strength", Range(0,1)) = 0.92
        _FadeInner ("Fade inner degrees", Float) = 4
        _FadeOuter ("Fade outer degrees", Float) = 26
        _AnswerPosition ("Answer camera local position", Vector) = (0,0,24.5,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_SecondTex);
            SAMPLER(sampler_SecondTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _AnswerPosition;
                float _Projected;
                float _DualEnabled;
                float _ProjectDistance;
                float _ImageRadius;
                float _Surface;
                float _Variant;
                float _TextureStrength;
                float _FadeInner;
                float _FadeOuter;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 decoy : TEXCOORD1;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float2 decoy : TEXCOORD3;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.decoy = input.decoy;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                if (_Projected > 0.5)
                {
                    float3 p = TransformWorldToObject(input.positionWS);
                    float2 uvA = 0.5 + p.xy * _ProjectDistance /
                        max(_ProjectDistance - p.z, 0.001) / (2 * _ImageRadius);
                    float2 uvB = 0.5 + float2(-p.z, p.y) * _ProjectDistance /
                        max(_ProjectDistance - p.x, 0.001) / (2 * _ImageRadius);
                    half4 a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvA);
                    half4 b = SAMPLE_TEXTURE2D(_SecondTex, sampler_SecondTex, uvB);
                    float3 eye = normalize(TransformWorldToObject(_WorldSpaceCameraPos));
                    float weight = smoothstep(-0.25, 0.25, eye.x - eye.z) * _DualEnabled;
                    half4 projected = lerp(a, b, weight);
                    clip(projected.a - 0.01);
                    return half4(projected.rgb, 1);
                }
                if (_Surface < 0.5)
                {
                    half4 original = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                    clip(original.a - 0.01);
                    return half4(original.rgb, 1);
                }
                half4 textureColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.decoy);
                float mixAmount = _Variant < 0.5 ? 0 : _TextureStrength;
                if (_Variant > 1.5)
                {
                    float3 answerRay = normalize(TransformObjectToWorld(_AnswerPosition.xyz) - input.positionWS);
                    float3 currentRay = normalize(_WorldSpaceCameraPos - input.positionWS);
                    float alignment = dot(answerRay, currentRay);
                    float innerCos = cos(radians(_FadeInner));
                    float outerCos = cos(radians(_FadeOuter));
                    float t = saturate((alignment - outerCos) / max(innerCos - outerCos, 0.00001));
                    float smoother = t*t*t*(t*(t*6 - 15) + 10);
                    mixAmount *= 1 - smoother;
                }
                half3 color = lerp(_BaseColor.rgb, textureColor.rgb, mixAmount * textureColor.a);
                // A camera-fixed soft light keeps the trial orientation from changing illumination.
                float3 viewRay = normalize(_WorldSpaceCameraPos - input.positionWS);
                float diffuse = saturate(dot(normalize(input.normalWS), viewRay));
                return half4(color * (0.55 + 0.45 * diffuse), 1);
            }
            ENDHLSL
        }
    }
}
