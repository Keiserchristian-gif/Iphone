using FPVSim.Core;
using UnityEngine;
using NVec = System.Numerics.Vector3;

namespace FPVSim.Game
{
    /// <summary>
    /// Runs flight controller and quad physics every FixedUpdate (1 kHz) and feeds the forces
    /// into a Unity Rigidbody, which handles collisions with the world.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class QuadController : MonoBehaviour
    {
        public QuadSpec Spec { get; private set; }
        public QuadDynamics Dyn { get; private set; }
        public FlightController Fc { get; private set; }
        public Rigidbody Body { get; private set; }

        public RadioInput radio;
        public bool Crashed { get; private set; }
        public string Warning { get; private set; } = "";
        public float FlightTime { get; private set; }
        public float SpeedKmh { get; private set; }
        public float Altitude => transform.position.y - groundRef;
        public float LastImpact { get; private set; }

        float groundRef;
        float heightAboveGround = 100f;
        int rayCounter;
        bool armedLatch;
        bool armLock;       // after a restart the arm switch has to go off before the drone arms again
        int layerMask;

        public void Init(QuadSpec spec, RadioInput input)
        {
            Spec = spec;
            radio = input;
            Dyn = new QuadDynamics(spec, Random.Range(1, 9999));
            Fc = new FlightController(spec, Dyn.Spin, Dyn.MotorPos);

            Body = GetComponent<Rigidbody>();
            Body.mass = spec.TotalMass;
            Body.linearDamping = 0f;
            Body.angularDamping = 0f;
            Body.useGravity = true;
            Body.maxAngularVelocity = 120f;
            Body.maxDepenetrationVelocity = 3f;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.centerOfMass = Vector3.zero;
            var I = spec.frame.inertia;
            Body.inertiaTensor = new Vector3(I.X, I.Y, I.Z);
            Body.inertiaTensorRotation = Quaternion.identity;

            layerMask = ~(1 << gameObject.layer);
            groundRef = transform.position.y;
        }

        public void ResetTo(Vector3 pos, Quaternion rot)
        {
            Body.position = pos;
            Body.rotation = rot;
            transform.SetPositionAndRotation(pos, rot);
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Dyn.Reset();
            Fc.SetArmed(false);
            Fc.ResetIntegrators();
            Crashed = false;
            FlightTime = 0f;
            armedLatch = false;
            armLock = radio != null && !radio.UsingKeyboard;
            groundRef = pos.y;
            if (radio != null && radio.UsingKeyboard) radio.KeyboardDisarm();
        }

        static NVec N(Vector3 v) => new NVec(v.x, v.y, v.z);
        static Vector3 U(NVec v) => new Vector3(v.X, v.Y, v.Z);

        void FixedUpdate()
        {
            using var _g = GcProbe.Measure("QuadController.FixedUpdate");
            if (Dyn == null) return;
            float dt = Time.fixedDeltaTime;

            // arming: switch on + throttle low; switch off disarms immediately
            var sticks = radio != null ? radio.Sticks : default;
            bool armSwitch = radio != null && radio.ArmSwitch;
            if (!armSwitch) { armedLatch = false; armLock = false; Warning = ""; }
            else if (armLock) Warning = "ARM-SCHALTER ZURÜCK, DANN SCHARF";
            else if (!armedLatch)
            {
                if (sticks.Throttle < 0.05f) { armedLatch = true; Warning = ""; }
                else Warning = "GAS RUNTER ZUM SCHARFSCHALTEN";
            }
            // turtle: latched when arming with the switch on; switching it off ends it (re-arms normally if throttle is low)
            bool turtleSwitch = radio != null && radio.TurtleSwitch;
            if (Fc.CrashFlipActive && !turtleSwitch) { Fc.SetArmed(false); armedLatch = false; }
            Fc.CrashFlipSwitch = turtleSwitch;
            Fc.SetArmed(armedLatch);
            if (Fc.CrashFlipActive) Warning = "TURTLE  -  Stick in Kipprichtung";
            else if (Warning.StartsWith("TURTLE")) Warning = "";
            Fc.Mode = radio != null && radio.AngleSwitch ? FlightMode.Angle : FlightMode.Acro;

            Vector3 vBody = transform.InverseTransformDirection(Body.linearVelocity);
            Vector3 wBody = transform.InverseTransformDirection(Body.angularVelocity);
            Vector3 upBody = transform.InverseTransformDirection(Vector3.up);

            if (++rayCounter >= 4)
            {
                rayCounter = 0;
                heightAboveGround = Physics.Raycast(transform.position, -transform.up, out var hit, 2f, layerMask, QueryTriggerInteraction.Ignore)
                    ? hit.distance : 100f;
            }

            Fc.Step(sticks, N(wBody), N(upBody), dt);
            Dyn.Step(Fc.Armed ? Fc.MotorOut : null, N(vBody), N(wBody), heightAboveGround, dt);

            Body.AddRelativeForce(U(Dyn.Force), ForceMode.Force);
            Body.AddRelativeTorque(U(Dyn.Torque), ForceMode.Force);

            if (Fc.Armed) FlightTime += dt;
            SpeedKmh = Body.linearVelocity.magnitude * 3.6f;
        }

        /// <summary>Photo mode only: shows the damage of a hard crash (one prop gone, the arm folded) on a drone standing still.</summary>
        public void PhotoDamage(int prop, float impact)
        {
            Dyn.PropBroken[prop] = true;
            LastImpact = impact;
        }

        void OnCollisionEnter(Collision c)
        {
            float impact = c.relativeVelocity.magnitude;
            LastImpact = impact;
            // damage is a game setting (menu "Schaden"), the rule itself lives in Core/DamageRules
            var outcome = DamageRules.Evaluate(SetupStore.DamageEnabled, Spec.prop.breakable, impact, Spec.frame.crashSpeed, SetupStore.ImpactSensitivity);
            if (outcome == DamageOutcome.AllProps)
            {
                for (int i = 0; i < 4; i++) Dyn.PropBroken[i] = true;
                Crashed = true;
            }
            else if (outcome == DamageOutcome.OneProp)
            {
                // a hard hit can take out a single prop, like in real life
                int i = Random.Range(0, 4);
                Dyn.PropBroken[i] = true;
            }
        }
    }
}
