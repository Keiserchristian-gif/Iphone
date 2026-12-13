using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.Game
{
    /// <summary>
    /// Street furniture of the city (tools/citypipeline/streets.py): lamps, benches, bins, bollards, bicycle stands,
    /// traffic lights, signs, bus stops, cabinets and advertising columns from OpenStreetMap, plus lamps along streets
    /// that have none mapped. The models are built here from boxes and cylinders and drawn instanced (one draw per type
    /// and material for everything near the camera and in view). Colliders are static children made at import
    /// (<see cref="Colliders"/>), so the drone hits them.
    /// </summary>
    [ExecuteAlways]
    public class StreetProps : MonoBehaviour
    {
        public enum Kind
        {
            LampMast, LampLantern, Bench, Bin, Bollard, BikeStand, SignalRed, SignalGreen, SignGiveWay, SignStop,
            SignZebra, BusStop, Cabinet, Litfass, Shelter, LampBridge
        }
        public const int KindCount = 16;

        // material slots
        public const int Anthracite = 0, Galvanised = 1, Wood = 2, LampGlass = 3, RedLight = 4, GreenLight = 5,
            SignWhite = 6, SignRed = 7, SignBlue = 8, Yellow = 9, DarkLens = 10, CabinetGrey = 11, Poster = 12,
            ShelterGlass = 13, SlotCount = 14;

        public const float ShadowDistance = 90f;

        [Tooltip("Per prop: x, y, z, yaw (degrees), kind")]
        public float[] props = new float[0];
        [Tooltip("One material per slot (see the constants)")]
        public Material[] materials;

        public int Count => props.Length / 5;

        // night: the lamp glass glows and every lamp throws a pool of light on what is below it
        Material poolMast, poolLantern, poolBridge;
        readonly List<Matrix4x4> poolsMast = new List<Matrix4x4>(256), poolsLantern = new List<Matrix4x4>(256), poolsBridge = new List<Matrix4x4>(64);
        const float PoolDistance = 170f;
        /// <summary>Test switch -dbgPools 0: no pools of light at night (to measure what they cost).</summary>
        static readonly bool DebugNoPools = Quality.DebugArg("-dbgPools") == 0;

        Mesh[] meshes;
        int[][] slots;                 // per kind: material slot of each sub-mesh
        Matrix4x4[] mats;
        Vector3[] centres;
        List<Matrix4x4>[] near, far;   // per kind: with / without shadows
        readonly Plane[] planes = new Plane[6];

        static float DrawDistance(Kind k)
        {
            switch (k)
            {
                case Kind.LampMast: case Kind.LampBridge: case Kind.LampLantern: case Kind.SignalRed: case Kind.SignalGreen:
                case Kind.Litfass: case Kind.Shelter:
                    return 600f;
                case Kind.Bollard: case Kind.BikeStand: case Kind.Bin:
                    return 160f;
                default:
                    return 260f;
            }
        }

        void OnEnable()
        {
            meshes = new Mesh[KindCount]; slots = new int[KindCount][];
            for (int k = 0; k < KindCount; k++) meshes[k] = Build((Kind)k, out slots[k]);
            int n = Count;
            mats = new Matrix4x4[n]; centres = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3(props[i * 5], props[i * 5 + 1], props[i * 5 + 2]);
                mats[i] = Matrix4x4.TRS(p, Quaternion.Euler(0f, props[i * 5 + 3], 0f), Vector3.one);
                centres[i] = p + Vector3.up;
            }
            near = new List<Matrix4x4>[KindCount]; far = new List<Matrix4x4>[KindCount];
            for (int k = 0; k < KindCount; k++) { near[k] = new List<Matrix4x4>(128); far[k] = new List<Matrix4x4>(256); }
            if (materials == null || materials.Length < SlotCount) materials = DefaultMaterials();
            // own copies of the lamp materials (the importer's assets stay as they are): colour by day, glow by night
            materials = (Material[])materials.Clone();
            materials[LampGlass] = Nachtlicht.Lamp(new Color(0.95f, 0.93f, 0.85f), new Color(5.5f, 3.6f, 1.7f));
            materials[RedLight] = Nachtlicht.Lamp(new Color(0.9f, 0.1f, 0.05f), new Color(4.6f, 0.22f, 0.10f));
            materials[GreenLight] = Nachtlicht.Lamp(new Color(0.1f, 0.85f, 0.3f), new Color(0.35f, 4.2f, 1.1f));
            var warm = new Color(1.0f, 0.68f, 0.34f);
            poolMast = Nachtlicht.Pool(warm, 10f, 8f, 1.35f);
            poolLantern = Nachtlicht.Pool(warm, 6.5f, 4f, 1.0f);
            // -dbgBridge <n>: n times the bridge lamps' strength and floor (to see where their light falls)
            int bd = Quality.DebugArg("-dbgBridge"); float bm = bd > 0 ? bd : 1f;
            poolBridge = Nachtlicht.Pool(new Color(1.0f, 0.74f, 0.42f), 17f, 10f, 1.6f * bm, 0.035f, bd == 99 ? 50f : 0.16f * bm);
            if (Application.isPlaying && Quality.DebugArg("-dbgBridge") > 0)
                for (int i = 0; i < props.Length / 5; i++)
                    if ((int)props[i * 5 + 4] == (int)Kind.LampBridge) Debug.Log("[Brueckenlampe] " + props[i * 5].ToString("F1") + " " + props[i * 5 + 1].ToString("F1") + " " + props[i * 5 + 2].ToString("F1"));
            if (Application.isPlaying)
            {
                foreach (var m in materials) ShaderWarmup.Register(m, meshes[0], true);
                ShaderWarmup.Register(poolMast, Nachtlicht.Box, true);
                ShaderWarmup.Register(poolLantern, Nachtlicht.Box, true);
                ShaderWarmup.Register(poolBridge, Nachtlicht.Box, true);
            }
        }

        void OnDisable()
        {
            if (meshes == null) return;
            foreach (var m in meshes) if (m != null) DestroyImmediate(m);
            meshes = null;
        }

        void LateUpdate()
        {
            using var _g = GcProbe.Measure("StreetProps.LateUpdate");
            var cam = Camera.main;
#if UNITY_EDITOR
            if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null)
                cam = UnityEditor.SceneView.lastActiveSceneView.camera;
#endif
            if (cam == null || meshes == null || mats == null) return;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var cp = cam.transform.position;
            for (int k = 0; k < KindCount; k++) { near[k].Clear(); far[k].Clear(); }
            poolsMast.Clear(); poolsLantern.Clear(); poolsBridge.Clear();
            bool night = Look.Night && Application.isPlaying && !DebugNoPools;
            float s2 = ShadowDistance * ShadowDistance;
            var size = new Vector3(3f, 9f, 3f);
            for (int i = 0; i < mats.Length; i++)
            {
                int k = Mathf.Clamp((int)props[i * 5 + 4], 0, KindCount - 1);
                float d2 = (centres[i] - cp).sqrMagnitude;
                float dd = DrawDistance((Kind)k);
                if (d2 > dd * dd) continue;
                if (night && d2 < PoolDistance * PoolDistance && (k == (int)Kind.LampMast || k == (int)Kind.LampLantern || k == (int)Kind.LampBridge))
                {
                    bool bridge = k == (int)Kind.LampBridge;
                    bool mast = k == (int)Kind.LampMast || bridge;
                    float r = bridge ? 17f : mast ? 10f : 6.5f, h = bridge ? 10f : mast ? 8f : 4f;
                    var pc = new Vector3(props[i * 5], props[i * 5 + 1], props[i * 5 + 2]);
                    if (GeometryUtility.TestPlanesAABB(planes, new Bounds(pc + Vector3.up * (h * 0.5f), new Vector3(r * 2f, h + 4f, r * 2f))))
                    {
                        // a mast's lamp hangs 1.5 m out from its foot, over the road: the pool is centred under it
                        var q = Quaternion.Euler(0f, props[i * 5 + 3], 0f);
                        if (mast) pc += q * new Vector3(0f, 0f, bridge ? 3.2f : 1.5f);
                        (bridge ? poolsBridge : mast ? poolsMast : poolsLantern).Add(Matrix4x4.TRS(pc, Quaternion.identity, new Vector3(r * 2f, h * 2f + 2f, r * 2f)));
                    }
                }
                bool shadow = d2 < s2;
                if (!shadow && !GeometryUtility.TestPlanesAABB(planes, new Bounds(centres[i] + Vector3.up * 3f, size))) continue;
                (shadow ? near[k] : far[k]).Add(mats[i]);
            }
            for (int k = 0; k < KindCount; k++)
            {
                var mesh = meshes[k];
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var mat = materials[slots[k][s]];
                    Render(mesh, s, mat, near[k], true);
                    Render(mesh, s, mat, far[k], false);
                }
            }
            if (night) { RenderPools(poolMast, poolsMast); RenderPools(poolLantern, poolsLantern); RenderPools(poolBridge, poolsBridge); }
        }

        static void RenderPools(Material mat, List<Matrix4x4> list)
        {
            if (mat == null || list.Count == 0) return;
            var rp = new RenderParams(mat)
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 5000f),
            };
            Graphics.RenderMeshInstanced(rp, Nachtlicht.Box, 0, list);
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

        // ------------------------------------------------------------------ colliders

        /// <summary>Box colliders of a kind in the prop's frame: (size, centre) pairs.</summary>
        public static (Vector3 size, Vector3 centre)[] Colliders(Kind k)
        {
            switch (k)
            {
                case Kind.LampMast: return new[] { (new Vector3(0.2f, 8f, 0.2f), new Vector3(0, 4f, 0)), (new Vector3(0.4f, 0.25f, 1.9f), new Vector3(0, 7.9f, 0.9f)) };
                case Kind.LampBridge: return new[] { (new Vector3(0.25f, 10f, 0.25f), new Vector3(0, 5f, 0)), (new Vector3(0.4f, 0.3f, 3.6f), new Vector3(0, 9.9f, 1.7f)) };
                case Kind.LampLantern: return new[] { (new Vector3(0.25f, 3.7f, 0.25f), new Vector3(0, 1.85f, 0)), (new Vector3(0.45f, 0.8f, 0.45f), new Vector3(0, 4.05f, 0)) };
                case Kind.Bench: return new[] { (new Vector3(1.8f, 0.5f, 0.55f), new Vector3(0, 0.25f, 0)), (new Vector3(1.8f, 0.45f, 0.12f), new Vector3(0, 0.72f, -0.24f)) };
                case Kind.Bin: return new[] { (new Vector3(0.45f, 1.0f, 0.45f), new Vector3(0, 0.5f, 0)) };
                case Kind.Bollard: return new[] { (new Vector3(0.2f, 0.9f, 0.2f), new Vector3(0, 0.45f, 0)) };
                case Kind.BikeStand: return new[] { (new Vector3(0.85f, 0.9f, 0.08f), new Vector3(0, 0.45f, 0)) };
                case Kind.SignalRed: case Kind.SignalGreen:
                    return new[] { (new Vector3(0.18f, 3.6f, 0.18f), new Vector3(0, 1.8f, 0)), (new Vector3(0.36f, 1.0f, 0.3f), new Vector3(0, 3.05f, 0.18f)) };
                case Kind.SignGiveWay: case Kind.SignStop: case Kind.SignZebra:
                    return new[] { (new Vector3(0.1f, 2.2f, 0.1f), new Vector3(0, 1.1f, 0)), (new Vector3(0.85f, 0.85f, 0.06f), new Vector3(0, 2.55f, 0.04f)) };
                case Kind.BusStop: return new[] { (new Vector3(0.1f, 2.4f, 0.1f), new Vector3(0, 1.2f, 0)), (new Vector3(0.5f, 0.9f, 0.12f), new Vector3(0, 2.6f, 0)) };
                case Kind.Cabinet: return new[] { (new Vector3(0.9f, 1.25f, 0.4f), new Vector3(0, 0.625f, 0)) };
                case Kind.Litfass: return new[] { (new Vector3(1.3f, 3.3f, 1.3f), new Vector3(0, 1.65f, 0)) };
                case Kind.Shelter: return new[] { (new Vector3(3.2f, 0.15f, 1.6f), new Vector3(0, 2.45f, 0)), (new Vector3(3.2f, 2.4f, 0.1f), new Vector3(0, 1.2f, -0.75f)) };
            }
            return new[] { (Vector3.one * 0.3f, Vector3.up * 0.15f) };
        }

        // ------------------------------------------------------------------ models

        /// <summary>The model of a kind: front = +z, standing on y = 0. slotsOut: material slot per sub-mesh.</summary>
        public static Mesh Build(Kind k, out int[] slotsOut)
        {
            var b = new PropBuilder();
            switch (k)
            {
                case Kind.LampMast:
                    b.Cylinder(Anthracite, Vector3.zero, 0.11f, 0.07f, 8f, 10);
                    b.Box(Anthracite, new Vector3(0, 7.95f, 0.75f), new Vector3(0.08f, 0.08f, 1.5f));
                    b.Box(Anthracite, new Vector3(0, 7.9f, 1.55f), new Vector3(0.32f, 0.14f, 0.7f));
                    b.Box(LampGlass, new Vector3(0, 7.82f, 1.55f), new Vector3(0.26f, 0.03f, 0.6f));
                    break;
                case Kind.LampBridge:
                    // a tall mast on the bridge's edge with a long arm over the carriageway
                    b.Cylinder(Galvanised, Vector3.zero, 0.15f, 0.09f, 10f, 10);
                    b.Box(Galvanised, new Vector3(0, 9.95f, 1.6f), new Vector3(0.1f, 0.1f, 3.2f));
                    b.Box(Anthracite, new Vector3(0, 9.9f, 3.4f), new Vector3(0.36f, 0.16f, 0.9f));
                    b.Box(LampGlass, new Vector3(0, 9.8f, 3.4f), new Vector3(0.3f, 0.03f, 0.8f));
                    break;
                case Kind.LampLantern:
                    b.Cylinder(Anthracite, Vector3.zero, 0.15f, 0.12f, 0.7f, 10);
                    b.Cylinder(Anthracite, new Vector3(0, 0.7f, 0), 0.075f, 0.06f, 3.0f, 10);
                    b.Box(Anthracite, new Vector3(0, 3.72f, 0), new Vector3(0.3f, 0.05f, 0.3f));
                    b.Frustum(LampGlass, new Vector3(0, 3.75f, 0), 0.15f, 0.22f, 0.5f, 4);
                    b.Frustum(Anthracite, new Vector3(0, 4.25f, 0), 0.26f, 0.05f, 0.22f, 4);
                    b.Cylinder(Anthracite, new Vector3(0, 4.47f, 0), 0.025f, 0.01f, 0.15f, 6);
                    break;
                case Kind.Bench:
                    for (int i = 0; i < 3; i++) b.Box(Wood, new Vector3(0, 0.44f, -0.16f + i * 0.15f), new Vector3(1.8f, 0.045f, 0.12f));
                    for (int i = 0; i < 2; i++) b.Box(Wood, new Vector3(0, 0.62f + i * 0.16f, -0.25f), new Vector3(1.8f, 0.11f, 0.035f));
                    foreach (float x in new[] { -0.75f, 0.75f })
                    {
                        b.Box(Anthracite, new Vector3(x, 0.21f, 0.12f), new Vector3(0.05f, 0.42f, 0.05f));
                        b.Box(Anthracite, new Vector3(x, 0.45f, -0.25f), new Vector3(0.05f, 0.9f, 0.05f));
                        b.Box(Anthracite, new Vector3(x, 0.41f, -0.03f), new Vector3(0.05f, 0.04f, 0.42f));
                    }
                    break;
                case Kind.Bin:
                    b.Cylinder(Anthracite, Vector3.zero, 0.04f, 0.04f, 1.0f, 8);
                    b.Cylinder(Galvanised, new Vector3(0, 0.35f, 0.18f), 0.19f, 0.2f, 0.6f, 12);
                    b.Cylinder(Anthracite, new Vector3(0, 0.95f, 0.18f), 0.21f, 0.21f, 0.03f, 12);
                    break;
                case Kind.Bollard:
                    b.Cylinder(Anthracite, Vector3.zero, 0.09f, 0.09f, 0.85f, 10);
                    b.Cylinder(SignWhite, new Vector3(0, 0.66f, 0), 0.093f, 0.093f, 0.08f, 10);
                    b.Frustum(Anthracite, new Vector3(0, 0.85f, 0), 0.09f, 0.03f, 0.06f, 10);
                    break;
                case Kind.BikeStand:
                    b.Box(Galvanised, new Vector3(-0.4f, 0.42f, 0), new Vector3(0.05f, 0.84f, 0.05f));
                    b.Box(Galvanised, new Vector3(0.4f, 0.42f, 0), new Vector3(0.05f, 0.84f, 0.05f));
                    b.Box(Galvanised, new Vector3(0, 0.86f, 0), new Vector3(0.85f, 0.05f, 0.05f));
                    b.Box(Galvanised, new Vector3(0, 0.35f, 0), new Vector3(0.8f, 0.04f, 0.04f));
                    break;
                case Kind.SignalRed: case Kind.SignalGreen:
                    b.Cylinder(Galvanised, Vector3.zero, 0.07f, 0.065f, 3.6f, 10);
                    b.Box(Anthracite, new Vector3(0, 3.05f, 0.16f), new Vector3(0.32f, 0.95f, 0.22f));
                    b.Box(Anthracite, new Vector3(0, 3.05f, 0.28f), new Vector3(0.46f, 1.1f, 0.02f));
                    for (int i = 0; i < 3; i++)
                    {
                        int slot = DarkLens;
                        if (i == 0 && k == Kind.SignalRed) slot = RedLight;
                        if (i == 2 && k == Kind.SignalGreen) slot = GreenLight;
                        b.Cylinder(slot, new Vector3(0, 3.35f - i * 0.3f, 0.29f), 0.1f, 0.1f, 0.03f, 12, Vector3.forward);
                        b.Box(Anthracite, new Vector3(0, 3.46f - i * 0.3f, 0.36f), new Vector3(0.24f, 0.02f, 0.12f));
                    }
                    // pedestrian light on the pole
                    b.Box(Anthracite, new Vector3(0, 2.0f, 0.12f), new Vector3(0.22f, 0.45f, 0.14f));
                    b.Box(k == Kind.SignalRed ? GreenLight : RedLight, new Vector3(0, k == Kind.SignalRed ? 1.9f : 2.1f, 0.2f), new Vector3(0.14f, 0.14f, 0.02f));
                    break;
                case Kind.SignGiveWay:
                    b.Cylinder(Galvanised, Vector3.zero, 0.035f, 0.035f, 2.95f, 8);
                    b.Polygon(SignRed, new Vector3(0, 2.55f, 0.05f), 0.5f, 3, 270f);
                    b.Polygon(SignWhite, new Vector3(0, 2.55f, 0.06f), 0.33f, 3, 270f);
                    b.Polygon(Galvanised, new Vector3(0, 2.55f, 0.04f), 0.5f, 3, 270f, back: true);
                    break;
                case Kind.SignStop:
                    b.Cylinder(Galvanised, Vector3.zero, 0.035f, 0.035f, 2.95f, 8);
                    b.Polygon(SignWhite, new Vector3(0, 2.55f, 0.05f), 0.42f, 8, 22.5f);
                    b.Polygon(SignRed, new Vector3(0, 2.55f, 0.06f), 0.38f, 8, 22.5f);
                    b.Polygon(Galvanised, new Vector3(0, 2.55f, 0.04f), 0.42f, 8, 22.5f, back: true);
                    break;
                case Kind.SignZebra:
                    b.Cylinder(Galvanised, Vector3.zero, 0.035f, 0.035f, 2.95f, 8);
                    b.Box(SignBlue, new Vector3(0, 2.55f, 0.05f), new Vector3(0.6f, 0.6f, 0.02f));
                    b.Polygon(SignWhite, new Vector3(0, 2.53f, 0.065f), 0.27f, 3, 90f);
                    break;
                case Kind.BusStop:
                    b.Cylinder(Galvanised, Vector3.zero, 0.04f, 0.04f, 2.9f, 8);
                    b.Cylinder(Yellow, new Vector3(0, 2.6f, 0), 0.22f, 0.22f, 0.03f, 20, Vector3.forward);
                    b.Box(SignWhite, new Vector3(0, 1.75f, 0.05f), new Vector3(0.45f, 0.6f, 0.04f));
                    break;
                case Kind.Cabinet:
                    b.Box(CabinetGrey, new Vector3(0, 0.62f, 0), new Vector3(0.9f, 1.24f, 0.36f));
                    b.Box(CabinetGrey, new Vector3(0, 1.26f, 0), new Vector3(0.94f, 0.04f, 0.4f));
                    break;
                case Kind.Litfass:
                    b.Cylinder(Anthracite, Vector3.zero, 0.62f, 0.62f, 0.25f, 20);
                    b.Cylinder(Poster, new Vector3(0, 0.25f, 0), 0.58f, 0.58f, 2.55f, 20);
                    b.Cylinder(Anthracite, new Vector3(0, 2.8f, 0), 0.66f, 0.66f, 0.12f, 20);
                    b.Frustum(Anthracite, new Vector3(0, 2.92f, 0), 0.6f, 0.15f, 0.35f, 20);
                    break;
                case Kind.Shelter:
                    foreach (float x in new[] { -1.5f, 1.5f })
                    {
                        b.Box(Anthracite, new Vector3(x, 1.2f, -0.7f), new Vector3(0.06f, 2.4f, 0.06f));
                        b.Box(Anthracite, new Vector3(x, 1.2f, 0.6f), new Vector3(0.06f, 2.4f, 0.06f));
                        b.Box(ShelterGlass, new Vector3(x, 1.25f, -0.05f), new Vector3(0.02f, 1.9f, 1.2f));
                    }
                    b.Box(ShelterGlass, new Vector3(0, 1.25f, -0.72f), new Vector3(2.94f, 1.9f, 0.02f));
                    b.Box(Anthracite, new Vector3(0, 2.45f, -0.05f), new Vector3(3.2f, 0.1f, 1.6f));
                    b.Box(Wood, new Vector3(0, 0.45f, -0.55f), new Vector3(1.8f, 0.04f, 0.3f));
                    break;
            }
            return b.ToMesh(k.ToString(), out slotsOut);
        }

        static Material[] DefaultMaterials()
        {
            var m = new Material[SlotCount];
            var cols = new[]
            {
                new Color(0.16f, 0.17f, 0.18f), new Color(0.6f, 0.62f, 0.63f), new Color(0.42f, 0.28f, 0.16f),
                new Color(0.95f, 0.93f, 0.85f), new Color(0.9f, 0.1f, 0.05f), new Color(0.1f, 0.85f, 0.3f),
                new Color(0.92f, 0.92f, 0.9f), new Color(0.75f, 0.06f, 0.06f), new Color(0.05f, 0.25f, 0.62f),
                new Color(0.95f, 0.8f, 0.1f), new Color(0.04f, 0.04f, 0.04f), new Color(0.74f, 0.73f, 0.67f),
                new Color(0.8f, 0.5f, 0.3f), new Color(0.6f, 0.7f, 0.75f),
            };
            for (int i = 0; i < m.Length; i++) m[i] = Traffic.MakeMaterial(cols[i], 0.4f);
            return m;
        }
    }

    /// <summary>Small helper that assembles box/cylinder props into a mesh with one sub-mesh per material slot.</summary>
    public class PropBuilder
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly Dictionary<int, List<int>> tris = new Dictionary<int, List<int>>();

        List<int> T(int slot)
        {
            if (!tris.TryGetValue(slot, out var l)) tris[slot] = l = new List<int>();
            return l;
        }

        void Quad(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) n.Add(nrm);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
            var t = T(slot);
            // front face towards nrm: Unity's front is clockwise seen from the front, i.e. Cross(b-a, c-a) along nrm
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
            else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
        }

        void Tri(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 nrm)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            for (int k = 0; k < 3; k++) n.Add(nrm);
            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up);
            var t = T(slot);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0) { t.Add(i); t.Add(i + 1); t.Add(i + 2); }
            else { t.Add(i); t.Add(i + 2); t.Add(i + 1); }
        }

        public void Box(int slot, Vector3 c, Vector3 size)
        {
            var h = size * 0.5f;
            Vector3[] ax = { Vector3.right, Vector3.up, Vector3.forward };
            float[] hs = { h.x, h.y, h.z };
            for (int k = 0; k < 3; k++)
                for (int s = -1; s <= 1; s += 2)
                {
                    var nrm = ax[k] * s;
                    var u = ax[(k + 1) % 3] * hs[(k + 1) % 3];
                    var w = ax[(k + 2) % 3] * hs[(k + 2) % 3];
                    var f = c + nrm * hs[k];
                    Quad(slot, f - u - w, f + u - w, f + u + w, f - u + w, nrm);
                }
        }

        /// <summary>Upright (or along `axis`) cylinder from base centre c, radius r0 at the base and r1 at the top.</summary>
        public void Cylinder(int slot, Vector3 c, float r0, float r1, float h, int seg, Vector3? axis = null)
        {
            Frustum(slot, c, r0, r1, h, seg, axis);
        }

        public void Frustum(int slot, Vector3 c, float r0, float r1, float h, int seg, Vector3? axis = null)
        {
            var up = axis ?? Vector3.up;
            var rot = Quaternion.FromToRotation(Vector3.up, up);
            if (axis.HasValue) c -= up * h * 0.5f;   // centred on c along the axis (discs, lenses)
            var top = c + up * h;
            for (int i = 0; i < seg; i++)
            {
                float a0 = (i + (seg == 4 ? 0.5f : 0f)) * Mathf.PI * 2f / seg, a1 = (i + 1 + (seg == 4 ? 0.5f : 0f)) * Mathf.PI * 2f / seg;
                var d0 = rot * new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                var d1 = rot * new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                var nrm = (rot * new Vector3(Mathf.Cos((a0 + a1) / 2), (r0 - r1) / Mathf.Max(h, 1e-3f), Mathf.Sin((a0 + a1) / 2))).normalized;
                Quad(slot, c + d0 * r0, c + d1 * r0, top + d1 * r1, top + d0 * r1, nrm);
                if (r1 > 1e-4f) Tri(slot, top, top + d0 * r1, top + d1 * r1, up);
                Tri(slot, c, c + d1 * r0, c + d0 * r0, -up);
            }
        }

        /// <summary>Flat regular polygon facing +z (or -z with back), radius r, first corner at angle `start` degrees.</summary>
        public void Polygon(int slot, Vector3 c, float r, int corners, float start, bool back = false)
        {
            var nrm = back ? Vector3.back : Vector3.forward;
            for (int i = 0; i < corners; i++)
            {
                float a0 = (start + i * 360f / corners) * Mathf.Deg2Rad, a1 = (start + (i + 1) * 360f / corners) * Mathf.Deg2Rad;
                Tri(slot, c, c + new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0) * r, c + new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0) * r, nrm);
            }
        }

        public Mesh ToMesh(string name, out int[] slotsOut)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            var keys = new List<int>(tris.Keys);
            keys.Sort();
            m.subMeshCount = keys.Count;
            for (int i = 0; i < keys.Count; i++) m.SetTriangles(tris[keys[i]], i);
            m.RecalculateBounds();
            slotsOut = keys.ToArray();
            return m;
        }
    }
}
