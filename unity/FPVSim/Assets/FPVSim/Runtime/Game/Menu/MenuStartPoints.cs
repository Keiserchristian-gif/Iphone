using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>The page "Startpunkte": the places of this map, choose, set here, rename, delete, reset.</summary>
    public sealed partial class SettingsMenu
    {
        int renaming = -1;
        string renameText = "";
        bool confirmReset;

        void SecStartPoints()
        {
            var l = startPoints.List;
            string map = startPoints.Map == "Koblenz" ? "Koblenz Altstadt" : startPoints.Map == "Wiese" ? "Testwiese" : startPoints.Map;
            string setKey = RadioInput.KeyLabel(RadioInput.Keys.Get(Actions.SpawnSet));
            Group("Aktiver Startpunkt  ·  " + map);
            Card(() =>
            {
                Row("Aktiv", () =>
                {
                    GUILayout.Label(l.Active != null ? l.Active.name : "-", S.Value);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label((l.active + 1) + " von " + l.Count, S.HintInline);
                });
                Divider();
                Row("Aktionen", () =>
                {
                    if (GUILayout.Button("Hier setzen (" + setKey + ")", S.Button, GUILayout.Height(30), GUILayout.ExpandWidth(true))) setStartHere();
                    GUILayout.Space(6);
                    if (GUILayout.Button("Zum Startpunkt", S.Button, GUILayout.Height(30), GUILayout.ExpandWidth(true))) resetStart();
                });
            });
            GUILayout.Label("Der Neustart am Startpunkt (2x R, Taster an der Funke) und der Start der Karte nehmen den aktiven Punkt. Neue Punkte entstehen dort, wo die Drohne steht, nur auf festem Boden: nicht im Wasser und nicht in Gebäuden.", S.Hint);

            Group("Startpunkte dieser Karte");
            Card(() =>
            {
                for (int i = 0; i < l.Count; i++)
                {
                    var p = l.points[i];
                    if (i > 0) Divider();
                    GUILayout.BeginHorizontal(GUILayout.Height(44));
                    if (renaming == i)
                    {
                        GUILayout.BeginVertical(); GUILayout.FlexibleSpace();
                        GUI.SetNextControlName("rename");
                        var e = Event.current;
                        bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
                        bool esc = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
                        renameText = GUILayout.TextField(renameText, 40, S.Input, GUILayout.Height(32), GUILayout.Width(380));
                        if (GUI.GetNameOfFocusedControl() != "rename" && e.type == EventType.Repaint && renamingFresh) { GUI.FocusControl("rename"); renamingFresh = false; }
                        GUILayout.FlexibleSpace(); GUILayout.EndVertical();
                        GUILayout.Space(8);
                        GUILayout.BeginVertical(); GUILayout.FlexibleSpace();
                        bool ok = GUILayout.Button("OK", S.ButtonPrimary, GUILayout.Width(70), GUILayout.Height(32));
                        GUILayout.FlexibleSpace(); GUILayout.EndVertical();
                        if (ok || enter) { l.Rename(i, renameText); startPoints.Save(); renaming = -1; GUI.FocusControl(null); if (enter) e.Use(); }
                        else if (esc) { renaming = -1; GUI.FocusControl(null); e.Use(); }
                    }
                    else
                    {
                        GUILayout.BeginVertical(); GUILayout.FlexibleSpace();
                        if (GUILayout.Button((i + 1) + "   " + p.name, i == l.active ? S.SegOn : S.SegOff, GUILayout.Height(32), GUILayout.Width(250)))
                        { selectStart(i); }
                        GUILayout.FlexibleSpace(); GUILayout.EndVertical();
                        GUILayout.Space(8);
                        GUILayout.BeginVertical(GUILayout.Width(120)); GUILayout.FlexibleSpace();
                        GUILayout.Label(Compass(p.yaw) + "  ·  " + (p.trusted && p.name.StartsWith(StartPointList.CustomPrefix) ? "eigener" : "Karte"), S.HintInline, GUILayout.Width(120), GUILayout.Height(20));
                        GUILayout.FlexibleSpace(); GUILayout.EndVertical();
                        GUILayout.BeginVertical(); GUILayout.FlexibleSpace();
                        if (GUILayout.Button("Umbenennen", S.SmallButton, GUILayout.Width(100), GUILayout.Height(32))) { renaming = i; renameText = p.name; renamingFresh = true; }
                        GUILayout.FlexibleSpace(); GUILayout.EndVertical();
                        GUILayout.Space(6);
                        GUILayout.BeginVertical(); GUILayout.FlexibleSpace();
                        GUI.enabled = l.Count > 1;
                        if (GUILayout.Button("Löschen", S.SmallButton, GUILayout.Width(80), GUILayout.Height(32))) removeStart(i);
                        GUI.enabled = true;
                        GUILayout.FlexibleSpace(); GUILayout.EndVertical();
                    }
                    GUILayout.EndHorizontal();
                }
            });
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(confirmReset ? "Wirklich alle zurücksetzen?" : "Alle zurücksetzen", confirmReset ? S.ButtonPrimary : S.Button, GUILayout.Width(240), GUILayout.Height(32)))
            {
                if (confirmReset) { resetAllStarts(); confirmReset = false; renaming = -1; } else confirmReset = true;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            GUILayout.Label("Der gewählte Punkt ist im Spiel als Fadenkreuz markiert. Mit den Tasten , und . wählst du ihn auch ohne Menü.", S.Hint);
        }

        bool renamingFresh;

        static string Compass(float yaw)
        {
            string[] n = { "N", "NO", "O", "SO", "S", "SW", "W", "NW" };
            return n[Mathf.RoundToInt(yaw / 45f) % 8] + " " + Mathf.RoundToInt(yaw) + "°";
        }
    }
}
