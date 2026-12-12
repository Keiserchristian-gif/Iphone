using System.IO;
using FPVSim.Core;
using FPVSim.Game;
using NUnit.Framework;
using UnityEngine;

namespace FPVSim.Tests
{
    /// <summary>Saving and loading setups with Unity's JsonUtility (runs only in Unity, not in dotnet test).</summary>
    public class SetupStoreTests
    {
        string dir;

        [SetUp] public void MakeDir() { dir = Path.Combine(Path.GetTempPath(), "fpvsim_setups_" + System.Guid.NewGuid().ToString("N")); }
        [TearDown] public void RemoveDir() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

        [Test]
        public void SaveAndLoad_KeepsMidHoverExpoAndLimit()
        {
            var preset = Presets.Nazgul5();
            var s = SetupData.From(preset);
            s.rates.thrMid = 50; s.rates.thrHover = 21; s.rates.thrExpo = 60;
            s.rates.throttleLimitType = ThrottleLimitType.Clip; s.rates.throttleLimitPercent = 90;
            s.pids.dMin[0] = 33;
            SetupStore.Save(s, dir);
            var back = SetupStore.Load(preset, dir);
            Assert.AreEqual(50f, back.rates.thrMid);
            Assert.AreEqual(21f, back.rates.thrHover);
            Assert.AreEqual(60f, back.rates.thrExpo);
            Assert.AreEqual(ThrottleLimitType.Clip, back.rates.throttleLimitType);
            Assert.AreEqual(90f, back.rates.throttleLimitPercent);
            Assert.AreEqual(33f, back.pids.dMin[0]);
            Assert.AreEqual(Rates.Throttle(s.rates, 0.5f), Rates.Throttle(back.Build().rates, 0.5f), 1e-6f);
        }

        [Test]
        public void SaveAndLoad_WorksForTheNewDrones_AndLeavesTheOldSavesAlone()
        {
            // an old Nazgul save must load exactly as before while the new drones save next to it
            var nazgul = SetupData.From(Presets.Nazgul5());
            nazgul.rates.thrExpo = 45;
            SetupStore.Save(nazgul, dir);
            foreach (var id in new[] { "era5", "air65ii" })
            {
                var preset = Presets.ById(id);
                var s = SetupData.From(preset);
                s.battery = SetupData.Copy(PartsLibrary.Batteries(Presets.ClassOf(id))[1]);
                s.pids.p[0] = 61;
                s.rates.thrMid = 40; s.rates.thrHover = 33;
                SetupStore.Save(s, dir);
                var back = SetupStore.Load(preset, dir);
                Assert.AreEqual(id, back.baseId);
                Assert.AreEqual(s.battery.name, back.battery.name);
                Assert.AreEqual(61f, back.pids.p[0]);
                Assert.AreEqual(40f, back.rates.thrMid);
                Assert.AreEqual(33f, back.rates.thrHover);
                Assert.AreEqual(s.battery.mass, back.Build().battery.mass, 1e-6f);
            }
            Assert.AreEqual(45f, SetupStore.Load(Presets.Nazgul5(), dir).rates.thrExpo);
            // a missing file gives the factory setting
            Assert.AreEqual(Presets.Era5().rates.thrHover, SetupStore.Load(Presets.Era5(), Path.Combine(dir, "leer")).rates.thrHover);
        }

        [Test]
        public void OldSaveWithoutHover_KeepsMid()
        {
            var preset = Presets.Nazgul5();
            var s = SetupData.From(preset);
            s.rates.thrMid = 50; s.rates.thrExpo = 30;
            string json = JsonUtility.ToJson(s, true);
            // a save from before thr_hover existed
            var lines = json.Split('\n');
            json = string.Join("\n", System.Array.FindAll(lines, l => !l.Contains("\"thrHover\"")));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, preset.id + ".json"), json);
            var back = SetupStore.Load(preset, dir);
            Assert.AreEqual(50f, back.rates.thrMid, "MID must not be changed silently");
            Assert.AreEqual(50f, back.rates.thrHover, "Betaflight 4.5 curve: HOVER = MID");
            Assert.AreEqual(30f, back.rates.thrExpo);
        }
    }
}
