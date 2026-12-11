using System;
using System.Collections.Generic;
using System.Globalization;

namespace FPVSim.Core
{
    /// <summary>
    /// Reads rates, PIDs and a few hardware values from Betaflight CLI text ("diff all", "dump" or single
    /// "set" lines) into a setup. A "diff" only lists values that differ from the defaults, so for a diff
    /// the rate and PID values start from the Betaflight 4.5 defaults before the listed values are applied.
    /// </summary>
    public static class BetaflightCli
    {
        public sealed class Result
        {
            public int applied;
            public int pidProfile, rateProfile;
            public bool wasDiff;
            /// <summary>Firmware version from the "# Betaflight / … 4.5.2 …" header line, empty if none.</summary>
            public string firmware = "";
            /// <summary>True for Betaflight 2025.12 and later (has thr_hover).</summary>
            public bool firmwareHasThrHover;
            /// <summary>craft_name of the flight controller, empty if none.</summary>
            public string craftName = "";
            /// <summary>Number of OSD elements read (all, shown or not) and how many of them the game can draw.</summary>
            public int osdItems, osdItemsShown;
            public readonly List<string> notes = new List<string>();
            public override string ToString() =>
                applied == 0 ? "Keine passenden Werte gefunden."
                : $"{applied} Werte übernommen (PID-Profil {pidProfile + 1}, Rate-Profil {rateProfile + 1})" +
                  (notes.Count > 0 ? "\n" + string.Join("\n", notes) : "");
        }

        static readonly string[] Axes = { "roll", "pitch", "yaw" };

        static void ReadFirmware(string line, Result res)
        {
            // "# Betaflight / STM32F7X2 (S7X2) 4.5.2 Mar 20 2025 / 09:29:41 (…) MSP API: 1.46"
            foreach (var tok in line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = tok.Split('.');
                if (parts.Length < 2 || !int.TryParse(parts[0], out int major) || !int.TryParse(parts[1], out int minor)) continue;
                res.firmware = tok;
                res.firmwareHasThrHover = major > 2025 || (major == 2025 && minor >= 12);
                return;
            }
        }

        public static Result Apply(SetupData setup, string text)
        {
            var res = new Result();
            if (setup == null || string.IsNullOrWhiteSpace(text)) return res;

            // collect values: master section, per pid profile, per rate profile
            var master = new Dictionary<string, string>();
            var pid = new Dictionary<int, Dictionary<string, string>>();
            var rate = new Dictionary<int, Dictionary<string, string>>();
            int curPid = 0, curRate = 0, selPid = 0, selRate = 0;

            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#"))
                {
                    if (line.StartsWith("# diff", StringComparison.OrdinalIgnoreCase)) res.wasDiff = true;
                    else if (line.StartsWith("# Betaflight", StringComparison.OrdinalIgnoreCase)) ReadFirmware(line, res);
                    continue;
                }
                var parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 && parts[0] == "profile" && int.TryParse(parts[1], out var pn))
                { curPid = selPid = pn; continue; }
                if (parts.Length == 2 && parts[0] == "rateprofile" && int.TryParse(parts[1], out var rn))
                { curRate = selRate = rn; continue; }
                if (parts.Length >= 1 && parts[0] == "diff") { res.wasDiff = true; continue; }
                if (!line.StartsWith("set ")) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string key = line.Substring(4, eq - 4).Trim().ToLowerInvariant();
                string val = line.Substring(eq + 1).Trim();
                if (IsRateKey(key)) Get(rate, curRate)[key] = val;
                else if (IsPidKey(key)) Get(pid, curPid)[key] = val;
                else master[key] = val;
            }
            res.pidProfile = selPid;
            res.rateProfile = selRate;

            if (res.wasDiff)
            {
                setup.rates = WithDefaults(setup.rates);
                setup.pids = WithDefaults(setup.pids);
            }

            var r = rate.TryGetValue(selRate, out var rv) ? rv : new Dictionary<string, string>();
            var p = pid.TryGetValue(selPid, out var pv) ? pv : new Dictionary<string, string>();

