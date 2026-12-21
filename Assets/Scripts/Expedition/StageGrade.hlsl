#ifndef VRCLUB_STAGE_GRADE
#define VRCLUB_STAGE_GRADE
#if defined(SHADER_API_MOBILE)
float4 _VRClubStageGrade;
#endif

half4 GradeStageSurface(half4 surface)
{
#if defined(SHADER_API_MOBILE)
    half3 grade = (half3)_VRClubStageGrade.xyz;
    half3 rgb = surface.rgb * (1.0h + grade.x) + grade.y;
    half luma = dot(rgb, half3(0.2126h, 0.7152h, 0.0722h));
    surface.rgb = max(0.0h, rgb + (rgb - luma) * grade.z);
#endif
    return surface;
}
#endif
