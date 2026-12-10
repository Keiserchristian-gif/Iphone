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

        class Cell
        {
            public Matrix4x4[] matrices;
            public Bounds bounds;
            public Vector3 center;
            public int variant;
        }

        Terrain terrain;
        readonly List<Cell> cells = new List<Cell>();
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
            new Color(0.32f, 0.28f, 0.24f), new Color(0.50f, 0.48f, 0.40f), new Color(0.29f, 0.24f, 0.20f), new Color(0.35f, 0.32f, 0.28f),
        };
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
            cells.Clear();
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
            mats = new Material[LeafTint.Length][];
            for (int v = 0; v < LeafTint.Length; v++)
            {
                meshes[v] = new Mesh[TreeMeshes.Levels];
                for (int l = 0; l < TreeMeshes.Levels; l++) meshes[v][l] = TreeMeshes.Level(v, 1000 + v * 17, l);
                mats[v] = new[] { Tinted(src[0], BarkColor[v]), Tinted(src[1], CoreColor * LeafTint[v]), Tinted(src[2], LeafTint[v]) };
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
            foreach (var kv in lists)
            {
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
                    cells.Add(new Cell { matrices = arr, bounds = b, center = b.center, variant = kv.Key.y });
                }
            }
            Debug.Log($"FPV Sim: Bäume gebündelt – {data.treeInstanceCount} Bäume in {cells.Count} Zellen");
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
            if (!ready || DebugOff) return;
            var cam = Camera.main;
            if (cam == null) return;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var camPos = cam.transform.position;
            float draw2 = (drawDistance + CellSize) * (drawDistance + CellSize);
            float shadow = shadowDistance + CellSize;

            foreach (var c in cells)
            {
                float d2 = (c.center - camPos).sqrMagnitude;
                if (d2 > draw2) continue;
                float d = Mathf.Sqrt(d2);
                bool visible = GeometryUtility.TestPlanesAABB(planes, c.bounds);
                bool shadows = d < shadow && !DebugNoShadows;
                if (!visible && !shadows) continue;
                var mode = !shadows ? ShadowCastingMode.Off : visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
                int level = d < cardDistance + CellSize ? 0 : d < nearDistance + CellSize ? 1 : d < midDistance + CellSize ? 2 : 3;
                var mesh = meshes[c.variant][level];
                var m = mats[c.variant];
                for (int s = 0; s < 3; s++) Draw(mesh, s, m[s], c, mode);
            }
        }

        static void Draw(Mesh mesh, int submesh, Material mat, Cell c, ShadowCastingMode mode)
        {
            var rp = new RenderParams(mat)
            {
                worldBounds = c.bounds,
                shadowCastingMode = mode,
                receiveShadows = true,
                lightProbeUsage = LightProbeUsage.Off,
            };
            Graphics.RenderMeshInstanced(rp, mesh, submesh, c.matrices);
        }
    }
}
