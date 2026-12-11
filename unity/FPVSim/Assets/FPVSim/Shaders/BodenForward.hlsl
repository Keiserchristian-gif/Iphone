// Forward pass of the street surfaces (FPVSim/Boden): URP's Lit for ground that is seen from 30 cm and from 300 m.
//
// A photo scan laid flat repeats every metre or two, has the same colour everywhere and looks like a carpet. Real
// ground does not. So this pass
//   - lays every scan at its real size, from the world position (flat faces: x/z, kerb and wall faces: along/height),
//     so the stones are as large as real ones and a face needs no uv;
//   - for surfaces without a pattern (asphalt, gravel, concrete) mixes the scan with a turned and shifted copy of
//     itself, where a noise says so: the repeat disappears;
//   - goes over into a second scan and back, softly and without a jump in tone (older, coarser asphalt in the newer
//     one): a patch with a firm edge and its own tone reads as camouflage from above;
//   - varies brightness and tint over tens of metres, and the gloss with the brightness (joints are dull);
//   - for road markings paints over the asphalt and lets the paint wear off in spots.
//
// Only Lit's own material properties are used, with other meanings, so the SRP batcher takes the shader:
//   _BaseMap_ST.xy           1 / metres the scan covers
//   _DetailAlbedoMap_ST.xy   1 / metres the worn scan covers
//   _DetailAlbedoMapScale    how much of the worn scan (0 = none)
//   _DetailNormalMapScale    brightness of the first scan / brightness of the worn scan
//   _Parallax                > 0.5: mix with a turned copy (surfaces without a pattern)
//   _OcclusionStrength       strength of the large brightness and tint variation
//   _ClearCoatMask           how much the gloss follows the brightness of the scan
//   _ClearCoatSmoothness     > 0.5: upright faces are laid by the mesh's uv (metres along the wall, height) instead of
//                            the world position. A quay wall bends; "along the face" from the world position jumps
//                            at every bend, by metres far from the origin, and the courses of stone would not meet
//   _EmissionColor           rgb paint colour, a = paint amount (road markings)
//   _Cutoff                  mean brightness of the scan (linear), so "brighter than usual" can be told
// _NoiseMap: four independent soft noises (StreetImporter.Noise).
#ifndef FPVSIM_BODEN_FORWARD_INCLUDED
#define FPVSIM_BODEN_FORWARD_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

TEXTURE2D(_WornMap);
TEXTURE2D(_NoiseMap);   SAMPLER(sampler_NoiseMap);

void BodenSurface(float3 positionWS, float3 n, float2 meshUv, out SurfaceData sd, out float3 normalWS)
{
    // the face's own directions and its coordinates in metres
    float3 t, b;
    float2 m;
    if (abs(n.y) > 0.7)
    {
        t = normalize(float3(1.0, 0.0, 0.0) - n * n.x);
        b = cross(t, n);
        m = positionWS.xz;
    }
    else
    {
        t = normalize(cross(float3(0.0, 1.0, 0.0), n));
        b = float3(0.0, 1.0, 0.0);
        m = _ClearCoatSmoothness > 0.5 ? meshUv / _BaseMap_ST.xy : float2(dot(positionWS, t), positionWS.y);
    }

    half4 big = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, m / 41.0);
    half4 mid = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, m.yx / 9.7 + 0.37);

    float2 uv = m * _BaseMap_ST.xy;
    half3 col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
    half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
    if (_Parallax > 0.5)
    {
        // the same scan, turned by 37 degrees, a little larger and shifted
        float2 uv2 = float2(uv.x * 0.7986 - uv.y * 0.6018, uv.x * 0.6018 + uv.y * 0.7986) * 0.83 + float2(0.43, 0.17);
        half3 col2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv2).rgb;
        half3 nt2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv2), _BumpScale);
        nt2.xy = float2(nt2.x * 0.7986 + nt2.y * 0.6018, -nt2.x * 0.6018 + nt2.y * 0.7986);
        half w = smoothstep(0.38, 0.62, mid.g * 0.7 + big.a * 0.3);
        col = lerp(col, col2, w);
        nt = lerp(nt, nt2, w);
    }
    half rel = dot(col, half3(0.299, 0.587, 0.114)) / max(_Cutoff, 0.02);   // 1 = as bright as the scan's mean

    half worn = 0.0;
    if (_DetailAlbedoMapScale > 0.01)
    {
        half3 wcol = SAMPLE_TEXTURE2D(_WornMap, sampler_BaseMap, m.yx * _DetailAlbedoMap_ST.xy + 0.29).rgb * _DetailNormalMapScale;
        // wide, soft transitions over several metres
        worn = smoothstep(0.36, 0.68, big.r * 0.62 + mid.b * 0.38) * _DetailAlbedoMapScale;
        // the worn scan carries the stains and the coarser stone, the first scan keeps a little of its grain
        col = lerp(col, wcol * lerp(1.0, rel, 0.35), worn);
    }

    // large variation: lighter and darker stretches, slightly warmer and cooler
    half macro = (big.g - 0.5) * 0.42 + (mid.r - 0.5) * 0.22;
    col *= 1.0 + macro * _OcclusionStrength;
    col *= 1.0 + (big.b - 0.5) * half3(0.07, 0.0, -0.09) * _OcclusionStrength;
    col *= _BaseColor.rgb;

    half smooth = _Smoothness * saturate(1.0 + _ClearCoatMask * (rel - 1.0)) * (0.75 + 0.5 * mid.a);
    smooth = lerp(smooth, smooth * 0.85, worn);     // old asphalt is rougher and duller

    if (_EmissionColor.a > 0.01)
    {
        // paint: thick at first, worn through on the high grains and in patches
        half cover = smoothstep(0.30, 0.50, mid.a * 0.55 + big.r * 0.25 + (1.0 - rel) * 0.30 + 0.12);
        cover = lerp(1.0, 0.25 + 0.75 * cover, _EmissionColor.a);
        col = lerp(col, _EmissionColor.rgb * (0.80 + 0.2 * rel) * (1.0 + macro * 0.6), cover);
        smooth = lerp(smooth, 0.30, cover);
        nt.xy *= 1.0 - 0.6 * cover;
    }

    sd = (SurfaceData)0;
    sd.albedo = col;
    sd.alpha = 1.0;
    sd.metallic = _Metallic;
    sd.smoothness = saturate(smooth);
    sd.normalTS = half3(0.0, 0.0, 1.0);
    sd.occlusion = 1.0;
    normalWS = normalize(t * nt.x + b * nt.y + n * nt.z);
}

void BodenFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif

    SurfaceData surfaceData;
    float3 groundNormal;
    BodenSurface(input.positionWS, normalize(input.normalWS), input.uv, surfaceData, groundNormal);

    InputData inputData;
    InitializeInputData(input, surfaceData.normalTS, inputData);
    inputData.normalWS = groundNormal;
    SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));

#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
#endif

    InitializeBakedGIData(input, inputData);

    half4 color = UniversalFragmentPBR(inputData, surfaceData);
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent(_Surface));

    outColor = color;

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
