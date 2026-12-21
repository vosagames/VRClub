Shader "VRClub/ExpeditionSurface"
{
 Properties { _Footfall ("Footfall",Vector)=(0,0,0,0)  _DetailTex ("Detail",2D)="gray" {}  _Tint ("Tint",Color)=(1,1,1,1) }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
  Pass
  {
   Cull Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Assets/Scripts/Expedition/StageGrade.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Tint;
    float4 _Footfall;
   CBUFFER_END
   Texture2D _DetailTex; SamplerState sampler_DetailTex;
   struct A { float3 p:POSITION; half4 c:COLOR; half3 n:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct V { float4 p:SV_POSITION; half3 c:TEXCOORD0; float3 detail:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
   V vert(A i)
   {
    V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 w=TransformObjectToWorld(i.p);
    // Only the outer terrain responds. Keep the 5 m deck, sky and aim references fixed.
    float r2=dot(w.xz,w.xz);
    float weight=saturate((r2-14)*.06)*saturate((530-r2)*.004);
    w.xyz+=_Footfall.xyz*weight;
    half3 n=TransformObjectToWorldNormal(i.n);
    half light=.62h+.38h*saturate(dot(n,half3(-.36,.85,.38)));
    float3 axis=abs(i.n);
    float2 uv=axis.y>max(axis.x,axis.z)?i.p.xz:axis.x>axis.z?i.p.zy:i.p.xy;
    o.detail=float3(uv,i.c.a);
    o.c=i.c.rgb*lerp(1,light,i.c.a)*_Tint.rgb;
    o.p=TransformWorldToHClip(w);
    return o;
   }
   half4 frag(V i):SV_Target
   {
    half3 grain=_DetailTex.Sample(sampler_DetailTex,i.detail.xy*.58).rgb;
    half3 mineral=_DetailTex.Sample(sampler_DetailTex,i.detail.xy*3.37).rgb;
    half variation=(grain.r-.5)*.64+(grain.g-.5)*.24+(mineral.r-.5)*.35-.13*grain.b;
    return GradeStageSurface(half4(i.c*(1+variation*i.detail.z),1));
   }
   ENDHLSL
  }
 }
}
