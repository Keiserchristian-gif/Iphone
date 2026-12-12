using FPVSim.Core;
using FPVSim.Game;
using NUnit.Framework;
using UnityEngine;

namespace FPVSim.Tests
{
    /// <summary>Radio profiles with Unity's JsonUtility: an old profile (before the bindings) keeps working, new bindings survive saving.</summary>
    public class RadioProfileTests
    {
        const string OldProfile = "{\"deviceKey\":\"x\",\"deviceName\":\"Pocket\",\"throttle\":{\"path\":\"stick/y\",\"min\":-1,\"max\":1,\"center\":-1,\"invert\":false}," +
            "\"arm\":{\"path\":\"rz\",\"offValue\":-1,\"onValue\":1},\"angleMode\":{\"path\":\"slider\",\"offValue\":-1,\"onValue\":1}," +
            "\"reset\":{\"path\":\"button3\",\"offValue\":0,\"onValue\":1},\"turtle\":{\"path\":\"\",\"offValue\":0,\"onValue\":1},\"deadband\":0.01}";

        [Test]
        public void OldProfile_IsMigratedWithoutSettingUpAgain()
        {
            var p = JsonUtility.FromJson<RadioProfile>(OldProfile);
            Assert.AreEqual(0, p.binds.version, "an old file has no bindings");
            p.EnsureBindings();
            Assert.AreEqual(BindingSet.CurrentVersion, p.binds.version);
            Assert.AreEqual("rz", p.binds.Get(Actions.Arm).path);
            Assert.AreEqual("slider", p.binds.Get(Actions.Angle).path);
            Assert.AreEqual("button3", p.binds.Get(Actions.Restart).path);
            Assert.AreEqual(BindKind.Button, p.binds.Get(Actions.Restart).Kind);
            Assert.IsNull(p.binds.Get(Actions.Turtle));
        }

        [Test]
        public void Bindings_SurviveJson()
        {
            var p = JsonUtility.FromJson<RadioProfile>(OldProfile);
            p.EnsureBindings();
            var rec = new ChannelBinding { action = Actions.Record, path = "dial", rest = -1f, level = 1f, Kind = BindKind.Switch2 };
            rec.Rebuild();
            p.binds.Set(rec);
            p.binds.doubleTapRestart = false;
            var q = JsonUtility.FromJson<RadioProfile>(JsonUtility.ToJson(p));
            q.EnsureBindings();
            Assert.AreEqual("dial", q.binds.Get(Actions.Record).path);
            Assert.IsTrue(q.binds.Get(Actions.Record).InRange(1f));
            Assert.IsFalse(q.binds.doubleTapRestart);
            Assert.AreEqual(p.binds.items.Count, q.binds.items.Count, "nothing migrated twice");
        }
    }
}
