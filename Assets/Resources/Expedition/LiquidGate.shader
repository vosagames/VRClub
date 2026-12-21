Shader "VRClub/LiquidGate"
{
 Properties { _Open ("Open", Range(0,1))=0 _Clock ("Clock",Float)=0 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+90" "RenderType"="Transparent" }
  Pass
  {
   Cull Off
   ZWrite Off ZTest Always
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Open, _Clock;
   CBUFFER_END
   float2 gradient(float2 cell)
   {
    float3 h=frac(cell.xyx*float3(.1031,.1030,.0973));
    h+=dot(h,h.yzx+33.33);
    float2 v=frac((h.xx+h.yz)*h.zy)*2-1;
    return v*rsqrt(max(.001,dot(v,v)));
   }
   float perlin(float2 p)
   {
    float2 k=floor(p), f=frac(p), u=f*f*f*(f*(f*6-15)+10);
    float a=dot(gradient(k),f);
    float b=dot(gradient(k+float2(1,0)),f-float2(1,0));
    float c=dot(gradient(k+float2(0,1)),f-float2(0,1));
    float d=dot(gradient(k+1),f-1);
    return lerp(lerp(a,b,u.x),lerp(c,d,u.x),u.y);
   }
   struct A {float3 pos:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 pos:SV_POSITION; float3 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i)
   {
    V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos=TransformObjectToHClip(i.pos);
    o.uv=TransformObjectToWorld(i.pos);
    return o;
   }
   half4 frag(V i):SV_Target
   {
    float2 uv=float2(i.uv.x+i.uv.z*.63,i.uv.y+i.uv.z*.33-i.uv.x*.14);
    float wave=perlin(uv*.84+float2(0,_Clock*.39));
    float2 liquid=uv+wave*.37;
    float field=wave*.61+perlin(liquid*1.8-float2(_Clock*.24,0))*.31;
    float depth=length(i.uv.xz);
    float rim=sin(depth*3.2+_Clock*2+wave*5);
    float edge=field+.14*rim+.09*(depth-3)+1.6-3.25*_Open;
    clip(edge);
    float rib=abs(frac(liquid.y*3)-.5);
    half glow=pow(saturate(1-edge*5),2);
    return half4(half3(.035,.065,.11)+.035*(1+rim)*half3(.2,.85,1)+(.25+field)*half3(.22,.31,.36)+glow*half3(.62,.94,1)+.07*smoothstep(.46,.5,rib),1);
   }
   ENDHLSL
  }
 }
}
