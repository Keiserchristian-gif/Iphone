using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FPVSim.Core;

namespace WhoopLine
{
    /// <summary>Wegpunktliste mit Namen; Hoehen sind Meter ueber dem Boden (Gelaende + 4 cm), y absolut mit AbsY.</summary>
    public sealed class LB
    {
        public readonly List<Wp> W = new List<Wp>(); public readonly Dictionary<string, int> Idx = new Dictionary<string, int>();
        readonly World w;
        public LB(World w) { this.w = w; }
        public float G(float x, float z) => w.Ground.Height(x, z) + World.GroundOffset;
        public LB P(string name, float x, float z, float h, float v)
        {
            if (name != null) Idx[name] = W.Count;
            W.Add(new Wp(new Vector3(x, G(x, z) + h, z), v)); return this;
        }
        public LB Abs(string name, float x, float y, float z, float v)
        {
            if (name != null) Idx[name] = W.Count;
            W.Add(new Wp(new Vector3(x, y, z), v)); return this;
        }
    }

    public sealed class LineDef
    {
        public string Name; public List<Wp> Wps; public Dictionary<string, int> Idx; public List<(string wp, double off, double dur, Func<Manual> make)> Windows = new List<(string, double, double, Func<Manual>)>();
        public double TSkip = 1.0;
        public float LatMax = 16f, AccMax = 9f;
    }

