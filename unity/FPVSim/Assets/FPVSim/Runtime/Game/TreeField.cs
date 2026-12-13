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
            ready = Build();
            if (ready) terrain.drawTreesAndFoliage = false;
        }

        void OnDisable()
        {
            if (terrain != null) terrain.drawTreesAndFoliage = true;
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
