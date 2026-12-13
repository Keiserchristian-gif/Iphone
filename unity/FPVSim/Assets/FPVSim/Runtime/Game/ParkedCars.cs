using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.Game
{
    /// <summary>
    /// The parked cars of the city (tools/citypipeline/parking.py: kerbside parking from OpenStreetMap, car parks,
    /// and cars seen in the aerial image). They use the traffic's car models and paints and are drawn instanced: one
    /// draw per model, sub-mesh and paint for all cars near the camera and in view. Close cars get the detailed model,
    /// the others the far model, and only cars within the shadow distance cast shadows. Each car has a static box
    /// collider (built at import, children of this object), so the drone hits them.
    /// </summary>
    [ExecuteAlways]
    public class ParkedCars : MonoBehaviour
    {
        public const float DrawDistance = 450f, ShadowDistance = 140f, DetailDistance = 70f;
        const int Tiers = 3;   // 0 detailed model with shadow, 1 far model with shadow, 2 far model without

        [Tooltip("Per car: x, y, z, yaw (degrees), model (0..2), paint (index into the paints)")]
        public float[] cars = new float[0];
        public Material[] paints;
        public Material glass, tyre, silver, tailLight;
        Material headLight;

        Traffic.CarType[] models;
        Matrix4x4[] mats;          // per car, built once
        Vector3[] centres;
        // per tier, model and paint: the matrices to draw this frame
        List<Matrix4x4>[,,] paintLists;
        List<Matrix4x4>[,] modelLists;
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
            paintLists = new List<Matrix4x4>[Tiers, 3, np];
            modelLists = new List<Matrix4x4>[Tiers, 3];
            for (int t = 0; t < Tiers; t++)
                for (int m = 0; m < 3; m++)
                {
                    modelLists[t, m] = new List<Matrix4x4>(256);
                    for (int k = 0; k < np; k++) paintLists[t, m, k] = new List<Matrix4x4>(64);
                }
            if (paints == null || paints.Length == 0)
            {
                paints = new Material[Traffic.PaintColours.Length];
                for (int i = 0; i < paints.Length; i++) paints[i] = Traffic.MakeMaterial(Traffic.PaintColours[i], Traffic.PaintSmoothness, Traffic.PaintMetallic);
            }
            if (glass == null) glass = Traffic.MakeMaterial(Traffic.GlassColour, Traffic.GlassSmoothness, Traffic.GlassMetallic);
            if (tyre == null) tyre = Traffic.MakeMaterial(Traffic.TyreColour, 0.2f);
            if (silver == null) silver = Traffic.MakeMaterial(Traffic.SilverColour, Traffic.SilverSmoothness, Traffic.SilverMetallic);
            if (tailLight == null || tailLight.shader == null || tailLight.shader.name != "FPVSim/Leuchte") tailLight = Traffic.TailLightMaterial();
            if (headLight == null) headLight = Traffic.HeadLightMaterial();
            if (Application.isPlaying)
            {
                var wm = models[0].mesh;
                foreach (var m in paints) ShaderWarmup.Register(m, wm, true);
                foreach (var m in new[] { glass, tyre, silver, tailLight, headLight }) ShaderWarmup.Register(m, wm, true);
            }
        }

        void OnDisable()
        {
            if (models == null) return;
            foreach (var m in models)
            {
                if (m.mesh != null) DestroyImmediate(m.mesh);
                if (m.far != null) DestroyImmediate(m.far);
            }
            models = null;
        }

        void LateUpdate()
        {
            using var _g = GcProbe.Measure("ParkedCars.LateUpdate");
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
            int np = paintLists.GetLength(2);
            for (int t = 0; t < Tiers; t++)
                for (int m = 0; m < 3; m++)
                {
                    modelLists[t, m].Clear();
                    for (int k = 0; k < np; k++) paintLists[t, m, k].Clear();
                }
            float d2max = DrawDistance * DrawDistance, s2 = ShadowDistance * ShadowDistance, n2 = DetailDistance * DetailDistance;
            var size = new Vector3(5.5f, 2.4f, 5.5f);
            for (int i = 0; i < mats.Length; i++)
            {
                float d2 = (centres[i] - cp).sqrMagnitude;
                if (d2 > d2max) continue;
                int tier = d2 < n2 ? 0 : d2 < s2 ? 1 : 2;
                // shadow casters behind the camera still matter; only cull by the frustum beyond the shadow range
                if (tier == 2 && !GeometryUtility.TestPlanesAABB(planes, new Bounds(centres[i], size))) continue;
                int model = Mathf.Clamp((int)cars[i * 6 + 4], 0, 2);
                int paint = Mathf.Clamp((int)cars[i * 6 + 5], 0, np - 1);
                modelLists[tier, model].Add(mats[i]);
                paintLists[tier, model, paint].Add(mats[i]);
            }
            for (int t = 0; t < Tiers; t++)
                for (int m = 0; m < 3; m++)
                {
                    var mesh = t == 0 ? models[m].mesh : models[m].far;
                    bool shadows = t < 2;
                    for (int k = 0; k < np; k++) Render(mesh, CarBody.Paint, paints[k], paintLists[t, m, k], shadows);
                    Render(mesh, CarBody.Glass, glass, modelLists[t, m], shadows);
                    Render(mesh, CarBody.Dark, tyre, modelLists[t, m], shadows);
                    Render(mesh, CarBody.Silver, silver, modelLists[t, m], shadows);
                    Render(mesh, CarBody.TailLight, tailLight, modelLists[t, m], shadows);
                    Render(mesh, CarBody.HeadLight, headLight, modelLists[t, m], shadows);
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
            foreach (var mesh in new[] { t.mesh, t.far })
                if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        }
    }
}
