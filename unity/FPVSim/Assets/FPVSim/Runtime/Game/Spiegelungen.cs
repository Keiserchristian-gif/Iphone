using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FPVSim.Game
{
    /// <summary>
    /// Local reflections ("Spiegelungen", Grafik 2): a dozen reflection probes over the squares of the old town, the
    /// Deutsches Eck, the Rhine promenade and the Rhine itself. Each sees the city around it (box projected, so a
    /// window reflects the facade across the square and not the open sky, the river the trees and walls of its
    /// banks) and is drawn once when the map is loaded and again when day turns to night. Everywhere else the sky
    /// probe of Look (sky only) stays. Cube size per graphics level (Quality: Balanced 64, High 128, Ultra and Cinematic 256, 0 off).
    /// </summary>
    public static class Spiegelungen
    {
        struct Place
        {
            public string name; public Vector3 at, size;
            // at: x/z in Unity metres, y above the terrain; size: the box the probe stands for (box projection)
            public Place(string n, float x, float y, float z, float sx, float sy, float sz) { name = n; at = new Vector3(x, y, z); size = new Vector3(sx, sy, sz); }
        }

        // places from the photo views (PhotoTour.cs); the boxes reach from below the ground to above the eaves
        static readonly Place[] Places =
        {
            new Place("Deutsches Eck",        -15f, 6f,   -5f,  130f, 60f, 120f),
            new Place("Rheinanlagen",         -45f, 5f, -210f,   90f, 40f, 200f),
            new Place("Kastorhof",           -185f, 6f, -230f,  100f, 50f,  90f),
            new Place("Kornpfortstraße",     -620f, 5f, -360f,   70f, 40f, 110f),
            new Place("Florinsmarkt",        -650f, 6f, -245f,   80f, 40f,  80f),
            new Place("Gemüsemarkt",         -745f, 5f, -345f,   80f, 40f,  90f),
            new Place("Münzplatz",           -850f, 6f, -340f,   80f, 40f,  80f),
            new Place("Am Plan",             -815f, 6f, -455f,   90f, 40f,  80f),
            new Place("Jesuitenplatz",       -545f, 6f, -515f,  100f, 40f,  90f),
            new Place("Firmungstraße",       -500f, 5f, -445f,  110f, 40f,  60f),
            new Place("Löhrstraße Kreuzung", -715f, 6f, -610f,  140f, 40f, 110f),
            new Place("Rhein",                150f, 8f, -250f,  360f, 90f, 700f),
        };

        static readonly List<ReflectionProbe> probes = new List<ReflectionProbe>();
        static GameObject root;
        static int resolution = -1;
        static int nextToRender = -1;

        /// <summary>Sets the cube size (0 = no local probes). Builds them on the first call in Koblenz.</summary>
        public static void Apply(int res)
        {
            if (!Application.isPlaying) return;
            bool city = SceneManager.GetActiveScene().name == "Koblenz";
            if (!city || res <= 0)
            {
                if (root != null) Object.Destroy(root);
                root = null; probes.Clear(); resolution = 0;
                return;
            }
            if (root != null && res == resolution) return;
            if (root == null) Build();
            resolution = res;
            foreach (var p in probes) p.resolution = res;
            RenderAll();
        }

        static void Build()
        {
            probes.Clear();       // a scene change destroyed the old ones
            root = new GameObject("Spiegelungen (Grafik 2)");
            var terrain = Terrain.activeTerrain;
            foreach (var pl in Places)
            {
                var pos = pl.at;
                float g = terrain != null ? terrain.SampleHeight(pos) + terrain.transform.position.y : 0f;
                pos.y += g;
                var go = new GameObject("Spiegelung " + pl.name);
                go.transform.SetParent(root.transform, false);
                go.transform.position = pos;
                var p = go.AddComponent<ReflectionProbe>();
                p.mode = ReflectionProbeMode.Realtime;
                p.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                p.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                p.boxProjection = true;
                p.size = pl.size;
                // the box from 2 m below the ground up: the ground's own reflection comes from the same probe
                p.center = new Vector3(0f, pl.size.y * 0.5f - pl.at.y - 2f, 0f);
                p.blendDistance = 12f;
                p.importance = 1;          // over the sky probe (importance 0)
                p.hdr = true;
                p.nearClipPlane = 0.3f;
                p.farClipPlane = 2500f;
                p.shadowDistance = 80f;
                p.cullingMask = ~(1 << 2);  // not the drone (layer 2, Ignore Raycast)
                p.clearFlags = ReflectionProbeClearFlags.Skybox;
                p.intensity = 1f;
                probes.Add(p);
            }
        }

        /// <summary>All probes at once (map loaded, level changed): one long frame, hidden by the loading.</summary>
        static void RenderAll()
        {
            foreach (var p in probes) if (p != null) p.RenderProbe();
            nextToRender = -1;
        }

        /// <summary>Day and night: the probes are drawn again, one per frame (Tick), so the switch does not stall.</summary>
        public static void Refresh()
        {
            if (probes.Count == 0) return;
            nextToRender = 0;
        }

        /// <summary>Called once per frame (Quality.WatchScreen).</summary>
        public static void Tick()
        {
            if (nextToRender < 0) return;
            if (nextToRender >= probes.Count) { nextToRender = -1; return; }
            var p = probes[nextToRender++];
            if (p != null) p.RenderProbe();
        }

        /// <summary>For the benchmark report: probes and their cube size.</summary>
        public static string Info => probes.Count > 0 ? $"{probes.Count} x {resolution}" : "aus";
    }
}
