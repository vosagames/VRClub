Shader "VRClub/Contour"
{
 Properties
 {
  _Ghost ("Ghost", Float) = 0
  _Phase ("Visor phase", Float) = 0
  _Opacity ("Ghost opacity", Range(0,1)) = 0.32
  [Toggle] _WriteDepth ("Write depth", Float) = 1
  [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Source", Float) = 1
  [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Destination", Float) = 0
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass
  {
   Tags { "LightMode"="SRPDefaultUnlit" }
   Blend [_Src] [_Dst]
   Cull Back
   ZWrite [_WriteDepth]
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _Ghost, _Phase, _Src, _Dst, _Opacity, _WriteDepth;
   CBUFFER_END
   struct App { float3 p:POSITION; float3 n:NORMAL; half4 data:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Inter { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; half2 data:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
   Inter Vert(App v)
   {
    Inter o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float t=_Time.y+_Phase;
    if(v.data.a>.9)
    {
     float blink=smoothstep(.002,.026,abs(frac(t*.25)-.5));
     v.p.y=.005+(v.p.y-.005)*(.09+.91*blink);
    }
    o.world=TransformObjectToWorld(v.p);
    o.pos=TransformWorldToHClip(o.world);
    o.n=TransformObjectToWorldNormal(v.n);
    o.data=v.data.ra;
    return o;
   }
   half4 Frag(Inter i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half3 n=normalize(i.n);
    half3 v=GetWorldSpaceNormalizeViewDir(i.world);
    half grazing=1-saturate(dot(v,n));
    half rim=grazing*grazing;
    half3 r=reflect(-v,n);
    half top=saturate(dot(n,half3(.33,.86,.37))*.55+.45);
    half l=i.data.x*i.data.x*(.34+.86*top)+.11*rim;
    half reflection=1-smoothstep(.015,.070,abs(r.y-.53));
    if(i.data.y>.2 && i.data.y<.5)
        l=.012+.058*saturate(r.y)+.16*reflection+.23*rim;
    else if(i.data.y>.5)
        l=.82+.13*sin((_Time.y+_Phase)*3.14159);
    else l+=.04*reflection;
    half opacity=1;
    if(_Ghost>.5)
    {
        half scan=.025*sin(i.world.y*260-_Time.y*2);
        l=.12+.70*l+.65*rim+scan;
        if(i.data.y>.2 && i.data.y<.5) l=.018+.10*rim+.055*reflection;
        if(i.data.y>.5) l=.95+.05*sin((_Time.y+_Phase)*3.14159);
        opacity = saturate(_Opacity + .40*rim);
        if(i.data.y>.2 && i.data.y<.5) opacity = saturate(_Opacity+.23);
        if(i.data.y>.5) opacity = .88;
    }
    return half4(l,l,l,opacity);
   }
   ENDHLSL
  }
 }
}
