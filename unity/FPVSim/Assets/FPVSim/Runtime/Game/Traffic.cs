using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Car traffic on the city's road network.
    ///
    /// Graph: every drivable OSM way is split at junction points, way ends are snapped into nodes, and each
    /// piece gets one or more directed lanes offset to the right of the centreline (right-hand traffic).
    /// Lanes end a few metres before a node; a short Bezier connector carries the car over to the next lane,
    /// which is picked at random (no U-turn unless the road is a dead end). Roads cut off at the map edge act
    /// as exits and entries: a car leaving there re-enters on another edge road.
    ///
    /// Movement under 1 kHz physics: cars are kinematic rigidbodies with interpolation off. All driving logic
    /// (speed, braking, route choice) runs once per frame in Update. Cars far away from the drone are placed
    /// by writing their Transform in Update, which is all a kinematic body needs when nothing can touch it.
    /// Only the few cars close to the drone are moved in FixedUpdate with MovePosition/MoveRotation: that way
    /// PhysX knows their real velocity, the drone bounces off a moving car correctly and
    /// Collision.relativeVelocity (used for the crash check) is right. Calling MovePosition from Update would
    /// squeeze a whole frame of travel into a single 1 ms physics step, i.e. a 16x too fast car.
    /// </summary>
    public class Traffic : MonoBehaviour
    {
        public const int ConnPoints = 8;

        public TrafficData data;
        [Tooltip("Number of cars (buses included)")]
        [Min(0)] public int carCount = 120;
        [Range(0f, 0.3f)] public float busShare = 0.05f;
        [Tooltip("0 = different traffic on every start")]
        public int seed;

        [Header("Materials (assigned by the city importer, created at runtime if missing)")]
        public Material[] paints;
        public Material busPaint;
        public Material glass;
        public Material tyre;

        public static readonly Color[] PaintColours =
        {
            new Color(0.90f, 0.90f, 0.89f), // white
            new Color(0.04f, 0.04f, 0.05f), // black
            new Color(0.62f, 0.64f, 0.66f), // silver
            new Color(0.27f, 0.28f, 0.30f), // grey
            new Color(0.06f, 0.11f, 0.26f), // dark blue
            new Color(0.55f, 0.05f, 0.06f), // red
        };
        public static readonly Color BusColour = new Color(0.86f, 0.84f, 0.78f);
        public static readonly Color GlassColour = new Color(0.13f, 0.14f, 0.16f);
        public static readonly Color TyreColour = new Color(0.035f, 0.035f, 0.035f);
        static readonly float[] PaintShare = { 25f, 20f, 20f, 20f, 8f, 7f };

        /// <summary>Carriageways lie this far above the terrain (tools/citypipeline/streets.py, ROAD_LIFT).</summary>
        public const float RoadLift = 0.08f;
        const float Snap = 1.5f;          // way ends closer than this become one node
        const float LaneOffset = 1.7f;    // first lane: distance right of the centreline
        const float LaneWidth = 3.2f;
        const float MaxStep = 10f;        // lane polylines get a point at least every 10 m (terrain following)
        const float Decel = 2.5f;         // planned braking, m/s^2
        const float Brake = 6f;           // hardest braking
        const float LatAccel = 3f;        // comfortable sideways acceleration in bends
        const float MinGap = 2.2f;        // bumper to bumper when standing
        const float SteerDist = 1.5f;     // heading follows the path direction over this distance
        const float NearIn = 60f, NearOut = 75f; // metres to the drone: FixedUpdate movement on/off
        const float EdgeMargin = 40f;     // dead ends this close to the map border are exits/entries

        sealed class Edge
        {
            public TrafficData.Road road;
            public int a, b;
            public List<Vector3> pts;
            public float len;
        }

        sealed class Lane
        {
            public Vector3[] pts;
            public float[] cum;
            public float[] vcap;      // speed allowed at each point (bends), braking distance already included
            public float length, speed, weight;
            public int edge, from, to;
            public bool forward, hidden, major;
            public Vector3 startDir, endDir;
            public int[] next;
        }

        internal struct CarType
        {
            public Mesh mesh;
            public float width, height, length;
        }

        readonly List<Lane> lanes = new List<Lane>();
        readonly List<Edge> edges = new List<Edge>();
        readonly List<Vector3> nodePos = new List<Vector3>();
        readonly List<int> nodeDegree = new List<int>();
        readonly Dictionary<long, List<int>> nodeGrid = new Dictionary<long, List<int>>();
        readonly List<int> entryLanes = new List<int>();
        readonly List<TrafficCar> nearCars = new List<TrafficCar>(32);
        readonly List<Vector3> tmpPts = new List<Vector3>();
        readonly List<float> tmpCum = new List<float>();
        readonly List<float> tmpD = new List<float>();
        readonly List<float> tmpS = new List<float>();

        TrafficCar[] cars;
        System.Random rng;
        Transform focus;                   // the drone
        float nextFocusSearch;

        public int LaneCount => lanes.Count;
        public int CarCount => cars != null ? cars.Length : 0;

        void Start()
        {
            rng = new System.Random(seed != 0 ? seed : System.Environment.TickCount);
            BuildGraph();
            SpawnCars();
            Debug.Log($"FPV Sim: Verkehr: {CarCount} Autos, {lanes.Count} Fahrspuren");
        }

        // ------------------------------------------------------------------ graph

        static long Cell(float x, float z, float size)
        {
            long ix = Mathf.FloorToInt(x / size), iz = Mathf.FloorToInt(z / size);
            return (ix << 32) ^ (iz & 0xffffffffL);
        }

        int FindNode(Vector3 p)
        {
            int cx = Mathf.FloorToInt(p.x / Snap), cz = Mathf.FloorToInt(p.z / Snap);
            int best = -1;
            float bestD = Snap * Snap;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    long key = ((long)(cx + dx) << 32) ^ ((cz + dz) & 0xffffffffL);
                    if (!nodeGrid.TryGetValue(key, out var list)) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        Vector3 q = nodePos[list[i]];
                        if (Mathf.Abs(q.y - p.y) > 3f) continue; // road above another road
                        float d = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z);
                        if (d <= bestD) { bestD = d; best = list[i]; }
                    }
                }
            return best;
        }

        int NodeAt(Vector3 p)
        {
            int n = FindNode(p);
            if (n >= 0) return n;
            n = nodePos.Count;
            nodePos.Add(p);
            nodeDegree.Add(0);
            long key = Cell(p.x, p.z, Snap);
            if (!nodeGrid.TryGetValue(key, out var list)) nodeGrid[key] = list = new List<int>(2);
            list.Add(n);
            return n;
        }

        /// <summary>
        /// Builds the lane graph from <see cref="data"/>. Safe to call in the editor (creates no objects).
        /// Returns the number of lanes.
        /// </summary>
        public int BuildGraph()
        {
            lanes.Clear(); edges.Clear(); nodePos.Clear(); nodeDegree.Clear(); nodeGrid.Clear(); entryLanes.Clear();
            if (data == null || data.roads == null) return 0;
            var roads = data.roads;

            // way ends become nodes; points used by several ways are junctions too
            var usage = new Dictionary<long, int>();
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int w = 0; w < roads.Count; w++)
            {
                var r = roads[w];
                if (!Usable(r)) continue;
                var p = r.pts;
                for (int i = 0; i < p.Length; i++)
                {
                    long k = Cell(p[i].x + 0.125f, p[i].z + 0.125f, 0.25f);
                    if (!usage.TryGetValue(k, out int u)) usage[k] = w;
                    else if (u != w) usage[k] = -2;
                    if (p[i].x < minX) minX = p[i].x;
                    if (p[i].x > maxX) maxX = p[i].x;
                    if (p[i].z < minZ) minZ = p[i].z;
                    if (p[i].z > maxZ) maxZ = p[i].z;
                }
                NodeAt(p[0]);
                NodeAt(p[p.Length - 1]);
            }

            // split the ways at nodes into edges
            for (int w = 0; w < roads.Count; w++)
            {
                var r = roads[w];
                if (!Usable(r)) continue;
                var p = r.pts;
                int start = 0;
                int a = NodeAt(p[0]);
                for (int i = 1; i < p.Length; i++)
                {
                    bool last = i == p.Length - 1;
                    int nd = FindNode(p[i]);
                    if (last && nd < 0) nd = NodeAt(p[i]);
                    if (!last && nd < 0 && usage.TryGetValue(Cell(p[i].x + 0.125f, p[i].z + 0.125f, 0.25f), out int u) && u == -2)
                        nd = NodeAt(p[i]);
                    if (nd < 0) continue;
                    if (AddEdge(r, p, start, i, a, nd) || nd != a)
                    {
                        start = i;
                        a = nd;
                    }
                }
            }

            var terrain = Terrain.activeTerrain;
            float terrainY = terrain != null ? terrain.transform.position.y : 0f;
            for (int e = 0; e < edges.Count; e++)
            {
                var ed = edges[e];
                var r = ed.road;
                int n = r.lanes < 1 ? (r.oneway ? 1 : 2) : r.lanes;
                if (r.oneway)
                {
                    int k = Mathf.Clamp(n, 1, 3);
                    for (int j = 0; j < k; j++) AddLane(e, true, (j - (k - 1) * 0.5f) * LaneWidth, terrain, terrainY);
                }
                else
                {
                    int per = Mathf.Clamp(n / 2, 1, 2);
                    float first = n <= 1 ? 1.2f : LaneOffset; // a narrow two-way street
                    for (int j = 0; j < per; j++)
                    {
                        AddLane(e, true, first + j * LaneWidth, terrain, terrainY);
                        AddLane(e, false, first + j * LaneWidth, terrain, terrainY);
                    }
                }
            }

            // successors
            var fromNode = new List<int>[nodePos.Count];
            for (int i = 0; i < lanes.Count; i++)
            {
                int f = lanes[i].from;
                if (fromNode[f] == null) fromNode[f] = new List<int>(4);
                fromNode[f].Add(i);
            }
            var portal = new bool[nodePos.Count];
            for (int i = 0; i < portal.Length; i++)
            {
                Vector3 q = nodePos[i];
                portal[i] = nodeDegree[i] == 1 &&
                            (q.x < minX + EdgeMargin || q.x > maxX - EdgeMargin || q.z < minZ + EdgeMargin || q.z > maxZ - EdgeMargin);
            }
            var pick = new List<int>(8);
            for (int i = 0; i < lanes.Count; i++)
            {
                var ln = lanes[i];
                pick.Clear();
                var cand = fromNode[ln.to];
                if (cand != null && !portal[ln.to])
                {
                    for (int c = 0; c < cand.Count; c++)
                    {
                        var o = lanes[cand[c]];
                        if (o.edge != ln.edge || o.forward == ln.forward) pick.Add(cand[c]); // onward
                    }
                    if (pick.Count == 0) pick.AddRange(cand);                                  // dead end: turn round
                }
                ln.next = pick.ToArray();
                if (portal[ln.from]) entryLanes.Add(i);
            }
            return lanes.Count;
        }

        static bool Usable(TrafficData.Road r)
        {
            return r != null && r.pts != null && r.pts.Length >= 2 && TrafficData.IsDrivable(r.kind);
        }

        bool AddEdge(TrafficData.Road r, Vector3[] p, int i0, int i1, int a, int b)
        {
            var pts = new List<Vector3>(i1 - i0 + 1);
            pts.Add(nodePos[a]);
            for (int i = i0 + 1; i < i1; i++)
                if ((p[i] - pts[pts.Count - 1]).sqrMagnitude > 0.04f) pts.Add(p[i]);
            if ((nodePos[b] - pts[pts.Count - 1]).sqrMagnitude > 0.04f) pts.Add(nodePos[b]);
            else if (pts.Count > 1) pts[pts.Count - 1] = nodePos[b];
            if (pts.Count < 2) return false;
            float len = 0f;
            for (int i = 1; i < pts.Count; i++) len += Vector3.Distance(pts[i - 1], pts[i]);
            if (len < 1f || (a == b && len < 8f)) return false;
            edges.Add(new Edge { road = r, a = a, b = b, pts = pts, len = len });
            nodeDegree[a]++;
            nodeDegree[b]++;
            return true;
        }

        void AddLane(int edgeIndex, bool forward, float offset, Terrain terrain, float terrainY)
        {
            var e = edges[edgeIndex];
            var src = e.pts;
            int n = src.Count;
            tmpPts.Clear(); tmpCum.Clear(); tmpD.Clear(); tmpS.Clear();
            for (int i = 0; i < n; i++) tmpPts.Add(src[forward ? i : n - 1 - i]);
            float len = 0f;
            tmpCum.Add(0f);
            for (int i = 1; i < n; i++) { len += Vector3.Distance(tmpPts[i - 1], tmpPts[i]); tmpCum.Add(len); }
            int from = forward ? e.a : e.b, to = forward ? e.b : e.a;

            // keep clear of the junction area; the connector curve bridges it
            float d0 = Mathf.Min(nodeDegree[from] >= 3 ? 5f : 2f, len * 0.3f);
            float d1 = len - Mathf.Min(nodeDegree[to] >= 3 ? 5f : 2f, len * 0.3f);

            // sample distances: both ends, the original points in between, extra points on long stretches
            tmpD.Add(d0);
            for (int i = 1; i < n - 1; i++)
            {
                float d = tmpCum[i];
                if (d > tmpD[tmpD.Count - 1] + 0.5f && d < d1 - 0.5f) tmpD.Add(d);
            }
            tmpD.Add(d1);
            for (int i = 0; i < tmpD.Count - 1; i++)
            {
                float a = tmpD[i], b = tmpD[i + 1];
                int parts = Mathf.Max(1, Mathf.CeilToInt((b - a) / MaxStep));
                for (int k = 0; k < parts; k++) tmpS.Add(a + (b - a) * k / parts);
            }
            tmpS.Add(d1);

            int m = tmpS.Count;
            var p = new Vector3[m];
            int s = 0;
            for (int i = 0; i < m; i++)
            {
                float d = tmpS[i];
                while (s < n - 2 && tmpCum[s + 1] < d) s++;
                float sl = tmpCum[s + 1] - tmpCum[s];
                float t = sl > 1e-5f ? (d - tmpCum[s]) / sl : 0f;
                p[i] = Vector3.LerpUnclamped(tmpPts[s], tmpPts[s + 1], t);
            }

            // offset to the right of the driving direction
            if (offset != 0f)
            {
                var q = new Vector3[m];
                for (int i = 0; i < m; i++)
                {
                    Vector3 t = p[Mathf.Min(i + 1, m - 1)] - p[Mathf.Max(i - 1, 0)];
                    t.y = 0f;
                    float tm = t.magnitude;
                    q[i] = tm > 1e-5f ? p[i] + new Vector3(t.z, 0f, -t.x) * (offset / tm) : p[i];
                }
                p = q;
            }

            // height: on the street surface (RoadLift above the terrain), glued once, here. Bridges and tunnels keep
            // the height interpolated from their points: streets.py gives roads on bridges the deck height every 5 m.
            var road = e.road;
            if (!road.tunnel && !road.bridge && terrain != null)
                for (int i = 0; i < m; i++) p[i].y = terrain.SampleHeight(p[i]) + terrainY + RoadLift;

            var cum = new float[m];
            for (int i = 1; i < m; i++) cum[i] = cum[i - 1] + Vector3.Distance(p[i - 1], p[i]);
            if (cum[m - 1] < 0.2f) return;

            // speed in bends from the turning radius, then carried backwards as a braking curve
            var vcap = new float[m];
            for (int i = 0; i < m; i++) vcap[i] = 99f;
            for (int i = 1; i < m - 1; i++)
            {
                Vector3 a = p[i] - p[i - 1], b = p[i + 1] - p[i];
                a.y = 0f; b.y = 0f;
                float la = a.magnitude, lb = b.magnitude;
                if (la < 1e-3f || lb < 1e-3f) continue;
                float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(a, b) / (la * lb), -1f, 1f));
                if (ang < 0.05f) continue;
                float radius = Mathf.Max(Mathf.Min(la, lb), 2.5f) / ang;
                vcap[i] = Mathf.Max(2.5f, Mathf.Sqrt(LatAccel * radius));
            }
            for (int i = m - 2; i >= 0; i--)
                vcap[i] = Mathf.Min(vcap[i], Mathf.Sqrt(vcap[i + 1] * vcap[i + 1] + 2f * Decel * (cum[i + 1] - cum[i])));

            lanes.Add(new Lane
            {
                pts = p, cum = cum, vcap = vcap, length = cum[m - 1],
                speed = TrafficData.SpeedKmh(road.kind) / 3.6f,
                weight = TrafficData.Weight(road.kind),
                major = TrafficData.IsMajor(road.kind),
                hidden = road.tunnel,
                edge = edgeIndex, from = from, to = to, forward = forward,
                startDir = Dir(p[0], p[1]), endDir = Dir(p[m - 2], p[m - 1]),
            });
        }

        static Vector3 Dir(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float m = d.magnitude;
            return m > 1e-5f ? d / m : Vector3.forward;
        }

        // ------------------------------------------------------------------ cars

        void SpawnCars()
        {
            cars = new TrafficCar[0];
            if (lanes.Count == 0 || carCount <= 0) return;
            EnsureMaterials();
            var types = new[]
            {
                CarMesh("Kleinwagen", 3.9f, 1.74f, 1.46f, 0),
                CarMesh("Limousine", 4.65f, 1.82f, 1.44f, 1),
                CarMesh("Transporter", 5.3f, 1.98f, 2.2f, 2),
                CarMesh("Bus", 12f, 2.55f, 3.05f, 3),
            };

            // spawn chance per lane: length x importance of the road
            var all = new float[lanes.Count];
            var major = new float[lanes.Count];
            float sumAll = 0f, sumMajor = 0f;
            for (int i = 0; i < lanes.Count; i++)
            {
                float w = lanes[i].hidden ? 0f : lanes[i].length * lanes[i].weight;
                sumAll += w; all[i] = sumAll;
                if (lanes[i].major) sumMajor += w;
                major[i] = sumMajor;
            }
            if (sumAll <= 0f) return;
            float paintSum = 0f;
            for (int i = 0; i < paints.Length; i++) paintSum += i < PaintShare.Length ? PaintShare[i] : 8f;

            var list = new List<TrafficCar>(carCount);
            cars = list.ToArray();
            int buses = sumMajor > 0f ? Mathf.RoundToInt(carCount * busShare) : 0;
            for (int k = 0; k < carCount; k++)
            {
                bool bus = k < buses;
                // find a free spot
                int lane = -1;
                float dist = 0f;
                Vector3 pos = Vector3.zero;
                for (int attempt = 0; attempt < 20 && lane < 0; attempt++)
                {
                    int li = bus ? Pick(major, sumMajor) : Pick(all, sumAll);
                    float d = Rnd() * lanes[li].length;
                    pos = LanePoint(lanes[li], d);
                    if (IsFree(pos, bus ? 22f : 14f, null)) { lane = li; dist = d; }
                }
                if (lane < 0) continue;

                int type;
                if (bus) type = 3;
                else { float t = Rnd(); type = t < 0.38f ? 0 : t < 0.8f ? 1 : 2; }
                Material paint = busPaint;
                if (!bus)
                {
                    float x = Rnd() * paintSum;
                    int pi = 0;
                    for (; pi < paints.Length - 1; pi++)
                    {
                        x -= pi < PaintShare.Length ? PaintShare[pi] : 8f;
                        if (x < 0f) break;
                    }
                    paint = paints[pi];
                }

                var car = CreateCar(types[type], paint, bus);
                car.factor = bus ? 0.85f : 0.86f + 0.2f * Rnd();
                EnterLane(car, lane, dist);
                car.speed = Mathf.Min(lanes[lane].speed * car.factor, lanes[lane].vcap[0]) * 0.6f;
                car.snap = true;
                Locate(car, 0f);
                Apply(car, false);
                list.Add(car);
                cars = list.ToArray(); // IsFree looks at the cars placed so far
            }
        }

        float Rnd() => (float)rng.NextDouble();

        int Pick(float[] cumulative, float sum)
        {
            float x = Rnd() * sum;
            int lo = 0, hi = cumulative.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (cumulative[mid] > x) hi = mid; else lo = mid + 1;
            }
            return lo;
        }

        static Vector3 LanePoint(Lane ln, float d)
        {
            int s = 0, last = ln.pts.Length - 2;
            while (s < last && ln.cum[s + 1] <= d) s++;
            float sl = ln.cum[s + 1] - ln.cum[s];
            return Vector3.Lerp(ln.pts[s], ln.pts[s + 1], sl > 1e-5f ? (d - ln.cum[s]) / sl : 0f);
        }

        bool IsFree(Vector3 p, float radius, TrafficCar except)
        {
            float r2 = radius * radius;
            for (int i = 0; i < cars.Length; i++)
            {
                var c = cars[i];
                if (c != except && (c.pos - p).sqrMagnitude < r2) return false;
            }
            return true;
        }

        TrafficCar CreateCar(CarType type, Material paint, bool bus)
        {
            var go = new GameObject(bus ? "Bus" : "Auto");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = type.mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { paint, glass, tyre };

            // kinematic: the car follows its lane no matter what, the drone bounces off it
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.None;
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(type.width, type.height - 0.2f, type.length);
            box.center = new Vector3(0f, 0.2f + (type.height - 0.2f) * 0.5f, 0f);

            var car = go.AddComponent<TrafficCar>();
            car.tr = go.transform;
            car.body = rb;
            car.rend = mr;
            car.col = box;
            car.bus = bus;
            car.halfLen = type.length * 0.5f;
            return car;
        }

        // ------------------------------------------------------------------ driving

        void EnterLane(TrafficCar c, int lane, float dist)
        {
            var ln = lanes[lane];
            c.lane = lane;
            c.onConn = false;
            c.pts = ln.pts;
            c.cum = ln.cum;
            c.total = ln.length;
            c.dist = dist;
            c.seg = 0;

            // decide now where to go at the end, so the car can slow down for the turn in time
            c.next = -1;
            c.turnSpeed = 99f;
            var nx = ln.next;
            if (nx == null || nx.Length == 0) return;
            float sum = 0f;
            for (int i = 0; i < nx.Length; i++) sum += NextWeight(c, lanes[nx[i]]);
            float x = Rnd() * sum;
            int pick = nx[nx.Length - 1];
            for (int i = 0; i < nx.Length; i++)
            {
                x -= NextWeight(c, lanes[nx[i]]);
                if (x < 0f) { pick = nx[i]; break; }
            }
            c.next = pick;
            var to = lanes[pick];
            float angle = Vector3.Angle(ln.endDir, to.startDir);
            float turn = angle < 8f ? 99f : angle > 150f ? 2.5f : Mathf.Lerp(11f, 3f, (angle - 8f) / 80f);
            c.turnSpeed = Mathf.Min(turn, Mathf.Min(to.speed * c.factor, to.vcap[0]));
        }

        static float NextWeight(TrafficCar c, Lane to)
        {
            // buses stay on the main roads where they can
            return c.bus && !to.major ? to.weight * 0.15f : to.weight;
        }

        void BeginConnector(TrafficCar c, float over)
        {
            var from = lanes[c.lane];
            var to = lanes[c.next];
            Vector3 p0 = from.pts[from.pts.Length - 1], p3 = to.pts[0];
            float d = Vector3.Distance(p0, p3);
            if (d < 0.3f) { EnterLane(c, c.next, over); return; }
            float k = Mathf.Clamp(d * 0.4f, 0.3f, 12f);
            if (Vector3.Dot(from.endDir, to.startDir) < -0.5f) k = Mathf.Max(k, 4.5f); // U-turn: swing out
            Vector3 p1 = p0 + from.endDir * k, p2 = p3 - to.startDir * k;
            var cp = c.connPts;
            var cc = c.connCum;
            for (int i = 0; i < ConnPoints; i++)
            {
                float t = i / (float)(ConnPoints - 1), u = 1f - t;
                cp[i] = p0 * (u * u * u) + p1 * (3f * u * u * t) + p2 * (3f * u * t * t) + p3 * (t * t * t);
                cc[i] = i == 0 ? 0f : cc[i - 1] + Vector3.Distance(cp[i - 1], cp[i]);
            }
            c.connSpeed = Mathf.Max(c.turnSpeed, 2f);
            c.lane = c.next;
            c.onConn = true;
            c.pts = cp;
            c.cum = cc;
            c.total = cc[ConnPoints - 1];
            c.dist = over;
            c.seg = 0;
        }

        /// <summary>The car left the map: put it on a free road that enters the map.</summary>
        bool Reenter(TrafficCar c)
        {
            var pool = entryLanes;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                int li = pool.Count > 0 ? pool[rng.Next(pool.Count)] : rng.Next(lanes.Count);
                var ln = lanes[li];
                if (ln.hidden || (c.bus && !ln.major && attempt < 4)) continue;
                if (!IsFree(ln.pts[0], 18f, c)) continue;
                EnterLane(c, li, 0f);
                c.speed = Mathf.Min(ln.speed * c.factor, ln.vcap[0]) * 0.8f;
                c.snap = true;
                return true;
            }
            return false;
        }

        void Advance(TrafficCar c, float ds)
        {
            if (ds <= 0f) return;
            c.dist += ds;
            for (int guard = 0; guard < 4 && c.dist >= c.total; guard++)
            {
                float over = c.dist - c.total;
                if (c.onConn) EnterLane(c, c.lane, over);
                else if (c.next >= 0) BeginConnector(c, over);
                else if (!Reenter(c))
                {
                    // no free entry right now: wait at the edge and try again shortly
                    c.dist = c.total - 0.05f;
                    c.speed = 0f;
                    c.hold = 0.5f;
                    break;
                }
            }
            Locate(c, ds);
        }

        void Locate(TrafficCar c, float ds)
        {
            var pts = c.pts;
            var cum = c.cum;
            int last = pts.Length - 2;
            int s = c.seg > last ? last : c.seg;
            while (s < last && cum[s + 1] <= c.dist) s++;
            c.seg = s;
            float len = cum[s + 1] - cum[s];
            float t = len > 1e-5f ? Mathf.Clamp01((c.dist - cum[s]) / len) : 0f;
            Vector3 a = pts[s], b = pts[s + 1];
            c.pos = a + (b - a) * t;

            Vector3 d = b - a;
            float m = d.magnitude;
            if (m > 1e-4f)
            {
                d /= m;
                if (c.snap) c.fwd = d;
                else
                {
                    // the heading follows the path over a short distance instead of snapping at every point
                    Vector3 f = c.fwd + (d - c.fwd) * (1f - Mathf.Exp(-ds / SteerDist));
                    float fm = f.magnitude;
                    c.fwd = fm > 1e-4f ? f / fm : d;
                }
            }
            c.rot = Quaternion.LookRotation(c.fwd, Vector3.up);
        }

        void Apply(TrafficCar c, bool physics)
        {
            bool hide = lanes[c.lane].hidden;
            if (hide != c.hidden)
            {
                c.hidden = hide;
                c.rend.enabled = !hide;
                c.col.enabled = !hide;
            }
            if (c.snap || !physics)
            {
                c.tr.SetPositionAndRotation(c.pos, c.rot);
                c.snap = false;
            }
            else
            {
                c.body.MovePosition(c.pos);
                c.body.MoveRotation(c.rot);
            }
        }

        static float BrakeTo(float v, float d)
        {
            return Mathf.Sqrt(v * v + 2f * Decel * Mathf.Max(d, 0f));
        }

        void UpdateSpeed(TrafficCar c, int index, float dt, float now, bool hasFocus, Vector3 focusPos)
        {
            var ln = lanes[c.lane];
            float limit = ln.speed * c.factor;
            float left = c.total - c.dist;
            if (c.onConn)
            {
                limit = Mathf.Min(limit, c.connSpeed);
                limit = Mathf.Min(limit, BrakeTo(ln.vcap[0], left));
            }
            else
            {
                int s1 = c.seg + 1;
                limit = Mathf.Min(limit, BrakeTo(ln.vcap[s1], ln.cum[s1] - c.dist));
                limit = Mathf.Min(limit, BrakeTo(c.turnSpeed, left));
            }

            Vector3 p = c.pos;
            float fx = c.fwd.x, fz = c.fwd.z;
            float look = c.halfLen + 14f + c.speed * c.speed / (2f * Decel);

            // car ahead: anything in a 4 m wide corridor in front that is not oncoming
            if (now >= c.ignoreUntil)
            {
                float gap = float.MaxValue, lead = 0f;
                var all = cars;
                for (int j = 0; j < all.Length; j++)
                {
                    if (j == index) continue;
                    var o = all[j];
                    float dx = o.pos.x - p.x, dz = o.pos.z - p.z;
                    float f = dx * fx + dz * fz;
                    if (f <= 0f || f > look) continue;
                    float lat = dx * fz - dz * fx;
                    if (lat > 2f || lat < -2f) continue;
                    float dy = o.pos.y - p.y;
                    if (dy > 4f || dy < -4f) continue;
                    float along = o.fwd.x * fx + o.fwd.z * fz;
                    if (along < -0.5f) continue;
                    float g = f - c.halfLen - o.halfLen;
                    if (g < gap) { gap = g; lead = along > 0f ? o.speed * along : 0f; }
                }
                if (gap < float.MaxValue)
                {
                    float room = gap - MinGap;
                    limit = Mathf.Min(limit, room > 0f ? BrakeTo(lead, room) : Mathf.Max(0f, lead - 1f));
                    if (room < 0.5f && c.speed < 0.3f)
                    {
                        // two cars blocking each other at a junction: after a while one just goes
                        c.blocked += dt;
                        if (c.blocked > 6f) { c.blocked = 0f; c.ignoreUntil = now + 3f; }
                    }
                    else c.blocked = 0f;
                }
                else c.blocked = 0f;
            }

            // the drone sitting or hovering low on the road
            if (c.near && hasFocus)
            {
                float dx = focusPos.x - p.x, dz = focusPos.z - p.z, dy = focusPos.y - p.y;
                float f = dx * fx + dz * fz;
                float lat = dx * fz - dz * fx;
                if (f > 0f && f < look && lat < 1.3f && lat > -1.3f && dy > -1f && dy < 2.5f)
                    limit = Mathf.Min(limit, BrakeTo(0f, f - c.halfLen - 2f));
            }

            if (c.stop > 0f) { c.stop -= dt; limit = 0f; }
            if (c.hold > 0f) { c.hold -= dt; limit = 0f; }

            if (c.speed < limit) c.speed = Mathf.Min(limit, c.speed + (c.bus ? 1.2f : 2f) * dt);
            else c.speed = Mathf.Max(limit, c.speed - Brake * dt);
        }

        void Update()
        {
            if (cars == null || cars.Length == 0) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;
            float now = Time.time;

            if (focus == null && now >= nextFocusSearch)
            {
                nextFocusSearch = now + 1f;
                var quad = FindAnyObjectByType<QuadController>();
                if (quad != null) focus = quad.transform;
            }
            bool hasFocus = focus != null;
            Vector3 fp = hasFocus ? focus.position : Vector3.zero;

            nearCars.Clear();
            for (int i = 0; i < cars.Length; i++)
            {
                var c = cars[i];
                UpdateSpeed(c, i, dt, now, hasFocus, fp);
                if (!c.near)
                {
                    // far from the drone: one step per frame, straight to the transform
                    Advance(c, c.speed * dt);
                    Apply(c, false);
                }
                bool near = false;
                if (hasFocus)
                {
                    float r = c.near ? NearOut : NearIn;
                    near = (c.pos - fp).sqrMagnitude < r * r;
                }
                c.near = near;
                if (near) nearCars.Add(c);
            }
        }

        void FixedUpdate()
        {
            // only cars near the drone (usually none or a handful) are stepped at the physics rate
            int n = nearCars.Count;
            if (n == 0) return;
            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < n; i++)
            {
                var c = nearCars[i];
                if (c == null || c.speed <= 0f) continue;
                Advance(c, c.speed * dt);
                Apply(c, true);
            }
        }

        // ------------------------------------------------------------------ visuals

        void EnsureMaterials()
        {
            if (paints == null || paints.Length == 0)
            {
                paints = new Material[PaintColours.Length];
                for (int i = 0; i < paints.Length; i++) paints[i] = MakeMaterial(PaintColours[i], PaintSmoothness, PaintMetallic);
            }
            else
            {
                for (int i = 0; i < paints.Length; i++)
                    if (paints[i] == null) paints[i] = MakeMaterial(PaintColours[i % PaintColours.Length], PaintSmoothness, PaintMetallic);
            }
            if (busPaint == null) busPaint = MakeMaterial(BusColour, 0.6f);
            if (glass == null) glass = MakeMaterial(GlassColour, GlassSmoothness, GlassMetallic);
            if (tyre == null) tyre = MakeMaterial(TyreColour, 0.2f);
        }

        /// <summary>Car paint is glossy and slightly metallic, glass mirrors the sky.</summary>
        public const float PaintSmoothness = 0.86f, PaintMetallic = 0.25f, GlassSmoothness = 0.95f, GlassMetallic = 0.9f;

        internal static Material MakeMaterial(Color colour, float smoothness, float metallic = 0f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) return null;
            var m = new Material(shader) { enableInstancing = true };
            m.SetColor("_BaseColor", colour);
            m.SetColor("_Color", colour);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        /// <summary>
        /// One mesh per car type with three sub-meshes: paint, glass, tyres. Origin on the road under the
        /// middle of the car, +z is forward. style: 0 hatchback, 1 saloon, 2 van, 3 bus.
        /// </summary>
        /// <summary>The traffic's car models (0 small car, 1 saloon, 2 van), for the parked cars.</summary>
        internal static CarType ParkedModel(int type) => type switch
        {
            0 => CarMesh("Kleinwagen", 3.9f, 1.74f, 1.46f, 0),
            1 => CarMesh("Limousine", 4.65f, 1.82f, 1.44f, 1),
            _ => CarMesh("Transporter", 5.3f, 1.98f, 2.2f, 2),
        };

        internal static CarType CarMesh(string name, float length, float width, float height, int style)
        {
            var v = new List<Vector3>(512);
            var nrm = new List<Vector3>(512);
            var tris = new[] { new List<int>(256), new List<int>(256), new List<int>(512) };
            float hl = length * 0.5f, hw = width * 0.5f;
            float wheelR = style == 3 ? 0.48f : style == 2 ? 0.35f : 0.31f;
            float wheelW = style == 3 ? 0.3f : 0.22f;
            float floor = wheelR * 0.75f;
            float axleF, axleR;

            switch (style)
            {
                case 0: // hatchback: short bonnet, cabin to the tail
                {
                    float belt = 0.86f, roof = height - 0.05f;
                    Box(v, nrm, tris[0], -hl, hl, floor, belt, hw, 0.12f, 0.06f, 0.02f);
                    Box(v, nrm, tris[1], -hl + 0.12f, hl - 1.05f, belt, roof, hw - 0.04f, 0.75f, 0.35f, 0.14f);
                    Box(v, nrm, tris[0], -hl + 0.45f, hl - 1.78f, roof, height, hw - 0.17f, 0.05f, 0.05f, 0.03f);
                    axleF = hl - 0.78f; axleR = -hl + 0.7f;
                    break;
                }
                case 1: // saloon: bonnet, cabin, boot
                {
                    float belt = 0.84f, roof = height - 0.05f;
                    Box(v, nrm, tris[0], -hl, hl, floor, belt, hw, 0.14f, 0.1f, 0.02f);
                    Box(v, nrm, tris[1], -hl + 0.85f, hl - 1.3f, belt, roof, hw - 0.04f, 0.8f, 0.7f, 0.15f);
                    Box(v, nrm, tris[0], -hl + 1.53f, hl - 2.08f, roof, height, hw - 0.18f, 0.05f, 0.05f, 0.03f);
                    axleF = hl - 0.9f; axleR = -hl + 0.95f;
                    break;
                }
                case 2: // panel van: closed cargo box, glazed cab
                {
                    float belt = 1.12f, roof = height - 0.06f;
                    Box(v, nrm, tris[0], -hl, hl, floor, belt, hw, 0.1f, 0.02f, 0.01f);
                    Box(v, nrm, tris[0], -hl, hl - 1.9f, belt, height, hw, 0.02f, 0.04f, 0.05f);
                    Box(v, nrm, tris[1], hl - 1.9f, hl - 0.75f, belt, roof, hw - 0.03f, 0.6f, 0f, 0.08f);
                    Box(v, nrm, tris[0], hl - 1.9f, hl - 1.33f, roof, height, hw - 0.1f, 0.04f, 0f, 0.02f);
                    axleF = hl - 0.95f; axleR = -hl + 1.2f;
                    break;
                }
                default: // city bus
                {
                    float belt = 1.3f, roof = 2.55f;
                    Box(v, nrm, tris[0], -hl, hl, floor, belt, hw, 0.03f, 0.03f, 0f);
                    Box(v, nrm, tris[1], -hl + 0.03f, hl - 0.03f, belt, roof, hw - 0.02f, 0.12f, 0.03f, 0.03f);
                    Box(v, nrm, tris[0], -hl + 0.04f, hl - 0.13f, roof, height, hw - 0.04f, 0.08f, 0.04f, 0.1f);
                    axleF = hl - 2.7f; axleR = -hl + 3.4f;
                    break;
                }
            }

            Details(v, nrm, tris, hl, hw, floor, style, height);

            float wx = hw - wheelW * 0.5f + 0.02f;
            Wheel(v, nrm, tris[2], new Vector3(wx, wheelR, axleF), wheelR, wheelW);
            Wheel(v, nrm, tris[2], new Vector3(-wx, wheelR, axleF), wheelR, wheelW);
            Wheel(v, nrm, tris[2], new Vector3(wx, wheelR, axleR), wheelR, wheelW);
            Wheel(v, nrm, tris[2], new Vector3(-wx, wheelR, axleR), wheelR, wheelW);

            var mesh = new Mesh { name = name };
            mesh.SetVertices(v);
            mesh.SetNormals(nrm);
            mesh.subMeshCount = 3;
            for (int i = 0; i < 3; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateBounds();
            return new CarType { mesh = mesh, width = width, height = height, length = length };
        }

        /// <summary>
        /// Bumpers, sills, grille and lights in dark plastic or glass, door pillars and mirrors in the paint: the bits
        /// that make a box read as a car from a few metres away. Submeshes: 0 paint, 1 glass, 2 rubber and plastic.
        /// </summary>
        static void Details(List<Vector3> v, List<Vector3> nrm, List<int>[] tris, float hl, float hw, float floor, int style, float height)
        {
            bool bus = style == 3;
            float bumperTop = floor + (bus ? 0.45f : 0.3f);
            // bumpers, a little proud of the body, and the dark sills between the wheels
            Box(v, nrm, tris[2], hl - 0.05f, hl + 0.05f, floor - 0.02f, bumperTop, hw + 0.01f, 0f, 0f, 0f);
            Box(v, nrm, tris[2], -hl - 0.05f, -hl + 0.05f, floor - 0.02f, bumperTop, hw + 0.01f, 0f, 0f, 0f);
            Box(v, nrm, tris[2], -hl + 0.5f, hl - 0.5f, floor - 0.02f, floor + 0.12f, hw + 0.015f, 0f, 0f, 0f);
            // head and tail lights: glass at the corners, a dark grille between the headlights
            float lampY0 = bumperTop + 0.06f, lampY1 = bumperTop + (bus ? 0.3f : 0.2f);
            foreach (float side in new[] { -1f, 1f })
            {
                float x0 = side * (hw - 0.06f), x1 = side * (hw - (bus ? 0.4f : 0.36f));
                float a = Mathf.Min(x0, x1), b = Mathf.Max(x0, x1);
                BoxX(v, nrm, tris[1], a, b, lampY0, lampY1, hl - 0.02f, hl + 0.02f);
                BoxX(v, nrm, tris[1], a, b, lampY0, lampY1, -hl - 0.02f, -hl + 0.02f);
            }
            BoxX(v, nrm, tris[2], -(hw - 0.42f), hw - 0.42f, lampY0, lampY1 - 0.02f, hl - 0.015f, hl + 0.025f);
            if (bus) return;
            // door pillars across the glass house and mirrors at the front of the side windows
            float belt = style == 2 ? 1.12f : style == 0 ? 0.86f : 0.84f;
            float roof = height - 0.06f;
            float bZ = style == 0 ? 0.05f : style == 1 ? -0.05f : hl - 1.9f;
            Box(v, nrm, tris[0], bZ - 0.06f, bZ + 0.06f, belt, roof, hw - 0.01f, 0f, 0f, 0.13f);
            float mirrorZ = style == 2 ? hl - 1.05f : style == 0 ? hl - 1.15f : hl - 1.45f;
            foreach (float side in new[] { -1f, 1f })
            {
                float a = side > 0 ? hw - 0.02f : -hw - 0.14f, b = a + 0.16f;
                BoxX(v, nrm, tris[0], a, b, belt + 0.02f, belt + 0.16f, mirrorZ - 0.09f, mirrorZ + 0.09f);
            }
        }

        /// <summary>Plain box between x0..x1, y0..y1, z0..z1.</summary>
        static void BoxX(List<Vector3> v, List<Vector3> nrm, List<int> tris, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            float cx = (x0 + x1) * 0.5f, hw = (x1 - x0) * 0.5f;
            int start = v.Count;
            Box(v, nrm, tris, z0, z1, y0, y1, hw, 0f, 0f, 0f);
            for (int i = start; i < v.Count; i++) v[i] += new Vector3(cx, 0f, 0f);
        }

        /// <summary>Box whose top face can be pulled in at the front, at the back and on the sides.</summary>
        static void Box(List<Vector3> v, List<Vector3> nrm, List<int> tris, float z0, float z1, float y0, float y1,
            float halfW, float topFront, float topBack, float topSide)
        {
            float tw = halfW - topSide;
            Vector3 a = new Vector3(-halfW, y0, z0), b = new Vector3(halfW, y0, z0);
            Vector3 c = new Vector3(halfW, y0, z1), d = new Vector3(-halfW, y0, z1);
            Vector3 e = new Vector3(-tw, y1, z0 + topBack), f = new Vector3(tw, y1, z0 + topBack);
            Vector3 g = new Vector3(tw, y1, z1 - topFront), h = new Vector3(-tw, y1, z1 - topFront);
            Vector3 mid = (a + b + c + d + e + f + g + h) / 8f;
            Quad(v, nrm, tris, a, b, c, d, mid); // bottom
            Quad(v, nrm, tris, e, f, g, h, mid); // top
            Quad(v, nrm, tris, a, b, f, e, mid); // back
            Quad(v, nrm, tris, d, c, g, h, mid); // front
            Quad(v, nrm, tris, a, d, h, e, mid); // left
            Quad(v, nrm, tris, b, c, g, f, mid); // right
        }

        /// <summary>Flat-shaded quad, wound so that it faces away from <paramref name="inside"/>.</summary>
        static void Quad(List<Vector3> v, List<Vector3> nrm, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            // Unity front faces are clockwise: the normal is cross(b - a, c - a)
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(c - a, d - a);
            n = n.normalized;
            if (Vector3.Dot(n, (a + b + c + d) * 0.25f - inside) < 0f)
            {
                Vector3 t = b; b = d; d = t;
                n = -n;
            }
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            nrm.Add(n); nrm.Add(n); nrm.Add(n); nrm.Add(n);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        /// <summary>Ten-sided cylinder with its axis along x.</summary>
        static void Wheel(List<Vector3> v, List<Vector3> nrm, List<int> tris, Vector3 centre, float radius, float width)
        {
            const int sides = 10;
            float hx = width * 0.5f;
            for (int k = 0; k < sides; k++)
            {
                float a0 = k * Mathf.PI * 2f / sides, a1 = (k + 1) * Mathf.PI * 2f / sides;
                Vector3 r0 = new Vector3(0f, Mathf.Cos(a0), Mathf.Sin(a0)) * radius;
                Vector3 r1 = new Vector3(0f, Mathf.Cos(a1), Mathf.Sin(a1)) * radius;
                Vector3 left = new Vector3(-hx, 0f, 0f), right = new Vector3(hx, 0f, 0f);
                // tread
                Quad(v, nrm, tris, centre + left + r0, centre + right + r0, centre + right + r1, centre + left + r1, centre);
                // side walls: thin triangles to the hub, as degenerate quads
                Quad(v, nrm, tris, centre + left, centre + left + r0, centre + left + r1, centre + left, centre);
                Quad(v, nrm, tris, centre + right, centre + right + r0, centre + right + r1, centre + right, centre);
            }
        }
    }
}
