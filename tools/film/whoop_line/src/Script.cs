using System;
using System.Collections.Generic;

namespace WhoopLine
{
    /// <summary>
    /// Ein Stick-Kanal als Folge von weichen Rampen: `Set(t, wert, rampe)` haelt den vorigen Wert bis t und geht dann in
    /// `rampe` Sekunden (smootherstep) auf `wert`. Dazu ein winziges, langsames Zittern wie von Daumen.
    /// </summary>
    public sealed class Chan
    {
        readonly List<(double t, double v, double r)> ev = new List<(double, double, double)>();
        readonly double init; readonly double tremor; readonly int seed;
        double[] arr;
        public Chan(double init, double tremor = 0.0, int seed = 1) { this.init = init; this.tremor = tremor; this.seed = seed; }

        public Chan Set(double t, double v, double ramp = 0.12) { ev.Add((t, v, Math.Max(ramp, 0.004))); arr = null; return this; }
        public int EventCount => ev.Count;
        /// <summary>Haengt die Ereignisse eines anderen Kanals um dt Sekunden verschoben an (Kombo-Bausteine).</summary>
        public Chan Append(Chan o, double dt) { foreach (var e in o.ev) ev.Add((e.t + dt, e.v, e.r)); arr = null; return this; }

        static double Ease(double x) { x = Math.Clamp(x, 0, 1); return x * x * x * (x * (x * 6 - 15) + 10); }

        /// <summary>Werte im 1-ms-Raster von t0 an.</summary>
        public void Bake(double t0, double t1)
        {
            int n = (int)Math.Ceiling((t1 - t0) * 1000) + 2;
            arr = new double[n];
            for (int k = 0; k < n; k++) arr[k] = init;
            var sorted = new List<(double t, double v, double r)>(ev); sorted.Sort((a, b) => a.t.CompareTo(b.t));
            foreach (var e in sorted)
            {
                int i0 = Math.Clamp((int)Math.Round((e.t - t0) * 1000), 0, n - 1);
                double s = arr[i0];
                for (int k = i0; k < n; k++)
                {
                    double tau = ((k - i0) / 1000.0) / e.r;
                    arr[k] = tau >= 1 ? e.v : s + (e.v - s) * Ease(tau);
                }
            }
            if (tremor > 0)
                for (int k = 0; k < n; k++)
                {
                    double t = t0 + k / 1000.0;
                    double z = Math.Sin(2 * Math.PI * (1.3 * t) + seed) * 0.5 + Math.Sin(2 * Math.PI * (2.9 * t) + seed * 2.1) * 0.3 + Math.Sin(2 * Math.PI * (5.3 * t) + seed * 0.7) * 0.2;
                    arr[k] += tremor * z;
                }
        }

        public double At(int k) => arr[Math.Clamp(k, 0, arr.Length - 1)];
    }

    /// <summary>Die vier Kanaele einer Linie (Mode 2: links Gas/Gier, rechts Nick/Roll).</summary>
    public sealed class StickScript
    {
        public Chan Thr, Roll, Pitch, Yaw;
        public StickScript(double thr0)
        {
            Thr = new Chan(thr0, 0.006, 1); Roll = new Chan(0, 0.010, 2); Pitch = new Chan(0, 0.010, 3); Yaw = new Chan(0, 0.008, 4);
        }
        public void Bake(double t0, double t1) { Thr.Bake(t0, t1); Roll.Bake(t0, t1); Pitch.Bake(t0, t1); Yaw.Bake(t0, t1); }
    }
}
