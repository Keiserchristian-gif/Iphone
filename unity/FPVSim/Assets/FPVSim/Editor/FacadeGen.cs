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
        const int W = 512, H = 2048;
        const float Ppm = W / WidthM;   // 64 px per metre

        public sealed class Style
        {
            public string name;
            public int bays;               // per 8 m
            public float groundH, floorH;  // m
            public float winW, winH;       // m
            public bool shutters, lintel, floorBands, arches;
            public Color shutterColor;
            public int seed;
        }

        public static readonly Style[] Styles =
        {
            // classic old-town house: narrow bays, green shutters
            new Style { name = "Altstadt", bays = 3, groundH = 4.0f, floorH = 3.2f, winW = 1.05f, winH = 1.55f,
                        shutters = true, shutterColor = new Color(0.32f, 0.42f, 0.30f), seed = 1 },
            // Gründerzeit: tall floors, ornamented lintels, floor bands
            new Style { name = "Gruenderzeit", bays = 3, groundH = 4.4f, floorH = 3.7f, winW = 1.15f, winH = 2.0f,
                        lintel = true, floorBands = true, seed = 2 },
            // post-war: wide windows, low floors, no ornament
            new Style { name = "Nachkrieg", bays = 2, groundH = 3.6f, floorH = 3.0f, winW = 2.2f, winH = 1.45f, seed = 3 },
            // baroque-ish: arched ground floor, grey shutters, bands
            new Style { name = "Barock", bays = 4, groundH = 4.2f, floorH = 3.4f, winW = 0.95f, winH = 1.7f,
                        shutters = true, shutterColor = new Color(0.55f, 0.56f, 0.55f), floorBands = true, arches = true, seed = 4 },
        };

        /// <summary>Albedo and normal map of a style, created once in the folder and loaded afterwards.</summary>
        public static void Textures(Style s, string folder, out Texture2D albedo, out Texture2D normal)
        {
            string ap = $"{folder}/Fassade_{s.name}.png", np = $"{folder}/Fassade_{s.name}_N.png";
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
            if (albedo != null && normal != null) return;

            var col = new Color32[W * H];
            var height = new float[W * H];
            var rnd = new System.Random(s.seed * 7919);
            float bayW = WidthM / s.bays;
            // per window variation: curtains, open/dark, blinds
            int floors = Mathf.CeilToInt((HeightM - s.groundH) / s.floorH) + 1;
            var winTone = new float[s.bays * floors];
            var winCurtain = new float[s.bays * floors];
            for (int i = 0; i < winTone.Length; i++)
            {
                winTone[i] = 0.75f + 0.5f * (float)rnd.NextDouble();
                winCurtain[i] = rnd.NextDouble() < 0.45 ? 0.25f + 0.35f * (float)rnd.NextDouble() : 0f;
            }
            var shopKind = new int[s.bays];   // 0 shop window, 1 door, 2 plain window
            for (int b = 0; b < s.bays; b++) shopKind[b] = b == s.bays / 2 ? 1 : (rnd.NextDouble() < 0.7 ? 0 : 2);
            int topFloorRow = Mathf.FloorToInt((HeightM - 1.5f - s.groundH) / s.floorH);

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
                    float smooth = 0.06f, hgt = 0.5f + grain * 0.4f;

                    int bay = Mathf.Min(s.bays - 1, (int)(mx / bayW));
                    float bx = mx - bay * bayW - bayW * 0.5f;   // -bayW/2 .. bayW/2, 0 = bay centre

                    if (my < 0.55f)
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
                        bool inOpening = Mathf.Abs(bx) < halfW && my > bottom && my < top;
                        bool inFrame = Mathf.Abs(bx) < halfW + 0.08f && my > bottom - 0.06f && my < top + 0.08f;
                        if (inOpening)
                        {
                            if (kind == 1)
                            {
                                // wooden door with panels
                                float wd = 0.30f + Fbm(mx * 6f, my * 0.6f, s.seed + 3, 48) * 0.06f;
                                bool panel = (Mathf.Abs(bx) % 0.6f) > 0.08f && ((my - bottom) % 0.7f) > 0.1f;
                                c = new Color(wd * 1.1f, wd * 0.8f, wd * 0.55f) * (panel ? 1f : 0.8f);
                                smooth = 0.3f; hgt = panel ? 0.35f : 0.3f;
                            }
                            else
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
                        { c = new Color(0.86f, 0.84f, 0.8f) * p; hgt = 0.56f; }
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
                                // curtains: light fabric in the upper part, falling at the sides
                                float cu = winCurtain[wi];
                                if (cu > 0f && (t > 1f - cu || Mathf.Abs(bx) > halfW - 0.08f - cu * 0.5f))
                                {
                                    float fold = 0.85f + 0.15f * Mathf.Sin(mx * 60f);
                                    c = Color.Lerp(c, new Color(0.78f, 0.74f, 0.66f) * fold, 0.55f);
                                }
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
                            { c = c * 1.03f; hgt = 0.56f; }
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

            AssetDatabase.ImportAsset(ap);
            AssetDatabase.ImportAsset(np);
            Configure(ap, false);
            Configure(np, true);
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
        }

        static void Configure(string path, bool isNormal)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.wrapModeU = TextureWrapMode.Repeat;
            imp.wrapModeV = TextureWrapMode.Clamp;
            imp.anisoLevel = 8;
            imp.mipmapEnabled = true;
            imp.alphaIsTransparency = false;
            imp.sRGBTexture = !isNormal;
            imp.maxTextureSize = 2048;
            imp.SaveAndReimport();
        }

        /// <summary>A URP Lit facade material: tint, albedo with smoothness in alpha, normal map; tiling in metres.</summary>
        public static Material Material(string name, Color tint, Style s, string folder)
        {
            Textures(s, folder, out var albedo, out var normal);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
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
            float ppm = N / RoofTileM;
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
