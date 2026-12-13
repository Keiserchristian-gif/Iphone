// Facade surface input: URP's LitInput with window depth, plaster detail, reflecting glass and rooms behind it.
//
// The facade textures are mapped in metres (one repeat = 1 / _BaseMap_ST.xy metres, 8 m x 32 m), so URP's one-step
// parallax would shift four times more vertically than horizontally. This version marches the view ray into the
// wall in metres (parallax occlusion mapping) against a depth map: 0 = wall surface (sills, cornices), 1 = _Parallax
// metres deep (window glass). It fades out where a pixel covers more than a few centimetres of wall.
//
// Per material, in slots of URP's Lit material buffer that the facades do not use otherwise (so the SRP batcher
// still takes the shader):
//   _DetailAlbedoMap_ST   = (bay width, floor height, height where the upper floors start, room depth), metres
//   _DetailAlbedoMapScale = repeats of the plaster detail per metre
//   _DetailNormalMapScale = strength of the plaster detail normal
//   _ClearCoatMask        = rooms behind the glass (0 none, 1 flats and shops)
//   _ClearCoatSmoothness  = weathering (stains, rain streaks, splash dirt at the foot of the wall)
//   _SpecColor            = (window width, window height, sill above the floor line, 1 shop signs + 2 roller shutters), metres;
//                           width 0 = the windows keep what the texture shows (churches, rubble walls)
// _DetailAlbedoMap is the packed detail texture of tools/facadedetail (R grain, G roughness, B stains, A streaks).
// _EmissionMap is the atlas of shop sign lettering (tools/facadedetail/build_signs.py): 2 x 16 cells of 8 : 1.
//
// What the texture cannot vary from window to window is added here, per window from a hash: roller shutters let
// down part of the way, curtains and net curtains a hand behind the glass, and a sign in the band over a shop.
// The albedo's alpha (smoothness) tells the parts apart: glass 0.93, door leaf 0.68, sign band 0.5, frames 0.35,
// plaster 0.06. A shop is furnished after the name on its sign, and every house door gets its own colour.
#ifndef FPVSIM_FACADE_INPUT_INCLUDED
#define FPVSIM_FACADE_INPUT_INCLUDED

#define ApplyPerPixelDisplacement LitApplyPerPixelDisplacementUnused
#define InitializeStandardLitSurfaceData LitInitializeStandardLitSurfaceData
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
#undef ApplyPerPixelDisplacement
#undef InitializeStandardLitSurfaceData

static half g_FacadeDepth = 0;
static half g_FacadeFlat = 0;   // how far the depth map was lifted (see _FPVFacadeDetailMpp)
// global, set by FacadeDetail.cs: the wall's footprint of one pixel (m) up to which window surrounds, cornices and
// bands stand out of the wall as real geometry. Closer than that the painted relief is not raised by the parallax
// (the plaster is the wall surface, the openings go back from it), so it matches the geometry; 0 = no geometry.
float _FPVFacadeDetailMpp;
// depth of the plaster in the depth map (FacadeGen: (0.62 - 0.5) / 0.42)
#define FACADE_PLASTER_DEPTH 0.286
static half3 g_FacadeViewTS = half3(0, 0, 1);   // towards the camera; x along the wall, y up, z out of the wall

