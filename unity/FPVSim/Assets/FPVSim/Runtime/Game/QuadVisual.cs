using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// The visible drone. The shapes (75 mm whoop, 2" ducted cinewhoop, 5" freestyler), the spinning props and the
    /// damage states live in Drones/DroneRig; this component only builds the rig and ticks it each frame.
    /// Names of the drones appear nowhere on the models.
    /// </summary>
    public class QuadVisual : MonoBehaviour
    {
        QuadController quad;
        DroneRig rig;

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

        public void Build(QuadController q)
        {
            quad = q;
            var root = new GameObject("Model").transform;
            root.SetParent(transform, false);
            root.gameObject.layer = gameObject.layer;
            rig = DroneRig.Create(q, root);
        }

        void LateUpdate()
        {
            using var _g = GcProbe.Measure("QuadVisual.LateUpdate");
            if (quad == null || quad.Dyn == null || rig == null) return;
            rig.Tick(Time.deltaTime);
        }

        void OnDestroy()
        {
            if (rig != null) rig.Dispose();
        }
    }
}
