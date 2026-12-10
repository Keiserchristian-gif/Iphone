using System.Numerics;
using FPVSim.Core;

namespace FPVSim.Tests
{
    /// <summary>Rigid body + motors + flight controller at 1 kHz, like the CoreBench, for tests that fly.</summary>
    public sealed class TestFlight
    {
        const float Dt = 1f / 1000f;
        public Vector3 Pos = new Vector3(0, 50, 0), Vel;
        public Quaternion Rot = Quaternion.Identity;
        public Vector3 W;
        public readonly QuadDynamics Dyn;
        public readonly FlightController Fc;
        readonly float mass;
        readonly Vector3 inertia;

        public TestFlight(QuadSpec s)
        {
            Dyn = new QuadDynamics(s);
            Fc = new FlightController(s, Dyn.Spin, Dyn.MotorPos);
            mass = s.TotalMass;
            inertia = s.frame.inertia;
        }

        public void Step(Sticks st)
        {
            Fc.SetArmed(true);
            var inv = Quaternion.Inverse(Rot);
            Fc.Step(st, W, Vector3.Transform(Vector3.UnitY, inv), Dt);
            Dyn.Step(Fc.Armed ? Fc.MotorOut : null, Vector3.Transform(Vel, inv), W, Pos.Y, Dt);
            Vel += (Vector3.Transform(Dyn.Force, Rot) / mass + new Vector3(0, -QuadDynamics.Gravity, 0)) * Dt;
            Pos += Vel * Dt;
            W += (Dyn.Torque - Vector3.Cross(W, inertia * W)) / inertia * Dt;
            float ang = W.Length() * Dt;
            if (ang > 1e-9f) Rot = Quaternion.Normalize(Rot * Quaternion.CreateFromAxisAngle(Vector3.Normalize(W), ang));
        }

        /// <summary>Throttle stick (0..1) at which the drone holds height in Angle mode, by bisection over 1.5 s flights.</summary>
        public static float HoverStick(QuadSpec s)
        {
            float lo = 0f, hi = 1f;
            for (int it = 0; it < 16; it++)
            {
                float m = 0.5f * (lo + hi);
                var b = new TestFlight(s);
                b.Fc.Mode = FlightMode.Angle;
                for (int k = 0; k < 1500; k++) b.Step(new Sticks { Throttle = m });
                if (b.Vel.Y > 0f) hi = m; else lo = m;
            }
            return 0.5f * (lo + hi);
        }
    }
}
