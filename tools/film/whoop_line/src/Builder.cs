using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace WhoopLine
{
    /// <summary>Ein im Labor (gerader Anflug) aufgezeichneter Trick: Stickskript + dabei geflogene Bahn relativ zum Eintritt.</summary>
    public sealed class Trick
    {
        public string Name; public double[] P; public Func<double[], Manual> Make; public double Window; public float V, H;
        public Vector3[] Pr, Vr, Ar; public int N; public double Cx, Cy, LoopR, LoopSpread;
        public Vector3 ExitRel => Pr[N - 1]; public Vector3 ExitVelRel => Vr[N - 1];

        public static Trick Record(World w, string name, double[] p, Func<double[], Manual> make, double window, float v, float h)
        {
            var r = TrickLab.Run(w, v, h, () => make(p), window, 1.0f, true, 0);
            var sim = TrickLab.LastSim; int ks = TrickLab.LastKs; int n = (int)(window * 1000);
            n = Math.Min(n, sim.Log.Count - ks);
            var t = new Trick { Name = name, P = p, Make = make, Window = window, V = v, H = h, N = n, Pr = new Vector3[n], Vr = new Vector3[n], Ar = new Vector3[n] };
            var p0 = sim.Log[ks].Pos;
            for (int i = 0; i < n; i++) { t.Pr[i] = sim.Log[ks + i].Pos - p0; t.Vr[i] = sim.Log[ks + i].Vel; }
            for (int i = 0; i < n; i++) { int a = Math.Max(0, i - 8), b = Math.Min(n - 1, i + 8); t.Ar[i] = (t.Vr[b] - t.Vr[a]) / ((b - a) / 1000f); }
            if (name == "Powerloop") { var f = TrickLab.FitLoop(sim, ks, ks + n - 1); t.Cx = f.Cx; t.Cy = f.Cy; t.LoopR = f.R; t.LoopSpread = f.Spread; }
            return t;
        }
    }

    public sealed class Item
    {
        public string Name; public double Dur; public List<Wp> Wps; public Dictionary<string, int> Idx; public Trick T; public float HeadingDeg; public string Label;
    }

    /// <summary>Setzt eine Linie aus Wegpunktstrecken und Tricks zusammen; Tricks sind Stickskripte, ihre Bahn wird in die Sollbahn eingesetzt.</summary>
    public sealed class Builder
    {
        readonly World w; public readonly List<Item> Items = new List<Item>(); LB cur;
        public Builder(World w) { this.w = w; }
        public LB Path() { cur = new LB(w); Items.Add(new Item { Wps = cur.W, Idx = cur.Idx }); return cur; }
        public void Do(Trick t, float headingDeg, string label) { Items.Add(new Item { T = t, HeadingDeg = headingDeg, Label = label }); }
        public readonly List<(string name, double t0, double t1)> Events = new List<(string, double, double)>();
        public readonly List<Manual> Windows = new List<Manual>();
        public Reference Result; public float LatMax = 16f, AccMax = 9f, VMin = 1.0f;

        public Reference Compile()
        {
            var P = new List<Vector3>(); var V = new List<Vector3>(); var A = new List<Vector3>();
            Vector3 pos = Vector3.Zero, vel = Vector3.Zero; bool havePos = false; int idxOff = 0;
            double tOf(int k) => k / 1000.0;
            for (int ii = 0; ii < Items.Count; ii++)
            {
                var it = Items[ii];
                if (it.T == null)
                {
                    var wps = new List<Wp>(it.Wps);
                    if (havePos && ii > 0 && Items[ii - 1].T != null)
                    {   // Uebergabe: Austrittspunkt und ein Punkt 0,5 m voraus in Austrittsrichtung
                        var d = vel.Length() > 0.1f ? Vector3.Normalize(vel) : Vector3.UnitX;
                        wps.Insert(0, new Wp(pos + d * 0.5f, vel.Length())); wps.Insert(0, new Wp(pos, vel.Length()));
                    }
                    else if (havePos) wps.Insert(0, new Wp(pos, vel.Length()));
                    int nOrig = wps.Count; bool nextTrick = ii + 1 < Items.Count && Items[ii + 1].T != null;
                    if (nextTrick)
                    {
                        double ph = Items[ii + 1].HeadingDeg * Math.PI / 180; var dir = new Vector3((float)Math.Cos(ph), 0, (float)Math.Sin(ph)); var lw = wps[^1];
                        wps.Add(new Wp(lw.P + dir * 0.8f, lw.V)); wps.Add(new Wp(lw.P + dir * 1.6f, lw.V)); wps.Add(new Wp(lw.P + dir * 2.4f, lw.V));
                    }
                    var r = Reference.Build(wps, LatMax, AccMax, 3f, VMin);
                    if (nextTrick)
                    {
                        double tEnd = r.Marks.First(q => q.wpIndex == nOrig - 1).t; int nk = (int)Math.Round(tEnd * 1000) + 1;
                        r.Marks = r.Marks.Where(q => q.wpIndex < nOrig).ToList();
                        r.P = r.P.Take(nk).ToArray(); r.V = r.V.Take(nk).ToArray(); r.A = r.A.Take(nk).ToArray(); r.N = nk;
                    }
                    int add = Items[ii - (ii > 0 && Items[ii - 1].T != null ? 0 : 0)].Idx != null ? 0 : 0;
                    foreach (var kv in it.Idx)
                    {
                        int wi = kv.Value + (wps.Count - it.Wps.Count - (nextTrick ? 3 : 0));
                        var m = r.Marks.FirstOrDefault(q => q.wpIndex == wi);
                        if (m.t >= 0 && r.Marks.Any(q => q.wpIndex == wi)) NameT[kv.Key] = tOf(idxOff) + m.t;
                    }
                    // Beim Anschluss an einen Trick die ersten Abtastwerte (Uebergabe) behalten
                    int skip = 0;
                    for (int k = skip; k < r.N; k++) { P.Add(r.P[k]); V.Add(r.V[k]); A.Add(r.A[k]); }
                    idxOff += r.N - skip; pos = P[^1]; vel = V[^1]; havePos = true;
                    it.Dur = r.N / 1000.0;
                }
                else
                {
                    var t = it.T; double phi = Math.Atan2(Math.Sin(it.HeadingDeg * Math.PI / 180), Math.Cos(it.HeadingDeg * Math.PI / 180));
                    // Heading: 0 Grad = +x (Labor), 90 Grad = +z (Nord)
                    float c = (float)Math.Cos(phi), s = (float)Math.Sin(phi);
                    Func<Vector3, Vector3> rot = q => new Vector3(q.X * c - q.Z * s, q.Y, q.X * s + q.Z * c);
                    int k0 = idxOff; Vector3 p0 = pos;
                    for (int i = 0; i < t.N; i++) { P.Add(p0 + rot(t.Pr[i])); V.Add(rot(t.Vr[i])); A.Add(rot(t.Ar[i])); }
                    idxOff += t.N; pos = P[^1]; vel = V[^1];
                    var man = t.Make(t.P); man.T0 = tOf(k0); man.T1 = tOf(k0) + t.Window; man.Name = it.Label; Windows.Add(man);
                    Events.Add((it.Label, tOf(k0), tOf(k0) + t.Window));
                    it.Dur = t.Window;
                }
            }
            var res = new Reference { N = P.Count, P = P.ToArray(), V = V.ToArray(), A = A.ToArray(), Dur = P.Count / 1000.0 };
            for (int k = 0; k < res.N; k++) { float tg = (res.A[k] + new Vector3(0, 9.81f, 0)).Length() / 9.81f; res.MaxThrustG = MathF.Max(res.MaxThrustG, tg); }
            Result = res; return res;
        }
        public readonly Dictionary<string, double> NameT = new Dictionary<string, double>();
    }
}