            // rates
            if (r.TryGetValue("rates_type", out var rt))
            {
                if (TryRatesType(rt, out var type)) { setup.rates.type = type; res.applied++; }
                else res.notes.Add($"Rate-Typ {rt} ist unbekannt (BETAFLIGHT, RACEFLIGHT, KISS, ACTUAL oder QUICK).");
            }

            // simplified tuning sliders first: with the sliders active they give the PID table, values listed
            // explicitly below (p_roll ...) still win
            if (setup.pids.dMin == null || setup.pids.dMin.Length != 3) setup.pids.dMin = new float[3];
            int sliders = 0;
            if (p.TryGetValue("simplified_pids_mode", out var sm))
            {
                if (TryPidsMode(sm, out var mode)) { setup.pids.simplifiedMode = mode; sliders++; }
                else res.notes.Add($"simplified_pids_mode {sm} ist unbekannt (OFF, RP oder RPY).");
            }
            sliders += Set(p, "simplified_master_multiplier", v => setup.pids.simplifiedMaster = v);
            sliders += Set(p, "simplified_pi_gain", v => setup.pids.simplifiedPiGain = v);
            sliders += Set(p, "simplified_i_gain", v => setup.pids.simplifiedIGain = v);
            sliders += Set(p, "simplified_d_gain", v => setup.pids.simplifiedDGain = v);
            sliders += Set(p, "simplified_dmax_gain", v => setup.pids.simplifiedDMaxGain = v);
            sliders += Set(p, "simplified_feedforward_gain", v => setup.pids.simplifiedFeedforwardGain = v);
            sliders += Set(p, "simplified_pitch_d_gain", v => setup.pids.simplifiedPitchDGain = v);
            sliders += Set(p, "simplified_pitch_pi_gain", v => setup.pids.simplifiedPitchPiGain = v);
            res.applied += sliders;
            if (setup.pids.simplifiedMode != SimplifiedPidsMode.Off && sliders > 0)
            {
                SimplifiedTuning.Apply(setup.pids);
                res.notes.Add($"PID-Slider aktiv ({setup.pids.simplifiedMode}): PID-Tabelle aus den Slidern berechnet.");
            }
            else if (sliders > 0)
                res.notes.Add("PID-Slider sind aus (simplified_pids_mode OFF): es zählt die PID-Tabelle.");
            for (int a = 0; a < 3; a++)
            {
                res.applied += Set(r, Axes[a] + "_rc_rate", v => setup.rates.rcRate[a] = v);
                res.applied += Set(r, Axes[a] + "_srate", v => setup.rates.srate[a] = v);
                res.applied += Set(r, Axes[a] + "_expo", v => setup.rates.expo[a] = v);
                res.applied += Set(p, "p_" + Axes[a], v => setup.pids.p[a] = v);
                res.applied += Set(p, "i_" + Axes[a], v => setup.pids.i[a] = v);
                res.applied += Set(p, "d_" + Axes[a], v => setup.pids.d[a] = v);          // D Max
                res.applied += Set(p, "d_min_" + Axes[a], v => setup.pids.dMin[a] = v);   // base D
                res.applied += Set(p, "f_" + Axes[a], v => setup.pids.f[a] = v);
            }
            res.applied += Set(r, "thr_mid", v => setup.rates.thrMid = v);
            res.applied += Set(r, "thr_expo", v => setup.rates.thrExpo = v);
            // thr_hover exists from Betaflight 2025.12 on (a 2025.12 diff leaves it out at its default 50, which the
            // defaults above already hold). Before, the curve pivots at (thr_mid, thr_mid): HOVER = MID, MID unchanged.
            if (r.ContainsKey("thr_hover")) res.applied += Set(r, "thr_hover", v => setup.rates.thrHover = v);
            else if (!res.firmwareHasThrHover && (r.ContainsKey("thr_mid") || res.wasDiff))
            {
                setup.rates.thrHover = setup.rates.thrMid;
                res.notes.Add("Betaflight 4.x kennt kein thr_hover: HOVER = MID gesetzt, so fliegt die Gaskurve wie auf deinem Quad. " +
                              "Im Reiter Rates kannst du HOVER auf das Schwebegas der Drohne stellen, dann schwebt sie bei MID.");
            }
            res.applied += Set(r, "throttle_limit_percent", v => setup.rates.throttleLimitPercent = v);
            if (r.TryGetValue("throttle_limit_type", out var tl))
            {
                switch (tl.Trim().ToUpperInvariant())
                {
                    case "OFF": setup.rates.throttleLimitType = ThrottleLimitType.Off; res.applied++; break;
                    case "SCALE": setup.rates.throttleLimitType = ThrottleLimitType.Scale; res.applied++; break;
                    case "CLIP": setup.rates.throttleLimitType = ThrottleLimitType.Clip; res.applied++; break;
                    default: res.notes.Add($"throttle_limit_type {tl} ist unbekannt (OFF, SCALE oder CLIP)."); break;
                }
            }
            if (r.TryGetValue("quickrates_rc_expo", out var qe))
            { setup.rates.quickRcExpo = qe.Trim().Equals("ON", StringComparison.OrdinalIgnoreCase); res.applied++; }
            res.applied += Set(p, "angle_limit", v => setup.pids.angleLimit = v);
            res.applied += Set(p, "angle_p_gain", v => setup.pids.angleStrength = v);
            res.applied += Set(p, "angle_strength", v => setup.pids.angleStrength = v);
            res.applied += Set(p, "tpa_rate", v => setup.pids.tpaRate = v);
            res.applied += Set(p, "tpa_breakpoint", v => setup.pids.tpaBreakpoint = v);
            res.applied += Set(p, "d_max_gain", v => setup.pids.dMaxGain = v);
            res.applied += Set(p, "d_max_advance", v => setup.pids.dMaxAdvance = v);

