// Facade surface input: URP's LitInput with a different parallax step.
// The facade textures are mapped in metres (one repeat = 1 / _BaseMap_ST.xy metres, 8 m x 32 m), so URP's one-step
// parallax would shift four times more vertically than horizontally. This version marches the view ray into the
// wall in metres (parallax occlusion mapping) against a depth map: 0 = wall surface (sills, cornices), 1 = _Parallax
// metres deep (window glass). It fades out where a pixel covers more than a few centimetres of wall.
#ifndef FPVSIM_FACADE_INPUT_INCLUDED
#define FPVSIM_FACADE_INPUT_INCLUDED

#define ApplyPerPixelDisplacement LitApplyPerPixelDisplacementUnused
#define InitializeStandardLitSurfaceData LitInitializeStandardLitSurfaceData
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
#undef ApplyPerPixelDisplacement
#undef InitializeStandardLitSurfaceData

static half g_FacadeDepth = 0;

void ApplyPerPixelDisplacement(half3 viewDirTS, inout float2 uv)
{
#if defined(_PARALLAXMAP)
    float2 dx = ddx(uv), dy = ddy(uv);
    float2 metresPerUv = 1.0 / max(abs(_BaseMap_ST.xy), 1e-4);
    // wall covered by one pixel, in metres
    float mpp = max(length(dx * metresPerUv), length(dy * metresPerUv));
    float fade = saturate(2.0 - mpp / 0.04);
    if (fade <= 0.0)
    {
        g_FacadeDepth = SAMPLE_TEXTURE2D_GRAD(_ParallaxMap, sampler_ParallaxMap, uv, dx, dy).r;
        return;
    }
    float3 v = normalize(float3(viewDirTS));
    // uv change when the ray goes the full depth into the wall
    float2 duv = -v.xy / max(v.z, 0.25) * (_Parallax * fade) * _BaseMap_ST.xy;
    const int Steps = 12;
    float stepD = 1.0 / Steps;
    float d = 0.0;
    float h = SAMPLE_TEXTURE2D_GRAD(_ParallaxMap, sampler_ParallaxMap, uv, dx, dy).r;
    float prevD = 0.0, prevH = h;
    [loop] for (int i = 0; i < Steps; i++)
    {
        if (d >= h) break;
        prevD = d; prevH = h;
        d += stepD;
        h = SAMPLE_TEXTURE2D_GRAD(_ParallaxMap, sampler_ParallaxMap, uv + duv * d, dx, dy).r;
    }
    // where the ray crossed the depth map between the last two steps
    float before = prevH - prevD, after = h - d;
    float t = saturate(before / max(before - after, 1e-4));
    float hit = lerp(prevD, d, t);
    uv += duv * hit;
    g_FacadeDepth = hit;
#endif
}

inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData outSurfaceData)
{
    LitInitializeStandardLitSurfaceData(uv, outSurfaceData);
#if defined(_PARALLAXMAP)
    // deep in a window reveal less light reaches
    half ao = 1.0 - 0.5 * saturate((g_FacadeDepth - 0.3) / 0.7);
    outSurfaceData.occlusion *= ao;
    outSurfaceData.albedo *= lerp(1.0, ao, 0.6);
#endif
}

#endif
