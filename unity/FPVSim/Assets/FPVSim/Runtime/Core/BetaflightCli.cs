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
            public readonly List<string> notes = new List<string>();
            public override string ToString() =>
                applied == 0 ? "Keine passenden Werte gefunden."
                : $"{applied} Werte übernommen (PID-Profil {pidProfile + 1}, Rate-Profil {rateProfile + 1})" +
                  (notes.Count > 0 ? "\n" + string.Join("\n", notes) : "");
        }

        static readonly string[] Axes = { "roll", "pitch", "yaw" };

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
                if (rt.Equals("ACTUAL", StringComparison.OrdinalIgnoreCase)) { setup.rates.type = RatesType.Actual; res.applied++; }
                else if (rt.Equals("BETAFLIGHT", StringComparison.OrdinalIgnoreCase)) { setup.rates.type = RatesType.Betaflight; res.applied++; }
                else res.notes.Add($"Rate-Typ {rt} wird noch nicht unterstützt, bitte ACTUAL oder BETAFLIGHT nutzen.");
            }
            for (int a = 0; a < 3; a++)
            {
                res.applied += Set(r, Axes[a] + "_rc_rate", v => setup.rates.rcRate[a] = v);
                res.applied += Set(r, Axes[a] + "_srate", v => setup.rates.srate[a] = v);
                res.applied += Set(r, Axes[a] + "_expo", v => setup.rates.expo[a] = v);
                res.applied += Set(p, "p_" + Axes[a], v => setup.pids.p[a] = v);
                res.applied += Set(p, "i_" + Axes[a], v => setup.pids.i[a] = v);
                res.applied += Set(p, "d_" + Axes[a], v => setup.pids.d[a] = v);
                res.applied += Set(p, "f_" + Axes[a], v => setup.pids.f[a] = v);
            }
            res.applied += Set(r, "thr_mid", v => setup.rates.thrMid = v);
            res.applied += Set(r, "thr_expo", v => setup.rates.thrExpo = v);
            res.applied += Set(p, "angle_limit", v => setup.pids.angleLimit = v);
            res.applied += Set(p, "angle_p_gain", v => setup.pids.angleStrength = v);
            res.applied += Set(p, "angle_strength", v => setup.pids.angleStrength = v);
            res.applied += Set(p, "tpa_rate", v => setup.pids.tpaRate = v);
            res.applied += Set(p, "tpa_breakpoint", v => setup.pids.tpaBreakpoint = v);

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

        static bool IsRateKey(string k) =>
            k == "rates_type" || k == "thr_mid" || k == "thr_expo" || k.EndsWith("_rc_rate") || k.EndsWith("_srate") ||
            ((k.StartsWith("roll_") || k.StartsWith("pitch_") || k.StartsWith("yaw_")) && k.EndsWith("_expo"));

        static bool IsPidKey(string k)
        {
            foreach (var a in Axes)
                if (k == "p_" + a || k == "i_" + a || k == "d_" + a || k == "f_" + a || k == "d_min_" + a) return true;
            return k.StartsWith("angle_") || k.StartsWith("tpa_");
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
            return new PidSpec { gyroLpfHz = old.gyroLpfHz, dtermLpfHz = old.dtermLpfHz, rcSmoothingHz = old.rcSmoothingHz };
        }
    }
}
