using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fpv450.Input.Radio;
using Fpv450.Sim.Control;
using NUnit.Framework;

namespace Fpv450.Tests.Radio
{
    // One JSON store (refactor 2.44, APP-05): the save swaps a temporary file in; the load never throws, gives nothing for
    // a missing, empty, broken or foreign file and says why, and lets a member it cannot read take its default. Then
    // calibration.json, fc-settings.json and quality.json as today's builds write them, written here as samples (never the
    // pilot's own files), load unchanged and write back the same; a broken one, an empty one and a partly broken one fall
    // back with a message. setup.json's are in Session/SetupStoreTests.
    public sealed class JsonStoreTests
    {
        string _dir;

        [SetUp]
        public void MakeDir()
        {
            _dir = Path.Combine(Path.GetTempPath(), "fpv450-store-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        static string Lines(params string[] lines) => string.Join("\n", lines) + "\n";

        // ---- The store ----

        [Test]
        public void TheSaveSwapsInAndLeavesNoTemporaryFile()
        {
            string path = Path.Combine(_dir, "more", "test.json");
            JsonStore.Save(path, "{ \"format\": \"fpv450 test 1\", \"n\": 1 }\n");
            JsonStore.Save(path, "{ \"format\": \"fpv450 test 1\", \"n\": 2 }\n"); // over an existing file
            Assert.AreEqual(new[] { "test.json" }, Directory.GetFiles(Path.GetDirectoryName(path)).Select(Path.GetFileName).ToArray());
            var problems = new List<string>();
            Assert.AreEqual(2.0, JsonStore.Load(path, problems, "fpv450 test 1")["n"]);
            Assert.IsEmpty(problems);
        }

        [Test]
        public void ALoadNeverThrowsAndSaysWhy()
        {
            string path = Path.Combine(_dir, "test.json");
            var problems = new List<string>();
            Assert.IsNull(JsonStore.Load(path, problems, "fpv450 test 1"), "no file");
            Assert.IsEmpty(problems, "no file is no problem");

            (string what, string text, string reason)[] cases =
            {
                ("empty", "", "the file is empty"),
                ("blank", " \r\n\t", "the file is empty"),
                ("cut short", "{ \"format\": \"fpv450 test 1\", ", "JSON line 1"),
                ("not text", "\u0001\u0002", "JSON line 1"),
                ("not an object", "[1, 2]", "the file is not an object"),
                ("no format", "{ \"n\": 1 }", "missing 'format'"),
                ("another file", "{ \"format\": \"fpv450 other 1\" }", "the file is not fpv450 test 1"),
            };
            foreach ((string what, string text, string reason) in cases)
            {
                File.WriteAllText(path, text);
                problems.Clear();
                Assert.IsNull(JsonStore.Load(path, problems, "fpv450 test 1"), what);
                Assert.AreEqual(1, problems.Count, what);
                StringAssert.StartsWith(reason, problems[0], what);
                Assert.AreEqual(text, File.ReadAllText(path), what + ": the file is left as it was");
            }

            File.WriteAllText(path, "{ \"format\": \"fpv450 test 1\" }");
            Assert.IsNotNull(JsonStore.Load(path, problems, "fpv450 test 2", "fpv450 test 1"), "an older format the store still reads");
        }

        [Test]
        public void AMemberItCannotReadTakesItsDefault()
        {
            Dictionary<string, object> o = JsonStore.Parse("{ \"format\": \"fpv450 test 1\", \"name\": \"a\", \"n\": \"one\" }", "fpv450 test 1");
            var problems = new List<string>();
            Assert.AreEqual("a", JsonStore.Field(problems, "", () => JsonRead.Text(o, "name")));
            Assert.AreEqual(7, JsonStore.Field(problems, 7, () => JsonRead.Int(o, "n")));
            Assert.AreEqual(true, JsonStore.Field(problems, true, () => JsonRead.Bool(o, "on")));
            Assert.AreEqual(new[] { "'n' is not an integer", "missing 'on'" }, problems);

            Assert.IsNull(JsonStore.Message("test.json", new List<string>(), true, "the defaults are in use."));
            Assert.AreEqual("test.json could not be read (the file is empty): the defaults are in use.",
                JsonStore.Message("test.json", new List<string> { "the file is empty" }, true, "the defaults are in use."));
            Assert.AreEqual("test.json could not be read in part ('n' is not an integer; missing 'on'): those take their defaults.",
                JsonStore.Message("test.json", problems, false, "those take their defaults."));
        }

        // ---- calibration.json ----

        // Two profiles exactly as CalibrationStore writes them today: one with a restart switch, one without.
        static readonly string Calibration = Lines(
            "{",
            "  \"format\": \"fpv450 calibration 1\",",
            "  \"active\": \"TX12\",",
            "  \"profiles\": [",
            "    {",
            "      \"name\": \"TX12\",",
            "      \"device\": \"Test radio\",",
            "      \"order\": \"AETR\",",
            "      \"roll\": { \"axis\": 0, \"reversed\": false, \"min\": 12, \"centre\": 1020, \"max\": 2040, \"deadband\": 8 },",
            "      \"pitch\": { \"axis\": 1, \"reversed\": true, \"min\": 10, \"centre\": 1026, \"max\": 2044, \"deadband\": 8 },",
            "      \"yaw\": { \"axis\": 3, \"reversed\": false, \"min\": 8, \"centre\": 1024, \"max\": 2039, \"deadband\": 10 },",
            "      \"throttle\": { \"axis\": 2, \"reversed\": false, \"min\": 0, \"centre\": 1023, \"max\": 2047, \"deadband\": 0 },",
            "      \"arm\": { \"control\": \"axis\", \"index\": 4, \"threshold\": 1023, \"on_high\": true },",
            "      \"restart\": { \"control\": \"axis\", \"index\": 5, \"threshold\": 1023, \"on_high\": true }",
            "    },",
            "    {",
            "      \"name\": \"Spare\",",
            "      \"device\": \"Test radio\",",
            "      \"order\": \"TAER\",",
            "      \"roll\": { \"axis\": 1, \"reversed\": false, \"min\": 0, \"centre\": 1024, \"max\": 2047, \"deadband\": 6 },",
            "      \"pitch\": { \"axis\": 2, \"reversed\": false, \"min\": 0, \"centre\": 1024, \"max\": 2047, \"deadband\": 6 },",
            "      \"yaw\": { \"axis\": 3, \"reversed\": false, \"min\": 0, \"centre\": 1024, \"max\": 2047, \"deadband\": 7 },",
            "      \"throttle\": { \"axis\": 0, \"reversed\": false, \"min\": 0, \"centre\": 1024, \"max\": 2047, \"deadband\": 0 },",
            "      \"arm\": { \"control\": \"button\", \"index\": 0, \"threshold\": 0, \"on_high\": true },",
            "      \"restart\": { \"control\": \"none\", \"index\": 0, \"threshold\": 0, \"on_high\": true }",
            "    }",
            "  ]",
            "}");

        const string SpareRestart = ",\n      \"restart\": { \"control\": \"none\", \"index\": 0, \"threshold\": 0, \"on_high\": true }";
        const string SpareYaw = "      \"yaw\": { \"axis\": 3, \"reversed\": false, \"min\": 0, \"centre\": 1024, \"max\": 2047, \"deadband\": 7 },\n";

        string WriteCalibration(string text)
        {
            File.WriteAllText(Path.Combine(_dir, CalibrationStore.FileName), text);
            return text;
        }

        [Test]
        public void TodaysCalibrationFileLoadsUnchangedAndWritesBackTheSame()
        {
            WriteCalibration(Calibration);
            CalibrationStore store = CalibrationStore.Load(_dir, out string error);
            Assert.IsNull(error);
            Assert.AreEqual(new[] { "TX12", "Spare" }, store.Profiles.Select(p => p.Name).ToArray());
            CalibrationProfile a = store.ActiveProfile;
            Assert.AreEqual(("Test radio", "AETR", true, 1026, 10), (a.Device, a.Order, a.Pitch.Reversed, a.Pitch.Centre, a.Yaw.Deadband));
            Assert.AreEqual((ArmControl.Axis, 5), (a.Restart.Control, a.Restart.Index));
            Assert.AreEqual((ArmControl.Button, ArmControl.None), (store.Find("Spare").Arm.Control, store.Find("Spare").Restart.Control));
            Assert.AreEqual(Calibration, store.ToJson(), "read field for field");
            Assert.AreEqual(Calibration, CalibrationStore.Load(_dir).ToJson(), "and through the throwing load its older callers use");

            store.Save();
            Assert.AreEqual(Calibration, File.ReadAllText(store.FilePath), "saved, the same file");
            Assert.AreEqual(new[] { CalibrationStore.FileName }, Directory.GetFiles(_dir).Select(Path.GetFileName).ToArray(), "no temporary file left");

            // A file saved before the restart switch (2026-11-25): the profile loads with none, and no problem.
            WriteCalibration(Calibration.Replace(SpareRestart, ""));
            store = CalibrationStore.Load(_dir, out error);
            Assert.IsNull(error);
            Assert.AreEqual(ArmControl.None, store.Find("Spare").Restart.Control);
            Assert.AreEqual(Calibration, store.ToJson(), "written back in today's form");
        }

        [Test]
        public void APartlyBrokenCalibrationLeavesOutOnlyWhatItCannotRead()
        {
            string text = WriteCalibration(Calibration.Replace(SpareYaw, ""));
            CalibrationStore store = CalibrationStore.Load(_dir, out string error);
            TestContext.WriteLine(error);
            Assert.AreEqual(new[] { "TX12" }, store.Profiles.Select(p => p.Name).ToArray(), "the readable profile stays");
            Assert.AreEqual("TX12", store.ActiveProfile?.Name);
            Assert.AreEqual("calibration.json could not be read in part (profile 2: missing 'yaw'): those are left out, and a new calibration replaces them.", error);
            Assert.AreEqual(text, File.ReadAllText(store.FilePath), "loading writes nothing");
            var thrown = Assert.Throws<FormatException>(() => CalibrationStore.Load(_dir), "the older callers' load still throws");
            Assert.AreEqual("profile 2: missing 'yaw'", thrown.Message);

            WriteCalibration(Calibration.Replace("\"control\": \"button\"", "\"control\": \"pedal\"").Replace("  \"active\": \"TX12\",\n", ""));
            store = CalibrationStore.Load(_dir, out error);
            TestContext.WriteLine(error);
            Assert.AreEqual(new[] { "TX12" }, store.Profiles.Select(p => p.Name).ToArray());
            Assert.IsNull(store.ActiveProfile, "no active one read: none");
            StringAssert.Contains("missing 'active'", error);
            StringAssert.Contains("profile 2: 'control' is not one of None, Axis, Button", error);
        }

        [Test]
        public void AnEmptyOrBrokenCalibrationFileGivesNoProfilesAndSaysWhy()
        {
            foreach ((string text, string reason) in new[] { ("", "the file is empty"), ("{ \"format\": \"fpv450 calibration 1\", \"active\": ", "JSON line 1"),
                ("{ \"format\": \"fpv450 setup 1\" }", "the file is not fpv450 calibration 1") })
            {
                WriteCalibration(text);
                CalibrationStore store = CalibrationStore.Load(_dir, out string error);
                Assert.IsEmpty(store.Profiles, reason);
                StringAssert.StartsWith("calibration.json could not be read (" + reason, error);
                StringAssert.EndsWith("): no profile is in use, and a new calibration replaces it.", error);
                StringAssert.StartsWith(reason, Assert.Throws<FormatException>(() => CalibrationStore.Load(_dir)).Message, "the older callers' load still throws");
            }
            Assert.IsEmpty(CalibrationStore.Load(Path.Combine(_dir, "none"), out string none).Profiles, "no file yet");
            Assert.IsNull(none);
        }

        // ---- fc-settings.json ----

        // Today's format as FcSettingsStore writes it: every row, the Rates page's then the Tuning page's, then each other
        // setting off the player default.
        static readonly string FcSettingsFile = Lines(
            "{",
            "  \"format\": \"fpv450 fc settings 4\",",
            "  \"settings\": {",
            "    \"roll_rc_rate\": 6,",
            "    \"roll_srate\": 25,",
            "    \"roll_expo\": 45,",
            "    \"pitch_rc_rate\": 5,",
            "    \"pitch_srate\": 22,",
            "    \"pitch_expo\": 45,",
            "    \"yaw_rc_rate\": 8,",
            "    \"yaw_srate\": 24,",
            "    \"yaw_expo\": 20,",
            "    \"thr_mid\": 52,",
            "    \"thr_expo\": 50,",
            "    \"p_roll\": 65,",
            "    \"i_roll\": 20,",
            "    \"d_roll\": 70,",
            "    \"f_roll\": 80,",
            "    \"p_pitch\": 60,",
            "    \"i_pitch\": 20,",
            "    \"d_pitch\": 65,",
            "    \"f_pitch\": 80,",
            "    \"p_yaw\": 120,",
            "    \"i_yaw\": 80,",
            "    \"d_yaw\": 0,",
            "    \"f_yaw\": 0,",
            "    \"feedforward_transition\": 40,",
            "    \"feedforward_jitter_factor\": 12,",
            "    \"feedforward_boost\": 0,",
            "    \"dshot_idle_value\": 900,",
            "    \"tpa_rate\": 65,",
            "    \"tpa_breakpoint\": 1750,",
            "    \"deadband\": 4,",
            "    \"yaw_deadband\": 5,",
            "    \"rc_smoothing_auto_factor\": 80,",
            "    \"rc_smoothing_setpoint_cutoff\": 25,",
            "    \"rc_smoothing_feedforward_cutoff\": 0,",
            "    \"airmode\": true",
            "  }",
            "}");

        [Test]
        public void TodaysFcSettingsFileLoadsUnchangedAndWritesBackTheSame()
        {
            File.WriteAllText(FcSettingsStore.PathIn(_dir), FcSettingsFile);
            FcSettings s = FcSettingsStore.Load(_dir, out string error);
            Assert.IsNull(error);
            Assert.AreEqual((6.0, 25.0, true), (s.roll_rc_rate, s.roll_srate, s.airmode));
            Assert.AreEqual((900.0, 1750.0, 25.0), (s.dshot_idle_value, s.tpa_breakpoint, s.rc_smoothing_setpoint_cutoff));
            Assert.AreEqual(FcSettingsFile, FcSettingsStore.ToJson(s), "read field for field");
            FcSettingsStore.Save(_dir, s);
            Assert.AreEqual(FcSettingsFile, File.ReadAllText(FcSettingsStore.PathIn(_dir)), "saved, the same file");
            Assert.AreEqual(new[] { FcSettingsStore.FileName }, Directory.GetFiles(_dir).Select(Path.GetFileName).ToArray(), "no temporary file left");
        }

        [Test]
        public void APartlyBrokenFcSettingsFileKeepsWhatItCanRead()
        {
            string text = Lines(
                "{",
                "  \"format\": \"fpv450 fc settings 2\",",
                "  \"settings\": {",
                "    \"roll_rc_rate\": 300,",
                "    \"yaw_srate\": 30,",
                "    \"rol_rc_rate\": 5.5,",
                "    \"thr_mid\": \"high\",",
                "    \"airmode\": true",
                "  }",
                "}");
            File.WriteAllText(FcSettingsStore.PathIn(_dir), text);
            FcSettings s = FcSettingsStore.Load(_dir, out string error);
            TestContext.WriteLine(error);
            FcSettings d = FcSettingsStore.PlayerDefault;
            Assert.AreEqual((d.roll_rc_rate, 30.0, d.thr_mid, true), (s.roll_rc_rate, s.yaw_srate, s.thr_mid, s.airmode), "the defaults stand in only for what it cannot read");
            Assert.AreEqual("fc-settings.json could not be read in part (no Betaflight setting 'rol_rc_rate' here; 'thr_mid' is not a number; "
                + "'roll_rc_rate' 300 is outside Betaflight's 1–200): for those, the defaults are in use, and the next change replaces it.", error);
            Assert.AreEqual(text, File.ReadAllText(FcSettingsStore.PathIn(_dir)), "loading writes nothing");
            StringAssert.Contains("'roll_rc_rate' 300 is outside", Assert.Throws<FormatException>(() => FcSettingsStore.FromJson(text)).Message, "FromJson stays strict");

            File.WriteAllText(FcSettingsStore.PathIn(_dir), "");
            s = FcSettingsStore.Load(_dir, out error);
            Assert.AreEqual(FcSettingsStore.ToJson(FcSettingsStore.PlayerDefault), FcSettingsStore.ToJson(s), "an empty file: the defaults");
            Assert.AreEqual("fc-settings.json could not be read (the file is empty): the defaults are in use, and the next change replaces it.", error);
        }

        // ---- quality.json ----

        // QualityPreset (a Unity class, so its own test is AppTests') reads its file with these two calls.
        [Test]
        public void TodaysQualityFileReadsThroughTheStore()
        {
            string path = Path.Combine(_dir, "quality.json");
            File.WriteAllText(path, Lines("{", "  \"format\": \"fpv450 quality 1\",", "  \"preset\": \"Medium\"", "}"));
            var problems = new List<string>();
            Dictionary<string, object> o = JsonStore.Load(path, problems, "fpv450 quality 1");
            Assert.AreEqual("Medium", JsonStore.Field(problems, null, () => JsonRead.Text(o, "preset")));
            Assert.IsEmpty(problems);
        }
    }
}
