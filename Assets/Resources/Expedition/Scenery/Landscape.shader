Shader "VRClub/Expedition/Landscape"
{
 Properties {
 _Vista("Distance",2D)="white"{}
 _Atlas("Terrain",2D)="white"{}
 _Grain("Detail",2D)="gray"{}
 _Stage("Location",Float)=0
 _Footfall("Impact",Vector)=(0,0,0,0)
 _Active("Mechanism",Float)=0
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Geometry"}
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 3.5
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Vista); SAMPLER(sampler_Vista);
 TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);
 TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
 #include "Assets/Scripts/Expedition/StageGrade.hlsl"
   CBUFFER_START(UnityPerMaterial)
 float _Stage,_Active;
 float4 _Footfall;
 CBUFFER_END
 struct A{float3 p:POSITION;float3 n:NORMAL;float4 c:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 pos:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;half4 c:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A v){
 V o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 float3 p=v.p;
 float t=_Time.y;
 float kind=round(10*v.c.a);
 if(kind==5)p.x+=.09*max(0,p.y)*sin(t*2+p.z*1.5+p.x);
 if(kind==6){
 float seed=dot(floor(p.xz*2),float2(.7,.53));
 p.y+=.16*sin(t*1.5+seed);p.x+=.28*sin(t+seed);
 if(_Stage==2){p.y+=1.8*sin(t*.69+seed);p.z+=.65*sin(t*.8);}
 }
 if(kind==7)p.y+=.01*_Active;
 if(_Stage==2 && kind!=2)p+=_Footfall.xyz*smoothstep(14,52,dot(p.xz,p.xz));
 o.w=p;o.pos=TransformObjectToHClip(p);o.c=v.c;o.n=v.n;return o;
 }
 half4 frag(V i):SV_Target{
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float3 p=i.w;
 float t=_Time.y;
 int k=(int)round(i.c.a*10);
 if(k==2){
 float r=max(.01,length(p.xz));
 float u=atan2(abs(p.x),p.z)*.31830989;
 float h=(p.y-1.6)/r;
 float v=_Stage==1?.36+h*.88:_Stage==0?.414+h*.96:.42+h*.81;
 if(_Stage==2)u+=.012*sin(t*.19+v*7)*smoothstep(.58,.92,v);
 half3 c=SAMPLE_TEXTURE2D(_Vista,sampler_Vista,clamp(float2(u,v),.002,.998)).rgb;
 half3 sky=_Stage==0?half3(.45,.61,.51):_Stage==1?half3(.021,.026,.039):half3(.048,.064,.095);
 c=lerp(c,sky,smoothstep(.86,1.17,v));
 c=lerp(c,sky*.48,1-smoothstep(-.12,.12,v));
 if(_Stage==2)c+=half3(.16,.21,.27)*pow(saturate(cos(t*.51)),160)*smoothstep(.69,.93,u)*smoothstep(.32,.69,v);
 return GradeStageSurface(half4(c,1));
 }
 if(k==0 || k==6 || k==7)return GradeStageSurface(half4(i.c.rgb*(k==7?.36+.54*_Active:k==6?.84+.15*sin(t*3+p.z):1),1));
 half3 n=abs(i.n);
 float2 uv=(k==3 || n.y>.64)?p.xz:n.x>n.z?p.zy:p.xy;
 half noise=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*.34).r;
 if(k==3 || k==4 || k==8){
 float2 tile=k==4?float2(1,0):k==8?float2(0,0):_Stage==0?float2(0,1):_Stage==1?float2(1,1):float2(0,0);
 float2 q=uv/(k==4?1.8:3.2);
 float2 st=(tile+.017+.966*abs(frac(q*.5)*2-1))*.5;
 half3 col=SAMPLE_TEXTURE2D_GRAD(_Atlas,sampler_Atlas,st,ddx(q)*.88,ddy(q)*.88).rgb;
 col*=.82+.35*noise;
 if(k!=3){
 half diffuse=saturate(dot(i.n,half3(-.59,.74,.32)));
 half3 tint=k==4?half3(.54,.62,.39):_Stage==0?half3(.62,.74,.46):half3(.65,.73,.87);
 return GradeStageSurface(half4(col*tint*(.33+.84*diffuse)*i.c.rgb,1));
 }
 float radius=length(p.xz);
 half shade=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,float2(p.x*.094+p.z*.06,p.z*.035)).r;
 if(_Stage==0)col*=lerp(half3(.34,.52,.63),half3(1.44,1.27,.84),smoothstep(.34,.62,shade));
 if(_Stage==1)col=col*(.29+.93*(1-smoothstep(.6,4.9,radius)))*half3(.89,.94,1.12)+half3(.36,.105,.018)*pow(saturate(cos(atan2(p.x,p.z)*8)),12)*smoothstep(3,6,radius);
 if(_Stage==2)col*=lerp(half3(.57,.66,.86),half3(1.41,.84,.61),smoothstep(.32,.83,shade));
 return GradeStageSurface(half4(col,1));
 }
 half diffuse=saturate(dot(i.n,half3(-.56,.72,.38)));
 half3 detail=SAMPLE_TEXTURE2D(_Atlas,sampler_Atlas,float2(.51,.01)+.48*frac(uv*.53)).rgb;
 half3 finish=_Stage==1?(.41+detail*1.35):half3(1,1,1);
 return GradeStageSurface(half4(i.c.rgb*finish*(.35+.68*diffuse+.32*noise),1));
 }
 ENDHLSL
 }
 }
}