void ApplyPerPixelDisplacement(half3 viewDirTS, inout float2 uv)
{
#if defined(_PARALLAXMAP)
    float3 v = normalize(float3(viewDirTS));
    g_FacadeViewTS = v;
    float2 dx = ddx(uv), dy = ddy(uv);
    float2 metresPerUv = 1.0 / max(abs(_BaseMap_ST.xy), 1e-4);
    // wall covered by one pixel, in metres
    float mpp = max(length(dx * metresPerUv), length(dy * metresPerUv));
    float fade = saturate(2.0 - mpp / 0.04);
    float flatD = FACADE_PLASTER_DEPTH * saturate((_FPVFacadeDetailMpp - mpp) / max(0.25 * _FPVFacadeDetailMpp, 1e-4));
    g_FacadeFlat = flatD;
    if (fade <= 0.0)
    {
        g_FacadeDepth = max(SAMPLE_TEXTURE2D_GRAD(_ParallaxMap, sampler_ParallaxMap, uv, dx, dy).r - flatD, 0.0);
        return;
    }
    // uv change when the ray goes the full depth into the wall
    float2 duv = -v.xy / max(v.z, 0.25) * (_Parallax * fade) * _BaseMap_ST.xy;
    const int Steps = 12;
    float stepD = 1.0 / Steps;
    float d = 0.0;
    float h = max(SAMPLE_TEXTURE2D_GRAD(_ParallaxMap, sampler_ParallaxMap, uv, dx, dy).r - flatD, 0.0);
    float prevD = 0.0, prevH = h;
    [loop] for (int i = 0; i < Steps; i++)
    {
        if (d >= h) break;
        prevD = d; prevH = h;
        d += stepD;
        h = max(SAMPLE_TEXTURE2D_GRAD(_ParallaxMap, sampler_ParallaxMap, uv + duv * d, dx, dy).r - flatD, 0.0);
    }
    // where the ray crossed the depth map between the last two steps
    float before = prevH - prevD, after = h - d;
    float t = saturate(before / max(before - after, 1e-4));
    float hit = lerp(prevD, d, t);
    uv += duv * hit;
    g_FacadeDepth = hit;
#endif
}

half3 FacadeHash3(float2 p)
{
    float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return half3(frac((q.xxy + q.yzz) * q.zyx));
}

// What a shop shows, by the name on its sign (the order of tools/facadedetail/build_signs.py):
// 0 goods on a display table, 1 mannequins, 2 plants in pots, 3 tables and chairs, 4 a counter with a glass case
static const int kShopKind[32] = { 4, 3, 1, 0, 2, 0, 4, 3,   0, 0, 4, 4, 0, 0, 3, 0,   0, 3, 4, 0, 0, 0, 1, 0,   3, 0, 3, 4, 0, 2, 3, 0 };

// The colour of a thing in a shop: the muted colours of packaging, cloth and china (whites, creams, greys, browns,
// dark blues), about one in six with a stronger colour. With a free hue for every thing a display was a row of
// bright toy blocks.
half3 FacadeGoods(half3 h)
{
    half3 c = lerp(half3(0.76, 0.73, 0.68), half3(0.17, 0.18, 0.22), smoothstep(0.40, 0.60, h.x));
    c = lerp(c, half3(0.50, 0.37, 0.25), step(0.66, h.y) * 0.75);
    half3 accent = 0.40 + 0.22 * cos(6.2832 * (h.z * 7.0 + half3(0.0, 0.33, 0.67)));
    return lerp(c, accent, step(0.84, frac(h.z * 3.7 + h.x)) * 0.7);
}

