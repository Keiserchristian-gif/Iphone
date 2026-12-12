using System;
using System.IO;
using FPVSim.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPVSim.Game
{
    /// <summary>
    /// The start points of the open map: loaded from and saved to a JSON file per map, resolved to a spot on firm ground
    /// (not in water, not inside a building), and a discreet marker in the picture while the pilot chooses.
    /// </summary>
    public sealed class StartPointManager
    {
        public string Map { get; private set; } = "";
        public StartPointList List { get; private set; }
        Transform sceneSpawn;
        const int DroneLayer = 2;

        public static string FileFor(string map) => Path.Combine(Application.persistentDataPath, "startpoints_" + map + ".json");

        public void Load(Transform scenePad, Vector3 fallback)
        {
            sceneSpawn = scenePad;
            Map = SceneManager.GetActiveScene().name;
            List = null;
            try
            {
                string f = FileFor(Map);
                if (File.Exists(f)) List = StartPointList.FromJson(File.ReadAllText(f), Map);
                // a file from before an update: it gets the built-in points it lacks (the playgrounds), the pilot's own stay as they are
                if (List != null && List.fileVersion < StartPointList.DefaultsVersion)
                {
                    int added = List.AddMissingDefaults(StartPointList.CreateDefaults(Map, null));
                    if (added > 0) Debug.Log($"FPV Sim: {added} neue Startpunkte ergänzt");
                }
            }
            catch (Exception e) { Debug.LogWarning("FPV Sim: Startpunkte nicht lesbar: " + e.Message); }
            if (List == null) List = StartPointList.CreateDefaults(Map, SceneStart(fallback));
        }

        StartPoint SceneStart(Vector3 fallback)
        {
            var p = sceneSpawn != null ? sceneSpawn.position : fallback;
            float yaw = sceneSpawn != null ? sceneSpawn.eulerAngles.y : 0f;
            return new StartPoint { name = Map == "Koblenz" ? "Bisheriger Start" : "Testwiese Start", x = p.x, y = p.y, z = p.z, hasY = true, trusted = true, yaw = yaw };
        }

        public void Save()
        {
            try { Directory.CreateDirectory(Application.persistentDataPath); File.WriteAllText(FileFor(Map), List.ToJson()); }
            catch (Exception e) { Debug.LogWarning("FPV Sim: Startpunkte nicht gespeichert: " + e.Message); }
        }

        public void ResetAll(Vector3 fallback)
        {
            List = StartPointList.CreateDefaults(Map, SceneStart(fallback));
            Save();
        }

        // ---- ground ----

        static readonly int Mask = ~(1 << DroneLayer);

        /// <summary>Height of the ground at x/z: for points with a stored height the surface just below it, otherwise street or terrain.</summary>
        static float GroundAt(float x, float z, StartPoint p)
        {
            if (p != null && p.hasY)
            {
                if (Physics.Raycast(new Vector3(x, p.y + 1.5f, z), Vector3.down, out var h, 8f, Mask, QueryTriggerInteraction.Ignore)) return h.point.y;
                return p.y;
            }
            GroundProbe.SurfaceHeight(x, z, false, out float y);
            return y;
        }

        static float WaterLevel()
        {
            var go = GameObject.Find("Rhein und Mosel");
            var r = go != null ? go.GetComponent<Renderer>() : null;
            return r != null ? r.bounds.max.y : float.NaN;
        }

        static Vector3 BoxHalf(QuadSpec s)
        {
            float span = s.frame.motorOffsetX * 2f + s.prop.diameter, depth = s.frame.motorOffsetZ * 2f + s.prop.diameter;
            return new Vector3(span * 0.5f, s.frame.height * 0.5f + 0.01f, depth * 0.5f);
        }

        static bool Inside(float x, float z, float ground, float lift, Vector3 half) =>
            Physics.CheckBox(new Vector3(x, ground + 0.08f + lift + half.y, z), half, Quaternion.identity, Mask, QueryTriggerInteraction.Ignore);

        /// <summary>Is the spot at x/z fit to start from? y gets the ground height there.</summary>
        public SpawnVerdict Judge(float x, float z, StartPoint p, QuadSpec spec, float lift, out float ground)
        {
            ground = GroundAt(x, z, p);
            float water = WaterLevel();
            return SpawnCheck.Judge(ground, water, Inside(x, z, ground, lift, BoxHalf(spec)));
        }

        /// <summary>Where and how the drone stands at a start point. Points the pilot set (or the scene's own) are used as they are;
        /// the built-in ones are moved to the nearest free spot when their place is water or inside a building. note says what was done.</summary>
        public void Resolve(StartPoint p, QuadSpec spec, out Vector3 pos, out Quaternion rot, out string note)
        {
            note = "";
            float x = p.x, z = p.z, ground;
            if (!p.trusted)
            {
                float gx = x, gz = z, g = 0f;
                SpawnVerdict first;
                bool found = SpawnCheck.FindNearest(x, z, (cx, cz) => Judge(cx, cz, p, spec, p.height, out g), 1f, 15f, out gx, out gz, out first);
                if (found)
                {
                    if (first != SpawnVerdict.Ok) note = (first == SpawnVerdict.Water ? "Startpunkt lag im Wasser" : "Startpunkt lag in einem Gebäude") + ", nächste freie Stelle genommen";
                    x = gx; z = gz;
                }
                else note = "Kein freier Platz in der Nähe, Startpunkt unverändert";
            }
            ground = GroundAt(x, z, p);
            pos = new Vector3(x, ground + spec.frame.height * 0.5f + 0.03f + p.height, z);
            rot = Quaternion.Euler(0f, p.yaw, 0f);
        }

        /// <summary>Makes a new start point where the drone is (when the place is firm ground) and says what happened.</summary>
        public bool SetHere(QuadController quad, out string message)
        {
            var t = quad.transform;
            var spec = quad.Spec;
            var p = t.position;
            // the ground under the drone: the surface just below it
            float ground = p.y - spec.frame.height * 0.5f;
            if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var hit, 40f, Mask, QueryTriggerInteraction.Ignore)) ground = hit.point.y;
            else { message = "Hier ist kein fester Boden unter der Drohne. Startpunkt nicht gespeichert."; return false; }
            float water = WaterLevel();
            if (!float.IsNaN(water) && ground < water - 0.05f) { message = "Hier ist Wasser. Startpunkt nicht gespeichert."; return false; }
            float height = Mathf.Max(0f, p.y - spec.frame.height * 0.5f - 0.03f - ground);
            if (height > 0.5f) height = 0f;      // in the air: the start is on the ground below, nose as now
            var fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(t.up, Vector3.up);
            float yaw = fwd.sqrMagnitude < 0.01f ? 0f : Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            var np = List.Add(p.x, ground, p.z, yaw, height);
            if (Inside(p.x, p.z, ground, 0f, BoxHalf(spec)))
            {
                List.points.Remove(np);
                message = "Hier ist ein Hindernis oder ein Gebäude. Startpunkt nicht gespeichert.";
                return false;
            }
            List.SetActive(List.points.Count - 1);
            Save();
            ShowMarker(new Vector3(p.x, ground, p.z), np.name, 5f);
            message = "Startpunkt '" + np.name + "' gespeichert";
            return true;
        }

        // ---- marker ----

        Vector3 markerPos; string markerName = ""; float markerUntil;
        public bool MarkerHeld;      // the menu page is open: the marker stays

        public void ShowMarker(Vector3 groundPos, string name, float seconds)
        {
            markerPos = groundPos; markerName = name; markerUntil = Time.unscaledTime + seconds;
        }

        /// <summary>Marker at the active point (when selecting).</summary>
        public void ShowActiveMarker(QuadSpec spec, float seconds)
        {
            var p = List.Active;
            if (p == null) return;
            Resolve(p, spec, out var pos, out _, out _);
            ShowMarker(new Vector3(pos.x, pos.y - spec.frame.height * 0.5f - 0.03f - p.height, pos.z), p.name, seconds);
        }

        static GUIStyle label;

        public void DrawMarker(Camera cam)
        {
            if (cam == null || Event.current.type != EventType.Repaint) return;
            if (!MarkerHeld && Time.unscaledTime > markerUntil) return;
            var top = markerPos + Vector3.up * 3f;
            var sp = cam.WorldToScreenPoint(markerPos);
            var st = cam.WorldToScreenPoint(top);
            if (sp.z < 0.5f) return;
            float x = sp.x, y = Screen.height - sp.y, ty = Screen.height - st.y;
            if (x < -50 || x > Screen.width + 50 || y < -50 || y > Screen.height + 50) return;
            var s = MenuStyle.Get();
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f);
            var old = GUI.color;
            GUI.color = new Color(MenuStyle.Accent.r, MenuStyle.Accent.g, MenuStyle.Accent.b, 0.85f * pulse);
            float arm = 20f, gap = 6f, th = 3f;
            GUI.DrawTexture(new Rect(x - arm - gap, y - th / 2, arm, th), s.WhiteTex);
            GUI.DrawTexture(new Rect(x + gap, y - th / 2, arm, th), s.WhiteTex);
            GUI.DrawTexture(new Rect(x - th / 2, y - arm - gap, th, arm), s.WhiteTex);
            GUI.DrawTexture(new Rect(x - th / 2, y + gap, th, arm), s.WhiteTex);
            GUI.color = new Color(MenuStyle.Accent.r, MenuStyle.Accent.g, MenuStyle.Accent.b, 0.45f * pulse);
            if (ty < y - 4f) GUI.DrawTexture(new Rect(x - 0.5f, ty, 1f, y - ty - arm - gap), s.WhiteTex);   // thin line up, so it is found from afar
            GUI.color = old;
            if (label == null) label = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            label.normal.textColor = new Color(0, 0, 0, 0.8f);
            GUI.Label(new Rect(x + arm + gap + 7, y - 11, 320, 22), markerName, label);
            label.normal.textColor = Color.white;
            GUI.Label(new Rect(x + arm + gap + 6, y - 12, 320, 22), markerName, label);
        }
    }
}
