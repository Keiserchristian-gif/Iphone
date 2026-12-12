using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace WhoopLine
{
    /// <summary>Kollisionspruefung: Huelle des Whoops gegen Spielplatz P2 und Boden.</summary>
    public static class Check
    {
        // Huelle (Meteor75-Klasse): Motorabstand +-26,5 mm, Prop 40 mm (Radius 20 mm), Ringwand aussen Radius 25 mm
        public const float MotorOff = 0.0265f, PropR = 0.025f, RingR = 0.025f, BodyR = 0.045f;
        public static readonly Vector3 CamOff = new Vector3(0f, 0.022f, 0.0305f);   // FPV-Kameralinse im Koerper (Preset)
        public const float MinProp = 0.08f, MinCam = 0.15f;

        static readonly Vector3[] propPts = BuildPropPoints();
        static Vector3[] BuildPropPoints()
        {
            var l = new List<Vector3>();
            foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f })
            {
                var c = new Vector3(sx * MotorOff, 0f, sz * MotorOff);
                l.Add(c);
                for (int k = 0; k < 8; k++) { float a = k * MathF.PI / 4f; l.Add(c + new Vector3(MathF.Cos(a) * PropR, 0f, MathF.Sin(a) * PropR)); }
            }
            return l.ToArray();
        }

        public struct Result { public float Prop, Cam, Ring, Ground; public string PropName, CamName; public Vector3 Pos; }

        public static Result At(World w, Vector3 pos, Quaternion rot, List<Obs> near)
        {
            var r = new Result { Prop = 99f, Cam = 99f, Ring = 99f, Pos = pos, PropName = "", CamName = "" };
            var cam = pos + Vector3.Transform(CamOff, rot);
            var pp = new Vector3[propPts.Length];
            for (int i = 0; i < pp.Length; i++) pp[i] = pos + Vector3.Transform(propPts[i], rot);
            foreach (var o in near)
            {
                float dc = o.Dist(cam); if (dc < r.Cam) { r.Cam = dc; r.CamName = o.Name; }
                foreach (var p in pp) { float d = o.Dist(p); if (d < r.Prop) { r.Prop = d; r.PropName = o.Name; } }
            }
            // Boden: tiefster Punkt von Prop und Ringwand
            float gMin = 99f;
            foreach (var p in pp) { float g = p.Y - (w.Ground.Height(p.X, p.Z) + World.GroundOffset); gMin = MathF.Min(gMin, g); }
            r.Ground = gMin; if (gMin < r.Prop) { r.Prop = gMin; r.PropName = "Boden"; }
            float gc = cam.Y - (w.Ground.Height(cam.X, cam.Z) + World.GroundOffset); if (gc < r.Cam) { r.Cam = gc; r.CamName = "Boden"; }
            return r;
        }

        public static List<Obs> Near(World w, Vector3 p, float radius)
        {
            var l = new List<Obs>();
            foreach (var o in w.Obstacles) if (o.Quick(p) < radius) l.Add(o);
            return l;
        }

        /// <summary>Prueft das 1-kHz-Log; schreibt je Sekunde den Mindestabstand. Gibt Mindestwerte zurueck.</summary>
        public static (float prop, float cam, string text) Run(World w, IList<Sample> log, double tSkip, string title, double t0Out = 0)
        {
            var sb = new StringBuilder();
            float gProp = 99, gCam = 99; string gPN = "", gCN = ""; float gT1 = 0, gT2 = 0;
            int sec = -1; Result worstProp = default, worstCam = default; float sp = 99, sc = 99; double secT1 = 0, secT2 = 0;
            var rows = new List<string>();
            void Flush(int s)
            {
                if (s < 0) return;
                rows.Add($"{s,3} - {s + 1,3} s | Props {sp * 100,7:F1} cm ({worstProp.PropName,-20}) | Kamera {sc * 100,7:F1} cm ({worstCam.CamName,-20}) | bei t={secT1:F2} / {secT2:F2} s" +
                         $" | {(sp >= MinProp && sc >= MinCam ? "ok" : "ZU NAH")}");
            }
            for (int k = 0; k < log.Count; k += 2)
            {
                var L = log[k]; double t = L.T - tSkip; if (t < t0Out) continue;
                var near = Near(w, L.Pos, 1.2f);
                var r = At(w, L.Pos, L.Rot, near);
                int s = (int)Math.Floor(t);
                if (s != sec) { Flush(sec); sec = s; sp = 99; sc = 99; }
                if (r.Prop < sp) { sp = r.Prop; worstProp = r; secT1 = t; }
                if (r.Cam < sc) { sc = r.Cam; worstCam = r; secT2 = t; }
                if (r.Prop < gProp) { gProp = r.Prop; gPN = r.PropName; gT1 = (float)t; }
                if (r.Cam < gCam) { gCam = r.Cam; gCN = r.CamName; gT2 = (float)t; }
            }
            Flush(sec);
            sb.AppendLine(title);
            sb.AppendLine($"Hülle: 4 Ringwand-Kreise um die Props (Radius {PropR * 1000:F0} mm, Motorabstand {MotorOff * 1000:F1} mm), Kamerapunkt (Linse) {CamOff.Z * 1000:F1} mm vor, {CamOff.Y * 1000:F0} mm über dem Schwerpunkt.");
            sb.AppendLine($"Vorgabe: Props >= {MinProp * 100:F0} cm, Kamera >= {MinCam * 100:F0} cm zu Festgeräten, Bäumen und Boden. Abstände = kürzeste Entfernung zur Oberfläche.");
            sb.AppendLine("Mindestabstand je Sekunde:");
            foreach (var r in rows) sb.AppendLine(r);
            sb.AppendLine($"Gesamt: Props min {gProp * 100:F1} cm ({gPN}, t={gT1:F2} s), Kamera min {gCam * 100:F1} cm ({gCN}, t={gT2:F2} s) -> {(gProp >= MinProp && gCam >= MinCam ? "BESTANDEN" : "NICHT BESTANDEN")}");
            return (gProp, gCam, sb.ToString());
        }
    }
}