// The things standing in a shop, cut by an upright plane behind the glass. p = point on that plane in metres (x along
// the wall, y above the shop floor). Returns 1 where something stands; col = its colour.
half FacadeDisplay(float2 p, int kind, float cx, float seed, out half3 col)
{
    col = half3(0.5, 0.5, 0.5);
    half cov = 0.0;
    if (p.y < 0.0) return 0.0;
    if (kind == 1)
    {
        // mannequins
        const float cw = 1.15;
        half3 h = FacadeHash3(float2(floor(p.x / cw), cx) + seed + 11.0);
        float fx = (frac(p.x / cw) - 0.5) * cw;
        float ax = abs(fx);
        half3 cloth = FacadeGoods(h.yzx);
        half3 trousers = lerp(half3(0.13, 0.14, 0.19), half3(0.46, 0.42, 0.36), h.x);
        half3 body = half3(0.80, 0.77, 0.73);
        if (p.y < 0.05) { cov = step(ax, 0.19); col = half3(0.30, 0.30, 0.31); }
        else if (p.y < 0.86) { cov = step(abs(ax - 0.085), 0.062); col = trousers; }
        else if (p.y < 1.44)
        {
            cov = step(ax, lerp(0.16, 0.215, saturate((p.y - 0.86) / 0.45)));
            col = cloth;
            if (abs(ax - 0.255) < 0.04) { cov = 1.0; col = p.y < 0.94 ? body : cloth; }   // arms, hands
        }
        else if (p.y < 1.52) { cov = step(ax, 0.045); col = body; }
        else { cov = step(length(float2(fx, (p.y - 1.63) * 0.82)), 0.095); col = body; }
        cov *= step(0.18, h.z);
        col *= 0.72 + 0.28 * sqrt(saturate(1.0 - ax * ax / 0.07));
    }
    else if (kind == 2)
    {
        // plants in pots, some on a stool
        const float cw = 0.5;
        half3 h = FacadeHash3(float2(floor(p.x / cw), cx) + seed + 11.0);
        float fx = (frac(p.x / cw) - 0.5) * cw;
        float potH = 0.22 + 0.5 * h.x * step(0.5, h.z);
        float r = 0.17 + 0.07 * h.y;
        float2 q = float2(fx, p.y - potH - r * 0.9);
        if (p.y < potH)
        {
            cov = step(abs(fx), 0.10 + 0.03 * p.y / potH);
            col = p.y > potH - 0.22 ? half3(0.56, 0.31, 0.20) : half3(0.30, 0.28, 0.26);
        }
        else if (dot(q, q) < r * r)
        {
            cov = 1.0;
            half3 lh = FacadeHash3(floor(p * 28.0) + seed);
            col = half3(0.13, 0.30, 0.11) * (0.7 + 0.6 * lh.x);
            if (lh.y > 0.78) col = 0.55 + 0.40 * cos(6.2832 * (h.z * 5.0 + half3(0.0, 0.33, 0.67)));   // blossoms
        }
    }
    else if (kind == 3)
    {
        // tables with a chair at each side
        const float cw = 1.6;
        float ax = abs(frac(p.x / cw) - 0.5) * cw;
        half3 wood = half3(0.34, 0.22, 0.13);
        if (p.y < 0.76)
        {
            bool tableTop = p.y > 0.71 && ax < 0.36;
            bool tableLeg = ax < 0.03;
            bool seat = abs(p.y - 0.46) < 0.025 && ax > 0.44 && ax < 0.72;
            bool chairLegs = p.y < 0.46 && (abs(ax - 0.46) < 0.018 || abs(ax - 0.70) < 0.018);
            cov = (tableTop || tableLeg || seat || chairLegs) ? 1.0 : 0.0;
            col = tableTop ? half3(0.80, 0.78, 0.74) : wood;
        }
        else if (p.y < 0.95)
        {
            bool chairBack = abs(ax - 0.71) < 0.02;
            bool cup = p.y < 0.86 && abs(ax - 0.12) < 0.04;
            cov = (chairBack || cup) ? 1.0 : 0.0;
            col = cup ? half3(0.86, 0.85, 0.81) : wood;
        }
    }
    else if (kind == 4)
    {
        // counter with a glass case of goods on it
        if (p.y < 1.25)
        {
            half3 h = FacadeHash3(float2(cx, 5.0) + seed + 11.0);
            cov = 1.0;
            col = h.x < 0.5 ? half3(0.72, 0.70, 0.66) : half3(0.36, 0.25, 0.16);
            if (p.y > 0.95)
            {
                half3 gh = FacadeHash3(float2(floor(p.x / 0.14), floor(p.y / 0.15)) + seed + 3.0);
                col = lerp(half3(0.62, 0.45, 0.24), half3(0.80, 0.68, 0.48), gh.x) * (frac(p.y / 0.15) < 0.2 ? 0.5 : 1.0);
            }
            else if (p.y > 0.90) col = half3(0.85, 0.84, 0.82);
        }
    }
    else
    {
        // a display table with goods of all sizes on it
        if (p.y < 0.62)
        {
            cov = 1.0;
            col = p.y > 0.58 ? half3(0.86, 0.85, 0.82) : half3(0.66, 0.64, 0.60);
        }
        else
        {
            const float cw = 0.27;
            half3 h = FacadeHash3(float2(floor(p.x / cw), cx) + seed + 11.0);
            float fx = abs(frac(p.x / cw) - 0.5) * cw;
            // boxes, and bottles and vases that draw in to a neck
            float hh = 0.10 + 0.42 * h.x * h.x, rel = (p.y - 0.62) / hh;
            float wdt = (0.05 + 0.06 * h.y) * (h.z > 0.55 ? lerp(1.0, 0.32, smoothstep(0.55, 0.78, rel)) : 1.0);
            cov = step(fx, wdt) * step(rel, 1.0) * step(0.15, h.z);
            col = FacadeGoods(h);
            col *= 0.70 + 0.30 * sqrt(saturate(1.0 - fx * fx / max(wdt * wdt, 1e-4)));
        }
    }
    return cov;
}

