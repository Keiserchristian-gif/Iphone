using System.IO;
using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// The aerial image (25 cm/pixel) looks blurry close to the ground. This adds three small tiling
    /// detail textures (paving, grass, asphalt) as extra terrain layers. Where each one goes is read from
    /// the colour of the aerial image, and it is blended in lightly so the aerial image keeps the colours.
    /// </summary>
    public static class GroundDetail
    {
        const int MapRes = 1024;          // alphamap: 2 m per pixel on a 2048 m terrain
        const float Paving = 0.38f, Grass = 0.42f, Asphalt = 0.30f;   // blend weights of the detail layers

        public static void Apply(TerrainData data, TerrainLayer orthoLayer, Texture2D ortho, string folder)
        {
            var pave = Layer(folder, "Pflaster", PavingTex(folder), 3.2f);
            var grass = Layer(folder, "Gras", GrassTex(folder), 2.0f);
            var asph = Layer(folder, "Asphalt", AsphaltTex(folder), 4.0f);
            data.terrainLayers = new[] { orthoLayer, pave, grass, asph };
            data.alphamapResolution = MapRes;

            var px = ReadSmall(ortho, MapRes);
            var a = new float[MapRes, MapRes, 4];
            for (int y = 0; y < MapRes; y++)
                for (int x = 0; x < MapRes; x++)
                {
                    Color c = px[y * MapRes + x];
                    Color.RGBToHSV(c, out float h, out float s, out float v);
                    float wPave = 0f, wGrass = 0f, wAsph = 0f;
                    bool green = h > 0.17f && h < 0.45f && s > 0.18f && v > 0.18f;
                    bool waterish = h > 0.40f && h < 0.60f && s > 0.12f && v < 0.45f;   // greenish-blue river water
                    if (green && !waterish) wGrass = Grass;
                    else if (s < 0.16f && v > 0.52f) wPave = Paving;
                    else if (s < 0.18f && v > 0.18f && v <= 0.52f) wAsph = Asphalt;
                    a[y, x, 0] = 1f - wPave - wGrass - wAsph;
                    a[y, x, 1] = wPave;
                    a[y, x, 2] = wGrass;
                    a[y, x, 3] = wAsph;
                }
            data.SetAlphamaps(0, 0, a);
            // the alphamaps live in the TerrainData asset; without this they are lost when the scene is reopened
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }

        static TerrainLayer Layer(string folder, string name, Texture2D tex, float tile)
        {
            var l = new TerrainLayer
            {
                diffuseTexture = tex,
                tileSize = new Vector2(tile, tile),
                smoothnessSource = TerrainLayerSmoothnessSource.Constant,
                smoothness = 0.04f,
                metallic = 0f,
            };
            string p = folder + "/Detail_" + name + ".terrainlayer";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(l, p);
            return l;
        }

        /// <summary>The aerial image scaled down on the GPU and read back (the imported texture is not CPU-readable).</summary>
        static Color[] ReadSmall(Texture2D src, int n)
        {
            var rt = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false, false);
            t.ReadPixels(new Rect(0, 0, n, n), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels();
            Object.DestroyImmediate(t);
            return px;
        }

        // ---------------- procedural tiling textures (512 px) ----------------

        static Texture2D Save(string folder, string name, Color[] px, int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            t.SetPixels(px); t.Apply();
            string path = folder + "/Detail_" + name + ".png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.anisoLevel = 8;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Tileable value noise, 0..1.</summary>
        static float Noise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float v00 = Hash(x0, y0, period, seed), v10 = Hash(x0 + 1, y0, period, seed);
            float v01 = Hash(x0, y0 + 1, period, seed), v11 = Hash(x0 + 1, y0 + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(v00, v10, fx), Mathf.Lerp(v01, v11, fx), fy);
        }

        static float Hash(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period; y = ((y % period) + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }

        static float Fbm(int px, int py, int n, int baseCells, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < 5; o++)
            {
                int cells = baseCells << o;
                sum += amp * Noise(px * cells / (float)n, py * cells / (float)n, cells, seed + o * 17);
                norm += amp; amp *= 0.5f;
            }
            return sum / norm;
        }

        /// <summary>Light sandstone-grey paving, stones about 40 x 40 cm in staggered rows.</summary>
        static Texture2D PavingTex(string folder)
        {
            const int n = 512, rows = 8, cols = 8;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int row = y * rows / n;
                    float sx = x + (row % 2 == 0 ? 0 : n / cols / 2);
                    int col = (int)(sx * cols / n) % cols;
                    float fx = (sx * cols / n) % 1f, fy = (y * rows / (float)n) % 1f;
                    float edge = Mathf.Min(Mathf.Min(fx, 1 - fx), Mathf.Min(fy, 1 - fy));
                    float stone = 0.80f + 0.12f * (Hash(col, row, 64, 3) - 0.5f) + 0.10f * (Fbm(x, y, n, 16, 5) - 0.5f);
                    float joint = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 0.06f));
                    float v = Mathf.Lerp(0.45f, stone, joint);
                    px[y * n + x] = new Color(v * 0.97f, v * 0.95f, v * 0.90f, 1f);
                }
            return Save(folder, "Pflaster", px, n);
        }

        static Texture2D GrassTex(string folder)
        {
            const int n = 512;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float f = Fbm(x, y, n, 8, 11);
                    float blades = Hash(x, y, n, 13);
                    float v = 0.55f + 0.35f * (f - 0.5f) + 0.25f * (blades - 0.5f);
                    px[y * n + x] = new Color(0.36f * v, 0.55f * v, 0.22f * v, 1f);
                }
            return Save(folder, "Gras", px, n);
        }

        static Texture2D AsphaltTex(string folder)
        {
            const int n = 512;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float f = Fbm(x, y, n, 4, 21);
                    float grain = Hash(x, y, n, 23);
                    float v = 0.30f + 0.10f * (f - 0.5f) + 0.12f * (grain - 0.5f);
                    px[y * n + x] = new Color(v, v, v * 1.02f, 1f);
                }
            return Save(folder, "Asphalt", px, n);
        }
    }
}
