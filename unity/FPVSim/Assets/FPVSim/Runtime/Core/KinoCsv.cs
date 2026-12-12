using System;
using System.Collections.Generic;
using System.Globalization;

namespace FPVSim.Core
{
    /// <summary>
    /// A recorded flight (tools/film/whoop_line/*.csv from the flight model): one row per frame with the position, the body's
    /// quaternion (x y z w), the velocity and the motors' speeds. Columns are found by their header names (case does not matter):
    /// time: t, time, time_s | frame, frame_index (divided by the fps) | position: x y z, px py pz, pos_x pos_y pos_z |
    /// rotation: qx qy qz qw, quat_x ... | velocity: vx vy vz | motors: rpm1..rpm4, m1..m4, omega1..omega4, w1..w4, motor_rpm_0..3.
    /// Between the rows the position goes along a Catmull-Rom spline, the rotation is an interpolated, normalised quaternion.
    /// The body's axes are those of Unity: forward = z, up = y, right = x (the drone model's frame).
    /// </summary>
    public sealed class KinoCsv
    {
        public float[] t;
        public KVec[] pos, vel;
        public float[][] q;       // x y z w
        public float[][] rpm;     // per row 4 values (as in the file; see RpmIsRad)
        public bool hasVel, hasRpm;
        public bool rpmIsRad;     // the file gives rad/s instead of rpm
        public int Count => t.Length;
        public float Duration => t.Length > 0 ? t[t.Length - 1] - t[0] : 0f;

        static float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        public static KinoCsv Parse(string text, float fps = 30f)
        {
            var lines = new List<string>();
            foreach (var l in text.Split('\n')) { var s = l.Trim(); if (s.Length > 0 && !s.StartsWith("#")) lines.Add(s); }
            if (lines.Count < 3) throw new FormatException("CSV: zu wenige Zeilen");
            char sep = lines[0].Contains(";") ? ';' : ',';
            var head = lines[0].Split(sep);
            for (int i = 0; i < head.Length; i++) head[i] = head[i].Trim().ToLowerInvariant();
            int Col(params string[] names) { foreach (var n in names) { int i = Array.IndexOf(head, n); if (i >= 0) return i; } return -1; }
            int ct = Col("t", "time", "time_s", "zeit"), cf = Col("frame", "frame_index", "frame_nr", "f");
            int cx = Col("x", "px", "pos_x", "posx", "position_x"), cy = Col("y", "py", "pos_y", "posy", "position_y"), cz = Col("z", "pz", "pos_z", "posz", "position_z");
            int qx = Col("qx", "quat_x", "q_x", "rot_x"), qy = Col("qy", "quat_y", "q_y", "rot_y"), qz = Col("qz", "quat_z", "q_z", "rot_z"), qw = Col("qw", "quat_w", "q_w", "rot_w");
            int vx = Col("vx", "vel_x", "velocity_x"), vy = Col("vy", "vel_y", "velocity_y"), vz = Col("vz", "vel_z", "velocity_z");
            var mc = new int[4]; bool rad = false;
            // motors numbered from 0 (rpm0..rpm3) or from 1 (rpm1..rpm4): with a 0-based file "rpm1" is the SECOND motor
            bool zero = Array.IndexOf(head, "rpm0") >= 0 || Array.IndexOf(head, "m0") >= 0 || Array.IndexOf(head, "omega0") >= 0 || Array.IndexOf(head, "motor_rpm_0") >= 0 || Array.IndexOf(head, "w0") >= 0;
            for (int m = 0; m < 4; m++)
            {
                if (zero)
                {
                    mc[m] = Col($"rpm{m}", $"m{m}", $"motor_rpm_{m}");
                    if (mc[m] < 0) { mc[m] = Col($"omega{m}", $"w{m}"); if (mc[m] >= 0) rad = true; }
                    continue;
                }
                mc[m] = Col($"rpm{m + 1}", $"m{m + 1}", $"motor{m + 1}", $"rpm_{m + 1}", $"motor_rpm_{m}", $"rpm{m}", $"motor{m}_rpm", $"motor_{m}_rpm");
                if (mc[m] < 0) { mc[m] = Col($"omega{m + 1}", $"w{m + 1}", $"omega_{m + 1}", $"omega{m}", $"w{m}", $"motor_omega_{m}"); if (mc[m] >= 0) rad = true; }
            }
            if (cx < 0 || cy < 0 || cz < 0 || qx < 0 || qy < 0 || qz < 0 || qw < 0)
                throw new FormatException("CSV: Spalten x y z und qx qy qz qw fehlen (Kopf: " + lines[0] + ")");
            if (ct < 0 && cf < 0) throw new FormatException("CSV: weder Zeit- noch Bildspalte");
            int n = lines.Count - 1;
            var r = new KinoCsv { t = new float[n], pos = new KVec[n], vel = new KVec[n], q = new float[n][], rpm = new float[n][], rpmIsRad = rad };
            r.hasVel = vx >= 0 && vy >= 0 && vz >= 0;
            r.hasRpm = mc[0] >= 0 && mc[1] >= 0 && mc[2] >= 0 && mc[3] >= 0;
            for (int i = 0; i < n; i++)
            {
                var w = lines[i + 1].Split(sep);
                r.t[i] = ct >= 0 ? F(w[ct]) : F(w[cf]) / fps;
                r.pos[i] = new KVec(F(w[cx]), F(w[cy]), F(w[cz]));
                var qq = new[] { F(w[qx]), F(w[qy]), F(w[qz]), F(w[qw]) };
                float l = (float)Math.Sqrt(qq[0] * qq[0] + qq[1] * qq[1] + qq[2] * qq[2] + qq[3] * qq[3]);
                if (l < 1e-6f) throw new FormatException("CSV: Quaternion 0 in Zeile " + (i + 2));
                for (int k = 0; k < 4; k++) qq[k] /= l;
                if (i > 0) { var p = r.q[i - 1]; if (p[0] * qq[0] + p[1] * qq[1] + p[2] * qq[2] + p[3] * qq[3] < 0f) for (int k = 0; k < 4; k++) qq[k] = -qq[k]; }   // the short way round
                r.q[i] = qq;
                if (r.hasVel) r.vel[i] = new KVec(F(w[vx]), F(w[vy]), F(w[vz]));
                if (r.hasRpm) r.rpm[i] = new[] { F(w[mc[0]]), F(w[mc[1]]), F(w[mc[2]]), F(w[mc[3]]) };
                if (i > 0 && r.t[i] <= r.t[i - 1]) throw new FormatException("CSV: Zeit steigt nicht in Zeile " + (i + 2));
            }
            if (!r.hasVel)
                for (int i = 0; i < n; i++)
                {
                    int a = Math.Max(i - 1, 0), b = Math.Min(i + 1, n - 1);
                    r.vel[i] = (r.pos[b] - r.pos[a]) * (1f / (r.t[b] - r.t[a]));
                }
            return r;
        }

