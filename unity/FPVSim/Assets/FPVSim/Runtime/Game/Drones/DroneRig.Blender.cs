using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.Game
{
    /// <summary>
    /// Drones built in Blender (see BlenderDroneModel for the files and naming rules). Any QuadSpec id with a model folder in Resources
    /// gets it; without one, or with -prozedural on the command line, the procedural models of the other DroneRig parts are used.
    /// Only the look changes: physics, colliders and flight values stay with QuadController and the presets. Props spin and break,
    /// guards come off and the camera follows its angle through the same Corner/Tick machinery as the procedural models.
    /// </summary>
    public sealed partial class DroneRig
    {
        /// <summary>False: always the procedural models (command line -prozedural, tests of the old models).</summary>
        public static bool UseBlenderModels = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-prozedural") < 0;

        /// <summary>True when this rig shows a Blender model.</summary>
        public bool FromBlender { get; private set; }

        BlenderDroneModel bdef;
        Transform camTilt;
        Quaternion camTiltRest;
        Vector3 camTiltAxis;
        float camTiltShown = float.NaN;
        MaterialPropertyBlock blurBlock;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Regex LodSuffix = new Regex(@"_L(\d)$");
        static readonly Regex PropName = new Regex(@"^Propeller_([A-Za-z0-9]+)$");

        bool TryBuildBlender()
        {
            if (!UseBlenderModels) return false;
            var prefab = BlenderDroneModel.LoadPrefab(spec.id);
            if (prefab == null) return false;
            var holder = new GameObject("Blender " + spec.id).transform;
            holder.SetParent(root, false);
            try
            {
                if (BuildBlender(prefab, holder)) { FromBlender = true; return true; }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("FPV Sim: Blender-Modell " + spec.id + " nicht nutzbar, prozedurales Modell: " + e.Message);
            }
            Object.Destroy(holder.gameObject);
            for (int i = 0; i < 4; i++) corners[i] = null;
            crack = null;
            camTilt = null;
            TriangleCount = 0;
            return false;
        }

        bool BuildBlender(GameObject prefab, Transform holder)
        {
            bdef = BlenderDroneModel.LoadDef(spec.id);
            var inst = Object.Instantiate(prefab, holder, false);
            inst.name = prefab.name;
            var all = inst.GetComponentsInChildren<Transform>(true);
            foreach (var t in all) t.gameObject.layer = layer;

            // materials by name; transparent parts cast no shadow, props get none (a duct would paint them black)
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var src = r.sharedMaterials;
                var mats = new Material[src.Length];
                bool clear = false;
                for (int k = 0; k < src.Length; k++)
                {
                    mats[k] = bdef.Get(spec.id, src[k] != null ? src[k].name : "");
                    clear |= mats[k].renderQueue >= 3000;
                }
                r.sharedMaterials = mats;
                if (clear) r.shadowCastingMode = ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                if (r.gameObject.name.StartsWith("Collider")) r.enabled = false;   // separate collision shapes: data only, never drawn
            }

            // axes: FBX exporters and importers disagree about axis conversion, so the model carries markers 5 cm up (Axis_Up), forward
            // (Axis_Front) and right (Axis_Right) of its origin; the instance is turned (and mirrored if needed) until they point that way
            AlignAxes(inst.transform);
            // without markers: the lens must be in front (+z); a model exported the wrong way round is turned once, with a warning
            var lens = FindNode(inst.transform, bdef.lensNode);
            if (FindNode(inst.transform, "Axis_Up") == null && lens != null && root.InverseTransformPoint(lens.position).z < 0f)
            {
                inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * inst.transform.localRotation;
                Debug.LogWarning("FPV Sim: Blender-Modell " + spec.id + " zeigt nach hinten, um 180 Grad gedreht");
            }

            // height: the lowest visible point on the frame's underside (as the collider: centre 0.3 h, height h)
            float minY = float.MaxValue;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                var n = mf.gameObject.name;
                if (mf.sharedMesh == null || n.Contains("_Blur") || n.Contains("_Broken") || n.StartsWith("GuardStub") || n.StartsWith("Collider")) continue;
                var lm = LodSuffix.Match(n);
                if (lm.Success && lm.Groups[1].Value != "0") continue;
                var b = mf.sharedMesh.bounds;
                var M = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var p = M.MultiplyPoint3x4(new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z));
                    minY = Mathf.Min(minY, p.y);
                }
            }
            if (minY < float.MaxValue) holder.localPosition = new Vector3(0f, yb - minY, 0f);

            // corners: the propeller nearest to each motor of the simulation; that corner's parts move along with it
            var props = new List<Transform>();
            foreach (var t in all) if (PropName.IsMatch(t.name)) props.Add(t);
            if (props.Count < 4) { Debug.LogWarning("FPV Sim: Blender-Modell " + spec.id + ": " + props.Count + " Propeller gefunden"); return false; }
            var used = new HashSet<Transform>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 m = MotorXZ(i);
                Transform best = null;
                float bd = float.MaxValue;
                foreach (var p in props)
                {
                    if (used.Contains(p)) continue;
                    var lp = root.InverseTransformPoint(p.position);
                    float d = (lp.x - m.x) * (lp.x - m.x) + (lp.z - m.z) * (lp.z - m.z);
                    if (d < bd) { bd = d; best = p; }
                }
                used.Add(best);
                SetupCorner(i, best, inst.transform, holder);
            }

            // cracks, pack
            foreach (var t in all)
            {
                if (t == null) continue;
                if (t.name.StartsWith("Cracks") && crack == null) { crack = t.gameObject; crack.SetActive(false); }
                if (PhotoNoPack && t.name.StartsWith("Battery") && t.parent != null && !t.parent.name.StartsWith("Battery")) t.gameObject.SetActive(false);
            }

            // camera hinge: turned by (current angle - design angle) about the drone's right axis
            camTilt = FindNode(inst.transform, bdef.cameraNode);
            if (camTilt != null)
            {
                camTiltRest = camTilt.localRotation;
                camTiltAxis = camTilt.parent != null ? camTilt.parent.InverseTransformDirection(root.right) : Vector3.right;
                UpdateCameraTilt();
            }

            BuildLods(holder);
            blurBlock = new MaterialPropertyBlock();
            return true;
        }

        void AlignAxes(Transform inst)
        {
            Transform up = FindNode(inst, "Axis_Up"), fw = FindNode(inst, "Axis_Front"), rt = FindNode(inst, "Axis_Right");
            if (up == null || fw == null) return;
            var parent = inst.parent;
            Vector3 o = parent.InverseTransformPoint(inst.position);
            Vector3 u = (parent.InverseTransformPoint(up.position) - o).normalized;
            Vector3 f = (parent.InverseTransformPoint(fw.position) - o).normalized;
            inst.localRotation = Quaternion.Inverse(Quaternion.LookRotation(f, u)) * inst.localRotation;
            if (rt != null && parent.InverseTransformPoint(rt.position).x - parent.InverseTransformPoint(inst.position).x < 0f)
            {
                var mirror = new GameObject("Mirror").transform;   // mirrored on import: put the right side back on the right
                mirror.gameObject.layer = layer;
                mirror.SetParent(parent, false);
                mirror.localScale = new Vector3(-1f, 1f, 1f);
                inst.SetParent(mirror, false);
            }
        }

        void SetupCorner(int i, Transform prop, Transform modelRoot, Transform holder)
        {
            var match = PropName.Match(prop.name);
            string key = match.Groups[1].Value;
            var c = new Corner();
            Vector3 m = MotorXZ(i);
            var kink = new GameObject("Corner " + i + " " + key).transform;
            kink.gameObject.layer = layer;
            kink.SetParent(holder, false);
            kink.position = root.TransformPoint(new Vector3(m.x, yb, m.z));
            kink.rotation = root.rotation;
            c.kink = kink;
            c.armDir = m.sqrMagnitude > 1e-9f ? m.normalized : Vector3.forward;
            c.spinDir = quad.Dyn.Spin[i] >= 0f ? 1f : -1f;
            c.dirIdx = c.spinDir > 0f ? 0 : 1;

            // everything of this corner (topmost matches only) moves with the kink; guards go into their own switchable groups
            var full = Group("Guard " + i, kink);
            var stub = Group("Guard broken " + i, kink);
            var tag = new Regex("_" + Regex.Escape(key) + "(_|$)");
            var mine = new List<Transform>();
            foreach (var t in modelRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t == modelRoot || !tag.IsMatch(t.name)) continue;
                bool top = true;
                for (var a = t.parent; a != null && a != modelRoot; a = a.parent) if (tag.IsMatch(a.name)) { top = false; break; }
                if (top) mine.Add(t);
            }
            foreach (var t in mine)
            {
                if (t.name.StartsWith("GuardStub")) t.SetParent(stub, true);
                else if (t.name.StartsWith("Guard")) t.SetParent(full, true);
                else t.SetParent(kink, true);
            }
            c.guardFull = full.childCount > 0 ? full.gameObject : null;
            c.guardStub = stub.childCount > 0 ? stub.gameObject : null;
            if (c.guardStub != null) c.guardStub.SetActive(false);

            // the prop: whole, broken and blur parts below its spinning pivot
            c.spin = prop;
            c.spinAxis = prop.InverseTransformDirection(root.up).normalized;
            var whole = Group("Whole", prop);
            var broken = Group("Broken", prop);
            var blur = new List<Renderer>();
            var kids = new List<Transform>();
            foreach (Transform ch in prop) if (ch != whole && ch != broken) kids.Add(ch);
            foreach (var ch in kids)
            {
                if (ch.name.Contains("_Blur")) { blur.AddRange(ch.GetComponentsInChildren<Renderer>(true)); continue; }
                if (ch.name.Contains("_Hub")) continue;   // motor bell, shaft, nut: spin along, stay visible when the blades blur or break
                ch.SetParent(ch.name.Contains("_Broken") ? broken : whole, true);
            }
            foreach (var r in prop.GetComponentsInChildren<Renderer>(true)) r.receiveShadows = false;
            c.propWhole = whole.gameObject;
            c.propBroken = broken.childCount > 0 ? broken.gameObject : null;
            if (c.propBroken != null) c.propBroken.SetActive(false);
            c.blur = blur.ToArray();
            foreach (var r in c.blur) r.enabled = false;
            if (blur.Count > 0)
            {
                var mat = blur[0].sharedMaterial;
                c.blurColor = mat != null && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : new Color(1f, 1f, 1f, 0.3f);
            }
            prop.localRotation = prop.localRotation * Quaternion.AngleAxis(i * 37f, c.spinAxis);   // not all four blades in step
            corners[i] = c;
        }

        Transform Group(string name, Transform parent)
        {
            var g = new GameObject(name).transform;
            g.gameObject.layer = layer;
            g.SetParent(parent, false);
            return g;
        }

        static Transform FindNode(Transform t, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
            return null;
        }

        /// <summary>One LODGroup over the whole model: meshes named *_L0.._L3 go into their level, unmarked ones into every level.
        /// Three levels unless the model has _L3 meshes (then four; lodHeights needs one entry per level).</summary>
        void BuildLods(Transform holder)
        {
            const int MaxLevels = 4;
            var levels = new List<Renderer>[MaxLevels];
            for (int k = 0; k < MaxLevels; k++) levels[k] = new List<Renderer>();
            bool any = false;
            int tris0 = 0, top = 2;
            var rs = holder.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rs)
            {
                var lm = LodSuffix.Match(r.gameObject.name);
                if (lm.Success) top = Mathf.Max(top, Mathf.Min(int.Parse(lm.Groups[1].Value), MaxLevels - 1));
            }
            int count = top + 1;
            foreach (var r in rs)
            {
                if (!r.enabled) continue;                     // collision shapes
                var lm = LodSuffix.Match(r.gameObject.name);
                int lvl = lm.Success ? Mathf.Clamp(int.Parse(lm.Groups[1].Value), 0, count - 1) : -1;
                any |= lm.Success;
                for (int k = 0; k < count; k++) if (lvl < 0 || lvl == k) levels[k].Add(r);
                bool counted = lvl <= 0 && !r.gameObject.name.Contains("_Broken") && !r.gameObject.name.StartsWith("GuardStub") && !r.gameObject.name.Contains("_Blur");
                var mf = r.GetComponent<MeshFilter>();
                if (counted && mf != null && mf.sharedMesh != null)
                    for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) tris0 += (int)mf.sharedMesh.GetIndexCount(s) / 3;
            }
            TriangleCount = tris0;
            if (!any) return;
            var lg = holder.gameObject.AddComponent<LODGroup>();
            var h = bdef.lodHeights != null && bdef.lodHeights.Length >= count ? bdef.lodHeights
                : count == 4 ? new[] { 0.30f, 0.10f, 0.03f, 0.004f } : new[] { 0.16f, 0.045f, 0.004f };
            var lods = new LOD[count];
            for (int k = 0; k < count; k++) lods[k] = new LOD(h[k], levels[k].ToArray());
            lg.SetLODs(lods);
            lg.RecalculateBounds();
        }

        void UpdateCameraTilt()
        {
            if (camTilt == null) return;
            float tilt = spec.frame.cameraTiltDeg;
            if (tilt == camTiltShown) return;
            camTiltShown = tilt;
            camTilt.localRotation = Quaternion.AngleAxis(-(tilt - bdef.designTiltDeg), camTiltAxis) * camTiltRest;
        }

        /// <summary>Blur disc strength from rpm; the sharp blades go when the disc is strong (a 30 mm prop at 20k rpm is a haze).</summary>
        void UpdateBlur(Corner c, float rpm, bool broken)
        {
            if (c.blur == null || c.blur.Length == 0) return;
            float k = broken ? 0f : Mathf.Clamp01((rpm - bdef.blurRpmStart) / Mathf.Max(1f, bdef.blurRpmFull - bdef.blurRpmStart));
            bool on = k > 0.01f;
            for (int j = 0; j < c.blur.Length; j++)
            {
                if (c.blur[j].enabled != on) c.blur[j].enabled = on;
                if (!on) continue;
                var col = c.blurColor;
                col.a *= k;
                blurBlock.SetColor(BaseColorId, col);
                c.blur[j].SetPropertyBlock(blurBlock);
            }
            bool sharp = !broken && k < bdef.blurHideBlades;
            if (c.propWhole != null && c.propWhole.activeSelf != sharp) c.propWhole.SetActive(sharp);
        }
    }
}
