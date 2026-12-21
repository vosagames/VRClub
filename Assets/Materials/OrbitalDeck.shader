Shader "VRClub/Orbital Deck"
{
 Properties { _Marks ("Entry marks", 2D) = "black" {} }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass
  {
   Tags { "LightMode"="SRPDefaultUnlit" }
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Marks);
   SAMPLER(sampler_Marks);
   struct DeckInput { float3 vertex:POSITION; float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct DeckOutput { float4 pos:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1; float3 local:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
   DeckOutput vert(DeckInput v)
   {
    DeckOutput o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.p=TransformObjectToWorld(v.vertex);
    o.pos=TransformWorldToHClip(o.p);
    o.n=TransformObjectToWorldNormal(v.normal);
    o.local=v.vertex;
    return o;
   }
   float ink(float t,float w){float f=max(fwidth(t),0.0002);return saturate(0.5+(w-abs(t))/f)*saturate(2*w/f);}
   half4 frag(DeckOutput i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 p=abs(i.p.xz);
    float edge=2.5-max(p.x,p.y);
    float2 q=abs(i.local.xz);
    float l=0.024+0.026*abs(i.n.x);
    float glow=0;
    if(i.n.y>0.9 && i.p.y<0.01)
    {
     float2 cell=abs(frac(p+0.5)-0.5);
     l=0.115-0.034*ink(min(cell.x,cell.y),0.004)-0.045*smoothstep(1.7,2.5,max(p.x,p.y));
     float radius=length(p);
     l+=0.06*ink(radius-0.68,0.008)+0.035*ink(radius-0.72,0.003);
     l+=0.09*ink(max(p.x,p.y)-0.075,0.006);
     l-=0.037*ink(edge-0.125,0.085);
     glow=0.75*ink(edge-0.064,0.016)+0.16*ink(edge-0.20,0.004);
     glow+=0.38*ink(edge-0.135,0.032)*ink(frac(min(p.x,p.y)*4+0.5)-0.5,0.026);
     l*=1-0.55*smoothstep(1.68,2.15,p.x);
     // Each patch is 1 m across. Its positive vertical axis points at the centre.
     float2 corner = sign(i.p.xz);
     float2 delta = i.p.xz - corner*1.25;
     float2 fwd = -corner*.70710678;
     float2 side = float2(fwd.y,-fwd.x);
     float2 uv = float2(dot(delta,side),dot(delta,fwd))+.5;
     float index = i.p.z < 0 ? (i.p.x < 0 ? 0 : 1) : (i.p.x < 0 ? 3 : 2);
     uv = clamp(uv,.004,.996);
     uv.x = (uv.x+index)*.25;
     float mark = SAMPLE_TEXTURE2D(_Marks,sampler_Marks,uv).r;
     float dist = length(delta);
     float mask = 1-smoothstep(.454,.463,dist);
     l = lerp(l,.021+.77*mark,mask);
     glow += .15*ink(dist-.46,.002);
     float rays = ink(p.x-p.y,.008)*smoothstep(.76,.82,radius)*(1-smoothstep(1.19,1.25,radius));
     glow += .19*rays;
     glow += .33*ink(radius-.17,.008);
    }
    else if(i.n.y>0.9)
    {
     l=0.105+0.04*(1-2*q.x);
     glow=0.42*ink(max(q.x,q.y)-0.45,0.006)+0.16*ink(q.y,0.004);
    }
    else if(i.p.y>0.66) glow=0.58*ink(i.p.y-0.763,0.009);
    else if(i.p.y<0) glow=0.32*ink(i.p.y+0.125,0.012);
    half value = l+glow;
    return half4(value,value,value,1);
   }
   ENDHLSL
  }
 }
}