        int Index(float time, out float u)
        {
            float tt = time + t[0];       // the clip's time 0 is the first row
            if (tt <= t[0]) { u = 0f; return 0; }
            if (tt >= t[t.Length - 1]) { u = 1f; return t.Length - 2; }
            int lo = 0, hi = t.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (t[mid] <= tt) lo = mid; else hi = mid; }
            u = (tt - t[lo]) / (t[lo + 1] - t[lo]);
            return lo;
        }

        /// <summary>The state at flight time `time` (seconds from the first row). Before and after the recording the flight goes on
        /// in a straight line with the speed it had (for the handles).</summary>
        public void At(float time, out KVec p, out float[] qOut, out KVec v, float[] rpmOut)
        {
            int n = t.Length;
            float tt = time + t[0];
            if (tt < t[0] || tt > t[n - 1])
            {
                int e = tt < t[0] ? 0 : n - 1;
                float d = tt - t[e];
                p = pos[e] + vel[e] * d; v = vel[e]; qOut = q[e];
                if (hasRpm && rpmOut != null) Array.Copy(rpm[e], rpmOut, 4);
                return;
            }
            int i = Index(time, out float u);
            // Hermite with the velocities (given or from the neighbours): C1 through every row
            float h = t[i + 1] - t[i];
            float u2 = u * u, u3 = u2 * u;
            float h00 = 2 * u3 - 3 * u2 + 1, h10 = u3 - 2 * u2 + u, h01 = -2 * u3 + 3 * u2, h11 = u3 - u2;
            p = pos[i] * h00 + vel[i] * (h10 * h) + pos[i + 1] * h01 + vel[i + 1] * (h11 * h);
            v = KVec.Lerp(vel[i], vel[i + 1], u);
            var a = q[i]; var b = q[i + 1];
            qOut = new float[4];
            for (int k = 0; k < 4; k++) qOut[k] = a[k] + (b[k] - a[k]) * u;
            float l = (float)Math.Sqrt(qOut[0] * qOut[0] + qOut[1] * qOut[1] + qOut[2] * qOut[2] + qOut[3] * qOut[3]);
            for (int k = 0; k < 4; k++) qOut[k] /= l;
            if (hasRpm && rpmOut != null) for (int k = 0; k < 4; k++) rpmOut[k] = rpm[i][k] + (rpm[i + 1][k] - rpm[i][k]) * u;
        }

        /// <summary>Rotates a vector by a quaternion (x y z w).</summary>
        public static KVec Rotate(float[] q, KVec v)
        {
            float x = q[0], y = q[1], z = q[2], w = q[3];
            // v' = v + 2w (u x v) + 2 u x (u x v),  u = (x, y, z)
            float tx = 2f * (y * v.z - z * v.y), ty = 2f * (z * v.x - x * v.z), tz = 2f * (x * v.y - y * v.x);
            return new KVec(v.x + w * tx + (y * tz - z * ty), v.y + w * ty + (z * tx - x * tz), v.z + w * tz + (x * ty - y * tx));
        }
    }
}
