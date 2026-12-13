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

        /// <summary>
        /// How a surface is laid (Shaders/BodenForward.hlsl). tile = metres the scan covers in reality, mean = its mean
        /// brightness (linear), mix = no pattern, so a turned copy may be mixed in against the repeat.
        /// worn = a second scan that takes over in stretches (wornMean = its mean brightness: it is brought to the first
        /// scan's, so a stretch differs in grain and stains, not in tone), gloss = how much the gloss follows the brightness.
        /// </summary>
        internal class Surface
        {
            public string tex; public float tile, tileY, smooth, mean; public Color tint;
            public float bump = 1f;   // strength of the normal map (the plaza's grain is finer than its scan)
            public bool mix; public string worn; public float wornTile, wornAmount, wornMean, macro = 1f, gloss = 0.6f;
            public bool meshUv;     // upright faces take the mesh's uv (metres along the wall, height) instead of the world position
            public bool solid;      // a built thing metres high (monument, station): shaded by the ambient occlusion like a house
        }

        static readonly Dictionary<string, Surface> Surfaces = new Dictionary<string, Surface>
        {
            // carriageway: fine-grained asphalt that goes over into older, coarser, mottled asphalt and back
            { "asphalt",  new Surface { tex = "Asphalt015", tile = 2.2f, smooth = 0.20f, mean = 0.18f, tint = new Color(0.80f, 0.80f, 0.80f),
                                        mix = true, worn = "Asphalt031", wornTile = 3.1f, wornAmount = 0.85f, wornMean = 0.195f, gloss = 0.5f } },
            // old town lanes: grey setts with moss in the joints, 9 to 10 cm stones
            { "sett",     new Surface { tex = "PavingStones070", tile = 1.25f, smooth = 0.24f, mean = 0.25f, tint = new Color(0.90f, 0.89f, 0.87f) } },
            // pedestrian streets and paths: grey concrete pavers, 20 x 10 cm (the scan is 3.2 x 1.6 m)
            { "paving",   new Surface { tex = "PavingStones110", tile = 3.2f, tileY = 1.6f, smooth = 0.20f, mean = 0.19f, tint = new Color(1.22f, 1.19f, 1.10f), macro = 0.6f } },
            // pavements: concrete pavers, weathered, joints going green
            // (half of the large variation: at full strength a pavement had soft light and dark blots ten metres wide)
            { "sidewalk", new Surface { tex = "PavingStones108", tile = 2.4f, smooth = 0.18f, mean = 0.32f, tint = new Color(0.80f, 0.80f, 0.79f), macro = 0.5f } },
            { "kerb",     new Surface { tex = "Granite002A", tile = 1.2f, smooth = 0.28f, mean = 0.44f, tint = new Color(0.72f, 0.72f, 0.72f), mix = true, macro = 0.6f } },
            // road markings: the asphalt below, painted over (see SurfaceMaterial)
            { "marking",  new Surface { tex = "Asphalt015", tile = 2.2f, smooth = 0.20f, mean = 0.18f, tint = new Color(0.80f, 0.80f, 0.80f),
                                        mix = true, worn = "Asphalt031", wornTile = 3.1f, wornAmount = 0.85f, wornMean = 0.195f, gloss = 0.5f } },
            { "concrete", new Surface { tex = "Concrete034", tile = 3.0f, tileY = 1.5f, smooth = 0.15f, mean = 0.48f, tint = new Color(0.80f, 0.79f, 0.77f), mix = true, macro = 1.3f } },
            { "stone",    new Surface { tex = "Granite005A", tile = 2.2f, smooth = 0.15f, mean = 0.33f, tint = new Color(0.86f, 0.74f, 0.64f), mix = true } },
            // squares: small setts laid in fans, 5.4 m per scan as in reality
            { "square",   new Surface { tex = "PavingStones151", tile = 5.4f, smooth = 0.24f, mean = 0.16f, tint = new Color(1.0f, 0.99f, 0.98f), macro = 0.8f } },
            { "gravel",   new Surface { tex = "Gravel022", tile = 1.5f, smooth = 0.10f, mean = 0.20f, tint = new Color(0.95f, 0.92f, 0.86f), mix = true, gloss = 0.3f } },
            { "metal",    new Surface { tex = null, tile = 1f, smooth = 0.45f, mean = 1f, tint = new Color(0.2f, 0.21f, 0.22f), macro = 0f, gloss = 0f } },
            // quay walls (tools/citypipeline/quay.py): grey-brown ashlar in courses, darkened by the river; the scan is 2.4 m
            { "quay",     new Surface { tex = "Bricks008", tile = 2.4f, smooth = 0.12f, mean = 0.27f, tint = new Color(0.76f, 0.72f, 0.66f),
                                        macro = 1.4f, gloss = 0.4f, meshUv = true } },
            // coping stones on the quay's edge and the ledge at its foot: light granite slabs
            { "coping",   new Surface { tex = "Granite002A", tile = 1.2f, smooth = 0.22f, mean = 0.44f, tint = new Color(0.84f, 0.82f, 0.78f), mix = true, macro = 0.8f } },
            // the forecourt of the Deutsches Eck: a wide, even, nearly white water-bound surface (the scan is 6 m)
            // Evenly light (photos: nearly white, a touch warm, no darker bands): little of the large variation, and the
            // tint lifts the scan's grey-brown (linear 0.25, 0.23, 0.20) to a light limestone (0.38, 0.36, 0.32). More
            // than that is plain white in sunlight, without grain.
            // Round 3 (eck): a touch less white and more of the large variation and grain, so the gravel reads as gravel with
            // trodden, lighter and darker stretches, not as a smooth white sheet (photos deutsches_eck_01, _02: light grey, mottled)
            { "plaza",    new Surface { tex = "Gravel028", tile = 3.4f, smooth = 0.08f, mean = 0.26f, tint = new Color(1.32f, 1.33f, 1.36f), mix = true, macro = 0.45f, gloss = 0.2f, bump = 0.75f } },
            // the Deutsches Eck's quay walls at the water line (EckAnlage.cs): the same ashlar, wet, dark and green with algae
            { "eck_algen", new Surface { tex = "Bricks008", tile = 2.4f, smooth = 0.42f, mean = 0.27f, tint = new Color(0.30f, 0.33f, 0.24f),
                                        macro = 1.2f, gloss = 0.8f, meshUv = true } },
            // mown lawns (streets.py, lawn_surface): the terrain's grass scan, going over into the drier, mossy meadow
            { "lawn",     new Surface { tex = "Grass004", tile = 2.1f, smooth = 0.08f, mean = 0.136f, tint = new Color(1.0f, 1.01f, 0.96f),
                                        mix = true, worn = "Ground037", wornTile = 3.1f, wornAmount = 0.7f, wornMean = 0.21f, macro = 1.0f, gloss = 0.2f } },
            // the Kaiser-Wilhelm-Denkmal (Denkmal.cs): the quay's ashlar, weathered nearly black
            // (dark grey-brown, not black: at 0.56 the shaded front was one black block without courses or steps)
            { "denkmal",  new Surface { tex = "Bricks008", tile = 2.4f, smooth = 0.14f, mean = 0.27f, tint = new Color(0.64f, 0.60f, 0.55f), bump = 1.7f,
                                        macro = 1.4f, gloss = 0.4f, meshUv = true, solid = true } },
            // its stairs, the terrace's floor and the slab under the statue: long granite slabs, lighter than the walls
            // (photo deutsches_eck_02: the stairs are a mid grey-brown, about half again as light as the ashlar; at 0.60
            // they came out as dark as the walls)
            { "denkmal_stufen", new Surface { tex = "Granite002A", tile = 1.2f, smooth = 0.20f, mean = 0.44f, tint = new Color(1.02f, 0.97f, 0.89f),
                                        mix = true, macro = 0.9f, gloss = 0.4f, meshUv = true, solid = true } },
            // the cable car's stations (SeilbahnBuilder.cs): fair-faced concrete, and round them light sandy gravel
            // (photo seilbahn_04; the forecourt's water-bound scan with a warm tint)
            { "seilbahn_beton", new Surface { tex = "Concrete034", tile = 3.0f, tileY = 1.5f, smooth = 0.15f, mean = 0.48f, tint = new Color(0.74f, 0.73f, 0.71f),
                                        mix = true, macro = 1.0f, solid = true } },
            { "beton_dunkel", new Surface { tex = "Concrete034", tile = 3.0f, tileY = 1.5f, smooth = 0.12f, mean = 0.48f, tint = new Color(0.50f, 0.50f, 0.49f),
                                        mix = true, macro = 1.2f, solid = true } },
            { "seilbahn_kies", new Surface { tex = "Gravel028", tile = 6.0f, smooth = 0.08f, mean = 0.26f, tint = new Color(1.46f, 1.36f, 1.18f), mix = true, macro = 0.3f, gloss = 0.2f } },
            // playgrounds (PlaygroundImporter.cs): paving, play sand (fine, light), bare earth under the trees, rubber/EPDM fall protection
            { "spiel_pflaster", new Surface { tex = "PavingStones110", tile = 3.2f, tileY = 1.6f, smooth = 0.20f, mean = 0.19f, tint = new Color(1.22f, 1.19f, 1.10f), macro = 0.6f } },
            { "spiel_sand", new Surface { tex = "Ground101", tile = 1.6f, smooth = 0.04f, mean = 0.70f, tint = new Color(0.84f, 0.80f, 0.74f), mix = true, macro = 0.9f, gloss = 0.1f, bump = 1.3f } },
            { "spiel_erde", new Surface { tex = "Ground003", tile = 3.0f, smooth = 0.06f, mean = 0.20f, tint = new Color(0.80f, 0.82f, 0.74f), mix = true, gloss = 0.2f } },
            { "spiel_kies", new Surface { tex = "Gravel022", tile = 1.5f, smooth = 0.10f, mean = 0.20f, tint = new Color(0.95f, 0.92f, 0.86f), mix = true, gloss = 0.3f } },
            { "spiel_epdm", new Surface { tex = null, tile = 1f, smooth = 0.25f, mean = 1f, tint = new Color(0.04f, 0.30f, 0.30f), macro = 0.3f, gloss = 0f } },
            { "spiel_gummi", new Surface { tex = null, tile = 1f, smooth = 0.25f, mean = 1f, tint = new Color(0.36f, 0.09f, 0.07f), macro = 0.3f, gloss = 0f } },
            // more grounds for the other playgrounds and pitches (docs/spielplaetze/LISTE.md): lawn, bark mulch (dark brown earth scan),
            // asphalt courts, skate concrete, red tartan (rubber granulate) and artificial turf
            { "spiel_rasen", new Surface { tex = "Grass004", tile = 2.1f, smooth = 0.08f, mean = 0.136f, tint = new Color(1.0f, 1.01f, 0.96f),
                                        mix = true, worn = "Ground037", wornTile = 3.1f, wornAmount = 0.5f, wornMean = 0.21f, macro = 1.0f, gloss = 0.2f } },
            { "spiel_mulch", new Surface { tex = "Ground003", tile = 1.6f, smooth = 0.05f, mean = 0.20f, tint = new Color(0.78f, 0.56f, 0.38f), mix = true, macro = 0.4f, gloss = 0.1f } },
            { "spiel_asphalt", new Surface { tex = "Asphalt015", tile = 3.0f, smooth = 0.15f, mean = 0.2f, tint = new Color(0.95f, 0.95f, 0.95f), mix = true, macro = 0.8f, gloss = 0.3f } },
            { "spiel_beton", new Surface { tex = "Concrete034", tile = 3.0f, tileY = 1.5f, smooth = 0.2f, mean = 0.48f, tint = new Color(0.86f, 0.85f, 0.83f), mix = true, macro = 0.8f } },
            { "spiel_tartan", new Surface { tex = null, tile = 1f, smooth = 0.2f, mean = 1f, tint = new Color(0.42f, 0.11f, 0.08f), macro = 0.3f, gloss = 0f } },
            { "spiel_fallschutz", new Surface { tex = null, tile = 1f, smooth = 0.2f, mean = 1f, tint = new Color(0.13f, 0.13f, 0.14f), macro = 0.3f, gloss = 0f } },
            { "spiel_kunstrasen", new Surface { tex = "Grass004", tile = 1.6f, smooth = 0.12f, mean = 0.136f, tint = new Color(0.78f, 1.02f, 0.70f), macro = 0.2f, gloss = 0.1f } },
        };
        /// <summary>The look of a street surface, for the terrain: its ground beside a street is the same ground.</summary>
        internal static Surface Look(string name) => Surfaces[name];

        static readonly Color MarkingPaint = new Color(0.80f, 0.80f, 0.77f);

        public static void Build(string dir, string gen)
        {
            string path = Path.Combine(dir, "streets.json");
            if (!File.Exists(path)) { Debug.Log("FPV Sim: keine Straßendaten (streets.py)"); return; }
            string json = File.ReadAllText(path);
            var info = JsonUtility.FromJson<StreetsFile>(json);
            var mats = new Material[info.subs.Length];
            var macro = Noise(gen);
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

        internal static Material SurfaceMaterial(string sub, string gen, Texture2D noise)
        {
            // "<surface>_rim": the aprons at a surface's free edge, the same material drawn later (see below)
            bool rim = sub.EndsWith("_rim");
            string look = rim ? sub.Substring(0, sub.Length - 4) : sub;
            if (!Surfaces.TryGetValue(look, out var s)) s = new Surface { tile = 1f, smooth = 0.3f, mean = 1f, tint = Color.gray, macro = 0f, gloss = 0f };
            Texture2D albedo = null, normal = null, worn = null;
            if (s.tex != null)
            {
                albedo = LoadCc0(s.tex + "_Color.jpg", false);
                normal = LoadCc0(s.tex + "_Normal.jpg", true);
            }
            if (s.worn != null) worn = LoadCc0(s.worn + "_Color.jpg", false);
            var boden = Shader.Find("FPVSim/Boden");
            var m = new Material(boden != null ? boden : Shader.Find("Universal Render Pipeline/Lit")) { name = "Strasse_" + sub };
            m.SetColor("_BaseColor", s.tint);
            if (albedo != null) m.SetTexture("_BaseMap", albedo);
            float k = 1f / s.tile;
            m.SetTextureScale("_BaseMap", new Vector2(k, s.tileY > 0f ? 1f / s.tileY : k));
            if (normal != null) m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", normal != null ? s.bump : 0f);
            m.SetFloat("_Smoothness", s.smooth);
            m.SetFloat("_Metallic", 0f);
            if (boden != null)
            {
                // Lit's properties with the meanings of BodenForward.hlsl
                m.SetFloat("_Cutoff", albedo != null ? s.mean : 1f);
                m.SetFloat("_Parallax", s.mix && albedo != null ? 1f : 0f);
                m.SetFloat("_OcclusionStrength", s.macro);
                m.SetFloat("_ClearCoatMask", s.gloss);
                m.SetFloat("_ClearCoatSmoothness", s.meshUv ? 1f : 0f);
                if (noise != null) m.SetTexture("_NoiseMap", noise);
                if (worn != null)
                {
                    m.SetTexture("_WornMap", worn);
                    m.SetTextureScale("_DetailAlbedoMap", new Vector2(1f / s.wornTile, 1f / s.wornTile));
                }
                m.SetFloat("_DetailAlbedoMapScale", worn != null ? s.wornAmount : 0f);
                m.SetFloat("_DetailNormalMapScale", worn != null && s.wornMean > 0f ? s.mean / s.wornMean : 1f);
                var paint = MarkingPaint; paint.a = sub == "marking" ? 0.85f : 0f;
                m.SetColor("_EmissionColor", paint);
            }
            else if (sub == "marking") { m.SetColor("_BaseColor", MarkingPaint); m.SetTexture("_BaseMap", null); }
            // Every street surface is drawn right after the ambient occlusion pass instead of before it (still opaque,
            // still writing depth). That pass works on the half-size depth image and darkens whatever stands in a
            // crease, sunlight included. The surfaces lie 8 to 22 cm above the terrain, so for the pass each one ended
            // in a step: it painted a black, dashed line along every free edge of a path, a car park or a lawn, a
            // stepped band along every kerb and notches into the pavement beside it. With only kerbs and aprons
            // drawn late (as before) the line stayed on the surface's own rim and the apron showed as a lighter strip.
            // Now the pass sees the smooth terrain under the streets and nothing of them. The monument keeps its
            // shading in the pass: its stairs and recesses are metres deep, not centimetres.
            if (!s.solid) m.renderQueue = (int)RenderQueue.Transparent - 499;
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
            // 2048 where the file has it (Gravel028 covers 6 m: at 1024 a pixel is 6 mm and the grain is gone)
            if (imp.maxTextureSize != 2048) { imp.maxTextureSize = 2048; dirty = true; }
            if (dirty) imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        /// <summary>
        /// Four independent tileable soft noises (R, G, B, A), each spread over 0..1 around 0.5: where the worn scan
        /// takes over, where the turned copy is mixed in, lighter and darker stretches (BodenForward.hlsl).
        /// </summary>
        internal static Texture2D Noise(string gen)
        {
            if (noise == null || noiseGen != gen) { noise = MacroNoise(gen); noiseGen = gen; }
            return noise;
        }

        static Texture2D noise;
        static string noiseGen;

        static Texture2D MacroNoise(string gen)
        {
            string p = $"{gen}/Strasse_Flecken.png";
            const int N = 512;
            var px = new Color32[N * N];
            var ch = new byte[4];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    for (int c = 0; c < 4; c++)
                    {
                        // Gradient noise, read at a place that a second, slow noise pushes about. Value noise on a
                        // square lattice of three cells showed from above as a chequerboard of light and dark tiles
                        // (the lawn's two scans differ a lot in colour): its blots sit on the lattice and have its axes.
                        float ux = x / (float)N + 0.09f * (GradNoise(x * 2f / N, y * 2f / N, 2, 911 + c * 7) - 0.5f);
                        float uy = y / (float)N + 0.09f * (GradNoise(x * 2f / N, y * 2f / N, 2, 977 + c * 7) - 0.5f);
                        float v = 0f, amp = 1f, tot = 0f;
                        for (int o = 0; o < 5; o++)
                        {
                            int per = 4 << o;
                            v += amp * GradNoise(ux * per, uy * per, per, 31 + o + c * 53);
                            tot += amp; amp *= 0.55f;
                        }
                        v /= tot;                                    // 0..1, crowded around 0.5
                        ch[c] = (byte)Mathf.Clamp((0.5f + (v - 0.5f) * 2.8f) * 255f, 0, 255);
                    }
                    px[y * N + x] = new Color32(ch[0], ch[1], ch[2], ch[3]);
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
            t.SetPixels32(px); t.Apply();
            File.WriteAllBytes(p, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(p);
            var imp = (TextureImporter)AssetImporter.GetAtPath(p);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.sRGBTexture = false;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = false;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        /// <summary>Tileable gradient noise, about 0..1 around 0.5.</summary>
        static float GradNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f), v = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            float n00 = Grad(x0, y0, fx, fy, period, seed), n10 = Grad(x0 + 1, y0, fx - 1f, fy, period, seed);
            float n01 = Grad(x0, y0 + 1, fx, fy - 1f, period, seed), n11 = Grad(x0 + 1, y0 + 1, fx - 1f, fy - 1f, period, seed);
            return 0.5f + 0.7071f * Mathf.Lerp(Mathf.Lerp(n00, n10, u), Mathf.Lerp(n01, n11, u), v);
        }

        static float Grad(int ix, int iy, float dx, float dy, int period, int seed)
        {
            float a = Hash(ix, iy, period, seed) * 2f * Mathf.PI;
            return Mathf.Cos(a) * dx + Mathf.Sin(a) * dy;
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
