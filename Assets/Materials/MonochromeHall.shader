Shader "VRClub/Monochrome Hall"
{
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass
  {
   Tags { "LightMode"="SRPDefaultUnlit" }
   Cull Off
   ZWrite On
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Attributes { float3 pos : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Varyings
   {
    float4 clipPos : SV_POSITION;
    float3 world : TEXCOORD0;
    half3 normal : TEXCOORD1;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   Varyings Vert(Attributes v)
   {
    Varyings o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.world = TransformObjectToWorld(v.pos);
    o.clipPos = TransformWorldToHClip(o.world);
    o.normal = TransformObjectToWorldNormal(v.normal);
    return o;
   }
   float stripe(float d, float halfWidth)
   {
    float aa = max(0.0005, fwidth(d)*0.65);
    return saturate(0.5+(halfWidth-abs(d))/(2*aa))*saturate(2*halfWidth/aa);
   }
   float wash(float d) { return rcp(1.0+d*d); }
   half4 Frag(Varyings i) : SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 p = i.world.xz;
    float y = i.world.y;
    float r = length(p);
    float l;
    if (abs(i.normal.y) > 0.8)
    {
     if (y < 1.0)
     {
      // Matte graphite, metre seams and two restrained inlays.
      float2 cell = abs(frac(p+0.5)-0.5);
      float seam = stripe(min(cell.x,cell.y),0.006);
      l = 0.061 + 0.055*wash(r*0.21) - 0.018*seam;
      l += 0.024*wash((r-4.1)*1.8);
      l += 0.12*stripe(r-0.8,0.009) + 0.065*stripe(r-6.92,0.014);
      l += 0.19*stripe(r-7.03,0.024) + 0.024*wash((r-7.03)*6);
      l *= 1.0-0.70*smoothstep(7.08,7.55,r);
      l += 0.065*wash((r-9.75)*3);
     }
     else if (y < 7.0)
     {
      l = 0.044 + 0.045*wash(r*0.5);
      l += 0.62*stripe(r-3.98,0.13) + 0.10*wash((r-3.98)*4);
      l += 0.17*stripe(r-3.62,0.016);
      l += 0.06*stripe(r-1.24,0.022);
     }
     else
     {
      l = 0.021+0.075*wash((r-4.6)*2)+0.085*wash((r-9.6)*2);
      l += 0.42*stripe(r-8.94,0.055);
     }
    }
    else if (r > 9.70)
    {
     float sector = atan2(p.y,p.x)*3.81971863;
     float panel = abs(frac(sector+0.5)-0.5);
     float joint = smoothstep(0.46,0.49,panel);
     l = 0.038+0.065*smoothstep(0.1,5.9,y)+0.065*wash((y-5.8)*1.3);
     l *= 1.0-0.76*joint;
     l += 0.12*wash((y-0.36)*3.4)+0.18*wash((y-6.6)*2.8);
     l += 0.49*stripe(y-0.32,0.035)+0.54*stripe(y-6.64,0.075);
     l *= 1.0-0.76*smoothstep(6.78,6.85,y);
    }
    else if (r > 8.0)
    {
     // Recessed light on the inward face of each architectural rib.
     float face = saturate(-dot(i.normal.xz,p/r));
     float slot = smoothstep(0.48,0.51,y)*(1-smoothstep(5.96,5.99,y));
     l = 0.014+0.048*face+0.38*slot*step(0.98,face);
    }
    else l = y > 5.0 ? 0.17 : 0.019;
    return half4(l,l,l,1);
   }
   ENDHLSL
  }
 }
}
