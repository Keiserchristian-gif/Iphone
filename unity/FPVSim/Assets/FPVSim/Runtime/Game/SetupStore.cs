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

        public static SetupData Load(QuadSpec preset)
        {
            try
            {
                string p = PathOf(preset.id);
                if (File.Exists(p))
                {
                    var s = JsonUtility.FromJson<SetupData>(File.ReadAllText(p));
                    if (Valid(s, preset.id)) return s;
                    Debug.LogWarning("FPV Sim: Setup " + p + " ist unvollständig, nehme Werkseinstellung");
                }
            }
            catch (System.Exception e) { Debug.LogWarning("FPV Sim: Setup nicht lesbar: " + e.Message); }
            return SetupData.From(preset);
        }

        public static void Save(SetupData s)
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(PathOf(s.baseId), JsonUtility.ToJson(s, true));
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
            s.motor.kv > 0 && s.prop.diameter > 0 && s.battery.cells > 0 && s.frameMass > 0;
    }
}
