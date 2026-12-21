Shader "VRClub/Induction"
{
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent"}
  Pass
  {
   Blend One One
   Cull Off ZWrite Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A {float3 p:POSITION; half4 c:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 pos:SV_POSITION; half3 radiance:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i)
   {
    V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos=TransformObjectToHClip(i.p);
    o.radiance=i.c.rgb*(.89+.11*sin(_Time.y*3));
    return o;
   }
   half4 frag(V i):SV_Target {return half4(i.radiance,0);}
   ENDHLSL
  }
 }
}
