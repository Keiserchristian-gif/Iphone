using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// The Kaiser-Wilhelm-Denkmal at the Deutsches Eck, built from simple shapes. Position, heights and orientation come
    /// from the official surface model (DOM1) and the aerial image (DOP20, both LVermGeo RP); the terrain (DGM1) lacks it:
    ///   - terrace at 12 m and the stairs down to the plaza at 5 m (heights relative to 60 m a.s.l.). The elevation model
    ///     has both, but as terrain they were a heap with the aerial image smeared over it. The pipeline levels the ground
    ///     under them (streets.py, flatten_denkmal: same centre, yaw and arc as here), and BuildTerrace() builds them in stone
    ///   - statue centre (-55.5, -56), top of the statue 39.7 m, pedestal top about 25 m; the pedestal stands on a round
    ///     platform of about 13.4 m radius, its axis points north-east towards the forecourt and the tip (about 35 deg)
    ///   - the terrace ends to the south-west in a half-round retaining wall: centre (-59, -58), radius 33 m,
    ///     from 128 to 290 deg, top about 16.5 m
    /// The stone is granite ashlar, the statue is bronze with a green patina. One mesh collider.
    /// </summary>
    public static class Denkmal
    {
        static readonly Vector3 Centre = new Vector3(-55.5f, 0f, -56f);
        const float Yaw = 35f;              // the horse looks towards the forecourt and the Eck
        const float Terrace = 12f;
        const float PedestalTop = 25f;
        static readonly Vector3 ArcCentre = new Vector3(-59f, 0f, -58f);
        const float ArcR = 33f, ArcFrom = 128f, ArcTo = 290f;
        // the front, in the monument's own axes (x across, z along its axis towards the forecourt):
        // the terrace ends at TerraceFront; from there two flights beside the round bastion go down to a landing,
        // and one flight over the whole width from the landing to the plaza
        const float TerraceFront = 7.5f, LandingFront = 20.4f, StairFoot = 24f, StairHalf = 26.5f;
        const float Landing = 6.6f, Plaza = 4.75f, Deep = 3.0f;

        /// <summary>True where a tree trunk would stand inside the monument (the importer leaves those trees out).</summary>
        public static bool Covers(float x, float z)
        {
            float dc = new Vector2(x - Centre.x, z - Centre.z).magnitude;
            if (dc < 14f) return true;
            float da = new Vector2(x - ArcCentre.x, z - ArcCentre.z).magnitude;
            if (da < ArcR + 2f) return true;                                    // the terrace
            var l = Quaternion.Euler(0f, -Yaw, 0f) * new Vector3(x - Centre.x, 0f, z - Centre.z);
            if (Mathf.Abs(l.x) < StairHalf + 0.8f && l.z > -6f && l.z < StairFoot + 0.8f) return true;   // the stairs in front
            float ang = Mathf.Repeat(Mathf.Atan2(x - ArcCentre.x, z - ArcCentre.z) * Mathf.Rad2Deg, 360f);
            return Mathf.Abs(da - ArcR) < 2.5f && ang > ArcFrom - 3f && ang < ArcTo + 3f;
        }

        public static void Build(string folder)
        {
            var stone = new MeshB(); var bronze = new MeshB();
            var rot = Quaternion.Euler(0f, Yaw, 0f);
            var basePos = new Vector3(Centre.x, 0f, Centre.z);

            // ---------------- base: round platform in two steps, then the square plinth, reaching into the ground
            // (high enough to cover the terrain's mound of 13-16 m under the monument)
            // the round bastion between the two flights of stairs stands on the landing
            stone.Cylinder(basePos + Vector3.up * Deep, 13.4f, 8f - Deep, 64);
            stone.Cylinder(basePos + Vector3.up * 8f, 13.4f, 14.6f - 8f, 64);
            stone.Cylinder(basePos + Vector3.up * 8f, 12.7f, 15.4f - 8f, 64);
            stone.Box(basePos + Vector3.up * ((8f + 16f) * 0.5f), rot, new Vector3(17.5f, 16f - 8f, 17.5f));
            // stair block on the front face up to the pedestal
            for (int s = 0; s < 6; s++)
            {
                float h = 16f - (s + 1) * 0.43f;
                var c = basePos + rot * new Vector3(0f, 0f, 8.75f + s * 0.45f + 0.225f);
                stone.Box(new Vector3(c.x, (8f + h) * 0.5f, c.z), rot, new Vector3(7f, h - 8f, 0.45f));
            }

            // ---------------- pedestal: plinth, body with pilasters, cornice
            const float W = 10.6f, L = 14.6f;   // pedestal body, across and along the horse
            stone.Box(basePos + Vector3.up * 16.6f, rot, new Vector3(W + 1.8f, 1.2f, L + 1.8f));
            stone.Box(basePos + Vector3.up * 20.1f, rot, new Vector3(W, 5.8f, L));
            for (int k = 0; k < 4; k++)
            {
                var r2 = rot * Quaternion.Euler(0f, 90f * k, 0f);
                float half = (k % 2 == 0 ? L : W) * 0.5f, span = (k % 2 == 0 ? W : L) * 0.5f - 0.7f;
                foreach (float sx in new[] { -span, 0f, span })
                {
                    var p = basePos + r2 * new Vector3(sx, 0f, half + 0.25f) + Vector3.up * 20.1f;
                    stone.Box(p, r2, new Vector3(sx == 0f ? 3.2f : 1.4f, 5.8f, 0.5f));
                }
            }
            stone.Box(basePos + Vector3.up * 23.35f, rot, new Vector3(W + 1.2f, 0.7f, L + 1.2f));
            stone.Box(basePos + Vector3.up * 24.0f, rot, new Vector3(W + 0.4f, 0.6f, L + 0.4f));
            stone.Box(basePos + Vector3.up * 24.6f, rot, new Vector3(W - 1.0f, 0.6f, L - 1.0f));

            // ---------------- equestrian statue (bronze), 14.5 m tall, on a stone slab
            stone.Box(basePos + rot * new Vector3(0f, 0f, 0f) + Vector3.up * (PedestalTop + 0.42f), rot, new Vector3(5.6f, 0.84f, 10.2f) * 1.2f);
            Statue(bronze, basePos + Vector3.up * PedestalTop, rot, 1.2f);   // 1.2 x 11.5 m model + 25 m = 38.8 m (DOM: 39.7 with the spike)

            // ---------------- the terrace's half-round wall to the south-west
            TerraceWall(stone);
            // ---------------- the terrace itself and the stairs down to the plaza
            BuildTerrace(stone, basePos, rot);

            var mesh = new Mesh { name = "Denkmal", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            int baseCount = stone.v.Count;
            var verts = new List<Vector3>(stone.v); verts.AddRange(bronze.v);
            var nrm = new List<Vector3>(stone.n); nrm.AddRange(bronze.n);
            var uv = new List<Vector2>(stone.uv); uv.AddRange(bronze.uv);
            var bt = new List<int>(bronze.t.Count);
            foreach (int i in bronze.t) bt.Add(i + baseCount);
            mesh.SetVertices(verts); mesh.SetNormals(nrm); mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(stone.t, 0); mesh.SetTriangles(bt, 1);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, folder + "/DenkmalMesh.asset");

            var go = new GameObject("Deutsches Eck – Kaiser-Wilhelm-Denkmal");
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { GraniteMaterial(folder), BronzeMaterial(folder) };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            Debug.Log($"FPV Sim: Denkmal am Deutschen Eck – {verts.Count} Ecken, {(stone.t.Count + bt.Count) / 3} Dreiecke");
        }

        // ------------------------------------------------------------------ statue

        /// <summary>Horse in walk with the emperor in a cloak, a winged genius striding beside it on the left.</summary>
        static void Statue(MeshB m, Vector3 at, Quaternion rot, float s)
        {
            Vector3 P(float x, float y, float z) => at + rot * (new Vector3(x, y, z) * s);
            Quaternion R(float pitch, float yaw = 0f, float roll = 0f) => rot * Quaternion.Euler(pitch, yaw, roll);
            Vector3 S(float x, float y, float z) => new Vector3(x, y, z) * s;

            // horse: body, chest, croup
            m.Ellipsoid(P(0f, 4.9f, 0.1f), R(-4f), S(1.6f, 1.85f, 3.4f));
            m.Ellipsoid(P(0f, 5.1f, 2.1f), R(-15f), S(1.55f, 1.95f, 1.6f));
            m.Ellipsoid(P(0f, 5.2f, -2.2f), R(5f), S(1.65f, 1.8f, 1.6f));
            // neck and head, slightly bent down and to the side
            m.Capsule(P(0f, 5.6f, 2.5f), P(0.1f, 8.0f, 3.9f), 1.15f * s, 0.68f * s);
            m.Ellipsoid(P(0.15f, 8.05f, 4.65f), R(42f, 6f), S(0.52f, 0.66f, 1.4f));
            m.Ellipsoid(P(0f, 7.4f, 3.05f), R(-55f), S(0.24f, 0.55f, 1.6f));     // mane
            // ears
            m.Capsule(P(-0.22f, 8.6f, 4.15f), P(-0.25f, 9.15f, 4.0f), 0.1f * s, 0.04f * s);
            m.Capsule(P(0.32f, 8.6f, 4.15f), P(0.36f, 9.15f, 4.0f), 0.1f * s, 0.04f * s);
            // legs: front left lifted in the walk, the others on the plate
            Leg(m, P(-0.75f, 4.0f, 2.3f), P(-0.8f, 2.4f, 3.2f), P(-0.8f, 1.3f, 2.8f), s);
            Leg(m, P(0.75f, 4.0f, 2.3f), P(0.8f, 2.2f, 2.4f), P(0.8f, 0.7f, 2.5f), s);
            Leg(m, P(-0.75f, 4.2f, -2.5f), P(-0.8f, 2.2f, -2.9f), P(-0.8f, 0.7f, -2.4f), s);
            Leg(m, P(0.75f, 4.2f, -2.5f), P(0.8f, 2.4f, -2.2f), P(0.8f, 0.7f, -1.6f), s);
            // tail
            m.Capsule(P(0f, 5.8f, -3.4f), P(0f, 3.0f, -4.2f), 0.42f * s, 0.25f * s);
            m.Capsule(P(0f, 3.0f, -4.2f), P(0f, 1.5f, -4.0f), 0.25f * s, 0.12f * s);

            // rider: saddle cloth, legs, torso, cloak, arms, head with helmet
            m.Ellipsoid(P(0f, 6.45f, 0.2f), R(0f), S(1.6f, 0.35f, 1.5f));
            m.Capsule(P(-0.9f, 6.9f, 0.5f), P(-1.55f, 5.3f, 0.9f), 0.42f * s, 0.32f * s);
            m.Capsule(P(-1.55f, 5.3f, 0.9f), P(-1.6f, 3.8f, 0.55f), 0.32f * s, 0.24f * s);
            m.Capsule(P(0.9f, 6.9f, 0.5f), P(1.55f, 5.3f, 0.9f), 0.42f * s, 0.32f * s);
            m.Capsule(P(1.55f, 5.3f, 0.9f), P(1.6f, 3.8f, 0.55f), 0.32f * s, 0.24f * s);
            m.Capsule(P(0f, 7.1f, 0.25f), P(0f, 9.4f, 0.1f), 0.85f * s, 0.7f * s);
            m.Ellipsoid(P(0f, 8.0f, -0.5f), R(-12f), S(1.25f, 2.0f, 0.75f));   // cloak falling back over the croup
            m.Ellipsoid(P(0f, 7.0f, -1.3f), R(-30f), S(1.35f, 0.9f, 1.1f));
            m.Capsule(P(-0.75f, 9.3f, 0.2f), P(-0.95f, 8.2f, 1.1f), 0.28f * s, 0.24f * s);
            m.Capsule(P(-0.95f, 8.2f, 1.1f), P(-0.5f, 7.9f, 1.9f), 0.24f * s, 0.2f * s);   // reins
            m.Capsule(P(0.75f, 9.3f, 0.2f), P(1.25f, 8.3f, 0.7f), 0.28f * s, 0.24f * s);
            m.Capsule(P(1.25f, 8.3f, 0.7f), P(1.35f, 7.4f, 1.1f), 0.24f * s, 0.2f * s);    // hand on the hip / sword
            m.Capsule(P(0f, 9.6f, 0.15f), P(0f, 10.0f, 0.15f), 0.36f * s, 0.32f * s);       // neck
            m.Ellipsoid(P(0f, 10.45f, 0.2f), R(0f), S(0.42f, 0.5f, 0.46f));                 // head
            m.Ellipsoid(P(0f, 10.75f, 0.15f), R(0f), S(0.47f, 0.32f, 0.5f));                // helmet
            m.Capsule(P(0f, 11.0f, 0.15f), P(0f, 11.45f, 0.15f), 0.07f * s, 0.02f * s);     // spike

            // genius (winged woman with the imperial crown) walking along the horse's left side
            var g = new Vector3(-2.35f, 0.7f, 1.0f);
            m.Cone(P(g.x, g.y, g.z), P(g.x, g.y + 3.4f, g.z + 0.15f), 1.0f * s, 0.55f * s, 14);   // long robe
            m.Capsule(P(g.x, g.y + 3.3f, g.z + 0.15f), P(g.x, g.y + 5.1f, g.z + 0.25f), 0.55f * s, 0.45f * s);
            m.Ellipsoid(P(g.x, g.y + 5.75f, g.z + 0.3f), R(0f), S(0.34f, 0.42f, 0.38f));
            m.Capsule(P(g.x + 0.35f, g.y + 4.9f, g.z + 0.3f), P(g.x + 0.7f, g.y + 6.2f, g.z + 1.0f), 0.18f * s, 0.15f * s);
            m.Ellipsoid(P(g.x + 0.75f, g.y + 6.5f, g.z + 1.15f), R(0f), S(0.4f, 0.28f, 0.4f));    // crown held up
            m.Capsule(P(g.x - 0.4f, g.y + 4.9f, g.z + 0.2f), P(g.x - 0.6f, g.y + 3.9f, g.z + 0.6f), 0.17f * s, 0.14f * s);
            // wings: long flat ellipsoids swept up and back
            m.Ellipsoid(P(g.x - 0.55f, g.y + 6.0f, g.z - 0.9f), R(-35f, -18f, 12f), S(0.18f, 2.3f, 0.95f));
            m.Ellipsoid(P(g.x + 0.45f, g.y + 6.1f, g.z - 0.95f), R(-35f, 18f, -12f), S(0.18f, 2.3f, 0.95f));
        }

        static void Leg(MeshB m, Vector3 hip, Vector3 knee, Vector3 hoof, float s)
        {
            m.Capsule(hip, knee, 0.6f * s, 0.3f * s);
            m.Capsule(knee, hoof, 0.28f * s, 0.22f * s);
            m.Ellipsoid(hoof + Vector3.down * 0.05f * s, Quaternion.identity, new Vector3(0.32f, 0.24f, 0.36f) * s);
        }

        // ------------------------------------------------------------------ colonnade

        /// <summary>Retaining wall with a coping and buttresses, rising about 4.5 m above the terrace.</summary>
        static void TerraceWall(MeshB m)
        {
            const float top = 16.5f, bottom = 3.5f, thick = 2.2f;
            float a0 = ArcFrom * Mathf.Deg2Rad, a1 = ArcTo * Mathf.Deg2Rad;
            Vector3 At(float a, float r, float y) => new Vector3(ArcCentre.x + Mathf.Sin(a) * r, y, ArcCentre.z + Mathf.Cos(a) * r);
            int segs = 48;
            for (int i = 0; i < segs; i++)
            {
                float a = Mathf.Lerp(a0, a1, (i + 0.5f) / segs);
                var q = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                float step = (a1 - a0) / segs;
                m.Box(At(a, ArcR, (bottom + top) * 0.5f), q, new Vector3(step * ArcR + 0.08f, top - bottom, thick));
                m.Box(At(a, ArcR, top + 0.2f), q, new Vector3(step * (ArcR + 0.3f) + 0.08f, 0.4f, thick + 0.6f));   // coping
            }
            // buttresses on the outside, about every 8 m
            int n = Mathf.RoundToInt((a1 - a0) * ArcR / 8f);
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(a0, a1, (float)i / n);
                var q = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                m.Box(At(a, ArcR + thick * 0.5f + 0.5f, (bottom + top - 1f) * 0.5f), q, new Vector3(1.6f, top - 1f - bottom, 1.0f));
            }
            // end blocks
            foreach (float a in new[] { a0, a1 })
                m.Box(At(a, ArcR, (bottom + top + 1.2f) * 0.5f), Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), new Vector3(2.4f, top + 1.2f - bottom, 3.2f));
        }

        /// <summary>
        /// The terrace as a block of stone inside its retaining wall, straight across at the front, and the stairs:
        /// two flights beside the bastion up from a landing, one flight over the whole width below it. Every step is
        /// a slab reaching into the ground.
        /// </summary>
        static void BuildTerrace(MeshB m, Vector3 basePos, Quaternion rot)
        {
            // outline: along the inside of the retaining wall, then the two front corners
            var outline = new List<Vector2>();
            const int segs = 40;
            for (int i = 0; i <= segs; i++)
            {
                float a = Mathf.Lerp(ArcFrom, ArcTo, (float)i / segs) * Mathf.Deg2Rad;
                outline.Add(new Vector2(ArcCentre.x + Mathf.Sin(a) * (ArcR - 0.6f), ArcCentre.z + Mathf.Cos(a) * (ArcR - 0.6f)));
            }
            foreach (float sx in new[] { -StairHalf, StairHalf })
            {
                var p = basePos + rot * new Vector3(sx, 0f, TerraceFront);
                outline.Add(new Vector2(p.x, p.z));
            }
            m.Prism(outline, Deep, Terrace);

            // the landing, under the upper flights as well
            float mid = (TerraceFront + LandingFront) * 0.5f;
            m.Box(basePos + rot * new Vector3(0f, 0f, mid) + Vector3.up * ((Deep + Landing) * 0.5f), rot,
                  new Vector3(StairHalf * 2f, Landing - Deep, LandingFront - TerraceFront));
            // lower flight, over the whole width
            const int lower = 10;
            float run = (StairFoot - LandingFront) / lower, rise = (Landing - Plaza) / lower;
            for (int k = 0; k < lower - 1; k++)      // the last rise is the plaza itself
            {
                float top = Landing - (k + 1) * rise;
                var c = basePos + rot * new Vector3(0f, 0f, LandingFront + (k + 0.5f) * run);
                m.Box(new Vector3(c.x, (Deep + top) * 0.5f, c.z), rot, new Vector3(StairHalf * 2f, top - Deep, run));
            }
            // upper flights, left and right of the bastion (radius 13.4 m)
            const int upper = 30; const float upperLen = 9f, inner = 12.6f;
            run = upperLen / upper; rise = (Terrace - Landing) / upper;
            for (int k = 0; k < upper - 1; k++)      // the last rise is the landing
            {
                float top = Terrace - (k + 1) * rise;
                foreach (float side in new[] { -1f, 1f })
                {
                    var c = basePos + rot * new Vector3(side * (inner + StairHalf) * 0.5f, 0f, TerraceFront + (k + 0.5f) * run);
                    m.Box(new Vector3(c.x, (Landing + top) * 0.5f, c.z), rot, new Vector3(StairHalf - inner, top - Landing, run));
                }
            }
        }

        // ------------------------------------------------------------------ materials

        static Material GraniteMaterial(string folder)
        {
            string ap = folder + "/Granit.png", np = folder + "/Granit_N.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(ap) == null || AssetDatabase.LoadAssetAtPath<Texture2D>(np) == null)
                AshlarTextures(ap, np);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(0.62f, 0.58f, 0.52f));
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ap));
            m.SetTextureScale("_BaseMap", Vector2.one / MeshB.TexM);
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(np));
            m.SetFloat("_BumpScale", 1.2f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", 0.18f);
            AssetDatabase.CreateAsset(m, folder + "/Granit.mat");
            return m;
        }

        static Material BronzeMaterial(string folder)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(0.29f, 0.42f, 0.37f));   // verdigris green
            m.SetFloat("_Metallic", 0.55f);
            m.SetFloat("_Smoothness", 0.48f);
            AssetDatabase.CreateAsset(m, folder + "/Bronze.mat");
            return m;
        }

        /// <summary>Rusticated granite ashlar, 4 x 4 m: courses of 0.5 m, blocks of 0.9-1.7 m, sunken joints.</summary>
        static void AshlarTextures(string ap, string np)
        {
            const int N = 512;
            float ppm = N / MeshB.TexM;
            var col = new Color32[N * N];
            var hgt = new float[N * N];
            int rows = Mathf.RoundToInt(MeshB.TexM / 0.5f);
            // block boundaries per course (periodic within the 4 m)
            var bounds = new List<float>[rows];
            var rnd = new System.Random(11);
            for (int r = 0; r < rows; r++)
            {
                bounds[r] = new List<float>();
                float x = (float)rnd.NextDouble() * 0.8f;
                float first = x;
                while (x < MeshB.TexM + first - 0.85f)
                {
                    bounds[r].Add(x % MeshB.TexM);
                    x += 0.9f + (float)rnd.NextDouble() * 0.8f;
                }
                bounds[r].Sort();
            }
            for (int y = 0; y < N; y++)
            {
                float my = y / ppm;
                int r = Mathf.Min(rows - 1, (int)(my / 0.5f));
                float ry = my - r * 0.5f;
                var bl = bounds[r];
                for (int x = 0; x < N; x++)
                {
                    float mx = x / ppm;
                    // find the block and the distance to its vertical joints
                    int bi = bl.Count - 1; float left = bl[bl.Count - 1] - MeshB.TexM;
                    for (int k = 0; k < bl.Count; k++) if (bl[k] <= mx) { bi = k; left = bl[k]; }
                    float right = mx < bl[0] ? bl[0] : bi + 1 < bl.Count ? bl[bi + 1] : bl[0] + MeshB.TexM;
                    float dx = Mathf.Min(mx - left, right - mx);
                    float dy = Mathf.Min(ry, 0.5f - ry);
                    float edge = Mathf.Min(dx, dy);
                    float joint = 0.018f;
                    float n1 = Noise(x * 0.09f, y * 0.09f, 3) - 0.5f, n2 = Noise(x * 0.35f, y * 0.35f, 4) - 0.5f;
                    float blockTone = Hash(bi + r * 31, r, 5);
                    float tone = 0.78f + (blockTone - 0.5f) * 0.22f + n1 * 0.16f + n2 * 0.1f;
                    float h;
                    if (edge < joint) { tone *= 0.55f; h = 0f; }
                    else
                    {
                        // rusticated face: bevelled edges, rough surface
                        h = Mathf.Clamp01((edge - joint) / 0.06f) * 0.7f + n1 * 0.35f + n2 * 0.2f;
                        tone *= 0.9f + 0.1f * Mathf.Clamp01((edge - joint) / 0.05f);
                    }
                    // a little warm and cool variation between blocks
                    float warm = (Hash(bi, r, 9) - 0.5f) * 0.08f;
                    col[y * N + x] = new Color(Mathf.Clamp01(tone * (1f + warm)), Mathf.Clamp01(tone), Mathf.Clamp01(tone * (1f - warm)), 1f);
                    hgt[y * N + x] = h;
                }
            }
            var a = new Texture2D(N, N, TextureFormat.RGBA32, false);
            a.SetPixels32(col); a.Apply();
            File.WriteAllBytes(ap, a.EncodeToPNG());
            Object.DestroyImmediate(a);
            var nc = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float hl = hgt[y * N + (x + N - 1) % N], hr = hgt[y * N + (x + 1) % N];
                    float hd = hgt[((y + N - 1) % N) * N + x], hu = hgt[((y + 1) % N) * N + x];
                    var v = new Vector3((hl - hr) * 3f, (hd - hu) * 3f, 1f).normalized;
                    nc[y * N + x] = new Color32((byte)((v.x * 0.5f + 0.5f) * 255f), (byte)((v.y * 0.5f + 0.5f) * 255f), (byte)((v.z * 0.5f + 0.5f) * 255f), 255);
                }
            var nt = new Texture2D(N, N, TextureFormat.RGBA32, false);
            nt.SetPixels32(nc); nt.Apply();
            File.WriteAllBytes(np, nt.EncodeToPNG());
            Object.DestroyImmediate(nt);
            AssetDatabase.ImportAsset(ap); AssetDatabase.ImportAsset(np);
            foreach (var (path, isN) in new[] { (ap, false), (np, true) })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = isN ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.anisoLevel = 8;
                imp.SaveAndReimport();
            }
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Value noise that wraps every 512 pixels' worth of cells at the given frequency.</summary>
        static float Noise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        // ------------------------------------------------------------------ mesh builder

        /// <summary>Collects boxes, ellipsoids, capsules and cones; UVs are box-projected in world metres.</summary>
        internal sealed class MeshB
        {
            public const float TexM = 4f;
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();

            static Vector2 Project(Vector3 p, Vector3 nrm)
            {
                var a = new Vector3(Mathf.Abs(nrm.x), Mathf.Abs(nrm.y), Mathf.Abs(nrm.z));
                if (a.y >= a.x && a.y >= a.z) return new Vector2(p.x, p.z);
                return a.x >= a.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            }

            public void Box(Vector3 c, Quaternion q, Vector3 size)
            {
                var h = size * 0.5f;
                Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (var d in dirs)
                {
                    // two axes spanning the face, ordered so the triangles wind clockwise seen from outside
                    var u = d.y != 0f ? Vector3.right : Vector3.up;
                    var w = Vector3.Cross(d, u);
                    var fc = Vector3.Scale(d, h);
                    var hu = Vector3.Scale(u, h); var hw = Vector3.Scale(w, h);
                    var wn = (q * d).normalized;
                    int b = v.Count;
                    foreach (var corner in new[] { fc - hu - hw, fc + hu - hw, fc + hu + hw, fc - hu + hw })
                    {
                        var p = c + q * corner;
                        v.Add(p); n.Add(wn);
                        // box faces get their own planar UVs along the face (keeps joints straight on rotated blocks)
                        Vector2 uvp;
                        if (d.y != 0f) uvp = Project(p, Vector3.up);
                        else
                        {
                            var right = q * w; float along = Vector3.Dot(p, right.normalized);
                            uvp = new Vector2(along, p.y);
                        }
                        uv.Add(uvp);
                    }
                    var tri = Vector3.Cross(q * (hu * 2f), q * (hw * 2f));
                    // Unity's front face: Cross(b - a, c - a) points outwards
                    if (Vector3.Dot(tri, wn) > 0f) { t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3); }
                    else { t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2); }
                }
            }

            /// <summary>An upright block over a convex outline (world x/z, any direction round), from y0 up to y1: sides and top.</summary>
            public void Prism(IList<Vector2> outline, float y0, float y1)
            {
                int k = outline.Count;
                var mid = Vector2.zero;
                foreach (var p in outline) mid += p / k;
                for (int i = 0; i < k; i++)
                {
                    Vector2 a = outline[i], b = outline[(i + 1) % k];
                    var d = b - a;
                    if (d.sqrMagnitude < 1e-6f) continue;
                    // the side's normal points away from the middle
                    var nr = new Vector3(d.y, 0f, -d.x).normalized;
                    if (Vector3.Dot(nr, new Vector3(a.x - mid.x, 0f, a.y - mid.y)) < 0f) nr = -nr;
                    var right = Vector3.Cross(Vector3.up, nr);
                    int s0 = v.Count;
                    foreach (var p in new[] { new Vector3(a.x, y0, a.y), new Vector3(b.x, y0, b.y), new Vector3(b.x, y1, b.y), new Vector3(a.x, y1, a.y) })
                    {
                        v.Add(p); n.Add(nr); uv.Add(new Vector2(Vector3.Dot(p, right), p.y));
                    }
                    if (Vector3.Dot(Vector3.Cross(v[s0 + 1] - v[s0], v[s0 + 2] - v[s0]), nr) > 0f)
                    { t.Add(s0); t.Add(s0 + 1); t.Add(s0 + 2); t.Add(s0); t.Add(s0 + 2); t.Add(s0 + 3); }
                    else { t.Add(s0); t.Add(s0 + 2); t.Add(s0 + 1); t.Add(s0); t.Add(s0 + 3); t.Add(s0 + 2); }
                }
                int c = v.Count;
                v.Add(new Vector3(mid.x, y1, mid.y)); n.Add(Vector3.up); uv.Add(mid);
                foreach (var p in outline) { v.Add(new Vector3(p.x, y1, p.y)); n.Add(Vector3.up); uv.Add(p); }
                for (int i = 0; i < k; i++)
                {
                    int i0 = c + 1 + i, i1 = c + 1 + (i + 1) % k;
                    var cr = Vector3.Cross(v[i0] - v[c], v[i1] - v[c]);
                    if (cr.y > 0f) { t.Add(c); t.Add(i0); t.Add(i1); } else { t.Add(c); t.Add(i1); t.Add(i0); }
                }
            }

            public void Ellipsoid(Vector3 c, Quaternion q, Vector3 r, int seg = 18, int rings = 12)
            {
                int start = v.Count;
                for (int i = 0; i <= rings; i++)
                {
                    float th = Mathf.PI * i / rings;
                    for (int j = 0; j <= seg; j++)
                    {
                        float ph = Mathf.PI * 2f * j / seg;
                        var s = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                        var p = c + q * Vector3.Scale(s, r);
                        var nn = (q * new Vector3(s.x / r.x, s.y / r.y, s.z / r.z)).normalized;
                        v.Add(p); n.Add(nn); uv.Add(Project(p, nn));
                    }
                }
                Grid(start, rings, seg);
            }

            /// <summary>Capsule-like tube from a to b with radii ra and rb and rounded caps.</summary>
            public void Capsule(Vector3 a, Vector3 b, float ra, float rb, int seg = 14)
            {
                Cone(a, b, ra, rb, seg);
                Ellipsoid(a, Quaternion.identity, Vector3.one * ra, seg, 8);
                Ellipsoid(b, Quaternion.identity, Vector3.one * rb, seg, 8);
            }

            /// <summary>Upright cylinder standing on <paramref name="bottom"/>, with a top cap.</summary>
            public void Cylinder(Vector3 bottom, float r, float h, int seg)
            {
                var top = bottom + Vector3.up * h;
                Cone(bottom, top, r, r, seg);
                int c = v.Count;
                v.Add(top); n.Add(Vector3.up); uv.Add(new Vector2(top.x, top.z));
                for (int j = 0; j <= seg; j++)
                {
                    float ph = Mathf.PI * 2f * j / seg;
                    var p = top + new Vector3(Mathf.Cos(ph), 0f, Mathf.Sin(ph)) * r;
                    v.Add(p); n.Add(Vector3.up); uv.Add(new Vector2(p.x, p.z));
                }
                for (int j = 0; j < seg; j++)
                {
                    // Cross(b - a, c - a) must point up: going round clockwise seen from above
                    int i0 = c + 1 + j, i1 = c + 2 + j;
                    var cr = Vector3.Cross(v[i1] - v[c], v[i0] - v[c]);
                    if (cr.y > 0f) { t.Add(c); t.Add(i1); t.Add(i0); } else { t.Add(c); t.Add(i0); t.Add(i1); }
                }
            }

            public void Cone(Vector3 a, Vector3 b, float ra, float rb, int seg)
            {
                var axis = (b - a).normalized;
                var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                var fwd = Vector3.Cross(side, axis);
                float slope = (ra - rb) / Mathf.Max(0.001f, (b - a).magnitude);
                int start = v.Count;
                for (int i = 0; i <= 1; i++)
                {
                    var c = i == 0 ? a : b; float r = i == 0 ? ra : rb;
                    for (int j = 0; j <= seg; j++)
                    {
                        float ph = Mathf.PI * 2f * j / seg;
                        var d = side * Mathf.Cos(ph) + fwd * Mathf.Sin(ph);
                        var p = c + d * r;
                        var nn = (d + axis * slope).normalized;
                        v.Add(p); n.Add(nn); uv.Add(new Vector2((float)j / seg * 2f * Mathf.PI * Mathf.Max(ra, rb), Vector3.Dot(p, axis)));
                    }
                }
                Grid(start, 1, seg, true);
            }

            /// <summary>Quads of a (rows+1) x (cols+1) vertex grid; flip picks the winding that faces outwards.</summary>
            void Grid(int start, int rows, int cols, bool flip = false)
            {
                int w = cols + 1;
                for (int i = 0; i < rows; i++)
                    for (int j = 0; j < cols; j++)
                    {
                        int a = start + i * w + j, b = a + 1, c = a + w, d = c + 1;
                        if (!flip) { t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c); }
                        else { t.Add(a); t.Add(c); t.Add(b); t.Add(b); t.Add(c); t.Add(d); }
                    }
            }
        }
    }
}
