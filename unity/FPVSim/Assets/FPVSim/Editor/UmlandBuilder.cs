using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// The country around the city ("Umland"): about 8 x 8 km of real terrain with the aerial image on it, so the map
    /// does not end in empty sky. Data from tools/citypipeline/umland.py (umland.raw / umland_flat.raw / umland.jpg /
    /// umland.json): heights on a 16 m grid whose lines pass through the city terrain's edges. The cells under the
    /// city terrain are left out; along the seam both sides get a skirt so nobody looks under the ground.
    /// Plain meshes, not a second Unity Terrain: the game asks Terrain.activeTerrain for the city in many places.
    /// </summary>
    public static class UmlandBuilder
    {
        [Serializable]
        class Info { public float x0, z0, cell, hmin, hmax; public int nx, nz, city_i0, city_j0, city_cells; }

        const int Chunk = 64;            // cells per mesh chunk and side
        const float SkirtDepth = 5f;
        const float RiverDepth = 2f;     // river outside the city: this far under the water plane

        /// <returns>The Umland's rectangle in the world (x, z, width, depth), or null without data.</returns>
        public static Rect? Build(string dir, string folder, Terrain city, float riverSurface)
        {
            string jp = Path.Combine(dir, "umland.json");
            if (!File.Exists(jp) || !File.Exists(Path.Combine(dir, "umland.raw"))) return null;
            var u = JsonUtility.FromJson<Info>(File.ReadAllText(jp));
            int W = u.nx + 1, H = u.nz + 1;
            var raw = File.ReadAllBytes(Path.Combine(dir, "umland.raw"));
            var flat = File.ReadAllBytes(Path.Combine(dir, "umland_flat.raw"));
            if (raw.Length != W * H * 2 || flat.Length != W * H) { Debug.LogWarning("FPV Sim: Umland-Daten passen nicht zusammen"); return null; }

            int i0 = u.city_i0, j0 = u.city_j0, i1 = i0 + u.city_cells, j1 = j0 + u.city_cells;
            float cityY = city.transform.position.y;
            var h = new float[H, W];
            int nRiver = 0;
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    int k = j * W + i;
                    float y = u.hmin + (raw[2 * k] | (raw[2 * k + 1] << 8)) / 65535f * (u.hmax - u.hmin);
                    bool onCity = i >= i0 && i <= i1 && j >= j0 && j <= j1;
                    if (onCity)   // on the seam (and under the city): exactly the city terrain, river bed included
                        y = city.SampleHeight(new Vector3(u.x0 + i * u.cell, 0f, u.z0 + j * u.cell)) + cityY;
                    else if (y < riverSurface + 1.2f && flat[k] <= 10) { y = riverSurface - RiverDepth; nRiver++; }
                    h[j, i] = y;
                }

            // aerial image
            string texPath = folder + "/umland.jpg";
            File.Copy(Path.Combine(dir, "umland.jpg"), texPath, true);
            AssetDatabase.ImportAsset(texPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            ti.maxTextureSize = 8192;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.anisoLevel = 4;
            ti.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            var mat = SceneBuilder.SaveMat("Umland", Color.white, 0.05f, tex, Vector2.one, folder);

            var root = new GameObject("Umland");
            Vector3 P(int i, int j) => new Vector3(u.x0 + i * u.cell, h[j, i], u.z0 + j * u.cell);
            Vector2 UV(float x, float z) => new Vector2((x - u.x0) / (u.nx * u.cell), (z - u.z0) / (u.nz * u.cell));
            Vector3 N(int i, int j)
            {
                float dx = h[j, Mathf.Min(i + 1, W - 1)] - h[j, Mathf.Max(i - 1, 0)];
                float dz = h[Mathf.Min(j + 1, H - 1), i] - h[Mathf.Max(j - 1, 0), i];
                return new Vector3(-dx, 2f * u.cell, -dz).normalized;
            }

            int tris = 0, chunks = 0;
            for (int cj = 0; cj < u.nz; cj += Chunk)
                for (int ci = 0; ci < u.nx; ci += Chunk)
                {
                    int ni = Mathf.Min(Chunk, u.nx - ci), nj = Mathf.Min(Chunk, u.nz - cj);
                    var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
                    var id = new int[nj + 1, ni + 1];
                    for (int j = 0; j <= nj; j++)
                        for (int i = 0; i <= ni; i++)
                        {
                            id[j, i] = pos.Count;
                            var p = P(ci + i, cj + j);
                            pos.Add(p); nrm.Add(N(ci + i, cj + j)); uv.Add(UV(p.x, p.z));
                        }
                    for (int j = 0; j < nj; j++)
                        for (int i = 0; i < ni; i++)
                        {
                            int gi = ci + i, gj = cj + j;
                            if (gi >= i0 && gi < i1 && gj >= j0 && gj < j1) continue;   // under the city terrain
                            idx.Add(id[j, i]); idx.Add(id[j + 1, i]); idx.Add(id[j + 1, i + 1]);
                            idx.Add(id[j, i]); idx.Add(id[j + 1, i + 1]); idx.Add(id[j, i + 1]);
                        }
                    if (idx.Count == 0) continue;
                    tris += idx.Count / 3;
                    AddObject(root, folder, $"Umland_{ci / Chunk}_{cj / Chunk}", pos, nrm, uv, idx, mat, true);
                    chunks++;
                }

            // the seam around the city terrain: a wall under the city's edge (every 2 m, the terrain's own heights)
            // and one under the Umland's edge (its 16 m segments); double-sided
            {
                var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
                float xa = u.x0 + i0 * u.cell, xb = u.x0 + i1 * u.cell, za = u.z0 + j0 * u.cell, zb = u.z0 + j1 * u.cell;
                void Wall(Vector3 a, Vector3 b)
                {
                    Vector3 n = Vector3.Cross(b - a, Vector3.down).normalized;
                    int s = pos.Count;
                    foreach (var p in new[] { a, b, b + Vector3.down * SkirtDepth, a + Vector3.down * SkirtDepth })
                    { pos.Add(p); nrm.Add(n); uv.Add(UV(p.x, p.z)); }
                    idx.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3, s, s + 2, s + 1, s, s + 3, s + 2 });
                }
                float CityY(float x, float z) => city.SampleHeight(new Vector3(x, 0f, z)) + cityY + 0.03f;
                void Edge(Vector3 from, Vector3 to, float step, Func<float, float, float> height)
                {
                    int n = Mathf.Max(1, Mathf.RoundToInt((to - from).magnitude / step));
                    Vector3 prev = from; prev.y = height(prev.x, prev.z);
                    for (int k = 1; k <= n; k++)
                    {
                        Vector3 p = Vector3.Lerp(from, to, k / (float)n); p.y = height(p.x, p.z);
                        Wall(prev, p); prev = p;
                    }
                }
                // just inside the terrain, where SampleHeight is defined on all four sides
                const float In = 0.05f;
                var corners = new[] { new Vector3(xa + In, 0, za + In), new Vector3(xb - In, 0, za + In), new Vector3(xb - In, 0, zb - In), new Vector3(xa + In, 0, zb - In) };
                for (int c = 0; c < 4; c++)
                {
                    Edge(corners[c], corners[(c + 1) % 4], 2f, CityY);
                    Edge(corners[c], corners[(c + 1) % 4], u.cell, CityY);   // the Umland's straight segments between grid points
                }
                AddObject(root, folder, "Umland_Rand", pos, nrm, uv, idx, mat, false);
            }
            root.isStatic = true;
            foreach (Transform t in root.transform) t.gameObject.isStatic = true;
            Debug.Log($"FPV Sim: Umland – {u.nx * u.cell / 1000f:F1} x {u.nz * u.cell / 1000f:F1} km, {chunks} Kacheln, {tris} Dreiecke, " +
                      $"Fluss außerhalb der Stadt {100f * nRiver / (W * H):F1} % der Punkte");
            return new Rect(u.x0, u.z0, u.nx * u.cell, u.nz * u.cell);
        }

        static void AddObject(GameObject root, string folder, string name, List<Vector3> pos, List<Vector3> nrm, List<Vector2> uv,
                              List<int> idx, Material mat, bool collider)
        {
            var mesh = new Mesh { name = name, indexFormat = pos.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(pos); mesh.SetNormals(nrm); mesh.SetUVs(0, uv); mesh.SetTriangles(idx, 0);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, $"{folder}/{name}.asset");
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
