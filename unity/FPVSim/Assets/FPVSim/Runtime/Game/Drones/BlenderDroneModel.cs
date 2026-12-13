using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FPVSim.Game
{
    /// <summary>
    /// Description of a drone model that was built in Blender (tools/drohnen/&lt;name&gt;/export.py) and lies as FBX in a Resources folder:
    /// Resources/Drones/&lt;spec id&gt;/&lt;spec id&gt;.fbx plus &lt;spec id&gt;_model.json (this class) and the textures next to it.
    /// DroneRig.TryBuildBlender loads it for every QuadSpec whose id has such a folder, so a new drone needs no code, only the files.
    ///
    /// Naming rules in the FBX (Unity axes: y up, z forward, metres; the object names carry the roles):
    ///  * Propeller_XX         one empty per motor (XX free, e.g. FL), origin on the shaft, spins about its local axis that points up.
    ///                         Children: *_Broken* (the snapped prop, hidden until the simulation breaks it), *_Blur* (motion blur disc,
    ///                         faded in with rpm), *_Hub* (motor bell, shaft, nut: spin along and stay visible when the blades blur
    ///                         or break), everything else is the whole prop.
    ///  * other objects ending in _XX or containing _XX_ (motor, wires, screws of that corner) move with that corner when an arm folds.
    ///  * Guard_XX* / GuardStub_XX*  whole guard and the broken stub left behind (whoops/cinewhoops: LoseGuard).
    ///  * Cracks*              shown after a hard hit.   Battery*  hidden for the photo tour's bare-frame views (DroneRig.PhotoNoPack).
    ///  * cameraNode           group that tilts with the camera angle, origin at the hinge; lensNode marks the lens (FPV view).
    ///  * Axis_Up / Axis_Front / Axis_Right   empties 5 cm up, forward, right of the origin; the model is turned (and mirrored) to match,
    ///                         so the FBX axis settings of the exporter do not matter.
    ///  * mesh suffix _L0/_L1/_L2 (optional _L3)   levels for one LODGroup (Unity's own _LOD0 suffix is avoided on purpose: it would
    ///                         build nested groups); with _L3 meshes lodHeights has four entries.
    ///  * Collider*            separate collision shapes, kept as data and never drawn (the flight model uses QuadController's collider).
    /// Materials are looked up by the FBX material name: Resources/Drones/&lt;id&gt;/Materials/&lt;name&gt;.mat (made by the editor before a build,
    /// so the shader variants end up in the app) or made at runtime from the table below.
    /// </summary>
    [Serializable]
    public sealed class BlenderDroneModel
    {
        public string cameraNode = "Camera";
        public string lensNode = "FPV_Camera";
        public float designTiltDeg = 25f;              // camera angle the model was built with
        public float[] lodHeights = { 0.16f, 0.045f, 0.004f };
        public float blurRpmStart = 4000f, blurRpmFull = 16000f;   // prop blur disc fades in between these
        public float blurHideBlades = 0.65f;            // above this blur strength the sharp blades are hidden
        public BlenderDroneMaterial[] materials = new BlenderDroneMaterial[0];

        public const string Root = "Drones/";

        public static string Folder(string id) => Root + id + "/";

        public static GameObject LoadPrefab(string id) => string.IsNullOrEmpty(id) ? null : Resources.Load<GameObject>(Folder(id) + id);

        public static BlenderDroneModel LoadDef(string id)
        {
            var t = string.IsNullOrEmpty(id) ? null : Resources.Load<TextAsset>(Folder(id) + id + "_model");
            if (t == null) return new BlenderDroneModel();
            var d = JsonUtility.FromJson<BlenderDroneModel>(t.text) ?? new BlenderDroneModel();
            if (d.materials == null) d.materials = new BlenderDroneMaterial[0];
            return d;
        }

        public BlenderDroneMaterial Find(string name)
        {
            foreach (var m in materials) if (m != null && m.name == name) return m;
            return null;
        }

        // ------------------------------------------------------------------ materials (shared by all rigs of the same model)

        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        /// <summary>The material for an FBX material name: the prepared asset, else built from the table, else a plain grey.</summary>
        public Material Get(string id, string name)
        {
            name = Clean(name);
            string key = id + "/" + name;
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = Resources.Load<Material>(Folder(id) + "Materials/" + name);
            var row = m != null ? Find(name) : null;
            if (row != null && row.queue > 0 && m.renderQueue != row.queue)
            {
                // URP resets the queue of an opaque Lit .mat to 2000 when it imports the asset; the table's queue (2600: drawn after
                // the SSAO depth pass, so the small model is not darkened and speckled by ambient occlusion) is put back on a copy.
                m = new Material(m) { name = m.name, renderQueue = row.queue };
            }
            if (m == null)
            {
                var d = Find(name) ?? new BlenderDroneMaterial { name = name };
                m = Make(d, tex => string.IsNullOrEmpty(tex) ? null : Resources.Load<Texture2D>(Folder(id) + StripExt(tex)));
            }
            cache[key] = m;
            return m;
        }

        public static string Clean(string n)
        {
            if (string.IsNullOrEmpty(n)) return "";
            n = n.Replace(" (Instance)", "");
            int dot = n.LastIndexOf('.');                   // Blender duplicates: "Name.001"
            if (dot > 0 && dot + 4 == n.Length && char.IsDigit(n[n.Length - 1])) n = n.Substring(0, dot);
            return n;
        }

        public static string StripExt(string f)
        {
            int dot = f.LastIndexOf('.');
            return dot > 0 ? f.Substring(0, dot) : f;
        }

        /// <summary>URP/Lit from the table; used at runtime and by the editor (BlenderDroneAssets) to write the .mat assets.</summary>
        public static Material Make(BlenderDroneMaterial d, Func<string, Texture2D> tex)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = d.name, enableInstancing = true };
            Color c = d.color != null && d.color.Length >= 3 ? new Color(d.color[0], d.color[1], d.color[2], d.color.Length > 3 ? d.color[3] : 1f) : new Color(0.6f, 0.6f, 0.6f, 1f);
            m.color = c;
            Set(m, "_BaseColor", c);
            Set(m, "_Smoothness", d.smooth);
            Set(m, "_Metallic", d.metal);
            var albedo = tex(d.albedo);
            if (albedo != null) { m.mainTexture = albedo; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo); }
            var normal = tex(d.normal);
            if (normal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                Set(m, "_BumpScale", d.normalScale);
                m.EnableKeyword("_NORMALMAP");
            }
            var mask = tex(d.mask);                         // metal in R, smoothness in A (URP's metallic map)
            if (mask != null && m.HasProperty("_MetallicGlossMap"))
            {
                m.SetTexture("_MetallicGlossMap", mask);
                Set(m, "_Smoothness", 1f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (d.emission != null && d.emission.Length >= 3 && d.emission[0] + d.emission[1] + d.emission[2] > 0f)
            {
                Set(m, "_EmissionColor", new Color(d.emission[0], d.emission[1], d.emission[2]));
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (d.twoSided) Set(m, "_Cull", 0f);
            if (!d.receiveShadows) { Set(m, "_ReceiveShadows", 0f); m.EnableKeyword("_RECEIVE_SHADOWS_OFF"); }
            if (d.transparent)
            {
                Set(m, "_Surface", 1f);
                Set(m, "_Blend", 0f);
                Set(m, "_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                Set(m, "_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                Set(m, "_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                Set(m, "_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                Set(m, "_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetShaderPassEnabled("DepthOnly", false);
                m.SetShaderPassEnabled("ShadowCaster", false);
                m.renderQueue = d.queue > 0 ? d.queue : 3000;
            }
            else if (d.queue > 0) m.renderQueue = d.queue;   // 2600: after the SSAO depth pass, like the procedural drones (thin parts stay bright)
            return m;
        }

        static void Set(Material m, string p, float v) { if (m.HasProperty(p)) m.SetFloat(p, v); }
        static void Set(Material m, string p, Color v) { if (m.HasProperty(p)) m.SetColor(p, v); }

        /// <summary>Frees the runtime-made materials (tests).</summary>
        public static void ClearCache()
        {
            foreach (var kv in cache) if (kv.Value != null && !IsAsset(kv.Value)) Object.DestroyImmediate(kv.Value);
            cache.Clear();
        }

        static bool IsAsset(Object o)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.Contains(o);
#else
            return false;
#endif
        }
    }

    [Serializable]
    public sealed class BlenderDroneMaterial
    {
        public string name = "";
        public float[] color = { 0.6f, 0.6f, 0.6f, 1f };   // sRGB, alpha
        public float smooth = 0.5f, metal;
        public bool transparent, twoSided, receiveShadows = true;
        public int queue;                                   // 0: shader default
        public string albedo = "", normal = "", mask = "";  // file names in the model folder (extension is dropped)
        public float normalScale = 1f;
        public float[] emission = new float[0];
    }
}
