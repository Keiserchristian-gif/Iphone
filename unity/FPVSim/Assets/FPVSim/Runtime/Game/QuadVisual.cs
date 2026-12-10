using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>Simple procedural model (frame, motors, props, guards) so every preset has a body.</summary>
    public class QuadVisual : MonoBehaviour
    {
        QuadController quad;
        Transform[] props = new Transform[4];
        Renderer[] propRenderers = new Renderer[4];
        Material propMat, brokenMat;

        public static Material Mat(Color c, float smooth = 0.3f, float metal = 0f)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            return m;
        }

        static GameObject Part(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m, Quaternion? rot = null)
        {
            var g = GameObject.CreatePrimitive(t);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.transform.localRotation = rot ?? Quaternion.identity;
            g.GetComponent<Renderer>().sharedMaterial = m;
            g.layer = parent.gameObject.layer;
            return g;
        }

        public void Build(QuadController q)
        {
            quad = q;
            var s = q.Spec;
            var root = new GameObject("Model").transform;
            root.SetParent(transform, false);
            root.gameObject.layer = gameObject.layer;

            var carbon = Mat(new Color(0.08f, 0.08f, 0.09f), 0.55f);
            var motorMat = Mat(new Color(0.55f, 0.56f, 0.6f), 0.7f, 0.8f);
            var accent = Mat(s.id == "pavo20" ? new Color(0.1f, 0.1f, 0.1f) : s.id == "meteor75pro" ? new Color(0.95f, 0.85f, 0.1f) : new Color(0.9f, 0.15f, 0.1f), 0.4f);
            propMat = Mat(s.id == "nazgul5" ? new Color(0.95f, 0.35f, 0.1f, 1f) : new Color(0.85f, 0.85f, 0.9f, 1f), 0.5f);
            brokenMat = Mat(new Color(0.2f, 0.2f, 0.2f), 0.1f);

            float D = s.prop.diameter;
            float armT = Mathf.Max(0.004f, D * 0.07f);
            for (int i = 0; i < 4; i++)
            {
                var p = q.Dyn.MotorPos[i];
                var mp = new Vector3(p.X, 0f, p.Z);
                if (!s.frame.propGuards)
                {
                    // arm
                    var mid = mp * 0.5f;
                    var rot = Quaternion.LookRotation(mp.normalized, Vector3.up);
                    Part(PrimitiveType.Cube, root, mid, new Vector3(armT * 2.2f, armT, mp.magnitude), carbon, rot);
                }
                Part(PrimitiveType.Cylinder, root, mp + Vector3.up * D * 0.06f, new Vector3(D * 0.22f, D * 0.06f, D * 0.22f), motorMat);
                // prop disc (spins)
                var prop = Part(PrimitiveType.Cylinder, root, mp + Vector3.up * D * 0.14f, new Vector3(D * 0.98f, 0.0015f, D * 0.12f), propMat);
                props[i] = prop.transform;
                propRenderers[i] = prop.GetComponent<Renderer>();
                if (s.frame.propGuards)
                {
                    // duct ring made of small blocks
                    int seg = 16;
                    for (int k = 0; k < seg; k++)
                    {
                        float a = k * Mathf.PI * 2f / seg;
                        var off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (D * 0.56f);
                        Part(PrimitiveType.Cube, root, mp + off + Vector3.up * D * 0.1f,
                            new Vector3(D * 0.23f, D * 0.32f, 0.0025f), accent,
                            Quaternion.LookRotation(off.normalized, Vector3.up) * Quaternion.Euler(0, 90, 0));
                    }
                }
            }
            if (s.frame.propGuards)
            {
                // frame plate joining the ducts
                Part(PrimitiveType.Cube, root, Vector3.zero, new Vector3(s.frame.motorOffsetX * 2.2f, 0.003f, s.frame.motorOffsetZ * 2.2f), accent);
            }
            // body / stack / battery / camera
            float bw = Mathf.Max(0.02f, s.frame.motorOffsetX * 0.55f);
            Part(PrimitiveType.Cube, root, new Vector3(0, s.frame.height * 0.35f, 0), new Vector3(bw, s.frame.height * 0.5f, bw * 1.4f), carbon);
            Part(PrimitiveType.Cube, root, new Vector3(0, s.frame.height * 0.85f, -bw * 0.1f), new Vector3(bw * 0.9f, s.frame.height * 0.45f, bw * 1.5f), accent);
            var cam = Part(PrimitiveType.Cube, root, new Vector3(0, s.frame.cameraUp, s.frame.cameraForward), Vector3.one * bw * 0.45f, carbon,
                Quaternion.Euler(-s.frame.cameraTiltDeg, 0, 0));
            Part(PrimitiveType.Cylinder, cam.transform, new Vector3(0, 0, 0.55f), new Vector3(0.6f, 0.25f, 0.6f), Mat(Color.black, 0.9f), Quaternion.Euler(90, 0, 0));
        }

        void LateUpdate()
        {
            if (quad == null || quad.Dyn == null) return;
            for (int i = 0; i < 4; i++)
            {
                if (props[i] == null) continue;
                bool broken = quad.Dyn.PropBroken[i];
                propRenderers[i].sharedMaterial = broken ? brokenMat : propMat;
                float rpm = quad.Dyn.RpmOf(i);
                // visual spin capped to avoid stroboscopic nonsense
                float degPerFrame = Mathf.Min(rpm * 6f * Time.deltaTime, 57f) * -quad.Dyn.Spin[i];
                props[i].Rotate(0f, degPerFrame, 0f, Space.Self);
            }
        }
    }
}
