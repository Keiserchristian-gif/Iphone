// Shared by FPVSim/Baum and FPVSim/BaumImpostor: wind and the dithered blend between levels of detail.
#ifndef FPV_BAUM_COMMON
#define FPV_BAUM_COMMON

// set every frame by TreeField: xz = direction the wind blows to, y = gust (0..1.5), w = strength (0 calm .. 1 storm)
float4 _FPVWind;

// One phase per tree from its position: no two trees move in step.
float TreePhase(float3 origin)
{
    return frac(sin(dot(origin.xz, float2(12.9898, 78.233))) * 43758.5453) * 6.2831;
}

// Wind of a vertex. heightRel = height in the tree (0 ground .. 1 top), sway = colour g (0 trunk .. 1 twig tip),
// branchPhase = colour b, flutter = colour a (leaf edges), normalWS for the flutter's direction.
// The trunk bends as a whole (slow, little, more the higher up), the branches swing on top with their own phase,
// the leaves flutter fast and small.
float3 TreeWind(float3 positionWS, float3 origin, float treeHeight, float heightRel, half sway, half branchPhase, half flutter, float3 normalWS)
{
    float strength = _FPVWind.w;
    if (strength <= 0.0) return 0;
    float2 dir = _FPVWind.xz;
    float t = _Time.y;
    float ph = TreePhase(origin);
    float gust = 0.6 + 0.4 * sin(t * 0.31 + ph * 0.5 + dot(origin.xz, dir) * 0.02) + _FPVWind.y * 0.5;
    // whole tree: leans with the wind and swings slowly (period depends on the tree's size)
    float f0 = 1.4 / sqrt(max(treeHeight, 3.0));
    float bend = heightRel * heightRel * treeHeight * 0.012 * strength * gust;
    float sw = sin(t * f0 * 6.2831 + ph) * 0.35 + 0.65;
    float3 off = float3(dir.x, 0, dir.y) * bend * sw;
    off.y -= bend * bend / max(treeHeight, 1.0) * 0.5;          // bending shortens, it does not stretch
    // branches: their own phase, across and along the wind
    float bp = branchPhase * 6.2831 + ph;
    float2 side = float2(-dir.y, dir.x);
    float b = sway * sway * strength * (0.25 + 0.35 * gust);
    off.xz += (dir * sin(t * 1.7 + bp) + side * 0.6 * sin(t * 2.3 + bp * 1.3)) * b;
    off.y += sin(t * 2.1 + bp * 0.7) * b * 0.4;
    // leaves: fast and small, along their normal
    off += normalWS * (sin(t * 9.0 + bp * 3.0 + positionWS.x * 2.1 + positionWS.z * 1.7) * flutter * 0.035 * (0.3 + strength));
    return off;
}

// Dithered blend between levels: _LodRange = (fade-in start, fade-in end, fade-out start, fade-out end) in metres of
// camera distance to the tree's root. The level before uses the same noise the other way round, so every pixel shows
// exactly one of the two.
float4 _LodRange;

float LodIn(float d) { return saturate((d - _LodRange.x) / max(_LodRange.y - _LodRange.x, 1e-3)); }
float LodOut(float d) { return 1.0 - saturate((d - _LodRange.z) / max(_LodRange.w - _LodRange.z, 1e-3)); }
bool LodCulled(float d) { return d < _LodRange.x || d > _LodRange.w; }

float LodNoise(float4 positionCS)
{
    // interleaved gradient noise, steady per pixel
    return frac(52.9829189 * frac(dot(positionCS.xy, float2(0.06711056, 0.00583715))));
}

void LodClip(float d, float4 positionCS)
{
    float n = LodNoise(positionCS);
    clip(LodIn(d) - (1.0 - n));
    clip(LodOut(d) - n - 1e-4);
}

// shadows switch hard in the middle of the band (a dithered shadow flickers)
void LodClipShadow(float d)
{
    clip(LodIn(d) - 0.5);
    clip(LodOut(d) - 0.5);
}

#endif
