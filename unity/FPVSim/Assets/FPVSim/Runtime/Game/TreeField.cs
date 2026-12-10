using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.Game
{
    /// <summary>
    /// Draws the terrain's trees itself, GPU-instanced in 50 m cells, instead of letting the terrain draw each tree on
    /// its own: Koblenz has 22 680 trees and the terrain issued one draw call per tree and pass, which made the
    /// "Mittel" level CPU-bound at 25 fps. Near cells use the full tree, far cells a cheap crown, and only cells
    /// within the shadow distance cast shadows (cells just outside the view still cast them, as shadow only).
    /// Collision is untouched: the terrain keeps its tree colliders, only its tree drawing is switched off.
    /// Runs in play mode and in the built app only.
    /// </summary>
    [DisallowMultipleComponent]
    public class TreeField : MonoBehaviour
    {
        public float drawDistance = 450f;
        public float nearDistance = 120f;     // full tree inside, cheap crown outside
        public float shadowDistance = 140f;
        public float cardDistance = 90f;      // leaf cards (alpha-cut sprays on the crown's outline) inside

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
        Mesh[] nearMeshes, farMeshes;   // per variant: each variant is its own tree shape with its own leaf tint
        Material[][] nearMats;   // per variant, per submesh: bark, leaf clumps, leaf cards
        Material[] farMats;
        // leaf tints: lime, plane and chestnut look different in sun, shade and age; four greens break up the canopy
        static readonly Color[] LeafTint =
        {
            new Color(0.27f, 0.40f, 0.17f), new Color(0.22f, 0.36f, 0.16f), new Color(0.33f, 0.43f, 0.18f), new Color(0.25f, 0.38f, 0.21f),
        };
        // the leaf textures are grey (mean about 0.85): the tint gives the colour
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
                f.cardDistance = Mathf.Min(nearDistance, 70f);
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
            if (src.Length < 2) return false;
            nearMeshes = new Mesh[LeafTint.Length];
            farMeshes = new Mesh[LeafTint.Length];
            nearMats = new Material[LeafTint.Length][];
            farMats = new Material[LeafTint.Length];
            for (int v = 0; v < LeafTint.Length; v++)
            {
                nearMeshes[v] = TreeMeshes.Near(v, 1000 + v * 17);   // each variant has its own shape
                farMeshes[v] = TreeMeshes.Far(v, 1000 + v * 17);
                var barkMat = new Material(src[0]) { enableInstancing = true };
                barkMat.SetColor("_BaseColor", BarkColor[v]);
                var leaf = LeafMaterial(src[1], LeafTint[v]);
                var card = src.Length > 2 && src[2] != null ? LeafMaterial(src[2], LeafTint[v] * 0.95f) : null;
                nearMats[v] = card != null ? new[] { barkMat, leaf, card } : new[] { barkMat, leaf };
                farMats[v] = leaf;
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
            var meshBounds = nearMeshes[0].bounds;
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

        static Material LeafMaterial(Material src, Color tint)
        {
            var leaf = new Material(src) { enableInstancing = true };
            leaf.SetColor("_BaseColor", tint * 1.15f);
            leaf.SetFloat("_Smoothness", 0.12f);
            // a little self-light stands in for light shining through the leaves; without it the crowns'
            // undersides are near black from below, where an FPV pilot mostly sees them
            leaf.EnableKeyword("_EMISSION");
            leaf.SetColor("_EmissionColor", tint * 0.3f);
            leaf.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return leaf;
        }

        void Update()
        {
            if (!ready) return;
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
                bool shadows = d < shadow;
                if (!visible && !shadows) continue;
                var mode = !shadows ? ShadowCastingMode.Off : visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
                if (d < nearDistance + CellSize)
                {
                    var mesh = nearMeshes[c.variant];
                    var mats = nearMats[c.variant];
                    for (int s = 0; s < 2; s++) Draw(mesh, s, mats[s], c, mode);
                    // leaf cards: only close by, only when in view, and without shadows (the clumps cast those)
                    if (visible && d < cardDistance + CellSize && mesh.subMeshCount > 2 && mats.Length > 2)
                        Draw(mesh, 2, mats[2], c, ShadowCastingMode.Off);
                }
                else Draw(farMeshes[c.variant], 1, farMats[c.variant], c, mode);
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
