using System.IO;
using UnityEditor;
using UnityEngine;
using FPVSim.Game;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Generated textures and materials for the city's trees: bark with vertical furrows, a tiling mass of leaves for
    /// the crown clumps and an alpha-cut spray of leaves for the leaf cards. All grey-ish: TreeField tints them per
    /// tree variant. The textures are written once and then reused (delete them to regenerate).
    /// </summary>
    public static class TreeTextures
    {
        public static Material[] Materials(string folder)
        {
            var bark = Lit(folder, "City_Bark", Bark(folder, out var barkN), barkN, new Color(0.42f, 0.37f, 0.31f), 0.08f);
            var leaves = Lit(folder, "City_Leaves", Leaves(folder, out var leavesN), leavesN, new Color(0.27f, 0.4f, 0.18f), 0.12f);
            var cards = Lit(folder, "City_LeafCards", Cards(folder), null, new Color(0.29f, 0.42f, 0.19f), 0.12f);
            // alpha-cut and seen from both sides
            cards.SetFloat("_AlphaClip", 1f);
            cards.SetFloat("_Cutoff", 0.5f);
            cards.EnableKeyword("_ALPHATEST_ON");
            cards.SetFloat("_Cull", 0f);
            cards.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            cards.SetOverrideTag("RenderType", "TransparentCutout");
            // the self-light TreeField adds at runtime must be compiled in (see TreeField.LeafMaterial)
            foreach (var m in new[] { leaves, cards })
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * 0.3f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
            return new[] { bark, leaves, cards };
        }

        static Material Lit(string folder, string name, Texture2D albedo, Texture2D normal, Color c, float smooth)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetTexture("_BaseMap", albedo);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, $"{folder}/{name}.mat");
            return m;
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
                    // furrows: ridges across u, stretched along v, wobbling
                    float wob = Fbm(u * 4f, v * 4f, 4, 4, 2) * 0.12f;
                    float ridge = 1f - Mathf.Abs(Mathf.Sin((u + wob) * Mathf.PI * 9f));
                    ridge = Mathf.Pow(ridge, 0.6f);
                    float plates = Fbm(u * 9f, v * 3f, 9, 3, 7);
                    float h = Mathf.Clamp01(1f - ridge * 0.8f + plates * 0.5f);
                    float tone = 0.45f + h * 0.5f + Fbm(u * 32f, v * 32f, 32, 32, 3) * 0.12f;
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

        // ------------------------------------------------------------------ leaf cards

        /// <summary>A spray of leaves on a few twigs, fading out towards a ragged round edge; alpha marks the leaves.</summary>
        static Texture2D Cards(string folder)
        {
            string ap = folder + "/Blattkarte.png";
            var have = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
            if (have != null) return have;
            const int N = 256;
            var col = new Color[N * N]; var hgt = new float[N * N];
            // transparent pixels carry the leaves' mean colour so the mip maps do not darken the edges
            for (int i = 0; i < col.Length; i++) col[i] = new Color(0.82f, 0.84f, 0.78f, 0f);
            var rnd = new System.Random(33);
            // twigs from the centre outwards
            for (int b = 0; b < 6; b++)
            {
                float ang = b * Mathf.PI / 3f + (float)rnd.NextDouble() * 0.6f;
                for (float r = 0; r < N * 0.42f; r += 0.5f)
                {
                    int x = (int)(N / 2 + Mathf.Cos(ang) * r), y = (int)(N / 2 + Mathf.Sin(ang) * r);
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int px = x + dx, py = y + dy;
                            if (px < 0 || py < 0 || px >= N || py >= N) continue;
                            col[py * N + px] = new Color(0.42f, 0.36f, 0.3f, 1f);
                        }
                }
            }
            for (int k = 0; k < 420; k++)
            {
                // denser in the middle, none in the corners
                float rr = Mathf.Sqrt((float)rnd.NextDouble()) * N * 0.44f;
                float aa = (float)rnd.NextDouble() * Mathf.PI * 2f;
                Leaf(col, hgt, N, N, N / 2 + Mathf.Cos(aa) * rr, N / 2 + Mathf.Sin(aa) * rr,
                     14f + (float)rnd.NextDouble() * 12f, aa + ((float)rnd.NextDouble() - 0.5f) * 1.2f, rnd, false, 1f);
            }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true);
            t.SetPixels(col); t.Apply();
            File.WriteAllBytes(ap, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(ap);
            var imp = (TextureImporter)AssetImporter.GetAtPath(ap);
            imp.alphaIsTransparency = true;
            imp.mipMapsPreserveCoverage = true;   // keeps the cut leaves from thinning out in the distance
            imp.alphaTestReferenceValue = 0.5f;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.anisoLevel = 4;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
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
