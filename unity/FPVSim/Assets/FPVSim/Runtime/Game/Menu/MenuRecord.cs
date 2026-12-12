using System;
using System.Diagnostics;
using System.IO;
using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>The page "Aufnahme": start and stop, frame rate, OSD and badge in the video, where the files go.</summary>
    public sealed partial class SettingsMenu
    {
        string pathText = "";
        bool pathInit;

        static bool OnMac => Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor;

        void SecRecord()
        {
            string dir = recorder.TargetDir(out bool fellBack);
            if (!pathInit) { pathText = dir; pathInit = true; }
            string recKey = RadioInput.KeyLabel(RadioInput.Keys.Get(Actions.Record));
            var rb = radio.Profile?.binds?.Get(Actions.Record);

            Group("Aufnahme");
            Card(() =>
            {
                Row("Status", () =>
                {
                    if (recorder.Recording) GUILayout.Label("● REC  " + RecMath.Clock(recorder.Elapsed), S.RecLabel);
                    else if (recorder.Finishing) GUILayout.Label("wird gespeichert …", S.HintInline);
                    else GUILayout.Label(recorder.Supported ? "bereit" : "nicht verfügbar", S.HintInline);
                    GUILayout.FlexibleSpace();
                    GUI.enabled = recorder.Supported && !recorder.Finishing;
                    if (GUILayout.Button(recorder.Recording ? "Aufnahme stoppen" : "Aufnahme starten", recorder.Recording ? S.ButtonPrimary : S.Button, GUILayout.Width(190), GUILayout.Height(30)))
                    {
                        recorder.Toggle();
                        if (recorder.Recording && !RecPrefs.WithOsd) { }   // the OSD goes off with the first frame, the menu stays
                    }
                    GUI.enabled = true;
                });
                Divider();
                Row("Taste", () =>
                {
                    GUILayout.Label(recKey.Length > 0 ? recKey : "nicht belegt", S.Value);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label("ändern unter Belegung", S.HintInline);
                });
                Divider();
                Row("Funke", () =>
                {
                    GUILayout.Label(rb != null && rb.Valid ? Mode(rb) : "nicht belegt", rb != null && rb.Valid ? S.Value : S.HintInline);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Belegen", S.Button, GUILayout.Width(120), GUILayout.Height(30))) section = IndexOf("Belegung");
                });
            });
            if (!recorder.Supported) GUILayout.Label("Aufnahme gibt es nur auf dem Mac (macOS, Apple-Chip). Hier ist das Aufnahme-Plugin nicht geladen.", S.Warn);
            else if (!string.IsNullOrEmpty(recorder.LastMessage)) GUILayout.Label(recorder.LastMessage, S.Hint);
            GUILayout.Label("Schalter an der Funke: an = Aufnahme läuft, aus = Stopp. Taster: jeder Druck wechselt. Aufnahmen unter einer halben Sekunde werden nicht gespeichert.", S.Hint);

            Group("Qualität");
            Card(() =>
            {
                Row("Bildrate", () =>
                {
                    int i = Segmented(RecPrefs.Fps == 60 ? 1 : 0, new[] { "30 Bilder/s", "60 Bilder/s" });
                    if (i != (RecPrefs.Fps == 60 ? 1 : 0)) RecPrefs.Fps = i == 1 ? 60 : 30;
                });
                Divider();
                Row("OSD im Video", () =>
                {
                    GUILayout.Label(RecPrefs.WithOsd ? "wie du es siehst" : "OSD ist während der Aufnahme aus", S.HintInline);
                    GUILayout.FlexibleSpace();
                    bool w = RecPrefs.WithOsd; bool nw = Switch(w);
                    if (nw != w) RecPrefs.WithOsd = nw;
                });
                Divider();
                Row("REC-Anzeige im Video", () =>
                {
                    GUILayout.Label(RecPrefs.BadgeInVideo ? "REC und Zeit sind im Bild" : "REC steht über dem Fenster, nicht im Video", S.HintInline);
                    GUILayout.FlexibleSpace();
                    bool w = RecPrefs.BadgeInVideo; bool nw = Switch(w);
                    if (nw != w) RecPrefs.BadgeInVideo = nw;
                });
            });
            GUILayout.Label("Format: H.264 in einer MP4-Datei, 1920 × 1080, ohne Ton (der Motorsound fehlt noch). Das Fenster wird auf 16:9 zugeschnitten. Das Menü ist nie im Video.", S.Hint);

            Group("Speicherort");
            Card(() =>
            {
                GUILayout.Space(8);
                GUILayout.Label("Aktueller Ordner", S.GroupTitle);
                GUILayout.Label(dir, S.Desc);
                if (fellBack) GUILayout.Label("iCloud Drive (CLAUDE) wurde nicht gefunden, deshalb gilt dieser lokale Ordner.", S.Warn);
                GUILayout.Space(6);
                GUILayout.BeginHorizontal(GUILayout.Height(34));
                GUI.SetNextControlName("recpath");
                pathText = GUILayout.TextField(pathText, 400, S.Input, GUILayout.Height(32), GUILayout.ExpandWidth(true));
                GUILayout.Space(8);
                if (GUILayout.Button("Übernehmen", S.Button, GUILayout.Width(110), GUILayout.Height(32)))
                {
                    string def = RecPaths.DefaultTarget(ScreenRecorder.Home());
                    RecPrefs.Dir = pathText.Trim() == def ? "" : pathText.Trim();
                    GUI.FocusControl(null);
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(8);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Standard (iCloud)", S.Button, GUILayout.Height(30), GUILayout.ExpandWidth(true)))
                { RecPrefs.Dir = ""; pathInit = false; GUI.FocusControl(null); }
                GUILayout.Space(6);
                if (GUILayout.Button("Im Finder zeigen", S.Button, GUILayout.Height(30), GUILayout.ExpandWidth(true))) ShowInFinder(dir);
                GUILayout.EndHorizontal();
                GUILayout.Space(8);
            });
            GUILayout.Label("Standard ist iCloud Drive: CLAUDE, FPV Koblenz, Aufnahmen. Während der Aufnahme liegt die Datei lokal in Filme/FPV Koblenz und kommt erst fertig in den Zielordner, damit iCloud keine halbe Datei hochlädt.", S.Hint);
        }

        void ShowInFinder(string dir)
        {
            if (!OnMac) return;
            try
            {
                string last = recorder.LastFile;
                if (!string.IsNullOrEmpty(last) && File.Exists(last)) Process.Start("open", "-R \"" + last + "\"");
                else { Directory.CreateDirectory(dir); Process.Start("open", "\"" + dir + "\""); }
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("FPV Sim: Finder: " + e.Message); }
        }
    }
}
