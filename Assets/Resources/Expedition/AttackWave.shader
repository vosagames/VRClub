Shader "VRClub/Expedition/AttackWave"
{
 Properties
 {
  _FadeProgress ("Wave",Range(0,1))=0
  _LightColor ("Radiance",Color)=(1,.18,.02,1)
  _Shape ("Half extents, mode, strength",Vector)=(1,1,0,1)
  _Perlin ("Wave noise",2D)="gray"{}
  _Clock ("Room time",Float)=0
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+8" "RenderType"="Transparent" }
  Pass
  {
   Blend One One
   ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Shape;
    half4 _LightColor;
    float _FadeProgress,_Clock,_Front;
   CBUFFER_END
   TEXTURE2D(_Perlin); SAMPLER(sampler_Perlin);
   struct A {float3 p:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 pos:SV_POSITION; float2 local:TEXCOORD0; half pulse:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A v)
   {
    V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos=TransformObjectToHClip(v.p);
    o.local=v.p.xz;
    o.pulse=.93+.07*sin(_Clock*8);
    return o;
   }
   half4 frag(V i):SV_Target
   {
    float2 p=i.local;
    float2 extent=_Shape.xy;
    float2 q=abs(p)/extent;
    float edge=max(q.x,q.y);
    float radius=length(p)/length(extent);
    if(_Shape.z==1)edge=radius=length(q);
    if(_Shape.z==3){radius=q.x;edge=0;}
    float noise=SAMPLE_TEXTURE2D(_Perlin,sampler_Perlin,p*.32+float2(.013,-.018)*_Clock).r-.5;
    // Lane markers grow from the approach end. A low base glow always
    // shows the complete footprint, including the far edge of the deck.
    if(_Shape.z==4 || _Shape.z==5)radius=.5+.5*p.y/extent.y;
    if(_Shape.z==6)radius=q.x;
    if(_Shape.z==7)
    {
     half a=smoothstep(-.16,.16,_FadeProgress*1.42-.21-noise-.5);
     float weave=abs(frac(p.y*10-_Clock*.84)-.5);
     half sigil=1-smoothstep(.035,.095,abs(q.x+weave*1.38-.68));
     half core=1-smoothstep(.02,.78,q.x);
     core+=sigil*.49;
     return half4((_LightColor.rgb*(.24+core)+half3(.81,.71,.36)*core*core)*a*_FadeProgress*i.pulse,0);
    }
    float delta=lerp(-.27,1.3,_FadeProgress)-radius+noise*.15;
    half reveal=smoothstep(-.18,.18,delta);
    half crest=1-smoothstep(.0,.18,abs(delta));
    half rim=smoothstep(.78,.94,edge)*(1-smoothstep(.94,1,edge));
    half body=(.34+.13*noise)*(1-smoothstep(.64,1,edge));
    if(_Shape.z==2)
    {
     float arrow=abs(frac(p.y*1.45-_Clock*1.65-abs(p.x)*1.35)-.5);
     body+=(1-smoothstep(.045,.095,arrow))*smoothstep(.05,.3,q.x)*(1-smoothstep(.7,.88,q.x));
    }
    if(_Shape.z==4 || _Shape.z==5)
    {
     // Positive local Z is the authoritative travel direction.
     float tip=abs(frac(p.y*1.28-_Clock*1.1+q.x*.36)-.5);
     half ahead=smoothstep(-.52,-.09,p.y-_Front);
     if(_Shape.z==4)
         body+=.84*(1-smoothstep(.036,.092,tip))*(1-smoothstep(.6,.78,q.x));
     else
     {
         body=.08+.25*rim+.54*(1-smoothstep(.025,.074,abs(frac(p.y*1.34-_Clock*.92)-.5)));
         rim=0;
     }
     reveal=lerp(.23,reveal,.77)*ahead;
    }
    if(_Shape.z==6)
    {
     // Outward arrows on the fixed laser footprint.
     float tip=abs(frac(p.y*1.33)-.5);
     body+=.87*(1-smoothstep(.035,.11,abs(q.x+tip*1.9-.72)))*(1-smoothstep(.25,.38,tip));
    }
    if(_Shape.z==6)reveal=lerp(.23,reveal,.77);
    reveal*=_FadeProgress;
    half3 color=_LightColor.rgb*(body+.94*rim+crest*.64);
    return half4(color*(reveal*i.pulse*_Shape.w),0);
   }
   ENDHLSL
  }
 }
}
