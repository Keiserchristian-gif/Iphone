using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Procedural old-town facades for the LoD2 walls. A wall's UV is (metres along the wall, metres above the
    /// building's lowest point), so one texture covers 8 m of width and 32 m of height: shop or door bays on the ground
    /// floor, a cornice, then the upper floors. U repeats, V is clamped (above 32 m the wall is plain plaster).
    /// Each style gets an albedo (alpha = smoothness: glass shines, plaster is matt) and a normal map from a height map,
    /// so windows sit in the wall, sills and cornices stand out. The plaster is near white and is tinted per building
    /// by the material colour.
    /// </summary>
    public static class FacadeGen
    {
        public const float WidthM = 8f, HeightM = 32f;
        const int W = 1024, H = 4096;
        const float Ppm = W / WidthM;   // 128 px per metre

        public sealed class Style
        {
            public string name;
            public int bays;               // per 8 m
            public float groundH, floorH;  // m
            public float winW, winH;       // m
            public bool shutters, lintel, floorBands, arches;
            public bool stoneTrim;         // window surrounds in grey stone instead of plaster (palace)
            public float flowers;          // share of the windows with a flower box (0 = none)
            public int kind;               // 0 house, 1 church (ashlar, tall arched windows), 2 rubble stone
            public Color shutterColor;
            public int seed;
        }

        public static readonly Style[] Styles =
        {
            // classic old-town house: narrow bays, green shutters
            new Style { name = "Altstadt", bays = 3, groundH = 4.0f, floorH = 3.2f, winW = 1.05f, winH = 1.55f,
                        shutters = true, shutterColor = new Color(0.32f, 0.42f, 0.30f), flowers = 0.3f, seed = 1 },
            // Gründerzeit: tall floors, ornamented lintels, floor bands
            new Style { name = "Gruenderzeit", bays = 3, groundH = 4.4f, floorH = 3.7f, winW = 1.15f, winH = 2.0f,
                        lintel = true, floorBands = true, flowers = 0.12f, seed = 2 },
            // post-war: wide windows, low floors, no ornament
            new Style { name = "Nachkrieg", bays = 2, groundH = 3.6f, floorH = 3.0f, winW = 2.2f, winH = 1.45f, seed = 3 },
            // baroque-ish: arched ground floor, grey shutters, bands
            new Style { name = "Barock", bays = 4, groundH = 4.2f, floorH = 3.4f, winW = 0.95f, winH = 1.7f,
                        shutters = true, shutterColor = new Color(0.55f, 0.56f, 0.55f), floorBands = true, arches = true, flowers = 0.22f, seed = 4 },
            // churches (Liebfrauen, St. Kastor, St. Florin, ...): ashlar with tall round-arched windows
            new Style { name = "Kirche", bays = 2, groundH = 3.0f, floorH = 9.0f, winW = 1.5f, winH = 6.0f, kind = 1, seed = 5 },
            // the Electoral Palace: tall floors, grey stone surrounds, rusticated ground floor
            new Style { name = "Schloss", bays = 3, groundH = 4.6f, floorH = 4.4f, winW = 1.3f, winH = 2.6f,
                        lintel = true, floorBands = true, stoneTrim = true, seed = 6 },
            // Alte Burg, Deutschherrenhaus, towers and the fortress: rubble masonry with small sandstone-framed windows
            new Style { name = "Bruchstein", bays = 2, groundH = 3.5f, floorH = 3.6f, winW = 0.8f, winH = 1.2f, kind = 2, seed = 7 },
            // large flat-roofed blocks of the 1950s-70s: wide window bands with narrow piers and spandrel bands
            new Style { name = "Moderne", bays = 2, groundH = 4.2f, floorH = 3.1f, winW = 3.4f, winH = 1.35f, floorBands = true, seed = 8 },
        };

        /// <summary>Smoothness that marks the sign band above a shop window in the albedo's alpha (FacadeInput.hlsl).</summary>
        public const float SignSmoothness = 0.5f;

        /// <summary>Smoothness that marks the leaf of a house door in the albedo's alpha: the shader paints every door its own colour.</summary>
        public const float DoorSmoothness = 0.68f;

        /// <summary>Window depth behind the wall surface, metres (FPVSim/Facade shader, _Parallax).</summary>
        public const float WindowDepth = 0.24f;

        public static Style Find(string name)
        {
            foreach (var st in Styles) if (st.name == name) return st;
            return Styles[0];
        }

        /// <summary>
        /// The random layout of a style's texture: per window (index floor * bays + bay) how dark the glass is and the
        /// number that decides on a flower box; per ground floor bay 0 shop window, 1 door, 2 plain window. Shared with
        /// FacadeDetailImport, so the geometry finds the painted openings.
        /// </summary>
        public static void Layout(Style s, out float[] winTone, out float[] winCurtain, out int[] shopKind)
        {
            var rnd = new System.Random(s.seed * 7919);
            // per window variation: how dark the glass is, and (from the second number) whether a flower box stands on
            // the sill. Curtains and roller shutters are added per window by the shader (FacadeInput.hlsl).
            int floors = Mathf.CeilToInt((HeightM - s.groundH) / s.floorH) + 1;
            winTone = new float[s.bays * floors];
            winCurtain = new float[s.bays * floors];
            for (int i = 0; i < winTone.Length; i++)
            {
                winTone[i] = 0.75f + 0.5f * (float)rnd.NextDouble();
                winCurtain[i] = rnd.NextDouble() < 0.45 ? 0.25f + 0.35f * (float)rnd.NextDouble() : 0f;
            }
            shopKind = new int[s.bays];   // 0 shop window, 1 door, 2 plain window
            for (int b = 0; b < s.bays; b++) shopKind[b] = b == s.bays / 2 ? 1 : (rnd.NextDouble() < 0.7 ? 0 : 2);
        }

        /// <summary>The highest floor (0 = first upper floor) that still has windows in the 32 m texture.</summary>
        public static int TopFloorRow(Style s) => Mathf.FloorToInt((HeightM - 1.5f - s.groundH) / s.floorH);

        /// <summary>True if the window has a flower box painted on its sill (see the painter).</summary>
        public static bool HasFlowers(Style s, float[] winCurtain, int wi) =>
            s.flowers > 0f && (winCurtain[wi] - 0.25f) / 0.35f > 1f - s.flowers / 0.45f;

        /// <summary>Albedo and normal map of a style, created once in the folder and loaded afterwards.</summary>
        public static void Textures(Style s, string folder, out Texture2D albedo, out Texture2D normal, out Texture2D depth)
        {
            string ap = $"{folder}/Fassade5_{s.name}.png", np = $"{folder}/Fassade5_{s.name}_N.png", dp = $"{folder}/Fassade5_{s.name}_D.png";
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
            depth = AssetDatabase.LoadAssetAtPath<Texture2D>(dp);
            if (albedo != null && normal != null && depth != null) return;

            var col = new Color32[W * H];
            var height = new float[W * H];
            float bayW = WidthM / s.bays;
            Layout(s, out var winTone, out var winCurtain, out var shopKind);
            int topFloorRow = TopFloorRow(s);

            if (s.kind == 1) PaintChurch(s, col, height);
            else if (s.kind == 2) PaintRubble(s, col, height);
            else
            for (int y = 0; y < H; y++)
            {
                float my = (y + 0.5f) / Ppm;
                for (int x = 0; x < W; x++)
                {
                    float mx = (x + 0.5f) / Ppm;
                    // plaster: large soft stains + fine grain
                    float stain = Fbm(mx * 0.5f, my * 0.5f, s.seed, 4) * 0.07f;
                    float grain = (Hash(x % W, y, s.seed) - 0.5f) * 0.05f;
                    float p = 0.93f + stain + grain;
                    Color c = new Color(p, p, p);
                    float smooth = 0.06f, hgt = 0.5f + grain * 0.12f;   // the fine grain comes from the plaster scan

                    int bay = Mathf.Min(s.bays - 1, (int)(mx / bayW));
                    float bx = mx - bay * bayW - bayW * 0.5f;   // -bayW/2 .. bayW/2, 0 = bay centre

                    if (shopKind[bay] == 1 && PaintDoor(s, bx, mx, my, p, ref c, ref smooth, ref hgt))
                    {
                        // house door with its step and surround
                    }
                    else if (my < 0.55f)
                    {
                        // stone plinth
                        float g = 0.55f + Fbm(mx * 2f, my * 2f, s.seed + 9, 16) * 0.08f + grain;
                        c = new Color(g, g * 0.98f, g * 0.95f); smooth = 0.15f; hgt = 0.6f;
                        if (Mathf.Abs(my - 0.55f) < 0.03f) hgt = 0.7f;
                    }
                    else if (my < s.groundH)
                    {
                        // ground floor: shop window, door or plain window per bay
                        int kind = shopKind[bay];
                        float halfW = kind == 0 ? bayW * 0.38f : kind == 1 ? 0.6f : s.winW * 0.5f;
                        float top = kind == 0 ? s.groundH - 0.75f : kind == 1 ? 2.55f : s.groundH - 1.1f;
                        float bottom = kind == 0 ? 0.65f : kind == 1 ? 0.55f : 1.3f;
                        if (s.arches && kind != 2 && Mathf.Abs(bx) < halfW)
                            top += Mathf.Sqrt(Mathf.Max(0f, halfW * halfW - bx * bx)) * 0.6f;   // round arch
                        // (the door of a door bay is painted by PaintDoor; the rest of that bay is plain wall)
                        bool inOpening = kind != 1 && Mathf.Abs(bx) < halfW && my > bottom && my < top;
                        bool inFrame = kind != 1 && Mathf.Abs(bx) < halfW + 0.08f && my > bottom - 0.06f && my < top + 0.08f;
                        if (inOpening)
                        {
                            {
                                float gl = 0.10f + 0.10f * (my - bottom) / (top - bottom);
                                // shop interior: dim warm shapes
                                float inside = kind == 0 && my < bottom + 1.6f ? Fbm(mx * 2f, my * 2f, s.seed + bay, 16) * 0.12f : 0f;
                                c = new Color(gl + inside, gl * 1.02f + inside * 0.8f, gl * 1.1f + inside * 0.5f);
                                smooth = 0.93f; hgt = 0.25f;
                                // mullions of the shop window
                                if (kind == 0 && Mathf.Abs(((bx + halfW) % (halfW * 2f / 3f))) < 0.03f) { c = new Color(0.25f, 0.25f, 0.26f); smooth = 0.4f; hgt = 0.35f; }
                            }
                        }
                        else if (inFrame) { c = new Color(0.82f, 0.81f, 0.78f) * p; smooth = 0.25f; hgt = 0.62f; }
                        // shop sign band above shop windows
                        if (kind == 0 && !inFrame && Mathf.Abs(bx) < halfW && my > top + 0.15f && my < top + 0.5f)
                        {
                            c = new Color(0.86f, 0.84f, 0.8f) * p; hgt = 0.56f;
                            if (!s.arches) smooth = SignSmoothness;   // the shader finds the band by this value and letters it
                        }
                        // rusticated ground floor joints
                        if (!inFrame && s.floorBands && ((my - 0.55f) % 0.45f) < 0.03f) hgt = 0.42f;
                    }
                    else if (my < s.groundH + 0.35f)
                    {
                        // cornice above the ground floor
                        float t = (my - s.groundH) / 0.35f;
                        float g = 0.97f - 0.08f * t;
                        c = new Color(g, g, g * 0.98f) * (0.97f + stain); hgt = 0.75f - 0.15f * t; smooth = 0.1f;
                        if (t < 0.12f) c *= 0.8f;   // shadow line under the cornice
                    }
                    else
                    {
                        float fy = my - s.groundH - 0.35f;
                        int floor = (int)(fy / s.floorH);
                        float ly = fy - floor * s.floorH;           // height within the floor
                        float sillY = 0.85f, topY = sillY + s.winH;
                        int wi = Mathf.Min(winTone.Length - 1, floor * s.bays + bay);
                        bool aboveTop = floor > topFloorRow;
                        float halfW = s.winW * 0.5f;
                        const float Fr = 0.07f;   // frame width
                        bool inWin = !aboveTop && Mathf.Abs(bx) < halfW && ly > sillY && ly < topY;
                        if (inWin)
                        {
                            bool frame = Mathf.Abs(bx) > halfW - Fr || ly < sillY + Fr || ly > topY - Fr ||
                                         Mathf.Abs(bx) < Fr * 0.5f || Mathf.Abs(ly - (sillY + s.winH * 0.68f)) < Fr * 0.5f;
                            if (frame) { c = new Color(0.95f, 0.95f, 0.93f); smooth = 0.35f; hgt = 0.38f; }
                            else
                            {
                                float t = (ly - sillY) / s.winH;
                                float gl = (0.07f + 0.13f * t) * winTone[wi];
                                c = new Color(gl * 0.92f, gl, gl * 1.12f);
                                smooth = 0.94f; hgt = 0.2f;
                            }
                        }
                        else if (!aboveTop)
                        {
                            // window sill
                            if (Mathf.Abs(bx) < halfW + 0.1f && ly > sillY - 0.12f && ly <= sillY)
                            { c = new Color(0.8f, 0.79f, 0.76f); smooth = 0.2f; hgt = 0.78f; }
                            // soft weathering below the sill
                            else if (ly < sillY - 0.12f && ly > sillY - 0.9f && Mathf.Abs(bx) < halfW)
                                c *= 1f - 0.035f * (1f - (sillY - 0.12f - ly) / 0.78f);
                            // window surround (plaster band)
                            else if (Mathf.Abs(bx) < halfW + 0.16f && ly > sillY && ly < topY + 0.16f)
                            { c = s.stoneTrim ? new Color(0.80f, 0.79f, 0.76f) * (0.97f + grain) : c * 1.03f; hgt = 0.56f; }
                            // lintel with keystone
                            if (s.lintel && Mathf.Abs(bx) < halfW + 0.22f && ly > topY + 0.16f && ly < topY + 0.42f)
                            {
                                c = new Color(0.9f, 0.89f, 0.86f) * p; hgt = 0.7f;
                                if (Mathf.Abs(bx) < 0.12f) hgt = 0.8f;
                            }
                            // shutters
                            if (s.shutters && ly > sillY && ly < topY)
                            {
                                float sx = Mathf.Abs(bx) - halfW - 0.04f;
                                if (sx > 0f && sx < halfW * 0.92f)
                                {
                                    bool slat = ((ly - sillY) % 0.09f) < 0.025f;
                                    bool edge = sx < 0.04f || sx > halfW * 0.92f - 0.04f;
                                    c = s.shutterColor * (slat ? 0.75f : 1f) * (edge ? 0.9f : 1f) * (0.95f + grain);
                                    smooth = 0.3f; hgt = slat ? 0.6f : 0.66f;
                                }
                            }
                        }
                        // floor band
                        if (s.floorBands && ly < 0.18f && !inWin) { c = new Color(0.9f, 0.89f, 0.86f) * p; hgt = 0.66f; smooth = 0.1f; }
                        // flower box on the sill: a trough with geraniums hanging over its edge
                        if (!aboveTop && s.flowers > 0f && (winCurtain[wi] - 0.25f) / 0.35f > 1f - s.flowers / 0.45f &&
                            Mathf.Abs(bx) < halfW + 0.06f && ly > sillY - 0.16f)
                        {
                            float n1 = Fbm(mx * 9f, my * 9f, s.seed + 21 + wi, 72) + 0.5f;   // 0..1, leaves
                            float leafTop = sillY + 0.22f + 0.16f * Fbm(mx * 5f, 0.3f, s.seed + 33 + wi, 40);
                            float leafBottom = sillY - 0.10f - 0.10f * Fbm(mx * 7f, 0.7f, s.seed + 37 + wi, 56);
                            bool trough = Mathf.Abs(bx) < halfW + 0.02f && ly > sillY - 0.01f && ly < sillY + 0.15f;
                            if (ly > leafBottom && ly < leafTop)
                            {
                                float g = 0.16f + 0.22f * n1;
                                c = new Color(g * 0.55f, g, g * 0.32f);
                                // blossoms: one colour per window
                                int fx = (int)(mx / 0.035f), fyc = (int)(my / 0.035f);
                                if (Hash(fx, fyc, s.seed + 51) < 0.30f)
                                {
                                    float k = Hash(wi, 5, s.seed + 53);
                                    c = k < 0.5f ? new Color(0.72f, 0.06f, 0.08f) : k < 0.75f ? new Color(0.82f, 0.30f, 0.46f)
                                      : k < 0.9f ? new Color(0.90f, 0.88f, 0.84f) : new Color(0.52f, 0.22f, 0.62f);
                                    c *= 0.85f + 0.3f * Hash(fx, fyc, s.seed + 57);
                                }
                                smooth = 0.12f; hgt = 0.92f - 0.1f * n1;
                            }
                            else if (trough) { c = new Color(0.42f, 0.24f, 0.17f) * (0.9f + grain * 2f); smooth = 0.15f; hgt = 0.88f; }
                        }
                    }
                    int i = y * W + x;
                    col[i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(smooth));
                    height[i] = hgt;
                }
            }

            var a = new Texture2D(W, H, TextureFormat.RGBA32, false);
            a.SetPixels32(col); a.Apply();
            File.WriteAllBytes(ap, a.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(a);

            // normal map from the height map (tangent space, x along the wall, y up)
            var nc = new Color32[W * H];
            const float Strength = 6f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float hl = height[y * W + (x + W - 1) % W], hr = height[y * W + (x + 1) % W];
                    float hd = height[Mathf.Max(0, y - 1) * W + x], hu = height[Mathf.Min(H - 1, y + 1) * W + x];
                    var nrm = new Vector3((hl - hr) * Strength, (hd - hu) * Strength, 1f).normalized;
                    nc[y * W + x] = new Color32((byte)((nrm.x * 0.5f + 0.5f) * 255f), (byte)((nrm.y * 0.5f + 0.5f) * 255f),
                        (byte)((nrm.z * 0.5f + 0.5f) * 255f), 255);
                }
            var nt = new Texture2D(W, H, TextureFormat.RGBA32, false);
            nt.SetPixels32(nc); nt.Apply();
            File.WriteAllBytes(np, nt.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(nt);

            // depth map for the window depth (FPVSim/Facade): 0 = wall surface (sills, cornices, shutters), 1 = glass
            var dc = new Color32[W * H];
            for (int i = 0; i < W * H; i++)
            {
                byte dv = (byte)(Mathf.Clamp01((0.62f - height[i]) / 0.42f) * 255f);
                dc[i] = new Color32(dv, dv, dv, 255);
            }
            var dt = new Texture2D(W, H, TextureFormat.RGBA32, false);
            dt.SetPixels32(dc); dt.Apply();
            File.WriteAllBytes(dp, dt.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(dt);

            AssetDatabase.ImportAsset(ap);
            AssetDatabase.ImportAsset(np);
            AssetDatabase.ImportAsset(dp);
            Configure(ap, false, size: 4096);
            Configure(np, true, size: 4096);
            Configure(dp, false, linear: true);
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
            depth = AssetDatabase.LoadAssetAtPath<Texture2D>(dp);
        }

        /// <summary>
        /// The house door of a door bay: stone step and surround, a leaf with recessed panels (glass panes on post-war
        /// houses), a fanlight above it, handle and letter slot in brass. The leaf is painted in light neutral tones and
        /// marked by DoorSmoothness; the shader gives every house its own door colour. bx = metres from the bay centre.
        /// Returns false outside the door.
        /// </summary>
        static bool PaintDoor(Style s, float bx, float mx, float my, float p, ref Color c, ref float smooth, ref float hgt)
        {
            const float half = 0.55f, foot = 0.10f, leafTop = 2.12f, sur = 0.10f;
            float ax = Mathf.Abs(bx);
            if (my < foot)
            {
                // door step
                if (ax > half + sur + 0.08f) return false;
                float g = 0.66f + Fbm(mx * 3f, my * 3f, s.seed + 5, 24) * 0.06f;
                c = new Color(g, g * 0.98f, g * 0.95f); smooth = 0.18f; hgt = 0.74f;
                return true;
            }
            float top = 2.62f, outerTop = top + sur;
            if (s.arches)
            {
                top = 2.25f + Mathf.Sqrt(Mathf.Max(0f, half * half - bx * bx)) * 0.7f;
                outerTop = 2.25f + Mathf.Sqrt(Mathf.Max(0f, (half + sur) * (half + sur) - bx * bx)) * 0.7f + 0.06f;
            }
            if (ax > half + sur || my > outerTop) return false;
            if (ax >= half || my >= top)
            {
                // stone surround
                c = new Color(0.80f, 0.78f, 0.74f) * p; smooth = 0.2f; hgt = 0.62f;
                return true;
            }
            float ly = my - foot;
            float v = 0.80f + Fbm(mx * 30f, my * 1.2f, s.seed + 3, 240) * 0.06f;
            float h = 0.36f;
            bool glazed = !(s.shutters || s.lintel || s.arches);
            var glass = new Color(0.12f, 0.125f, 0.135f);
            if (my > leafTop)
            {
                // fanlight: glass between the rails, one glazing bar in the middle
                bool rail = my < leafTop + 0.07f || ax > half - 0.06f || my > top - 0.06f || ax < 0.02f;
                if (!rail) { c = glass; smooth = 0.93f; hgt = 0.27f; return true; }
            }
            else
            {
                const float stile = 0.10f, lo0 = 0.16f, lo1 = 0.86f, up0 = 0.98f;
                float up1 = leafTop - foot - 0.12f;
                bool lower = ly > lo0 && ly < lo1, upper = ly > up0 && ly < up1;
                if (ax > 0.035f && ax < half - stile && (lower || upper))
                {
                    if (upper && glazed) { c = glass; smooth = 0.93f; hgt = 0.28f; return true; }
                    // recessed panel with a moulding around it
                    float e = Mathf.Min(Mathf.Min(ax - 0.035f, half - stile - ax),
                                        lower ? Mathf.Min(ly - lo0, lo1 - ly) : Mathf.Min(ly - up0, up1 - ly));
                    h = e < 0.025f ? 0.36f - e / 0.025f * 0.05f : (e < 0.05f ? 0.31f + (e - 0.025f) / 0.025f * 0.02f : 0.33f);
                    v *= e < 0.025f ? 0.88f : 0.97f;
                }
                // handle on one stile, letter slot in the middle rail
                bool handle = bx > half - 0.08f && bx < half - 0.035f && ly > 0.96f && ly < 1.16f;
                bool slot = ax < 0.12f && ly > 0.895f && ly < 0.935f;
                if (handle || slot)
                {
                    c = new Color(0.70f, 0.56f, 0.28f); smooth = 0.36f; hgt = handle ? 0.42f : 0.37f;
                    return true;
                }
            }
            c = new Color(v, v * 0.99f, v * 0.97f); smooth = DoorSmoothness; hgt = h;
            return true;
        }

        // ---------------- church and rubble painters (same conventions as the house painter: hgt 0.5 = wall) ----

        static void PaintChurch(Style s, Color32[] col, float[] height)
        {
            float bayW = WidthM / s.bays;
            for (int y = 0; y < H; y++)
            {
                float my = (y + 0.5f) / Ppm;
                for (int x = 0; x < W; x++)
                {
                    float mx = (x + 0.5f) / Ppm;
                    // ashlar: 0.55 m courses, staggered blocks of 0.9-1.4 m
                    int row = (int)(my / 0.55f);
                    float ry = my - row * 0.55f;
                    float off = Hash(row, 0, s.seed) * 1.3f;
                    float bl = 0.9f + 0.5f * Hash(row, 1, s.seed);
                    float fx = (mx + off) / bl;
                    int blk = Mathf.FloorToInt(fx);
                    float rx = (fx - blk) * bl;
                    int bk = ((blk % 64) + 64) % 64;
                    float tone = 0.80f + (Hash(bk, row, s.seed + 3) - 0.5f) * 0.12f + Fbm(mx * 1.5f, my * 1.5f, s.seed, 12) * 0.10f;
                    float grain = (Hash(x, y, s.seed + 9) - 0.5f) * 0.05f;
                    bool mortar = ry < 0.025f || rx < 0.025f;
                    Color c = mortar ? new Color(0.62f, 0.60f, 0.56f) : new Color(tone + grain, (tone + grain) * 0.97f, (tone + grain) * 0.90f);
                    float smooth = 0.06f, hgt = mortar ? 0.44f : 0.5f + (Hash(bk, row, s.seed + 4) - 0.5f) * 0.05f;
                    // plinth
                    if (my < 0.9f) { c *= 0.85f; hgt = 0.58f; }
                    // tall round-arched windows per bay, two tiers (nave and tower)
                    int bay = Mathf.Min(s.bays - 1, (int)(mx / bayW));
                    float bx = mx - bay * bayW - bayW * 0.5f;
                    float halfW = s.winW * 0.5f;
                    float tier = my < s.groundH + s.floorH + 1f ? 0 : 1;
                    float y0 = tier == 0 ? s.groundH : s.groundH + s.floorH + 3f;
                    float y1 = y0 + (tier == 0 ? s.winH : 4.5f);
                    float hw = tier == 0 ? halfW : halfW * 0.8f;
                    float archY = y1 - hw;
                    float ax = Mathf.Abs(bx);
                    bool inWin = ax < hw && my > y0 && (my < archY || (my - archY) * (my - archY) + ax * ax < hw * hw);
                    bool inSurround = !inWin && ax < hw + 0.22f && my > y0 - 0.15f &&
                                      (my < archY || (my - archY) * (my - archY) + ax * ax < (hw + 0.22f) * (hw + 0.22f));
                    if (inWin)
                    {
                        // leaded glass: diamond panes, slightly coloured
                        float d1 = Mathf.Repeat((mx + my) * 4.2f, 1f), d2 = Mathf.Repeat((mx - my) * 4.2f, 1f);
                        bool lead = d1 < 0.07f || d2 < 0.07f;
                        float tint = Hash((int)(mx * 4f), (int)(my * 4f), s.seed + 11);
                        c = lead ? new Color(0.12f, 0.12f, 0.13f) : new Color(0.10f + tint * 0.06f, 0.12f + tint * 0.04f, 0.16f + (1 - tint) * 0.06f);
                        smooth = lead ? 0.3f : 0.9f; hgt = lead ? 0.25f : 0.2f;
                    }
                    else if (inSurround) { c = new Color(0.86f, 0.80f, 0.70f) * (0.97f + grain); hgt = 0.6f; smooth = 0.08f; }
                    // a cornice band between the tiers
                    if (Mathf.Abs(my - (s.groundH + s.floorH + 1.5f)) < 0.18f) { c = new Color(0.84f, 0.80f, 0.72f); hgt = 0.68f; }
                    int i = y * W + x;
                    col[i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(smooth));
                    height[i] = hgt;
                }
            }
        }

        static void PaintRubble(Style s, Color32[] col, float[] height)
        {
            float bayW = WidthM / s.bays;
            const float Cell = 0.32f;
            int cellsX = Mathf.RoundToInt(WidthM / Cell);
            for (int y = 0; y < H; y++)
            {
                float my = (y + 0.5f) / Ppm;
                for (int x = 0; x < W; x++)
                {
                    float mx = (x + 0.5f) / Ppm;
                    // irregular stones: nearest and second-nearest jittered cell centres (periodic along the wall)
                    float gx = mx / Cell, gy = my / (Cell * 0.75f);
                    int cx0 = Mathf.FloorToInt(gx), cy0 = Mathf.FloorToInt(gy);
                    float d1 = 9f, d2 = 9f; int best = 0;
                    for (int j = -1; j <= 1; j++)
                        for (int k = -1; k <= 1; k++)
                        {
                            int cxk = cx0 + k, cyj = cy0 + j;
                            int wx = ((cxk % cellsX) + cellsX) % cellsX;
                            float px = cxk + 0.15f + 0.7f * Hash(wx, cyj, s.seed), py = cyj + 0.15f + 0.7f * Hash(wx, cyj, s.seed + 1);
                            float dd = (gx - px) * (gx - px) + (gy - py) * (gy - py) * 1.6f;
                            if (dd < d1) { d2 = d1; d1 = dd; best = wx * 7919 + cyj; }
                            else if (dd < d2) d2 = dd;
                        }
                    float edge = Mathf.Sqrt(d2) - Mathf.Sqrt(d1);
                    float hv = Hash(best, 3, s.seed + 2);
                    float grain = (Hash(x, y, s.seed + 9) - 0.5f) * 0.06f;
                    float tone = 0.50f + hv * 0.22f + grain;
                    Color c = new Color(tone * 1.04f, tone * 0.98f, tone * 0.88f);
                    if (Hash(best, 5, s.seed) < 0.18f) c = new Color(tone * 1.1f, tone * 0.82f, tone * 0.72f);   // reddish greywacke
                    float smooth = 0.05f, hgt = 0.5f + Mathf.Min(edge, 0.3f) * 0.4f;
                    if (edge < 0.08f) { c = new Color(0.60f, 0.58f, 0.54f); hgt = 0.4f; }
                    // small windows in sandstone frames
                    int bay = Mathf.Min(s.bays - 1, (int)(mx / bayW));
                    float bx = mx - bay * bayW - bayW * 0.5f;
                    if (my > s.groundH)
                    {
                        float fy = my - s.groundH;
                        float ly = fy - Mathf.Floor(fy / s.floorH) * s.floorH;
                        float halfW = s.winW * 0.5f;
                        bool inWin = Mathf.Abs(bx) < halfW && ly > 0.9f && ly < 0.9f + s.winH;
                        bool inFrame = !inWin && Mathf.Abs(bx) < halfW + 0.14f && ly > 0.78f && ly < 1.04f + s.winH;
                        if (inWin)
                        {
                            float t = (ly - 0.9f) / s.winH;
                            float gl = 0.08f + 0.1f * t;
                            c = new Color(gl * 0.92f, gl, gl * 1.1f); smooth = 0.9f; hgt = 0.2f;
                            if (Mathf.Abs(bx) < 0.03f || Mathf.Abs(ly - 0.9f - s.winH * 0.55f) < 0.03f) { c = new Color(0.35f, 0.3f, 0.26f); hgt = 0.32f; }
                        }
                        else if (inFrame) { c = new Color(0.66f, 0.45f, 0.38f) * (0.95f + grain); hgt = 0.6f; smooth = 0.1f; }
                    }
                    int i = y * W + x;
                    col[i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(smooth));
                    height[i] = hgt;
                }
            }
        }

        static void Configure(string path, bool isNormal, bool linear = false, int size = 2048)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (linear) imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.wrapModeU = TextureWrapMode.Repeat;
            imp.wrapModeV = TextureWrapMode.Clamp;
            imp.anisoLevel = 8;
            imp.mipmapEnabled = true;
            imp.alphaIsTransparency = false;
            imp.sRGBTexture = !isNormal && !linear;
            imp.maxTextureSize = size;
            imp.SaveAndReimport();
        }

        /// <summary>Depth of the rooms behind the windows and the size the plaster scan covers on the wall, metres.</summary>
        public const float RoomDepth = 4.5f, DetailTileM = 1.9f;

        /// <summary>
        /// The packed plaster detail (tools/facadedetail: grain, roughness, stains, rain streaks) and the normal map of
        /// the plaster scan (ambientCG PaintedPlaster017, CC0).
        /// </summary>
        public static void Detail(out Texture2D detail, out Texture2D normal)
        {
            const string dp = "Assets/FPVSim/Art/Facade/putz_detail.png";
            var imp = AssetImporter.GetAtPath(dp) as TextureImporter;
            if (imp != null && (imp.sRGBTexture || imp.wrapMode != TextureWrapMode.Repeat || imp.anisoLevel != 8 ||
                                imp.alphaIsTransparency || imp.textureCompression != TextureImporterCompression.CompressedHQ))
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = false;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.anisoLevel = 8;
                imp.mipmapEnabled = true;
                imp.maxTextureSize = 1024;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            detail = AssetDatabase.LoadAssetAtPath<Texture2D>(dp);
            normal = StreetImporter.LoadCc0("PaintedPlaster017_Normal.jpg", true);
            if (detail == null) Debug.LogWarning("FPV Sim: Textur fehlt: " + dp);
        }

        /// <summary>The atlas of shop sign lettering (tools/facadedetail/build_signs.py): white on black, 2 x 16 cells.</summary>
        public static Texture2D Signs()
        {
            const string sp = "Assets/FPVSim/Art/Facade/schilder.png";
            var imp = AssetImporter.GetAtPath(sp) as TextureImporter;
            if (imp != null && (imp.sRGBTexture || imp.wrapMode != TextureWrapMode.Clamp || imp.anisoLevel != 8 ||
                                imp.textureCompression != TextureImporterCompression.CompressedHQ))
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;
                imp.alphaIsTransparency = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.anisoLevel = 8;
                imp.mipmapEnabled = true;
                imp.maxTextureSize = 1024;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(sp);
            if (t == null) Debug.LogWarning("FPV Sim: Textur fehlt: " + sp);
            return t;
        }

        /// <summary>A URP Lit facade material: tint, albedo with smoothness in alpha, normal map; tiling in metres.</summary>
        public static Material Material(string name, Color tint, Style s, string folder)
        {
            Textures(s, folder, out var albedo, out var normal, out var depth);
            var facade = Shader.Find("FPVSim/Facade");
            var m = new Material(facade != null ? facade : Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BaseMap", albedo);
            m.SetTextureScale("_BaseMap", new Vector2(1f / WidthM, 1f / HeightM));
            m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_SmoothnessTextureChannel", 1f);   // albedo alpha
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_EnvironmentReflections", 1f);
            if (facade != null)
            {
                // window depth: parallax occlusion against the depth map, in metres (Shaders/FacadeInput.hlsl)
                m.SetTexture("_ParallaxMap", depth);
                m.SetFloat("_Parallax", WindowDepth);
                m.EnableKeyword("_PARALLAXMAP");
                // plaster detail, weathering and the rooms behind the glass (slots as listed in FacadeInput.hlsl)
                Detail(out var detail, out var detailN);
                m.SetTexture("_DetailAlbedoMap", detail);
                m.SetTexture("_DetailNormalMap", detailN);
                float upper = s.kind == 2 ? s.groundH : s.groundH + 0.35f;
                m.SetTextureScale("_DetailAlbedoMap", new Vector2(WidthM / s.bays, s.floorH));
                m.SetTextureOffset("_DetailAlbedoMap", new Vector2(upper, RoomDepth));
                m.SetFloat("_DetailAlbedoMapScale", 1f / DetailTileM);
                m.SetFloat("_DetailNormalMapScale", s.kind == 0 ? 0.9f : 0.5f);
                m.SetFloat("_ClearCoatMask", s.kind == 1 ? 0f : 1f);        // churches keep their leaded glass
                m.SetFloat("_ClearCoatSmoothness", s.kind == 0 ? 1f : 0.6f);
                // per window in the shader: curtains and, where the style has no hinged shutters, roller shutters;
                // lettering on the sign bands of the shops
                bool signs = s.kind == 0 && !s.arches, rollers = s.kind == 0 && !s.shutters && !s.stoneTrim;
                m.SetVector("_SpecColor", s.kind == 0 ? new Vector4(s.winW, s.winH, 0.85f, (signs ? 1f : 0f) + (rollers ? 2f : 0f)) : Vector4.zero);
                m.SetTexture("_EmissionMap", Signs());
            }
            AssetDatabase.CreateAsset(m, $"{folder}/{name}.mat");
            return m;
        }

        /// <summary>
        /// Detail maps for the roofs (whose base colour is the aerial photo): slate shingles in staggered rows, mean 0.5
        /// so URP's "x2" detail keeps the photo's colour. The texture covers RoofTileM metres.
        /// </summary>
        public const float RoofTileM = 1.2f;

        public static void RoofDetail(string folder, out Texture2D albedo, out Texture2D normal)
        {
            string ap = $"{folder}/Dach_Detail.png", np = $"{folder}/Dach_Detail_N.png";
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
            if (albedo != null && normal != null) return;
            const int N = 256;
            const int Cols = 4, Rows = 6;   // shingles across, rows down (per 1.2 m)
            var col = new Color32[N * N];
            var hgt = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float fy = y / (float)N * Rows;
                    int row = (int)fy;
                    float ry = fy - row;                                   // 0 bottom edge of the shingle .. 1 top
                    float fx = x / (float)N * Cols + (row % 2) * 0.5f;
                    int cix = ((int)Mathf.Floor(fx)) % Cols;
                    float rx = fx - Mathf.Floor(fx);
                    float tone = 0.5f + (Hash(cix, row, 77) - 0.5f) * 0.16f + (Hash(x, y, 78) - 0.5f) * 0.05f;
                    float edge = Mathf.Min(rx, 1f - rx);
                    if (edge < 0.04f) tone *= 0.8f;                        // gap between shingles
                    if (ry < 0.08f) tone *= 0.72f;                         // shadow under the row above
                    byte v = (byte)(Mathf.Clamp01(tone) * 255f);
                    col[y * N + x] = new Color32(v, v, v, 255);
                    hgt[y * N + x] = ry * 0.6f + (edge < 0.04f ? -0.2f : 0f);
                }
            var a = new Texture2D(N, N, TextureFormat.RGBA32, false);
            a.SetPixels32(col); a.Apply();
            File.WriteAllBytes(ap, a.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(a);
            var nc = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float hl = hgt[y * N + (x + N - 1) % N], hr = hgt[y * N + (x + 1) % N];
                    float hd = hgt[((y + N - 1) % N) * N + x], hu = hgt[((y + 1) % N) * N + x];
                    var nrm = new Vector3((hl - hr) * 4f, (hd - hu) * 4f, 1f).normalized;
                    nc[y * N + x] = new Color32((byte)((nrm.x * 0.5f + 0.5f) * 255f), (byte)((nrm.y * 0.5f + 0.5f) * 255f), (byte)((nrm.z * 0.5f + 0.5f) * 255f), 255);
                }
            var nt = new Texture2D(N, N, TextureFormat.RGBA32, false);
            nt.SetPixels32(nc); nt.Apply();
            File.WriteAllBytes(np, nt.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(nt);
            AssetDatabase.ImportAsset(ap); AssetDatabase.ImportAsset(np);
            foreach (var (path, isN) in new[] { (ap, false), (np, true) })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = isN ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.anisoLevel = 8;
                imp.sRGBTexture = false;   // detail albedo is linear in URP
                imp.SaveAndReimport();
            }
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
        }

        /// <summary>
        /// Party walls (Brandwände) between terraced houses: plain, slightly rough plaster with rain streaks and patches,
        /// no windows, so they don't read as facades. UV is in metres like the facades; the texture covers 4 m.
        /// </summary>
        public static Material PartyWallMaterial(string folder)
        {
            string ap = $"{folder}/Brandwand.png", np = $"{folder}/Brandwand_N.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(ap) == null || AssetDatabase.LoadAssetAtPath<Texture2D>(np) == null)
            {
                const int N = 256, Cells = 8;
                var col = new Color32[N * N]; var hgt = new float[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = x / (float)N, v = y / (float)N;
                        float patch = Value(u * Cells, v * Cells, 91, Cells) * 0.6f + Value(u * Cells * 4, v * Cells * 4, 92, Cells * 4) * 0.4f;
                        // rain streaks: vertical, varying per column
                        float streak = Value(u * 48f, v * 1.5f, 93, 48);
                        streak = Mathf.Clamp01((streak - 0.55f) * 3f);
                        float grain = Hash(x, y, 94);
                        float tone = 0.86f + (patch - 0.5f) * 0.12f - streak * 0.10f + (grain - 0.5f) * 0.05f;
                        byte b = (byte)(Mathf.Clamp01(tone) * 255f);
                        col[y * N + x] = new Color32(b, b, b, (byte)(0.08f * 255f));   // alpha = smoothness: matt
                        hgt[y * N + x] = patch * 0.5f + grain * 0.5f;
                    }
                var a = new Texture2D(N, N, TextureFormat.RGBA32, false);
                a.SetPixels32(col); a.Apply();
                File.WriteAllBytes(ap, a.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(a);
                var nc = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float hl = hgt[y * N + (x + N - 1) % N], hr = hgt[y * N + (x + 1) % N];
                        float hd = hgt[((y + N - 1) % N) * N + x], hu = hgt[((y + 1) % N) * N + x];
                        var nrm = new Vector3((hl - hr) * 1.5f, (hd - hu) * 1.5f, 1f).normalized;
                        nc[y * N + x] = new Color32((byte)((nrm.x * 0.5f + 0.5f) * 255f), (byte)((nrm.y * 0.5f + 0.5f) * 255f), (byte)((nrm.z * 0.5f + 0.5f) * 255f), 255);
                    }
                var nt = new Texture2D(N, N, TextureFormat.RGBA32, false);
                nt.SetPixels32(nc); nt.Apply();
                File.WriteAllBytes(np, nt.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(nt);
                AssetDatabase.ImportAsset(ap); AssetDatabase.ImportAsset(np);
                foreach (var (path, isN) in new[] { (ap, false), (np, true) })
                {
                    var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                    imp.textureType = isN ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    imp.wrapMode = TextureWrapMode.Repeat;
                    imp.anisoLevel = 4;
                    imp.SaveAndReimport();
                }
            }
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(0.80f, 0.76f, 0.69f));
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ap));
            m.SetTextureScale("_BaseMap", new Vector2(0.25f, 0.25f));
            m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_SmoothnessTextureChannel", 1f);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(np));
            m.SetFloat("_BumpScale", 0.5f);
            m.EnableKeyword("_NORMALMAP");
            // the grain of the plaster scan on top (URP's detail normal; detail UVs are relative to the base tiling)
            Detail(out _, out var plasterN);
            if (plasterN != null)
            {
                m.SetTexture("_DetailNormalMap", plasterN);
                m.SetTextureScale("_DetailAlbedoMap", new Vector2(4f / DetailTileM, 4f / DetailTileM));
                m.SetFloat("_DetailNormalMapScale", 0.9f);
                m.EnableKeyword("_DETAIL_SCALED");
            }
            AssetDatabase.CreateAsset(m, $"{folder}/Brandwand.mat");
            return m;
        }

        // ---------------- noise ----------------

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Value noise, periodic in x with the given number of cells (so the 8 m texture tiles without seams).</summary>
        static float Value(float x, float y, int seed, int period)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int x0 = ((xi % period) + period) % period, x1 = (x0 + 1) % period;
            float a = Hash(x0, yi, seed), b = Hash(x1, yi, seed), c = Hash(x0, yi + 1, seed), d = Hash(x1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Fractal noise -0.5..0.5; period = cells per texture width at the base frequency.</summary>
        static float Fbm(float x, float y, int seed, int period)
        {
            float v = 0f, amp = 0.5f, f = 1f;
            for (int o = 0; o < 4; o++) { v += amp * (Value(x * f, y * f, seed + o * 31, period * (int)f) - 0.5f); amp *= 0.5f; f *= 2f; }
            return v;
        }
    }
}
