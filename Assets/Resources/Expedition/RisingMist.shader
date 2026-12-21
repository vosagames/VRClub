Shader "VRClub/RisingMist"
{
 Properties { _DetailTex ("Cloud",2D)="gray" {} }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Pass
  {
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   Texture2D _DetailTex; SamplerState sampler_DetailTex;
   struct A {float3 p:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 pos:SV_POSITION; float3 world:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i)
   {
    V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 p=i.p;
    o.world=p;
    p.y*=1+.13*sin(p.x*3+_Time.y)+.1*cos(p.z*4+_Time.y*.6);
    p.xz*=1+.038*cos(_Time.y+p.y*3+p.x);
    o.pos=TransformObjectToHClip(p);
    return o;
   }
   half4 frag(V i):SV_Target
   {
    float2 uv=float2(i.world.x*.19+i.world.z*.13,i.world.y*.27+i.world.z*.09);
    half a=_DetailTex.Sample(sampler_DetailTex,uv+_Time.y*float2(.022,-.032)).r;
    half b=_DetailTex.Sample(sampler_DetailTex,uv*2.4+_Time.y*float2(-.032,-.012)).r;
    float depth=saturate((length(i.world.xz)-5.8)*.34);
    float alpha=(1-smoothstep(.12,1.65+depth*1.8,i.world.y+.72-a-b*.5))*(.27+.52*depth);
    return half4(lerp(half3(.31,.53,.52),half3(.84,.92,.81),a),alpha);
   }
   ENDHLSL
  }
 }
}
