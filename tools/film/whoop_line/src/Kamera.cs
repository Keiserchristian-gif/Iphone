using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;

namespace WhoopLine
{
    /// <summary>Prueft Kameravorschlaege (Verfolger relativ zur Bahn, feste Standpunkte) gegen die Spielplatzgeometrie (Mindestabstand 0,5 m).</summary>
    public static class Kamera
    {
        const float MinD = 0.5f;
        static float Clear(World w, Vector3 p, out string name)
        {
            float best = p.Y - (w.Ground.Height(p.X, p.Z) + World.GroundOffset); name = "Boden";
            foreach (var o in w.Obstacles) { if (o.Quick(p) > best + 2f) continue; float d = o.Dist(p); if (d < best) { best = d; name = o.Name; } }
            return best;
        }


        /// <summary>Automatische Kameravorschlaege fuer v2: je Ereignis ein fester Standpunkt (Abstand zu Festobjekten >= 0,8 m, zur Bahn >= 1,2 m im Ereignisfenster) und Verfolger-Pruefung.</summary>
        public static string RunAuto(World w, List<Sample> log, double tSkip, List<Output.Ev> evs)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Kameravorschlaege (automatisch berechnet, Abstand zu festen Objekten und Boden >= 80 cm, zur Bahn >= 1,2 m im Ereignisfenster +-0,5 s)");
            sb.AppendLine("Zeit t in Sekunden ab Start der CSV; Positionen im Weltsystem des Spiels (x Ost, y oben, z Nord, Meter).\n");
            int n0 = (int)(tSkip * 1000);
            Vector3 PosAt(double t) { int k = Math.Clamp((int)((t + tSkip) * 1000), 0, log.Count - 1); return log[k].Pos; }
            sb.AppendLine("Feste Standpunkte (Blick auf die Mitte des Tricks; Kamera ruhig, FOV 60-75 Grad fuer die Totale, Objektiv mitschwenken):");
            foreach (var e in evs)
            {
                double tm = (e.T0 + e.T1) / 2; var c = PosAt(tm);
                double best = -1e9; Vector3 bp = default; float bc = 0, bd = 0; string bn = "";
                foreach (float d in new[] { 3.5f, 4.5f, 6f })
                    foreach (float hh in new[] { 0.8f, 1.5f, 2.2f })
                        for (int az = 0; az < 360; az += 15)
                        {
                            float a = az * MathF.PI / 180f; var p = new Vector3(c.X + MathF.Cos(a) * d, 0, c.Z + MathF.Sin(a) * d);
                            p.Y = MathF.Max(w.Ground.Height(p.X, p.Z) + World.GroundOffset + hh, c.Y - 0.5f + hh * 0.3f);
                            float cl = Clear(w, p, out string nm);
                            if (cl < 0.8f) continue;
                            float dm = 99;
                            for (double t = e.T0 - 0.5; t <= e.T1 + 0.5; t += 0.01) dm = MathF.Min(dm, Vector3.Distance(p, PosAt(t)));
                            if (dm < 1.2f) continue;
                            double score = MathF.Min(cl, 2f) + MathF.Min(dm, 4f) * 0.4 - Math.Abs(d - 4.5f) * 0.15;
                            if (score > best) { best = score; bp = p; bc = cl; bd = dm; bn = nm; }
                        }
                if (best < -1e8) sb.AppendLine($"  {e.Name,-38} {e.T0,5:F1}-{e.T1,5:F1} s: kein Standpunkt gefunden (Totale von oben waehlen)");
                else sb.AppendLine($"  {e.Name,-38} {e.T0,5:F1}-{e.T1,5:F1} s: Kamera ({bp.X:F2}, {bp.Y:F2}, {bp.Z:F2}), Blick auf ({c.X:F2}, {c.Y:F2}, {c.Z:F2}); Abstand Festobjekt {bc * 100:F0} cm ({bn}), kleinster Abstand zur Bahn {bd:F1} m");
            }
            sb.AppendLine("\nVerfolgerkameras (relativ zur Flugrichtung, Zeitanteil in dem der Abstand zu festen Objekten < 50 cm waere):");
            var defs = new (string name, float back, float side, float up)[] { ("hinten 1,6 m / 0,45 m ueber", 1.6f, 0f, 0.45f), ("hinten-oben 2,4 m / 1,2 m ueber", 2.4f, 0f, 1.2f), ("hinten-hoch 3,0 m / 2,0 m ueber", 3.0f, 0f, 2.0f), ("seitlich rechts 1,8 m", 0f, 1.8f, 0.3f), ("seitlich links 1,8 m", 0f, -1.8f, 0.3f) };
            foreach (var d in defs)
            {
                int tot = 0, bad = 0; float worst = 99; double tw = 0; string nw = ""; var secs = new SortedSet<int>();
                for (int k = n0; k < log.Count; k += 20)
                {
                    var L = log[k]; var v = new Vector3(L.Vel.X, 0, L.Vel.Z); if (v.Length() < 0.5f) continue; v = Vector3.Normalize(v);
                    var right = new Vector3(v.Z, 0, -v.X); var p = L.Pos - v * d.back + right * d.side + new Vector3(0, d.up, 0);
                    float c = Clear(w, p, out string nm); tot++; if (c < MinD) { bad++; secs.Add((int)Math.Floor(k / 1000.0 - tSkip)); }
                    if (c < worst) { worst = c; tw = k / 1000.0 - tSkip; nw = nm; }
                }
                sb.AppendLine($"  {d.name,-32}: {(tot == 0 ? 0 : 100.0 * bad / tot):F0} % der Zeit unter 50 cm; knappste Stelle {worst * 100:F0} cm ({nw}) bei t={tw:F1} s" + (secs.Count > 0 ? "; betroffene Sekunden: " + string.Join(",", secs) : ""));
            }
            return sb.ToString();
        }

