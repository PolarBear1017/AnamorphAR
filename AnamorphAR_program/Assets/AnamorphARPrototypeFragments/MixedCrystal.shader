Shader "AnamorphAR/Prototype/MixedCrystal"
{
 Properties
 {
  _MainTex("Image",2D)="white"{}
  _Surface("Painted face 0 / Crystal body 1",Float)=0
  _EdgeStrength("Crystal edge",Float)=0.25
  _ImageAspect("Image aspect",Float)=1
  _MixedPaint("Mixed clear and painted faces",Float)=0
  _ProtectSecondView("Keep second answer readable",Float)=0
 }
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Pass
  {
   Tags{"LightMode"="SRPDefaultUnlit"}
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   Cull Back
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   CBUFFER_START(UnityPerMaterial)
   float _Surface, _EdgeStrength, _ImageAspect, _MixedPaint, _ProtectSecondView;
   CBUFFER_END
   struct Attributes
   {
       float4 position : POSITION;
       float3 normal : NORMAL;
       float2 uv : TEXCOORD0;
       float2 decoy : TEXCOORD1;
       float2 style : TEXCOORD2;
   };
   struct Varyings
   {
       float4 position : SV_POSITION;
       float3 world : TEXCOORD0;
       float3 normal : TEXCOORD1;
       float2 uv : TEXCOORD2;
       float2 decoy : TEXCOORD3;
       float2 style : TEXCOORD4;
   };
   Varyings Vert(Attributes input)
   {
       Varyings output;
       output.world = TransformObjectToWorld(input.position.xyz);
       output.position = TransformWorldToHClip(output.world);
       output.normal = TransformObjectToWorldNormal(input.normal);
       output.uv = input.uv;
       output.decoy = input.decoy;
       output.style = input.style;
       return output;
   }
   half4 Frag(Varyings input) : SV_Target
   {
       float3 normal = normalize(input.normal);
       float3 eye = normalize(_WorldSpaceCameraPos - input.world);
       float facing = dot(normal, eye);
       float edge = pow(1 - saturate(abs(facing)), 3);
       float3 light = normalize(float3(.4, .7, .6));
       float shine = pow(saturate(dot(reflect(-light, normal), eye)), 64);
       float glassAlpha = saturate(.006 + edge * _EdgeStrength + shine * .12);
       half3 glass = half3(.4, .74, .87) + shine * .8;

       float2 uv = _Surface > .5 ? input.decoy : input.uv;
       uv.x = (uv.x - .5) / min(_ImageAspect, 1) + .5;
       uv.y = (uv.y - .5) * max(_ImageAspect, 1) + .5;
       half4 paint = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
       float inBounds = step(0, uv.x) * step(uv.x, 1) * step(0, uv.y) * step(uv.y, 1);
       // Fixed image-bearing faces transmit the rear layer at grazing angles.
       float coat = 0;
       if (_Surface < .5)
       {
           float ordinary = smoothstep(.35, .7, facing);
           float varied = smoothstep(input.style.x, input.style.x + .2, facing);
           coat = lerp(ordinary, varied, _MixedPaint) * paint.a * inBounds;
       }
       else if (_MixedPaint > .5)
       {
           // Fixed selected side/back faces show patches; the rest stay glass.
           // Clear the main answer cones to keep both target images recognizable.
           float3 cameraLocal = normalize(TransformWorldToObject(_WorldSpaceCameraPos));
           float protectA = smoothstep(.913545, .978148, cameraLocal.z); // 24 to 12 degrees
           float protectB = smoothstep(.913545, .978148, cameraLocal.x) * _ProtectSecondView;
           coat = input.style.y * smoothstep(.12, .5, facing) *
               (1 - max(protectA, protectB)) * paint.a * inBounds;
       }
       float alpha = coat + (1 - coat) * glassAlpha;
       half3 color = (paint.rgb * coat + glass * glassAlpha * (1 - coat)) / max(alpha, .0001);
       return half4(color, alpha);
   }
   ENDHLSL
  }
 }
}
