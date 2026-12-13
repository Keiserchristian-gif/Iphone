using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Materials and meshes for the night: glowing lamps (FPVSim/Leuchte, colour by day, HDR glow by night) and the
    /// pools of light on the ground (FPVSim/Lichtpfuetze). The shaders are reached through two material assets in
    /// Resources (made by the editor, see Editor/NachtlichtAssets.cs), because a shader that no asset uses is left
    /// out of the built app.
    /// </summary>
    public static class Nachtlicht
    {
        static Material lampTemplate, poolTemplate, beamTemplate;
        static Mesh box;

        static Material Template(ref Material cache, string resource, string shaderName)
        {
            if (cache != null) return cache;
            cache = Resources.Load<Material>(resource);
            if (cache == null)
            {
                var sh = Shader.Find(shaderName);
                if (sh != null) cache = new Material(sh) { name = resource, enableInstancing = true };
            }
            return cache;
        }

        /// <summary>A lamp material: plain colour by day, glowing colour (HDR, above 1) by night.</summary>
        public static Material Lamp(Color day, Color night)
        {
            var t = Template(ref lampTemplate, "Leuchte", "FPVSim/Leuchte");
            if (t == null) return Traffic.MakeMaterial(day, 0.5f);
            var m = new Material(t) { enableInstancing = true };
            m.SetColor("_DayColor", day);
            m.SetColor("_NightColor", night);
            return m;
        }

        /// <summary>A pool of light: warm light of a lamp hanging `lampHeight` metres above the centre of a box 2 x radius wide.</summary>
        public static Material Pool(Color light, float radius, float lampHeight, float strength, float falloff = 0.06f, float floor = 0.045f)
        {
            var t = Template(ref poolTemplate, "Lichtpfuetze", "FPVSim/Lichtpfuetze");
            if (t == null) return null;
            var m = new Material(t) { enableInstancing = true };
            m.SetColor("_LightColor", light);
            m.SetFloat("_Radius", radius);
            m.SetFloat("_LampHeight", lampHeight);
            m.SetFloat("_Strength", strength);
            m.SetFloat("_Falloff", falloff);
            m.SetFloat("_Floor", floor);
            return m;
        }

        /// <summary>The beam of a car's low beams (Scheinwerfer.shader): a box in front of the car, lit from the depth image.</summary>
        public static Material Beam(Color light, float strength)
        {
            var t = Template(ref beamTemplate, "Scheinwerfer", "FPVSim/Scheinwerfer");
            if (t == null) return null;
            var m = new Material(t) { enableInstancing = true };
            m.SetColor("_LightColor", light);
            m.SetFloat("_Strength", strength);
            return m;
        }

        /// <summary>A unit cube centred on the origin, the volume a pool of light is drawn in.</summary>
        public static Mesh Box
        {
            get
            {
                if (box != null) return box;
                var v = new Vector3[8];
                for (int i = 0; i < 8; i++) v[i] = new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f);
                var t = new[]
                {
                    0, 2, 1, 1, 2, 3,   4, 5, 6, 5, 7, 6,   0, 1, 4, 1, 5, 4,
                    2, 6, 3, 3, 6, 7,   0, 4, 2, 2, 4, 6,   1, 3, 5, 3, 7, 5,
                };
                box = new Mesh { name = "Lichtvolumen", vertices = v, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one) };
                return box;
            }
        }
    }
    /// <summary>Floodlights on the Kaiser-Wilhelm monument at night: four pools of warm-white light around its foot that also climb its walls.</summary>
    public class Strahler : MonoBehaviour
    {
        static readonly Vector2[] Spots = { new Vector2(-14f, 0f), new Vector2(14f, 0f), new Vector2(0f, -14f), new Vector2(0f, 14f) };
        Material pool;
        readonly System.Collections.Generic.List<Matrix4x4> list = new System.Collections.Generic.List<Matrix4x4>(4);
        readonly System.Collections.Generic.List<Vector3> feet = new System.Collections.Generic.List<Vector3>(4);

        /// <summary>Adds the floodlights to the monument if the scene has one (Koblenz).</summary>
        public static void Ensure()
        {
            if (!Application.isPlaying) return;
            var go = GameObject.Find("Deutsches Eck – Kaiser-Wilhelm-Denkmal");
            if (go != null && go.GetComponent<Strahler>() == null) go.AddComponent<Strahler>();
        }

        void Start()
        {
            // ground height at each spot (the statue itself stands in the middle, so the rays go down beside it)
            foreach (var o in Spots)
            {
                var from = new Vector3(-55.5f + o.x, 400f, -56f + o.y);
                if (Physics.Raycast(from, Vector3.down, out var hit, 800f)) feet.Add(hit.point);
            }
            pool = Nachtlicht.Pool(new Color(1.0f, 0.80f, 0.52f), 26f, 14f, 1.6f, 0.004f);
        }

        void LateUpdate()
        {
            using var _g = GcProbe.Measure("Strahler.LateUpdate");
            if (feet.Count == 0 || pool == null || !Look.Night) return;
            list.Clear();
            foreach (var f in feet) list.Add(Matrix4x4.TRS(f, Quaternion.identity, new Vector3(52f, 32f, 52f)));
            var rp = new RenderParams(pool)
            {
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 5000f),
            };
            Graphics.RenderMeshInstanced(rp, Nachtlicht.Box, 0, list);
        }
    }
}