    public static class Lines
    {
        public static LineDef P2Schaukel(World w)
        {
            var b = new LB(w);
            var sc = w.SwingCentre; float bar = w.SwingBarY; float zb = sc.Z, xb = sc.X;
            // --- Anlauf (wird abgeschnitten, 0,8 s) und Federwippe umrunden (westlich, nordlich), Mitte (-385.5,-214.4)
            b.P("lead0", -390.0f, -218.2f, 0.75f, 4.8f).P("start", -388.0f, -217.4f, 0.7f, 4.8f);
            b.P("sp1", -387.0f, -216.6f, 0.7f, 4.5f).P("sp2", -386.6f, -215.0f, 0.6f, 4.2f).P("sp3", -386.2f, -213.7f, 0.6f, 4.2f)
             .P("sp4", -385.0f, -213.5f, 0.6f, 4.5f).P("sp5", -383.4f, -213.7f, 0.7f, 5f).P("sp6", -381.8f, -213.8f, 0.7f, 5f);
            // --- Rechtskurve und unter der Rutschenplattform hindurch (Nord -> Sued bei x=-378.85)
            b.P("sl1", -380.2f, -214.2f, 0.6f, 4.8f).P("sl2", -379.2f, -214.9f, 0.55f, 4.6f).P("sl3", -378.85f, -216.0f, 0.55f, 4.5f)
             .P("tunnelN", -378.85f, -217.0f, 0.55f, 4.5f).P("tunnelS", -378.85f, -218.1f, 0.55f, 4.5f).P("sl4", -378.85f, -219.0f, 0.55f, 4.5f);
            // --- nach Osten, Baeume im Sueden umfahren, dann gerader Anflug auf die Schaukel (Rollsnap im Anflug)
            b.P("pa0", -378.5f, -220.5f, 0.6f, 4.6f).P("pa1", -377.3f, -221.5f, 0.65f, 4.8f).P("pa2", -375.5f, -221.5f, 0.7f, 5.0f).P("pa3", -373.9f, -220.0f, 0.8f, 5.2f)
             .P("pa4", -372.0f, -217.95f, 0.9f, 5.4f).P("snapA", -369.5f, -217.92f, 1.4f, 5.2f).P("snapB", -367.0f, -217.92f, 1.5f, 5.0f);
            // --- Powerloop um den Querbalken: Kreis R=1,8 m in der Ebene z=Balken, Mittelpunkt 0,6 m ueber dem Balken
            float R = 1.8f, cy = 0.6f, vl = 5.0f;
            b.Abs("pl0", xb - 3.4f, bar + cy - R, zb, 5.4f).Abs("pl1", xb - 1.7f, bar + cy - R, zb, vl);
            for (int a = -90; a <= 270; a += 15)
            {
                float th = a * MathF.PI / 180f;
                b.Abs(a == -90 ? "loopStart" : a == 90 ? "loopTop" : a == 270 ? "loopEnd" : null, xb + R * MathF.Cos(th), bar + cy + R * MathF.Sin(th), zb, vl);
            }
            b.Abs("pl2", xb + 1.7f, bar + cy - R, zb, 5.2f);
            // --- Hop und Split-S (Radius SRs, Start SH ueber Boden) bei xs
            float xs = SX, H = SH, Rs = SR; float gs = b.G(xs, zb);
            b.P("hop1", xb + 4.0f, zb, 1.7f, 5.0f).P("hop2", xs - 4.0f, zb, SH - 0.6f, 4.6f).P("splitPre", xs - 1.2f, zb, SH, SV).P("splitTop", xs, zb, H, SV);
            // Halbrolle im freien Fall (0,3 s ballistisch), danach Kreisbogen mit Radius Rs bis zur Gegenrichtung (Splitt-S)
            float g9 = 9.81f; float tb = 0.3f;
            for (float tt = 0.1f; tt <= tb + 1e-3f; tt += 0.1f) b.Abs(null, xs + SV * tt, gs + H - 0.5f * g9 * tt * tt, zb, SV);
            float p0 = MathF.Atan2(g9 * tb, SV); float x1 = xs + SV * tb, y1 = gs + H - 0.5f * g9 * tb * tb;
            for (int a = (int)MathF.Ceiling(p0 * 180f / MathF.PI / 15f) * 15; a <= 180; a += 15)
            {
                float ph = a * MathF.PI / 180f;
                float nx0 = -MathF.Sin(p0), ny0 = -MathF.Cos(p0), nx = -MathF.Sin(ph), ny = -MathF.Cos(ph);
                b.Abs(a == 180 ? "splitBottom" : null, x1 + Rs * (nx0 - nx), y1 + Rs * (ny0 - ny), zb, SV);
            }
            // --- zurueck nach Westen durch die Mittelluecke der Schaukel, Rechtskurve nach Norden, Ausgang nach Osten
            b.P("w1", xs - 3.0f, zb, 0.65f, 5.2f).P("gapW0", xb + 2.0f, zb, 0.75f, 5.2f).P("gapW", xb, zb, 0.8f, 5.0f).P("gapW2", xb - 2.0f, zb, 0.8f, 4.8f)
             .P("u1", xb - 4.0f, zb + 0.5f, 0.9f, 4.4f).P("u2", xb - 5.3f, zb + 2.0f, 1.0f, 4.0f).P("u3", xb - 5.2f, zb + 4.0f, 1.0f, 4.0f)
             .P("u4", xb - 3.5f, zb + 5.0f, 0.9f, 4.4f).P("u5", xb - 1.0f, zb + 5.2f, 0.8f, 5.0f);
            // --- Ausgang: ueber den Boden nach Osten, steigend Richtung Rheinufer/Denkmal
            b.P("ex1", xb + 2.5f, zb + 5.0f, 0.7f, 5.8f).P("ex2", xb + 7.0f, zb + 4.6f, 0.9f, 6.2f).P("ex3", xb + 12.0f, zb + 4.4f, 2.2f, 6.0f);
            var def = new LineDef { Name = "p2_schaukel", Wps = b.W, Idx = b.Idx };
            def.Windows.Add(("snapB", -0.30, 0.90, () => new Manual
            {
                Name = "Gierspin",
                Yaw = new Chan(0).Set(0.0, 0.0, 0.01).Set(0.03, RollStick, 0.05).Set(RollEnd, 0.0, 0.05),
                Roll = new Chan(0), Pitch = new Chan(0),
            }));
            def.Windows.Add(("splitTop", 0.0, 0.34, () => new Manual
            {
                Name = "Halbrolle",
                Roll = new Chan(0).Set(0.0, 0.0, 0.01).Set(0.02, 1.0, 0.04).Set(SplitRollEnd, 0.0, 0.05),
                Thr = new Chan(0.02).Set(0.0, 0.02, 0.01),
                Pitch = new Chan(0), Yaw = new Chan(0),
            }));
            return def;
        }
        public static float SplitRollEnd = 0.31f, RollEnd = 0.56f, RollStick = 1f, RollThr = 0.44f; public static float SX = -347.5f, SH = 4.4f, SR = 1.45f, SV = 4.4f;
    }

    public static class Runner
    {
        public static Pilot Last; public static float Gain = 0.4f;
        public static List<Manual> Resolve(LineDef def, Reference r)
        {
            var man = new List<Manual>();
            foreach (var (wp, off, dur, make) in def.Windows)
            {
                int i = def.Idx[wp]; double t = r.Marks.First(m => m.wpIndex == i).t + off;
                var m = make(); m.T0 = t; m.T1 = t + dur; man.Add(m);
            }
            return man;
        }

