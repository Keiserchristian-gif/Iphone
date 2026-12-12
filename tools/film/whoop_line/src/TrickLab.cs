using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace WhoopLine
{
    /// <summary>Isolierter Trickversuch: geradeaus in Hoehe h mit v, dann ein Handfenster, danach faengt der Bahnregler ab.</summary>
    public sealed class TrickResult
    {
        public double MaxTilt, Vx, HExit, NetRoll, NetPitch, NetYaw, Dh, Sag, MinH, TRecover, VExit, VyExit, TiltExit, Cost; public bool Crash;
        public override string ToString() => $"Roll {NetRoll:F0} Nick {NetPitch:F0} Gier {NetYaw:F0} | dH {Dh:F2} m Einbruch {Sag:F2} m | Erholung {TRecover:F2} s v {VExit:F1} vy {VyExit:F1} Kipp {TiltExit:F0} | {(Crash ? "BODEN" : "ok")}";
    }

    public static class TrickLab
    {
        public static TrickResult Run(World w, float v, float h, Func<Manual> make, double window, float tailS = 2.5f, bool keep = false, int evalMs = 1500)
        {
            var b = new LB(w);
            float x0 = -396f, z = -224.5f;
            for (int i = 0; i <= 12; i++) b.P(i == 4 ? "w0" : null, x0 + i * 4.5f, z, h, v);
            var r = Reference.Build(b.W, 16f, 9f, 3f);
            var man = new List<Manual>();
            var m = make(); double t0 = r.Marks.First(q => q.wpIndex == 4).t; m.T0 = t0; m.T1 = t0 + window; man.Add(m);
            var sim = Runner.Fly2(w, r, man, out var pilot, (int)((t0 + window + tailS) * 1000));
            int k0 = (int)(t0 * 1000), kStart = (int)(pilot.StartIdx(m) );
            LastKs = Math.Max(0, (int)(m.TStart * 1000) - 1);
            var res = new TrickResult();
            double gEntry = 0; var Lg = sim.Log;
            int ks = Math.Max(0, (int)(m.TStart * 1000) - 1);
            float hEntry = Lg[ks].Pos.Y - (w.Ground.Height(Lg[ks].Pos.X, Lg[ks].Pos.Z) + World.GroundOffset);
            double pr = 0, pp = 0, py = 0; res.MinH = 99;
            int kEnd = Lg.Count - 1; int kw1 = (int)((m.TStart + window) * 1000);
            Vector3 prevR = Vector3.Transform(Vector3.UnitY, Lg[ks].Rot);
            for (int k = ks + 1; k <= kEnd; k++)
            {
                var W = Lg[k].W; // Koerperrate rad/s: x nick, y gier, z roll
                py += W.Y / 1000.0; pp += W.X / 1000.0; pr += W.Z / 1000.0;
                float hh = Lg[k].Pos.Y - (w.Ground.Height(Lg[k].Pos.X, Lg[k].Pos.Z) + World.GroundOffset);
                if (k <= kw1 + evalMs) res.MinH = Math.Min(res.MinH, hh);
            }
            res.NetRoll = -pr * 180 / Math.PI; res.NetPitch = pp * 180 / Math.PI; res.NetYaw = py * 180 / Math.PI;
            int ke = Math.Min(kEnd, kw1 + evalMs);
            var u0 = Vector3.Transform(Vector3.UnitY, Lg[ks].Rot);
            for (int k = ks; k <= ke; k++) { var uu = Vector3.Transform(Vector3.UnitY, Lg[k].Rot); res.MaxTilt = Math.Max(res.MaxTilt, Math.Acos(Math.Clamp(Vector3.Dot(uu, u0), -1f, 1f)) * 180 / Math.PI); }
            res.Vx = Lg[ke].Vel.X;
            float he = Lg[ke].Pos.Y - (w.Ground.Height(Lg[ke].Pos.X, Lg[ke].Pos.Z) + World.GroundOffset);
            res.Dh = he - hEntry; res.HExit = he; res.Sag = hEntry - res.MinH; res.Crash = sim.Crashed; res.VExit = Lg[ke].Vel.Length(); res.VyExit = Lg[ke].Vel.Y;
            var up = Vector3.Transform(Vector3.UnitY, Lg[ke].Rot); res.TiltExit = Math.Acos(Math.Clamp(up.Y, -1f, 1f)) * 180 / Math.PI;
            res.TRecover = 0;
            for (int k = kw1; k <= kEnd; k++)
            {
                var u = Vector3.Transform(Vector3.UnitY, Lg[k].Rot); if (Math.Acos(Math.Clamp(u.Y, -1f, 1f)) * 180 / Math.PI < 35 && Math.Abs(Lg[k].Vel.Y) < 1.0) { res.TRecover = (k - kw1) / 1000.0; break; }
                res.TRecover = (k - kw1) / 1000.0;
            }
            if (keep) LastSim = sim;
            return res;
        }
        public static Sim LastSim; public static int LastKs; public static LoopFit LastFit;

        // ---- Trickfabriken (Parametervektor -> Handfenster) ----
        public static Manual RollM(double[] p)
        {
            double A = p[0], tH = p[1];
            return new Manual
            {
                Name = "Rolle",
                Roll = new Chan(0).Set(0.0, 0.0, 0.01).Set(0.04, A, Rp(A)).Set(0.04 + tH, 0.0, Rp(A)),
                Thr = new Chan(p[2]).Set(0.0, p[2], 0.02).Set(0.04 + tH * p[5], p[3], 0.03).Set(0.04 + tH * 0.82, p[4], 0.03).Set(0.04 + tH + 0.12, p[4] * 0.5, 0.05),
                Pitch = new Chan(0).Set(0.0, p[6], 0.03).Set(0.12, 0, 0.06), Yaw = new Chan(0),
            };
        }
        // Split-S: Rolle auf den Ruecken, dann Zug nach unten und Abfangen in Gegenrichtung (Fenster deckt die ganze Figur)
        public static Manual SplitM(double[] p)
        {
            double A = p[0], tR = p[1], tGap = p[2], Ap = p[3], tP = p[4];
            double tp0 = 0.04 + tR + tGap;
            return new Manual
            {
                Name = "Split-S",
                Roll = new Chan(0).Set(0.0, 0.0, 0.01).Set(0.04, A, Rp(A)).Set(0.04 + tR, 0.0, Rp(A)),
                Pitch = new Chan(0).Set(0.0, 0.0, 0.01).Set(tp0, -Ap, Rp(Ap)).Set(tp0 + tP, -p[7], Rp(Ap - p[7])).Set(tp0 + tP + 0.25, 0.0, Rp(p[7])),
                Thr = new Chan(p[5]).Set(0.0, p[5], 0.02).Set(0.04 + tR, p[5], 0.02).Set(tp0 + 0.05, p[6], 0.15).Set(tp0 + tP, p[6] * 0.8, 0.1),
                Yaw = new Chan(0),
            };
        }
        public static double SplitWin(double[] p) => 0.04 + p[1] + p[2] + p[4] + 0.6;
        public static double SplitCost(TrickResult r, double hTarget) => Math.Max(0, 176 - r.MaxTilt) / 6 + Math.Max(0, -r.Vx - 0) * 0 + Math.Max(0, 3.5 + r.Vx) * 1.0 + Math.Abs(r.HExit - hTarget) * 2 + r.TiltExit / 25 + Math.Abs(r.VyExit) * 0.6 + (r.Crash ? 50 : 0) + Math.Max(0, 0.5 - r.MinH) * 20;
        // Powerloop: Nick-Stick (zwei Stufen) und Gas an 5 Stuetzstellen
        public static Manual LoopM(double[] p)
        {
            double A1 = p[0], A2 = p[1], T = p[2];
            var thr = new Chan(p[3]).Set(0.0, p[3], 0.03);
            for (int i = 1; i < 5; i++) thr.Set(T * i / 4.0, p[3 + i], 0.18);
            thr.Set(T + 0.15, p[7], 0.12);
            return new Manual
            {
                Name = "Powerloop",
                Pitch = new Chan(0).Set(0.0, 0.0, 0.01).Set(0.03, -A1, 0.12).Set(T * 0.5, -A2, 0.3).Set(T, 0.0, Rp(A2) + 0.04),
                Thr = thr, Roll = new Chan(0), Yaw = new Chan(0),
            };
        }
        public static double LoopWin(double[] p) => p[2] + 0.5;
        public sealed class LoopFit { public double R, Spread, Cx, Cy, Ang; public double Drift; }
        public static LoopFit FitLoop(Sim sim, int ks, int ke)
        {
            var L = sim.Log; double ang = 0; int kend = ke;
            for (int k = ks + 1; k <= ke; k++) { ang += -L[k].W.X / 1000.0 * 180 / Math.PI; if (ang >= 352) { kend = k; break; } }
            int n = kend - ks; if (n < 50) return new LoopFit { R = 0, Spread = 9 };
            // Kasa-Anpassung in der (x,y)-Ebene (Flugrichtung/oben)
            double sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0, sxz = 0, syz = 0, sz = 0; int m = 0;
            double x0 = L[ks].Pos.X, y0 = L[ks].Pos.Y;
            for (int k = ks; k <= kend; k += 5) { double x = L[k].Pos.X - x0, y = L[k].Pos.Y - y0, z2 = x * x + y * y; sx += x; sy += y; sxx += x * x; syy += y * y; sxy += x * y; sxz += x * z2; syz += y * z2; sz += z2; m++; }
            double a11 = sxx - sx * sx / m, a12 = sxy - sx * sy / m, a22 = syy - sy * sy / m;
            double b1 = 0.5 * (sxz - sx * sz / m), b2 = 0.5 * (syz - sy * sz / m);
            double det = a11 * a22 - a12 * a12; if (Math.Abs(det) < 1e-9) return new LoopFit { R = 0, Spread = 9 };
            double cx = (b1 * a22 - b2 * a12) / det, cy = (a11 * b2 - a12 * b1) / det;
            double sr = 0, sr2 = 0; int c = 0, kk = 0; double zmax = 0;
            for (int k = ks; k <= kend; k += 5) { double x = L[k].Pos.X - x0, y = L[k].Pos.Y - y0; double r = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)); sr += r; sr2 += r * r; c++; zmax = Math.Max(zmax, Math.Abs(L[k].Pos.Z - L[ks].Pos.Z)); kk = k; }
            double R = sr / c; double sd = Math.Sqrt(Math.Max(0, sr2 / c - R * R));
            return new LoopFit { R = R, Spread = sd / R, Cx = cx, Cy = cy, Ang = ang, Drift = zmax };
        }
        public static double LoopCost(TrickResult r, LoopFit f, double Rt) => (f.Spread / 0.04) + Math.Abs(f.R - Rt) * 6 + Math.Max(0, 352 - f.Ang) / 10 + Math.Abs(r.Dh) * 2 + r.TRecover + (r.Crash ? 50 : 0) + r.TiltExit / 30 + Math.Max(0, 4.0 - r.VExit) * 2 + f.Drift * 5 + Math.Abs(r.VyExit);
        public static Manual YawM(double[] p)
        {
            double A = p[0], tH = p[1];
            return new Manual
            {
                Name = "Gier-Snap",
                Yaw = new Chan(0).Set(0.0, 0.0, 0.01).Set(0.04, A, Rp(A)).Set(0.04 + tH, 0.0, Rp(A)),
                Thr = new Chan(p[2]).Set(0.0, p[2], 0.03).Set(0.04 + tH, p[3], 0.1),
                Roll = new Chan(0), Pitch = new Chan(0),
            };
        }
        public static double YawWin(double[] p) => 0.04 + p[1] + 0.35;
        public static double YawCost(TrickResult r) => Math.Abs(Math.Abs(r.NetYaw) - 360) / 15 + Math.Max(0, r.Sag - 0.2) * 3 + Math.Abs(r.Dh) * 1.5 + r.TRecover * 0.8 + (r.Crash ? 50 : 0) + r.TiltExit / 30 + Math.Abs(r.NetRoll) / 60 + Math.Abs(r.NetPitch) / 60;
        public static Manual FlipM(double[] p, int dir)
        {
            double A = p[0] * dir, tH = p[1];
            return new Manual
            {
                Name = dir > 0 ? "Frontflip" : "Backflip",
                Pitch = new Chan(0).Set(0.0, 0.0, 0.01).Set(0.04, A, Rp(A)).Set(0.04 + tH, 0.0, Rp(A)),
                Thr = new Chan(p[2]).Set(0.0, p[2], 0.02).Set(0.04 + tH * p[5], p[3], 0.03).Set(0.04 + tH * 0.82, p[4], 0.03).Set(0.04 + tH + 0.12, p[4] * 0.5, 0.05),
                Roll = new Chan(0).Set(0.0, p[6], 0.03).Set(0.12, 0, 0.06), Yaw = new Chan(0),
            };
        }
        public static double Rp(double a) => 0.11 * Math.Abs(a) + 0.02;   // Rampenlaenge, damit die Stickrate <= ca. 17/s bleibt
        public static double RollWin(double[] p) => 0.04 + p[1] + 0.3;
        public static double RollCost(TrickResult r, double target = 360) => Math.Abs(Math.Abs(r.NetRoll) - target) / 20 + Math.Max(0, r.Sag - 0.3) * 3 + Math.Abs(r.Dh) * 1.5 + r.TRecover * 0.8 + (r.Crash ? 50 : 0) + r.TiltExit / 30 + Math.Abs(r.NetPitch) / 40 + Math.Abs(r.NetYaw) / 40;
        public static double FlipCost(TrickResult r) => Math.Abs(Math.Abs(r.NetPitch) - 360) / 20 + Math.Max(0, r.Sag - 0.3) * 3 + Math.Abs(r.Dh) * 1.5 + r.TRecover * 0.8 + (r.Crash ? 50 : 0) + r.TiltExit / 30 + Math.Abs(r.NetRoll) / 40 + Math.Abs(r.NetYaw) / 40;

        public static double[] Search(Func<double[], TrickResult> eval, Func<TrickResult, double> cost, double[] lo, double[] hi, int n, int seed, double[] start = null)
        {
            var rnd = new Random(seed); double[] best = start ?? lo.Select((l, i) => 0.5 * (l + hi[i])).ToArray(); double bc = cost(eval(best));
            for (int it = 0; it < n; it++)
            {
                double sc = it < n / 3 ? 1.0 : (it < 2 * n / 3 ? 0.25 : 0.08);
                var c = best.Select((x, i) => it < n / 4 ? lo[i] + rnd.NextDouble() * (hi[i] - lo[i]) : Math.Clamp(x + (rnd.NextDouble() * 2 - 1) * sc * (hi[i] - lo[i]) * 0.3, lo[i], hi[i])).ToArray();
                double cc = cost(eval(c)); if (cc < bc) { bc = cc; best = c; }
            }
            Console.WriteLine($"  Bestwert {bc:F2}");
            return best;
        }
    }
}
