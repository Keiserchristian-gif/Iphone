using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using FPVSim.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Import step for the streets (tools/citypipeline/streets.py): ground surfaces per 256 m tile (carriageways,
    /// car parks, pedestrian streets and squares, footpaths, raised pavements with granite kerbs, road markings),
    /// the bridges as closed meshes, and the street furniture (<see cref="StreetProps"/>). Everything has colliders.
    /// Textures: CC0 photo materials from ambientCG (Assets/FPVSim/Textures/CC0, see LIZENZ.txt there).
    /// Called by <see cref="CityImporter"/> before the traffic, which then drives on these surfaces.
    /// </summary>
    public static class StreetImporter
    {
        const string RootName = GroundProbe.StreetRoot, BridgeRootName = GroundProbe.BridgeRoot;
        const string Tex = "Assets/FPVSim/Textures/CC0";

        [Serializable] class TileInfo { public int i, j, verts, tris; }
        [Serializable] class BridgeInfo { public int k; public string name; public int verts, tris; public bool stone; }
        [Serializable] class StreetsFile { public string[] subs; public float road_lift, sidewalk_top; public TileInfo[] tiles; public BridgeInfo[] bridges; }

        /// <summary>Surface material per sub-mesh name: texture, metres per repeat, smoothness, tint.</summary>
        static readonly Dictionary<string, (string tex, float tile, float smooth, Color tint)> Surfaces = new Dictionary<string, (string, float, float, Color)>
        {
            { "asphalt",  ("Asphalt015",      3.0f, 0.18f, new Color(0.82f, 0.82f, 0.82f)) },
            { "sett",     ("PavingStones070", 1.6f, 0.22f, new Color(0.92f, 0.9f, 0.88f)) },
            { "paving",   ("PavingStones099", 2.0f, 0.2f,  new Color(0.95f, 0.93f, 0.9f)) },
            { "sidewalk", ("PavingStones109", 1.8f, 0.2f,  new Color(0.95f, 0.94f, 0.92f)) },
            { "kerb",     ("Granite002A",     1.2f, 0.3f,  new Color(0.78f, 0.78f, 0.78f)) },
            { "marking",  ("Asphalt015",      3.0f, 0.3f,  new Color(0.86f, 0.86f, 0.84f)) },
            { "concrete", ("Concrete034",     3.0f, 0.15f, new Color(0.88f, 0.87f, 0.85f)) },
            { "stone",    ("Granite005A",     2.2f, 0.15f, new Color(0.86f, 0.74f, 0.64f)) },
            { "square",   ("PavingStones151", 3.5f, 0.22f, new Color(0.95f, 0.93f, 0.9f)) },
            { "gravel",   ("Gravel022",       1.5f, 0.1f,  new Color(0.95f, 0.92f, 0.86f)) },
            { "metal",    (null,              1f,   0.45f, new Color(0.2f, 0.21f, 0.22f)) },
        };

        public static void Build(string dir, string gen)
        {
            string path = Path.Combine(dir, "streets.json");
            if (!File.Exists(path)) { Debug.Log("FPV Sim: keine Straßendaten (streets.py)"); return; }
            string json = File.ReadAllText(path);
            var info = JsonUtility.FromJson<StreetsFile>(json);
            var mats = new Material[info.subs.Length];
            var macro = MacroNoise(gen);
            for (int s = 0; s < mats.Length; s++) mats[s] = SurfaceMaterial(info.subs[s], gen, macro);

            var root = new GameObject(RootName).transform;
            int tris = 0;
            foreach (var t in info.tiles)
            {
                var mesh = CityImporter.ReadCityMesh(Path.Combine(dir, $"street_{t.i}_{t.j}.citymesh"));
                if (mesh == null) continue;
                mesh.name = $"Strasse_{t.i}_{t.j}";
                AssetDatabase.CreateAsset(mesh, $"{gen}/{mesh.name}.asset");
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = ShadowCastingMode.Off;      // flat: kerbs are 14 cm high
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
                tris += t.tris;
            }
            root.gameObject.isStatic = true;

            var broot = new GameObject(BridgeRootName).transform;
            if (info.bridges != null)
                foreach (var b in info.bridges)
                {
                    var mesh = CityImporter.ReadCityMesh(Path.Combine(dir, $"bridge_{b.k}.citymesh"));
                    if (mesh == null) continue;
                    mesh.name = $"Bruecke_{b.k}";
                    AssetDatabase.CreateAsset(mesh, $"{gen}/{mesh.name}.asset");
                    var go = new GameObject(b.name);
                    go.transform.SetParent(broot, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    go.isStatic = true;
                }
            broot.gameObject.isStatic = true;
            Physics.SyncTransforms();
            Debug.Log($"FPV Sim: Straßen – {info.tiles.Length} Kacheln, {tris} Dreiecke, {broot.childCount} Brücken");

            BuildProps(json, gen, root, broot);
        }

        // ------------------------------------------------------------------ street furniture

        static void BuildProps(string json, string gen, Transform streets, Transform bridges)
        {
            var rows = ParseRows(json, "props");
            if (rows.Count == 0) return;
            var root = new GameObject("Stadtmöbel");
            var sp = root.AddComponent<StreetProps>();
            sp.materials = PropMaterials(gen);
            var data = new List<float>(rows.Count * 5);
            var cols = new (Vector3 size, Vector3 centre)[StreetProps.KindCount][];
            for (int k = 0; k < cols.Length; k++) cols[k] = StreetProps.Colliders((StreetProps.Kind)k);
            int n = 0, onDeck = 0;
            foreach (var r in rows)
            {
                if (r.Length < 4) continue;
                int kind = Mathf.Clamp((int)r[0], 0, StreetProps.KindCount - 1);
                float x = r[1], z = r[2], yaw = r[3];
                bool deck = r.Length > 4 && r[4] > 0.5f;
                GroundProbe.SurfaceHeight(x, z, deck, out float y);
                if (deck) onDeck++;
                data.Add(x); data.Add(y); data.Add(z); data.Add(yaw); data.Add(kind);
                var go = new GameObject(((StreetProps.Kind)kind).ToString());
                go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f));
                foreach (var (size, centre) in cols[kind])
                {
                    var bc = go.AddComponent<BoxCollider>();
                    bc.size = size; bc.center = centre;
                }
                go.isStatic = true;
                n++;
            }
            sp.props = data.ToArray();
            root.isStatic = true;
            Debug.Log($"FPV Sim: {n} Stadtmöbel ({onDeck} auf Brücken)");
        }

        static Material[] PropMaterials(string gen)
        {
            var m = new Material[StreetProps.SlotCount];
            m[StreetProps.Anthracite] = Mat(gen, "Moebel_Anthrazit", new Color(0.15f, 0.16f, 0.17f), 0.45f);
            m[StreetProps.Galvanised] = Mat(gen, "Moebel_Verzinkt", new Color(0.58f, 0.6f, 0.61f), 0.55f, metallic: 0.6f);
            m[StreetProps.Wood] = Mat(gen, "Moebel_Holz", new Color(0.46f, 0.31f, 0.18f), 0.25f);
            m[StreetProps.LampGlass] = Mat(gen, "Moebel_Leuchte", new Color(0.92f, 0.9f, 0.82f), 0.8f, emission: new Color(0.35f, 0.32f, 0.25f));
            m[StreetProps.RedLight] = Mat(gen, "Ampel_Rot", new Color(0.9f, 0.08f, 0.04f), 0.8f, emission: new Color(3.5f, 0.25f, 0.1f));
            m[StreetProps.GreenLight] = Mat(gen, "Ampel_Gruen", new Color(0.1f, 0.85f, 0.35f), 0.8f, emission: new Color(0.2f, 3.0f, 0.9f));
            m[StreetProps.SignWhite] = Mat(gen, "Schild_Weiss", new Color(0.9f, 0.9f, 0.88f), 0.5f);
            m[StreetProps.SignRed] = Mat(gen, "Schild_Rot", new Color(0.72f, 0.05f, 0.06f), 0.5f);
            m[StreetProps.SignBlue] = Mat(gen, "Schild_Blau", new Color(0.04f, 0.22f, 0.6f), 0.5f);
            m[StreetProps.Yellow] = Mat(gen, "Schild_Gelb", new Color(0.95f, 0.78f, 0.08f), 0.5f);
            m[StreetProps.DarkLens] = Mat(gen, "Ampel_Aus", new Color(0.05f, 0.05f, 0.05f), 0.85f);
            m[StreetProps.CabinetGrey] = Mat(gen, "Moebel_Kasten", new Color(0.72f, 0.72f, 0.66f), 0.35f);
            m[StreetProps.Poster] = Mat(gen, "Litfass_Plakate", Color.white, 0.25f, tex: PosterTexture(gen));
            m[StreetProps.ShelterGlass] = GlassMat(gen);
            return m;
        }

        static Material Mat(string gen, string name, Color c, float smooth, float metallic = 0f, Color? emission = null, Texture2D tex = null)
        {
            var m = SceneBuilder.SaveMat(name, c, smooth, tex, null, gen);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material GlassMat(string gen)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(0.7f, 0.8f, 0.85f, 0.28f));
            m.SetFloat("_Smoothness", 0.92f);
            m.SetFloat("_Surface", 1f);   // transparent
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, $"{gen}/Moebel_Glas.mat");
            return m;
        }

        /// <summary>Posters on the advertising columns: coloured blocks, no readable text.</summary>
        static Texture2D PosterTexture(string gen)
        {
            const int W = 256, H = 128;
            var px = new Color32[W * H];
            var rnd = new System.Random(12);
            Color[] pal = { new Color(0.85f, 0.2f, 0.15f), new Color(0.95f, 0.8f, 0.2f), new Color(0.15f, 0.35f, 0.7f),
                            new Color(0.95f, 0.95f, 0.92f), new Color(0.2f, 0.6f, 0.35f), new Color(0.1f, 0.1f, 0.12f) };
            int cols = 6;
            for (int c = 0; c < cols; c++)
            {
                Color bg = pal[rnd.Next(pal.Length)], fg = pal[rnd.Next(pal.Length)];
                int x0 = c * W / cols, x1 = (c + 1) * W / cols;
                int band = rnd.Next(20, 60), b0 = rnd.Next(10, H - band - 10);
                for (int y = 0; y < H; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        bool edge = x - x0 < 2;
                        Color col = edge ? new Color(0.9f, 0.9f, 0.88f) : (y >= b0 && y < b0 + band && x > x0 + 4 && x < x1 - 4 ? fg : bg);
                        px[y * W + x] = col;
                    }
            }
            string p = $"{gen}/Litfass_Plakate.png";
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            t.SetPixels32(px); t.Apply();
            File.WriteAllBytes(p, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(p);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        // ------------------------------------------------------------------ surface materials

        static Material SurfaceMaterial(string sub, string gen, Texture2D macro)
        {
            if (!Surfaces.TryGetValue(sub, out var s)) s = (null, 1f, 0.3f, Color.gray);
            Texture2D albedo = null, normal = null;
            if (s.tex != null)
            {
                albedo = LoadCc0(s.tex + "_Color.jpg", false);
                normal = LoadCc0(s.tex + "_Normal.jpg", true);
            }
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Strasse_" + sub };
            // markings: plain white paint with the asphalt's grain in the normal map
            m.SetColor("_BaseColor", sub == "marking" ? new Color(0.86f, 0.86f, 0.84f) : s.tint);
            if (albedo != null && sub != "marking") m.SetTexture("_BaseMap", albedo);
            float k = 1f / s.tile;
            m.SetTextureScale("_BaseMap", new Vector2(k, k));
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", sub == "marking" ? 0.5f : 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Smoothness", s.smooth);
            m.SetFloat("_Metallic", 0f);
            if (macro != null && sub != "marking" && sub != "metal")
            {
                // big soft stains so the repeat of the photo texture is not visible from the air
                m.SetTexture("_DetailAlbedoMap", macro);
                float rel = s.tile / 29f;                    // detail UVs are relative to the base tiling
                m.SetTextureScale("_DetailAlbedoMap", new Vector2(rel, rel));
                m.SetFloat("_DetailAlbedoMapScale", 1f);
                m.EnableKeyword("_DETAIL_MULX2");
            }
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, $"{gen}/Strasse_{sub}.mat");
            return m;
        }

        internal static Texture2D LoadCc0(string file, bool normal)
        {
            string p = $"{Tex}/{file}";
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null) { Debug.LogWarning("FPV Sim: Textur fehlt: " + p); return null; }
            bool dirty = false;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != type) { imp.textureType = type; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (imp.anisoLevel != 8) { imp.anisoLevel = 8; dirty = true; }
            if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; dirty = true; }
            if (dirty) imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        /// <summary>Tileable soft noise around 0.5 (neutral for the x2 detail multiply): stains, wear, patches.</summary>
        static Texture2D MacroNoise(string gen)
        {
            string p = $"{gen}/Strasse_Flecken.png";
            const int N = 256;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float v = 0f, amp = 1f, tot = 0f;
                    for (int o = 0; o < 4; o++)
                    {
                        int per = 4 << o;
                        v += amp * ValueNoise(x * per / (float)N, y * per / (float)N, per, 31 + o);
                        tot += amp; amp *= 0.55f;
                    }
                    v /= tot;                                   // 0..1, mean 0.5
                    float f = 0.5f + (v - 0.5f) * 0.42f;        // about ±10 % brightness
                    byte b = (byte)Mathf.Clamp(f * 255f, 0, 255);
                    px[y * N + x] = new Color32(b, b, b, 255);
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
            t.SetPixels32(px); t.Apply();
            File.WriteAllBytes(p, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(p);
            var imp = (TextureImporter)AssetImporter.GetAtPath(p);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.sRGBTexture = false;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = Hash(x0, y0, period, seed), b = Hash(x0 + 1, y0, period, seed);
            float c = Hash(x0, y0 + 1, period, seed), d = Hash(x0 + 1, y0 + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period; y = ((y % period) + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
        }

        // ------------------------------------------------------------------ JSON rows

        /// <summary>The number rows of a "key": [[..],[..]] list (JsonUtility can't read nested arrays).</summary>
        public static List<float[]> ParseRows(string json, string key)
        {
            var result = new List<float[]>();
            int i = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (i < 0) return result;
            i = json.IndexOf('[', i);
            if (i < 0) return result;
            i++;
            int depth = 1;
            var num = new System.Text.StringBuilder();
            var cur = new List<float>();
            for (; i < json.Length && depth > 0; i++)
            {
                char ch = json[i];
                if (ch == '[') { depth++; cur.Clear(); }
                else if (ch == ']' || ch == ',')
                {
                    if (num.Length > 0) { cur.Add(float.Parse(num.ToString(), CultureInfo.InvariantCulture)); num.Clear(); }
                    if (ch == ']') { depth--; if (depth == 1 && cur.Count > 0) result.Add(cur.ToArray()); }
                }
                else if (!char.IsWhiteSpace(ch)) num.Append(ch);
            }
            return result;
        }
    }
}
