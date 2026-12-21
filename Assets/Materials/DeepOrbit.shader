Shader "VRClub/Deep Orbit"
{
 Properties { _MainTex ("Equirectangular sky", 2D) = "black" {} }
 SubShader
 {
  Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
  Cull Off ZWrite Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex);
   SAMPLER(sampler_MainTex);
   struct InputDataSky { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct OutputSky { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
   OutputSky vert(InputDataSky v)
   {
    OutputSky o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos = TransformObjectToHClip(v.vertex.xyz);
    o.ray = v.vertex.xyz;
    return o;
   }
   half4 frag(OutputSky i) : SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 d = normalize(i.ray);
    float2 uv = float2(atan2(d.x,d.z)*0.15915494,asin(clamp(d.y,-1.0,1.0))*0.31830989)+0.5;
    return SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,uv,0);
   }
   ENDHLSL
  }
 }
}
