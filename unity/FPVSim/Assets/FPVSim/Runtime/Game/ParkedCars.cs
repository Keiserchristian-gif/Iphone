using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.Game
{
    /// <summary>
    /// The parked cars of the city (tools/citypipeline/parking.py: kerbside parking from OpenStreetMap, car parks,
    /// and cars seen in the aerial image). They use the traffic's car models and paints and are drawn instanced: one
    /// draw per model, sub-mesh and paint for all cars near the camera and in view. Each car has a static box collider
    /// (built at import, children of this object), so the drone hits them.
    /// </summary>
    [ExecuteAlways]
    public class ParkedCars : MonoBehaviour
    {
        public const float DrawDistance = 450f, ShadowDistance = 140f;

        [Tooltip("Per car: x, y, z, yaw (degrees), model (0..2), paint (index into the paints)")]
        public float[] cars = new float[0];
        public Material[] paints;
        public Material glass, tyre;

        Traffic.CarType[] models;
        Matrix4x4[] mats;          // per car, built once
        Vector3[] centres;
        // per model and paint: the matrices to draw this frame
        List<Matrix4x4>[,] paintLists;
        List<Matrix4x4>[] modelLists, modelListsNoShadow;
        List<Matrix4x4>[,] paintListsNoShadow;
        readonly Plane[] planes = new Plane[6];

        public int Count => cars.Length / 6;

        void OnEnable()
        {
            models = new Traffic.CarType[3];
            for (int i = 0; i < 3; i++) models[i] = Traffic.ParkedModel(i);
            int n = Count;
            mats = new Matrix4x4[n]; centres = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3(cars[i * 6], cars[i * 6 + 1], cars[i * 6 + 2]);
                mats[i] = Matrix4x4.TRS(p, Quaternion.Euler(0f, cars[i * 6 + 3], 0f), Vector3.one);
                centres[i] = p + Vector3.up * 0.8f;
            }
            int np = Mathf.Max(1, paints != null ? paints.Length : 0);
            paintLists = new List<Matrix4x4>[3, np]; paintListsNoShadow = new List<Matrix4x4>[3, np];
            modelLists = new List<Matrix4x4>[3]; modelListsNoShadow = new List<Matrix4x4>[3];
            for (int m = 0; m < 3; m++)
            {
                modelLists[m] = new List<Matrix4x4>(256); modelListsNoShadow[m] = new List<Matrix4x4>(256);
                for (int k = 0; k < np; k++) { paintLists[m, k] = new List<Matrix4x4>(64); paintListsNoShadow[m, k] = new List<Matrix4x4>(64); }
            }
            if (paints == null || paints.Length == 0)
            {
                paints = new Material[Traffic.PaintColours.Length];
                for (int i = 0; i < paints.Length; i++) paints[i] = Traffic.MakeMaterial(Traffic.PaintColours[i], Traffic.PaintSmoothness, Traffic.PaintMetallic);
            }
            if (glass == null) glass = Traffic.MakeMaterial(Traffic.GlassColour, Traffic.GlassSmoothness, Traffic.GlassMetallic);
            if (tyre == null) tyre = Traffic.MakeMaterial(Traffic.TyreColour, 0.2f);
        }

        void OnDisable()
        {
            if (models == null) return;
            foreach (var m in models) if (m.mesh != null) DestroyImmediate(m.mesh);
            models = null;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
#if UNITY_EDITOR
            if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null)
                cam = UnityEditor.SceneView.lastActiveSceneView.camera;
#endif
            if (cam == null || models == null || mats == null) return;
            Draw(cam);
        }

        void Draw(Camera cam)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var cp = cam.transform.position;
            int np = paintLists.GetLength(1);
            for (int m = 0; m < 3; m++)
            {
                modelLists[m].Clear(); modelListsNoShadow[m].Clear();
                for (int k = 0; k < np; k++) { paintLists[m, k].Clear(); paintListsNoShadow[m, k].Clear(); }
            }
            float d2max = DrawDistance * DrawDistance, s2 = ShadowDistance * ShadowDistance;
            var size = new Vector3(5.5f, 2.4f, 5.5f);
            for (int i = 0; i < mats.Length; i++)
            {
                float d2 = (centres[i] - cp).sqrMagnitude;
                if (d2 > d2max) continue;
                bool shadow = d2 < s2;
                // shadow casters behind the camera still matter; only cull by the frustum beyond the shadow range
                if (!shadow && !GeometryUtility.TestPlanesAABB(planes, new Bounds(centres[i], size))) continue;
                int model = Mathf.Clamp((int)cars[i * 6 + 4], 0, 2);
                int paint = Mathf.Clamp((int)cars[i * 6 + 5], 0, np - 1);
                if (shadow) { modelLists[model].Add(mats[i]); paintLists[model, paint].Add(mats[i]); }
                else { modelListsNoShadow[model].Add(mats[i]); paintListsNoShadow[model, paint].Add(mats[i]); }
            }
            for (int m = 0; m < 3; m++)
            {
                var mesh = models[m].mesh;
                for (int k = 0; k < np; k++)
                {
                    Render(mesh, 0, paints[k], paintLists[m, k], true);
                    Render(mesh, 0, paints[k], paintListsNoShadow[m, k], false);
                }
                Render(mesh, 1, glass, modelLists[m], true);
                Render(mesh, 1, glass, modelListsNoShadow[m], false);
                Render(mesh, 2, tyre, modelLists[m], true);
                Render(mesh, 2, tyre, modelListsNoShadow[m], false);
            }
        }

        static void Render(Mesh mesh, int sub, Material mat, List<Matrix4x4> list, bool shadows)
        {
            if (list.Count == 0 || mat == null) return;
            var rp = new RenderParams(mat)
            {
                shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                receiveShadows = true,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 5000f),
            };
            Graphics.RenderMeshInstanced(rp, mesh, sub, list);
        }

        /// <summary>Box size and centre (in the car's frame) of a model, for its collider.</summary>
        public static void ColliderOf(int model, out Vector3 size, out Vector3 centre)
        {
            var t = Traffic.ParkedModel(Mathf.Clamp(model, 0, 2));
            size = new Vector3(t.width, t.height - 0.2f, t.length);
            centre = new Vector3(0f, 0.2f + (t.height - 0.2f) * 0.5f, 0f);
            if (Application.isPlaying) Destroy(t.mesh); else DestroyImmediate(t.mesh);
        }
    }
}
