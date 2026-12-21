Shader "VRClub/Expedition/Mantle"
{
 Properties {
  _Relics ("Forged and natural surfaces",2D)="white" {} 
 _Strata ("Albedo and emission",2D)="white" {} _Metres ("Metres per model unit",Float)=2  _Grain ("Tangent XY / roughness / grain", 2D)="gray" {} }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass
  {
   Tags { "LightMode"="UniversalForwardOnly" }
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_Strata);
   TEXTURE2D(_Relics); SAMPLER(sampler_Relics);
   TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
   #include "Assets/Scripts/Expedition/StageGrade.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Metres;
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
    float3 coord=v.bind*_Metres*(768*_Grain_TexelSize.x);
    half3 w=abs(v.axis); w*=w;w*=w;w/=max(.0001h,w.x+w.y+w.z);
    half4 m=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,coord.yz)*w.x
           +SAMPLE_TEXTURE2D(_Grain,sampler_Grain,coord.xz)*w.y
           +SAMPLE_TEXTURE2D(_Grain,sampler_Grain,coord.xy)*w.z;
    coord*=.41;
    half4 rock=SAMPLE_TEXTURE2D(_Strata,sampler_Grain,coord.yz)*w.x
              +SAMPLE_TEXTURE2D(_Strata,sampler_Grain,coord.xz)*w.y
              +SAMPLE_TEXTURE2D(_Strata,sampler_Grain,coord.xy)*w.z;
    half3 n=normalize(v.n);
    half3 b=cross(n,v.t.xyz)*v.t.w;
    half2 xy=m.rg*2-1;
    InputData d=(InputData)0;
    d.positionWS=v.world;
    d.normalWS=normalize(n+xy.x*v.t.xyz+xy.y*b);
    d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(v.world);
    d.bakedGI=v.finish.w*half3(.78,.85,1);
    d.shadowMask=1;
    d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(v.p);
    SurfaceData s=(SurfaceData)0;
    half chest=saturate(1-length((v.bind-float3(0,3.34,.92))*float3(.79,1.12,.87)));
    half mineral=saturate(rock.g*2.1-.44);
    half fire=smoothstep(.061+.126*mineral,.72,rock.a);
    fire*=.29+.71*saturate(2.31*m.b-.85+chest);
    half pulse=.87+.13*sin(_Time.y*2.55+v.bind.y*2+rock.b*4);
    half seam=smoothstep(.007,.19,rock.a);
    half helmet=smoothstep(4.03,4.23,v.bind.y)*(1-smoothstep(.28,.4,abs(v.bind.x)));
    half belly=saturate(1-abs(v.bind.y-2.56)*2.8)*saturate(1.5-abs(v.bind.x));
    s.albedo=max(.002,v.color.rgb*(rock.rgb+.87*(m.b-.52))*1.26)*(1-.85*seam);
    fire*=1-.92*helmet;
    fire+=belly*.44*smoothstep(.05,.3,rock.a);
    s.metallic=.075;
    s.smoothness=clamp(1.12-m.b,.18,.71);
    s.occlusion=v.color.a*m.a;
    s.emission=pulse*(half3(1,.024,.001)*fire*(.89+chest*2.37+belly*2)+v.color.rgb*v.finish.z*1.78);
    half3 axis=abs(v.axis);
    float2 plane=axis.y>max(axis.x,axis.z)?v.bind.xz:axis.x>axis.z?v.bind.zy:v.bind.xy;
    float2 uvR=plane*.74;
    half3 basalt=SAMPLE_TEXTURE2D_GRAD(_Relics,sampler_Relics,float2(.512,.012)+.476*frac(uvR),ddx(uvR)*.48,ddy(uvR)*.48).rgb;
    s.albedo=s.albedo*(.69+1.84*basalt.g)+basalt*.083;
    s.emission+=pulse*half3(1,.092,.007)*saturate(basalt.r-basalt.g*2)*(.4+chest);
    s.normalTS=half3(0,0,1);
    s.alpha=1;
    return GradeStageSurface(UniversalFragmentPBR(d,s));
   }
   ENDHLSL
  }
 }
}
