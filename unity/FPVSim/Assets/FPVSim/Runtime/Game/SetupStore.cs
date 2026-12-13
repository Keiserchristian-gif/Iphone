using System.IO;
using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>One JSON file per drone in the player's data folder (…/setups/&lt;id&gt;.json).</summary>
    public static class SetupStore
    {
        static string Dir => Path.Combine(Application.persistentDataPath, "setups");
        static string PathOf(string id) => Path.Combine(Dir, id + ".json");

        // global (not per drone) game settings, kept in PlayerPrefs
        const string DamageKey = "fpvsim.damage", SensitivityKey = "fpvsim.impactSensitivity";
        public static bool DamageEnabled
        {
            get => PlayerPrefs.GetInt(DamageKey, 1) != 0;
            set { PlayerPrefs.SetInt(DamageKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        public static float ImpactSensitivity
        {
            get => DamageRules.ClampSensitivity(PlayerPrefs.GetFloat(SensitivityKey, DamageRules.DefaultSensitivity));
            set { PlayerPrefs.SetFloat(SensitivityKey, DamageRules.ClampSensitivity(value)); PlayerPrefs.Save(); }
        }

        public static SetupData Load(QuadSpec preset) => Load(preset, Dir);

        /// <summary>Load from a given folder (tests use a temporary one).</summary>
        public static SetupData Load(QuadSpec preset, string dir)
        {
            try
            {
                string p = Path.Combine(dir, preset.id + ".json");
                if (File.Exists(p))
                {
                    string json = File.ReadAllText(p);
                    var s = JsonUtility.FromJson<SetupData>(json);
                    // saved before Betaflight's d_min and the PID sliders existed: the saved D becomes D Max
                    if (s?.pids != null && (!json.Contains("\"dMin\"") || s.pids.dMin == null || s.pids.dMin.Length != 3))
                        s.pids.MigrateFromOldSave(preset.pids);
                    // saved before the Betaflight 2025.12 throttle curve (thr_hover): HOVER = MID, MID stays as saved
                    if (s != null && !json.Contains("\"thrHover\"")) s.FillMissingThrHover();
                    if (Valid(s, preset.id)) { s.NeutralizePartNames(); return s; }
                    Debug.LogWarning("FPV Sim: Setup " + p + " ist unvollständig, nehme Werkseinstellung");
                }
            }
            catch (System.Exception e) { Debug.LogWarning("FPV Sim: Setup nicht lesbar: " + e.Message); }
            return SetupData.From(preset);
        }

        public static void Save(SetupData s) => Save(s, Dir);

        public static void Save(SetupData s, string dir)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, s.baseId + ".json"), JsonUtility.ToJson(s, true));
        }

        public static void Delete(string id)
        {
            string p = PathOf(id);
            if (File.Exists(p)) File.Delete(p);
        }

        static bool Valid(SetupData s, string id) =>
            s != null && s.baseId == id && s.motor != null && s.prop != null && s.battery != null &&
            s.rates?.rcRate?.Length == 3 && s.rates.srate?.Length == 3 && s.rates.expo?.Length == 3 &&
            s.pids?.p?.Length == 3 && s.pids.i?.Length == 3 && s.pids.d?.Length == 3 && s.pids.f?.Length == 3 &&
            s.pids.dMin?.Length == 3 &&
            s.motor.kv > 0 && s.prop.diameter > 0 && s.battery.cells > 0 && s.frameMass > 0;
    }
}
