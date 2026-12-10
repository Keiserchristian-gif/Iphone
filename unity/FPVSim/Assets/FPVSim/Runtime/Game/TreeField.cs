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
        Mesh nearMesh, farMesh;
        Material[][] nearMats;   // per colour variant, per submesh
        Material[] farMats;
        // leaf tints: the same species looks different in sun, shade and age, so three greens break up the canopy
        static readonly Color[] LeafTint = { new Color(1f, 1f, 1f), new Color(0.82f, 0.95f, 0.78f), new Color(1.18f, 1.12f, 0.85f) };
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

            nearMesh = mf.sharedMesh;
            var src = mr.sharedMaterials;
            nearMats = new Material[LeafTint.Length][];
            farMats = new Material[LeafTint.Length];
            for (int v = 0; v < LeafTint.Length; v++)
            {
                nearMats[v] = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    // the last material is the crown; the trunk is shared
                    if (i < src.Length - 1 && v > 0) { nearMats[v][i] = nearMats[0][i]; continue; }
                    var m = new Material(src[i]) { enableInstancing = true };
                    if (i == src.Length - 1 && m.HasProperty("_BaseColor"))
                        m.SetColor("_BaseColor", m.GetColor("_BaseColor") * LeafTint[v]);
                    nearMats[v][i] = m;
                }
                farMats[v] = nearMats[v][src.Length - 1];
            }
            farMesh = CrownMesh(nearMesh.subMeshCount > 1 ? nearMesh.GetSubMesh(nearMesh.subMeshCount - 1).bounds : nearMesh.bounds);

            var prefabMatrix = mf.transform.localToWorldMatrix;
            var size = data.size;
            var origin = terrain.transform.position;
            var lists = new Dictionary<Vector3Int, List<Matrix4x4>>();
            int idx = 0;
            foreach (var inst in data.treeInstances)
            {
                int variant = (int)((uint)(idx++ * 2654435761u) >> 28) % LeafTint.Length;
                var p = origin + Vector3.Scale(inst.position, size);
                var m = Matrix4x4.TRS(p, Quaternion.Euler(0f, inst.rotation * Mathf.Rad2Deg, 0f),
                                      new Vector3(inst.widthScale, inst.heightScale, inst.widthScale)) * prefabMatrix;
                var key = new Vector3Int(Mathf.FloorToInt(p.x / CellSize), variant, Mathf.FloorToInt(p.z / CellSize));
                if (!lists.TryGetValue(key, out var l)) lists[key] = l = new List<Matrix4x4>();
                l.Add(m);
            }
            var meshBounds = nearMesh.bounds;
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
                    var mats = nearMats[c.variant];
                    for (int s = 0; s < nearMesh.subMeshCount && s < mats.Length; s++)
                        Draw(nearMesh, s, mats[s], c, mode);
                }
                else Draw(farMesh, 0, farMats[c.variant], c, mode);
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

        /// <summary>A 12-triangle crown (squashed octahedron with a waist) that fills the same box as the real crown.</summary>
        static Mesh CrownMesh(Bounds b)
        {
            var c = b.center; var e = b.extents;
            var top = c + Vector3.up * e.y;
            var bottom = c - Vector3.up * e.y;
            var ring = new Vector3[6];
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                ring[k] = c + new Vector3(Mathf.Cos(a) * e.x, -0.1f * e.y, Mathf.Sin(a) * e.z);
            }
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            void Tri(Vector3 a0, Vector3 a1, Vector3 a2)
            {
                var nn = Vector3.Cross(a1 - a0, a2 - a0).normalized;
                if (Vector3.Dot(nn, (a0 + a1 + a2) / 3f - c) < 0f) { var tmp = a1; a1 = a2; a2 = tmp; nn = -nn; }
                int i = v.Count; v.Add(a0); v.Add(a1); v.Add(a2); n.Add(nn); n.Add(nn); n.Add(nn); t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }
            for (int k = 0; k < 6; k++)
            {
                Tri(top, ring[k], ring[(k + 1) % 6]);
                Tri(bottom, ring[(k + 1) % 6], ring[k]);
            }
            var m = new Mesh { name = "BaumFern" };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