            // name and OSD of the real flight controller
            if (master.TryGetValue("craft_name", out var cn))
            {
                string n = cn.Trim();
                setup.craftName = n == "-" ? "" : n;
                res.craftName = setup.craftName;
                if (res.craftName.Length > 0) res.applied++;
            }
            ReadOsd(master, setup, res);

            // hardware (master section)
            res.applied += Set(master, "dshot_idle_value", v => setup.pids.idle = v / 100f);
            res.applied += Set(master, "gyro_lpf1_static_hz", v => { if (v > 0) setup.pids.gyroLpfHz = v; });
            res.applied += Set(master, "dterm_lpf1_static_hz", v => { if (v > 0) setup.pids.dtermLpfHz = v; });
            if (master.TryGetValue("yaw_motors_reversed", out var rev))
            { setup.propsOut = rev.Equals("ON", StringComparison.OrdinalIgnoreCase); res.applied++; }
            res.applied += Set(master, "motor_kv", v =>
            {
                // only the rpm-filter KV; it is a hint, the motor model keeps its other values
                if (v > 500 && MathF.Abs(v - setup.motor.kv) > 1f)
                {
                    res.notes.Add($"Motor-KV aus Betaflight übernommen: {v:F0} (vorher {setup.motor.kv:F0}).");
                    setup.motor.kv = v;
                    int cut = setup.motor.name.IndexOf(" → ");
                    string baseName = cut >= 0 ? setup.motor.name.Substring(0, cut) : setup.motor.name;
                    setup.motor.name = baseName + " → " + v.ToString("F0", CultureInfo.InvariantCulture) + "KV";
                }
            });
            return res;
        }

        static void ReadOsd(Dictionary<string, string> master, SetupData setup, Result res)
        {
            var items = new List<OsdItem>();
            foreach (var kv in master)
            {
                string k = kv.Key;
                if (!k.StartsWith("osd_") || !k.EndsWith("_pos")) continue;
                if (!int.TryParse(kv.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int raw)) continue;
                items.Add(OsdLayout.Decode(k.Substring(4, k.Length - 8), raw));
            }
            if (items.Count == 0) return;

            // the character grid: an explicit canvas, else the HD or analog default of Betaflight (osd.h)
            int cols = 30, rows = 16;
            if (master.TryGetValue("vcd_video_system", out var vs))
            {
                string v = vs.Trim().ToUpperInvariant();
                if (v == "HD") { cols = 53; rows = 20; }
                else if (v == "NTSC") rows = 13;
            }
            if (master.TryGetValue("osd_canvas_width", out var cw) && int.TryParse(cw.Trim(), out int w) && w > 0) cols = w;
            if (master.TryGetValue("osd_canvas_height", out var ch) && int.TryParse(ch.Trim(), out int h) && h > 0) rows = h;

            setup.osd = new OsdLayout { cols = cols, rows = rows, items = items.ToArray() };
            res.osdItems = items.Count;
            foreach (var i in items) if (i.visible && OsdLayout.IsSupported(i.id)) res.osdItemsShown++;
            res.applied++;
            res.notes.Add($"OSD übernommen: {res.osdItemsShown} Elemente werden angezeigt, Raster {cols}×{rows}. " +
                          "Elemente, die das Spiel nicht kennt, bleiben aus.");
        }

        static bool IsRateKey(string k) =>
            k == "rates_type" || k == "thr_mid" || k == "thr_expo" || k == "thr_hover" || k == "throttle_limit_type" ||
            k == "throttle_limit_percent" || k == "quickrates_rc_expo" || k.EndsWith("_rc_rate") || k.EndsWith("_srate") ||
            ((k.StartsWith("roll_") || k.StartsWith("pitch_") || k.StartsWith("yaw_")) && k.EndsWith("_expo"));

        static bool IsPidKey(string k)
        {
            foreach (var a in Axes)
                if (k == "p_" + a || k == "i_" + a || k == "d_" + a || k == "f_" + a || k == "d_min_" + a) return true;
            if (k == "d_max_gain" || k == "d_max_advance") return true;
            if (k.StartsWith("simplified_")) return !k.Contains("gyro_filter"); // the gyro filter slider is not per profile
            return k.StartsWith("angle_") || k.StartsWith("tpa_");
        }

        static bool TryRatesType(string s, out RatesType type)
        {
            switch (s.Trim().ToUpperInvariant())
            {
                case "BETAFLIGHT": type = RatesType.Betaflight; return true;
                case "RACEFLIGHT": type = RatesType.Raceflight; return true;
                case "KISS": type = RatesType.Kiss; return true;
                case "ACTUAL": type = RatesType.Actual; return true;
                case "QUICK": type = RatesType.Quick; return true;
                default: type = RatesType.Actual; return false;
            }
        }

        static bool TryPidsMode(string s, out SimplifiedPidsMode mode)
        {
            switch (s.Trim().ToUpperInvariant())
            {
                case "OFF": mode = SimplifiedPidsMode.Off; return true;
                case "RP": mode = SimplifiedPidsMode.RP; return true;
                case "RPY": mode = SimplifiedPidsMode.RPY; return true;
                default: mode = SimplifiedPidsMode.Off; return false;
            }
        }

        static Dictionary<string, string> Get(Dictionary<int, Dictionary<string, string>> d, int k)
        {
            if (!d.TryGetValue(k, out var v)) d[k] = v = new Dictionary<string, string>();
            return v;
        }

        static int Set(Dictionary<string, string> d, string key, Action<float> apply)
        {
            if (!d.TryGetValue(key, out var s)) return 0;
            if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return 0;
            apply(v);
            return 1;
        }

        static RateSpec WithDefaults(RateSpec old) => new RateSpec();  // Betaflight 4.5 defaults
        static PidSpec WithDefaults(PidSpec old)
        {
            // Betaflight 4.5 defaults; filter values are not part of the flight feel the diff describes, keep them
            // (in Betaflight the sliders are on by default: RPY with every slider at 1.0, which gives exactly the default table)
            return new PidSpec
            {
                gyroLpfHz = old.gyroLpfHz, dtermLpfHz = old.dtermLpfHz, rcSmoothingHz = old.rcSmoothingHz,
                simplifiedMode = SimplifiedPidsMode.RPY,
            };
        }
    }
}
