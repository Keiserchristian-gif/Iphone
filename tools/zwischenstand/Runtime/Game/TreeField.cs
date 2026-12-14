using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.Game
{
    /// <summary>
    /// Draws the terrain's trees itself, GPU-instanced in 50 m cells, instead of letting the terrain draw each tree on
    /// its own: Koblenz has 22 680 trees and the terrain issued one draw call per tree and pass, which made the
    /// "Mittel" level CPU-bound at 25 fps. Cells close by use the full tree with all its sprays of leaves, further
    /// away two cheaper versions, and only cells within the shadow distance cast shadows (cells just outside the
    /// view still cast them, as shadow only).
    /// Collision is untouched: the terrain keeps its tree colliders, only its tree drawing is switched off.
    /// Runs in play mode and in the built app only.
    /// <para>New trees (tools/vegetation, <see cref="BaumBibliothek"/>): eight species in three variants each, at the
    /// sites of baumstandorte.bytes (single crowns from the surface model, species from OpenStreetMap or the setting),
    /// scaled to the measured height; LOD0 in 50 m cells, LOD1/LOD2 in 100 m blocks, impostors as static cards in
    /// 200 m blocks, all blending by distance in the shader. Their trunks and thick limbs collide (<see cref="BaumKollider"/>),
    /// the terrain's old tree colliders are switched off. If the new trees cannot be loaded, everything below runs as
    /// before. -dbgNeueBaeume 0 forces the old trees.</para>
    /// </summary>
    [DisallowMultipleComponent]
    public class TreeField : MonoBehaviour
    {
        public float drawDistance = 450f;
        public float nearDistance = 120f;     // middle version inside, far version outside
        public float shadowDistance = 140f;
        public float cardDistance = 90f;      // full tree with all its leaf cards inside
        public float midDistance = 450f;      // far version inside, the cheapest outside

        /// <summary>Test switches from the command line: -dbgTrees 0 draws none, -dbgTreeShadows 0 lets none cast shadows.</summary>
        static readonly bool DebugOff = Quality.DebugArg("-dbgTrees") == 0;
        static readonly bool DebugNoShadows = Quality.DebugArg("-dbgTreeShadows") == 0;
        static readonly bool DebugOldTrees = Quality.DebugArg("-dbgNeueBaeume") == 0;

        const float CellSize = 50f;
        const int BlockCells = 4;             // far away, 4 x 4 cells are drawn as one block
        const float BlockSize = CellSize * BlockCells;

        class Cell
        {
            public Matrix4x4[] matrices;
            public Bounds bounds;
            public Vector3 center;
            public int variant;
        }

        /// <summary>All trees of one variant in a 200 m square: one draw call when the whole square is far away.</summary>
        class Block
        {
            public readonly List<Cell> cells = new List<Cell>();
            public readonly List<Matrix4x4[]> chunks = new List<Matrix4x4[]>();   // all the cells' trees, at most 1000 each
            public Bounds bounds;
            public Vector3 center;
            public int variant;
        }

        Terrain terrain;
        readonly List<Block> blocks = new List<Block>();
        bool[][][] hasSubmesh;   // per variant, per level, per submesh: anything to draw?
        Mesh[][] meshes;         // per variant, per level of detail: each variant is its own tree shape
        Material[][] mats;       // per variant, per submesh: bark, crown cores, leaf cards
        // the leaf atlas carries the leaves' own colour; these tints only set lime, plane, chestnut and the narrow
        // tree a little apart, which breaks up the canopy
        static readonly Color[] LeafTint =
        {
            new Color(1.00f, 1.00f, 1.00f), new Color(1.07f, 1.03f, 0.92f), new Color(0.86f, 0.93f, 0.88f), new Color(0.93f, 1.00f, 1.04f),
        };
        // the cores' texture is grey: this is the colour of leaves in the crown's shade
        static readonly Color CoreColor = new Color(0.40f, 0.52f, 0.26f);
        static readonly Color[] BarkColor =
        {
            // tints of the bark scans, chosen so the bark reflects 10 to 15 % of the light (plane tree: a third).
            // With 2 to 6 % as before a trunk in the shade was a black silhouette.
            new Color(0.84f, 0.88f, 1.00f), new Color(0.66f, 0.66f, 0.68f), new Color(0.76f, 0.80f, 0.92f), new Color(0.80f, 0.85f, 0.98f),
        };
        const int PlaneVariant = 1;     // this variant wears the second bark (the material's _AltMap)
        readonly Plane[] planes = new Plane[6];
        bool ready;

        public static void InstallAll(float drawDistance, float nearDistance, float shadowDistance)
        {
            if (!Application.isPlaying) return;
            foreach (var t in Terrain.activeTerrains)
            {
                if (t == null || t.terrainData == null || t.terrainData.treeInstanceCount == 0) continue;
                var f = t.GetComponent<TreeField>() ?? t.gameObject.AddComponent<TreeField>();
                f.drawDistance = drawDistance;
                f.nearDistance = nearDistance;
                f.shadowDistance = shadowDistance;
                f.cardDistance = Mathf.Min(nearDistance * 0.5f, 70f);
                f.midDistance = Mathf.Max(nearDistance * 2.2f, 300f);
                // test switches: -dbgTreeCard m, -dbgTreeNear m
                if (Quality.DebugArg("-dbgTreeCard") >= 0) f.cardDistance = Quality.DebugArg("-dbgTreeCard");
                if (Quality.DebugArg("-dbgTreeNear") >= 0) f.nearDistance = Quality.DebugArg("-dbgTreeNear");
            }
        }

        void OnEnable()
        {
            terrain = GetComponent<Terrain>();
            newTrees = false;
            if (!DebugOldTrees)
            {
                try { newTrees = BuildNew(); }
                catch (System.Exception e) { Debug.LogWarning("FPV Sim: neue Bäume fehlgeschlagen, alte Bäume: " + e); newTrees = false; RestoreTreeColliders(); }
            }
            ready = newTrees || Build();
            if (ready) terrain.drawTreesAndFoliage = false;
        }

        void OnDisable()
        {
            if (terrain != null) terrain.drawTreesAndFoliage = true;
            if (colliders != null) colliders.enabled = false;
            if (newTrees) RestoreTreeColliders();
        }

        bool Build()
        {
            blocks.Clear();
            var data = terrain.terrainData;
            var protos = data.treePrototypes;
            if (protos.Length == 0 || protos[0].prefab == null) return false;
            var prefab = protos[0].prefab;
            var mf = prefab.GetComponentInChildren<MeshFilter>();
            var mr = prefab.GetComponentInChildren<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) return false;

            var src = mr.sharedMaterials;
            if (src.Length < 3 || src[0] == null || src[1] == null || src[2] == null) return false;
            meshes = new Mesh[LeafTint.Length][];
            hasSubmesh = new bool[LeafTint.Length][][];
            mats = new Material[LeafTint.Length][];
            for (int v = 0; v < LeafTint.Length; v++)
            {
                meshes[v] = new Mesh[TreeMeshes.Levels];
                for (int l = 0; l < TreeMeshes.Levels; l++) meshes[v][l] = TreeMeshes.Level(v, 1000 + v * 17, l);
                mats[v] = new[] { Tinted(src[0], BarkColor[v]), Tinted(src[1], CoreColor * LeafTint[v]), Tinted(src[2], LeafTint[v]) };
                if (v == 0 && Application.isPlaying)
                    for (int sm = 0; sm < 3; sm++) ShaderWarmup.Register(mats[v][sm], meshes[v][0], true, sm);
                if (v == PlaneVariant && src[0].HasProperty("_AltMap") && src[0].GetTexture("_AltMap") != null)
                {
                    mats[v][0].SetTexture("_BaseMap", src[0].GetTexture("_AltMap"));
                    if (src[0].GetTexture("_AltBump") != null) mats[v][0].SetTexture("_BumpMap", src[0].GetTexture("_AltBump"));
                }
                hasSubmesh[v] = new bool[TreeMeshes.Levels][];
                for (int l = 0; l < TreeMeshes.Levels; l++)
                {
                    hasSubmesh[v][l] = new bool[3];
                    for (int sm = 0; sm < 3; sm++) hasSubmesh[v][l][sm] = meshes[v][l].GetIndexCount(sm) > 0;
                }
            }

            var size = data.size;
            var origin = terrain.transform.position;
            var lists = new Dictionary<Vector3Int, List<Matrix4x4>>();
            int idx = 0;
            foreach (var inst in data.treeInstances)
            {
                int variant = (int)((uint)(idx++ * 2654435761u) >> 28) % LeafTint.Length;
                var p = origin + Vector3.Scale(inst.position, size);
                var m = Matrix4x4.TRS(p, Quaternion.Euler(0f, inst.rotation * Mathf.Rad2Deg, 0f),
                                      new Vector3(inst.widthScale, inst.heightScale, inst.widthScale));
                var key = new Vector3Int(Mathf.FloorToInt(p.x / CellSize), variant, Mathf.FloorToInt(p.z / CellSize));
                if (!lists.TryGetValue(key, out var l)) lists[key] = l = new List<Matrix4x4>();
                l.Add(m);
            }
            var meshBounds = meshes[0][0].bounds;
            for (int v = 1; v < meshes.Length; v++) meshBounds.Encapsulate(meshes[v][0].bounds);
            var blockOf = new Dictionary<Vector3Int, Block>();
            int cellCount = 0;
            foreach (var kv in lists)
            {
                var bkey = new Vector3Int(Mathf.FloorToInt((float)kv.Key.x / BlockCells), kv.Key.y, Mathf.FloorToInt((float)kv.Key.z / BlockCells));
                if (!blockOf.TryGetValue(bkey, out var block))
                {
                    blockOf[bkey] = block = new Block { variant = kv.Key.y };
                    blocks.Add(block);
                }
                // split very dense cells so a single call stays within the instancing limit
                for (int start = 0; start < kv.Value.Count; start += 1000)
                {
                    int n = Mathf.Min(1000, kv.Value.Count - start);
                    var arr = kv.Value.GetRange(start, n).ToArray();
                    var b = new Bounds(arr[0].MultiplyPoint3x4(meshBounds.center), Vector3.zero);
                    foreach (var m in arr)
                    {
                        var c = m.MultiplyPoint3x4(meshBounds.center);
                        var e = Vector3.Scale(meshBounds.extents, m.lossyScale);
                        b.Encapsulate(new Bounds(c, e * 2f));
                    }
                    block.cells.Add(new Cell { matrices = arr, bounds = b, center = b.center, variant = kv.Key.y });
                    cellCount++;
                }
            }
            foreach (var block in blocks)
            {
                var all = new List<Matrix4x4>();
                block.bounds = block.cells[0].bounds;
                foreach (var c in block.cells) { all.AddRange(c.matrices); block.bounds.Encapsulate(c.bounds); }
                block.center = block.bounds.center;
                for (int start = 0; start < all.Count; start += 1000)
                    block.chunks.Add(all.GetRange(start, Mathf.Min(1000, all.Count - start)).ToArray());
            }
            Debug.Log($"FPV Sim: Bäume gebündelt – {data.treeInstanceCount} Bäume in {cellCount} Zellen und {blocks.Count} Blöcken");
            return true;
        }

        static Material Tinted(Material src, Color tint)
        {
            var m = new Material(src) { enableInstancing = true };
            m.SetColor("_BaseColor", tint);
            return m;
        }

        void Update()
        {
            using var _g = GcProbe.Measure("TreeField.Update");
            if (!ready || DebugOff) return;
            if (newTrees)
            {
                try { UpdateNew(); }
                catch (System.Exception e)
                {
                    // never take the game down: back to the old trees
                    Debug.LogWarning("FPV Sim: neue Bäume abgeschaltet: " + e);
                    newTrees = false;
                    if (colliders != null) Destroy(colliders);
                    RestoreTreeColliders();
                    ready = Build();
                }
                return;
            }
            var cam = Camera.main;
            if (cam == null) return;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var camPos = cam.transform.position;
            float draw2 = (drawDistance + CellSize) * (drawDistance + CellSize);
            float shadow = shadowDistance + CellSize;

            int last = TreeMeshes.Levels - 1;
            foreach (var block in blocks)
            {
                // a block whose every tree is beyond the far level's start is one draw call with the cheapest tree
                float bd = Mathf.Sqrt(block.bounds.SqrDistance(camPos));
                if (bd > drawDistance + CellSize) continue;
                if (bd > midDistance + CellSize && bd > shadow)
                {
                    if (!GeometryUtility.TestPlanesAABB(planes, block.bounds)) continue;
                    foreach (var chunk in block.chunks)
                        Draw(meshes[block.variant][last], 2, mats[block.variant][2], chunk, block.bounds, ShadowCastingMode.Off);
                    continue;
                }
                foreach (var c in block.cells)
                {
                    float d2 = (c.center - camPos).sqrMagnitude;
                    if (d2 > draw2) continue;
                    float d = Mathf.Sqrt(d2);
                    bool visible = GeometryUtility.TestPlanesAABB(planes, c.bounds);
                    bool shadows = d < shadow && !DebugNoShadows;
                    if (!visible && !shadows) continue;
                    var mode = !shadows ? ShadowCastingMode.Off : visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
                    int level = d < cardDistance + CellSize ? 0 : d < nearDistance + CellSize ? 1 : d < midDistance + CellSize ? 2 : last;
                    var mesh = meshes[c.variant][level];
                    var m = mats[c.variant];
                    var has = hasSubmesh[c.variant][level];
                    for (int s = 0; s < 3; s++)
                        if (has[s]) Draw(mesh, s, m[s], c.matrices, c.bounds, mode);
                }
            }
        }

        // ------------------------------------------------------------------ new trees (tools/vegetation)
        bool newTrees;
        BaumKollider colliders;
        const float NearCell = 50f, MidCell = 100f, FarCell = 200f;

        /// <summary>Instances of one tree type in one cell or block.</summary>
        class Group
        {
            public int type;
            public Matrix4x4[][] chunks;
            public Bounds bounds;
        }

        readonly List<Group> nearGroups = new List<Group>();
        readonly List<Group> midGroups = new List<Group>();
        readonly List<(Mesh mesh, Bounds bounds)> farBlocks = new List<(Mesh, Bounds)>();
        MaterialPropertyBlock[][] typeProps;     // per type, per level (_TreeTop, _LodRange)
        MaterialPropertyBlock farProps;
        readonly float[] ends = new float[4];
        /// <summary>Trees standing in the new set (for tests and the benchmark report).</summary>
        public int NewTreeCount { get; private set; }

        /// <summary>One tree of the new set: position on the ground, rotation, scale, type.</summary>
        public struct Site { public Vector3 pos; public float rot, sxz, sy; public int type; }
        public Site[] Sites { get; private set; }

        bool BuildNew()
        {
            if (!BaumBibliothek.Load()) return false;
            var data = terrain.terrainData;
            var origin = terrain.transform.position;
            var size = data.size;
            // where the terrain has its trees, the city allows trees: the importer left none in the monument, the
            // cable car stations, on the playground devices. A new tree needs an old one within 8 m.
            var allowed = new HashSet<long>();
            foreach (var inst in data.treeInstances)
            {
                var p = origin + Vector3.Scale(inst.position, size);
                allowed.Add(Key8(p.x, p.z));
            }
            bool checkAllowed = allowed.Count > 0;
            var sites = new List<Site>();
            foreach (var t in BaumBibliothek.Sites)
            {
                if (t.X < origin.x || t.Z < origin.z || t.X > origin.x + size.x || t.Z > origin.z + size.z) continue;
                if (checkAllowed && !Allowed(allowed, t.X, t.Z)) continue;
                int type = BaumBibliothek.TypeOf(t.Species, t.Variant);
                if (type < 0) continue;
                var td = BaumBibliothek.Types[type].data;
                FPVSim.Core.Vegetation.Scale(td, t.Height, t.CrownRadius, out float sy, out float sxz);
                float y = terrain.SampleHeight(new Vector3(t.X, 0f, t.Z)) + origin.y - 0.08f;
                sites.Add(new Site { pos = new Vector3(t.X, y, t.Z), rot = t.Seed / 256f * Mathf.PI * 2f, sxz = sxz, sy = sy, type = type });
            }
            if (sites.Count == 0) return false;
            Sites = sites.ToArray();
            NewTreeCount = sites.Count;

            nearGroups.Clear(); midGroups.Clear(); farBlocks.Clear();
            Collect(sites, NearCell, nearGroups);
            Collect(sites, MidCell, midGroups);
            BuildImpostorBlocks(sites);

            int nt = BaumBibliothek.Types.Length;
            typeProps = new MaterialPropertyBlock[nt][];
            for (int i = 0; i < nt; i++)
            {
                typeProps[i] = new MaterialPropertyBlock[3];
                for (int l = 0; l < 3; l++)
                {
                    typeProps[i][l] = new MaterialPropertyBlock();
                    typeProps[i][l].SetFloat("_TreeTop", BaumBibliothek.Types[i].data.Top);
                }
            }
            farProps = new MaterialPropertyBlock();
            if (Application.isPlaying)
            {
                var t0 = BaumBibliothek.Types[0];
                ShaderWarmup.Register(BaumBibliothek.Bark[t0.data.Species], t0.lods[0], true, 0);
                ShaderWarmup.Register(BaumBibliothek.Leaves, t0.lods[0], true, 1);
            }

            colliders = GetComponent<BaumKollider>() ?? gameObject.AddComponent<BaumKollider>();
            colliders.Init(Sites);
            colliders.enabled = true;
            SwitchTerrainTreeColliders(false);
            Debug.Log($"FPV Sim: neue Bäume – {sites.Count} Bäume, {nearGroups.Count} Nahgruppen, {midGroups.Count} Mittelgruppen, {farBlocks.Count} Fernblöcke");
            return true;
        }

        static long Key8(float x, float z) => ((long)Mathf.FloorToInt(x / 8f) << 32) ^ (uint)Mathf.FloorToInt(z / 8f);

        static bool Allowed(HashSet<long> allowed, float x, float z)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    if (allowed.Contains(Key8(x + dx * 8f, z + dz * 8f))) return true;
            return false;
        }

        static Matrix4x4 MatrixOf(Site s) =>
            Matrix4x4.TRS(s.pos, Quaternion.Euler(0f, s.rot * Mathf.Rad2Deg, 0f), new Vector3(s.sxz, s.sy, s.sxz));

        static Bounds BoundsOf(Site s)
        {
            var td = BaumBibliothek.Types[s.type].data;
            float h = td.Top * s.sy, r = td.CrownRadius * s.sxz * 1.35f + 1f;
            return new Bounds(s.pos + Vector3.up * h * 0.5f, new Vector3(r * 2f, h * 1.1f + 1f, r * 2f));
        }

        static void Collect(List<Site> sites, float cell, List<Group> into)
        {
            var lists = new Dictionary<(int, int, int), List<Site>>();
            foreach (var s in sites)
            {
                var key = (Mathf.FloorToInt(s.pos.x / cell), Mathf.FloorToInt(s.pos.z / cell), s.type);
                if (!lists.TryGetValue(key, out var l)) lists[key] = l = new List<Site>();
                l.Add(s);
            }
            foreach (var kv in lists)
            {
                var g = new Group { type = kv.Key.Item3, bounds = BoundsOf(kv.Value[0]) };
                var chunks = new List<Matrix4x4[]>();
                for (int start = 0; start < kv.Value.Count; start += 1000)
                {
                    int n = Mathf.Min(1000, kv.Value.Count - start);
                    var arr = new Matrix4x4[n];
                    for (int i = 0; i < n; i++)
                    {
                        var s = kv.Value[start + i];
                        arr[i] = MatrixOf(s);
                        g.bounds.Encapsulate(BoundsOf(s));
                    }
                    chunks.Add(arr);
                }
                g.chunks = chunks.ToArray();
                into.Add(g);
            }
        }

        /// <summary>Far trees: one card per tree, all types of a 200 m block in one static mesh.</summary>
        void BuildImpostorBlocks(List<Site> sites)
        {
            if (BaumBibliothek.Impostor == null) return;
            var lists = new Dictionary<(int, int), List<Site>>();
            foreach (var s in sites)
            {
                var key = (Mathf.FloorToInt(s.pos.x / FarCell), Mathf.FloorToInt(s.pos.z / FarCell));
                if (!lists.TryGetValue(key, out var l)) lists[key] = l = new List<Site>();
                l.Add(s);
            }
            foreach (var kv in lists)
            {
                int n = kv.Value.Count;
                var v = new Vector3[n * 4]; var uv0 = new Vector2[n * 4]; var uv1 = new Vector2[n * 4]; var uv2 = new Vector4[n * 4];
                var tri = new int[n * 6];
                var b = BoundsOf(kv.Value[0]);
                for (int i = 0; i < n; i++)
                {
                    var s = kv.Value[i];
                    var td = BaumBibliothek.Types[s.type].data;
                    // the card is square in the rendering: its size follows the larger of the two scales
                    float S = td.ImpostorSize * Mathf.Max(s.sxz, s.sy), bottom = td.ImpostorBottom * s.sy;
                    float tint = FPVSim.Core.Vegetation.Hash(s.pos.x, s.pos.z, 3);
                    for (int k = 0; k < 4; k++)
                    {
                        v[i * 4 + k] = s.pos;
                        uv0[i * 4 + k] = new Vector2(k & 1, k >> 1);
                        uv1[i * 4 + k] = new Vector2(S, bottom);
                        uv2[i * 4 + k] = new Vector4(s.rot, td.ImpostorColumn, td.ImpostorRow, tint);
                    }
                    int o = i * 4;
                    tri[i * 6] = o; tri[i * 6 + 1] = o + 2; tri[i * 6 + 2] = o + 1;
                    tri[i * 6 + 3] = o + 1; tri[i * 6 + 4] = o + 2; tri[i * 6 + 5] = o + 3;
                    b.Encapsulate(BoundsOf(s));
                }
                var m = new Mesh { name = "Bäume fern", indexFormat = n * 4 > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v); m.SetUVs(0, uv0); m.SetUVs(1, uv1); m.SetUVs(2, uv2);
                m.SetTriangles(tri, 0, false);
                b.Expand(4f);
                m.bounds = b;
                m.UploadMeshData(true);
                farBlocks.Add((m, b));
            }
        }

        /// <summary>The terrain's own tree colliders stand where the old trees stood: off while the new trees collide.</summary>
        void SwitchTerrainTreeColliders(bool on)
        {
            var tc = GetComponent<TerrainCollider>();
            if (tc == null) return;
            // TerrainCollider.enableTreeColliders (Unity 2022.2 and later), by name so older references still compile
            var prop = typeof(TerrainCollider).GetProperty("enableTreeColliders");
            if (prop != null && prop.CanWrite) prop.SetValue(tc, on);
            else if (!on) Debug.LogWarning("FPV Sim: die Baumkollider des Geländes lassen sich nicht abschalten");
        }

        void RestoreTreeColliders() => SwitchTerrainTreeColliders(true);

        static Vector4 Range(int level, float[] e)
        {
            FPVSim.Core.Vegetation.LodRange(level, e, out float a, out float b, out float c, out float d);
            return new Vector4(a, b, c, d);
        }

        void UpdateNew()
        {
            SetWind();
            var cam = Camera.main;
            if (cam == null) return;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var camPos = cam.transform.position;
            // LOD0 up to the leaf-card distance, LOD1 to the near distance, LOD2 to the middle, impostors to the end
            ends[0] = Mathf.Max(25f, cardDistance);
            ends[1] = Mathf.Max(ends[0] + 20f, nearDistance);
            ends[2] = Mathf.Max(ends[1] + 40f, midDistance * 0.75f);
            ends[3] = Mathf.Max(ends[2] + 60f, drawDistance * 1.6f);   // impostors cost little: further than the old trees
            var ranges = new[] { Range(0, ends), Range(1, ends), Range(2, ends), Range(3, ends) };
            float shadow = shadowDistance;

            foreach (var g in nearGroups)
            {
                float dmin = Mathf.Sqrt(g.bounds.SqrDistance(camPos));
                if (dmin > ranges[0].w) continue;
                DrawGroup(g, 0, ranges[0], dmin, shadow);
            }
            foreach (var g in midGroups)
            {
                float dmin = Mathf.Sqrt(g.bounds.SqrDistance(camPos));
                float dmax = MaxDistance(g.bounds, camPos);
                if (dmin > ranges[2].w || dmax < ranges[1].x) continue;
                if (dmin <= ranges[1].w && dmax >= ranges[1].x) DrawGroup(g, 1, ranges[1], dmin, shadow);
                if (dmin <= ranges[2].w && dmax >= ranges[2].x) DrawGroup(g, 2, ranges[2], dmin, shadow);
            }
            if (BaumBibliothek.Impostor != null)
            {
                farProps.SetVector("_LodRange", ranges[3]);
                foreach (var (mesh, b) in farBlocks)
                {
                    float dmin = Mathf.Sqrt(b.SqrDistance(camPos));
                    if (dmin > ranges[3].w || MaxDistance(b, camPos) < ranges[3].x) continue;
                    if (!GeometryUtility.TestPlanesAABB(planes, b)) continue;
                    var rp = new RenderParams(BaumBibliothek.Impostor)
                    {
                        worldBounds = b, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true,
                        lightProbeUsage = LightProbeUsage.Off, matProps = farProps,
                    };
                    Graphics.RenderMesh(rp, mesh, 0, Matrix4x4.identity);
                }
            }
        }

        static float MaxDistance(Bounds b, Vector3 p)
        {
            var d = new Vector3(Mathf.Max(Mathf.Abs(p.x - b.min.x), Mathf.Abs(p.x - b.max.x)),
                                Mathf.Max(Mathf.Abs(p.y - b.min.y), Mathf.Abs(p.y - b.max.y)),
                                Mathf.Max(Mathf.Abs(p.z - b.min.z), Mathf.Abs(p.z - b.max.z)));
            return d.magnitude;
        }

        void DrawGroup(Group g, int level, Vector4 range, float dmin, float shadow)
        {
            bool visible = GeometryUtility.TestPlanesAABB(planes, g.bounds);
            bool shadows = dmin < shadow && !DebugNoShadows;
            if (!visible && !shadows) return;
            var mode = !shadows ? ShadowCastingMode.Off : visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            var typ = BaumBibliothek.Types[g.type];
            var props = typeProps[g.type][level];
            props.SetVector("_LodRange", range);
            var mesh = typ.lods[level];
            if (level == 0)
            {
                var bark = BaumBibliothek.Bark[typ.data.Species];
                foreach (var c in g.chunks)
                {
                    DrawProps(mesh, 0, bark, c, g.bounds, mode, props);
                    DrawProps(mesh, 1, BaumBibliothek.Leaves, c, g.bounds, mode, props);
                }
            }
            else
                foreach (var c in g.chunks) DrawProps(mesh, 1, BaumBibliothek.Leaves, c, g.bounds, mode, props);
        }

        static void DrawProps(Mesh mesh, int submesh, Material mat, Matrix4x4[] matrices, Bounds bounds, ShadowCastingMode mode, MaterialPropertyBlock props)
        {
            if (mesh.GetIndexCount(submesh) == 0) return;
            var rp = new RenderParams(mat)
            {
                worldBounds = bounds,
                shadowCastingMode = mode,
                receiveShadows = true,
                lightProbeUsage = LightProbeUsage.Off,
                matProps = props,
            };
            Graphics.RenderMeshInstanced(rp, mesh, submesh, matrices);
        }

        /// <summary>The wind for trees and plants (Shaders/BaumCommon.hlsl): from the weather if it runs, else a
        /// light breeze from west-southwest.</summary>
        public static void SetWind()
        {
            float ms = 3f, from = 250f, gust = 0f;
            var ts = TageszeitSteuerung.Instance;
            if (ts != null && ts.Wetter != null)
            {
                var w = ts.Wetter.jetzt;
                ms = w.windMs; from = w.windRichtung;
                gust = Mathf.Clamp(ts.Wetter.Boe(Time.time) / Mathf.Max(0.5f, ms) - 1f, 0f, 1.5f);
            }
            if (Quality.DebugArg("-dbgWind") >= 0) ms = Quality.DebugArg("-dbgWind");
            // the wind blows towards from + 180 degrees; Unity: x = east, z = north
            float to = (from + 180f) * Mathf.Deg2Rad;
            Shader.SetGlobalVector("_FPVWind", new Vector4(Mathf.Sin(to), gust, Mathf.Cos(to), Mathf.Clamp01(ms / 14f)));
        }

        static void Draw(Mesh mesh, int submesh, Material mat, Matrix4x4[] matrices, Bounds bounds, ShadowCastingMode mode)
        {
            var rp = new RenderParams(mat)
            {
                worldBounds = bounds,
                shadowCastingMode = mode,
                receiveShadows = true,
                lightProbeUsage = LightProbeUsage.Off,
            };
            Graphics.RenderMeshInstanced(rp, mesh, submesh, matrices);
        }
    }
}
