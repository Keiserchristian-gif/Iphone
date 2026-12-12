using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace WhoopLine
{
    public struct Wp { public Vector3 P; public float V; public Wp(Vector3 p, float v) { P = p; V = v; } }

    /// <summary>Sollbahn p(t), v(t), a(t) im 1-ms-Raster aus Wegpunkten (Spline) und Zielgeschwindigkeiten.</summary>
    public sealed class Reference
    {
        public double Dur; public Vector3[] P, V, A; public int N;
        public float MaxThrustG;                 // groesste noetige spezifische Kraft |a+g|/g
        public float MaxLat;                     // groesste Querbeschleunigung
        public List<(double t, int wpIndex)> Marks = new List<(double, int)>();   // Zeit, zu der Wegpunkt i erreicht wird

        public static Reference Build(IList<Wp> w, float latMax, float accMax, float thrustGMax, float vMin = 2.5f)
        {
            int n = w.Count;
            // 1) Spline (zentripetal Catmull-Rom) dicht abtasten
            var pts = new List<Vector3>(); var wpIdx = new List<int>(); var vt = new List<float>();
            Func<int, Vector3> Pt = i => w[Math.Clamp(i, 0, n - 1)].P;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = i == 0 ? 2 * w[0].P - w[1].P : w[i - 1].P, p1 = w[i].P, p2 = w[i + 1].P, p3 = i + 2 >= n ? 2 * w[n - 1].P - w[n - 2].P : w[i + 2].P;
                float d1 = MathF.Sqrt(Vector3.Distance(p0, p1)), d2 = MathF.Sqrt(Vector3.Distance(p1, p2)), d3 = MathF.Sqrt(Vector3.Distance(p2, p3));
                d1 = MathF.Max(d1, 1e-3f); d2 = MathF.Max(d2, 1e-3f); d3 = MathF.Max(d3, 1e-3f);
                // Tangenten (Barry-Goldman, zentripetal)
                Vector3 m1 = (p1 - p0) / d1 - (p2 - p0) / (d1 + d2) + (p2 - p1) / d2; m1 *= d2;
                Vector3 m2 = (p2 - p1) / d2 - (p3 - p1) / (d2 + d3) + (p3 - p2) / d3; m2 *= d2;
                float len = Vector3.Distance(p1, p2); int steps = Math.Max(2, (int)(len / 0.01f));
                for (int s = 0; s < steps; s++)
                {
                    float t = (float)s / steps, t2 = t * t, t3 = t2 * t;
                    var q = (2 * t3 - 3 * t2 + 1) * p1 + (t3 - 2 * t2 + t) * m1 + (-2 * t3 + 3 * t2) * p2 + (t3 - t2) * m2;
                    pts.Add(q); wpIdx.Add(s == 0 ? i : -1); vt.Add(w[i].V + (w[i + 1].V - w[i].V) * t);
                }
            }
            pts.Add(w[n - 1].P); wpIdx.Add(n - 1); vt.Add(w[n - 1].V);
            int m = pts.Count;
            var s_ = new float[m]; for (int i = 1; i < m; i++) s_[i] = s_[i - 1] + Vector3.Distance(pts[i], pts[i - 1]);
            // 2) Kruemmung (ueber +-5 cm) und Geschwindigkeitsgrenze
            var kap = new float[m];
            int hh = 12;
            for (int i = 0; i < m; i++)
            {
                int a = Math.Max(0, i - hh), b = Math.Min(m - 2, i + hh);
                if (b - a < 4) continue;
                var ta = Vector3.Normalize(pts[a + 1] - pts[a]); var tb = Vector3.Normalize(pts[b + 1] - pts[b]);
                float ds = s_[b] - s_[a];
                kap[i] = ds > 1e-4f ? (tb - ta).Length() / ds : 0f;
            }
            var v = new float[m];
            for (int i = 0; i < m; i++) v[i] = MathF.Max(vMin, MathF.Min(vt[i], kap[i] > 1e-4f ? MathF.Sqrt(latMax / kap[i]) : 99f));
            // laengs-Beschleunigung begrenzen (vor/zurueck)
            for (int it = 0; it < 2; it++)
            {
                for (int i = 1; i < m; i++) v[i] = MathF.Min(v[i], MathF.Sqrt(v[i - 1] * v[i - 1] + 2 * accMax * (s_[i] - s_[i - 1])));
                for (int i = m - 2; i >= 0; i--) v[i] = MathF.Min(v[i], MathF.Sqrt(v[i + 1] * v[i + 1] + 2 * accMax * (s_[i + 1] - s_[i])));
            }
            // 3) Zeitraster
            var tAt = new double[m]; for (int i = 1; i < m; i++) tAt[i] = tAt[i - 1] + (s_[i] - s_[i - 1]) / (0.5 * (v[i] + v[i - 1]));
            double dur = tAt[m - 1]; int N = (int)(dur * 1000) + 1;
            var P = new Vector3[N]; int j = 0;
            var marks = new List<(double, int)>();
            for (int i = 0; i < m; i++) if (wpIdx[i] >= 0) marks.Add((tAt[i], wpIdx[i]));
            for (int k = 0; k < N; k++)
            {
                double t = k / 1000.0; while (j < m - 2 && tAt[j + 1] < t) j++;
                double f = (t - tAt[j]) / Math.Max(tAt[j + 1] - tAt[j], 1e-9); f = Math.Clamp(f, 0, 1);
                P[k] = Vector3.Lerp(pts[j], pts[j + 1], (float)f);
            }
            // 4) glaetten und ableiten
            P = Smooth(P, 22);
            var V = Diff(P); V = Smooth(V, 22); var A = Diff(V); A = Smooth(A, 22);
            var r = new Reference { Dur = dur, P = P, V = V, A = A, N = N, Marks = marks };
            for (int k = 0; k < N; k++)
            {
                float tg = (A[k] + new Vector3(0, 9.81f, 0)).Length() / 9.81f; r.MaxThrustG = MathF.Max(r.MaxThrustG, tg);
                float lat = (A[k] - Vector3.Dot(A[k], V[k]) / MathF.Max(V[k].LengthSquared(), 1e-6f) * V[k]).Length(); r.MaxLat = MathF.Max(r.MaxLat, lat);
            }
            return r;
        }

        public Reference WithPositions(Vector3[] newP)
        {
            var V = Diff(newP); V = Smooth(V, 22); var A = Diff(V); A = Smooth(A, 22);
            return new Reference { Dur = Dur, P = newP, V = V, A = A, N = N, Marks = Marks, MaxThrustG = MaxThrustG, MaxLat = MaxLat };
        }
        public static Vector3[] SmoothPublic(Vector3[] x, int ms) => Smooth(x, ms);

        static Vector3[] Smooth(Vector3[] x, int sigmaMs)
        {
            int n = x.Length, r = sigmaMs * 3; var k = new float[2 * r + 1]; float sum = 0;
            for (int i = -r; i <= r; i++) { k[i + r] = MathF.Exp(-0.5f * i * i / (sigmaMs * sigmaMs)); sum += k[i + r]; }
            var y = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 acc = Vector3.Zero; float ws = 0;
                for (int d = -r; d <= r; d++) { int j = i + d; if (j < 0 || j >= n) continue; acc += x[j] * k[d + r]; ws += k[d + r]; }
                y[i] = acc / ws;
            }
            return y;
        }
        static Vector3[] Diff(Vector3[] x)
        {
            int n = x.Length; var y = new Vector3[n];
            for (int i = 0; i < n; i++) { int a = Math.Max(0, i - 5), b = Math.Min(n - 1, i + 5); y[i] = (x[b] - x[a]) / ((b - a) / 1000f); }
            return y;
        }
    }
}
