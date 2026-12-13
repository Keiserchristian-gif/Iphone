using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Moves the cabins of the Rheinseilbahn round their loop (built by Editor/SeilbahnBuilder.cs): fast on the line,
    /// slowly through the stations, where they come closer together like on the real detachable lift. Every cabin
    /// follows the same distance-over-time curve, shifted by its share of one round trip, so the spacing in time
    /// stays fixed. The cabins are kinematic bodies: the drone bounces off them.
    /// </summary>
    public class Gondeln : MonoBehaviour
    {
        public const float LineSpeed = 3.5f;     // m/s on the ropes (890 m in about 5 minutes with the stations)
        public const float StationSpeed = 0.7f;  // m/s through the stations
        public const float Ramp = 20f;           // m to change between the two

        public Vector3[] loop;      // closed polyline of the carriage, last point joins the first
        public bool[] inStation;    // per point: inside a station
        public Rigidbody[] cabins;
        public float timeOffset;    // seconds, so the photo tour sees cabins on the line

        float[] cum, time;   // per loop point: distance and time since point 0
        float period;

        void Awake() => Prepare();

        // night: the windows of the cabins are lit from inside (the glass material is swapped for a glowing one)
        Material glassDay, glassNight;
        bool nightApplied;

        void LateUpdate()
        {
            using var _g = GcProbe.Measure("Gondeln.LateUpdate");
            bool night = Look.Night;
            if (night == nightApplied || cabins == null) return;
            nightApplied = night;
            foreach (var rb in cabins)
            {
                if (rb == null) continue;
                var r = rb.GetComponent<MeshRenderer>();
                if (r == null || r.sharedMaterials.Length < 2) continue;
                var mats = r.sharedMaterials;
                if (glassDay == null) glassDay = mats[1];
                if (glassNight == null) glassNight = Nachtlicht.Lamp(new Color(0.12f, 0.14f, 0.16f), new Color(2.6f, 1.9f, 1.1f));
                mats[1] = night ? glassNight : glassDay;
                r.sharedMaterials = mats;
            }
        }

        public void Prepare()
        {
            int n = loop.Length;
            cum = new float[n + 1];
            time = new float[n + 1];
            var near = StationDistance();
            for (int i = 0; i < n; i++)
            {
                float d = Vector3.Distance(loop[i], loop[(i + 1) % n]);
                cum[i + 1] = cum[i] + d;
                float v = Mathf.Lerp(StationSpeed, LineSpeed,
                                     Mathf.SmoothStep(0f, 1f, Mathf.Min(near[i], near[(i + 1) % n]) / Ramp));
                time[i + 1] = time[i] + d / v;
            }
            period = time[n];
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

        /// <summary>Position and heading of the carriage at time t (seconds) for a cabin started at phase 0.</summary>
        public void Sample(float t, out Vector3 pos, out Vector3 dir)
        {
            t = Mathf.Repeat(t, period);
            int lo = 0, hi = loop.Length;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (time[mid] <= t) lo = mid; else hi = mid;
            }
            float f = Mathf.InverseLerp(time[lo], time[lo + 1], t);
            var a = loop[lo]; var b = loop[(lo + 1) % loop.Length];
            pos = Vector3.Lerp(a, b, f);
            dir = b - a;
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
            Place(Time.time, true);
            return cabins[0].transform;
        }

        void FixedUpdate() { using var _g = GcProbe.Measure("Gondeln.FixedUpdate"); if (!Hold) Place(Time.time, false); }

        void Start() => Place(Time.time, true);

        void Place(float now, bool snap)
        {
            for (int i = 0; i < cabins.Length; i++)
            {
                var c = cabins[i];
                if (c == null) continue;
                Sample(now + timeOffset + period * i / cabins.Length, out var p, out var dir);
                dir.y = 0f;
                var rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : c.rotation;
                if (snap) { c.transform.SetPositionAndRotation(p, rot); c.position = p; c.rotation = rot; }
                else { c.MovePosition(p); c.MoveRotation(rot); }
            }
        }
    }
}
