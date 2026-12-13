using System;
using System.Collections.Generic;
using FPVSim.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPVSim.Game
{
    /// <summary>Where the flying drone is, for the map page: position, heading (0 = north, clockwise), height above the ground.</summary>
    public struct PlayerPose { public bool valid; public float x, y, z, yaw, agl; }

    /// <summary>
    /// The page "Karte": a plan of the whole map (Koblenz) or a sketch of the meadow, zoom with the wheel, drag to pan, the drone as an
    /// arrow, categories to switch on and off, a list of places with texts and "Dorthin starten". Everything is drawn only while the
    /// page is open; the pictures are loaded once. Data: Textures/Karte/Resources (tools/citypipeline/minimap.py, karte_data.py).
    /// </summary>
    public sealed partial class SettingsMenu
    {
        /// <summary>The live pose of the drone (set by SimManager); also read while the menu is open.</summary>
        public Func<PlayerPose> playerPose;
        /// <summary>Puts the drone at a start point through the start point system (set by SimManager); the name is for the message.</summary>
        public Action<StartPoint, string> startAtMapPlace;

        MapPage mapPage;
        bool photoMap;     // photo mode: the page state is not remembered

        void SecMapPage(Rect r)
        {
            if (mapPage == null) mapPage = new MapPage(this);
            mapPage.Draw(r);
        }

        /// <summary>Photo mode only: the state of the map page. cats = comma separated category ids (null = all).</summary>
        public void PhotoMap(float zoom, float x, float z, string select, string cats, bool aerial, bool names, bool whole)
        {
            photoMap = true;
            if (mapPage == null) mapPage = new MapPage(this);
            mapPage.Photo(zoom, x, z, select, cats, aerial, names, whole);
        }

        sealed class MapPage
        {
            readonly SettingsMenu m;
            MenuStyle S => m.S;

            // data of the open map
            MapData data;
            string dataScene = "";
            MapView view;
            bool[] catOn;
            bool names = true, aerial;
            readonly List<MapEntry> all = new List<MapEntry>();
            readonly List<MapEntry> startEntries = new List<MapEntry>();
            int startSig = int.MinValue;
            List<int> order = new List<int>();       // all[] in list order
            float[] labelW;
            int selected = -1, hover = -1;
            Vector2 listScroll, detailScroll;
            float selectedAt = -100f;
            readonly List<Rect> taken = new List<Rect>();
            Meadow meadow;

            // pictures and glyphs: built or loaded once
            static Texture2D texStyle, texAerial;
            static Texture2D[] glyphFill, glyphOutline;
            static GUIStyle swOn, swOff;
            static Texture2D arrowFill, arrowOutline, ringTex, trackOn, trackOff, knob;
            static GUIStyle stLabel, stSmall, stName, stText, stHint, stRow, stRowOn, stRowWrap, stRowWrapOn, stCount, stMap;
            static readonly string[] Shapes = { "kreis", "stern", "dreieck", "quadrat", "raute" };

            public MapPage(SettingsMenu menu) { m = menu; }

            // ---------------------------------------------------------------- data

            static MapData CityData()
            {
                if (cityTried) return cityData;
                cityTried = true;
                var ta = Resources.Load<TextAsset>("karte_daten");
                if (ta != null) cityData = MapData.FromJson(ta.text);
                if (cityData == null) Debug.LogWarning("FPV Sim: Kartendaten (Resources/karte_daten) fehlen oder sind unlesbar");
                return cityData;
            }
            static bool cityTried; static MapData cityData;

            void EnsureData()
            {
                string scene = SceneManager.GetActiveScene().name;
                if (data != null && dataScene == scene) return;
                dataScene = scene;
                data = null; meadow = null;
                if (scene == "Koblenz") data = CityData();
                else if (scene == "Wiese") { meadow = new Meadow(); data = meadow.Data; }
                if (data == null) return;
                view = new MapView(data.frame);
                catOn = new bool[data.categories.Count];
                for (int i = 0; i < catOn.Length; i++) catOn[i] = true;
                if (!m.photoMap) LoadFlags();
                legendNeed = null; rowH = null;
                labelW = new float[data.labels.Count];
                for (int i = 0; i < labelW.Length; i++) labelW[i] = -1f;
                selected = -1; hover = -1; startSig = int.MinValue;
                Rebuild();
            }

            string FlagKey => "fpvsim.karte." + dataScene;
            void LoadFlags()
            {
                string s = PlayerPrefs.GetString(FlagKey, "");
                if (s.Length < catOn.Length + 2) return;
                for (int i = 0; i < catOn.Length; i++) catOn[i] = s[i] == '1';
                names = s[catOn.Length] == '1'; aerial = s[catOn.Length + 1] == '1';
            }
            void SaveFlags()
            {
                if (m.photoMap) return;
                var sb = new System.Text.StringBuilder();
                foreach (var b in catOn) sb.Append(b ? '1' : '0');
                sb.Append(names ? '1' : '0').Append(aerial ? '1' : '0');
                PlayerPrefs.SetString(FlagKey, sb.ToString());
            }

            /// <summary>The start points of the pilot's list as entries (without the playground ones, which are entries of their own).</summary>
            void SyncStartEntries()
            {
                var l = m.startPoints != null ? m.startPoints.List : null;
                int sig = 17;
                if (l != null)
                    for (int i = 0; i < l.Count; i++)
                    {
                        var p = l.points[i];
                        unchecked { sig = sig * 31 + p.name.GetHashCode(); sig = sig * 31 + (int)(p.x * 10f) + (int)(p.z * 7f) + (int)p.yaw; }
                    }
                if (sig == startSig) return;
                startSig = sig;
                startEntries.Clear();
                if (l == null) return;
                bool koblenz = dataScene == "Koblenz";
                for (int i = 0; i < l.Count; i++)
                {
                    var p = l.points[i];
                    if (koblenz && IsPlaygroundStart(p)) continue;
                    bool own = p.name.StartsWith(StartPointList.CustomPrefix) || (p.trusted && !koblenz && i > 0);
                    startEntries.Add(new MapEntry
                    {
                        id = "start" + i, cat = "start", name = p.name, shortName = p.name, x = p.x, z = p.z, startPoint = p.Clone(),
                        text = (own ? "Eigener Startpunkt: von dir gesetzt (Taste " + RadioInput.KeyLabel(RadioInput.Keys.Get(Actions.SpawnSet)) + ")." : "Vorgegebener Startpunkt dieser Karte.") +
                               " Die Drohne steht dort mit der Nase nach " + CompassName(p.yaw) + ".",
                        tip = "Die Tasten " + RadioInput.KeyLabel(RadioInput.Keys.Get(Actions.SpawnPrev)) + " und " + RadioInput.KeyLabel(RadioInput.Keys.Get(Actions.SpawnNext)) +
                              " wählen den aktiven Startpunkt, zweimal " + RadioInput.KeyLabel(RadioInput.Keys.Get(Actions.Restart)) + " setzt die Drohne dorthin.",
                        quality = "start", qualityText = "Position aus der Startpunkt-Liste (Seite Startpunkte); Punkte der Karte werden auf festen Boden verschoben.",
                    });
                }
                Rebuild();
            }

            static bool IsPlaygroundStart(StartPoint p)
            {
                foreach (var s in PlaygroundStarts.All)
                    if (Mathf.Abs(s.x - p.x) < 0.05f && Mathf.Abs(s.z - p.z) < 0.05f) return true;
                return p.name == "Spielplatz Wasserspielplatz";     // the start of P1, which has no entry in PlaygroundStarts' start list
            }

            void Rebuild()
            {
                string keep = selected >= 0 && selected < all.Count ? all[selected].id : null;
                all.Clear();
                all.AddRange(data.entries);
                all.AddRange(startEntries);
                order = new List<int>(all.Count);
                for (int c = 0; c < data.categories.Count; c++)
                    for (int i = 0; i < all.Count; i++)
                        if (all[i].cat == data.categories[c].id) order.Add(i);
                selected = keep == null ? -1 : all.FindIndex(e => e.id == keep);
                rowH = null;
            }

            public void Photo(float zoom, float x, float z, string select, string cats, bool aer, bool nam, bool whole)
            {
                EnsureData();
                if (data == null) return;
                SyncStartEntries();
                var set = cats != null ? new HashSet<string>(cats.Split(',')) : null;
                for (int i = 0; i < catOn.Length; i++) catOn[i] = set == null || set.Contains(data.categories[i].id);
                aerial = aer; names = nam;
                selected = -1;
                if (!string.IsNullOrEmpty(select)) { int k = all.FindIndex(e => e.id == select); if (k >= 0) Select(k, true); }
                if (whole) view.ShowAll(); else if (zoom > 0f) view.CenterOn(x, z, zoom);
            }

            // ---------------------------------------------------------------- styles and glyphs

            void BuildStatics()
            {
                if (glyphFill != null) return;
                glyphFill = new Texture2D[Shapes.Length]; glyphOutline = new Texture2D[Shapes.Length];
                for (int i = 0; i < Shapes.Length; i++)
                {
                    glyphFill[i] = Glyph(Poly(Shapes[i]), 11f, 0f, Color.white);
                    glyphOutline[i] = Glyph(Poly(Shapes[i]), 11f, 2.6f, new Color(0.04f, 0.05f, 0.07f, 0.95f));
                }
                var arrow = new[] { new Vector2(0, -1f), new Vector2(0.72f, 0.92f), new Vector2(0, 0.48f), new Vector2(-0.72f, 0.92f) };
                arrowFill = Glyph(arrow, 11f, 0f, Color.white);
                arrowOutline = Glyph(arrow, 11f, 2.8f, new Color(0.04f, 0.05f, 0.07f, 0.95f));
                ringTex = Ring(32, 11f, 14.5f);
                trackOn = MenuStyle.MakeRound(Color.white, 10, Color.clear, 24);
                trackOff = MenuStyle.MakeRound(new Color(1, 1, 1, 0.16f), 10, Color.clear, 24);
                knob = MenuStyle.MakeRound(Color.white, 8, Color.clear, 16);
                swOn = new GUIStyle { border = new RectOffset(10, 10, 10, 10) }; swOn.normal.background = trackOn;
                swOff = new GUIStyle { border = new RectOffset(10, 10, 10, 10) }; swOff.normal.background = trackOff;
                var dim = MenuStyle.Dim;
                stLabel = Style(12, FontStyle.Normal, MenuStyle.Text, TextAnchor.MiddleLeft, false);
                stSmall = Style(11, FontStyle.Normal, dim, TextAnchor.UpperLeft, true);
                stName = Style(15, FontStyle.Bold, MenuStyle.Text, TextAnchor.UpperLeft, true);
                stText = Style(12, FontStyle.Normal, MenuStyle.Text, TextAnchor.UpperLeft, true);
                stHint = Style(11, FontStyle.Normal, dim, TextAnchor.UpperLeft, true);
                stCount = Style(11, FontStyle.Normal, dim, TextAnchor.MiddleRight, false);
                stRow = Style(12, FontStyle.Normal, MenuStyle.Text, TextAnchor.MiddleLeft, false);
                stRowOn = Style(12, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, false);
                stRowWrap = Style(12, FontStyle.Normal, MenuStyle.Text, TextAnchor.MiddleLeft, true);
                stRowWrapOn = Style(12, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, true);
                stMap = Style(11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, false);
            }

            /// <summary>Single-line labels overflow instead of clipping: if the font renders a little wider than measured
            /// (menu scale, hinting), the last letters stay visible rather than being cut off.</summary>
            static GUIStyle Style(int size, FontStyle fs, Color c, TextAnchor a, bool wrap)
            {
                var s = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = fs, alignment = a, wordWrap = wrap, clipping = wrap ? TextClipping.Clip : TextClipping.Overflow };
                s.normal.textColor = c; s.margin = new RectOffset(0, 0, 0, 0); s.padding = new RectOffset(0, 0, 0, 0);
                return s;
            }

            static Vector2[] Poly(string shape)
            {
                switch (shape)
                {
                    case "stern":
                        {
                            var p = new Vector2[10];
                            for (int i = 0; i < 10; i++)
                            {
                                float a = Mathf.PI * i / 5f, r = i % 2 == 0 ? 1.08f : 0.46f;
                                p[i] = new Vector2(Mathf.Sin(a) * r, -Mathf.Cos(a) * r);
                            }
                            return p;
                        }
                    case "dreieck": return new[] { new Vector2(0, -1.05f), new Vector2(0.98f, 0.82f), new Vector2(-0.98f, 0.82f) };
                    case "quadrat": return new[] { new Vector2(-0.84f, -0.84f), new Vector2(0.84f, -0.84f), new Vector2(0.84f, 0.84f), new Vector2(-0.84f, 0.84f) };
                    case "raute": return new[] { new Vector2(0, -1.12f), new Vector2(1.12f, 0), new Vector2(0, 1.12f), new Vector2(-1.12f, 0) };
                    default: return null;       // circle
                }
            }

            /// <summary>A shape (polygon in -1..1, or a circle when poly is null) in a 32 x 32 texture, antialiased, grown by grow pixels.</summary>
            static Texture2D Glyph(Vector2[] poly, float radius, float grow, Color colour)
            {
                const int N = 32;
                var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        var p = new Vector2((x + 0.5f - N * 0.5f) / radius, (y + 0.5f - N * 0.5f) / radius);     // y up in the texture; the polygons are y down
                        p.y = -p.y;
                        float d = poly == null ? p.magnitude - 1f : PolyDist(poly, p);
                        d *= radius;                                  // pixels
                        float a = Mathf.Clamp01(0.5f - (d - grow));
                        px[y * N + x] = new Color(colour.r, colour.g, colour.b, colour.a * a);
                    }
                t.SetPixels(px); t.Apply(true);
                return t;
            }

            static float PolyDist(Vector2[] v, Vector2 p)
            {
                float d = float.MaxValue; bool inside = false;
                for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
                {
                    var a = v[j]; var b = v[i];
                    var e = b - a; var w = p - a;
                    float t = Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(1e-6f, Vector2.Dot(e, e)));
                    d = Mathf.Min(d, (w - e * t).magnitude);
                    if (((a.y > p.y) != (b.y > p.y)) && (p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)) inside = !inside;
                }
                return inside ? -d : d;
            }

            static Texture2D Ring(int n, float inner, float outer)
            {
                var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float r = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude;
                        float a = Mathf.Clamp01(r - inner + 0.5f) * Mathf.Clamp01(outer - r + 0.5f);
                        px[y * n + x] = new Color(1, 1, 1, a);
                    }
                t.SetPixels(px); t.Apply(true);
                return t;
            }

            static Color Hex(string h)
            {
                if (h == null || h.Length < 6) return Color.white;
                int r = Convert.ToInt32(h.Substring(0, 2), 16), g = Convert.ToInt32(h.Substring(2, 2), 16), b = Convert.ToInt32(h.Substring(4, 2), 16);
                return new Color(r / 255f, g / 255f, b / 255f, 1f);
            }

            int ShapeIndex(MapCategory c) { int i = Array.IndexOf(Shapes, c.shape); return i < 0 ? 0 : i; }

            /// <summary>
            /// Turns everything drawn next around a point of the current group. Inside BeginGroup the turn must go round
            /// the point seen from the window (group origin added), or the turned thing lands somewhere else, outside the
            /// map, unclipped (arrows, route lines and labels of the map were drawn beside the menu).
            /// </summary>
            internal static void RotAround(float angle, Vector2 pivot)
            {
                // GUIToScreenPoint gives window pixels (menu scale included); the turn needs the origin in the menu's own units
                var origin = GUI.matrix.inverse.MultiplyPoint3x4(GUIUtility.GUIToScreenPoint(Vector2.zero));
                GUIUtility.RotateAroundPivot(angle, pivot + new Vector2(origin.x, origin.y));
            }

            void DrawGlyph(Vector2 c, float size, MapCategory cat, float rotate = 0f)
            {
                var old = GUI.color; var mat = GUI.matrix;
                if (rotate != 0f) RotAround(rotate, c);
                var rect = new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size);
                int k = ShapeIndex(cat);
                GUI.color = Color.white; GUI.DrawTexture(rect, glyphOutline[k]);
                GUI.color = Hex(cat.colour); GUI.DrawTexture(rect, glyphFill[k]);
                GUI.color = old; GUI.matrix = mat;
            }

            // ---------------------------------------------------------------- page

            const float LW = 470f, Gap = 12f;

            public void Draw(Rect r)
            {
                BuildStatics();
                EnsureData();
                var e = Event.current;
                GUI.BeginGroup(r);
                float w = r.width, h = r.height;
                GUI.Label(new Rect(0, 0, 130, 32), "Karte", S.Title);
                if (data == null) { DrawMissing(w, h); GUI.EndGroup(); return; }
                SyncStartEntries();
                var pose = m.playerPose != null ? m.playerPose() : default;

                DrawToolbar(w, pose);
                float legendEnd = DrawLegend(0, 38, LW);
                float viewTop = legendEnd + 4f;
                var viewRect = new Rect(0, viewTop, LW, h - viewTop - 18);
                DrawMapView(viewRect, pose);
                float rx = LW + Gap, rw = w - rx;
                DrawList(new Rect(rx, 38, rw, 142));
                DrawDetail(new Rect(rx, 188, rw, h - 188 - 18));
                GUI.Label(new Rect(0, h - 15, w, 15), data.sources, stHint);
                HandleKeys(e, viewRect);
                GUI.EndGroup();
            }

            void DrawMissing(float w, float h)
            {
                GUI.Label(new Rect(0, 44, w, 60), dataScene == "Koblenz" || dataScene == "Wiese"
                    ? "Die Kartendaten fehlen in diesem Programm (Textures/Karte/Resources/karte_daten.json). Das Menü und das Fliegen sind nicht betroffen."
                    : "Für diese Szene gibt es noch keine Übersichtskarte. Sie ist für die Karten Koblenz und Testwiese gebaut.", S.Desc);
            }

            // ---- toolbar

            void DrawToolbar(float w, PlayerPose pose)
            {
                float x = 126f, y = 2f, hh = 28f;
                GUI.enabled = pose.valid;
                if (GUI.Button(new Rect(x, y, 150, hh), "Auf mich zentrieren", S.SmallButton))
                    view.CenterOn(pose.x, pose.z, Mathf.Max(view.zoom, dataScene == "Wiese" ? 3f : 5f));
                GUI.enabled = true;
                x += 156f;
                if (GUI.Button(new Rect(x, y, 100, hh), "Ganze Karte", S.SmallButton)) view.ShowAll();
                x += 110f;
                if (meadow == null)
                {
                    if (GUI.Button(new Rect(x, y, 64, hh), "Karte", aerial ? S.SmallButton : S.SmallOn)) { aerial = false; SaveFlags(); }
                    if (GUI.Button(new Rect(x + 66, y, 74, hh), "Luftbild", aerial ? S.SmallOn : S.SmallButton)) { aerial = true; SaveFlags(); }
                    x += 150f;
                }
                if (GUI.Button(new Rect(x, y, 30, hh), "−", S.SmallButton)) view.ZoomAt(view.viewW * 0.5f, view.viewH * 0.5f, 1f / 1.5f);
                if (GUI.Button(new Rect(x + 34, y, 30, hh), "+", S.SmallButton)) view.ZoomAt(view.viewW * 0.5f, view.viewH * 0.5f, 1.5f);
            }

            // ---- legend: one switch per category, plus the names

            float[] legendNeed;     // text width of every legend label (categories, then "Namen"), measured once per map

            /// <summary>Draws the legend and returns the y below it. A category whose name does not fit next to its count and
            /// switch in half the width gets a row of its own, so every name stays complete at any menu size.</summary>
            float DrawLegend(float x, float y, float w)
            {
                const float rh = 26f, pad = 30f, tail = 80f, slack = 12f;
                float cw = (w - 8f) * 0.5f;
                int n = data.categories.Count;
                if (legendNeed == null || legendNeed.Length != n + 1)
                {
                    legendNeed = new float[n + 1];
                    for (int i = 0; i <= n; i++)
                        legendNeed[i] = stLabel.CalcSize(new GUIContent(i < n ? data.categories[i].name : "Namen")).x + slack;
                }
                var narrow = new List<int>(n + 1); var wide = new List<int>();
                for (int i = 0; i < n; i++) (legendNeed[i] > cw - pad - tail ? wide : narrow).Add(i);
                narrow.Add(n);
                float yy = y;
                for (int k = 0; k < narrow.Count; k++)
                {
                    DrawLegendChip(narrow[k], new Rect(x + (k % 2) * (cw + 8f), yy, cw, rh));
                    if (k % 2 == 1 || k == narrow.Count - 1) yy += rh + 2f;
                }
                foreach (int i in wide)
                {
                    DrawLegendChip(i, new Rect(x, yy, w, rh));
                    yy += rh + 2f;
                }
                return yy;
            }

            void DrawLegendChip(int i, Rect r)
            {
                int n = data.categories.Count;
                GUI.Box(r, GUIContent.none, S.Chip);
                bool on; string label; string count = "";
                if (i < n)
                {
                    var c = data.categories[i];
                    on = catOn[i]; label = c.name;
                    int cnt = 0; foreach (var en in all) if (en.cat == c.id) cnt++;
                    count = cnt.ToString();
                    DrawGlyph(new Vector2(r.x + 17f, r.center.y), 15f, c);
                }
                else
                {
                    on = names; label = "Namen";
                    GUI.Label(new Rect(r.x + 8f, r.y, 18f, r.height), "Aa", stLabel);
                }
                GUI.Label(new Rect(r.x + 30f, r.y, r.width - 30f - 78f, r.height), label, stLabel);
                if (count.Length > 0) GUI.Label(new Rect(r.xMax - 80f, r.y, 30f, r.height), count, stCount);
                var sw = new Rect(r.xMax - 42f, r.center.y - 10f, 36f, 20f);
                bool nv = MiniSwitch(sw, on, i < n ? Hex(data.categories[i].colour) : MenuStyle.Accent);
                if (nv != on)
                {
                    if (i < n) catOn[i] = nv; else names = nv;
                    SaveFlags();
                }
            }

            bool MiniSwitch(Rect r, bool on, Color c)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    var old = GUI.color;
                    GUI.color = on ? c : Color.white;
                    (on ? swOn : swOff).Draw(r, GUIContent.none, false, false, false, false);
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(on ? r.xMax - 18f : r.x + 2f, r.y + 2f, 16f, 16f), knob);
                    GUI.color = old;
                }
                return GUI.Button(r, GUIContent.none, GUIStyle.none) ? !on : on;
            }

            // ---- the map

            void DrawMapView(Rect r, PlayerPose pose)
            {
                GUI.Box(r, GUIContent.none, S.Gimbal);
                var inner = new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f);
                view.SetViewport(inner.width, inner.height);
                var e = Event.current;
                GUI.BeginGroup(inner);
                var local = new Rect(0, 0, inner.width, inner.height);
                int id = GUIUtility.GetControlID(FocusType.Passive);
                Interact(e, id, local);
                if (e.type == EventType.Repaint)
                {
                    // the ground
                    if (meadow != null) meadow.DrawBase(view, S);
                    else
                    {
                        var old = GUI.color;
                        GUI.color = aerial ? new Color(0.10f, 0.12f, 0.14f, 1f) : new Color(0.93f, 0.91f, 0.86f, 1f);
                        GUI.DrawTexture(local, S.WhiteTex);
                        GUI.color = old;
                        var tex = Picture();
                        if (tex != null && view.VisiblePart(out float u0, out float v0, out float u1, out float v1, out float sx0, out float sy0, out float sx1, out float sy1))
                            GUI.DrawTextureWithTexCoords(new Rect(sx0, sy0, sx1 - sx0, sy1 - sy0), tex, new Rect(u0, v0, u1 - u0, v1 - v0));
                    }
                    taken.Clear();
                    hover = Nearest(e.mousePosition, 13f, local.Contains(e.mousePosition));
                    DrawLines();
                    DrawMarkersAndLabels(local, aerial);
                    DrawPlayer(local, pose);
                    DrawOverlays(local, pose);
                }
                GUI.EndGroup();
            }

            Texture2D Picture()
            {
                if (aerial)
                {
                    if (texAerial == null) { texAerial = Resources.Load<Texture2D>(data.imageAerial); if (texAerial != null) texAerial.wrapMode = TextureWrapMode.Clamp; }
                    return texAerial;
                }
                if (texStyle == null) { texStyle = Resources.Load<Texture2D>(data.imageStyle); if (texStyle != null) texStyle.wrapMode = TextureWrapMode.Clamp; }
                return texStyle;
            }

            void Interact(Event e, int id, Rect local)
            {
                switch (e.GetTypeForControl(id))
                {
                    case EventType.MouseDown:
                        if (local.Contains(e.mousePosition) && (e.button == 0 || e.button == 2))
                        { GUIUtility.hotControl = id; dragLast = e.mousePosition; dragMoved = 0f; e.Use(); }
                        break;
                    case EventType.MouseDrag:
                        if (GUIUtility.hotControl == id)
                        {
                            var d = e.mousePosition - dragLast; dragLast = e.mousePosition; dragMoved += d.magnitude;
                            if (dragMoved > 3f) view.PanScreen(d.x, d.y);
                            e.Use();
                        }
                        break;
                    case EventType.MouseUp:
                        if (GUIUtility.hotControl == id)
                        {
                            GUIUtility.hotControl = 0;
                            if (dragMoved <= 3f) { int k = Nearest(e.mousePosition, 14f, true); if (k >= 0) Select(k, false); }
                            e.Use();
                        }
                        break;
                    case EventType.ScrollWheel:
                        if (local.Contains(e.mousePosition))
                        {
                            float step = Mathf.Clamp(-e.delta.y, -3f, 3f);
                            view.ZoomAt(e.mousePosition.x, e.mousePosition.y, Mathf.Exp(step * 0.13f));
                            e.Use();
                        }
                        break;
                }
            }
            Vector2 dragLast; float dragMoved;

            bool Shown(MapEntry en, out int cat)
            {
                cat = data.CategoryIndex(en.cat);
                return cat >= 0 && catOn[cat];
            }

            int Nearest(Vector2 mouse, float radius, bool valid)
            {
                if (!valid) return -1;
                int best = -1; float bd = radius * radius;
                for (int i = 0; i < all.Count; i++)
                {
                    if (!Shown(all[i], out _) && i != selected) continue;
                    view.WorldToScreen(all[i].x, all[i].z, out float sx, out float sy);
                    float d = (new Vector2(sx, sy) - mouse).sqrMagnitude;
                    if (d < bd) { bd = d; best = i; }
                }
                return best;
            }

            void Select(int i, bool center)
            {
                selected = i; selectedAt = Time.unscaledTime; detailScroll = Vector2.zero;
                if (i < 0) return;
                int pos = order.IndexOf(i);
                float y = 0f; int lastCat = -1;
                // scroll the list so the row is visible
                for (int k = 0; k < order.Count; k++)
                {
                    int c = data.CategoryIndex(all[order[k]].cat);
                    if (c != lastCat) { lastCat = c; if (catOn[c]) y += HeaderH; }
                    if (k == pos) break;
                    if (catOn[c]) y += RowHeights(listRowW)[order[k]];
                }
                listScroll.y = Mathf.Max(0f, y - 70f);
                if (center) CenterOnEntry(all[i]);
            }

            void CenterOnEntry(MapEntry en)
            {
                float z = en.line != null || meadow != null ? 3f : 5.5f;
                view.CenterOn(en.x, en.z, Mathf.Max(view.zoom, z));
            }

            void DrawLines()
            {
                for (int i = 0; i < all.Count; i++)
                {
                    var en = all[i];
                    if (en.line == null) continue;
                    if (!Shown(en, out int c) && i != selected) continue;
                    var col = Hex(data.categories[c < 0 ? 0 : c].colour);
                    bool sel = i == selected;
                    for (int k = 0; k + 3 < en.line.Length; k += 2)
                    {
                        view.WorldToScreen(en.line[k], en.line[k + 1], out float ax, out float ay);
                        view.WorldToScreen(en.line[k + 2], en.line[k + 3], out float bx, out float by);
                        Segment(new Vector2(ax, ay), new Vector2(bx, by), sel ? 6f : 4.5f, new Color(0.04f, 0.05f, 0.07f, 0.9f));
                        Segment(new Vector2(ax, ay), new Vector2(bx, by), sel ? 3.4f : 2.4f, col);
                    }
                }
            }

            void Segment(Vector2 a, Vector2 b, float width, Color c)
            {
                var d = b - a; float len = d.magnitude;
                if (len < 0.5f) return;
                if (Mathf.Max(a.x, b.x) < -20 || Mathf.Min(a.x, b.x) > view.viewW + 20 || Mathf.Max(a.y, b.y) < -20 || Mathf.Min(a.y, b.y) > view.viewH + 20) return;
                var old = GUI.color; var mat = GUI.matrix;
                RotAround(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
                GUI.color = c;
                GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), S.WhiteTex);
                GUI.color = old; GUI.matrix = mat;
            }

            // markers, then the names of the markers and the labels of the map (names first, so they win over street names)
            void DrawMarkersAndLabels(Rect local, bool dark)
            {
                float zoom = view.zoom;
                // 1) rectangles of the marker names (selected and hovered first)
                var nameRects = new List<KeyValuePair<int, Rect>>();
                var cand = new List<int>();
                for (int i = 0; i < all.Count; i++)
                    if (Shown(all[i], out _) || i == selected) cand.Add(i);
                cand.Sort((a, b) => Prio(b).CompareTo(Prio(a)));
                foreach (int i in cand)
                {
                    var en = all[i];
                    view.WorldToScreen(en.x, en.z, out float sx, out float sy);
                    if (sx < -30 || sx > local.width + 30 || sy < -30 || sy > local.height + 30) continue;
                    bool force = i == selected || i == hover;
                    bool wants = force || (names && zoom >= NameZoom(en));
                    taken.Add(new Rect(sx - 9f, sy - 9f, 18f, 18f));       // the marker itself is never covered by a name
                    if (!wants) continue;
                    string t = LabelText(en);
                    float tw = stMap.CalcSize(new GUIContent(t)).x + 12f;
                    var rr = new Rect(sx + 10f, sy - 8f, tw, 16f);
                    if (rr.xMax > local.width - 2f) rr = new Rect(sx - 10f - tw, sy - 8f, tw, 16f);
                    if (!force && Overlaps(rr)) continue;
                    taken.Add(rr); nameRects.Add(new KeyValuePair<int, Rect>(i, rr));
                }
                // 2) map labels (rivers, districts, streets), skipping what is taken
                if (names && data.labels.Count > 0) DrawLabels(local, dark);
                // 3) markers
                for (int pass = 0; pass < 2; pass++)
                    foreach (int i in cand)
                    {
                        bool top = i == selected || i == hover;
                        if ((pass == 1) != top) continue;
                        var en = all[i];
                        view.WorldToScreen(en.x, en.z, out float sx, out float sy);
                        if (sx < -30 || sx > local.width + 30 || sy < -30 || sy > local.height + 30) continue;
                        int ci = data.CategoryIndex(en.cat); if (ci < 0) continue;
                        var cat = data.categories[ci];
                        float size = i == selected ? 22f : i == hover ? 20f : 15f;
                        if (i == selected)
                        {
                            float pulse = 1f + 0.12f * Mathf.Sin((Time.unscaledTime - selectedAt) * 5f);
                            var old = GUI.color; float rs = 38f * pulse;
                            GUI.color = new Color(0.04f, 0.05f, 0.07f, 0.9f); GUI.DrawTexture(new Rect(sx - rs * 0.5f - 1.5f, sy - rs * 0.5f - 1.5f, rs + 3f, rs + 3f), ringTex);
                            GUI.color = Color.white; GUI.DrawTexture(new Rect(sx - rs * 0.5f, sy - rs * 0.5f, rs, rs), ringTex);
                            GUI.color = old;
                        }
                        DrawGlyph(new Vector2(sx, sy), size, cat, en.cat == "start" ? RotateOf(en) : 0f);
                    }
                // 4) marker names on top
                foreach (var kv in nameRects) HaloLabel(kv.Value, LabelText(all[kv.Key]), stMap, kv.Key == selected ? 1f : 0.9f, dark);
            }

            float RotateOf(MapEntry en) => en.startPoint != null ? en.startPoint.yaw : en.start != null ? en.start.yaw : 0f;

            int Prio(int i) => (i == selected ? 1000 : 0) + (i == hover ? 900 : 0) + (all[i].cat == "sehen" ? 50 : all[i].cat == "start" ? 40 : all[i].cat == "flug" ? 30 : all[i].cat == "orient" ? 20 : 10);

            float NameZoom(MapEntry en)
            {
                if (meadow != null) return 0f;
                switch (en.cat) { case "sehen": return 1.8f; case "orient": return 2.6f; case "flug": return 2.6f; case "start": return 2.4f; default: return 3.4f; }
            }

            string LabelText(MapEntry en) => en.Label;

            bool Overlaps(Rect r)
            {
                for (int i = 0; i < taken.Count; i++) if (taken[i].Overlaps(r)) return true;
                return false;
            }

            void HaloLabel(Rect r, string text, GUIStyle st, float alpha, bool dark)
            {
                var old = st.normal.textColor;
                st.normal.textColor = dark ? new Color(0, 0, 0, 0.85f * alpha) : new Color(1, 1, 1, 0.92f * alpha);
                GUI.Label(new Rect(r.x - 1, r.y, r.width, r.height), text, st); GUI.Label(new Rect(r.x + 1, r.y, r.width, r.height), text, st);
                GUI.Label(new Rect(r.x, r.y - 1, r.width, r.height), text, st); GUI.Label(new Rect(r.x, r.y + 1, r.width, r.height), text, st);
                st.normal.textColor = dark ? new Color(1, 1, 1, alpha) : new Color(0.10f, 0.11f, 0.14f, alpha);
                GUI.Label(r, text, st);
                st.normal.textColor = old;
            }

            static GUIStyle lblStreet, lblPlace, lblWater, lblPark;
            void DrawLabels(Rect local, bool dark)
            {
                if (lblStreet == null)
                {
                    lblStreet = Style(10, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter, false);
                    lblPlace = Style(13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, false);
                    lblWater = Style(13, FontStyle.Italic, Color.white, TextAnchor.MiddleCenter, false);
                    lblPark = Style(11, FontStyle.Italic, Color.white, TextAnchor.MiddleCenter, false);
                }
                float ppm = view.Ppm, zoom = view.zoom;
                var mat0 = GUI.matrix;
                for (int i = 0; i < data.labels.Count; i++)
                {
                    var l = data.labels[i];
                    if (!MapLabels.Visible(l.level, zoom, 0f, ppm, 0f)) continue;
                    view.WorldToScreen(l.x, l.z, out float sx, out float sy);
                    if (sx < -60 || sx > local.width + 60 || sy < -30 || sy > local.height + 30) continue;
                    GUIStyle st = l.kind == "ort" ? lblPlace : l.kind == "wasser" ? lblWater : l.kind == "park" ? lblPark : lblStreet;
                    if (l.kind == "bruecke" || l.kind == "platz") st = lblStreet;
                    if (labelW[i] < 0f) labelW[i] = st.CalcSize(new GUIContent(l.text)).x + 8f;
                    float tw = labelW[i], th = st.fontSize + 5f;
                    if (!MapLabels.Visible(l.level, zoom, l.length, ppm, tw)) continue;
                    float a = l.angle * Mathf.Deg2Rad;
                    float bw = Mathf.Abs(tw * Mathf.Cos(a)) + Mathf.Abs(th * Mathf.Sin(a)), bh = Mathf.Abs(tw * Mathf.Sin(a)) + Mathf.Abs(th * Mathf.Cos(a));
                    var bb = new Rect(sx - bw * 0.5f - 1f, sy - bh * 0.5f - 1f, bw + 2f, bh + 2f);
                    if (bb.xMin < 1f || bb.yMin < 1f || bb.xMax > local.width - 1f || bb.yMax > local.height - 1f) continue;
                    if (Overlaps(bb)) continue;
                    taken.Add(bb);
                    var r = new Rect(sx - tw * 0.5f, sy - th * 0.5f, tw, th);
                    RotAround(l.angle, new Vector2(sx, sy));
                    Color fg, halo;
                    if (l.kind == "wasser") { fg = dark ? new Color(0.65f, 0.82f, 1f) : new Color(0.12f, 0.36f, 0.62f); halo = dark ? new Color(0, 0, 0, 0.8f) : new Color(0.84f, 0.92f, 0.98f, 0.9f); }
                    else if (l.kind == "park") { fg = dark ? new Color(0.7f, 0.9f, 0.7f) : new Color(0.17f, 0.42f, 0.17f); halo = dark ? new Color(0, 0, 0, 0.8f) : new Color(1, 1, 1, 0.85f); }
                    else { fg = dark ? new Color(0.95f, 0.95f, 0.95f) : new Color(0.16f, 0.17f, 0.20f); halo = dark ? new Color(0, 0, 0, 0.85f) : new Color(1, 1, 1, 0.92f); }
                    st.normal.textColor = halo;
                    GUI.Label(new Rect(r.x - 1, r.y, r.width, r.height), l.text, st); GUI.Label(new Rect(r.x + 1, r.y, r.width, r.height), l.text, st);
                    GUI.Label(new Rect(r.x, r.y - 1, r.width, r.height), l.text, st); GUI.Label(new Rect(r.x, r.y + 1, r.width, r.height), l.text, st);
                    st.normal.textColor = fg;
                    GUI.Label(r, l.text, st);
                    GUI.matrix = mat0;
                }
            }

            // the drone: an arrow in the heading direction, at the edge of the view (pointing there) when it is out of sight
            void DrawPlayer(Rect local, PlayerPose p)
            {
                if (!p.valid) return;
                view.WorldToScreen(p.x, p.z, out float sx, out float sy);
                bool inside = sx >= 8f && sx <= local.width - 8f && sy >= 8f && sy <= local.height - 8f;
                var old = GUI.color; var mat = GUI.matrix;
                if (inside)
                {
                    float pulse = 1f + 0.10f * Mathf.Sin(Time.unscaledTime * 4f);
                    RotAround(p.yaw, new Vector2(sx, sy));
                    float s = 24f * pulse;
                    var rect = new Rect(sx - s * 0.5f, sy - s * 0.5f, s, s);
                    GUI.color = Color.white; GUI.DrawTexture(rect, arrowOutline);
                    GUI.color = new Color(1f, 0.93f, 0.2f, 1f); GUI.DrawTexture(rect, arrowFill);
                    GUI.matrix = mat; GUI.color = old;
                    var tr = new Rect(sx + 12f, sy + 5f, 28f, 16f);
                    if (tr.xMax > local.width) tr.x = sx - 40f;
                    HaloLabel(tr, "Du", stMap, 1f, aerial);
                }
                else
                {
                    var c = new Vector2(local.width * 0.5f, local.height * 0.5f);
                    var dir = new Vector2(sx, sy) - c; dir.Normalize();
                    float k = Mathf.Min((local.width * 0.5f - 16f) / Mathf.Max(0.001f, Mathf.Abs(dir.x)), (local.height * 0.5f - 16f) / Mathf.Max(0.001f, Mathf.Abs(dir.y)));
                    var pos = c + dir * k;
                    RotAround(Mathf.Atan2(dir.x, -dir.y) * Mathf.Rad2Deg, pos);
                    var rect = new Rect(pos.x - 9f, pos.y - 9f, 18f, 18f);
                    GUI.color = Color.white; GUI.DrawTexture(rect, arrowOutline);
                    GUI.color = new Color(1f, 0.93f, 0.2f, 1f); GUI.DrawTexture(rect, arrowFill);
                    GUI.matrix = mat; GUI.color = old;
                }
            }

            // north arrow, scale bar and the figures of the drone
            void DrawOverlays(Rect local, PlayerPose p)
            {
                var old = GUI.color;
                // north
                var nr = new Rect(local.width - 34f, 8f, 26f, 40f);
                GUI.color = new Color(0.04f, 0.05f, 0.07f, 0.62f); GUI.DrawTexture(nr, S.WhiteTex);
                GUI.color = Color.white;
                GUI.Label(new Rect(nr.x, nr.y + 2f, nr.width, 14f), "N", stMap);
                var a = new Vector2(nr.center.x, nr.y + 30f);
                GUI.DrawTexture(new Rect(a.x - 7f, a.y - 11f, 14f, 22f), arrowFill);
                // scale bar
                float ppm = view.Ppm;
                float[] nice = { 20, 50, 100, 200, 500, 1000, 2000 };
                float len = nice[0];
                foreach (float n in nice) if (n * ppm <= 140f) len = n;
                float bw = len * ppm;
                var br = new Rect(10f, local.height - 24f, bw + 16f, 20f);
                GUI.color = new Color(0.04f, 0.05f, 0.07f, 0.62f); GUI.DrawTexture(br, S.WhiteTex);
                GUI.color = Color.white; GUI.DrawTexture(new Rect(br.x + 8f, br.yMax - 6f, bw, 2f), S.WhiteTex);
                GUI.Label(new Rect(br.x + 8f, br.y + 1f, bw + 8f, 13f), len >= 1000 ? (len / 1000f).ToString("0.#") + " km" : len.ToString("0") + " m", stMap);
                // the drone's figures
                string txt = p.valid ? "Du: " + Mathf.RoundToInt(p.agl) + " m über Grund  ·  Kurs " + Mathf.RoundToInt(p.yaw) + "° " + CompassShort(p.yaw)
                                     : "Drohne: keine Position";
                float tw = stMap.CalcSize(new GUIContent(txt)).x + 14f;
                var ir = new Rect(8f, 8f, tw, 22f);
                GUI.color = new Color(0.04f, 0.05f, 0.07f, 0.72f); GUI.DrawTexture(ir, S.WhiteTex);
                GUI.color = Color.white;
                GUI.Label(ir, txt, stMap);
                if (p.valid && !data.frame.Contains(p.x, p.z))
                    GUI.Label(new Rect(8f, 32f, 260f, 18f), "Die Drohne ist außerhalb der Karte.", stMap);
                GUI.color = old;
            }

            // ---- list

            const float RowH = 22f, HeaderH = 22f;

            // Row heights: a name that does not fit on one line wraps onto a second (or third) one instead of being cut off.
            // Measured with the bold style (the selected row is bold, the widest case) and a little slack for the scaled menu.
            float[] rowH; float rowHW = -1f, listRowW = 380f;

            string[] rowText;       // the text of every row, made together with the heights (no strings built while drawing)
            string RowLabel(int i) => rowText[i];
            float RowTextW(MapEntry en, float rowWidth) => rowWidth - 26f - (en.devices >= 0 ? 28f : 4f);

            float[] RowHeights(float rowWidth)
            {
                if (rowH != null && rowH.Length == all.Count && Mathf.Abs(rowHW - rowWidth) < 0.5f) return rowH;
                rowHW = rowWidth;
                rowH = new float[all.Count]; rowText = new string[all.Count];
                float line = stRowWrapOn.lineHeight;
                var gc = new GUIContent();
                for (int i = 0; i < all.Count; i++)
                {
                    var en = all[i];
                    rowText[i] = en.devices >= 0 ? en.id + "  " + Short(en.name) : en.name;
                    gc.text = rowText[i];
                    float hgt = stRowWrapOn.CalcHeight(gc, RowTextW(en, rowWidth) - 10f);
                    int lines = Mathf.Max(1, Mathf.RoundToInt(hgt / line));
                    rowH[i] = lines <= 1 ? RowH : 8f + lines * line;
                }
                return rowH;
            }

            void DrawList(Rect r)
            {
                GUI.Box(r, GUIContent.none, S.Chip);
                var inner = new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f);
                listRowW = inner.width - 6f;
                var heights = RowHeights(listRowW);
                // content height
                float ch = 0f; int lastCat = -1;
                foreach (int i in order)
                {
                    int c = data.CategoryIndex(all[i].cat);
                    if (c < 0 || !catOn[c]) continue;
                    if (c != lastCat) { lastCat = c; ch += HeaderH; }
                    ch += heights[i];
                }
                var content = new Rect(0, 0, listRowW, Mathf.Max(ch, 1f));
                var e = Event.current;
                listScroll = GUI.BeginScrollView(inner, listScroll, content, false, false, GUIStyle.none, GUIStyle.none);
                float y = 0f; lastCat = -1;
                foreach (int i in order)
                {
                    var en = all[i];
                    int c = data.CategoryIndex(en.cat);
                    if (c < 0 || !catOn[c]) continue;
                    var cat = data.categories[c];
                    if (c != lastCat)
                    {
                        lastCat = c;
                        GUI.Label(new Rect(8f, y + 4f, content.width - 10f, 16f), cat.name.ToUpperInvariant(), stSmall);
                        y += HeaderH;
                    }
                    var rr = new Rect(0, y, content.width, heights[i]);
                    bool on = i == selected;
                    if (rr.yMax >= listScroll.y && rr.y <= listScroll.y + inner.height)
                    {
                        if (e.type == EventType.Repaint && on) { var old = GUI.color; GUI.color = new Color(MenuStyle.Accent.r, MenuStyle.Accent.g, MenuStyle.Accent.b, 0.26f); GUI.DrawTexture(rr, S.WhiteTex); GUI.color = old; }
                        if (GUI.Button(rr, GUIContent.none, GUIStyle.none)) { Select(i, true); }
                        if (e.type == EventType.Repaint)
                        {
                            DrawGlyph(new Vector2(rr.x + 13f, rr.center.y), 12f, cat, en.cat == "start" ? RotateOf(en) : 0f);
                            float lw = RowTextW(en, rr.width);
                            GUI.Label(new Rect(rr.x + 26f, rr.y, lw, rr.height), RowLabel(i), on ? stRowWrapOn : stRowWrap);
                            if (en.devices >= 0) GUI.Label(new Rect(rr.xMax - 26f, rr.y, 24f, rr.height), en.devices.ToString(), stCount);
                        }
                    }
                    y += heights[i];
                }
                GUI.EndScrollView();
                if (ch > inner.height && e.type == EventType.Repaint)
                {
                    float th = Mathf.Max(24f, inner.height * inner.height / ch);
                    float ty = inner.y + (inner.height - th) * Mathf.Clamp01(listScroll.y / (ch - inner.height));
                    var old = GUI.color; GUI.color = new Color(1, 1, 1, 0.28f);
                    GUI.DrawTexture(new Rect(inner.xMax - 4f, ty, 3f, th), S.WhiteTex);
                    GUI.color = old;
                }
                if (order.Count > 0 && ch <= 0.5f)
                    GUI.Label(new Rect(r.x + 10f, r.y + 10f, r.width - 20f, 60f), "Alle Kategorien sind ausgeblendet. Schalte oben eine an.", stSmall);
            }

            static string Short(string name)
            {
                foreach (var pre in new[] { "Spielplatz ", "Skaterpark ", "Bolzplatz ", "Basketballplatz ", "Calisthenics-Anlage ", "Spielpunkte ", "Tischtennis ", "Basketballkorb " })
                    if (name.StartsWith(pre) && name.Length > pre.Length) return name.Substring(pre.Length) + (pre.StartsWith("Spielplatz") ? "" : "  (" + pre.Trim() + ")");
                return name;
            }

            // ---- detail of the selected entry

            void DrawDetail(Rect r)
            {
                GUI.Box(r, GUIContent.none, S.Chip);
                var inner = new Rect(r.x + 10f, r.y + 8f, r.width - 20f, r.height - 16f);
                if (selected < 0 || selected >= all.Count)
                {
                    GUI.Label(inner, "Wähle einen Ort in der Liste oder tippe einen Marker an.\n\nMausrad: zoomen. Ziehen: verschieben. Pfeiltasten verschieben, + und − zoomen, Pos1 zeigt die ganze Karte, Umschalt+Hoch/Runter wählt den vorigen und nächsten Ort.", stHint);
                    return;
                }
                var en = all[selected];
                int ci = data.CategoryIndex(en.cat);
                var cat = ci >= 0 ? data.categories[ci] : null;
                float btnH = 32f;
                var body = new Rect(inner.x, inner.y, inner.width, inner.height - btnH - 8f);
                float tw = body.width - 8f;
                string title = (en.devices >= 0 ? en.id + "  " : "") + en.name;
                string qual = MapQuality.Name(en.quality);
                float hName = stName.CalcHeight(new GUIContent(title), tw - 22f);
                float hTag = stSmall.CalcHeight(new GUIContent(qual), tw);
                bool can = m.startAtMapPlace != null && (en.start != null || en.startPoint != null);
                string reason = !can ? "Hier kann die Drohne nicht aufgesetzt werden: " + (en.noStart.Length > 0 ? en.noStart : "kein Startpunkt hinterlegt.") : en.startNote;
                float hQ = stHint.CalcHeight(new GUIContent(en.qualityText + (reason.Length > 0 ? "\n" + reason : "")), tw);
                float hText = stText.CalcHeight(new GUIContent(en.text), tw);
                float hTip = stText.CalcHeight(new GUIContent(en.tip), tw);
                float total = Mathf.Max(hName, 18f) + 4f + hTag + 6f + hText + 6f + hTip + 8f + hQ + 6f;
                detailScroll = GUI.BeginScrollView(body, detailScroll, new Rect(0, 0, tw, total), false, false, GUIStyle.none, GUIStyle.none);
                float y = 0f;
                if (cat != null) DrawGlyph(new Vector2(9f, 10f), 15f, cat, en.cat == "start" ? RotateOf(en) : 0f);
                GUI.Label(new Rect(22f, y, tw - 22f, hName), title, stName); y += Mathf.Max(hName, 18f) + 4f;
                GUI.Label(new Rect(0, y, tw, hTag), qual, QualityStyle(en.quality)); y += hTag + 6f;
                GUI.Label(new Rect(0, y, tw, hText), en.text, stText); y += hText + 6f;
                GUI.Label(new Rect(0, y, tw, hTip), en.tip, stText); y += hTip + 8f;
                GUI.Label(new Rect(0, y, tw, hQ), en.qualityText + (reason.Length > 0 ? "\n" + reason : ""), stHint);
                GUI.EndScrollView();
                if (total > body.height && Event.current.type == EventType.Repaint)
                {
                    float th = Mathf.Max(20f, body.height * body.height / total);
                    float ty = body.y + (body.height - th) * Mathf.Clamp01(detailScroll.y / (total - body.height));
                    var old = GUI.color; GUI.color = new Color(1, 1, 1, 0.28f);
                    GUI.DrawTexture(new Rect(body.xMax - 3f, ty, 3f, th), S.WhiteTex);
                    GUI.color = old;
                }
                // the start button
                var br = new Rect(inner.x, inner.yMax - btnH, inner.width, btnH);
                GUI.enabled = can;
                if (GUI.Button(br, "Dorthin starten", S.ButtonPrimary)) StartThere(en);
                GUI.enabled = true;
            }

            GUIStyle QualityStyle(string q)
            {
                var s = stSmall;
                var c = q == "geschaetzt" || q == "umriss" ? new Color(1f, 0.69f, 0.29f) : q == "teils" ? new Color(1f, 0.82f, 0.42f) : new Color(0.55f, 0.88f, 0.62f);
                var st = qualityStyles != null && qualityStyles.TryGetValue(c, out var ex) ? ex : null;
                if (st == null)
                {
                    st = new GUIStyle(stSmall) { fontStyle = FontStyle.Bold };
                    st.normal.textColor = c;
                    (qualityStyles ??= new Dictionary<Color, GUIStyle>())[c] = st;
                }
                return st;
            }
            static Dictionary<Color, GUIStyle> qualityStyles;

            void StartThere(MapEntry en)
            {
                var sp = MapData.ToStartPoint(en);
                if (sp == null) return;
                m.startAtMapPlace(sp, en.name);
            }

            // ---- keys of the page (the radio keys W S A D, R, I, K and more keep their meaning, so they are not used here)

            void HandleKeys(Event e, Rect viewRect)
            {
                if (e.type != EventType.KeyDown) return;
                float pan = 40f;
                switch (e.keyCode)
                {
                    case KeyCode.LeftArrow: view.PanScreen(pan, 0); e.Use(); break;
                    case KeyCode.RightArrow: view.PanScreen(-pan, 0); e.Use(); break;
                    case KeyCode.UpArrow:
                        if (e.shift) StepSelection(-1); else view.PanScreen(0, pan);
                        e.Use(); break;
                    case KeyCode.DownArrow:
                        if (e.shift) StepSelection(1); else view.PanScreen(0, -pan);
                        e.Use(); break;
                    case KeyCode.Plus: case KeyCode.KeypadPlus: case KeyCode.Equals:
                        view.ZoomAt(view.viewW * 0.5f, view.viewH * 0.5f, 1.4f); e.Use(); break;
                    case KeyCode.Minus: case KeyCode.KeypadMinus:
                        view.ZoomAt(view.viewW * 0.5f, view.viewH * 0.5f, 1f / 1.4f); e.Use(); break;
                    case KeyCode.Home: view.ShowAll(); e.Use(); break;
                    case KeyCode.Return: case KeyCode.KeypadEnter:
                        if (selected >= 0 && m.startAtMapPlace != null) { StartThere(all[selected]); e.Use(); }
                        break;
                }
            }

            void StepSelection(int dir)
            {
                var vis = new List<int>();
                foreach (int i in order) if (Shown(all[i], out _)) vis.Add(i);
                if (vis.Count == 0) return;
                int k = vis.IndexOf(selected);
                k = k < 0 ? (dir > 0 ? 0 : vis.Count - 1) : (k + dir + vis.Count) % vis.Count;
                Select(vis[k], true);
            }

            // ---- words

            static string CompassShort(float yaw)
            {
                string[] n = { "N", "NO", "O", "SO", "S", "SW", "W", "NW" };
                return n[Mathf.RoundToInt(((yaw % 360f) + 360f) % 360f / 45f) % 8];
            }
            static string CompassName(float yaw)
            {
                string[] n = { "Norden", "Nordosten", "Osten", "Südosten", "Süden", "Südwesten", "Westen", "Nordwesten" };
                return n[Mathf.RoundToInt(((yaw % 360f) + 360f) % 360f / 45f) % 8] + " (" + Mathf.RoundToInt(yaw) + "°)";
            }
        }

        /// <summary>The Testwiese as a sketch: the objects of the scene (gates, slalom poles, the bando, pallets) drawn on a grid of 10 m.</summary>
        sealed class Meadow
        {
            public readonly MapData Data = new MapData();
            struct Rc { public float x, z, w, d; public Color c; }
            struct Sg { public float x, z, yaw, len; public Color c; }
            readonly List<Rc> rects = new List<Rc>();
            readonly List<Sg> segs = new List<Sg>();
            readonly List<Vector2> poles = new List<Vector2>();
            static GUIStyle gridLabel;

            public Meadow()
            {
                Data.frame = new MapFrame(-45, -30, 100);
                Data.sources = "Testwiese: die Lage der Objekte kommt aus der Szene. Raster 10 m.";
                Data.categories.Add(new MapCategory { id = "tore", name = "Tore", shape = "raute", colour = "E69F00" });
                Data.categories.Add(new MapCategory { id = "hindernis", name = "Bando, Slalom, Paletten", shape = "quadrat", colour = "009E73" });
                Data.categories.Add(new MapCategory { id = "start", name = "Startpunkte", shape = "dreieck", colour = "0072B2" });
                string q = "wiese";
                // gates: the children of "Gates"; the same numbers as Editor/SceneBuilder.cs when the scene has no such object
                var gp = new List<Vector3>(); var gy = new List<float>();
                var gates = GameObject.Find("Gates");
                if (gates != null)
                    foreach (Transform t in gates.transform) { gp.Add(t.position); gy.Add(t.eulerAngles.y); }
                if (gp.Count == 0)
                {
                    gp.AddRange(new[] { new Vector3(0, 0, 14), new Vector3(12, 0, 30), new Vector3(0, 0, 46), new Vector3(-14, 0, 34), new Vector3(-10, 0, 12) });
                    gy.AddRange(new[] { 0f, 50f, 90f, 200f, 250f });
                }
                for (int i = 0; i < gp.Count; i++)
                {
                    float size = i == 2 ? 2.2f : 1.6f;
                    segs.Add(new Sg { x = gp[i].x, z = gp[i].z, yaw = gy[i], len = size, c = i % 2 == 0 ? new Color(1f, 0.55f, 0.1f) : new Color(0.15f, 0.4f, 1f) });
                    Data.entries.Add(new MapEntry
                    {
                        id = "tor" + (i + 1), cat = "tore", name = "Tor " + (i + 1), shortName = "Tor " + (i + 1), x = gp[i].x, z = gp[i].z,
                        text = "Tor " + (i + 1) + " von " + gp.Count + " auf der Wiese, " + size.ToString("0.0") + " m weit" + (i == 2 ? " (das größte)" : "") + ". Die Tore liegen in dieser Nummerierung gegen den Uhrzeigersinn um die Wiese.",
                        tip = "Für 5 Zoll: die Tore der Reihe nach in einem Zug fliegen. Für Whoop: dieselbe Reihenfolge langsam und tief.",
                        quality = q, qualityText = "Lage aus der Szene der Testwiese (Gates).",
                        start = new MapStart { x = gp[i].x, z = gp[i].z - 9f, yaw = 0f, height = 0.3f },
                    });
                }
                // bando
                var bando = GameObject.Find("Bando");
                var bp = bando != null ? bando.transform.position : new Vector3(28, 0, -18);
                rects.Add(new Rc { x = bp.x, z = bp.z, w = 14f, d = 10f, c = new Color(0.55f, 0.56f, 0.58f) });
                Data.entries.Add(new MapEntry
                {
                    id = "bando", cat = "hindernis", name = "Bando", shortName = "Bando", x = bp.x, z = bp.z,
                    text = "Offene Betonstruktur, 14 mal 10 m, drei Etagen zu je 3,2 m mit Säulen, Halbwänden und einer Treppe.",
                    tip = "Für Whoop: zwischen den Säulen durch, Etage für Etage. Für 5 Zoll: über das Dach und an der Außenseite herab.",
                    quality = q, qualityText = "Lage aus der Szene der Testwiese (Bando).",
                    start = new MapStart { x = bp.x, z = bp.z + 14f, yaw = 180f, height = 0.3f },
                });
                // slalom
                var slalom = GameObject.Find("Slalom");
                if (slalom != null) foreach (Transform t in slalom.transform) poles.Add(new Vector2(t.position.x, t.position.z));
                if (poles.Count == 0) for (int i = 0; i < 6; i++) poles.Add(new Vector2(-30f, 5f + i * 7f));
                var mid = poles[poles.Count / 2];
                Data.entries.Add(new MapEntry
                {
                    id = "slalom", cat = "hindernis", name = "Slalom", shortName = "Slalom", x = mid.x, z = mid.y,
                    text = poles.Count + " Stangen, jede 5 m hoch, im Abstand von 7 m.",
                    tip = "Für 5 Zoll: schnelle Wechselkurven. Für Whoop: eng um die Stangen, dann in der Gegenrichtung zurück.",
                    quality = q, qualityText = "Lage aus der Szene der Testwiese (Slalom).",
                    start = new MapStart { x = poles[0].x, z = poles[0].y - 8f, yaw = 0f, height = 0.3f },
                });
                // pallets
                rects.Add(new Rc { x = 10.8f, z = -6f, w = 7f, d = 0.8f, c = new Color(0.55f, 0.42f, 0.28f) });
                Data.entries.Add(new MapEntry
                {
                    id = "paletten", cat = "hindernis", name = "Paletten", shortName = "Paletten", x = 10.8f, z = -6f,
                    text = "Fünf Holzstapel in einer Reihe, 0,8 und 1,6 m hoch im Wechsel.",
                    tip = "Für Whoop: knapp über die Stapel und dazwischen durch. Für 5 Zoll: Kreise über der Reihe.",
                    quality = q, qualityText = "Lage aus der Szene der Testwiese (Paletten).",
                    start = new MapStart { x = 10.8f, z = 0f, yaw = 180f, height = 0.3f },
                });
            }

            public void DrawBase(MapView view, MenuStyle S)
            {
                var old = GUI.color;
                GUI.color = new Color(0.30f, 0.46f, 0.24f, 1f); GUI.DrawTexture(new Rect(0, 0, view.viewW, view.viewH), S.WhiteTex);
                // the frame of the sketch (the real meadow goes on, the sketch ends there)
                view.WorldToScreen(Data.frame.x0, Data.frame.z0 + Data.frame.size, out float fx0, out float fy0);
                view.WorldToScreen(Data.frame.x0 + Data.frame.size, Data.frame.z0, out float fx1, out float fy1);
                GUI.color = new Color(0.36f, 0.54f, 0.28f, 1f); GUI.DrawTexture(new Rect(fx0, fy0, fx1 - fx0, fy1 - fy0), S.WhiteTex);
                // grid every 10 m
                if (gridLabel == null) { gridLabel = new GUIStyle(GUI.skin.label) { fontSize = 10, alignment = TextAnchor.UpperLeft }; gridLabel.normal.textColor = new Color(1, 1, 1, 0.7f); }
                GUI.color = new Color(1, 1, 1, 0.16f);
                for (int gx = (int)Data.frame.x0; gx <= Data.frame.x0 + Data.frame.size; gx += 10)
                {
                    view.WorldToScreen(gx, Data.frame.z0, out float sx, out float sy0); view.WorldToScreen(gx, Data.frame.z0 + Data.frame.size, out _, out float sy1);
                    GUI.DrawTexture(new Rect(sx - 0.5f, sy1, 1f, sy0 - sy1), S.WhiteTex);
                }
                for (int gz = (int)Data.frame.z0; gz <= Data.frame.z0 + Data.frame.size; gz += 10)
                {
                    view.WorldToScreen(Data.frame.x0, gz, out float sx0, out float sy); view.WorldToScreen(Data.frame.x0 + Data.frame.size, gz, out float sx1, out _);
                    GUI.DrawTexture(new Rect(sx0, sy - 0.5f, sx1 - sx0, 1f), S.WhiteTex);
                }
                // the launch pad at the origin
                view.WorldToScreen(0, 0, out float ox, out float oy);
                float p = Mathf.Max(3f, 1.2f * view.Ppm);
                GUI.color = new Color(0.12f, 0.12f, 0.13f, 1f); GUI.DrawTexture(new Rect(ox - p * 0.5f, oy - p * 0.5f, p, p), S.WhiteTex);
                foreach (var r in rects)
                {
                    view.WorldToScreen(r.x - r.w * 0.5f, r.z + r.d * 0.5f, out float x0, out float y0);
                    view.WorldToScreen(r.x + r.w * 0.5f, r.z - r.d * 0.5f, out float x1, out float y1);
                    GUI.color = r.c; GUI.DrawTexture(new Rect(x0, y0, Mathf.Max(3f, x1 - x0), Mathf.Max(3f, y1 - y0)), S.WhiteTex);
                    GUI.color = new Color(0, 0, 0, 0.5f); GUI.DrawTexture(new Rect(x0, y0, Mathf.Max(3f, x1 - x0), 1f), S.WhiteTex); GUI.DrawTexture(new Rect(x0, y1 - 1f, Mathf.Max(3f, x1 - x0), 1f), S.WhiteTex);
                }
                foreach (var pole in poles)
                {
                    view.WorldToScreen(pole.x, pole.y, out float sx, out float sy);
                    GUI.color = new Color(0.1f, 0.1f, 0.12f, 1f); GUI.DrawTexture(new Rect(sx - 3.5f, sy - 3.5f, 7f, 7f), S.WhiteTex);
                    GUI.color = new Color(1f, 0.55f, 0.1f, 1f); GUI.DrawTexture(new Rect(sx - 2.5f, sy - 2.5f, 5f, 5f), S.WhiteTex);
                }
                foreach (var g in segs)
                {
                    view.WorldToScreen(g.x, g.z, out float sx, out float sy);
                    float len = Mathf.Max(8f, g.len * view.Ppm * 2f);
                    var mat = GUI.matrix;
                    MapPage.RotAround(g.yaw, new Vector2(sx, sy));
                    GUI.color = new Color(0.04f, 0.05f, 0.07f, 0.9f); GUI.DrawTexture(new Rect(sx - len * 0.5f - 1f, sy - 3f, len + 2f, 6f), S.WhiteTex);
                    GUI.color = g.c; GUI.DrawTexture(new Rect(sx - len * 0.5f, sy - 2f, len, 4f), S.WhiteTex);
                    GUI.matrix = mat;
                }
                GUI.color = new Color(1, 1, 1, 0.75f);
                for (int gx = (int)Data.frame.x0; gx <= Data.frame.x0 + Data.frame.size; gx += 20)
                {
                    view.WorldToScreen(gx, Data.frame.z0, out float sx, out float sy);
                    if (sx > 0 && sx < view.viewW - 20 && sy > 14 && sy < view.viewH + 14) GUI.Label(new Rect(sx + 2, Mathf.Min(sy, view.viewH) - 14f, 40, 12), gx + " m", gridLabel);
                }
                GUI.color = old;
            }
        }
    }
}
