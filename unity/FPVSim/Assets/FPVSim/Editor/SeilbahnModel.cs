using System;
using System.Collections.Generic;
using FPVSim.Game;
using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// The cabin of the Rheinseilbahn as modelled in Blender (tools/seilbahn/gondel.py, export_unity.py):
    /// Kabine_L0..L2 (cabin with hanger, origin in the joint), Laufwerk_L0..L2 (carriage, origin between its track
    /// ropes), Nummer_01..18 (the cabin numbers), Kollision_Kabine (the body for the convex collider) and the axis
    /// marker. The meshes are taken out of the FBX; if the marker shows that the import turned or scaled them, they are
    /// copied with that undone. The materials (URP/Lit) come from seilbahn_materialien.json.
    /// </summary>
    internal sealed class CabinModel
    {
        [Serializable] class MatDef { public string name; public float[] color, emission, lamp; public float smooth, metal, alpha; }
        [Serializable] class Def { public float[] lodHeights; public MatDef[] materials; }

        Mesh[] cabin = new Mesh[3], carriage = new Mesh[3];
        Material[][] cabinMats = new Material[3][], carriageMats = new Material[3][];
        readonly Dictionary<int, Mesh> numbers = new Dictionary<int, Mesh>();
        Material[] numberMats;
        Mesh hull;
        float[] lodHeights;
        public Material[] glowMats;
        public Color[] glowColors;

        /// <summary>Correction found from the axis marker: Unity axes from the imported ones (identity if all is well).</summary>
        public static Matrix4x4 LastFix { get; private set; } = Matrix4x4.identity;

        public static CabinModel Load(string folder)
        {
            var table = AssetDatabase.LoadAssetAtPath<TextAsset>(SeilbahnAssets.Table);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SeilbahnAssets.Fbx);
            if (table == null || prefab == null) return null;
            var def = JsonUtility.FromJson<Def>(table.text);
            var m = new CabinModel { lodHeights = def.lodHeights };
            var mats = new Dictionary<string, Material>();
            var glow = new List<Material>(); var glowC = new List<Color>();
            foreach (var d in def.materials)
            {
                mats[d.name] = Make(d, folder);
                if (d.emission != null && d.emission.Length >= 3 && d.emission[0] + d.emission[1] + d.emission[2] > 0f)
                {
                    glow.Add(mats[d.name]);
                    glowC.Add(new Color(d.emission[0], d.emission[1], d.emission[2]));
                }
            }
            m.glowMats = glow.ToArray(); m.glowColors = glowC.ToArray();

            var root = prefab.transform;
            Transform Find(string name) { foreach (var t in prefab.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t; return null; }
            Matrix4x4 Local(Transform t) => root.worldToLocalMatrix * t.localToWorldMatrix;
            // the marker: a little tetrahedron round (0.3 right, 0.7 up, 0.5 forward)
            var mk = Find("Achsmarke");
            var fix = Matrix4x4.identity;
            if (mk != null && mk.GetComponent<MeshFilter>() is MeshFilter mkf && mkf.sharedMesh != null)
            {
                var c = Local(mk).MultiplyPoint3x4(mkf.sharedMesh.bounds.center);
                fix = AxisFix(c);
                if (!IsIdentity(fix * Local(mk), 1e-3f))
                    Debug.Log($"FPV Sim: Seilbahnmodell – Achsen werden korrigiert (Marke bei {c.ToString("F3")})");
            }
            else Debug.LogWarning("FPV Sim: Seilbahnmodell ohne Achsmarke");
            LastFix = fix;

            Mesh Take(string name, out Material[] used)
            {
                used = null;
                var t = Find(name);
                if (t == null) { Debug.LogWarning("FPV Sim: Seilbahnmodell – " + name + " fehlt"); return null; }
                var mf = t.GetComponent<MeshFilter>(); var mr = t.GetComponent<MeshRenderer>();
                if (mf == null || mf.sharedMesh == null) return null;
                if (mr != null)
                {
                    used = new Material[mr.sharedMaterials.Length];
                    for (int i = 0; i < used.Length; i++)
                    {
                        string mn = mr.sharedMaterials[i] != null ? mr.sharedMaterials[i].name : "";
                        int dot = mn.IndexOf('.'); if (dot > 0) mn = mn.Substring(0, dot);
                        used[i] = mats.TryGetValue(mn, out var um) ? um : mats["Rahmen"];
                    }
                }
                var full = fix * Local(t);
                return IsIdentity(full, 1e-4f) ? mf.sharedMesh : Copy(mf.sharedMesh, full, folder);
            }
            for (int l = 0; l < 3; l++)
            {
                m.cabin[l] = Take("Kabine_L" + l, out m.cabinMats[l]);
                m.carriage[l] = Take("Laufwerk_L" + l, out m.carriageMats[l]);
            }
            for (int k = 1; k <= SeilbahnBuilder.Cabins; k++)
            {
                var nm = Take($"Nummer_{k:00}", out var nmats);
                if (nm != null) { m.numbers[k] = nm; m.numberMats = nmats; }
            }
            m.hull = Take("Kollision_Kabine", out _);
            if (m.cabin[0] == null || m.carriage[0] == null) return null;
            return m;
        }

        /// <summary>The cabin's renderers, levels of detail and colliders on the cabin <paramref name="c"/> and its carriage <paramref name="lw"/>.</summary>
        public void Dress(GameObject c, GameObject lw, int number)
        {
            var levels = new List<Renderer>[3];
            for (int l = 0; l < 3; l++)
            {
                levels[l] = new List<Renderer>();
                if (cabin[l] != null) levels[l].Add(Part(c.transform, "Kabine_L" + l, cabin[l], cabinMats[l], l < 2));
                if (carriage[l] != null) levels[l].Add(Part(lw.transform, "Laufwerk_L" + l, carriage[l], carriageMats[l], l < 2));
            }
            if (numbers.TryGetValue(number, out var nm))
            {
                var r = Part(c.transform, "Nummer", nm, numberMats, false);
                levels[0].Add(r); levels[1].Add(r);
            }
            var lg = c.AddComponent<LODGroup>();
            var lods = new LOD[3];
            for (int l = 0; l < 3; l++) lods[l] = new LOD(lodHeights != null && lodHeights.Length > l ? lodHeights[l] : new[] { 0.22f, 0.045f, 0.0012f }[l], levels[l].ToArray());
            lg.fadeMode = LODFadeMode.CrossFade;
            lg.animateCrossFading = true;
            lg.SetLODs(lods);
            lg.RecalculateBounds();

            // colliders: the body (convex, rounded like the cabin), the hanger in three boxes, the carriage
            if (hull != null)
            {
                var mc = c.AddComponent<MeshCollider>();
                mc.sharedMesh = hull; mc.convex = true;
            }
            else
            {
                var bc = c.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, -(SeilbahnBuilder.CabinDrop - SeilbahnBuilder.HingeDown) + 1.29f, 0f);
                bc.size = new Vector3(2.5f, 2.58f, 4.0f);
            }
            // the hanger (tools/seilbahn/gondel.py HANGER_CTRL): out and down from the joint, upright, back in to the roof
            Box(c, "Gehänge oben", new Vector3(0.31f, -0.62f, 0f), new Vector3(0.16f, 0.90f, 0.26f), 39f);
            Box(c, "Gehänge", new Vector3(0.69f, -1.40f, 0f), new Vector3(0.16f, 0.76f, 0.26f), 0f);
            Box(c, "Gehänge unten", new Vector3(0.34f, -1.97f, 0f), new Vector3(0.16f, 0.62f, 0.34f), -68f);
            // the carriage: wheels, frame, joint bracket and the grip down to the haul rope
            var lc = lw.AddComponent<BoxCollider>();
            lc.center = new Vector3(0.15f, 0.10f, 0f); lc.size = new Vector3(1.15f, 1.24f, 2.60f);
        }

        static void Box(GameObject c, string name, Vector3 at, Vector3 size, float rollDeg)
        {
            var g = new GameObject(name);
            g.transform.SetParent(c.transform, false);
            g.transform.localPosition = at;
            g.transform.localRotation = Quaternion.Euler(0f, 0f, rollDeg);
            g.AddComponent<BoxCollider>().size = size;
        }

        static Renderer Part(Transform parent, string name, Mesh mesh, Material[] mats, bool shadows)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        // ------------------------------------------------------------------ axes

        static bool IsIdentity(Matrix4x4 m, float eps)
        {
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                    if (Mathf.Abs(m[i, j] - (i == j ? 1f : 0f)) > eps) return false;
            return true;
        }

        /// <summary>Maps the marker's imported centre c back to (0.3, 0.7, 0.5): which axis is which, its sign, the scale.</summary>
        static Matrix4x4 AxisFix(Vector3 c)
        {
            var want = new[] { 0.3f, 0.7f, 0.5f };
            float scale = c.magnitude / new Vector3(0.3f, 0.7f, 0.5f).magnitude;
            if (scale < 1e-6f) return Matrix4x4.identity;
            var m = Matrix4x4.zero;
            for (int o = 0; o < 3; o++)
            {
                int best = 0; float err = float.MaxValue;
                for (int i = 0; i < 3; i++) { float e = Mathf.Abs(Mathf.Abs(c[i]) / scale - want[o]); if (e < err) { err = e; best = i; } }
                m[o, best] = Mathf.Sign(c[best]) / scale;
            }
            m[3, 3] = 1f;
            return m;
        }

        static Mesh Copy(Mesh src, Matrix4x4 f, string folder)
        {
            var dst = new Mesh { name = src.name + "_Achsen", indexFormat = src.indexFormat };
            var v = src.vertices; var n = src.normals;
            var nf = f.inverse.transpose;
            for (int i = 0; i < v.Length; i++) v[i] = f.MultiplyPoint3x4(v[i]);
            for (int i = 0; i < n.Length; i++) n[i] = nf.MultiplyVector(n[i]).normalized;
            dst.vertices = v; dst.normals = n; dst.uv = src.uv;
            dst.subMeshCount = src.subMeshCount;
            bool flip = f.determinant < 0f;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s);
                if (flip) for (int i = 0; i < t.Length; i += 3) { int a = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = a; }
                dst.SetTriangles(t, s);
            }
            dst.RecalculateBounds();
            AssetDatabase.CreateAsset(dst, $"{folder}/{dst.name}.asset");
            return dst;
        }

        // ------------------------------------------------------------------ materials

        static Material Make(MatDef d, string folder)
        {
            var c = new Color(d.color[0], d.color[1], d.color[2], d.alpha > 0f ? d.alpha : 1f);
            Material m;
            if (d.lamp != null && d.lamp.Length >= 3 && d.lamp[0] + d.lamp[1] + d.lamp[2] > 0f && Shader.Find("FPVSim/Leuchte") != null)
            {
                // the light strip: plain by day, glowing at night (global _Night, see Leuchte.shader)
                m = new Material(Shader.Find("FPVSim/Leuchte")) { enableInstancing = true };
                m.SetColor("_DayColor", c);
                m.SetColor("_NightColor", new Color(d.lamp[0], d.lamp[1], d.lamp[2]));
            }
            else
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", d.smooth);
                m.SetFloat("_Metallic", d.metal);
                if (d.emission != null && d.emission.Length >= 3 && d.emission[0] + d.emission[1] + d.emission[2] > 0f)
                {
                    // lit from inside at night: Gondeln sets the emission (black by day); the keyword stays on so the
                    // variant is in the app
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.black);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                if (d.alpha > 0f && d.alpha < 1f)
                {
                    m.SetFloat("_Surface", 1f);
                    m.SetFloat("_Blend", 0f);
                    m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                    m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0f);
                    m.SetFloat("_Cull", 0f);          // the glass is one sheet: seen from outside and from inside
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.SetShaderPassEnabled("DepthOnly", false);
                    m.SetShaderPassEnabled("ShadowCaster", false);
                    m.renderQueue = 3000;
                }
            }
            m.name = "Gondel_" + d.name;
            AssetDatabase.CreateAsset(m, $"{folder}/{m.name}.mat");
            return m;
        }
    }
}
