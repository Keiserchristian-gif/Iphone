// Offline test bench for the flight core (runs with plain .NET, no Unity).
// Integrates a rigid body with the same forces Unity will get, and prints metrics per drone.
using System;
using System.Numerics;
using FPVSim.Core;

static class Program
{
    const float Dt = 1f / 1000f;

    sealed class Body
    {
        public Vector3 Pos, Vel;             // world, Unity axes (y up)
        public Quaternion Rot = Quaternion.Identity;
        public Vector3 W;                    // body angular velocity rad/s
        public QuadDynamics Dyn;
        public FlightController Fc;
        public float Mass;
        public Vector3 I;

        public Body(QuadSpec s)
        {
            Dyn = new QuadDynamics(s);
            Fc = new FlightController(s, Dyn.Spin, Dyn.MotorPos);
            Mass = s.TotalMass;
            I = s.frame.inertia;
            Pos = new Vector3(0, 50, 0);
        }

        public Vector3 ToBody(Vector3 v) => Vector3.Transform(v, Quaternion.Inverse(Rot));
        public Vector3 ToWorld(Vector3 v) => Vector3.Transform(v, Rot);

        public void Step(Sticks st, bool armed)
        {
            Fc.SetArmed(armed);
            Vector3 vb = ToBody(Vel);
            Vector3 up = ToBody(Vector3.UnitY);
            Fc.Step(st, W, up, Dt);
            Dyn.Step(Fc.Armed ? Fc.MotorOut : null, vb, W, Pos.Y, Dt);
            Vector3 acc = ToWorld(Dyn.Force) / Mass + new Vector3(0, -QuadDynamics.Gravity, 0);
            Vel += acc * Dt;
            Pos += Vel * Dt;
            if (Pos.Y < 0) { Pos.Y = 0; if (Vel.Y < 0) Vel.Y = 0; }
            Vector3 tau = Dyn.Torque;
            Vector3 Iw = I * W;
            Vector3 wdot = (tau - Vector3.Cross(W, Iw)) / I;
            W += wdot * Dt;
            // integrate orientation: q' = q * dq(w*dt)
            float ang = W.Length() * Dt;
            if (ang > 1e-9f)
            {
                var dq = Quaternion.CreateFromAxisAngle(Vector3.Normalize(W), ang);
                Rot = Quaternion.Normalize(Rot * dq);
            }
        }
    }

    static void Main()
    {
        foreach (var spec in Presets.All()) Bench(spec);
        HoverSticks();
    }

    /// <summary>Measured hover stick in a full flight (Angle mode, height held), for several throttle curves.</summary>
    static void HoverSticks()
    {
        Console.WriteLine("=== Schwebe-Stick (gemessen im Flug) ===");
        foreach (var preset in Presets.All())
        {
            var p = SetupData.From(preset).Build();
            Console.WriteLine($"{preset.displayName}: Werkseinstellung MID {p.rates.thrMid:F0} HOVER {p.rates.thrHover:F0} EXPO {p.rates.thrExpo:F0}" +
                              $" -> Stick {100f * HoverStick(p):F1} %  (Schwebegas {100f * SetupStats.HoverThrottle(p):F1} %)");
        }
        foreach (float expo in new[] { 0f, 30f, 60f })
        {
            var s = SetupData.From(Presets.Nazgul5());
            s.rates.thrMid = 50; s.rates.thrHover = 21; s.rates.thrExpo = expo;
            var q = s.Build();
            Console.WriteLine($"Nazgul MID 50 HOVER 21 EXPO {expo:F0}: Stick {100f * HoverStick(q):F1} %   Werkstatt-Anzeige {SetupStats.Of(q).hoverThrottlePct:F1} %");
        }
    }

    static float HoverStick(QuadSpec s)
    {
        float lo = 0f, hi = 1f;
        for (int it = 0; it < 18; it++)
        {
            float m = 0.5f * (lo + hi);
            var b = new Body(s);
            b.Fc.Mode = FlightMode.Angle;
            for (int k = 0; k < 1500; k++) b.Step(new Sticks { Throttle = m }, true);
            if (b.Vel.Y > 0f) hi = m; else lo = m;
        }
        return 0.5f * (lo + hi);
    }