float _Night;     // global, set by Look: 0 day, 1 night
float _FPVNoRunoff;   // global, 1 switches the run-off streaks below the sills off (-noFacadeDetail, FacadeDetail.cs)

// Night: which windows are lit and with what light. Shops mostly, flats about four in ten; warm lamp light, now and
// then the blue flicker of a television. Returns the colour of the light (black = dark window).
half3 NightWindow(float cx, float fl, float seed, bool shop)
{
    half3 nh = FacadeHash3(float2(cx, fl) + seed + 211.0);
    half lit = step(nh.x, shop ? 0.92 : 0.44);
    half3 warm = lerp(half3(1.0, 0.58, 0.26), half3(1.0, 0.80, 0.50), nh.z);
    half3 tv = half3(0.46, 0.64, 1.0);
    half3 col = shop ? half3(1.0, 0.86, 0.62) : (nh.y < 0.13 ? tv : warm);
    return col * lit;
}

// The room behind a window ("interior mapping"): the view ray is followed from the glass into a box as wide as the
// bay and as high as the floor, and the wall, floor or ceiling it meets is shaded. m = point on the glass in metres
// along the wall and above its foot. Returns the light coming out of the window.
half3 FacadeRoom(float2 m, float seed)
{
    float bayW = max(_DetailAlbedoMap_ST.x, 0.5), floorH = max(_DetailAlbedoMap_ST.y, 1.0);
    float floor0 = _DetailAlbedoMap_ST.z, roomD = max(_DetailAlbedoMap_ST.w, 1.0);
    float cx = floor(m.x / bayW);
    float x0 = cx * bayW;
    bool shop = m.y < floor0;
    float fl = shop ? -1.0 : floor((m.y - floor0) / floorH);
    float y0 = shop ? 0.5 : floor0 + fl * floorH;
    float y1 = shop ? floor0 : y0 + floorH;
    half3 rh = FacadeHash3(float2(cx, fl) + seed);

    float3 d = -float3(g_FacadeViewTS);
    d.z = min(d.z, -0.08);
    float2 dd = float2(abs(d.x) < 1e-4 ? 1e-4 : d.x, abs(d.y) < 1e-4 ? 1e-4 : d.y);
    float2 lim = float2(d.x > 0.0 ? x0 + bayW : x0, d.y > 0.0 ? y1 : y0);
    float2 txy = max((lim - m) / dd, 0.0);
    float tz = roomD / -d.z;
    float t = min(tz, min(txy.x, txy.y));
    float3 hit = float3(m + d.xy * t, d.z * t);
    half depth = saturate(-hit.z / roomD);

    half3 wallCol = rh.x < 0.55 ? half3(0.80, 0.76, 0.68) : (rh.x < 0.8 ? half3(0.74, 0.70, 0.60) : half3(0.62, 0.68, 0.72));
    wallCol *= 0.75 + 0.4 * rh.y;
    half3 c;
    if (tz <= min(txy.x, txy.y))
    {
        // back wall with a door or cupboard and a picture
        c = wallCol * 0.9;
        float qx = hit.x - x0, qy = hit.y - y0;
        float px = (0.2 + 0.6 * rh.z) * bayW;
        float pic = frac(rh.z + 0.47) * bayW;
        if (abs(qx - px) < 0.45 && qy < 2.05) c *= half3(0.42, 0.35, 0.28);
        else if (abs(qx - pic) < 0.32 && abs(qy - 1.6) < 0.24) c = lerp(c, 0.25 + 0.5 * FacadeHash3(float2(cx, fl) + seed + 3.0), 0.8);
    }
    else if (txy.y < txy.x)
        c = d.y > 0.0 ? half3(0.86, 0.85, 0.82) : half3(0.36, 0.26, 0.17) * (0.8 + 0.5 * rh.y);   // ceiling, wooden floor
    else
        c = wallCol * 0.72;

    half3 light;
    if (shop)
    {
        // shop: lit by its lamps; shelves with goods on the back wall, lamps in the ceiling, and what it sells
        // standing behind the glass
        half3 sgn = FacadeHash3(float2(cx, 7.0) + seed + 91.0);
        int kind = kShopKind[(int)floor(sgn.x * 31.99)];
        light = half3(1.0, 0.93, 0.80) * lerp(0.24, 0.11, depth);
        float qy = hit.y - y0;
        if (tz <= min(txy.x, txy.y))
        {
            if (qy < 2.3)
            {
                float ry = frac(qy / 0.42);
                half3 sh = FacadeHash3(float2(floor(hit.x / 0.17), floor(qy / 0.42)) + seed + 17.0);
                half3 goods = lerp(half3(0.40, 0.38, 0.36), FacadeGoods(sh), 0.75);
                c = ry < 0.1 ? half3(0.22, 0.18, 0.14) : (ry < 0.45 + 0.4 * sh.x ? goods : wallCol * 0.7);
            }
        }
        else if (txy.y < txy.x && d.y > 0.0)
        {
            float2 lg = frac(float2(hit.x, hit.z) / 1.3) - 0.5;
            if (dot(lg, lg) < 0.012) { c = half3(1.0, 1.0, 1.0); light = half3(1.0, 0.95, 0.85) * 1.5; }
        }
        float tp = (kind == 4 ? 1.5 : (kind == 3 ? 0.9 : 0.45)) / -d.z;
        if (tp < t)
        {
            half3 ic;
            if (FacadeDisplay(float2(m.x + d.x * tp, m.y + d.y * tp - y0), kind, cx, seed, ic) > 0.5)
            {
                c = ic;
                light = half3(1.0, 0.94, 0.84) * (kind == 4 ? 0.22 : 0.30);
            }
        }
    }
    else
    {
        // flat: daylight through the window, fading into the room
        light = half3(0.95, 0.98, 1.0) * lerp(0.085, 0.015, depth) * (0.5 + rh.y);
    }
    if (_Night > 0.5)
    {
        // lit rooms: the lamp light on the walls, brightest near the glass and fading into the room
        half3 lamp = NightWindow(cx, fl, seed, shop);
        half amount = shop ? 1.55 : lerp(0.85, 1.65, rh.y);
        return c * lamp * amount * lerp(1.0, 0.45, depth);
    }
    half sun = max(_MainLightColor.r, max(_MainLightColor.g, _MainLightColor.b));
    return c * light * sun;
}

