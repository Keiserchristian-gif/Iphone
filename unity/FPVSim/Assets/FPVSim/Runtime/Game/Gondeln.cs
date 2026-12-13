using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Moves the cabins of the Rheinseilbahn round their loop (built by Editor/SeilbahnBuilder.cs): 4.5 m/s on the
    /// ropes (the operator's figure, docs/seilbahn/SEILBAHN.md), slowly through the stations, where they come closer
    /// together like on the real detachable lift. Every cabin follows the same distance-over-time curve, shifted by
    /// its share of one round trip, so the spacing in time stays fixed (about 36 s, as 18 cabins at the operator's
    /// capacity of 3 800 people an hour per direction).
    /// Each cabin hangs from the joint under its carriage: the carriage (child "Laufwerk") tilts with the rope, the
    /// cabin hangs plumb and swings a little, along its way when it speeds up or slows down at the stations and
    /// across it in the wind. Inside the stations it is guided and the swing dies out. The cabins are kinematic
    /// bodies: the drone bounces off them. At night the cabins are lit from inside.
    /// </summary>
    public class Gondeln : MonoBehaviour
    {
        public const float LineSpeed = 4.5f;     // m/s on the ropes (16 km/h, seilbahn-koblenz.de)
        public const float StationSpeed = 0.7f;  // m/s through the stations
        public const float Ramp = 25f;           // m to change between the two
        const float Pendulum = 3.3f;             // m from the joint to the cabin's centre of mass
        const float Damping = 0.22f;             // 1/s: a swing dies down in some twenty seconds

        public Vector3[] loop;      // closed polyline of the carriage (middle of its two track ropes), last point joins the first
        public bool[] inStation;    // per point: inside a station
        public Rigidbody[] cabins;  // the cabins, origin in the joint under the carriage
        public Transform[] carriages;   // per cabin its carriage (child of the cabin), origin between the track ropes
        public float hingeOut = 0.62f, hingeDown = 0.30f;   // the joint: outside the track's middle and below the ropes
        public float timeOffset;    // seconds, so the photo tour sees cabins on the line
        public Material[] glowMats; // lit at night (emission of the interior)
        public Color[] glowColors;

        float[] cum, time;   // per loop point: distance and time since point 0
        float[] nearSt;      // per loop point: distance to the nearest station point
        float period;
        Vector2[] swing, swingRate;   // per cabin: angles along (x) and across (y) its way, radians

        void Awake() => Prepare();

        bool nightApplied, nightKnown;

        void LateUpdate()
        {
            using var _g = GcProbe.Measure("Gondeln.LateUpdate");
            bool night = Look.Night;
            if (nightKnown && night == nightApplied) return;
            nightKnown = true;
            nightApplied = night;
            if (glowMats == null) return;
            for (int i = 0; i < glowMats.Length; i++)
            {
                var m = glowMats[i];
                if (m == null) continue;
                m.SetColor("_EmissionColor", night && glowColors != null && i < glowColors.Length ? glowColors[i] : Color.black);
            }
        }

        public void Prepare()
        {
            int n = loop.Length;
            cum = new float[n + 1];
            time = new float[n + 1];
            nearSt = StationDistance();
            for (int i = 0; i < n; i++)
            {
                float d = Vector3.Distance(loop[i], loop[(i + 1) % n]);
                cum[i + 1] = cum[i] + d;
                float v = Mathf.Lerp(StationSpeed, LineSpeed,
                                     Mathf.SmoothStep(0f, 1f, Mathf.Min(nearSt[i], nearSt[(i + 1) % n]) / Ramp));
                time[i + 1] = time[i] + d / v;
            }
            period = time[n];
            int c = cabins != null ? cabins.Length : 0;
            swing = new Vector2[c];
            swingRate = new Vector2[c];
        }

        /// <summary>Distance along the loop from each point to the nearest station point.</summary>
        float[] StationDistance()
        {
            int n = loop.Length;
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = inStation[i] ? 0f : float.MaxValue;
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < 2 * n; k++)
                {
                    int i = k % n, j = (k + 1) % n;
                    float seg = Vector3.Distance(loop[i], loop[j]);
                    d[j] = Mathf.Min(d[j], d[i] + seg);
                }
            for (int pass = 0; pass < 2; pass++)
                for (int k = 2 * n; k > 0; k--)
                {
                    int i = k % n, j = (k - 1) % n;
                    float seg = Vector3.Distance(loop[i], loop[j]);
                    d[j] = Mathf.Min(d[j], d[i] + seg);
                }
            return d;
        }

        int Find(float t)
        {
            int lo = 0, hi = loop.Length;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (time[mid] <= t) lo = mid; else hi = mid;
            }
            return lo;
        }

        /// <summary>Position and heading of the carriage at time t (seconds) for a cabin started at phase 0.</summary>
        public void Sample(float t, out Vector3 pos, out Vector3 dir)
        {
            t = Mathf.Repeat(t, period);
            int lo = Find(t);
            float f = Mathf.InverseLerp(time[lo], time[lo + 1], t);
            var a = loop[lo]; var b = loop[(lo + 1) % loop.Length];
            pos = Vector3.Lerp(a, b, f);
            dir = b - a;
        }

        /// <summary>Speed along the loop at time t (m/s) and the distance to the nearest station point there.</summary>
        public float SpeedAt(float t, out float station)
        {
            t = Mathf.Repeat(t, period);
            int lo = Find(t);
            station = Mathf.Min(nearSt[lo], nearSt[(lo + 1) % loop.Length]);
            float dt = time[lo + 1] - time[lo];
            return dt > 1e-6f ? (cum[lo + 1] - cum[lo]) / dt : LineSpeed;
        }

        /// <summary>
        /// The cabin's pose at time t without swing: the joint's place and the cabin's heading (plumb), and the
        /// carriage's tilt along the rope.
        /// </summary>
        public void Pose(float t, out Vector3 joint, out Quaternion cabin, out Quaternion carriageTilt)
        {
            Sample(t, out var p, out var dir);
            var flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude < 1e-8f) flat = Vector3.forward;
            flat.Normalize();
            cabin = Quaternion.LookRotation(flat, Vector3.up);
            var outward = Vector3.Cross(Vector3.up, flat);      // the cabin's right: away from the line's axis on both tracks
            joint = p + outward * hingeOut + Vector3.down * hingeDown;
            float pitch = Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            carriageTilt = Quaternion.Euler(-pitch, 0f, 0f);
        }

        public float Period => period;

        /// <summary>Photo mode: while true the cabins stand still where they are.</summary>
        public static bool Hold;

        /// <summary>Photo mode: brings the first cabin to the point of its loop nearest to <paramref name="near"/> (x, z) and returns it.</summary>
        public Transform PhotoBring(Vector3 near)
        {
            if (cabins == null || cabins.Length == 0 || cabins[0] == null) return null;
            float best = float.MaxValue, at = 0f;
            for (float t = 0f; t < period; t += 0.25f)
            {
                Sample(t, out var p, out _);
                float d = new Vector2(p.x - near.x, p.z - near.z).sqrMagnitude;
                if (d < best) { best = d; at = t; }
            }
            timeOffset = at - Time.time;
            if (swing != null) for (int i = 0; i < swing.Length; i++) { swing[i] = Vector2.zero; swingRate[i] = Vector2.zero; }
            Place(Time.time, true, 0f);
            return cabins[0].transform;
        }

        /// <summary>Tests: puts every cabin where it is at time t, plumb, without swing.</summary>
        public void PlaceAt(float t)
        {
            if (swing == null || swing.Length != (cabins?.Length ?? 0)) Prepare();
            for (int i = 0; i < swing.Length; i++) { swing[i] = Vector2.zero; swingRate[i] = Vector2.zero; }
            Place(t - timeOffset, true, 0f);
        }

        /// <summary>Time of cabin i's own clock at game time now.</summary>
        public float CabinTime(int i, float now) => now + timeOffset + period * i / cabins.Length;

        void FixedUpdate()
        {
            using var _g = GcProbe.Measure("Gondeln.FixedUpdate");
            if (!Hold) Place(Time.time, false, Time.fixedDeltaTime);
        }

        void Start() => Place(Time.time, true, 0f);

        void Place(float now, bool snap, float dt)
        {
            if (cabins == null) return;
            if (swing == null || swing.Length != cabins.Length) Prepare();
            const float G = 9.81f;
            for (int i = 0; i < cabins.Length; i++)
            {
                var c = cabins[i];
                if (c == null) continue;
                float t = CabinTime(i, now);
                Pose(t, out var joint, out var rot, out var tilt);
                if (dt > 0f)
                {
                    // the pendulum: along its way it leans against the change of speed, across it the wind pushes
                    SpeedAt(t, out float station);
                    float acc = Mathf.Clamp(SpeedAt(t + 0.5f, out _) - SpeedAt(t - 0.5f, out _), -1.5f, 1.5f);   // m/s per second
                    float gust = 0.010f * (Mathf.Sin(0.31f * t + 1.7f * i) + 0.6f * Mathf.Sin(0.87f * t + 0.9f * i) + 0.3f * Mathf.Sin(2.1f * t + 2.3f * i));
                    var target = new Vector2(acc / G + 0.25f * gust, 0.6f * gust + 0.012f);
                    float w2 = G / Pendulum;
                    float damp = station < 0.5f ? 2.5f : Damping;     // guided in the station
                    var accel = -w2 * (swing[i] - target) - damp * swingRate[i];
                    swingRate[i] += accel * dt;
                    swing[i] += swingRate[i] * dt;
                }
                var sw = Quaternion.Euler(swing[i].x * Mathf.Rad2Deg, 0f, swing[i].y * Mathf.Rad2Deg);
                var world = rot * sw;
                if (snap) { c.transform.SetPositionAndRotation(joint, world); c.position = joint; c.rotation = world; }
                else { c.MovePosition(joint); c.MoveRotation(world); }
                if (carriages != null && i < carriages.Length && carriages[i] != null)
                {
                    var inv = Quaternion.Inverse(sw);
                    carriages[i].localPosition = inv * new Vector3(-hingeOut, hingeDown, 0f);
                    carriages[i].localRotation = inv * tilt;
                }
            }
        }
    }
}
