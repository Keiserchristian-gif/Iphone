// Forward pass of the city's terrain (FPVSim/Gelaende).
//
// Unity's terrain blends its layers with the weights of the splat map, which has one pixel per 1.1 m: every border
// between lawn and paving was a metre of green-grey haze, every lawn a soft blot. Real ground has edges. So this pass
//   - reads the weights with a cubic filter (smooth outlines instead of the diamonds of a bilinear one) and lets
//     the strongest ground win, pushed back and forth by the scans' own relief: a lawn ends at a line a few
//     centimetres wide that follows the stones and the blades, not at a ramp;
//   - draws all grounds in one pass (URP's terrain needs a second, additive pass from the fifth layer on);
//   - lays paving, asphalt and lawn exactly as the street surfaces do (BodenForward.hlsl: the same scans, sizes, mix
//     with a turned copy, worn patches, large variation, all from the world position), so the terrain beside a
//     carriageway, a pavement or a mapped lawn is the same ground and not a lighter, blurred relative. Keep the two
//     files in step;
//   - skips the scans that have no weight at a pixel.
//
// Weights: _CtlA = aerial image, paving, lawn, asphalt; _CtlB = rock, (lawn, former meadow layer), earth, unused.
// Per ground X (P paving, G lawn, A asphalt, R rock, E earth):
//   _LookX = (1 / metres the scan covers, 1 = mix with a turned copy, large variation, gloss follows brightness)
//   _TintX = (tint rgb, smoothness)
//   _MeanX = (mean brightness of the scan, 1 / metres the worn scan covers, amount of the worn scan,
//             brightness of the scan / brightness of the worn scan)
// _Bumps = normal strength of paving, lawn, asphalt, rock; _BumpE.x = of earth.
#ifndef FPVSIM_GELAENDE_FORWARD_INCLUDED
#define FPVSIM_GELAENDE_FORWARD_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"

TEXTURE2D(_CtlA);       SAMPLER(sampler_CtlA);
TEXTURE2D(_CtlB);
TEXTURE2D(_Ortho);      SAMPLER(sampler_Ortho);
TEXTURE2D(_ScanP);      SAMPLER(sampler_ScanP);
TEXTURE2D(_ScanPn);
TEXTURE2D(_ScanG);
TEXTURE2D(_ScanGn);
TEXTURE2D(_ScanGw);
TEXTURE2D(_ScanA);
TEXTURE2D(_ScanAn);
TEXTURE2D(_ScanAw);
TEXTURE2D(_ScanR);
TEXTURE2D(_ScanRn);
TEXTURE2D(_ScanE);
TEXTURE2D(_ScanEn);
TEXTURE2D(_NoiseMap);   SAMPLER(sampler_NoiseMap);

float4 _CtlA_TexelSize;
float4 _LookP, _LookG, _LookA, _LookR, _LookE;
float4 _TintP, _TintG, _TintA, _TintR, _TintE;
float4 _MeanP, _MeanG, _MeanA, _MeanR, _MeanE;
float4 _Bumps, _BumpE;
// film mode (Kino.cs), global: 0 = the ground as it is, 1 = plain light clay without scans' relief (the "Gelände" state of the film)
float _KinoClay;
// x: how far the scans' relief moves a border (in weight), y: width of the border (in weight),
// z: 1 / metres per pixel of the weights (a border is never narrower than a pixel of the screen)
float4 _Kanten;

// The weights at uv, through a cubic B-spline of four bilinear taps per texture.
void Gewichte(float2 uv, out half4 a, out half4 b)
{
    float2 st = uv * _CtlA_TexelSize.zw - 0.5;
    float2 i = floor(st), f = st - i;
    float2 f1 = 1.0 - f;
    float2 w0 = f1 * f1 * f1 / 6.0;
    float2 w1 = 2.0 / 3.0 - 0.5 * f * f * (2.0 - f);
    float2 w2 = 2.0 / 3.0 - 0.5 * f1 * f1 * (2.0 - f1);
    float2 w3 = f * f * f / 6.0;
    float2 g0 = w0 + w1, g1 = w2 + w3;
    float2 p0 = (i - 0.5 + w1 / g0) * _CtlA_TexelSize.xy;
    float2 p1 = (i + 1.5 + w3 / g1) * _CtlA_TexelSize.xy;
    a = g0.y * (g0.x * SAMPLE_TEXTURE2D_LOD(_CtlA, sampler_CtlA, float2(p0.x, p0.y), 0) + g1.x * SAMPLE_TEXTURE2D_LOD(_CtlA, sampler_CtlA, float2(p1.x, p0.y), 0))
      + g1.y * (g0.x * SAMPLE_TEXTURE2D_LOD(_CtlA, sampler_CtlA, float2(p0.x, p1.y), 0) + g1.x * SAMPLE_TEXTURE2D_LOD(_CtlA, sampler_CtlA, float2(p1.x, p1.y), 0));
    b = g0.y * (g0.x * SAMPLE_TEXTURE2D_LOD(_CtlB, sampler_CtlA, float2(p0.x, p0.y), 0) + g1.x * SAMPLE_TEXTURE2D_LOD(_CtlB, sampler_CtlA, float2(p1.x, p0.y), 0))
      + g1.y * (g0.x * SAMPLE_TEXTURE2D_LOD(_CtlB, sampler_CtlA, float2(p0.x, p1.y), 0) + g1.x * SAMPLE_TEXTURE2D_LOD(_CtlB, sampler_CtlA, float2(p1.x, p1.y), 0));
}

