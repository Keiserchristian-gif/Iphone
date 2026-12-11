using System.Collections.Generic;
using FPVSim.Core;
using NUnit.Framework;

namespace FPVSim.Tests
{
    /// <summary>Reading a real flight controller over a serial line (a fake one here), craft name and OSD from "diff all".</summary>
    public class DroneReadTests
    {
        /// <summary>Betaflight's own encoding of an element position (osd.h: OSD_POS plus the profile 1 flag).</summary>
        static int Pos(int x, int y, bool visible) =>
            (x & 0x1F) | (((x) << 5) & 0x400) | ((y & 0x1F) << 5) | (visible ? 0x0800 : 0);

        static string Dump(params string[] extra) =>
            "\n# Betaflight / STM32F7X2 (S7X2) 4.5.2 Mar 20 2025 / 09:29:41 (abc) MSP API: 1.46\n" +
            "# config: manufacturer_id: IFRC, board_name: BLITZF722\n\n# diff all\n\n" +
            "# master\nset dshot_idle_value = 550\nset craft_name = NAZGUL5\n" +
            string.Join("\n", extra) +
            "\n\nprofile 0\n\n# profile 0\nset p_roll = 48\n\nrateprofile 0\n\n# rateprofile 0\nset rates_type = ACTUAL\nset roll_rc_rate = 7\n";

        /// <summary>A flight controller that answers like Betaflight's CLI and records everything it was sent.</summary>
        sealed class FakeFc : ISerialLink
        {
            public readonly List<string> sent = new List<string>();
            readonly Queue<string> incoming = new Queue<string>();
            readonly string dump;
            readonly bool silent;
            long now;
            public FakeFc(string dump, bool silent = false) { this.dump = dump; this.silent = silent; }
            public long NowMs => now;
            public void Sleep(int ms) { now += ms; }
            public void Write(string s)
            {
                sent.Add(s);
                if (silent) return;
                if (s.Contains("#") && !s.Contains("diff")) incoming.Enqueue("\r\n# Entering CLI Mode, type 'exit' to return, or 'help'\r\n\r\n# ");
                else if (s.StartsWith("diff all"))
                {
                    incoming.Enqueue("diff all\r\n");
                    // arrives in small pieces, one of which ends exactly on a "# " that is the start of a comment line
                    var d = dump.Replace("\n", "\r\n");
                    int cut = d.IndexOf("# master") + 2;
                    incoming.Enqueue(d.Substring(0, cut));
                    incoming.Enqueue(d.Substring(cut));
                    incoming.Enqueue("\r\n# ");
                }
            }
            public string Read() { now += 1; return incoming.Count > 0 ? incoming.Dequeue() : ""; }
        }

        [Test]
        public void Capture_ReadsTheWholeDiffAndSendsNothingElse()
        {
            var fc = new FakeFc(Dump());
            var r = CliCapture.Run(fc);
            Assert.IsTrue(r.ok, r.error);
            Assert.IsTrue(r.text.Contains("set craft_name = NAZGUL5"));
            Assert.IsTrue(r.text.Contains("set rates_type = ACTUAL"));
            Assert.IsTrue(r.text.Contains("# master"), "the piece that began on the prompt must not be lost");
            // reading only: the CLI is opened, one listing asked for, and it is left again; no "set", no "save"
            CollectionAssert.AreEqual(new[] { "#", "diff all\n", "exit\n" }, fc.sent);
        }

        [Test]
        public void Capture_ASilentPortGivesAClearErrorInsteadOfHanging()
        {
            var fc = new FakeFc("", silent: true);
            var r = CliCapture.Run(fc);
            Assert.IsFalse(r.ok);
            StringAssert.Contains("Keine Antwort", r.error);
            Assert.Less(fc.NowMs, 20000, "gave up in time");
        }

        [Test]
        public void Capture_CanStayInTheCliWhenAsked()
        {
            var fc = new FakeFc(Dump());
            var r = CliCapture.Run(fc, leaveCli: false);
            Assert.IsTrue(r.ok);
            CollectionAssert.DoesNotContain(fc.sent, "exit\n");
        }

        [Test]
        public void Osd_PositionIsDecodedLikeBetaflightEncodesIt()
        {
            var a = OsdLayout.Decode("vbat", Pos(23, 14, true));
            Assert.AreEqual((23, 14, true), (a.x, a.y, a.visible));
            var hd = OsdLayout.Decode("tim_1", Pos(48, 1, true));   // x above 31 needs the extra HD bit
            Assert.AreEqual((48, 1, true), (hd.x, hd.y, hd.visible));
            var off = OsdLayout.Decode("altitude", Pos(2, 2, false));
            Assert.IsFalse(off.visible);
        }

        [Test]
        public void Import_TakesCraftNameAndOsdFromTheCapturedText()
        {
            var fc = new FakeFc(Dump(
                "set osd_vbat_pos = " + Pos(23, 14, true),
                "set osd_avg_cell_voltage_pos = " + Pos(23, 13, true),
                "set osd_altitude_pos = " + Pos(2, 2, false),          // present but switched off
                "set osd_rssi_pos = " + Pos(2, 1, true),
                "set osd_pid_roll_pos = " + Pos(2, 3, true),           // an element the game does not draw
                "set osd_canvas_width = 53", "set osd_canvas_height = 20"));
            var cap = CliCapture.Run(fc);
            var setup = SetupData.From(Presets.Nazgul5());
            var res = BetaflightCli.Apply(setup, cap.text);

            Assert.AreEqual("NAZGUL5", setup.craftName);
            Assert.AreEqual("NAZGUL5", res.craftName);
            Assert.IsTrue(setup.osd.HasItems);
            Assert.AreEqual((53, 20), (setup.osd.cols, setup.osd.rows));
            Assert.AreEqual(5, res.osdItems);
            Assert.AreEqual(3, res.osdItemsShown, "vbat, avg cell and rssi; altitude is off, pid_roll is not drawn");
            Assert.IsTrue(setup.osd.IsShown("vbat"));
            Assert.IsFalse(setup.osd.IsShown("altitude"));
            Assert.IsFalse(setup.osd.IsShown("tim_1"), "not listed means off, as every element is off by default");
            Assert.AreEqual(23, setup.osd.Find("vbat").x);
            Assert.AreEqual(14, setup.osd.Find("vbat").y);
            // the tuning values came along as before
            Assert.AreEqual(RatesType.Actual, setup.rates.type);
            Assert.AreEqual(48f, setup.pids.p[0], 0.001f);
        }

        [Test]
        public void Import_WithoutOsdKeepsTheGamesOwnOsd()
        {
            var setup = SetupData.From(Presets.Meteor75Pro());
            BetaflightCli.Apply(setup, "set p_roll = 50\n");
            Assert.IsFalse(setup.osd.HasItems);
            Assert.AreEqual("", setup.craftName);
        }

        [Test]
        public void Import_DashMeansNoCraftName()
        {
            var setup = SetupData.From(Presets.Meteor75Pro());
            setup.craftName = "OLD";
            BetaflightCli.Apply(setup, "set craft_name = -\nset p_roll = 50\n");
            Assert.AreEqual("", setup.craftName);
        }

        [Test]
        public void Clone_CopiesTheOsd()
        {
            var a = SetupData.From(Presets.Pavo20());
            BetaflightCli.Apply(a, "set osd_vbat_pos = " + Pos(5, 5, true) + "\n");
            var b = a.Clone();
            b.osd.items[0].x = 9;
            Assert.AreEqual(5, a.osd.items[0].x, "a clone must not share the OSD items with the setup it came from");
        }
    }
}
