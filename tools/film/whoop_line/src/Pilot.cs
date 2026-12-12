using System;
using System.Collections.Generic;
using System.Numerics;
using FPVSim.Core;

namespace WhoopLine
{
    /// <summary>Zeitfenster, in dem Stick-Kanaele von Hand (Skript) statt vom Bahnregler kommen (Rolls, Gier-Snaps, Gasstoss).</summary>
    public sealed class Manual
    {
        public double T0, T1; public Chan Roll, Pitch, Yaw, Thr; public double Blend = 0.04; public string Name;
        public int K0, K1; public double TStart = -1; public bool Done;
    }

    /// <summary>
    /// Pilotenmodell: folgt einer Sollbahn mit der Flugregelung des Kerns. Aussen eine Bahnregelung (Lage -> Sollbeschleunigung ->
    /// Schubrichtung), innen die Rate-Sticks (Umkehrung der Rates-Kurve). Menschliche Zuege: 60 ms Totzeit, 35 ms Tiefpass auf den Sticks,
    /// kleines Daumenzittern. Die aufgezeichneten Sticks sind das Skript der Linie.
    /// </summary>
    public sealed class Pilot
    {
        readonly Sim sim; readonly Reference R; readonly List<Manual> man;
        readonly double[] thrTab = new double[41];   // Schub (g) bei Stick i/40
        public float Kp = 10f, Kd = 4.5f, Kw = 12f, MaxPosPull = 10f;
        public int DelayMs = 0; public float Lp = 0.02f;
        readonly Queue<Sticks> delay = new Queue<Sticks>();
        Sticks sm, outS; bool init, haveOut;
        public static float SlewRpy = 18f, SlewThr = 40f;   // maximale Stick-Anstiegsrate je Sekunde (Daumen)
        Quaternion prevQd; bool havePrev;
        public readonly List<Vector3> RefPos = new List<Vector3>();
        public readonly List<int> KLog = new List<int>();
        public int Kref; int lastSearch;

        public Pilot(Sim sim, Reference r, List<Manual> manual)
        {
            this.sim = sim; R = r; man = manual ?? new List<Manual>();
            BuildThrustTable();
        }

        void BuildThrustTable()
        {
            for (int i = 0; i <= 40; i++)
            {
                var spec = Presets.Meteor75Pro(); var d = new QuadDynamics(spec); float u = Rates.ThrottleOut(spec.rates, i / 40f);
                float idle = spec.pids.idle / 100f; float cmd = idle + (1f - idle) * u;
                var c = new float[] { cmd, cmd, cmd, cmd };
                for (int k = 0; k < 250; k++) d.Step(c, Vector3.Zero, Vector3.Zero, 100f, 0.001f);
                thrTab[i] = (d.Thrust[0] + d.Thrust[1] + d.Thrust[2] + d.Thrust[3]) / (spec.TotalMass * 9.81f);
            }
        }
        public double MaxThrustG => thrTab[40];
        float StickForThrust(float g)
        {
            if (g <= thrTab[0]) return 0f; if (g >= thrTab[40]) return 1f;
            for (int i = 1; i <= 40; i++) if (g <= thrTab[i]) return (float)((i - 1 + (g - thrTab[i - 1]) / (thrTab[i] - thrTab[i - 1])) / 40.0);
            return 1f;
        }

        // Umkehrung der Rates-Kurve (deg/s -> Stick)
        float StickForRate(int axis, float degPerS)
        {
            float lim = Rates.Apply(sim.Spec.rates, axis, 1f);
            float tgt = Math.Clamp(Math.Abs(degPerS), 0f, lim * 0.999f), lo = 0f, hi = 1f;
            for (int i = 0; i < 24; i++) { float m = 0.5f * (lo + hi); if (Rates.Apply(sim.Spec.rates, axis, m) < tgt) lo = m; else hi = m; }
            return MathF.Sign(degPerS) * 0.5f * (lo + hi);
        }

        static Quaternion Basis(Vector3 right, Vector3 up, Vector3 fwd)
        {
            var m = new Matrix4x4(right.X, right.Y, right.Z, 0, up.X, up.Y, up.Z, 0, fwd.X, fwd.Y, fwd.Z, 0, 0, 0, 0, 1);
            return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(m));
        }

