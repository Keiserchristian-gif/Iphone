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
