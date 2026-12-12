using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace WhoopLine
{
    /// <summary>Sauberkeitskennzahlen je Trick und fuer die ganze Linie (automatisch geprueft).</summary>
    public sealed class SauberRow
    {
        public string Name; public double T0, T1, MaxSlew, JerkRms, JerkMax, Reversals, RestoreS, VIn, VOut, HIn, HOut, HeadChange, MinH, MaxH, MeanV, RadSpread = -1, Radius = -1; public bool Pass; public string Why = "";
    }

    public static class Sauber
    {
        public const double SlewLimit = 20.0;      // Stick-Einheiten je Sekunde (voller Ausschlag in 50 ms)
        public const double SpreadLimit = 0.10;    // Kreisradius-Streuung des Powerloops
        public const double RestoreLimit = 0.6;    // s bis Horizont wiederhergestellt (Kipp < 45 Grad, nach dem Trick)

        public static (List<SauberRow> rows, SauberRow all, string text) Analyse(World w, Sim sim, List<Manual> man, double tSkip, List<Output.Ev> evs)
        {
            var L = sim.Log; int n = L.Count; int k0 = (int)(tSkip * 1000);
            // Beschleunigung aus Geschwindigkeit (20 ms glaetten), Ruck aus 50 ms
            var acc = new Vector3[n];
            for (int k = 10; k < n - 10; k++) acc[k] = (L[k + 10].Vel - L[k - 10].Vel) / 0.020f;
            var jerk = new float[n];
            for (int k = 30; k < n - 30; k++) jerk[k] = ((acc[k + 25] - acc[k - 25]) / 0.050f).Length();
            Func<int, int, double> slew = (a, b) =>
            {
                double m = 0;
                for (int k = Math.Max(a, 1); k < Math.Min(b, n); k++)
                {
                    m = Math.Max(m, Math.Abs(L[k].Roll - L[k - 1].Roll) * 1000); m = Math.Max(m, Math.Abs(L[k].Pitch - L[k - 1].Pitch) * 1000); m = Math.Max(m, Math.Abs(L[k].Yaw - L[k - 1].Yaw) * 1000);
                }
                return m;
            };
            Func<int, int, double> reversals = (a, b) =>
            {   // Vorzeichenwechsel von Roll/Nick/Gier mit Ausschlag > 0,15 binnen 0,25 s
                int c = 0; var last = new int[3]; var lastK = new int[] { -9999, -9999, -9999 };
                for (int k = Math.Max(a, 0); k < Math.Min(b, n); k += 5)
                {
                    float[] v = { L[k].Roll, L[k].Pitch, L[k].Yaw };
                    for (int ax = 0; ax < 3; ax++) { if (Math.Abs(v[ax]) < 0.15f) continue; int sg = Math.Sign(v[ax]); if (last[ax] != 0 && sg != last[ax] && k - lastK[ax] < 250) c++; last[ax] = sg; lastK[ax] = k; }
                }
                return c;
            };
            Func<int, double> tilt = k => { var u = Vector3.Transform(Vector3.UnitY, L[k].Rot); return Math.Acos(Math.Clamp(u.Y, -1f, 1f)) * 180 / Math.PI; };
            var rows = new List<SauberRow>(); var sb = new StringBuilder();
            sb.AppendLine("Sauberkeitskennzahlen (automatisch aus dem 1-kHz-Lauf)");
            sb.AppendLine($"Grenzen: Stick-Anstiegsrate <= {SlewLimit:F0}/s, Kreisradius-Streuung <= {SpreadLimit * 100:F0} %, Horizont binnen {RestoreLimit:F1} s (Kipp < 45 Grad), keine Korrekturen (Vorzeichenwechsel) im Trick");
            foreach (var m in man)
            {
                if (m.TStart < 0) continue;
                int a = (int)(m.TStart * 1000), b = (int)((m.TStart + (m.T1 - m.T0)) * 1000); if (b >= n) continue;
                var r = new SauberRow { Name = m.Name, T0 = m.TStart - tSkip, T1 = m.TStart + (m.T1 - m.T0) - tSkip };
                r.MaxSlew = slew(a, b); r.Reversals = reversals(a, b);
                double s2 = 0; int c = 0; double jm = 0; for (int k = a + 30; k < b - 30; k++) { s2 += jerk[k] * jerk[k]; c++; jm = Math.Max(jm, jerk[k]); }
                r.JerkRms = Math.Sqrt(s2 / Math.Max(1, c)); r.JerkMax = jm;
                r.VIn = L[a].Vel.Length(); r.VOut = L[b].Vel.Length();
                r.HIn = L[a].Pos.Y - (w.Ground.Height(L[a].Pos.X, L[a].Pos.Z) + World.GroundOffset); r.HOut = L[b].Pos.Y - (w.Ground.Height(L[b].Pos.X, L[b].Pos.Z) + World.GroundOffset);
                var f0 = Vector3.Transform(Vector3.UnitZ, L[a].Rot); var f1 = Vector3.Transform(Vector3.UnitZ, L[b].Rot);
                r.HeadChange = Math.Abs(((Math.Atan2(f1.X, f1.Z) - Math.Atan2(f0.X, f0.Z)) * 180 / Math.PI + 540) % 360 - 180);
                r.MinH = 99; r.MaxH = -99; double sv = 0; for (int k = a; k <= b; k++) { double h = L[k].Pos.Y - (w.Ground.Height(L[k].Pos.X, L[k].Pos.Z) + World.GroundOffset); r.MinH = Math.Min(r.MinH, h); r.MaxH = Math.Max(r.MaxH, h); sv += L[k].Vel.Length(); }
                r.MeanV = sv / (b - a + 1);
                r.RestoreS = 9; for (int k = b; k < Math.Min(n, b + 1500); k++) if (tilt(k) < 45) { r.RestoreS = (k - b) / 1000.0; break; }
                if (m.Name.StartsWith("Powerloop")) { var f = TrickLab.FitLoop(sim, a, b); r.RadSpread = f.Spread; r.Radius = f.R; }
                var why = new List<string>();
                if (r.MaxSlew > SlewLimit) why.Add($"Stickrate {r.MaxSlew:F0}/s");
                if (r.RadSpread > SpreadLimit) why.Add($"Radius-Streuung {r.RadSpread * 100:F1} %");
                if (r.RestoreS > RestoreLimit) why.Add($"Horizont erst nach {r.RestoreS:F2} s");
                if (r.Reversals > (m.Name.Contains("flip") ? 1 : 0)) why.Add($"{r.Reversals:F0} Korrekturen");
                r.Pass = why.Count == 0; r.Why = string.Join(", ", why); rows.Add(r);
                sb.AppendLine($"  {r.Name,-34} {r.T0,5:F1}-{r.T1,5:F1} s | Stickrate max {r.MaxSlew,4:F0}/s | Ruck RMS {r.JerkRms,5:F0} max {r.JerkMax,5:F0} m/s3 | Korrekturen {r.Reversals:F0} | Horizont {r.RestoreS:F2} s | v {r.VIn:F1} -> {r.VOut:F1} m/s | h {r.HIn:F2} -> {r.HOut:F2} m (min {r.MinH:F2}, max {r.MaxH:F2}) | Kurswechsel {r.HeadChange:F0} Grad" + (r.Radius > 0 ? $" | Radius {r.Radius:F2} m Streuung {r.RadSpread * 100:F1} %" : "") + (r.Pass ? " | ok" : " | NICHT ok: " + r.Why));
            }
            var all = new SauberRow { Name = "Gesamtlinie" };
            int ka = k0, kb = n - 1; double ss = 0; double vmax = 0; for (int k = ka; k <= kb; k++) { double v = L[k].Vel.Length(); ss += v; vmax = Math.Max(vmax, v); }
            all.MeanV = ss / (kb - ka + 1); all.MaxSlew = slew(ka, kb); all.T1 = (kb - ka) / 1000.0;
            double jall = 0; int cj = 0; for (int k = ka + 30; k < kb - 30; k++) { jall += jerk[k] * jerk[k]; cj++; } all.JerkRms = Math.Sqrt(jall / Math.Max(1, cj));
            sb.AppendLine($"  Gesamt: Dauer {all.T1:F1} s, Tempo Mittel {all.MeanV:F1} m/s (max {vmax:F1}), Stickrate max {all.MaxSlew:F0}/s, Ruck RMS {all.JerkRms:F0} m/s3, Abstuerze: {(sim.Crashed ? "JA" : "nein")}");
            // Elementtakt
            var ts = evs.OrderBy(e => e.T0).Select(e => e.T0).ToList(); var gaps = new List<double>(); for (int i = 1; i < ts.Count; i++) gaps.Add(ts[i] - ts[i - 1]);
            if (gaps.Count > 0) sb.AppendLine($"  Elementtakt: {ts.Count} Elemente, Abstand der Einsaetze Mittel {gaps.Average():F1} s, max {gaps.Max():F1} s");
            return (rows, all, sb.ToString());
        }
    }
}
