using System;
using System.Collections.Generic;
using System.Globalization;

namespace FPVSim.Core
{
    /// <summary>A plain 3-vector (the core has no Unity types): metres in the game's world, x east, y up, z north.</summary>
    public struct KVec
    {
        public float x, y, z;
        public KVec(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static KVec operator +(KVec a, KVec b) => new KVec(a.x + b.x, a.y + b.y, a.z + b.z);
        public static KVec operator -(KVec a, KVec b) => new KVec(a.x - b.x, a.y - b.y, a.z - b.z);
        public static KVec operator *(KVec a, float s) => new KVec(a.x * s, a.y * s, a.z * s);
        public float Length => MathF.Sqrt(x * x + y * y + z * z);
        public KVec Normalized { get { float l = Length; return l < 1e-9f ? new KVec(0, 0, 1) : new KVec(x / l, y / l, z / l); } }
        public static float Dot(KVec a, KVec b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static KVec Cross(KVec a, KVec b) => new KVec(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static KVec Lerp(KVec a, KVec b, float t) => a + (b - a) * t;
        public override string ToString() => $"({x:F2}, {y:F2}, {z:F2})";
    }

    /// <summary>Where the film camera stands at one moment: position, viewing direction (unit), roll in degrees
    /// (positive = right wing down, as seen from the camera), horizontal field of view in degrees, and the distance
    /// to what is in focus.</summary>
    public struct KinoPose
    {
        public KVec pos, fwd;
        public float roll, fov, focus;
        public KVec up;            // the camera's up direction when hasUp (a camera on a drone that rolls and loops); else the world's up rolled by `roll`
        public bool hasUp;
    }

    /// <summary>One way point of a camera path.</summary>
    public sealed class KinoKey
    {
        public float t;            // seconds from the start of the clip proper (the handles come before 0 and after the duration)
        public bool autoTime;      // the time was not given: the shot spreads these keys by distance
        public KVec pos;           // metres; y is height above the terrain when the shot is "agl"
        public KVec look;          // the point the camera looks at (ignored in fpv shots)
        public float fov = 80f;    // horizontal, degrees
        public float roll;         // degrees, adds to the automatic bank of fpv shots
    }

    /// <summary>
    /// A camera shot as data: way points with times, a smooth path through them (a Catmull-Rom spline with the
    /// tangents of non-uniform times), easing, hand-held shake, and a few switches for the renderer (Kino.cs).
    /// The same text format is parsed by <see cref="KinoText"/>; Runtime/Game/KinoShots.cs holds the shots as text.
    /// </summary>
    public sealed class KinoShot
    {
        public string id = "";
        public float duration = 4f;           // seconds of the clip without the handles
        public string scene = "koblenz";      // koblenz or wiese
        public string state = "fertig";       // fertig, gelaende, rohbau (S02 to S04: one path, three states of the city)
        public int night;                     // 0 day, 1 night (the N key of the game)
        public bool agl;                      // y of the keys is height above the terrain
        public float ease;                    // 0 constant speed .. 1 smooth start and stop over the whole span incl. handles
        public float shake;                   // hand-held shake, degrees of rotation (0 = tripod)
        public float shakePos;                // and metres of movement
        public int sub = 2;                   // sub-frames per frame (motion blur by averaging)
        public float shutter = 0.5f;          // 0.5 = a 180 degree shutter
        public bool fpv;                      // look along the flight direction, bank into turns
        public float tilt;                    // fpv: degrees the camera looks above the flight direction (the camera's uptilt)
        public float bank = 1f;               // fpv: how much of the physical bank angle the picture takes
        public float maxBank = 60f;           // fpv: the bank angle never goes beyond this (degrees)
        public float dof;                     // depth of field: f-number of the aperture, 0 = off
        public float handle = 0.5f;           // seconds before and after, set by the renderer
        public string note = "";
        public readonly List<KinoKey> keys = new List<KinoKey>();
        public readonly Dictionary<string, string[]> opts = new Dictionary<string, string[]>();
        /// <summary>Maps a point of the authored path to the world (adds the terrain for agl shots). Null = as given.</summary>
        public Func<KVec, KVec> toWorld;
        /// <summary>The flight of a drone (another shot's path, linked by <see cref="KinoText.Link"/> from `opt leader id`). The shots
        /// with `opt ride` (the camera sits on the drone, like <see cref="fpv"/>), `opt track` (own path, looks at the drone) and `opt chase` (the keys are offsets from the drone
        /// in its heading frame: x right, y up, z ahead) follow it; `opt tofs s` shifts the leader's time (a clip of a longer line).</summary>
        public KinoShot leader;
        public float tofs;
        /// <summary>A recorded flight (`opt csv`, set by the renderer) instead of keys: the flight model's rows, placed at csvOrigin
        /// (x y z, y = height above the terrain when the shot is "agl") and turned about the vertical by csvYaw degrees.</summary>
        public KinoCsv recorded;
        public KVec csvOrigin; public float csvYaw;

        float[] knotT;
        KVec[] posM, lookM;
        float[] fovM, rollM;

        public float Span => duration + 2f * handle;

        // ---- path ----

        /// <summary>Gives keys without a time theirs, by the length of the path (constant speed), and prepares the tangents.</summary>
        public void Prepare()
        {
            int n = keys.Count;
            if (n < 2) throw new InvalidOperationException("Kameraweg " + id + ": mindestens zwei Wegpunkte");
            bool anyAuto = false;
            for (int i = 0; i < n; i++) anyAuto |= keys[i].autoTime;
            if (anyAuto)
            {
                // the first key at 0 and the last at the duration unless given; in between by distance
                float total = 0f;
                var cum = new float[n];
                for (int i = 1; i < n; i++) { total += (keys[i].pos - keys[i - 1].pos).Length + 1e-4f; cum[i] = total; }
                var t0 = keys[0].autoTime ? 0f : keys[0].t;
                var t1 = keys[n - 1].autoTime ? duration : keys[n - 1].t;
                for (int i = 0; i < n; i++)
                    if (keys[i].autoTime) keys[i].t = t0 + (t1 - t0) * cum[i] / total;
            }
            for (int i = 1; i < n; i++)
                if (keys[i].t <= keys[i - 1].t) throw new InvalidOperationException($"Kameraweg {id}: Zeiten der Wegpunkte müssen steigen (Punkt {i + 1})");
            knotT = new float[n];
            posM = new KVec[n]; lookM = new KVec[n]; fovM = new float[n]; rollM = new float[n];
            for (int i = 0; i < n; i++) knotT[i] = keys[i].t;
            for (int i = 0; i < n; i++)
            {
                int a = Math.Max(i - 1, 0), b = Math.Min(i + 1, n - 1);
                float dt = knotT[b] - knotT[a];
                posM[i] = (keys[b].pos - keys[a].pos) * (1f / dt);
                lookM[i] = (keys[b].look - keys[a].look) * (1f / dt);
                fovM[i] = (keys[b].fov - keys[a].fov) / dt;
                rollM[i] = (keys[b].roll - keys[a].roll) / dt;
            }
        }

        static float H00(float s) => (1f + 2f * s) * (1f - s) * (1f - s);
        static float H10(float s) => s * (1f - s) * (1f - s);
        static float H01(float s) => s * s * (3f - 2f * s);
        static float H11(float s) => s * s * (s - 1f);

        int Segment(float t)
        {
            int n = keys.Count;
            int i = 0;
            while (i < n - 2 && t > knotT[i + 1]) i++;
            return i;
        }

        /// <summary>The authored path at time t (seconds, the clip proper runs from 0 to the duration). Before the first and
        /// after the last key the path goes on in a straight line with the speed it had there (for the handles).</summary>
        public void PathAt(float t, out KVec pos, out KVec look, out float fov, out float roll)
        {
            if (knotT == null) Prepare();
            int n = keys.Count;
            if (t <= knotT[0])
            {
                float d = t - knotT[0];
                pos = keys[0].pos + posM[0] * d; look = keys[0].look + lookM[0] * d;
                fov = keys[0].fov + fovM[0] * d; roll = keys[0].roll + rollM[0] * d;
                return;
            }
            if (t >= knotT[n - 1])
            {
                float d = t - knotT[n - 1];
                pos = keys[n - 1].pos + posM[n - 1] * d; look = keys[n - 1].look + lookM[n - 1] * d;
                fov = keys[n - 1].fov + fovM[n - 1] * d; roll = keys[n - 1].roll + rollM[n - 1] * d;
                return;
            }
            int i = Segment(t);
            float h = knotT[i + 1] - knotT[i];
            float s = (t - knotT[i]) / h;
            float a = H00(s), b = H10(s) * h, c = H01(s), e = H11(s) * h;
            pos = keys[i].pos * a + posM[i] * b + keys[i + 1].pos * c + posM[i + 1] * e;
            look = keys[i].look * a + lookM[i] * b + keys[i + 1].look * c + lookM[i + 1] * e;
            fov = keys[i].fov * a + fovM[i] * b + keys[i + 1].fov * c + fovM[i + 1] * e;
            roll = keys[i].roll * a + rollM[i] * b + keys[i + 1].roll * c + rollM[i + 1] * e;
        }

        /// <summary>The easing: time t of the clip as the path's time. Maps the span (handles included) onto itself.</summary>
        public float Warp(float t)
        {
            if (ease <= 0f) return t;
            float span = Span;
            float u = Math.Clamp((t + handle) / span, 0f, 1f);
            float smoother = u * u * u * (u * (u * 6f - 15f) + 10f);
            float w = u + (smoother - u) * Math.Min(ease, 1f);
            return -handle + w * span;
        }

        KVec World(KVec p) => toWorld != null ? toWorld(p) : p;

        /// <summary>The flight along this path at (path) time tw: world position, unit direction of flight, bank in degrees
        /// (positive = right wing down: the horizontal turn rate gives the lateral acceleration) plus the keys' own roll.</summary>
        public void Flight(float tw, out KVec pos, out KVec fwd, out float roll)
        {
            if (recorded != null)
            {
                Body(tw, out pos, out fwd, out var up, out _, null);
                var right = KVec.Cross(new KVec(0, 1, 0), fwd).Normalized;
                roll = MathF.Atan2(-KVec.Dot(up, right), KVec.Dot(up, KVec.Cross(fwd, right))) * 180f / MathF.PI;
                return;
            }
            PathAt(tw, out var p, out _, out _, out float r);
            pos = World(p);
            const float dt = 0.12f;
            PathAt(tw - dt, out var pa, out _, out _, out _);
            PathAt(tw + dt, out var pb, out _, out _, out _);
            var wa = World(pa); var wb = World(pb);
            var vel = (wb - wa) * (1f / (2f * dt));
            fwd = vel.Normalized;
            // bank: the turn rate of the flight direction (the horizontal part) gives the lateral acceleration
            PathAt(tw - 2f * dt, out var pc, out _, out _, out _);
            PathAt(tw + 2f * dt, out var pd, out _, out _, out _);
            var v1 = (wa - World(pc)) * (1f / dt);
            var v2 = (World(pd) - wb) * (1f / dt);
            float a1 = MathF.Atan2(v1.x, v1.z), a2 = MathF.Atan2(v2.x, v2.z);
            float da = a2 - a1;
            while (da > MathF.PI) da -= 2f * MathF.PI;
            while (da < -MathF.PI) da += 2f * MathF.PI;
            float yawRate = da / (2f * dt);
            float speed = MathF.Sqrt(vel.x * vel.x + vel.z * vel.z);
            float bankDeg = MathF.Atan(speed * yawRate / 9.81f) * 180f / MathF.PI * bank;
            roll = r + Math.Clamp(bankDeg, -maxBank, maxBank);
        }

        /// <summary>The drone's body at (path) time tw: position, its forward and up axes, velocity, and the motors' speeds (rpmOut, 4 values,
        /// only for a recorded flight). For a flight on keys the forward axis is the flight direction and up is leaned by the bank.</summary>
        public void Body(float tw, out KVec pos, out KVec fwd, out KVec up, out KVec vel, float[] rpmOut)
        {
            if (recorded != null)
            {
                recorded.At(tw, out var p, out var q, out var v, rpmOut);
                var f = KinoCsv.Rotate(q, new KVec(0, 0, 1)); var u = KinoCsv.Rotate(q, new KVec(0, 1, 0));
                pos = World(csvOrigin + Yaw(p, csvYaw));
                fwd = Yaw(f, csvYaw); up = Yaw(u, csvYaw); vel = Yaw(v, csvYaw);
                return;
            }
            Flight(tw, out pos, out fwd, out float roll);
            var right0 = KVec.Cross(new KVec(0, 1, 0), fwd).Normalized;
            var up0 = KVec.Cross(fwd, right0).Normalized;
            float rr = roll * MathF.PI / 180f;
            up = (up0 * MathF.Cos(rr) - right0 * MathF.Sin(rr)).Normalized;
            vel = fwd;
        }

        /// <summary>The heading (horizontal unit vector) of a drone's flight, averaged over the last `back` seconds before tw.</summary>
        public KVec Heading(float tw, float back)
        {
            var sum = new KVec(0, 0, 0);
            for (int i = 0; i <= 4; i++)
            {
                Flight(tw - back * i / 4f, out _, out var f, out _);
                sum = sum + new KVec(f.x, 0f, f.z);
            }
            var h = sum.Normalized;
            if (h.x == 0f && h.z == 0f) h = new KVec(0, 0, 1);
            return new KVec(h.x, 0f, h.z).Normalized;
        }

        /// <summary>The camera at time t of the clip (before 0 and after the duration: the handles).</summary>
        public KinoPose Sample(float t)
        {
            float tw = Warp(t);
            PathAt(tw, out var p, out var look, out float fov, out float roll);
            var pose = new KinoPose { pos = World(p), fov = fov, roll = roll };
            var look3 = World(look);
            if (leader != null && opts.ContainsKey("chase"))
            {
                // keys = offsets from the drone in its heading frame (x right, y up, z ahead); the heading is smoothed so the camera does not jerk
                float tl = tw + tofs;
                float smooth = opts["chase"].Length > 0 ? ParseF(opts["chase"][0]) : 0.7f;
                leader.Flight(tl, out var lp, out _, out _);
                var hd = leader.Heading(tl, smooth);
                var right = new KVec(hd.z, 0f, -hd.x);
                var up = new KVec(0f, 1f, 0f);
                pose.pos = lp + right * p.x + up * p.y + hd * p.z;
                look3 = lp + right * look.x + up * look.y + hd * look.z;
                var d2 = look3 - pose.pos;
                pose.focus = d2.Length;
                pose.fwd = d2.Normalized;
            }
            else if (leader != null && opts.ContainsKey("track"))
            {
                // the camera has its own path (world positions, "agl" as in any shot) and looks at the drone; the keys' look is an offset from the drone
                leader.Flight(tw + tofs, out var lp, out _, out _);
                // opt tracklag tau: the aim follows the drone with a delay (a gimbal: the drone drifts in the picture in the direction it flies instead of being nailed to the centre)
                if (opts.TryGetValue("tracklag", out var tlg) && tlg.Length > 0 && ParseF(tlg[0]) > 1e-3f) lp = LaggedDrone(tw + tofs, ParseF(tlg[0]));
                look3 = lp + look;
                var d2 = look3 - pose.pos;
                pose.focus = d2.Length;
                pose.fwd = d2.Normalized;
                // opt trackframe dx dy: where the aimed point sits in the picture, -0.5..0.5 of the width / height (rule of thirds: +-0.167); positive = right / up
                if (opts.TryGetValue("trackframe", out var tfr) && tfr.Length >= 2)
                {
                    float hf = fov * MathF.PI / 360f;
                    float dxa = MathF.Atan(2f * ParseF(tfr[0]) * MathF.Tan(hf)) * 180f / MathF.PI;
                    float dya = MathF.Atan(2f * ParseF(tfr[1]) * MathF.Tan(hf) * 9f / 16f) * 180f / MathF.PI;
                    pose.fwd = Pitch(Yaw(pose.fwd, -dxa), -dya);
                }
            }
            else if (leader != null && opts.ContainsKey("ride"))
            {
                // the camera on the drone: its position and attitude (it rolls and loops with the body), tilted up by `tilt` degrees about the body's side axis
                leader.Body(tw + tofs, out var lp, out var bf, out var bu, out _, null);
                float ta = tilt * MathF.PI / 180f;
                pose.pos = lp;
                pose.fwd = (bf * MathF.Cos(ta) + bu * MathF.Sin(ta)).Normalized;
                pose.up = (bu * MathF.Cos(ta) - bf * MathF.Sin(ta)).Normalized;
                pose.hasUp = true;
                pose.focus = 30f;
            }
            else if (fpv)
            {
                Flight(tw, out _, out var fwd, out float fr);
                pose.roll = fr;
                pose.fwd = Pitch(fwd, tilt);
                pose.focus = 30f;
            }
            else
            {
                var d = look3 - pose.pos;
                pose.focus = d.Length;
                pose.fwd = d.Normalized;
            }
            if (shake > 0f || shakePos > 0f) ApplyShake(ref pose, t);
            return pose;
        }

        static float ParseF(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        /// <summary>The drone's position as seen through a first-order delay of time constant tau (exponentially weighted mean of the
        /// positions of the last 3 tau): a function of time only, so a frame can be rendered without knowing the ones before.</summary>
        public KVec LaggedDrone(float tl, float tau)
        {
            const int n = 16;
            float h = 3f * tau / n;
            var sum = new KVec(0, 0, 0); float wsum = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = MathF.Exp(-i * h / tau);
                leader.Flight(tl - i * h, out var p, out _, out _);
                sum = sum + p * w; wsum += w;
            }
            return sum * (1f / wsum);
        }

        // ---- hand-held shake: a few sines per axis with fixed, unrelated frequencies, seeded by the shot's id (or `opt seed`) ----

        float Noise(int axis, float t)
        {
            uint h = 2166136261u;
            // `opt seed name`: shots that must match (day / night of one path) share the shake of that name
            foreach (char c in (opts.TryGetValue("seed", out var sd) && sd.Length > 0 ? sd[0] : id)) { h ^= c; h *= 16777619u; }
            float ph = (h % 1000) * 0.0062832f + axis * 2.1f;
            float f = 0.35f + (axis % 3) * 0.11f;
            return 0.55f * MathF.Sin(6.2832f * (0.9f * f) * t + ph) + 0.30f * MathF.Sin(6.2832f * (2.3f * f) * t + ph * 1.7f)
                 + 0.15f * MathF.Sin(6.2832f * (5.9f * f) * t + ph * 0.6f);
        }

        void ApplyShake(ref KinoPose pose, float t)
        {
            if (shake > 0f)
            {
                pose.fwd = Yaw(pose.fwd, shake * Noise(0, t));
                pose.fwd = Pitch(pose.fwd, shake * Noise(1, t));
                pose.roll += shake * 0.7f * Noise(2, t);
            }
            if (shakePos > 0f)
                pose.pos = pose.pos + new KVec(Noise(3, t), Noise(4, t), Noise(5, t)) * shakePos;
        }

        /// <summary>Turns a direction about the vertical by deg degrees (positive = to the right).</summary>
        public static KVec Yaw(KVec v, float deg)
        {
            float r = deg * MathF.PI / 180f, c = MathF.Cos(r), s = MathF.Sin(r);
            return new KVec(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
        }

        /// <summary>Tilts a direction up (positive) or down by deg degrees, about the horizontal axis across it.</summary>
        public static KVec Pitch(KVec v, float deg)
        {
            float horiz = MathF.Sqrt(v.x * v.x + v.z * v.z);
            float el = MathF.Atan2(v.y, horiz) + deg * MathF.PI / 180f;
            el = Math.Clamp(el, -1.5533f, 1.5533f);
            float c = MathF.Cos(el);
            float dx = horiz < 1e-6f ? 0f : v.x / horiz, dz = horiz < 1e-6f ? 1f : v.z / horiz;
            return new KVec(dx * c, MathF.Sin(el), dz * c);
        }
    }

    /// <summary>
    /// The text format of camera shots (one block per shot, '#' starts a comment):
    /// <code>
    /// shot S05_denkmal_tag
    /// dur 3.5 ; scene koblenz ; state fertig ; night 0 ; agl 1 ; ease 0.2 ; shake 0.15 0.01 ; sub 2 ; fpv 0 ; tilt 25
    /// key 0.0   -44 12 -31   look -55 30 -56   fov 90  roll 0
    /// key auto  ...                       (no time: spread over the path by distance)
    /// opt drone meteor75pro 6 9 200       (anything else, read by Kino.cs)
    /// end
    /// </code>
    /// Several statements can share a line, separated by ';'. A key's look, fov and roll stay as in the key before when left out.
    /// </summary>
    public static class KinoText
    {
        static float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        public static List<KinoShot> Parse(string text)
        {
            var shots = new List<KinoShot>();
            KinoShot cur = null;
            int lineNo = 0;
            foreach (string raw in text.Split('\n'))
            {
                lineNo++;
                string line = raw;
                int hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash);
                foreach (string stmt in line.Split(';'))
                {
                    var w = stmt.Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length == 0) continue;
                    try { Statement(shots, ref cur, w); }
                    catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException || e is InvalidOperationException)
                    { throw new FormatException($"Zeile {lineNo} ('{stmt.Trim()}'): {e.Message}"); }
                }
            }
            if (cur != null) throw new FormatException("Block '" + cur.id + "' ohne 'end'");
            return shots;
        }

        /// <summary>Connects the shots that fly after a drone: `opt leader id` (the flight, another shot of the list) and `opt tofs s`.</summary>
        public static void Link(List<KinoShot> shots)
        {
            foreach (var s in shots)
            {
                if (s.opts.TryGetValue("tofs", out var to) && to.Length > 0) s.tofs = F(to[0]);
                if (!s.opts.TryGetValue("leader", out var ld) || ld.Length == 0) continue;
                s.leader = shots.Find(x => x.id == ld[0]);
                if (s.leader == null) throw new InvalidOperationException($"Kameraweg {s.id}: Flug '{ld[0]}' nicht gefunden");
            }
        }

        static void Statement(List<KinoShot> shots, ref KinoShot cur, string[] w)
        {
            string cmd = w[0].ToLowerInvariant();
            if (cmd == "shot")
            {
                if (cur != null) throw new InvalidOperationException("'shot' vor dem 'end' des vorigen");
                cur = new KinoShot { id = w[1] };
                return;
            }
            if (cur == null) throw new InvalidOperationException("Anweisung '" + cmd + "' ausserhalb eines Blocks");
            switch (cmd)
            {
                case "end": cur.Prepare(); shots.Add(cur); cur = null; break;
                case "dur": cur.duration = F(w[1]); break;
                case "scene": cur.scene = w[1].ToLowerInvariant(); break;
                case "state": cur.state = w[1].ToLowerInvariant(); break;
                case "night": cur.night = (int)F(w[1]); break;
                case "agl": cur.agl = F(w[1]) > 0.5f; break;
                case "ease": cur.ease = F(w[1]); break;
                case "shake": cur.shake = F(w[1]); if (w.Length > 2) cur.shakePos = F(w[2]); break;
                case "sub": cur.sub = Math.Max(1, (int)F(w[1])); break;
                case "shutter": cur.shutter = F(w[1]); break;
                case "fpv": cur.fpv = F(w[1]) > 0.5f; break;
                case "tilt": cur.tilt = F(w[1]); break;
                case "bank": cur.bank = F(w[1]); break;
                case "maxbank": cur.maxBank = F(w[1]); break;
                case "dof": cur.dof = F(w[1]); break;
                case "note": cur.note = string.Join(" ", w, 1, w.Length - 1); break;
                case "opt":
                {
                    var rest = new string[w.Length - 2];
                    Array.Copy(w, 2, rest, 0, rest.Length);
                    cur.opts[w[1].ToLowerInvariant()] = rest;
                    break;
                }
                case "key": cur.keys.Add(ParseKey(cur, w)); break;
                default: throw new InvalidOperationException("unbekannte Anweisung '" + cmd + "'");
            }
        }

        static KinoKey ParseKey(KinoShot shot, string[] w)
        {
            var prev = shot.keys.Count > 0 ? shot.keys[shot.keys.Count - 1] : null;
            var k = new KinoKey();
            if (w[1] == "auto" || w[1] == "-") k.autoTime = true; else k.t = F(w[1]);
            k.pos = new KVec(F(w[2]), F(w[3]), F(w[4]));
            if (prev != null) { k.look = prev.look; k.fov = prev.fov; k.roll = prev.roll; }
            else { k.look = new KVec(k.pos.x, k.pos.y, k.pos.z + 10f); k.fov = 80f; }
            for (int i = 5; i < w.Length; i++)
            {
                switch (w[i].ToLowerInvariant())
                {
                    case "look": k.look = new KVec(F(w[i + 1]), F(w[i + 2]), F(w[i + 3])); i += 3; break;
                    case "fov": k.fov = F(w[i + 1]); i += 1; break;
                    case "roll": k.roll = F(w[i + 1]); i += 1; break;
                    default: throw new InvalidOperationException("unbekanntes Feld '" + w[i] + "' im Wegpunkt");
                }
            }
            return k;
        }
    }
}
