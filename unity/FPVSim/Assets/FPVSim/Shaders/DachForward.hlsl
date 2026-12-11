// Forward pass of the pitched roofs (FPVSim/Dach): URP's Lit with photo scans of slates and of clay tiles laid along
// every roof face.
//
// The roofs' base colour is the aerial photo, mapped from above (uv = position on the map). From the air that is
// right, but up close it is a blur of 25 cm pixels, and anything mapped from above runs across the roof faces at any
// angle. So the covering is laid here, per pixel, in the roof face's own directions (along the eaves, up the slope),
// which follow from the world position and the face normal alone:
//   - the photo gives each roof its tone (averaged over the roof face, kept within what slate or clay can be);
//   - on it lies a scan at its real size: slate scales (the Moselle slate of the old town), or flat clay tiles on the
//     roofs that are red in the photo. Which of the two is decided per building at import (CityImporter.MarkClayRoofs)
//     and written into the uv: u + 2 means clay. One roof never mixes the two;
//   - the scan's normal map tilts the light on every slate;
//   - streaks of weathering run down the slope, patches of lichen grow on it (soft noises, StreetImporter.Noise).
//
// Lit's material properties with other meanings, so the SRP batcher takes the shader:
//   _BaseMap                 the aerial photo
//   _BumpMap, _BumpScale     normals of the slate scan
//   _DetailAlbedoMap_ST.xy   1 / metres the slate scan covers, .zw the same for the clay scan
//   _Cutoff                  mean brightness of the slate scan (linear), _ClearCoatMask that of the clay scan
//   _DetailAlbedoMapScale    1 / metres the gravel scan of the flat roofs covers (0 = flat faces keep the photo),
//   _ClearCoatSmoothness     its mean brightness
#ifndef FPVSIM_DACH_FORWARD_INCLUDED
#define FPVSIM_DACH_FORWARD_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

TEXTURE2D(_RoofMap);        SAMPLER(sampler_RoofMap);
TEXTURE2D(_ClayMap);
TEXTURE2D(_ClayNormalMap);
TEXTURE2D(_FlatMap);
TEXTURE2D(_FlatNormalMap);
TEXTURE2D(_FlatWideMap);
TEXTURE2D(_NoiseMap);       SAMPLER(sampler_NoiseMap);