        public static string Run(World w, List<Sample> log, double tSkip)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Kameravorschlaege, geprueft gegen Spielplatzgeometrie (Sicherheitsabstand " + MinD * 100 + " cm zu festen Objekten und zum Boden)\n");
            int n0 = (int)(tSkip * 1000);
            var defs = new (string name, float back, float side, float up)[] {
                ("Verfolger hinten (1,6 m hinter, 0,45 m ueber)", 1.6f, 0f, 0.45f),
                ("Verfolger hinten-oben (2,4 m hinter, 1,2 m ueber)", 2.4f, 0f, 1.2f),
                ("Verfolger seitlich rechts (1,8 m, 0,3 m ueber)", 0f, 1.8f, 0.3f),
                ("Verfolger seitlich links (1,8 m, 0,3 m ueber)", 0f, -1.8f, 0.3f),
            };
            foreach (var d in defs)
            {
                var bad = new List<string>(); float worst = 99; double tw = 0; string nw = "";
                for (int k = n0; k < log.Count; k += 20)
                {
                    var L = log[k]; var v = new Vector3(L.Vel.X, 0, L.Vel.Z); if (v.Length() < 0.5f) continue; v = Vector3.Normalize(v);
                    var right = new Vector3(v.Z, 0, -v.X);   // Unity links-haendig: rechts = (z,0,-x) bei Blick v
                    var p = L.Pos - v * d.back + right * d.side + new Vector3(0, d.up, 0);
                    float c = Clear(w, p, out string nm);
                    if (c < worst) { worst = c; tw = k / 1000.0 - tSkip; nw = nm; }
                    if (c < MinD) bad.Add($"{k / 1000.0 - tSkip:F1}");
                }
                var secs = bad.Select(s => (int)Math.Floor(double.Parse(s))).Distinct().ToList();
                sb.AppendLine($"{d.name}: knappste Stelle {worst * 100:F0} cm ({nw}) bei t={tw:F1} s; Sekunden mit Unterschreitung: {(secs.Count == 0 ? "keine" : string.Join(", ", secs))}");
            }
            sb.AppendLine();
            var sc = w.SwingCentre; float zb = sc.Z, xb = sc.X; float xs = Lines.SX;
            var stat = new (string name, float x, float z, float h)[] {
                ("S1 Powerloop Seite Sued", xb, zb - 6.0f, 1.5f), ("S2 Powerloop schraeg Suedost", xb + 5.5f, zb - 5.0f, 1.5f),
                ("S3 Split-S Seite Sued", xs, zb - 5.5f, 1.4f), ("S4 Tunnel von Suedwest", -381.5f, -222.5f, 0.9f),
                ("S5 Schaukel-Durchflug schraeg", xb + 3.5f, zb - 3.3f, 0.7f), ("S6 Totale hoch von Nordwesten", -372f, -214.0f, 3.5f),
            };
            foreach (var s in stat)
            {
                var p = new Vector3(s.x, w.Ground.Height(s.x, s.z) + World.GroundOffset + s.h, s.z);
                float c = Clear(w, p, out string nm);
                float dm = 99; double tm = 0;
                for (int k = n0; k < log.Count; k += 10) { float dd = Vector3.Distance(p, log[k].Pos); if (dd < dm) { dm = dd; tm = k / 1000.0 - tSkip; } }
                sb.AppendLine($"{s.name}: Position ({s.x:F2}, {p.Y:F2}, {s.z:F2}), Abstand zu festen Objekten {c * 100:F0} cm ({nm}), kleinster Abstand zur Bahn {dm:F2} m bei t={tm:F1} s -> {(c >= MinD && dm >= 1.0f ? "ok" : "NICHT ok")}");
            }
            return sb.ToString();
        }
    }
}
