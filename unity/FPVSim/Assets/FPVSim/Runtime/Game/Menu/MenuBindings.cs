using System;
using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>The page "Belegung": every action on a switch or button of the radio and on a key, with Lernen, Löschen and a live lamp.</summary>
    public sealed partial class SettingsMenu
    {
        string selAction = "";
        bool bindDirty;

        static readonly string[][] BindGroups =
        {
            new[] { "Flug", Actions.Arm, Actions.Angle, Actions.Turtle },
            new[] { "Neustart und Startpunkte", Actions.Restart, Actions.RestartHere, Actions.RestartStart, Actions.SpawnNext, Actions.SpawnPrev, Actions.SpawnSet },
            new[] { "Kamera", Actions.Camera, Actions.TiltUp, Actions.TiltDown, Actions.Video },
            new[] { "Aufnahme und Anzeige", Actions.Record, Actions.Night, Actions.Osd, Actions.Fps },
            new[] { "Menü und mehr", Actions.Menu, Actions.Overview, Actions.Drone, Actions.Map, Actions.Workshop, Actions.Help },
        };

        void SaveBindings()
        {
            try { RadioInput.SaveProfile(radio.Profile); } catch (Exception e) { Debug.LogWarning("Radio profile not saved: " + e.Message); }
        }

        static string Short(string action)
        {
            switch (action)
            {
                case Actions.Record: return "Aufnahme";
                case Actions.Night: return "Nacht";
                case Actions.Osd: return "OSD sichtbar";
                case Actions.Fps: return "FPS sichtbar";
                case Actions.Angle: return "Angle";
                case Actions.Arm: return "scharf";
                case Actions.Turtle: return "Turtle";
                default: return "aktiv";
            }
        }

        /// <summary>What the pilot reads under the action: how the control acts.</summary>
        static string Mode(ChannelBinding b)
        {
            bool toggle = Actions.KindOf(b.action) == ActionKind.Toggle;
            if (toggle) return b.Kind == BindKind.Button ? "Taster (Druck wechselt)" : "Schalter (an = " + Short(b.action) + ")";
            if (b.Kind == BindKind.Button) return "Taster";
            if (b.Kind == BindKind.Switch3) return "3-Stufen-Schalter, " + (b.Position == 0 ? "unten" : b.Position == 1 ? "Mitte" : "oben");
            return "2-Stufen-Schalter, " + (b.level >= b.rest ? "oben" : "unten");
        }

        bool ActionOn(string id)
        {
            switch (id)
            {
                case Actions.Record: return recorder != null && recorder.Recording;
                case Actions.Night: return Look.Night;
                case Actions.Osd: return osd.visible;
                case Actions.Fps: return MenuPrefs.ShowFps;
                default: return radio.Lit(id);
            }
        }

        void SecBindings()
        {
            Group("Funke");
            Card(() =>
            {
                Row("Gerät", () =>
                {
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(radio.Device != null ? radio.Device.displayName : "keine Funke erkannt", radio.Device != null ? S.Value : S.WarnInline);
                });
                Divider();
                Row("Neustart", () =>
                {
                    GUILayout.Label("2x tippen = zum Startpunkt, 1x = Absturzstelle", S.HintInline);
                    GUILayout.FlexibleSpace();
                    bool dt = radio.Profile?.binds == null || radio.Profile.binds.doubleTapRestart;
                    bool nd = Switch(dt);
                    if (nd != dt && radio.Profile?.binds != null) { radio.Profile.binds.doubleTapRestart = nd; SaveBindings(); }
                });
            });
            if (radio.Device == null)
                GUILayout.Label("Keine Funke gefunden. Per USB anschließen und an der Funke USB-Joystick wählen, dann gehen Schalter und Taster. Tasten gehen immer.", S.Warn);
            if (!string.IsNullOrEmpty(radio.LearnMessage)) GUILayout.Label(radio.LearnMessage, radio.Learning ? S.Hint : S.Hint);
            if (radio.Learning)
                GUILayout.Label(radio.LearnIsKey
                    ? "Jetzt die Taste drücken (Esc bricht ab) … " + radio.LearnSecondsLeft.ToString("0") + " s"
                    : "Jetzt Schalter oder Taster an der Funke betätigen (Sticks nicht bewegen) … " + radio.LearnSecondsLeft.ToString("0") + " s", S.Hint);

            // conflicts
            var set = radio.Profile?.binds;
            if (set != null)
                foreach (var c in set.Conflicts())
                    GUILayout.Label("Achtung: " + Actions.Find(c.a).label + " und " + Actions.Find(c.b).label + " liegen auf demselben Schalter.", S.Warn);
            foreach (var a in Actions.All)
            {
                var others = RadioInput.Keys.ConflictsOf(a.id);
                if (others.Count > 0 && string.CompareOrdinal(a.id, others[0]) < 0)
                    GUILayout.Label("Achtung: " + RadioInput.KeyLabel(RadioInput.Keys.Get(a.id)) + " ist doppelt belegt: " + a.label + " und " + Actions.Find(others[0]).label + ".", S.Warn);
            }

            foreach (var grp in BindGroups)
            {
                Group(grp[0]);
                Card(() =>
                {
                    for (int i = 1; i < grp.Length; i++)
                    {
                        if (i > 1) Divider();
                        BindRow(Actions.Find(grp[i]));
                    }
                });
            }

            Group("Vorschlag");
            Card(() =>
            {
                GUILayout.Space(8);
                GUILayout.Label("RadioMaster Pocket und ähnliche Funken: Scharf auf einen 2-Stufen-Schalter, Angle/Acro und Turtle auf die zwei Enden eines 3-Stufen-Schalters, Neustart und Aufnahme auf Taster oder je einen eigenen Schalter. Die Pocket meldet jeden Schalter als Kanal; mit Lernen findet das Spiel Kanal und Richtung selbst. Nichts wird von allein belegt.", S.Hint);
            });
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Alle Tasten auf Standard", S.Button, GUILayout.Width(220), GUILayout.Height(30))) { RadioInput.Keys.ResetAll(); RadioInput.SaveKeys(); }
            GUILayout.EndHorizontal();
        }

        void BindRow(ActionInfo a)
        {
            var b = radio.Profile?.binds?.Get(a.id);
            bool hasB = b != null && b.Valid;
            bool learnF = radio.Learning && radio.LearnAction == a.id && !radio.LearnIsKey;
            bool learnK = radio.Learning && radio.LearnAction == a.id && radio.LearnIsKey;
            string key = RadioInput.Keys.Get(a.id);
            bool conflict = (hasB && radio.Profile.binds.ConflictsOf(a.id).Count > 0) || RadioInput.Keys.ConflictsOf(a.id).Count > 0;

            GUILayout.BeginHorizontal(GUILayout.Height(58));
            GUILayout.BeginVertical(GUILayout.Width(206), GUILayout.Height(58));
            GUILayout.FlexibleSpace();
            GUILayout.Label(a.label, conflict ? S.ActionLabelWarn : S.ActionLabel, GUILayout.Width(206), GUILayout.Height(20));
            string sub = hasB ? Mode(b) : "";
            if (hasB && a.id == Actions.Record && radio.Eval.Waiting(a.id)) sub = "Schalter steht auf an: erst aus, dann an";
            GUILayout.Label(sub, S.ActionSub, GUILayout.Width(206), GUILayout.Height(20));
            GUILayout.FlexibleSpace();
            GUILayout.EndVertical();

            GUILayout.BeginVertical(GUILayout.Height(58)); GUILayout.FlexibleSpace(); GUILayout.BeginHorizontal();
            string ftxt = learnF ? "Betätigen … " + radio.LearnSecondsLeft.ToString("0") : hasB ? b.path : "Funke lernen";
            if (GUILayout.Button(ftxt, learnF ? S.CellLearn : hasB ? S.CellSet : S.CellEmpty, GUILayout.Height(30), GUILayout.Width(hasB && !learnF ? 104 : 136)))
            {
                if (learnF) radio.CancelLearn(); else { radio.BeginLearn(a.id, false); selAction = a.id; }
            }
            if (hasB && !learnF)
            {
                if (GUILayout.Button("×", S.SmallButton, GUILayout.Width(28), GUILayout.Height(30))) { radio.Profile.binds.Remove(a.id); SaveBindings(); if (selAction == a.id) selAction = ""; }
            }
            GUILayout.EndHorizontal(); GUILayout.FlexibleSpace(); GUILayout.EndVertical();
            GUILayout.Space(8);

            GUILayout.BeginVertical(GUILayout.Height(58)); GUILayout.FlexibleSpace(); GUILayout.BeginHorizontal();
            bool def = RadioInput.Keys.IsDefault(a.id);
            string ktxt = learnK ? "Taste …" : key.Length > 0 ? RadioInput.KeyLabel(key) : "Taste lernen";
            if (GUILayout.Button(ktxt, learnK ? S.CellLearn : key.Length > 0 ? S.CellSet : S.CellEmpty, GUILayout.Height(30), GUILayout.Width(key.Length > 0 && !learnK ? 74 : 104)))
            {
                if (learnK) radio.CancelLearn(); else radio.BeginLearn(a.id, true);
            }
            if (key.Length > 0 && !learnK)
            {
                if (GUILayout.Button("×", S.SmallButton, GUILayout.Width(28), GUILayout.Height(30))) { RadioInput.Keys.Set(a.id, ""); RadioInput.SaveKeys(); }
            }
            else if (key.Length == 0 && !learnK && !def)
            {
                if (GUILayout.Button("↺", S.SmallButton, GUILayout.Width(28), GUILayout.Height(30))) { RadioInput.Keys.ResetToDefault(a.id); RadioInput.SaveKeys(); }
            }
            GUILayout.EndHorizontal(); GUILayout.FlexibleSpace(); GUILayout.EndVertical();
            GUILayout.Space(8);

            GUILayout.BeginVertical(GUILayout.Height(58)); GUILayout.FlexibleSpace();
            GUI.enabled = hasB;
            if (GUILayout.Button("Bereich", selAction == a.id && hasB ? S.SmallOn : S.SmallButton, GUILayout.Width(64), GUILayout.Height(30))) selAction = selAction == a.id ? "" : a.id;
            GUI.enabled = true;
            GUILayout.FlexibleSpace(); GUILayout.EndVertical();
            GUILayout.Space(8);

            GUILayout.BeginVertical(GUILayout.Height(58)); GUILayout.FlexibleSpace();
            GUILayout.Label(GUIContent.none, ActionOn(a.id) ? S.DotOn : S.DotOff, GUILayout.Width(18), GUILayout.Height(18));
            GUILayout.FlexibleSpace(); GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            if (selAction == a.id && hasB) BindDetail(a, b);
        }

        void BindDetail(ActionInfo a, ChannelBinding b)
        {
            Divider();
            Row("Art", () =>
            {
                string[] names = { "Taster", "2-Stufen", "3-Stufen" };
                int[] kinds = { (int)BindKind.Button, (int)BindKind.Switch2, (int)BindKind.Switch3 };
                int cur = Array.IndexOf(kinds, b.kind);
                int n = Segmented(cur, names);
                if (n != cur) { b.kind = kinds[n]; b.Rebuild(); SaveBindings(); }
            });
            float lo = Slider("Aktiv von", b.lo, -1.05f, 1.05f, 0.01f, b.lo.ToString("0.00"));
            if (!Mathf.Approximately(lo, b.lo)) { b.lo = Mathf.Min(lo, b.hi - 0.02f); bindDirty = true; }
            float hi = Slider("Aktiv bis", b.hi, -1.05f, 1.05f, 0.01f, b.hi.ToString("0.00"));
            if (!Mathf.Approximately(hi, b.hi)) { b.hi = Mathf.Max(hi, b.lo + 0.02f); bindDirty = true; }
            if (bindDirty && Event.current.type == EventType.MouseUp) { bindDirty = false; SaveBindings(); }
            Row("Live", () =>
            {
                var r = GUILayoutUtility.GetRect(0, 26, GUILayout.ExpandWidth(true), GUILayout.Height(26));
                float v = radio.ReadChannel(b.path);
                if (Event.current.type == EventType.Repaint)
                {
                    var tr = new Rect(r.x, r.center.y - 5, r.width, 10);
                    S.TrackBar.Draw(tr, GUIContent.none, false, false, false, false);
                    float x0 = tr.x + Mathf.InverseLerp(-1.05f, 1.05f, b.lo) * tr.width, x1 = tr.x + Mathf.InverseLerp(-1.05f, 1.05f, b.hi) * tr.width;
                    var old = GUI.color; GUI.color = new Color(1, 1, 1, 0.9f);
                    S.Fill.Draw(new Rect(x0, tr.y, Mathf.Max(3f, x1 - x0), tr.height), GUIContent.none, false, false, false, false);
                    GUI.color = old;
                    float mx = tr.x + Mathf.InverseLerp(-1.05f, 1.05f, v) * tr.width;
                    GUI.DrawTexture(new Rect(mx - 2, r.y + 1, 4, r.height - 2), b.InRange(v) ? S.AccentTex : S.WhiteTex);
                }
                GUILayout.Label(v.ToString("0.00"), S.Value, GUILayout.Width(MenuStyle.ValueW));
            });
            string note = a.kind == ActionKind.Toggle
                ? (b.Kind == BindKind.Button ? "Taster: jeder Druck schaltet um (" + Short(a.id) + " ein, aus)." : "Schalter: in diesem Bereich ist " + Short(a.id) + " an, sonst aus. Steht der Schalter beim Spielstart schon auf an, passiert nichts, bis er einmal aus und wieder an war.")
                : a.kind == ActionKind.State ? "Aktiv, solange der Schalter in diesem Bereich steht." : "Löst einmal aus, wenn der Wert in den Bereich kommt (Druck oder Umlegen).";
            GUILayout.Label(note, S.Hint);
            foreach (var other in radio.Profile.binds.ConflictsOf(a.id))
                GUILayout.Label("Achtung: liegt auf demselben Schalter wie " + Actions.Find(other).label + ". Anderen Bereich oder Schalter wählen.", S.Warn);
        }
    }
}