// One ground at m (metres, world x/z), as BodenSurface lays it on a flat face. dx, dy: screen derivatives of m (the
// scans are read inside branches). rel: brightness against the scan's mean, the ground's relief for the borders.
void Scan(TEXTURE2D(tex), TEXTURE2D(nrm), TEXTURE2D(wornTex), float2 m, float2 dx, float2 dy, half4 big, half4 mid,
          float4 look, float4 tint, float4 mean, half bump, out half3 col, out half3 nt, out half smooth, out half rel)
{
    float2 uv = m * look.x, gx = dx * look.x, gy = dy * look.x;
    col = SAMPLE_TEXTURE2D_GRAD(tex, sampler_ScanP, uv, gx, gy).rgb;
    nt = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(nrm, sampler_ScanP, uv, gx, gy), bump);
    if (look.y > 0.5)
    {
        // the same scan, turned by 37 degrees, a little larger and shifted
        float2 uv2 = float2(uv.x * 0.7986 - uv.y * 0.6018, uv.x * 0.6018 + uv.y * 0.7986) * 0.83 + float2(0.43, 0.17);
        float2 gx2 = float2(gx.x * 0.7986 - gx.y * 0.6018, gx.x * 0.6018 + gx.y * 0.7986) * 0.83;
        float2 gy2 = float2(gy.x * 0.7986 - gy.y * 0.6018, gy.x * 0.6018 + gy.y * 0.7986) * 0.83;
        half3 col2 = SAMPLE_TEXTURE2D_GRAD(tex, sampler_ScanP, uv2, gx2, gy2).rgb;
        half3 nt2 = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(nrm, sampler_ScanP, uv2, gx2, gy2), bump);
        nt2.xy = float2(nt2.x * 0.7986 + nt2.y * 0.6018, -nt2.x * 0.6018 + nt2.y * 0.7986);
        half w = smoothstep(0.38, 0.62, mid.g * 0.7 + big.a * 0.3);
        col = lerp(col, col2, w);
        nt = lerp(nt, nt2, w);
    }
    rel = dot(col, half3(0.299, 0.587, 0.114)) / max(mean.x, 0.02);

    half worn = 0.0;
    if (mean.z > 0.01)
    {
        half3 wcol = SAMPLE_TEXTURE2D_GRAD(wornTex, sampler_ScanP, m.yx * mean.y + 0.29, dx.yx * mean.y, dy.yx * mean.y).rgb * mean.w;
        worn = smoothstep(0.36, 0.68, big.r * 0.62 + mid.b * 0.38) * mean.z;
        col = lerp(col, wcol * lerp(1.0, rel, 0.35), worn);
    }

    half macro = (big.g - 0.5) * 0.42 + (mid.r - 0.5) * 0.22;
    col *= 1.0 + macro * look.z;
    col *= 1.0 + (big.b - 0.5) * half3(0.07, 0.0, -0.09) * look.z;
    col *= tint.rgb;

    smooth = tint.a * saturate(1.0 + look.w * (rel - 1.0)) * (0.75 + 0.5 * mid.a);
    smooth = lerp(smooth, smooth * 0.85, worn);
}

void GelaendeFragment(
    Varyings IN
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
    )
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
#ifdef _ALPHATEST_ON
    ClipHoles(IN.uvMainAndLM.xy);