        public static Sim Fly2(World w, Reference r, List<Manual> man, out Pilot pilot, int steps)
        {
            var sim = new Sim(w);
            sim.Pos = r.P[0]; sim.Vel = r.V[0];
            var fwd = r.V[0]; fwd.Y = 0; fwd = Vector3.Normalize(fwd);
            sim.Rot = Sim.Attitude(MathF.Atan2(fwd.X, fwd.Z) * 180f / MathF.PI, 15f);
            foreach (var m in man) { m.TStart = -1; m.Done = false; m.Roll?.Bake(0, m.T1 - m.T0 + 0.3); m.Pitch?.Bake(0, m.T1 - m.T0 + 0.3); m.Yaw?.Bake(0, m.T1 - m.T0 + 0.3); m.Thr?.Bake(0, m.T1 - m.T0 + 0.3); }
            pilot = new Pilot(sim, r, man);
            for (int k = 0; k < steps && pilot.Kref < r.N - 2; k++) { double t = k / 1000.0; sim.Step(pilot.Next(k, t), t); }
            Last = pilot; return sim;
        }

        public static Sim Fly(World w, Reference r, List<Manual> man, out Pilot pilot)
        {
            var sim = new Sim(w);
            sim.Pos = r.P[0]; sim.Vel = r.V[0];
            var fwd = r.V[0]; fwd.Y = 0; fwd = Vector3.Normalize(fwd);
            float yaw = MathF.Atan2(fwd.X, fwd.Z) * 180f / MathF.PI;
            sim.Rot = Sim.Attitude(yaw, 15f);
            foreach (var m in man) { m.TStart = -1; m.Done = false; m.Roll?.Bake(0, m.T1 - m.T0 + 0.3); m.Pitch?.Bake(0, m.T1 - m.T0 + 0.3); m.Yaw?.Bake(0, m.T1 - m.T0 + 0.3); m.Thr?.Bake(0, m.T1 - m.T0 + 0.3); }
            pilot = new Pilot(sim, r, man);
            int kmax = (int)(r.N * 1.4); for (int k = 0; k < kmax && pilot.Kref < r.N - 2; k++) { double t = k / 1000.0; sim.Step(pilot.Next(k, t), t); }
            Last = pilot;
            return sim;
        }

        /// <summary>Iteratives Lernen: die Sollbahn wird um den beobachteten Fehler verschoben, bis die geflogene Bahn der gewuenschten folgt.</summary>
        public static (Sim sim, Reference used, List<Manual> man) FlyIlc(World w, LineDef def, int iters, bool verbose)
        {
            var r0 = Reference.Build(def.Wps, def.LatMax, def.AccMax, 3f);
            var man = Resolve(def, r0);
            var c = new Vector3[r0.N];
            Reference used = r0; Sim sim = null; Pilot lastPilot = null;
            for (int it = 0; it <= iters; it++)
            {
                var P = new Vector3[r0.N]; for (int k = 0; k < P.Length; k++) P[k] = r0.P[k] + c[k];
                used = r0.WithPositions(P);
                sim = Fly(w, used, man, out var pilot); lastPilot = pilot; Last = pilot;
                var acc = new Vector3[r0.N]; var cnt = new int[r0.N]; double rms = 0, mx = 0; int nn = 0;
                for (int j = 0; j < sim.Log.Count && j < pilot.KLog.Count; j++)
                {
                    int kj = pilot.KLog[j]; var e = r0.P[kj] - sim.Log[j].Pos;
                    if (j > 800) { double el = e.Length(); rms += el * el; mx = Math.Max(mx, el); nn++; }
                    acc[kj] += e; cnt[kj]++;
                }
                rms = Math.Sqrt(rms / Math.Max(1, nn));
                if (verbose) Console.WriteLine($"  ILC {it}: Fehler (zur Bahn) rms {rms * 100:F1} cm, max {mx * 100:F1} cm, Dauer {sim.Log.Count / 1000.0:F2} s");
                if (it == iters) break;
                var err = new Vector3[r0.N];
                int last = -1;
                for (int k = 0; k < r0.N; k++)
                {
                    if (cnt[k] > 0) { err[k] = acc[k] / cnt[k]; if (last >= 0 && k - last > 1) for (int q = last + 1; q < k; q++) err[q] = Vector3.Lerp(err[last], err[k], (q - last) / (float)(k - last)); last = k; }
                }
                for (int k = last + 1; k < r0.N; k++) err[k] = Vector3.Zero;
                for (int k = 0; k < Math.Min(800, r0.N); k++) err[k] = Vector3.Zero;
                foreach (var m in man) for (int k = (int)((m.T0 - 0.15) * 1000); k < (int)((m.T1 + 0.45) * 1000); k++) if (k >= 0 && k < err.Length) err[k] = Vector3.Zero;
                err = Reference.SmoothPublic(err, 35);
                for (int k = 0; k < r0.N; k++) c[k] += Gain * err[k];
            }
            return (sim, r0, man);
        }
    }
}
