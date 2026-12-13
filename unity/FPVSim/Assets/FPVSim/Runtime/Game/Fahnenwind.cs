using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Flags in the wind (Deutsches Eck, made by Editor/EckAnlage.cs): one mesh for all cloths, each a grid of 14 x 7
    /// cells seen from both sides, its points moved every frame by a travelling wave that grows towards the fly, a little
    /// sag and gusts. Only near (700 m) and while seen; no allocations per frame.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public class Fahnenwind : MonoBehaviour
    {
        [Tooltip("Per flag: the top of the hoist on the pole (world)")]
        public Vector3[] anchors = new Vector3[0];
        [Tooltip("Per flag: its cell in the atlas (u0, v0 top, u1, v1 bottom)")]
        public Vector4[] cells = new Vector4[0];
        public float length = 2.5f, height = 1.5f;
        [Tooltip("Where the wind blows to (horizontal)")]
        public Vector3 wind = new Vector3(0.62f, 0f, 0.78f);

        const int Cols = 14, Rows = 7, PerSide = (Cols + 1) * (Rows + 1), PerFlag = PerSide * 2;
        const float Near = 700f;

        Mesh mesh;
        Vector3[] v, n;
        Renderer rend;
        Vector3 centre;

        void OnEnable() => Rebuild();

        void OnDisable()
        {
            if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
            mesh = null;
        }

        /// <summary>Makes the mesh for the current anchors and cells and lays the cloths out once.</summary>
        public void Rebuild()
        {
            if (anchors == null || anchors.Length == 0) return;
            int f = anchors.Length;
            if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
            mesh = new Mesh { name = "Fahnentuch" };
            mesh.MarkDynamic();
            v = new Vector3[f * PerFlag]; n = new Vector3[f * PerFlag];
            var uv = new Vector2[f * PerFlag];
            var t = new int[f * Cols * Rows * 12];
            int ti = 0;
            centre = Vector3.zero;
            for (int k = 0; k < f; k++)
            {
                centre += anchors[k] / f;
                var c = k < cells.Length ? cells[k] : new Vector4(0f, 1f, 1f, 0f);
                for (int side = 0; side < 2; side++)
                {
                    int b = k * PerFlag + side * PerSide;
                    for (int j = 0; j <= Rows; j++)
                        for (int i = 0; i <= Cols; i++)
                            uv[b + j * (Cols + 1) + i] = new Vector2(Mathf.Lerp(c.x, c.z, (float)i / Cols), Mathf.Lerp(c.y, c.w, (float)j / Rows));
                    for (int j = 0; j < Rows; j++)
                        for (int i = 0; i < Cols; i++)
                        {
                            int a = b + j * (Cols + 1) + i, bb = a + 1, cc = a + Cols + 1, d = cc + 1;
                            // front: Cross(c - a, b - a) is the normal of Shape (dv x du); the back the other way round
                            if (side == 0) { t[ti++] = a; t[ti++] = cc; t[ti++] = bb; t[ti++] = bb; t[ti++] = cc; t[ti++] = d; }
                            else { t[ti++] = a; t[ti++] = bb; t[ti++] = cc; t[ti++] = bb; t[ti++] = d; t[ti++] = cc; }
                        }
                }
            }
            Shape(0f);
            mesh.vertices = v; mesh.normals = n; mesh.uv = uv; mesh.triangles = t;
            mesh.bounds = new Bounds(transform.InverseTransformPoint(centre), Vector3.one * 400f);
            GetComponent<MeshFilter>().sharedMesh = mesh;
            rend = GetComponent<Renderer>();
        }

        void LateUpdate()
        {
            using var _g = GcProbe.Measure("Fahnenwind.LateUpdate");
            if (mesh == null || !Application.isPlaying) return;
            var cam = Camera.main;
            if (cam == null || (cam.transform.position - centre).sqrMagnitude > Near * Near) return;
            if (rend != null && !rend.isVisible) return;
            Shape(Time.time);
            mesh.SetVertices(v);
            mesh.SetNormals(n);
        }

        void Shape(float time)
        {
            var w = wind; w.y = 0f; w = w.sqrMagnitude > 1e-4f ? w.normalized : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, w);
            var inv = transform.worldToLocalMatrix;
            for (int k = 0; k < anchors.Length; k++)
            {
                float ph = k * 2.39f;
                float gust = 0.75f + 0.25f * Mathf.Sin(time * 0.41f + ph * 0.7f) + 0.1f * Mathf.Sin(time * 1.7f + ph);
                int b = k * PerFlag;
                for (int j = 0; j <= Rows; j++)
                {
                    float vv = (float)j / Rows;
                    for (int i = 0; i <= Cols; i++)
                    {
                        float u = (float)i / Cols;
                        float phase = u * 7.2f - time * 6.3f * (0.8f + 0.2f * gust) + ph + vv * 0.6f;
                        float amp = length * (0.015f + 0.085f * u * u) * (1.15f - 0.3f * gust);
                        float flutter = Mathf.Sin(phase) * amp + Mathf.Sin(phase * 2.3f + 1.1f) * amp * 0.25f * u;
                        // the cloth hangs a little when the wind drops; the fly is pulled in by the waves
                        float sag = (1.2f - gust) * 0.35f * u * u * length * (0.4f + 0.6f * vv);
                        float pull = 1f - 0.06f * u * (1f + Mathf.Cos(phase));
                        var p = anchors[k] + w * (0.05f + u * length * pull * (0.85f + 0.15f * gust)) - Vector3.up * (vv * height + sag) + side * flutter;
                        v[b + j * (Cols + 1) + i] = inv.MultiplyPoint3x4(p);
                    }
                }
                // normals from the neighbours, the back side the other way
                for (int j = 0; j <= Rows; j++)
                    for (int i = 0; i <= Cols; i++)
                    {
                        int a = b + j * (Cols + 1);
                        var du = v[a + Mathf.Min(Cols, i + 1)] - v[a + Mathf.Max(0, i - 1)];
                        var dv = v[b + Mathf.Min(Rows, j + 1) * (Cols + 1) + i] - v[b + Mathf.Max(0, j - 1) * (Cols + 1) + i];
                        var nn = Vector3.Cross(dv, du).normalized;
                        n[a + i] = nn;
                        v[a + i + PerSide] = v[a + i];
                        n[a + i + PerSide] = -nn;
                    }
            }
        }
    }
}
