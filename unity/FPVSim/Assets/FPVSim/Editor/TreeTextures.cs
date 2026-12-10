using System.IO;
using UnityEditor;
using UnityEngine;
using FPVSim.Game;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Textures and materials for the city's trees: generated bark with vertical furrows, a generated tiling mass of
    /// leaves for the crowns' dark cores (both grey-ish: TreeField tints them per tree variant; written once and then
    /// reused, delete them to regenerate) and the leaf atlas for the leaf cards.
    /// </summary>
    public static class TreeTextures
    {
        public const string AtlasPath = "Assets/FPVSim/Art/Trees/laub_atlas.png";
        public const string AtlasNormalPath = "Assets/FPVSim/Art/Trees/laub_atlas_n.png";
        const float CardCutoff = 0.42f;

        /// <summary>Bark, the crown's dark cores and the leaf cards, all with the shader FPVSim/Laub.</summary>
        public static Material[] Materials(string folder)
        {
            var bark = Laub(folder, "City_Bark", Bark(folder, out var barkN), barkN, new Color(0.42f, 0.37f, 0.31f));
            bark.SetFloat("_Gloss", 0.08f);
            var cores = Laub(folder, "City_Leaves", Leaves(folder, out var leavesN), leavesN, new Color(0.40f, 0.52f, 0.26f));
            cores.SetFloat("_Translucency", 0.25f);
            cores.SetFloat("_Gloss", 0.1f);
            var atlas = Atlas(out var atlasN);
            var cards = Laub(folder, "City_LeafCards", atlas, atlasN, Color.white);
            // alpha-cut, seen from both sides, sunlight shines through
            cards.SetFloat("_Cutoff", CardCutoff);
            cards.SetFloat("_Cull", 0f);
            cards.SetFloat("_AlphaToMask", 1f);
            cards.SetFloat("_Translucency", 1f);
            cards.SetFloat("_Gloss", 0.3f);
            cards.SetFloat("_BumpScale", 0.8f);
            cards.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            cards.SetOverrideTag("RenderType", "TransparentCutout");
            foreach (var m in new[] { bark, cores, cards }) EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return new[] { bark, cores, cards };
        }

        static Material Laub(string folder, string name, Texture2D albedo, Texture2D normal, Color c)
        {
            var shader = Shader.Find("FPVSim/Laub");
            if (shader == null) throw new System.Exception("Shader FPVSim/Laub nicht gefunden");
            var m = new Material(shader);
            m.SetColor("_BaseColor", c);
            m.SetTexture("_BaseMap", albedo);
            if (normal != null) m.SetTexture("_BumpMap", normal);
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, $"{folder}/{name}.mat");
            return m;
        }

        /// <summary>The leaf atlas (sprays of real leaves, ambientCG, CC0; built by tools/treeatlas) with its import settings.</summary>
        static Texture2D Atlas(out Texture2D normal)
        {
            var imp = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
            if (imp == null) throw new System.Exception(AtlasPath + " nicht gefunden");
            if (!imp.mipMapsPreserveCoverage || imp.wrapMode != TextureWrapMode.Clamp || imp.maxTextureSize != 2048)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = false;      // the atlas already carries leaf colour under its transparent pixels
                imp.mipmapEnabled = true;
                imp.mipMapsPreserveCoverage = true;   // keeps the sprays from thinning out in the distance
                imp.alphaTestReferenceValue = CardCutoff;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.anisoLevel = 4;
                imp.maxTextureSize = 2048;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            var nimp = AssetImporter.GetAtPath(AtlasNormalPath) as TextureImporter;
            if (nimp != null && (nimp.textureType != TextureImporterType.NormalMap || nimp.maxTextureSize != 1024))
            {
                nimp.textureType = TextureImporterType.NormalMap;
                nimp.wrapMode = TextureWrapMode.Clamp;
                nimp.maxTextureSize = 1024;
                nimp.SaveAndReimport();
            }
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasNormalPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
        }

        // ------------------------------------------------------------------ bark

        static Texture2D Bark(string folder, out Texture2D normal)
        {
            string ap = folder + "/Rinde.png", np = folder + "/Rinde_N.png";
            if (Exists(ap, np, out var a, out normal)) return a;
            const int W = 128, H = 256;
            var col = new Color[W * H]; var hgt = new float[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W, v = y / (float)H;
                    // irregular furrows: ridged noise stretched along the trunk, broken into plates
                    float ridge = 1f - Mathf.Abs(Fbm(u * 7f, v * 2f, 7, 2, 2) * 2f);
                    float plates = Fbm(u * 10f, v * 4f, 10, 4, 7);
                    float h = Mathf.Clamp01(ridge * 0.8f + plates * 0.6f);
                    float tone = 0.62f + h * 0.32f + Fbm(u * 32f, v * 32f, 32, 32, 3) * 0.1f;
                    col[y * W + x] = new Color(tone * 1.02f, tone, tone * 0.96f, 1f);
                    hgt[y * W + x] = h;
                }
            Save(ap, np, W, H, col, hgt, 3f, out a, out normal, false);
            return a;
        }

        // ------------------------------------------------------------------ crown clumps

        /// <summary>A tiling mass of leaves (1 repeat = TreeMeshes.LeafTexM metres), dark gaps between them.</summary>
        static Texture2D Leaves(string folder, out Texture2D normal)
        {
            string ap = folder + "/Laub.png", np = folder + "/Laub_N.png";
            if (Exists(ap, np, out var a, out normal)) return a;
            const int N = 256;
            var col = new Color[N * N]; var hgt = new float[N * N];
            for (int i = 0; i < col.Length; i++) { col[i] = new Color(0.32f, 0.33f, 0.3f, 1f); hgt[i] = 0f; }
            var rnd = new System.Random(21);
            for (int k = 0; k < 1500; k++)
                Leaf(col, hgt, N, N, (float)rnd.NextDouble() * N, (float)rnd.NextDouble() * N,
                     9f + (float)rnd.NextDouble() * 8f, (float)rnd.NextDouble() * Mathf.PI * 2f, rnd, true, 1f);
            Save(ap, np, N, N, col, hgt, 2.5f, out a, out normal, false);
            return a;
        }

        /// <summary>Paints one leaf: an ellipse pointed at both ends with a midrib, domed for the normal map.</summary>
        static void Leaf(Color[] col, float[] hgt, int w, int h, float cx, float cy, float len, float ang, System.Random rnd, bool wrap, float alpha)
        {
            float wid = len * (0.42f + (float)rnd.NextDouble() * 0.12f);
            float tone = 0.7f + (float)rnd.NextDouble() * 0.36f;
            float yellow = ((float)rnd.NextDouble() - 0.5f) * 0.12f;
            float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
            int r = Mathf.CeilToInt(len * 0.55f);
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    float lx = (dx * ca + dy * sa) / (len * 0.5f);   // along the leaf, -1..1
                    float ly = (-dx * sa + dy * ca) / (wid * 0.5f);  // across
                    float edge = 1f - lx * lx;                       // pointed tips
                    if (edge <= 0f || ly * ly > edge * edge) continue;
                    int x = (int)(cx + dx), y = (int)(cy + dy);
                    if (wrap) { x = ((x % w) + w) % w; y = ((y % h) + h) % h; }
                    else if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    float dome = Mathf.Sqrt(Mathf.Max(0f, 1f - ly * ly / (edge * edge))) * edge;
                    float t = tone * (0.86f + 0.14f * dome);
                    if (Mathf.Abs(ly) < 0.08f && lx < 0.85f) t *= 0.86f;   // midrib
                    int i = y * w + x;
                    col[i] = new Color(Mathf.Clamp01(t * (1f + yellow)), Mathf.Clamp01(t), Mathf.Clamp01(t * (1f - yellow * 1.5f) * 0.92f), alpha);
                    hgt[i] = 0.4f + dome * 0.6f;
                }
        }

        // ------------------------------------------------------------------ helpers

        static bool Exists(string ap, string np, out Texture2D a, out Texture2D n)
        {
            a = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
            n = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
            return a != null && n != null;
        }

        static void Save(string ap, string np, int w, int h, Color[] col, float[] hgt, float strength,
                         out Texture2D albedo, out Texture2D normal, bool clamp)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels(col); t.Apply();
            File.WriteAllBytes(ap, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            var nc = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float hl = hgt[y * w + (x + w - 1) % w], hr = hgt[y * w + (x + 1) % w];
                    float hd = hgt[((y + h - 1) % h) * w + x], hu = hgt[((y + 1) % h) * w + x];
                    var v = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;
                    nc[y * w + x] = new Color(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f, v.z * 0.5f + 0.5f, 1f);
                }
            var nt = new Texture2D(w, h, TextureFormat.RGBA32, false);
            nt.SetPixels(nc); nt.Apply();
            File.WriteAllBytes(np, nt.EncodeToPNG());
            Object.DestroyImmediate(nt);
            AssetDatabase.ImportAsset(ap); AssetDatabase.ImportAsset(np);
            foreach (var (path, isN) in new[] { (ap, false), (np, true) })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = isN ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                imp.anisoLevel = 4;
                imp.SaveAndReimport();
            }
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Value noise periodic in both axes (px, py cells per texture).</summary>
        static float Value(float x, float y, int px, int py, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int x0 = ((xi % px) + px) % px, x1 = (x0 + 1) % px, y0 = ((yi % py) + py) % py, y1 = (y0 + 1) % py;
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Fractal noise -0.5..0.5, periodic: x, y in cells, px/py cells per texture at the base frequency.</summary>
        static float Fbm(float x, float y, int px, int py, int seed)
        {
            float v = 0f, amp = 0.5f; int f = 1;
            for (int o = 0; o < 3; o++) { v += amp * (Value(x * f, y * f, px * f, py * f, seed + o * 31) - 0.5f); amp *= 0.5f; f *= 2; }
            return v;
        }
    }
}