// Lettering and colours of a shop sign. m = point on the wall in metres, gy = height in the 0.35 m band.
void FacadeSign(float2 m, float2 mdx, float2 mdy, float gy, float bayW, float seed, half band, inout SurfaceData sd)
{
    float cx = floor(m.x / bayW);
    half3 sh = FacadeHash3(float2(cx, 7.0) + seed + 91.0);
    half3 sh2 = FacadeHash3(float2(cx, 13.0) + seed + 47.0);
    // the wall texture runs right to left as seen from the street, so the lettering is laid the other way round
    float bx = (0.5 - frac(m.x / bayW)) * bayW;
    const float th = 0.24;                               // height of a lettering cell in metres; it is 8 times as wide
    float2 st = float2(bx / (th * 8.0) + 0.5, (gy - 0.175) / th + 0.5);
    float idx = floor(sh.x * 31.99);
    float2 scale = float2(0.5 / (th * 8.0), 0.0625 / th);
    float2 auv = (float2(fmod(idx, 2.0), floor(idx * 0.5)) + saturate(st)) * float2(0.5, 0.0625);
    half text = SAMPLE_TEXTURE2D_GRAD(_EmissionMap, sampler_EmissionMap, auv, mdx * scale, mdy * scale).r;
    text *= step(abs(st.x - 0.5), 0.5) * step(abs(st.y - 0.5), 0.5);
    // a third of the shops have no board: the band stays plaster
    if (sh2.z < 0.3)
    {
        sd.smoothness = lerp(sd.smoothness, 0.08, band);
        return;
    }
    half3 dark = sh2.x < 0.25 ? half3(0.05, 0.12, 0.08) : (sh2.x < 0.5 ? half3(0.06, 0.08, 0.16)
               : (sh2.x < 0.7 ? half3(0.22, 0.04, 0.05) : (sh2.x < 0.85 ? half3(0.04, 0.04, 0.045) : half3(0.20, 0.13, 0.07))));
    half3 light = sh2.y < 0.6 ? half3(0.86, 0.83, 0.74) : (sh2.y < 0.85 ? half3(0.80, 0.63, 0.25) : half3(0.90, 0.90, 0.88));
    bool lightBoard = sh.y < 0.3;                        // light board with dark letters, else the other way round
    half3 col = lerp(lightBoard ? light : dark, lightBoard ? dark : light, text);
    // a thin border line around the board
    half border = abs(gy - 0.175) > 0.155 ? 1.0 : 0.0;
    col = lerp(col, lightBoard ? dark : light, border * 0.6);
    sd.albedo = lerp(sd.albedo, col, band);
    sd.smoothness = lerp(sd.smoothness, 0.45, band);
    if (_Night > 0.5)
    {
        // lit board; one in four is neon: bright cyan or pink lettering
        bool neon = sh.z > 0.74;
        half3 neonCol = sh2.x < 0.5 ? half3(0.12, 0.85, 1.0) : half3(1.0, 0.16, 0.55);
        half3 glow = neon ? lerp(col * 0.35, neonCol * 3.2, text) : col * (lightBoard ? 0.85 : 0.35 + 1.1 * text);
        sd.emission += glow * band * 1.25;
    }
}

