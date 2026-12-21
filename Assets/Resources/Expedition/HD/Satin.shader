Shader "VRClub/Expedition/Satin"
{
 Properties {
  _Relics ("Forged and natural surfaces",2D)="white" {} 

  [HideInInspector] _FadeProgress ("Visibility",Range(0,1))=1
  [HideInInspector] _DepthWrite ("Depth",Float)=1
  [HideInInspector] _DstBlend ("Destination",Float)=0
  [HideInInspector] _Vapour ("Evaporation",2D)="gray" {}
  [HideInInspector] _Rim ("Edge light",Color)=(1,.4,.1,1)
  _Kind ("Surface",Float)=0  _Grain ("Tangent XY / roughness / grain", 2D)="gray" {} }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass
  {
   Tags { "LightMode"="UniversalForwardOnly" }
   ZWrite [_DepthWrite]
   Blend One [_DstBlend]
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_Relics); SAMPLER(sampler_Relics);
   TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
   TEXTURE2D(_Vapour); SAMPLER(sampler_Vapour);
   #include "Assets/Scripts/Expedition/StageGrade.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Kind, _FadeProgress;
    float4 _Rim;
    float4 _Grain_TexelSize;
   CBUFFER_END
   struct A {
    float3 bind:TEXCOORD2; half3 axis:TEXCOORD3;
    float3 p:POSITION; half3 n:NORMAL; half4 t:TANGENT;
    float2 uv:TEXCOORD0; half4 finish:TEXCOORD1; half4 color:COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct V { float3 bind:TEXCOORD5; half3 axis:TEXCOORD6;
    float4 p:SV_POSITION; float3 world:TEXCOORD0;
    half3 n:TEXCOORD1; half4 t:TEXCOORD2;
    float2 uv:TEXCOORD3; half4 finish:TEXCOORD4; half4 color:COLOR;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   V Vert(A v)
   {
    V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.world=TransformObjectToWorld(v.p);
    o.p=TransformWorldToHClip(o.world);
    o.n=TransformObjectToWorldNormal(v.n);
    o.t=half4(TransformObjectToWorldDir(v.t.xyz),v.t.w*GetOddNegativeScale());
    o.bind=v.bind; o.axis=v.axis; o.uv=v.uv; o.finish=v.finish; o.color=v.color;
    return o;
   }
   half4 Frag(V v):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);
    // Metre-based rest-space projection keeps the surface locked during skinning.
    float3 coord=v.bind*(768*_Grain_TexelSize.x);
    half3 w=abs(v.axis); w*=w;w*=w;w/=max(.0001h,w.x+w.y+w.z);
    half4 m=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,coord.yz)*w.x
           +SAMPLE_TEXTURE2D(_Grain,sampler_Grain,coord.xz)*w.y
           +SAMPLE_TEXTURE2D(_Grain,sampler_Grain,coord.xy)*w.z;
    half3 n=normalize(v.n);
    half3 b=cross(n,v.t.xyz)*v.t.w;
    half2 xy=m.rg*2-1;
    if(_Kind>.5 && _Kind<1.5)xy*=.42;
    InputData d=(InputData)0;
    d.positionWS=v.world;
    d.normalWS=normalize(n+xy.x*v.t.xyz+xy.y*b);
    d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(v.world);
    d.bakedGI=v.finish.w*half3(.78,.85,1);
    d.shadowMask=1;
    d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(v.p);
    SurfaceData s=(SurfaceData)0;
    s.albedo=v.color.rgb*(.92+.16*m.a);
    s.metallic=v.finish.x;
    s.smoothness=1-clamp(v.finish.y+.42*(m.b-.5),.21,.86);
    s.occlusion=v.color.a;
    s.emission=v.color.rgb*v.finish.z;
    if(_Kind<.5)
    {
        half fault=smoothstep(.167,.46,m.a);
        half ember=.74+.15*sin(_Time.y*2.3+v.bind.y*5)+.11*m.b;
        s.albedo*=max(.07,.83+2.17*(m.b-.48)-.69*m.a);
        s.emission+=half3(2.55,.039,.001)*fault*ember;
    }
    else if(_Kind>=1.5)
    {
        half oxide=smoothstep(.32,.86,m.a);
        s.albedo=lerp(s.albedo,half3(.24,.064,.021),oxide*.73);
        s.metallic*=1-oxide;
    }
    s.occlusion*=1-.42*m.a;
    half3 axis=abs(v.axis);
    float2 plane=axis.y>max(axis.x,axis.z)?v.bind.xz:axis.x>axis.z?v.bind.zy:v.bind.xy;
    half bronze=step(1.5,_Kind)*step(.075,v.color.r-v.color.b);
    float2 tile=float2(bronze,step(1.5,_Kind));
    float2 uvR=plane*(_Kind<1.5?3.7:1.72);
    half3 patina=SAMPLE_TEXTURE2D_GRAD(_Relics,sampler_Relics,tile*.5+.012+.476*frac(uvR),ddx(uvR)*.48,ddy(uvR)*.48).rgb;
    if(_Kind>=1.5){
        s.albedo=lerp(s.albedo*half3(.69,.58,.46),patina,.68);
        s.emission=half3(1,.24,.032)*v.finish.z*(.39+patina.r);
        s.smoothness=clamp(.28+patina.r*.68,.23,.64);
    }else if(_Kind>.5){
        // Satin chitin with broad, subdued highlights and no luminous rim.
        s.albedo=s.albedo*(.85+patina.b*.87)+patina*.073;
        s.emission*=.08;
        s.metallic=.012;
        s.smoothness=clamp(.24+.09*patina.b+.08*(.5-m.b),.19,.32);
    }
    s.normalTS=half3(0,0,1);
    s.alpha=1;
    half4 lit=GradeStageSurface(UniversalFragmentPBR(d,s));
    // The original opaque material stays on the mesh during gameplay.
    // Rest-space noise is identical in both eyes, including on spinning blades.
    if(_FadeProgress<1)
    {
        float2 uv=v.bind.xz+v.bind.y*float2(.57,.81);
        half plume=SAMPLE_TEXTURE2D(_Vapour,sampler_Vapour,uv*.93+float2(0,_FadeProgress*.15)).r;
        half edge=_FadeProgress*1.42-.21-plume;
        half coverage=smoothstep(-.16,.16,edge);
        half opacity=_FadeProgress*coverage;
        lit.rgb+=_Rim.rgb*(1-smoothstep(.01,.17,abs(edge)))*1.85;
        return half4(lit.rgb*opacity,opacity);
    }
    return lit;
   }
   ENDHLSL
  }
 }
}
