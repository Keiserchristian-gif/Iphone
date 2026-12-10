using System.Reflection;
using FPVSim.Core;
using FPVSim.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Check with Unity's collision physics that turtle mode flips each drone back over:
    /// upside down on flat ground, arm with the turtle switch, full stick, see whether it ends upright.
    /// Command line: -executeMethod FPVSim.EditorTools.FlipTest.Run
    /// </summary>
    public static class FlipTest
    {
        public static void Run()
        {
            bool allOk = true;
            foreach (var spec in Presets.All())
                foreach (var stick in new[] { "roll", "pitch" })
                    allOk &= Try(spec, stick);
            Debug.Log("FPV Sim: Turtle-Test " + (allOk ? "BESTANDEN" : "FEHLGESCHLAGEN"));
            EditorApplication.Exit(allOk ? 0 : 1);
        }

        static bool Try(QuadSpec spec, string stick)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prevMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            Time.fixedDeltaTime = 0.001f;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.GetComponent<BoxCollider>().material = new PhysicsMaterial("ground") { dynamicFriction = 0.6f, staticFriction = 0.7f };

            var host = new GameObject("Radio");
            var radio = host.AddComponent<RadioInput>();

            var go = new GameObject("Quad") { layer = 2 };
            go.transform.SetPositionAndRotation(new Vector3(0f, spec.frame.height * 0.5f + 0.01f, 0f), Quaternion.Euler(0f, 0f, 180f));
            var rb = go.AddComponent<Rigidbody>();
            var col = go.AddComponent<BoxCollider>();
            float span = spec.frame.motorOffsetX * 2f + spec.prop.diameter;
            col.size = new Vector3(span, spec.frame.height, spec.frame.motorOffsetZ * 2f + spec.prop.diameter);
            col.center = new Vector3(0f, spec.frame.height * 0.3f, 0f);
            col.material = new PhysicsMaterial("quad") { bounciness = spec.frame.bounciness, dynamicFriction = 0.4f, staticFriction = 0.5f };
            var quad = go.AddComponent<QuadController>();
            quad.Init(spec, radio);
            rb.interpolation = RigidbodyInterpolation.None;
            var fixedUpdate = typeof(QuadController).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

            // settle upside down, then arm with the turtle switch on and give full stick
            float t = 0f, flippedAt = -1f;
            for (int k = 0; k < 4000; k++)
            {
                t = k * 0.001f;
                radio.ArmSwitch = t > 0.3f;
                radio.TurtleSwitch = true;
                radio.Sticks = new Sticks { Throttle = 0f, Roll = stick == "roll" && t > 0.4f ? 1f : 0f, Pitch = stick == "pitch" && t > 0.4f ? 1f : 0f };
                fixedUpdate.Invoke(quad, null);
                Physics.Simulate(0.001f);
                if (flippedAt < 0f && go.transform.up.y > 0.7f && t > 0.5f) flippedAt = t;
            }
            // switch turtle off: it must re-arm in normal mode (throttle is low)
            radio.TurtleSwitch = false;
            for (int k = 0; k < 50; k++) { fixedUpdate.Invoke(quad, null); Physics.Simulate(0.001f); }
            bool normal = quad.Fc.Armed && !quad.Fc.CrashFlipActive;

            float upY = go.transform.up.y;
            bool ok = flippedAt > 0f && upY > 0.7f && normal;
            Debug.Log($"FPV Sim: Turtle {spec.displayName} ({stick}): {(ok ? "dreht sich um" : "FEHLER")} nach {(flippedAt > 0 ? (flippedAt - 0.4f).ToString("F2") + " s" : "-")}, " +
                      $"Ende up.y={upY:F2}, Position {go.transform.position}, danach normal scharf: {normal}");
            Physics.simulationMode = prevMode;
            return ok;
        }
    }
}