void FacadeSurface(float2 uv, inout SurfaceData sd)
{
    float2 m = uv / max(abs(_BaseMap_ST.xy), 1e-4);      // metres along the wall, metres above its foot
    float2 mdx = ddx(m), mdy = ddy(m);
    half rawSmooth = sd.smoothness;
    half glass = smoothstep(0.80, 0.90, sd.smoothness);
    half wall = 1.0 - smoothstep(0.10, 0.28, sd.smoothness);
    float bayW = max(_DetailAlbedoMap_ST.x, 0.5), floorH = max(_DetailAlbedoMap_ST.y, 1.0);
    float floor0 = _DetailAlbedoMap_ST.z;
    float seed = dot(_BaseColor.rgb, float3(41.3, 17.9, 29.1));

    // plaster and stone: grain of a scanned plaster, large stains, rain streaks, splash dirt at the foot of the wall
    float2 duv = m * _DetailAlbedoMapScale;
    half4 fine = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, duv);
    half stain = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, m * 0.083 + 0.31).b;
    half streak = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, float2(m.x * 0.19, m.y * 0.085)).a;
    half3 dn = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, duv), _DetailNormalMapScale * wall);
    sd.normalTS = normalize(half3(sd.normalTS.xy + dn.xy, sd.normalTS.z));
    half w = _ClearCoatSmoothness * wall;
    half tone = 1.0 + (fine.r - 0.5) * 0.45 * wall;
    tone *= 1.0 + (stain - 0.5) * 0.26 * w;
    tone *= 1.0 - saturate(streak * 1.6 - 0.6) * stain * 0.30 * w;
    half splash = exp(-max(m.y, 0.0) / 0.5) * (0.5 + stain);
    half3 dirt = lerp(half3(1.0, 1.0, 1.0), half3(0.60, 0.56, 0.50), saturate(splash * 0.75 * w));

    // run-off below the sills of the upper windows (Agent haeuser): rain gathers on the sill and runs down the plaster
    // in grey streaks, most at the sill's ends; every window its own length and strength
    {
        float rel = m.y - floor0 - _SpecColor.z;            // metres above the sill of the first upper floor
        float flA = floor(rel / floorH) + 1.0;              // the floor whose sill is next above this point
        float dy = flA * floorH - rel;                      // metres below that sill
        float topRow = floor((30.5 - (floor0 - 0.35)) / floorH);
        float qx = (frac(m.x / bayW) - 0.5) * bayW;
        float hwR = max(_SpecColor.x, 0.1) * 0.5 + 0.08;
        half3 rh = FacadeHash3(float2(floor(m.x / bayW), flA) + seed + 307.0);
        half sk = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, float2(m.x * 0.45, m.y * 0.04 + rh.y * 7.0)).a;
        float len = 0.45 + 1.4 * rh.x;
        float across = 1.0 - smoothstep(hwR - 0.05, hwR + 0.07, abs(qx));
        float ends = 0.5 + 0.5 * smoothstep(hwR - 0.40, hwR - 0.06, abs(qx));
        float fade = saturate(1.0 - dy / len); fade *= fade;
        float onWall = (_SpecColor.x > 0.01 && flA >= 0.0 && flA <= topRow && dy > 0.02) ? 1.0 : 0.0;
        half runoff = onWall * across * ends * fade * (0.35 + 0.65 * saturate(sk * 1.6 - 0.3)) * (0.35 + 0.65 * rh.z);
        tone *= 1.0 - runoff * 0.40 * w * (1.0 - _FPVNoRunoff);
    }
    sd.albedo *= tone * dirt;
    sd.smoothness *= lerp(1.0, 0.6 + 0.8 * fine.g, wall);

    // house door: every house paints its own
    float bays = max(1.0, round(8.0 / bayW));
    bool doorBay = abs(floor(frac(m.x / 8.0) * bays + 0.001) - floor(bays * 0.5)) < 0.5;
    if (doorBay && _SpecColor.x > 0.01 && m.y < 2.8)
    {
        half door = smoothstep(0.60, 0.65, rawSmooth) * (1.0 - smoothstep(0.72, 0.77, rawSmooth));
        half3 dh = FacadeHash3(float2(floor(m.x / bayW), 3.0) + seed + 131.0);
        half3 paint = dh.x < 0.22 ? half3(0.13, 0.22, 0.15) : (dh.x < 0.40 ? half3(0.12, 0.16, 0.27)
                    : (dh.x < 0.54 ? half3(0.33, 0.09, 0.08) : (dh.x < 0.74 ? half3(0.40, 0.25, 0.13)
                    : (dh.x < 0.88 ? half3(0.74, 0.73, 0.70) : half3(0.17, 0.17, 0.18)))));
        half3 leaf = sd.albedo / max(_BaseColor.rgb, 0.05);   // the neutral leaf of the texture, without the house's colour
        sd.albedo = lerp(sd.albedo, leaf * paint * 1.25, door);
        sd.smoothness = lerp(sd.smoothness, 0.40, door);
    }

    // shop sign in the band above a shop window
    half band = smoothstep(0.42, 0.47, rawSmooth) * (1.0 - smoothstep(0.53, 0.58, rawSmooth));
    float gy = m.y - (floor0 - 0.95);
    bool signs = fmod(_SpecColor.w, 2.0) > 0.5, rollers = _SpecColor.w > 1.5;
    if (signs && band > 0.01 && gy > 0.0 && gy < 0.35) FacadeSign(m, mdx, mdy, gy, bayW, seed, band, sd);

    // windows of the upper floors: what hangs in and in front of each one
    half fabric = 0.0;
    half3 fabricCol = half3(0.8, 0.8, 0.8);
    half3 fabricGlow = 0;
    if (_SpecColor.x > 0.01 && m.y > floor0)
    {
        float cx = floor(m.x / bayW), fl = floor((m.y - floor0) / floorH);
        half3 wh = FacadeHash3(float2(cx, fl) + seed + 23.0);
        half3 wh2 = FacadeHash3(float2(cx, fl) + seed + 61.0);
        float2 wsize = max(_SpecColor.xy, 0.1);
        // from the bottom centre of the window opening
        float2 q = float2((frac(m.x / bayW) - 0.5) * bayW, m.y - floor0 - fl * floorH - _SpecColor.z);
        float2 uw = float2(q.x / wsize.x + 0.5, q.y / wsize.y);
        bool inWin = uw.x > 0.0 && uw.x < 1.0 && uw.y > 0.0 && uw.y < 1.0;

        // roller shutter in front of the glass: down part of the way on one window in four, closed on a few
        half down = wh.x < 0.06 ? 1.0 : (wh.x < 0.27 ? 0.12 + 0.5 * wh.y : 0.0);
        if (rollers && inWin && rawSmooth > 0.3 && uw.y > 1.0 - down)
        {
            float sl = frac(q.y / 0.055);
            half3 tint = frac(seed * 7.31) < 0.65 ? half3(0.80, 0.79, 0.76) : half3(0.66, 0.60, 0.50);
            half lowest = smoothstep(0.0, 0.04, uw.y - (1.0 - down)) * 0.25 + 0.75;   // the end bar is darker
            sd.albedo = tint * (0.80 + 0.20 * smoothstep(0.0, 0.3, sl)) * lowest;
            sd.smoothness = 0.25;
            sd.normalTS = normalize(half3(sd.normalTS.x, sd.normalTS.y + (sl - 0.5) * 0.5, sd.normalTS.z));
            glass = 0.0;
        }
        else if (glass > 0.01)
        {
            // curtains hang a hand behind the glass, so they shift against the frame as the camera moves
            float3 d = -float3(g_FacadeViewTS);
            d.z = min(d.z, -0.2);
            float2 qc = q + d.xy * (0.12 / -d.z);
            float2 uc = float2(qc.x / wsize.x + 0.5, qc.y / wsize.y);
            half folds = 0.78 + 0.22 * sin(qc.x * (50.0 + 35.0 * wh2.z) + wh2.x * 6.28);
            fabricCol = wh2.y < 0.55 ? half3(0.84, 0.82, 0.76) : (wh2.y < 0.8 ? half3(0.74, 0.66, 0.54)
                      : 0.46 + 0.10 * cos(6.2832 * (wh.y + half3(0.0, 0.33, 0.67))));   // muted colours
            if (wh.z < 0.42)
            {
                // a curtain at each side, some with a pelmet across the top
                float cw = 0.12 + 0.20 * wh2.x;
                fabric = smoothstep(0.5 - cw - 0.01, 0.5 - cw + 0.01, abs(uc.x - 0.5));
                if (wh2.z < 0.4) fabric = max(fabric, step(0.88, uc.y));
            }
            else if (wh.z < 0.66)
            {
                // net curtain over the whole window, or over its lower half
                fabric = (wh2.x < 0.35 ? step(uc.y, 0.5) : 1.0) * 0.62;
                fabricCol = half3(0.86, 0.86, 0.84);
            }
            fabricCol *= folds * 0.7;                    // behind the glass, in the shade of the room
            if (_Night > 0.5) fabricGlow = NightWindow(cx, fl, seed, false);
        }
    }

    if (glass > 0.01)
    {
        // light curtains are painted into the texture; everything else behind the glass is the room
        half curtain = smoothstep(0.24, 0.36, dot(sd.albedo, half3(0.3, 0.6, 0.1)));
        half open = glass * (1.0 - curtain) * (1.0 - fabric) * saturate(_ClearCoatMask);
        // panes are never quite parallel: each one mirrors a slightly different piece of sky
        half3 ph = FacadeHash3(float2(floor(m.x / bayW * 2.0), floor(m.y / floorH * 2.0)) + seed + 5.0);
        sd.normalTS = normalize(half3(sd.normalTS.xy + (ph.xy - 0.5) * 0.07 * glass, sd.normalTS.z));
        if (open > 0.01) sd.emission += FacadeRoom(m, seed) * open;
        // double glazing mirrors about 15 % head-on
        sd.albedo = lerp(sd.albedo, half3(0.16, 0.17, 0.18), open);
        sd.albedo = lerp(sd.albedo, fabricCol, fabric * glass);
        sd.emission += fabricGlow * fabricCol * (fabric * glass * 1.7);     // a lit curtain glows
        sd.metallic = glass * lerp(0.25, 0.9, (1.0 - curtain) * (1.0 - fabric));
        sd.smoothness = lerp(sd.smoothness, 0.95, glass);
        // a mirror image going down or level shows the street and the houses opposite, not the sky
        half up = -g_FacadeViewTS.y + saturate((m.y - 5.0) / 25.0) * 0.25;
        sd.occlusion *= lerp(1.0, lerp(0.3, 1.0, smoothstep(-0.15, 0.2, up)), glass);
    }
}

inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData outSurfaceData)
{
    LitInitializeStandardLitSurfaceData(uv, outSurfaceData);
#if defined(_PARALLAXMAP)
    // deep in a window reveal less light reaches
    half ao = 1.0 - 0.5 * saturate((g_FacadeDepth + g_FacadeFlat - 0.3) / 0.7);
    outSurfaceData.occlusion *= ao;
    outSurfaceData.albedo *= lerp(1.0, ao, 0.6);
    FacadeSurface(uv, outSurfaceData);
#endif
}

#endif