void DachSurface(float3 positionWS, float3 n, float2 uv, bool clay, inout SurfaceData sd, inout float3 normalWS)
{
    float pitch = 1.0 - n.y * n.y;
    if (pitch < 0.004)
    {
        // Flat faces have no slope to lay rows along, and their covering is gravel or bitumen. Taken as it is the
        // photo is a blur of 25 cm pixels with the shadows of that one afternoon in it. So here too the photo gives
        // only the tone of the roof (its average over some twenty metres), and
        // on it lies a gravel scan at its real size, mapped from above.
        if (_DetailAlbedoMapScale <= 0.0) return;
        float3 fx = ddx(positionWS), fy = ddy(positionWS);
        half fnear = 1.0 - smoothstep(60.0, 180.0, distance(positionWS, _WorldSpaceCameraPos));
        half3 favg = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 6.5).rgb;
        half flum = max(dot(favg, half3(0.299, 0.587, 0.114)), 0.004);
        float2 fuv = positionWS.xz * _DetailAlbedoMapScale;
        float2 fgx0 = fx.xz * _DetailAlbedoMapScale, fgy0 = fy.xz * _DetailAlbedoMapScale;
        float2 fgx = fgx0, fgy = fgy0;
        half3 fsoft = lerp(half3(1.0, 1.0, 1.0), favg / flum, 0.5) * clamp(flum * 0.6, 0.07, 0.30);
        half fdetail = dot(sd.albedo, half3(0.299, 0.587, 0.114)) / max(flum * dot(_BaseColor.rgb, half3(0.299, 0.587, 0.114)), 0.004);
        // the photo's own light and dark (that afternoon's shadows) only from far away, where it reads as roof
        // furniture; nearer the roof is gravel, mottled as gravel roofs are where water stands and dust gathers
        half ffar = smoothstep(120.0, 320.0, distance(positionWS, _WorldSpaceCameraPos));
        half3 fbase = fsoft * lerp(1.0, clamp(fdetail, 0.45, 2.2), ffar);
        half4 fmot = SAMPLE_TEXTURE2D_GRAD(_NoiseMap, sampler_NoiseMap, positionWS.xz * 0.11 + 0.21, fx.xz * 0.11, fy.xz * 0.11);
        // What shows from 20 to 100 m, where the gravel's grain is smaller than a pixel: the stains, patches and coarse
        // grain of a mineral-surfaced bitumen sheet, from a scan of old, mottled asphalt at its real size (3.1 m).
        // Before, the gravel scan itself stood in for it, six times too large, and a soft noise: the roof was a
        // smooth grey with clouds in it.
        float2 wuv = positionWS.zx / 3.1 + 0.4;
        half3 fwide = SAMPLE_TEXTURE2D_GRAD(_FlatWideMap, sampler_RoofMap, wuv, fx.zx / 3.1, fy.zx / 3.1).rgb;
        fbase *= (1.0 + ((fmot.r - 0.5) * 0.08 + (fmot.a - 0.5) * 0.05) * (1.0 - ffar))
               * lerp(1.0, clamp(dot(fwide, half3(0.299, 0.587, 0.114)) / 0.195, 0.5, 1.7), 0.6 * (1.0 - ffar));
        half3 fscan = SAMPLE_TEXTURE2D_GRAD(_FlatMap, sampler_RoofMap, fuv, fgx, fgy).rgb;
        half3 fnt = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_FlatNormalMap, sampler_RoofMap, fuv, fgx, fgy), _BumpScale * fnear);
        // (a good half of the scan's contrast: its stones are coarse and nearly black and white, a roof's ballast is
        // washed, dusty and reads as one grey from the air)
        half frel = lerp(1.0, dot(fscan, half3(0.299, 0.587, 0.114)) / max(_ClearCoatSmoothness, 0.01), 0.55 * fnear);
        half fpatch = SAMPLE_TEXTURE2D_GRAD(_NoiseMap, sampler_NoiseMap, positionWS.xz * 0.037 + 0.37, fx.xz * 0.037, fy.xz * 0.037).g;
        sd.albedo = fbase * frel * (1.0 + (fpatch - 0.5) * 0.12 * fnear);
        sd.smoothness = lerp(sd.smoothness, 0.08, fnear);
        normalWS = normalize(float3(fnt.x, fnt.z * (n.y < 0.0 ? -1.0 : 1.0), fnt.y));
        return;
    }
    float3 up = normalize(float3(-n.x * n.y, pitch, -n.z * n.y));   // up the slope
    float3 along = normalize(cross(up, n));                         // along the eaves
    float2 m = float2(dot(positionWS, along), dot(positionWS, up));
    float perM = clay ? _DetailAlbedoMap_ST.z : _DetailAlbedoMap_ST.x;
    float2 ruv = m * perM;
    // the world position is continuous over the ridges, the roof coordinates are not: take the gradients from it
    float3 px = ddx(positionWS), py = ddy(positionWS);
    float2 gx = float2(dot(px, along), dot(px, up));
    float2 gy = float2(dot(py, along), dot(py, up));

    float dist = distance(positionWS, _WorldSpaceCameraPos);
    half near = 1.0 - smoothstep(60.0, 180.0, dist);

    // The roof's own colour comes from the photo, but only its tone, averaged over the whole roof face (some eight
    // metres): the photo is sunlit and overexposed on a roof, with white glints, roof windows and shadows in it.
    // Taken as it is, slate came out pale blue-grey with white stains, clay dark violet. So the average gives the
    // hue and whether this roof is lighter or darker than its neighbours, within what the material can be: slate
    // is anthracite, fired clay a dull red.
    half3 avg = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 5.0).rgb;
    half lumAvg = max(dot(avg, half3(0.299, 0.587, 0.114)), 0.004);
    half3 hue = avg / lumAvg;
    half lumRoof;
    if (clay)
    {
        hue = lerp(hue, half3(1.98, 0.62, 0.37), 0.6);
        lumRoof = clamp(lumAvg * 0.55, 0.085, 0.16);
    }
    else
    {
        hue = lerp(half3(1.0, 1.0, 1.0), hue, 0.55) * half3(0.95, 1.0, 1.09);
        lumRoof = clamp(lumAvg * 0.36, 0.05, 0.125);
    }
    half3 soft = hue * lumRoof;
    // far away the photo's own detail stays (dormers, chimneys, roof windows), brought to the same tone
    half detail = dot(sd.albedo, half3(0.299, 0.587, 0.114)) / max(lumAvg * dot(_BaseColor.rgb, half3(0.299, 0.587, 0.114)), 0.004);
    half3 far = soft * clamp(detail, 0.45, 2.2);
    half3 base = lerp(far, soft, near * 0.9);

    half3 scan;
    half3 nt;
    if (clay)
    {
        scan = SAMPLE_TEXTURE2D_GRAD(_ClayMap, sampler_RoofMap, ruv, gx * perM, gy * perM).rgb;
        nt = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_ClayNormalMap, sampler_RoofMap, ruv, gx * perM, gy * perM), _BumpScale);
    }
    else
    {
        scan = SAMPLE_TEXTURE2D_GRAD(_RoofMap, sampler_RoofMap, ruv, gx * perM, gy * perM).rgb;
        nt = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_RoofMap, ruv, gx * perM, gy * perM), _BumpScale);
    }
    half mean = clay ? _ClearCoatMask : _Cutoff;
    half rel = dot(scan, half3(0.299, 0.587, 0.114)) / max(mean, 0.01);      // 1 = as bright as the scan's mean
    // the photo gives the roof's colour, the scan its slates; clay tiles also bring half of their own red
    half3 col = base * rel;
    if (clay) col = lerp(col, scan * (dot(base, half3(0.299, 0.587, 0.114)) / max(mean, 0.01)), 0.5);

    // weathering: streaks down the slope, large patches, a little lichen
    half streak = SAMPLE_TEXTURE2D_GRAD(_NoiseMap, sampler_NoiseMap, float2(m.x * 0.21, m.y * 0.018), gx * float2(0.21, 0.018), gy * float2(0.21, 0.018)).r;
    half4 patch = SAMPLE_TEXTURE2D_GRAD(_NoiseMap, sampler_NoiseMap, m * 0.037 + 0.37, gx * 0.037, gy * 0.037);
    half wear = 1.0 + ((streak - 0.5) * 0.34 + (patch.g - 0.5) * 0.30) * near;
    half lichen = smoothstep(0.60, 0.80, patch.b) * smoothstep(0.42, 0.62, streak) * near;

    col *= wear;
    col = lerp(col, col * half3(1.02, 1.10, 0.72) + half3(0.02, 0.025, 0.0), lichen * 0.28);
    sd.albedo = col;
    sd.smoothness = lerp(sd.smoothness, (clay ? 0.12 : 0.30) * (0.6 + 0.4 * saturate(rel)) * (0.75 + 0.5 * patch.a), near) * (1.0 - 0.5 * lichen);
    normalWS = normalize(along * nt.x + up * nt.y + n * nt.z);
}

void DachFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    // u + 2: this building's roof is of clay tiles (the photo itself lies in 0..1)
    bool clay = input.uv.x > 1.5;
    float2 uv = float2(input.uv.x - (clay ? 2.0 : 0.0), input.uv.y);

    SurfaceData surfaceData;
    InitializeStandardLitSurfaceData(uv, surfaceData);

#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif

    float3 faceNormal = normalize(input.normalWS);
    float3 roofNormal = faceNormal;
    DachSurface(input.positionWS, faceNormal, uv, clay, surfaceData, roofNormal);

    InputData inputData;
    InitializeInputData(input, surfaceData.normalTS, inputData);
    inputData.normalWS = roofNormal;
    SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(uv, _BaseMap));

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