    static void Bench(QuadSpec s)
    {
        Console.WriteLine($"=== {s.displayName} ===");
        var probe = new QuadDynamics(s);
        float maxT = probe.MaxThrustEstimate();
        float weight = s.TotalMass * QuadDynamics.Gravity;
        Console.WriteLine($"AUW {s.TotalMass * 1000:F0} g   static thrust ~{maxT / 9.81f * 1000:F0} gf   TWR {maxT / weight:F1}");

        // motor step response: 0.1 -> 0.9 command
        {
            var d = new QuadDynamics(s);
            var cmd = new float[] { 0.1f, 0.1f, 0.1f, 0.1f };
            for (int k = 0; k < 1000; k++) d.Step(cmd, Vector3.Zero, Vector3.Zero, 100, Dt);
            float w0 = d.Omega[0];
            cmd = new float[] { 1f, 1f, 1f, 1f };
            float w1 = 0; int t63 = -1;
            var hist = new float[1500];
            for (int k = 0; k < 1500; k++) { d.Step(cmd, Vector3.Zero, Vector3.Zero, 100, Dt); hist[k] = d.Omega[0]; }
            w1 = hist[^1];
            for (int k = 0; k < 1500; k++) if (hist[k] >= w0 + 0.63f * (w1 - w0)) { t63 = k; break; }
            float tsum = d.Thrust[0] + d.Thrust[1] + d.Thrust[2] + d.Thrust[3];
            Console.WriteLine($"motor 10%->100%: {w0 * 9.549f:F0} -> {w1 * 9.549f:F0} rpm, 63% in {t63} ms, battery {d.Battery.Voltage:F2} V at {d.Battery.Current:F1} A, static thrust {tsum / 9.81f * 1000:F0} gf = TWR {tsum / weight:F1}");
        }

        // hover throttle: proportional search with angle mode
        {
            float lo = 0f, hi = 1f;
            for (int it = 0; it < 18; it++)
            {
                float mid = (lo + hi) / 2;
                var b = new Body(s);
                b.Fc.Mode = FlightMode.Angle;
                for (int k = 0; k < 1500; k++) b.Step(new Sticks { Throttle = mid }, true);
                if (b.Vel.Y > 0) hi = mid; else lo = mid;
            }
            var bb = new Body(s);
            bb.Fc.Mode = FlightMode.Angle;
            for (int k = 0; k < 1500; k++) bb.Step(new Sticks { Throttle = lo }, true);
            float hoverA = bb.Dyn.Battery.Current;
            Console.WriteLine($"hover stick {lo * 100:F0}%  ({bb.Dyn.RpmOf(0):F0} rpm, {hoverA:F1} A, {bb.Dyn.Battery.Voltage:F2} V)  -> hover flight time ~{s.battery.capacityAh * 0.8f / hoverA * 60:F1} min");
        }

        // top speed: angle mode with a steep limit, full throttle and full forward stick
        {
            var b = new Body(s);
            b.Fc.Mode = FlightMode.Angle;
            s.pids.angleLimit = 75;
            float maxV = 0; float minAlt = 1e9f;
            for (int k = 0; k < 12000; k++)
            {
                b.Step(new Sticks { Throttle = 1f, Pitch = 1f }, true);
                var hv = new Vector2(b.Vel.X, b.Vel.Z).Length();
                maxV = MathF.Max(maxV, hv);
            }
            s.pids.angleLimit = 60;
            Console.WriteLine($"top speed (75 deg, full throttle): {maxV * 3.6f:F0} km/h, climb {b.Vel.Y:F1} m/s, battery {b.Dyn.Battery.Voltage / s.battery.cells:F2} V/cell");
        }

        // carving: sideways slide at hover throttle decays how fast? (what makes a quad "fly where it points")
        {
            var b = new Body(s);
            b.Fc.Mode = FlightMode.Angle;
            float hov = 0.3f;
            for (int k = 0; k < 1500; k++) b.Step(new Sticks { Throttle = hov }, true);
            b.Vel = new Vector3(10f, b.Vel.Y, 0f);
            int half = -1;
            for (int k = 0; k < 8000 && half < 0; k++)
            {
                b.Step(new Sticks { Throttle = hov }, true);
                if (MathF.Abs(b.Vel.X) < 5f) half = k;
            }
            Console.WriteLine($"slide 10 -> 5 m/s at hover throttle: {(half < 0 ? ">8000" : half.ToString())} ms");
        }

        // vertical punch: full throttle from hover for 1 s
        {
            var b = new Body(s);
            for (int k = 0; k < 1000; k++) b.Step(new Sticks { Throttle = 1f }, true);
            Console.WriteLine($"punch-out 1 s: {b.Vel.Y * 3.6f:F0} km/h up, {b.Pos.Y - 50:F1} m, {b.Dyn.Battery.Current:F0} A, sag to {b.Dyn.Battery.Voltage / s.battery.cells:F2} V/cell");
        }

        // roll step response in acro: full stick for 0.4 s at hover-ish throttle, then release
        foreach (int axis in new[] { 0, 1, 2 })
        {
            var b = new Body(s);
            for (int k = 0; k < 500; k++) b.Step(new Sticks { Throttle = 0.35f }, true);
            float sp = Rates.Apply(s.rates, axis, 1f);
            float peak = 0; int tReach = -1; float maxAfter = 0; float osc = 0;
            for (int k = 0; k < 1200; k++)
            {
                var st = new Sticks { Throttle = 0.35f };
                float stick = k < 400 ? 1f : 0f;
                if (axis == 0) st.Roll = stick; else if (axis == 1) st.Pitch = stick; else st.Yaw = stick;
                b.Step(st, true);
                float r = b.Fc.GyroRate[axis];
                if (k < 400) { peak = MathF.Max(peak, r); if (tReach < 0 && r >= 0.9f * sp) tReach = k; }
                else if (k > 600) { maxAfter = MathF.Max(maxAfter, MathF.Abs(r)); }
            }
            // oscillation check: rate wobble in steady hover with the sticks centred
            string[] n = { "roll", "pitch", "yaw" };
            Console.WriteLine($"{n[axis],-5} full stick {sp:F0} deg/s: 90% after {tReach} ms, peak {peak:F0}, residual after release {maxAfter:F1} deg/s");
        }

        // stability: centred sticks for 3 s, look at gyro noise floor
        {
            var b = new Body(s);
            float m = 0;
            for (int k = 0; k < 3000; k++)
            {
                b.Step(new Sticks { Throttle = 0.4f }, true);
                if (k > 1000) for (int a = 0; a < 3; a++) m = MathF.Max(m, MathF.Abs(b.Fc.GyroRate[a]));
            }
            Console.WriteLine($"steady flight max |rate| {m:F1} deg/s ({(m < 15 ? "stable" : "OSCILLATING")})");
        }
        Console.WriteLine();
    }
}