        public Sticks Command(int k)
        {
            int i = Math.Min(k, R.N - 1);
            Vector3 pr = R.P[i], vr = R.V[i], ar = R.A[i];
            Vector3 perr = pr - sim.Pos, verr = vr - sim.Vel;
            Vector3 pull = Kp * perr; if (pull.Length() > MaxPosPull) pull *= MaxPosPull / pull.Length();
            Vector3 acmd = ar + pull + Kd * verr;
            Vector3 F = acmd + new Vector3(0, 9.81f, 0);
            float Tg = F.Length() / 9.81f; Vector3 ud = F / MathF.Max(F.Length(), 1e-3f);
            Vector3 tang = vr.Length() > 0.5f ? Vector3.Normalize(vr) : Vector3.Transform(Vector3.UnitZ, sim.Rot);
            Vector3 fd = tang - Vector3.Dot(tang, ud) * ud;
            if (fd.Length() < 0.2f) fd = Vector3.Transform(Vector3.UnitZ, sim.Rot) - Vector3.Dot(Vector3.Transform(Vector3.UnitZ, sim.Rot), ud) * ud;
            fd = Vector3.Normalize(fd);
            Vector3 rd = Vector3.Normalize(Vector3.Cross(ud, fd));
            fd = Vector3.Normalize(Vector3.Cross(rd, ud));   // rechtwinklig; rechtshaendig im Unity-Sinn: right = up x forward
            Quaternion qd = Basis(rd, ud, fd);
            Quaternion qe = Quaternion.Normalize(Quaternion.Inverse(sim.Rot) * qd);
            if (qe.W < 0) qe = new Quaternion(-qe.X, -qe.Y, -qe.Z, -qe.W);
            float ang = 2f * MathF.Acos(Math.Clamp(qe.W, -1f, 1f)); float sn = MathF.Sqrt(MathF.Max(1f - qe.W * qe.W, 1e-12f));
            Vector3 axis = ang < 1e-5f ? Vector3.Zero : new Vector3(qe.X, qe.Y, qe.Z) / sn;
            Vector3 w = axis * ang * Kw;
            if (havePrev)
            {   // Vorsteuerung: Drehung der Sollage
                var dq = Quaternion.Normalize(Quaternion.Inverse(prevQd) * qd); if (dq.W < 0) dq = new Quaternion(-dq.X, -dq.Y, -dq.Z, -dq.W);
                float a2 = 2f * MathF.Acos(Math.Clamp(dq.W, -1f, 1f)); float s2 = MathF.Sqrt(MathF.Max(1f - dq.W * dq.W, 1e-12f));
                if (a2 > 1e-6f) w += new Vector3(dq.X, dq.Y, dq.Z) / s2 * a2 / 0.001f * 0.6f;
            }
            prevQd = qd; havePrev = true;
            float rad2deg = 180f / MathF.PI;
            var st = new Sticks
            {
                Throttle = StickForThrust(Tg),
                Roll = StickForRate(0, -w.Z * rad2deg),
                Pitch = StickForRate(1, w.X * rad2deg),
                Yaw = StickForRate(2, w.Y * rad2deg),
            };
            return st;
        }

        /// <summary>Fortschrittsbasiert: der Pilot folgt dem naechsten Punkt der Sollbahn (kein Fahrplan nach Uhrzeit), im Handfenster laeuft die Sollzeit weiter.</summary>
        void Advance(double t)
        {
            bool inWin = false;
            foreach (var m in man) if (m.TStart >= 0 && !m.Done && t <= m.TStart + (m.T1 - m.T0) + m.Blend) inWin = true;
            if (inWin) { Kref = Math.Min(Kref + 1, R.N - 1); return; }
            int lo = Kref, hi = Math.Min(R.N - 1, Kref + 400); double best = 1e18; int bk = Kref;
            for (int j = lo; j <= hi; j++)
            {
                var d = R.P[j] - sim.Pos; double c = d.LengthSquared() + 0.0004 * (j - Kref) * 0.001 * 1e3 * 0;
                if (c < best) { best = c; bk = j; }
            }
            // gleichmaessiger Fortschritt: nie rueckwaerts, hoechstens 3 ms Sollzeit je ms (hinterherhinkende Maschine holt nicht ruckartig auf)
            double dref = (R.P[Kref] - sim.Pos).Length();
            int adv = dref < 0.5 ? 1 : 0;
            Kref = Math.Min(Math.Max(Kref + adv, bk), Kref + 3);
        }

        public int StartIdx(Manual m) => (int)(m.TStart * 1000);
        public Sticks Next(int unused, double t)
        {
            Advance(t);
            KLog.Add(Kref);
            // Fensterstart: sobald die Sollzeit den Beginn erreicht
            foreach (var m in man) if (m.TStart < 0 && Kref >= (int)Math.Round(m.T0 * 1000)) { m.TStart = t; }
            var cmd = Command(Kref);
            foreach (var m in man)
            {
                if (m.TStart < 0) continue;
                double tl = t - m.TStart, dur = m.T1 - m.T0;
                if (tl < -m.Blend || tl > dur + m.Blend) { if (tl > dur + m.Blend) m.Done = true; continue; }
                float wgt = (float)Math.Clamp(Math.Min((tl + m.Blend) / m.Blend, (dur + m.Blend - tl) / m.Blend), 0, 1);
                int ik = (int)Math.Round(tl * 1000);
                Func<Chan, float, float> mix = (c, v) => c == null ? v : v + wgt * ((float)c.At(Math.Max(ik, 0)) - v);
                cmd.Roll = mix(m.Roll, cmd.Roll); cmd.Pitch = mix(m.Pitch, cmd.Pitch); cmd.Yaw = mix(m.Yaw, cmd.Yaw); cmd.Throttle = mix(m.Thr, cmd.Throttle);
            }
            delay.Enqueue(cmd);
            Sticks d = delay.Count > DelayMs ? delay.Dequeue() : cmd;
            if (!init) { sm = d; init = true; }
            float a = 0.001f / (Lp + 0.001f);
            sm.Throttle += a * (d.Throttle - sm.Throttle); sm.Roll += a * (d.Roll - sm.Roll); sm.Pitch += a * (d.Pitch - sm.Pitch); sm.Yaw += a * (d.Yaw - sm.Yaw);
            var tgt = new Sticks { Throttle = Math.Clamp(sm.Throttle, 0f, 1f), Roll = Math.Clamp(sm.Roll, -1f, 1f), Pitch = Math.Clamp(sm.Pitch, -1f, 1f), Yaw = Math.Clamp(sm.Yaw, -1f, 1f) };
            if (!haveOut) { outS = tgt; haveOut = true; return outS; }
            float lim = SlewRpy * 0.001f, limT = SlewThr * 0.001f;
            outS.Roll += Math.Clamp(tgt.Roll - outS.Roll, -lim, lim); outS.Pitch += Math.Clamp(tgt.Pitch - outS.Pitch, -lim, lim); outS.Yaw += Math.Clamp(tgt.Yaw - outS.Yaw, -lim, lim);
            outS.Throttle += Math.Clamp(tgt.Throttle - outS.Throttle, -limT, limT);
            return outS;
        }
    }
}
