using System.Collections.Generic;
using System.Text.RegularExpressions;
using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// The visible drone: procedural frame, motors, props, boards, battery, camera (see DroneRig.Models.cs) plus
    /// the damage states. Damage is only read from what the simulation already knows: QuadDynamics.PropBroken[],
    /// QuadController.Crashed / LastImpact, Spec.prop.breakable and Spec.frame.crashSpeed. Nothing here feeds back.
    /// Built meshes belong to the rig and are freed with it; materials are shared and made once per class.
    /// </summary>
    public sealed partial class DroneRig
    {
        enum Kind { Whoop, Cine, Five, Era }

        sealed class Corner
        {
            public Transform kink;          // moves when the arm bends; holds motor, prop, guard
            public Transform spin;          // the prop
            public MeshFilter propFilter;
            public MeshRenderer propRenderer;
            public GameObject guardFull, guardStub;
            public Vector3 armDir;          // horizontal direction from the centre to the motor
            public float spinDir;           // +1 clockwise seen from above, -1 counter-clockwise
            public int dirIdx;              // 0 clockwise, 1 counter-clockwise
            public bool broken;
            public Vector3 spinAxis = Vector3.up;   // in the prop's own space (Blender models: whatever axis points up)
            public GameObject propWhole, propBroken; // Blender models swap objects instead of meshes
            public Renderer[] blur;                 // Blender models: motion blur disc
            public Color blurColor;
        }

        // Impact speeds (m/s) from which guards come off. Props that cannot break (ducted) never read crashSpeed,
        // so the guard classes have their own limits here; open frames use Spec.frame.crashSpeed.
        public const float WhoopGuardSpeed = 7f;
        public const float CineDuctSpeed = 10f;

        readonly QuadController quad;
        readonly QuadSpec spec;
        readonly Transform root;
        readonly int layer;
        readonly Kind kind;
        readonly bool air65;                              // the 65 mm whoop: Kind.Whoop (ducts that come off) with its own shape
        readonly Material[] pal;
        readonly string cls;
        readonly List<Object> owned = new List<Object>();
        readonly Corner[] corners = new Corner[4];
        readonly Mesh[,] propMesh = new Mesh[2, 2];       // [cw/ccw, whole/broken]
        readonly Material[][] propMats = new Material[2][];
        readonly int[] propTris = new int[2];
        readonly float yb;                                // underside of the frame, in root coordinates
        readonly int blades;
        GameObject crack;

        // damage memory (cleared when the quad is put back)
        float seenImpact, prevFlight;
        Vector3 prevPos;
        bool prevAnyBroken;
        int goneMask, bentMask;
        bool cracked;

        public int TriangleCount { get; private set; }

        /// <summary>Open 5" frames (arms that fold, no guards): the Nazgul-like and the ERA model.</summary>
        bool IsOpen => kind == Kind.Five || kind == Kind.Era;

        DroneRig(QuadController q, Transform parent)
        {
            quad = q;
            spec = q.Spec;
            root = parent;
            layer = parent.gameObject.layer;
            float mx = Mathf.Abs(q.Dyn.MotorPos[1].X);
            kind = !spec.frame.propGuards ? (spec.id == "era5" || spec.id == "era5meps" ? Kind.Era : Kind.Five) : (mx * 2f < 0.06f ? Kind.Whoop : Kind.Cine);
            air65 = kind == Kind.Whoop && spec.id == "air65ii";
            cls = air65 ? "air65" : kind == Kind.Whoop ? "whoop" : kind == Kind.Cine ? "cine" : kind == Kind.Era ? "era" : "five";
            pal = DroneMaterials.Palette(cls);
            yb = -0.2f * spec.frame.height;             // matches the collider (centre 0.3 h, height h)
            blades = BladeCount(spec.prop.name);
            seenImpact = q.LastImpact;
            prevPos = q.transform.position;
            prevFlight = q.FlightTime;
        }

        public static DroneRig Create(QuadController q, Transform modelRoot)
        {
            var rig = new DroneRig(q, modelRoot);
            if (rig.TryBuildBlender()) return rig;      // a model from Blender (Resources/Drones/<id>), see DroneRig.Blender.cs
            rig.BuildPropMeshes();
            switch (rig.kind)
            {
                case Kind.Whoop: if (rig.air65) rig.BuildAir65(); else rig.BuildWhoop(); break;
                case Kind.Cine: rig.BuildCine(); break;
                case Kind.Era: rig.BuildEra(); break;
                default: rig.BuildFive(); break;
            }
            return rig;
        }

        public void Dispose()
        {
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Object.Destroy(owned[i]);
            owned.Clear();
        }

        /// <summary>Blade count from the prop name: "40 mm 3-blade", "5x4.5x2 (2-Blatt)", "5.1x4.3x3".</summary>
        static int BladeCount(string name)
        {
            if (string.IsNullOrEmpty(name)) return 3;
            var m = Regex.Match(name, @"(\d)\s*-\s*(blade|blatt)", RegexOptions.IgnoreCase);
            if (!m.Success) m = Regex.Match(name, @"x(\d)(?:\s|$)");
            if (!m.Success) return 3;
            return Mathf.Clamp(int.Parse(m.Groups[1].Value), 2, 5);
        }

        float Y(float rel) => yb + rel;

        // ------------------------------------------------------------------ shared building blocks

        GameObject Part(string name, Transform parent, Vector3 pos, Quaternion rot, Mesh mesh, Material[] mats)
        {
            var g = new GameObject(name);
            g.layer = layer;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return g;
        }

        Mesh Finish(MeshBuilder b, string name, out Material[] mats)
        {
            var m = b.ToMesh(name, pal, out mats);
            owned.Add(m);
            TriangleCount += b.TriangleCount;
            return m;
        }

        Vector3 MotorXZ(int i)
        {
            var p = quad.Dyn.MotorPos[i];
            return new Vector3(p.X, 0f, p.Z);
        }

        /// <summary>Whole and broken props for both turning directions, one mesh each, shared by all four motors.</summary>
        void BuildPropMeshes()
        {
            float D = spec.prop.diameter;
            var broken = new float[blades];
            for (int k = 0; k < blades; k++) broken[k] = 1f;
            broken[0] = 0.45f;                  // one blade snapped in half
            if (blades > 2) broken[1] = 0f;     // one gone altogether, the rest stand
            else broken[1] = 0.8f;
            for (int d = 0; d < 2; d++)
            {
                float dir = d == 0 ? 1f : -1f;
                int slot = d == 0 ? DroneMaterials.PropCw : DroneMaterials.PropCcw;
                for (int br = 0; br < 2; br++)
                {
                    var b = new MeshBuilder();
                    b.BakeShade = kind == Kind.Whoop || kind == Kind.Cine;   // their props use the flat tint (see DroneMaterials.Flat)
                    b.Mat(slot);
                    b.Prop(blades, D, dir, br == 0 ? null : broken, kind == Kind.Whoop ? (air65 ? 2.4f : 2.3f) : 1f, air65);   // the clear whoop props are broad
                    Material[] mats;
                    propMesh[d, br] = Finish(b, (d == 0 ? "prop cw" : "prop ccw") + (br == 0 ? "" : " broken"), out mats);
                    propMats[d] = mats;
                    if (br == 0) propTris[d] = b.TriangleCount;
                }
            }
            TriangleCount = 0;  // the prop meshes are counted per motor in MakeCorner
        }

        Corner MakeCorner(int i, Vector3 pivot, Mesh mesh, Material[] mats, float propY)
        {
            var c = new Corner();
            var g = Part("Motor " + i, root, pivot, Quaternion.identity, mesh, mats);
            c.kink = g.transform;
            Vector3 m = MotorXZ(i);
            c.armDir = m.sqrMagnitude > 1e-9f ? m.normalized : Vector3.forward;
            c.spinDir = quad.Dyn.Spin[i] >= 0f ? 1f : -1f;
            c.dirIdx = c.spinDir > 0f ? 0 : 1;
            var pr = Part("Prop " + i, c.kink, new Vector3(m.x - pivot.x, propY - pivot.y, m.z - pivot.z),
                Quaternion.Euler(0f, i * 37f, 0f), propMesh[c.dirIdx, 0], propMats[c.dirIdx]);
            c.spin = pr.transform;
            c.propFilter = pr.GetComponent<MeshFilter>();
            c.propRenderer = pr.GetComponent<MeshRenderer>();
            // the walls of a duct would cast a coal-black shadow on a clear 3 cm prop sitting inside it
            if (kind == Kind.Whoop) c.propRenderer.receiveShadows = false;
            TriangleCount += propTris[c.dirIdx];
            corners[i] = c;
            return c;
        }

        /// <summary>A crack mesh (dark streaks) kept switched off until the frame has taken a hard hit.</summary>
        void MakeCrack(MeshBuilder b)
        {
            Material[] mats;
            var m = Finish(b, "cracks", out mats);
            crack = Part("Cracks", root, Vector3.zero, Quaternion.identity, m, mats);
            crack.SetActive(false);
        }

        /// <summary>Crack line across a flat surface at height y: a pale frayed edge with a dark core (dark alone vanishes on black carbon).</summary>
        static void ZigZag(MeshBuilder b, float y, float width, params float[] xz)
        {
            b.Mat(DroneMaterials.Splinter);
            for (int k = 0; k + 3 < xz.Length; k += 2)
                b.Strip(new Vector3(xz[k], y, xz[k + 1]), new Vector3(xz[k + 2], y, xz[k + 3]), width * 1.9f);
            b.Mat(DroneMaterials.Crack);
            for (int k = 0; k + 3 < xz.Length; k += 2)
                b.Strip(new Vector3(xz[k], y + 0.0003f, xz[k + 1]), new Vector3(xz[k + 2], y + 0.0003f, xz[k + 3]), width * 0.8f);
        }

        // ------------------------------------------------------------------ per frame

        public void Tick(float dt)
        {
            var dyn = quad.Dyn;
            if (dyn == null) return;
            DetectReset(dyn);
            if (quad.LastImpact != seenImpact)
            {
                seenImpact = quad.LastImpact;
                OnImpact(seenImpact, dyn);
            }
            if (IsOpen && quad.Crashed && !cracked) CrashDamage();

            for (int i = 0; i < 4; i++)
            {
                var c = corners[i];
                if (c == null) continue;
                bool br = dyn.PropBroken[i];
                if (br != c.broken)
                {
                    c.broken = br;
                    if (c.propBroken != null)
                    {
                        c.propBroken.SetActive(br);
                        if (c.propWhole != null) c.propWhole.SetActive(!br);
                    }
                    else if (c.propFilter != null) c.propFilter.sharedMesh = propMesh[c.dirIdx, br ? 1 : 0];
                }
                // visual spin capped to avoid stroboscopic nonsense; a prop in turtle mode runs the other way
                float sign = dyn.Reversed[i] ? -1f : 1f;
                float rpm = dyn.RpmOf(i);
                float deg = Mathf.Min(rpm * 6f * dt, 57f) * c.spinDir * sign;
                c.spin.Rotate(c.spinAxis, deg, Space.Self);
                if (c.blur != null) UpdateBlur(c, rpm, br);
            }
            if (FromBlender) UpdateCameraTilt();
        }

        /// <summary>The quad was put back on the start: flight time restarts, props are whole again, or it jumped.</summary>
        void DetectReset(QuadDynamics dyn)
        {
            bool any = false;
            for (int i = 0; i < 4; i++) any |= dyn.PropBroken[i];
            bool reset = quad.FlightTime < prevFlight - 0.001f;
            if (prevAnyBroken && !any && !quad.Crashed) reset = true;
            Vector3 pos = quad.transform.position;
            if ((pos - prevPos).sqrMagnitude > 1f && quad.Body != null && quad.Body.linearVelocity.sqrMagnitude < 9f) reset = true;
            prevFlight = quad.FlightTime;
            prevAnyBroken = any;
            prevPos = pos;
            if (reset) { ResetDamage(); seenImpact = quad.LastImpact; }
        }

        void ResetDamage()
        {
            goneMask = 0; bentMask = 0; cracked = false;
            if (crack != null) crack.SetActive(false);
            for (int i = 0; i < 4; i++)
            {
                var c = corners[i];
                if (c == null) continue;
                c.kink.localRotation = Quaternion.identity;
                if (c.guardFull != null) c.guardFull.SetActive(true);
                if (c.guardStub != null) c.guardStub.SetActive(false);
            }
        }

        void OnImpact(float impact, QuadDynamics dyn)
        {
            if (IsOpen)
            {
                float cs = spec.frame.crashSpeed;
                if (!spec.prop.breakable || impact <= cs * 0.8f) return;
                // an arm folds where a prop already broke, else at the corner the hit lands on
                int arm = -1;
                for (int i = 0; i < 4 && arm < 0; i++) if (dyn.PropBroken[i] && (bentMask & (1 << i)) == 0) arm = i;
                if (arm < 0) arm = Pick(impact, bentMask, false);
                if (arm >= 0) Bend(arm, impact > cs ? 2 : 1);
                return;
            }
            float limit = kind == Kind.Whoop ? WhoopGuardSpeed : CineDuctSpeed;
            if (impact > limit)
            {
                LoseGuard(Pick(impact, goneMask, true));
                if (impact > limit * 1.4f) LoseGuard(Pick(impact * 1.7f, goneMask, true));
            }
            if (impact > limit * 1.6f) SetCracked(true);
        }

        /// <summary>Which of the four corners, from the impact value; skips those already in the mask.</summary>
        static int Pick(float seed, int mask, bool skipMasked)
        {
            int s = (int)(Mathf.Abs(seed) * 131f) & 0x7fffffff;
            for (int k = 0; k < 4; k++)
            {
                int i = (s + k) & 3;
                if (!skipMasked || (mask & (1 << i)) == 0) return i;
            }
            return -1;
        }

        void LoseGuard(int i)
        {
            if (i < 0 || corners[i] == null) return;
            goneMask |= 1 << i;
            if (corners[i].guardFull != null) corners[i].guardFull.SetActive(false);
            if (corners[i].guardStub != null) corners[i].guardStub.SetActive(true);
        }

        void Bend(int i, int level)
        {
            var c = corners[i];
            if (c == null) return;
            bentMask |= 1 << i;
            float a = (level >= 2 ? 26f : 14f) * Mathf.Deg2Rad;
            Vector3 d = c.armDir;
            Quaternion fold = Quaternion.FromToRotation(d, (d * Mathf.Cos(a) + Vector3.down * Mathf.Sin(a)).normalized);
            float yaw = (i & 1) == 0 ? 6f : -6f;
            c.kink.localRotation = Quaternion.AngleAxis(yaw, Vector3.up) * fold;
        }

        /// <summary>Quad.Crashed (all props gone in one hit): at least two arms are bent and the plate is cracked.</summary>
        void CrashDamage()
        {
            for (int k = 0; k < 2; k++)
            {
                int i = Pick(seenImpact * (k + 1), bentMask, true);
                if (i >= 0) Bend(i, 2);
            }
            SetCracked(true);
        }

        void SetCracked(bool on)
        {
            cracked = on;
            if (crack != null) crack.SetActive(on);
        }
    }
}
