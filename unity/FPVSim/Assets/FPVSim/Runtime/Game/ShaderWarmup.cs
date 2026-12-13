using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.Game
{
    /// <summary>
    /// Shader and material warm-up at map load. Metal builds a pipeline state the first time a shader variant is drawn,
    /// which costs 20 to 300 ms: the first look at the night, a playground, the cable car or the foliage stuttered.
    /// Here every distinct shader variant of the scene is drawn once (a real mesh at a tiny size in front of the
    /// camera, with shadows, so the shadow pass is built too), hidden behind a black cover with a progress text, and
    /// the day/night look is switched over and back once so that the other look's variants and post effects exist.
    /// Code-made materials register with Register. Time stands still meanwhile. Not used by the photo tour.
    /// </summary>
    public class ShaderWarmup : MonoBehaviour
    {
        /// <summary>True while the warm-up runs (the benchmark waits for it).</summary>
        public static bool Busy { get; private set; }

        struct Item { public Material mat; public Mesh mesh; public int sub; public bool shadows, instanced; }
        static readonly List<Item> extra = new List<Item>();

        /// <summary>A material made in code (not on a renderer in the scene): drawn once during the warm-up.</summary>
        public static void Register(Material m, Mesh mesh, bool instanced = false, int sub = 0)
        {
            if (m != null && mesh != null) extra.Add(new Item { mat = m, mesh = mesh, sub = sub, shadows = true, instanced = instanced });
        }

        public static void Begin(SimManager owner, Camera cam)
        {
            if (Busy || cam == null) return;
            Busy = true;
            var w = owner.gameObject.AddComponent<ShaderWarmup>();
            w.cam = cam;
        }

        Camera cam;
        readonly List<Item> items = new List<Item>(512);
        string progress = "";
        float shown;
        Texture2D black;
        float oldScale;

        void Collect()
        {
            var seen = new HashSet<long>();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mats = r.sharedMaterials;
                var mesh = mf.sharedMesh;
                for (int i = 0; i < mats.Length && i < mesh.subMeshCount; i++)
                {
                    var m = mats[i];
                    if (m == null || m.shader == null) continue;
                    long key = Key(m, r.shadowCastingMode != ShadowCastingMode.Off, r.receiveShadows);
                    if (!seen.Add(key)) continue;
                    items.Add(new Item { mat = m, mesh = mesh, sub = i, shadows = r.shadowCastingMode != ShadowCastingMode.Off, instanced = m.enableInstancing });
                }
            }
            foreach (var e in extra) if (e.mat != null && e.mesh != null && seen.Add(Key(e.mat, e.shadows, true))) items.Add(e);
        }

        static long Key(Material m, bool shadows, bool receive)
        {
            long h = m.shader.GetInstanceID();
            foreach (var k in m.shaderKeywords) h = h * 31 + k.GetHashCode();
            h = h * 31 + (shadows ? 1 : 0) + (receive ? 2 : 0) + (m.renderQueue << 2);
            return h;
        }

        IEnumerator Start()
        {
            Busy = true;
            oldScale = Time.timeScale;
            Time.timeScale = 0f;
            black = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            black.SetPixel(0, 0, new Color(0.02f, 0.02f, 0.025f)); black.Apply();
            progress = "Lade Karte …";
            yield return null; yield return null;   // the scene settles, the cover shows
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Collect();
            int n = items.Count;
            const int Batch = 16;
            for (int i = 0; i < n; i += Batch)
            {
                progress = "Materialien vorbereiten " + Mathf.Min(n, i + Batch) + " / " + n;
                DrawBatch(i, Mathf.Min(n, i + Batch));
                yield return null;
            }
            // the other look: night variants of sky, post effects and glowing materials
            bool night = Look.Night;
            progress = night ? "Tagbeleuchtung vorbereiten" : "Nachtbeleuchtung vorbereiten";
            Look.SetNight(!night, save: false);
            for (int f = 0; f < 3; f++) { DrawBatch(0, n); yield return null; }
            Look.SetNight(night, save: false);
            for (int f = 0; f < 3; f++) { DrawBatch(0, n); yield return null; }
            Debug.Log("[Warmup] " + n + " Materialvarianten in " + sw.ElapsedMilliseconds + " ms");
            Time.timeScale = oldScale;
            Busy = false;
            Destroy(black);
            Destroy(this);
        }

        void OnDestroy() { if (Busy) { Time.timeScale = oldScale; Busy = false; } }

        void DrawBatch(int from, int to)
        {
            var t = cam.transform;
            var pos = t.position + t.forward * 3f;
            var mat = Matrix4x4.TRS(pos, Quaternion.identity, Vector3.one * 0.002f);
            for (int i = from; i < to; i++)
            {
                var it = items[i];
                var rp = new RenderParams(it.mat)
                {
                    shadowCastingMode = it.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    receiveShadows = true,
                    layer = 0,
                    worldBounds = new Bounds(pos, Vector3.one * 4f),
                };
                if (it.sub >= it.mesh.subMeshCount) continue;
                Graphics.RenderMesh(rp, it.mesh, it.sub, mat);
                if (it.instanced)
                {
                    var one = new[] { mat };
                    Graphics.RenderMeshInstanced(rp, it.mesh, it.sub, one);
                }
            }
        }

        void OnGUI()
        {
            if (!Busy) return;
            var prev = GUI.depth; GUI.depth = -1000;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), black);
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Max(14, Screen.height / 40) };
            st.normal.textColor = new Color(0.8f, 0.85f, 0.9f);
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "FPV Koblenz\n" + progress, st);
            GUI.depth = prev;
        }
    }
}
