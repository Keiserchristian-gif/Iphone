using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// The camera planner of the film mode: for the window of a trick (a shot with `opt leader`, `opt tofs` = the flight time the window starts,
    /// `dur` = its length, and `opt plan fixed,gimbal,ground`) it searches camera positions, tests every one against the real colliders of the
    /// game and ranks them. The tests, in the order they are made (a candidate that fails one is dropped and counted under its reason):
    ///   - the camera has free space (a sphere of `planclear` = 0.8 m touches no collider) and does not sit inside a crown;
    ///   - the camera stays `plantrack` = 1.2 m away from the drone's path;
    ///   - one field of view for the whole window gives the whoop 150 to 300 px (`planpx`): the far end of the window gets 175 px if the
    ///     near end then stays below 300, else 150 px with a margin; a window that needs more than 2 : 1 in distance cannot be done with one lens;
    ///   - the line of sight to the whoop is free (no collider, less than 1.2 m of it inside crowns) in all but `planocc` = 10 % of the window;
    ///   - the whoop stays inside the picture (aim with delay and frame offset exactly as the renderer's Sample does it).
    /// The survivors get a score (occlusion, size, clearance, distance, composition: the whoop near a third of the frame, the camera not looking
    /// steeply up or down, the depth behind the whoop, the field of view) and the best ones are drawn as test pictures by Kino.cs, which adds the
    /// background (green share) and the visible whoop pixels to the score.
    ///
    /// Camera types: fixed = a tripod with a gimbal head (aim follows the whoop with a delay, whoop near a third of the frame); gimbal = a follower
    /// 1.8 to 3 m from the whoop (behind, at the side, in front) that is smoothed like a camera on an arm and kept out of trunks and crowns,
    /// baked into way points; ground = a camera 0.25 m above the ground that looks up at the whoop flying past.
    /// </summary>
    public sealed class KinoPlan
    {
        public sealed class Cand
        {
            public string id, kind, reject = "", note = "";
            public KinoShot shot;
            public Vector3 pos;                       // fixed / ground: the place; gimbal: the place at the middle of the window
            public bool zoom;
            public float fov, tracklag, frameX, frameY;
            public float dmin, dmax, pxMin, pxMax, pxMean, occl, clear, trackMin, backDist, pitchMean, elevMean, thirds, maxOff;
            public float green = -1f, visTest = -1f;
            public float score;
            public string Line() =>
                $"{id} {kind} Wertung {score:F1}: Whoop {pxMin:F0}-{pxMax:F0} px (mittel {pxMean:F0}), fov {fov:F1}{(zoom ? " (Zoom)" : "")}, Abstand {dmin:F1}-{dmax:F1} m, verdeckt {100f * occl:F0} %, freier Raum {clear:F1} m, "
                + $"zur Bahn {trackMin:F1} m, Nick {pitchMean:F0} Grad, Drittel-Abweichung {thirds:F2}, Gruen {(green < 0 ? "-" : (100f * green).ToString("F0"))} %, Whoop im Testbild {(visTest < 0 ? "-" : (100f * visTest).ToString("F0"))} %";
        }

        readonly KinoCheck chk;
        readonly Func<float, float, float> ground;
        readonly int W;
        float leafMin = 0.6f, chordLimit = 1.2f;   // `planleaf`: how far outside the crowns' ellipsoids the camera must be (negative = may sit at their edge); `planchord`: metres of crown that block the view
        const float WhoopM = 0.085f;            // the whoop's width in the picture (about 8.5 cm, 6 to 12 cm by attitude)

        public KinoPlan(KinoCheck chk, Func<float, float, float> ground, int width) { this.chk = chk; this.ground = ground; W = width; }

        static float Opt(KinoShot s, string key, int i, float def) =>
            s.opts.TryGetValue(key, out var v) && v.Length > i ? float.Parse(v[i], NumberStyles.Float, CultureInfo.InvariantCulture) : def;

        Vector3 FlightPos(KinoShot job, float t)
        {
            job.leader.Flight(job.tofs + t, out var p, out _, out _);
            return new Vector3(p.x, p.y, p.z);
        }

        static Vector3 V(KVec k) => new Vector3(k.x, k.y, k.z);
        static KVec K(Vector3 v) => new KVec(v.x, v.y, v.z);

        public List<Cand> Run(KinoShot job, float handle, Dictionary<string, int> rejects)
        {
            var res = new List<Cand>();
            string kinds = job.opts.TryGetValue("plan", out var pv) && pv.Length > 0 ? pv[0] : "fixed,gimbal,ground";
            float pxMin = Opt(job, "planpx", 0, 150f), pxMax = Opt(job, "planpx", 1, 300f);
            leafMin = Opt(job, "planleaf", 0, 0.6f); chordLimit = Opt(job, "planchord", 0, 1.2f);
            float clearR = Opt(job, "planclear", 0, 0.8f), trackMin = Opt(job, "plantrack", 0, 1.2f), occMax = Opt(job, "planocc", 0, 0.10f);
            // the window's drone positions (30 Hz)
            int n = Mathf.CeilToInt(job.duration * 30f) + 1;
            var drone = new Vector3[n]; var tt = new float[n];
            var c = Vector3.zero;
            for (int i = 0; i < n; i++) { tt[i] = Mathf.Min(job.duration, i / 30f); drone[i] = FlightPos(job, tt[i]); c += drone[i]; }
            c /= n;
            var lo = drone[0]; var hi = drone[0];
            foreach (var d in drone) { lo = Vector3.Min(lo, d); hi = Vector3.Max(hi, d); }
            var crowns = chk.CrownsNear(c, 80f + (hi - lo).magnitude);
            var vel = (drone[n - 1] - drone[0]) / Mathf.Max(0.1f, job.duration);
            Debug.Log($"KINO-PLAN {job.id}: Fenster {job.tofs:F2} bis {job.tofs + job.duration:F2} s, Mitte {c}, Ausdehnung {(hi - lo)}, {crowns.Count} Kronen");

            void Drop(string why) { rejects[why] = rejects.TryGetValue(why, out int k) ? k + 1 : 1; }

            // ---- fixed: a ring of positions around the window's middle
            if (kinds.Contains("fixed"))
            {
                int idx = 0;
                for (float r = 2.0f; r <= 14.01f; r += 0.75f)
                    for (int az = 0; az < 360; az += 15)
                        foreach (float h in new[] { 0.5f, 1.0f, 1.6f, 2.4f, 3.5f, 5.0f })
                        {
                            float a = az * Mathf.Deg2Rad;
                            float cx = c.x + r * Mathf.Sin(a), cz = c.z + r * Mathf.Cos(a);
                            var pos = new Vector3(cx, ground(cx, cz) + h, cz);
                            // the aim follows the whoop with a delay (0.12 s, 0.05 s) and, when a tight lens would lose it, not at all
                            Cand cd = null; bool lost = false;
                            foreach (float lag in new[] { 0.12f, 0.05f, 0f })
                            {
                                cd = Evaluate(job, "fixed", "f" + idx, new[] { pos }, null, drone, tt, crowns, pxMin, pxMax, clearR, trackMin, occMax, vel, lag, lag == 0f ? Drop : (Action<string>)(w => { if (w.Contains("Bildausschnitt")) lost = true; else Drop(w); }), handle);
                                if (cd != null || !lost) break;
                                lost = false;
                            }
                            idx++;
                            if (cd != null) res.Add(cd);
                        }
            }
            // ---- ground: a grid on the ground around the path, 0.25 m above it
            if (kinds.Contains("ground"))
            {
                int idx = 0;
                for (float x = lo.x - 5f; x <= hi.x + 5f; x += 0.8f)
                    for (float z = lo.z - 5f; z <= hi.z + 5f; z += 0.8f)
                    {
                        var pos = new Vector3(x, ground(x, z) + 0.25f, z);
                        // the aim follows the whoop with a delay (0.12 s, 0.05 s) and, when a tight lens would lose it, not at all
                            Cand cd = null; bool lost = false;
                            foreach (float lag in new[] { 0.12f, 0.05f, 0f })
                            {
                                cd = Evaluate(job, "ground", "g" + idx, new[] { pos }, null, drone, tt, crowns, pxMin, pxMax, clearR, trackMin, occMax, vel, lag, lag == 0f ? Drop : (Action<string>)(w => { if (w.Contains("Bildausschnitt")) lost = true; else Drop(w); }), handle);
                                if (cd != null || !lost) break;
                                lost = false;
                            }
                            idx++;
                        if (cd != null) res.Add(cd);
                    }
            }
            // ---- gimbal: a follower in the heading frame of the whoop
            if (kinds.Contains("gimbal"))
            {
                int idx = 0;
                foreach (float dist in new[] { 1.8f, 2.3f, 3.0f })
                    foreach (float th in new[] { 0f, 45f, -45f, 90f, -90f, 180f })
                        foreach (float hh in new[] { 0.3f, 0.8f, 1.4f })
                        {
                            var path = SimulateFollower(job, dist, th, hh, 0.25f, handle, out var times);
                            var cd = Evaluate(job, "gimbal", "k" + (idx++), path, times, drone, tt, crowns, pxMin, pxMax, clearR, trackMin, occMax, vel, 0.12f, Drop, handle);
                            if (cd != null) { cd.note = $"{dist:F1} m, {th:F0} Grad, {hh:F1} m hoch"; res.Add(cd); }
                        }
            }
            foreach (var cd in res) cd.score = Score(cd);
            res.Sort((a, b) => b.score.CompareTo(a.score));
            return res;
        }

        // the follower: smoothed with a delay and a feed-forward of the whoop's velocity, so that it keeps its distance on the straights
        Vector3[] SimulateFollower(KinoShot job, float dist, float thetaDeg, float height, float tau, float handle, out float[] times)
        {
            const float dt = 1f / 60f;
            float t0 = -handle - 1.0f - 0.1f, t1 = job.duration + handle + 0.1f;
            int n = Mathf.CeilToInt((t1 - t0) / dt) + 1;
            var outp = new List<Vector3>(); var outt = new List<float>();
            float th = thetaDeg * Mathf.Deg2Rad;
            Vector3 Desired(float t)
            {
                var hd = job.leader.Heading(job.tofs + t, 0.6f);
                var hdv = new Vector3(hd.x, 0f, hd.z).normalized;
                var right = new Vector3(hdv.z, 0f, -hdv.x);
                return FlightPos(job, t) - hdv * (dist * Mathf.Cos(th)) + right * (dist * Mathf.Sin(th)) + Vector3.up * height;
            }
            var p = Desired(t0);
            for (int i = 0; i < n; i++)
            {
                float t = t0 + i * dt;
                var want = Desired(t);
                var v = (Desired(t + dt) - Desired(t - dt)) / (2f * dt);
                var target = want + v * tau;
                p += (target - p) * (1f - Mathf.Exp(-dt / tau));
                float gy = ground(p.x, p.z) + 0.5f;
                if (p.y < gy) p.y = gy;
                if (i % 3 == 0 && t >= -handle - 0.1f - 1e-4f) { outp.Add(p); outt.Add(t); }
            }
            times = outt.ToArray();
            return outp.ToArray();
        }

        /// <summary>Tests one camera (a position, or a path of positions with times for a gimbal) and returns the candidate or null (and counts why not).</summary>
        Cand Evaluate(KinoShot job, string kind, string tag, Vector3[] path, float[] times, Vector3[] drone, float[] tt, List<KinoCheck.Crown> crowns,
                      float pxMin, float pxMax, float clearR, float trackMin, float occMax, Vector3 vel, float aimLag, Action<string> drop, float handle)
        {
            int n = drone.Length;
            bool moving = times != null;
            // 1. free space around the camera (every way point of a path)
            float clear = 1e9f;
            for (int i = 0; i < path.Length; i += moving ? 2 : 1)
            {
                var p = path[i];
                if (kind == "ground")
                {
                    // the ground itself is solid: rays sideways and 45 degrees up must stay clear
                    foreach (var dir in GroundDirs)
                        if (Physics.Raycast(p, dir, out var h, clearR, ~(1 << 2), QueryTriggerInteraction.Ignore)) { drop("Boden: Hindernis in Kamera-Naehe"); return null; }
                }
                else if (!FreeOfSolids(p, clearR)) { drop(kind + ": Kamera beruehrt feste Flaeche (0,8 m)"); return null; }
                else if (kind != "gimbal" && p.y < ground(p.x, p.z) + 0.3f) { drop(kind + ": Kamera am Boden"); return null; }
                if (chk.LeafDistance(p) < leafMin) { drop(kind + ": Kamera im Laub"); return null; }
            }
            var mid = path[path.Length / 2];
            // 2. distance to the path of the whoop
            float dmin = 1e9f, dmax = 0f;
            float tkMin = 1e9f;
            for (int i = 0; i < n; i++)
            {
                var cp = moving ? PathAt(path, times, tt[i]) : path[0];
                float d = Vector3.Distance(cp, drone[i]);
                dmin = Mathf.Min(dmin, d); dmax = Mathf.Max(dmax, d);
            }
            // the camera's distance to the whoop's whole path (a pass-by closer than trackMin even between the samples)
            for (int i = 0; i < n; i++)
            {
                var cp = moving ? PathAt(path, times, tt[i]) : path[0];
                for (int j = Mathf.Max(0, i - 3); j <= Mathf.Min(n - 1, i + 3); j++) tkMin = Mathf.Min(tkMin, Vector3.Distance(cp, drone[j]));
            }
            if (tkMin < trackMin) { drop(kind + ": zu nah an der Bahn"); return null; }
            // 3. the lens: one field of view for the whole window when the distance varies by less than 1.7 : 1 (the far end gets 175 px, the near end stays
            //    under the maximum); otherwise a slow zoom that keeps the whoop's width near 190 px (the distance, smoothed over 0.6 s, sets the focal length).
            float[] zoomT = null, zoomFov = null;
            float fov;
            if (175f * dmax <= pxMax * 0.98f * dmin)
            {
                float fpx0 = 175f * dmax / WhoopM;
                fov = Mathf.Max(6f, 2f * Mathf.Atan(0.5f * W / fpx0) * Mathf.Rad2Deg);
                if (fov > 75f) { drop(kind + ": Brennweite zu weit (Whoop zu klein)"); return null; }
            }
            else
            {
                const float dtz = 0.1f;
                float tz0 = -handle - 0.1f, tz1 = job.duration + handle + 0.1f;
                int nz = Mathf.CeilToInt((tz1 - tz0) / dtz) + 1;
                zoomT = new float[nz]; zoomFov = new float[nz];
                var dz = new float[nz];
                for (int i = 0; i < nz; i++)
                {
                    zoomT[i] = tz0 + i * dtz;
                    var cp = moving ? PathAt(path, times, zoomT[i]) : path[0];
                    dz[i] = Vector3.Distance(cp, FlightPos(job, zoomT[i]));
                }
                float fmin = 1e9f, fmaxv = 0f;
                for (int i = 0; i < nz; i++)
                {
                    float acc = 0f; int cnt = 0;
                    for (int j = Mathf.Max(0, i - 3); j <= Mathf.Min(nz - 1, i + 3); j++) { acc += dz[j]; cnt++; }
                    float dsm = acc / cnt;
                    float fp = 190f * dsm / WhoopM;
                    zoomFov[i] = Mathf.Clamp(2f * Mathf.Atan(0.5f * W / fp) * Mathf.Rad2Deg, 6f, 70f);
                    fmin = Mathf.Min(fmin, zoomFov[i]); fmaxv = Mathf.Max(fmaxv, zoomFov[i]);
                }
                if (fmaxv > 3.2f * fmin) { drop(kind + ": Zoomhub zu gross (ueber 3,2 : 1)"); return null; }
                fov = 0.5f * (fmin + fmaxv);
            }
            // 4. the line of sight
            int blocked = 0;
            for (int i = 0; i < n; i++)
            {
                var cp = moving ? PathAt(path, times, tt[i]) : path[0];
                if (chk.Occluded(crowns, cp, drone[i], chordLimit)) blocked++;
            }
            float occl = blocked / (float)n;
            if (occl > occMax) { drop(kind + ": Sichtlinie verdeckt (ueber " + (100f * occMax).ToString("F0") + " %)"); return null; }
            // 5. the shot as the renderer will see it
            var cd = new Cand { id = "", kind = kind, pos = mid, fov = fov, tracklag = aimLag, dmin = dmin, dmax = dmax, trackMin = tkMin, occl = occl };
            float sgn = 1f;
            {
                // the whoop's lateral direction of motion in the picture decides which side of the frame it sits (lead room: it flies into the free part)
                var right = Vector3.Cross(Vector3.up, (c0(drone) - mid)).normalized;
                sgn = Vector3.Dot(right, vel) >= 0f ? 1f : -1f;
            }
            cd.frameX = kind == "gimbal" ? 0f : -0.15f * sgn;
            cd.frameY = 0f;
            var cs = BuildShot(job, kind, path, times, fov, aimLag, cd.frameX, cd.frameY, handle, zoomT, zoomFov);
            cd.zoom = zoomT != null;
            cd.shot = cs;
            float pxLo = 1e9f, pxHi = 0f, pxSum = 0f, th = 0f, pitch = 0f, elev = 0f, maxOff = 0f;
            int inFrame = 0;
            for (int i = 0; i < n; i++)
            {
                var pose = cs.Sample(tt[i]);
                float tanH = Mathf.Tan(0.5f * pose.fov * Mathf.Deg2Rad);
                float fpx = 0.5f * W / tanH;
                var cp = V(pose.pos); var f = V(pose.fwd).normalized;
                var right = Vector3.Cross(Vector3.up, f).normalized; var up = Vector3.Cross(f, right);
                var rel = drone[i] - cp;
                float z = Vector3.Dot(rel, f);
                if (z < 0.2f) { drop(kind + ": Whoop hinter der Kamera"); return null; }
                float nx = 0.5f * (Vector3.Dot(rel, right) / z) / tanH, ny = 0.5f * (Vector3.Dot(rel, up) / z) / (tanH * 9f / 16f);
                maxOff = Mathf.Max(maxOff, Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny)));
                if (Mathf.Abs(nx) < 0.42f && Mathf.Abs(ny) < 0.40f) inFrame++;
                float d = rel.magnitude;
                float px = WhoopM * fpx / d;
                pxLo = Mathf.Min(pxLo, px); pxHi = Mathf.Max(pxHi, px); pxSum += px;
                th += Mathf.Abs(Mathf.Abs(nx) - 0.167f);
                pitch += Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
                elev += Mathf.Asin(Mathf.Clamp(rel.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
            }
            if (inFrame < n * 0.98f) { drop(kind + ": Whoop verlaesst den Bildausschnitt"); return null; }
            if (pxHi > pxMax * 1.05f || pxLo < pxMin * 0.97f) { drop(kind + ": Whoop-Breite ausserhalb 150-300 px (Verzug durch Nachfuehrung)"); return null; }
            if (kind == "ground")
            {
                float em = elev / n;
                if (em < 12f || em > 70f) { drop("Boden: Blickwinkel nach oben nicht 12-70 Grad"); return null; }
            }
            cd.pxMin = pxLo; cd.pxMax = pxHi; cd.pxMean = pxSum / n; cd.thirds = th / n; cd.pitchMean = pitch / n; cd.elevMean = elev / n; cd.maxOff = maxOff;
            // free space around the camera: the largest sphere that touches nothing, at the middle of the path
            float cl = clearR;
            foreach (float r in new[] { 1.2f, 1.6f, 2.0f, 2.8f })
            {
                if (kind == "ground") { bool free = true; foreach (var dir in GroundDirs) if (Physics.Raycast(mid, dir, r, ~(1 << 2), QueryTriggerInteraction.Ignore)) { free = false; break; } if (!free) break; }
                else if (!FreeOfSolids(mid, r)) break;
                cl = r;
            }
            cd.clear = cl;
            // depth behind the whoop (along the view axis): a trunk right behind it makes a poor background
            var mdir = (drone[n / 2] - mid).normalized;
            cd.backDist = Physics.Raycast(drone[n / 2] + mdir * 0.3f, mdir, out var bh, 40f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? bh.distance : 40f;
            return cd;
        }

        readonly Collider[] hitBuf = new Collider[16];
        /// <summary>No collider (the terrain itself excepted: its height is checked on its own) within r of p.</summary>
        bool FreeOfSolids(Vector3 p, float r)
        {
            int n = Physics.OverlapSphereNonAlloc(p, r, hitBuf, ~(1 << 2), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!(hitBuf[i] is TerrainCollider)) return false;
            return true;
        }

        static Vector3 c0(Vector3[] drone) { var s = Vector3.zero; foreach (var d in drone) s += d; return s / drone.Length; }

        static readonly Vector3[] GroundDirs = MakeGroundDirs();
        static Vector3[] MakeGroundDirs()
        {
            var l = new List<Vector3>();
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                l.Add(new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)));
                if (i % 2 == 0) l.Add(new Vector3(Mathf.Sin(a), 1f, Mathf.Cos(a)).normalized);
            }
            return l.ToArray();
        }

        static Vector3 PathAt(Vector3[] path, float[] times, float t)
        {
            if (t <= times[0]) return path[0];
            for (int i = 1; i < times.Length; i++)
                if (t <= times[i]) return Vector3.Lerp(path[i - 1], path[i], (t - times[i - 1]) / (times[i] - times[i - 1]));
            return path[path.Length - 1];
        }

        /// <summary>The camera as a shot object (the same one the renderer will use, and Sample() of it gives the poses the tests above look at).</summary>
        static KinoShot BuildShot(KinoShot job, string kind, Vector3[] path, float[] times, float fov, float lag, float fx, float fy, float handle, float[] zoomT, float[] zoomFov)
        {
            var cs = new KinoShot { id = job.id + "_" + kind, duration = job.duration, handle = handle, shutter = job.shutter, sub = job.sub };
            cs.leader = job.leader; cs.tofs = job.tofs;
            cs.opts["track"] = new string[0];
            cs.opts["tracklag"] = new[] { lag.ToString("F3", CultureInfo.InvariantCulture) };
            cs.opts["trackframe"] = new[] { fx.ToString("F3", CultureInfo.InvariantCulture), fy.ToString("F3", CultureInfo.InvariantCulture) };
            if (times == null && zoomT != null)
                for (int i = 0; i < zoomT.Length; i++)
                    cs.keys.Add(new KinoKey { t = zoomT[i], pos = K(path[0]), look = new KVec(0, 0, 0), fov = zoomFov[i] });
            else if (times == null)
            {
                cs.keys.Add(new KinoKey { t = 0f, pos = K(path[0]), look = new KVec(0, 0, 0), fov = fov });
                cs.keys.Add(new KinoKey { t = job.duration, pos = K(path[0]), look = new KVec(0, 0, 0), fov = fov });
            }
            else
                for (int i = 0; i < path.Length; i++)
                    cs.keys.Add(new KinoKey { t = times[i], pos = K(path[i]), look = new KVec(0, 0, 0), fov = fov });
            cs.Prepare();
            return cs;
        }

        public static float Score(Cand c)
        {
            float s = 0f;
            s += 30f * Mathf.Clamp01(1f - c.occl / 0.10f);
            s += 15f * Mathf.Clamp01(1f - Mathf.Abs(Mathf.Log(Mathf.Max(1f, c.pxMean) / 200f)) / Mathf.Log(1.5f));
            s += 10f * Mathf.Clamp01((c.clear - 0.8f) / 2f);
            s += 5f * Mathf.Clamp01((c.trackMin - 1.2f) / 2f);
            s += 20f * (c.green < 0f ? 0.5f : Mathf.Clamp01(1f - (c.green - 0.35f) / 0.4f));
            s += 6f * Mathf.Clamp01(1f - c.thirds / 0.2f) + (Mathf.Abs(c.pitchMean) < 40f ? 4f : 0f);
            s += 3f * Mathf.Clamp01(c.fov / 12f);
            s += 5f * Mathf.Clamp01(c.backDist / 15f);
            s += 6f * (c.visTest < 0f ? 0.5f : c.visTest);
            return s / 104f * 100f;
        }

        /// <summary>The candidate as a shot block for a shots file (its leader must be defined in the same file).</summary>
        public static string ShotText(KinoShot job, Cand c, string id, string note)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append($"shot {id}\n");
            sb.Append($"note {note}\n");
            sb.Append($"dur {job.duration.ToString("F2", inv)} ; ease 0 ; sub {job.sub} ; shutter {job.shutter.ToString("F2", inv)}\n");
            sb.Append($"opt leader {job.opts["leader"][0]}\nopt track\nopt tofs {job.tofs.ToString("F3", inv)}\n");
            sb.Append($"opt tracklag {c.tracklag.ToString("F3", inv)}\nopt trackframe {c.frameX.ToString("F3", inv)} {c.frameY.ToString("F3", inv)}\n");
            foreach (var kv in job.opts)
            {
                string key = kv.Key;
                if (key.StartsWith("plan") || key == "leader" || key == "tofs" || key == "track" || key == "tracklag" || key == "trackframe") continue;
                sb.Append("opt " + key + " " + string.Join(" ", kv.Value) + "\n");
            }
            foreach (var key in c.shot.keys)
                sb.Append($"key {key.t.ToString("F3", inv)} {key.pos.x.ToString("F3", inv)} {key.pos.y.ToString("F3", inv)} {key.pos.z.ToString("F3", inv)} look 0 0 0 fov {key.fov.ToString("F2", inv)}\n");
            sb.Append("end\n");
            return sb.ToString();
        }
    }
}
