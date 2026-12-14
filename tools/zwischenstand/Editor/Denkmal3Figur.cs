using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Import settings for the bronze group of the Kaiser-Wilhelm-Denkmal from Blender (Art/Denkmal, made by
    /// tools/denkmal3/export.py): metres, axis conversion baked in, normals as exported, MikkTSpace tangents for the
    /// baked normal map; colour map sRGB, normal map as such, mask (R metal, G occlusion, A smoothness) linear.
    /// </summary>
    public sealed class Denkmal3Assets : AssetPostprocessor
    {
        public const string Folder = "Assets/FPVSim/Art/Denkmal";
        public const string Fbx = Folder + "/reiterstandbild.fbx";
        public const string Albedo = Folder + "/reiterstandbild_farbe.png";
        public const string Normal = Folder + "/reiterstandbild_normal.png";
        public const string Mask = Folder + "/reiterstandbild_maske.png";
        public const string Table = Folder + "/reiterstandbild.json";

        static bool Ours(string path) => path.Replace('\\', '/').StartsWith(Folder + "/");

        void OnPreprocessModel()
        {
            if (!Ours(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false;
            mi.isReadable = true;                    // Denkmal3Figur copies the meshes if the axis marker says so
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.meshOptimizationFlags = MeshOptimizationFlags.Everything;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.addCollider = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
        }

        void OnPreprocessTexture()
        {
            if (!Ours(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.wrapMode = TextureWrapMode.Clamp;
            if (assetPath.EndsWith("_normal.png")) ti.textureType = TextureImporterType.NormalMap;
            else
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = !assetPath.EndsWith("_maske.png");
            }
        }
    }

    /// <summary>
    /// The bronze group (horse, emperor, genius) as modelled in Blender (tools/denkmal3: signed distance sculpture, baked
    /// normal map and patina) instead of the lofted generator of DenkmalFigur.cs. Denkmal.FigureObject calls
    /// <see cref="TryBuild"/> first; when the files are missing, the command line has <c>-denkmalAlt</c>, or anything goes
    /// wrong, it returns false and the old generator is used as before. The model's origin is the middle of the slab's top,
    /// its axes the monument's (x right of the horse, y up, z where the horse looks), metres, no scaling.
    /// </summary>
    internal static class Denkmal3Figur
    {
        [Serializable] class Def { public float[] lodHeights; public int[] triangles; public float occlusion = 0.6f; }

        /// <summary>True after the Blender model was placed (Denkmal.FigureColliders then asks <see cref="Colliders"/>).</summary>
        public static bool Active { get; private set; }

        public static bool TryBuild(Transform parent, string folder, Vector3 origin, Quaternion rot)
        {
            Active = false;
            GameObject fig = null;
            try
            {
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-denkmalAlt") >= 0) return false;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Denkmal3Assets.Fbx);
                var table = AssetDatabase.LoadAssetAtPath<TextAsset>(Denkmal3Assets.Table);
                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(Denkmal3Assets.Albedo);
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(Denkmal3Assets.Normal);
                var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(Denkmal3Assets.Mask);
                if (prefab == null || table == null) return false;
                var def = JsonUtility.FromJson<Def>(table.text);
                var lodH = def.lodHeights != null && def.lodHeights.Length >= 3 ? def.lodHeights : new[] { 0.22f, 0.06f, 0.0015f };

                var root = prefab.transform;
                Transform Find(string name) { foreach (var t in prefab.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t; return null; }
                Matrix4x4 Local(Transform t) => root.worldToLocalMatrix * t.localToWorldMatrix;
                var fix = Matrix4x4.identity;
                var mk = Find("Achsmarke");
                if (mk != null && mk.GetComponent<MeshFilter>() is MeshFilter mkf && mkf.sharedMesh != null)
                {
                    var c = Local(mk).MultiplyPoint3x4(mkf.sharedMesh.bounds.center);
                    fix = AxisFix(c);
                    if (!IsIdentity(fix * Local(mk), 1e-3f)) Debug.Log($"FPV Sim: Reiterstandbild – Achsen werden korrigiert (Marke bei {c.ToString("F3")})");
                }
                else Debug.LogWarning("FPV Sim: Reiterstandbild ohne Achsmarke");

                var meshes = new Mesh[3];
                for (int l = 0; l < 3; l++)
                {
                    var t = Find("Reiterstandbild_L" + l);
                    var mf = t != null ? t.GetComponent<MeshFilter>() : null;
                    if (mf == null || mf.sharedMesh == null) { Debug.LogWarning("FPV Sim: Reiterstandbild – Stufe " + l + " fehlt"); return false; }
                    var full = fix * Local(t);
                    meshes[l] = IsIdentity(full, 1e-4f) ? mf.sharedMesh : Copy(mf.sharedMesh, full, folder);
                }
                var mat = Material(folder, albedo, normal, mask, def.occlusion);

                fig = new GameObject("Reiterstandbild");
                fig.transform.SetParent(parent, false);
                fig.transform.SetPositionAndRotation(origin, rot);
                fig.isStatic = true;
                var lods = new LOD[3];
                for (int l = 0; l < 3; l++)
                {
                    var child = new GameObject("LOD" + l) { isStatic = true };
                    child.transform.SetParent(fig.transform, false);
                    child.AddComponent<MeshFilter>().sharedMesh = meshes[l];
                    var mr = child.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    lods[l] = new LOD(lodH[l], new Renderer[] { mr });
                }
                var group = fig.AddComponent<LODGroup>();
                group.fadeMode = LODFadeMode.CrossFade;
                group.animateCrossFading = true;
                group.SetLODs(lods);
                group.RecalculateBounds();
                Active = true;
                int t0 = meshes[0].triangles.Length / 3, t1 = meshes[1].triangles.Length / 3, t2 = meshes[2].triangles.Length / 3;
                Debug.Log($"FPV Sim: Reiterstandbild aus Blender – {t0} / {t1} / {t2} Dreiecke (LOD0/1/2)");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("FPV Sim: Reiterstandbild aus Blender nicht geladen, alter Generator: " + e.Message);
                if (fig != null) UnityEngine.Object.DestroyImmediate(fig);
                Active = false;
                return false;
            }
        }

        /// <summary>Boxes and capsules round the group (in the model's own axes, metres); rough is enough for a drone.</summary>
        public static void Colliders(Transform parent, Vector3 origin, Quaternion rot)
        {
            var c = new GameObject("Reiterstandbild Kollision");
            c.transform.SetParent(parent, false);
            c.transform.SetPositionAndRotation(origin, rot);
            c.isStatic = true;
            void Box(float x, float y, float z, float sx, float sy, float sz, float pitch = 0f)
            {
                var g = new GameObject("K") { isStatic = true };
                g.transform.SetParent(c.transform, false);
                g.transform.localPosition = new Vector3(x, y, z);
                g.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                g.AddComponent<BoxCollider>().size = new Vector3(sx, sy, sz);
            }
            void Capsule(Vector3 a, Vector3 b, float r)
            {
                var g = new GameObject("K") { isStatic = true };
                g.transform.SetParent(c.transform, false);
                g.transform.localPosition = (a + b) * 0.5f;
                g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
                var cc = g.AddComponent<CapsuleCollider>();
                cc.radius = r; cc.height = (b - a).magnitude + 2f * r; cc.direction = 1;
            }
            Box(0f, 6.2f, -0.2f, 2.9f, 3.9f, 8.6f);                                                   // trunk
            Capsule(new Vector3(0f, 7.3f, 3.4f), new Vector3(-0.2f, 10.4f, 4.8f), 0.85f);             // neck
            Capsule(new Vector3(-0.25f, 10.6f, 5.1f), new Vector3(-0.45f, 8.4f, 6.0f), 0.55f);        // head
            Capsule(new Vector3(0.8f, 4.4f, 3.5f), new Vector3(0.76f, 0.2f, 4.2f), 0.32f);            // right fore
            Capsule(new Vector3(-0.9f, 4.5f, 3.6f), new Vector3(-0.82f, 3.9f, 5.3f), 0.35f);          // left fore, forearm
            Capsule(new Vector3(-0.82f, 3.9f, 5.3f), new Vector3(-0.76f, 2.0f, 4.6f), 0.26f);         // its cannon
            Capsule(new Vector3(-1.0f, 4.9f, -2.3f), new Vector3(-0.8f, 0.2f, -3.0f), 0.36f);         // left hind
            Capsule(new Vector3(1.0f, 4.9f, -2.7f), new Vector3(0.8f, 0.2f, -4.6f), 0.36f);           // right hind
            Capsule(new Vector3(0.05f, 7.4f, -5.0f), new Vector3(0.1f, 3.2f, -6.0f), 0.45f);          // tail
            Box(0f, 10.0f, 0.45f, 2.4f, 3.6f, 1.8f);                                                  // the emperor
            Capsule(new Vector3(0f, 12.1f, 0.5f), new Vector3(0f, 13.4f, 0.1f), 0.5f);                // head and plume
            Box(1.85f, 6.4f, -1.0f, 0.6f, 7.6f, 2.8f);                                                // cloak, right
            Box(-1.85f, 6.4f, -1.0f, 0.6f, 7.6f, 2.8f);                                               // cloak, left
            Capsule(new Vector3(-3.05f, 0.9f, 2.75f), new Vector3(-3.05f, 8.6f, 2.75f), 1.05f);       // the genius
            Box(-5.3f, 8.0f, 1.8f, 5.4f, 1.6f, 1.6f);                                                 // her outer wing
            Box(-2.0f, 9.0f, 1.6f, 1.2f, 3.4f, 2.0f, -30f);                                           // her inner wing
        }

        static Material Material(string folder, Texture2D albedo, Texture2D normal, Texture2D mask, float occlusion)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Reiterstandbild", enableInstancing = true };
            m.SetColor("_BaseColor", Color.white);
            if (albedo != null) m.SetTexture("_BaseMap", albedo);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (mask != null)
            {
                // URP Lit: metal from R, smoothness from A times _Smoothness; occlusion from G
                m.SetTexture("_MetallicGlossMap", mask);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", 1f);
                m.SetTexture("_OcclusionMap", mask);
                m.SetFloat("_OcclusionStrength", occlusion);
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            else
            {
                m.SetFloat("_Metallic", 0.4f);
                m.SetFloat("_Smoothness", 0.35f);
            }
            AssetDatabase.CreateAsset(m, folder + "/Reiterstandbild.mat");
            return m;
        }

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
            var v = src.vertices; var n = src.normals; var tg = src.tangents;
            var nf = f.inverse.transpose;
            bool flip = f.determinant < 0f;
            for (int i = 0; i < v.Length; i++) v[i] = f.MultiplyPoint3x4(v[i]);
            for (int i = 0; i < n.Length; i++) n[i] = nf.MultiplyVector(n[i]).normalized;
            for (int i = 0; i < tg.Length; i++)
            {
                var d = f.MultiplyVector(new Vector3(tg[i].x, tg[i].y, tg[i].z)).normalized;
                tg[i] = new Vector4(d.x, d.y, d.z, flip ? -tg[i].w : tg[i].w);
            }
            dst.vertices = v; dst.normals = n; dst.tangents = tg;
            var uv = new List<Vector2>(); src.GetUVs(0, uv); dst.SetUVs(0, uv);
            dst.subMeshCount = src.subMeshCount;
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
    }
}
