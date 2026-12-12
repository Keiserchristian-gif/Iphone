using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace WhoopLine
{
    /// <summary>Schreibt die 60-Hz-CSV (Unity-Weltkoordinaten) und die Ereignismarken.</summary>
    public static class Output
    {
        public sealed class Ev { public string Name; public double T0, T1; }

        /// <summary>Echtzeit (s ab Videobeginn) eines Wegpunkts: erster Abtastwert, dessen Sollindex den Wegpunkt erreicht.</summary>
        public static double RealTime(Reference r, Pilot p, int wpIndex, double tSkip)
        {
            double tr = r.Marks.First(m => m.wpIndex == wpIndex).t; int k = (int)Math.Round(tr * 1000);
            for (int j = 0; j < p.KLog.Count; j++) if (p.KLog[j] >= k) return j / 1000.0 - tSkip;
            return p.KLog.Count / 1000.0 - tSkip;
        }

        public static List<Ev> Events(LineDef def, Reference r, Pilot p, List<Manual> man)
        {
            var l = new List<Ev>(); double ts = def.TSkip;
            Func<string, double> T = n => RealTime(r, p, def.Idx[n], ts);
            void Add(string name, string a, string b) { l.Add(new Ev { Name = name, T0 = Math.Max(0, T(a)), T1 = T(b) }); }
            Add("Federwippe umfliegen", "sp1", "sp6");
            Add("Rutschen-Tunnel (unter der Plattform)", "tunnelN", "tunnelS");
            foreach (var m in man) if (m.Name == "Gierspin") l.Add(new Ev { Name = "Bang: Gier-Snap 360 Grad", T0 = m.TStart - ts, T1 = m.TStart + (m.T1 - m.T0) - ts });
            Add("Powerloop um den Schaukelbalken", "loopStart", "loopEnd");
            foreach (var m in man) if (m.Name == "Halbrolle") l.Add(new Ev { Name = "Split-S: Halbrolle", T0 = m.TStart - ts, T1 = m.TStart + (m.T1 - m.T0) - ts });
            Add("Split-S: Zug nach unten", "splitTop", "splitBottom");
            Add("Durchflug Schaukel (Mittelluecke)", "gapW0", "gapW2");
            Add("Kehre nach Norden (Bang: Gierkehre)", "u1", "u5");
            Add("Ausgang Richtung Osten", "ex1", "ex3");
            return l.OrderBy(e => e.T0).ToList();
        }

        public static void WriteCsv(string path, World w, Sim sim, Pilot pilot, LineDef def, Reference r, List<Manual> man, double fps = 60)
            => WriteCsv2(path, w, sim, Events(def, r, pilot, man), def.TSkip, fps);

        public static double RealTimeT(Pilot p, double tRef, double tSkip)
        {
            int k = (int)Math.Round(tRef * 1000);
            for (int j = 0; j < p.KLog.Count; j++) if (p.KLog[j] >= k) return j / 1000.0 - tSkip;
            return p.KLog.Count / 1000.0 - tSkip;
        }

        public static void WriteCsv2(string path, World w, Sim sim, List<Ev> evs, double tSkip, double fps = 60)
        {
            var sb = new StringBuilder();
            sb.AppendLine("frame,t,x,y,z,qx,qy,qz,qw,vx,vy,vz,speed,yaw_deg,pitch_deg,roll_deg,rpm0,rpm1,rpm2,rpm3,cmd0,cmd1,cmd2,cmd3,stick_thr,thr_out,stick_roll,stick_pitch,stick_yaw,gyro_roll,gyro_pitch,gyro_yaw,volt,amp,cam_x,cam_y,cam_z,height_agl,event");
            double t0 = tSkip; int n = (int)((sim.Log.Count / 1000.0 - t0) * fps);
            var camOff = Check.CamOff;
            for (int f = 0; f < n; f++)
            {
                double ts = f / fps, t = t0 + ts; double kf = t * 1000.0; int k0 = Math.Min((int)kf, sim.Log.Count - 2); float a = (float)(kf - k0);
                var A = sim.Log[k0]; var B = sim.Log[k0 + 1];
                Func<float, float, float> L = (x, y) => x + (y - x) * a;
                var pos = Vector3.Lerp(A.Pos, B.Pos, a); var vel = Vector3.Lerp(A.Vel, B.Vel, a); var q = Quaternion.Slerp(A.Rot, B.Rot, a);
                var cam = pos + Vector3.Transform(camOff, q);
                var fwd = Vector3.Transform(Vector3.UnitZ, q); var up = Vector3.Transform(Vector3.UnitY, q); var rt = Vector3.Transform(Vector3.UnitX, q);
                float yaw = MathF.Atan2(fwd.X, fwd.Z) * 180f / MathF.PI, pitch = MathF.Asin(Math.Clamp(-fwd.Y, -1f, 1f)) * 180f / MathF.PI, roll = MathF.Atan2(rt.Y, up.Y) * 180f / MathF.PI;
                string ev = string.Join("|", evs.Where(e => ts >= e.T0 - 1e-9 && ts < e.T1).Select(e => e.Name));
                float h = pos.Y - (w.Ground.Height(pos.X, pos.Z) + World.GroundOffset);
                sb.Append(string.Join(",", new object[] {
                    f, ts.ToString("F4"), pos.X.ToString("F4"), pos.Y.ToString("F4"), pos.Z.ToString("F4"), q.X.ToString("F5"), q.Y.ToString("F5"), q.Z.ToString("F5"), q.W.ToString("F5"),
                    vel.X.ToString("F3"), vel.Y.ToString("F3"), vel.Z.ToString("F3"), vel.Length().ToString("F3"), yaw.ToString("F2"), pitch.ToString("F2"), roll.ToString("F2"),
                    L(A.M0, B.M0).ToString("F0"), L(A.M1, B.M1).ToString("F0"), L(A.M2, B.M2).ToString("F0"), L(A.M3, B.M3).ToString("F0"),
                    L(A.C0, B.C0).ToString("F3"), L(A.C1, B.C1).ToString("F3"), L(A.C2, B.C2).ToString("F3"), L(A.C3, B.C3).ToString("F3"),
                    L(A.ThrStick, B.ThrStick).ToString("F3"), L(A.ThrOut, B.ThrOut).ToString("F3"), L(A.Roll, B.Roll).ToString("F3"), L(A.Pitch, B.Pitch).ToString("F3"), L(A.Yaw, B.Yaw).ToString("F3"),
                    L(A.RateRoll, B.RateRoll).ToString("F1"), L(A.RatePitch, B.RatePitch).ToString("F1"), L(A.RateYaw, B.RateYaw).ToString("F1"),
                    L(A.Volt, B.Volt).ToString("F2"), L(A.Amp, B.Amp).ToString("F2"), cam.X.ToString("F4"), cam.Y.ToString("F4"), cam.Z.ToString("F4"), h.ToString("F3"), ev }));
                sb.Append('\n');
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, sb.ToString());
        }

        public static void WriteEvents(string path, List<Ev> evs)
        {
            var sb = new StringBuilder("name,t_start_s,t_end_s,frame_start_60hz,frame_end_60hz\n");
            foreach (var e in evs) sb.AppendLine($"{e.Name},{e.T0:F2},{e.T1:F2},{(int)Math.Round(e.T0 * 60)},{(int)Math.Round(e.T1 * 60)}");
            File.WriteAllText(path, sb.ToString());
        }
    }
}