#endif

    float2 tuv = IN.uvMainAndLM.xy;
    float2 m = IN.positionWS.xz;
    float2 dx = ddx(m), dy = ddy(m);

    half4 a, b;
    Gewichte((tuv * (_CtlA_TexelSize.zw - 1.0) + 0.5) * _CtlA_TexelSize.xy, a, b);
    // paving, lawn, asphalt, rock, earth
    half p[5] = { a.g, a.b + b.g, a.a, b.r, b.b };
    half sumD = p[0] + p[1] + p[2] + p[3] + p[4];
    half aerial = saturate(a.r / max(a.r + sumD, 1e-4));

    half4 big = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, m / 41.0);
    half4 mid = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, m.yx / 9.7 + 0.37);
    // what is left of the aerial image: the river bed, and a breath of its colour elsewhere. Read blurred where it
    // only tints, so no car or shadow of the day it was taken is stamped onto the scans.
    half3 photo = SAMPLE_TEXTURE2D_BIAS(_Ortho, sampler_Ortho, tuv, 3.0 * saturate(2.0 - 2.0 * aerial)).rgb;

    half3 col[5];
    half3 nt[5];
    half sm[5];
    half score[5];
    half best = -10.0;
    half present = 0.004 * max(sumD, 1e-4);
    for (int k = 0; k < 5; k++)
    {
        col[k] = 0.0; nt[k] = half3(0.0, 0.0, 1.0); sm[k] = 0.0; score[k] = -10.0;
    }
    half rel;
    half invD = 1.0 / max(sumD, 1e-4);
    if (p[0] > present)
    {
        Scan(_ScanP, _ScanPn, _ScanP, m, dx, dy, big, mid, _LookP, _TintP, _MeanP, _Bumps.x, col[0], nt[0], sm[0], rel);
        score[0] = p[0] * invD + _Kanten.x * (rel - 1.0);
        best = max(best, score[0]);
    }
    if (p[1] > present)
    {
        Scan(_ScanG, _ScanGn, _ScanGw, m, dx, dy, big, mid, _LookG, _TintG, _MeanG, _Bumps.y, col[1], nt[1], sm[1], rel);
        score[1] = p[1] * invD + _Kanten.x * (rel - 1.0);
        best = max(best, score[1]);
    }
    if (p[2] > present)
    {
        Scan(_ScanA, _ScanAn, _ScanAw, m, dx, dy, big, mid, _LookA, _TintA, _MeanA, _Bumps.z, col[2], nt[2], sm[2], rel);
        score[2] = p[2] * invD + _Kanten.x * (rel - 1.0);
        best = max(best, score[2]);
    }
    if (p[3] > present)
    {
        Scan(_ScanR, _ScanRn, _ScanR, m, dx, dy, big, mid, _LookR, _TintR, _MeanR, _Bumps.w, col[3], nt[3], sm[3], rel);
        score[3] = p[3] * invD + _Kanten.x * (rel - 1.0);
        best = max(best, score[3]);
    }
    if (p[4] > present)
    {
        Scan(_ScanE, _ScanEn, _ScanE, m, dx, dy, big, mid, _LookE, _TintE, _MeanE, _BumpE.x, col[4], nt[4], sm[4], rel);
        score[4] = p[4] * invD + _Kanten.x * (rel - 1.0);
        best = max(best, score[4]);
    }

    // the strongest ground wins; within the band the next one still shows
    half band = max(_Kanten.y, 0.6 * max(length(dx), length(dy)) * _Kanten.z);
    half3 albedo = 0.0;
    half3 normalTS = 0.0;
    half smoothness = 0.0;
    half tot = 0.0;
    for (int j = 0; j < 5; j++)
    {
        half w = saturate((score[j] - best) / band + 1.0);
        albedo += col[j] * w;
        normalTS += nt[j] * w;
        smoothness += sm[j] * w;
        tot += w;
    }
    tot = max(tot, 1e-4);
    albedo /= tot; normalTS /= tot; smoothness /= tot;

    albedo = lerp(albedo, photo, aerial);
    normalTS = lerp(normalTS, half3(0.0, 0.0, 1.0), aerial);
    smoothness = lerp(smoothness, 0.05, aerial);
    if (_KinoClay > 0.001)
    {
        albedo = lerp(albedo, half3(0.50, 0.46, 0.40), _KinoClay);   // linear light: a warm light clay
        normalTS = lerp(normalTS, half3(0.0, 0.0, 1.0), _KinoClay * 0.85);
        smoothness = lerp(smoothness, 0.04, _KinoClay);
    }
    normalTS = normalize(normalTS + half3(0.0, 0.0, 1e-4));

    InputData inputData;
    InitializeInputData(IN, normalTS, inputData);
    SetupTerrainDebugTextureData(inputData, IN.uvMainAndLM.xy);

    half metallic = 0.0;
    half occlusion = 1.0;
#if defined(_DBUFFER)
    half3 specular = half3(0.0h, 0.0h, 0.0h);
    ApplyDecal(IN.clipPos, albedo, specular, inputData.normalWS, metallic, occlusion, smoothness);
#endif

    InitializeBakedGIData(IN, inputData);

    half4 color = UniversalFragmentPBR(inputData, albedo, metallic, half3(0.0h, 0.0h, 0.0h), smoothness, occlusion, half3(0, 0, 0), 1.0);
    SplatmapFinalColor(color, inputData.fogCoord);
    outColor = half4(color.rgb, 1.0h);

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
