using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Fpv450.Input.Radio;
using Fpv450.Sim.Control;
using Fpv450.Sim.Tests;
using NUnit.Framework;

namespace Fpv450.Tests.Radio
{
    // tx-input (p6-input-app 1.3, INP-03, INP-07, APP-05): the defaults, the player default (D-076), through the
    // settings file and the screen's rows, the previews against the flight controller's own RC path and against
    // Betaflight's formula written out here, and the settings file: a restart reads it back bit for bit, a corrupt one
    // falls back to the defaults with a message, and one written with an older default set takes today's defaults and
    // keeps what the pilot changed.
    public sealed class RatesTests
    {
        static readonly bool[] Spins = { true, false, false, true };

        static FcSettingRow Row(string name) => FcSettingRow.Rows.Single(r => r.Name == name);

        static string TempDir() => Path.Combine(Path.GetTempPath(), "fpv450-fc-settings-" + Guid.NewGuid().ToString("N"));

        static void Clean(string dir)
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        // Every FcSettings field equal, doubles bit for bit.
        static void AssertSame(FcSettings expected, FcSettings actual, string what)
        {
            object e = expected, a = actual;
            foreach (FieldInfo f in typeof(FcSettings).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object x = f.GetValue(e), y = f.GetValue(a);
                if (x is double dx)
                    Assert.AreEqual(BitConverter.DoubleToInt64Bits(dx), BitConverter.DoubleToInt64Bits((double)y), what + ": " + f.Name + " " + dx.ToString("R", CultureInfo.InvariantCulture) + " against " + ((double)y).ToString("R", CultureInfo.InvariantCulture));
                else Assert.AreEqual(x, y, what + ": " + f.Name);
            }
        }

        // rc.c applyActualRates after updateRcCommands' deadband, in System.Math, for the check (as the sim's
        // FlightControllerTests writes it out, independently of FlightController's code).
        static double Actual(double stick, double deadband, double rcRate, double sRate, double expo)
        {
            double tmp = Math.Max(Math.Abs(500 * stick) - deadband, 0);
            double f = Math.Sign(stick) * tmp / (500 - deadband);
            double e = expo / 100, centre = rcRate * 10, movement = Math.Max(0, sRate * 10 - centre);
            return f * centre + movement * Math.Abs(f) * (Math.Pow(f, 5) * e + f * (1 - e));
        }

        [Test]
        public void AFreshProfileIsThePlayerDefault()
        {
            string dir = TempDir();
            try
            {
                FcSettings s = FcSettingsStore.Load(dir, out string error);
                Assert.IsNull(error, "no file yet is no error");
                Assert.IsFalse(File.Exists(FcSettingsStore.PathIn(dir)), "loading writes nothing");
                AssertSame(FcSettingsStore.PlayerDefault, s, "no file: FcSettingsStore.PlayerDefault");

                // The screen's rows, in the configurator's units: the rates the pilot named their own (fc-profiles §2,
                // D-150), and a throttle curve of the pilot's quads lifting the 2 kg bottle off at about 35 % (LiftoffTests).
                double Shown(string name) => Row(name).Shown(s);
                Assert.AreEqual(new[] { 50.0, 250, 0.45 }, new[] { Shown("roll_rc_rate"), Shown("roll_srate"), Shown("roll_expo") }, "roll");
                Assert.AreEqual(new[] { 50.0, 250, 0.45 }, new[] { Shown("pitch_rc_rate"), Shown("pitch_srate"), Shown("pitch_expo") }, "pitch");
                Assert.AreEqual(new[] { 90.0, 300, 0.2 }, new[] { Shown("yaw_rc_rate"), Shown("yaw_srate"), Shown("yaw_expo") }, "yaw");
                Assert.AreEqual(new[] { 100.0, 48 }, new[] { s.thr_mid, s.thr_expo }, "thr_mid, thr_expo (CLI)");
                Assert.AreEqual(new[] { 1.0, 0.48 }, new[] { Shown("thr_mid"), Shown("thr_expo") }, "thr_mid, thr_expo (shown)");
                // From the same profile (D-076), on the Tuning page since D-173: the deadband, the RC smoothing, the
                // feedforward's shaping, and the feedforward gains of the builder whose roll and pitch PIDs the sim flies.
                Assert.AreEqual(new[] { 4.0, 5 }, new[] { s.deadband, s.yaw_deadband }, "deadband / yaw_deadband");
                Assert.IsTrue(s.rc_smoothing);
                Assert.AreEqual(80, s.rc_smoothing_auto_factor, "rc_smoothing_auto_factor");
                Assert.AreEqual(new[] { 80.0, 80, 0 }, new[] { s.f_roll, s.f_pitch, s.f_yaw }, "feedforward");
                Assert.AreEqual(new[] { 40.0, 12, 0 }, new[] { s.feedforward_transition, s.feedforward_jitter_factor, s.feedforward_boost },
                    "feedforward_transition, feedforward_jitter_factor, feedforward_boost");
                // D-173: the yaw of the pilot's latest 4UMA configs, P 120 / I 80 / D 0 / F 0; roll and pitch the builder's
                // (fc-profiles §1; D-165, D-166).
                Assert.AreEqual(new[] { 120.0, 80, 0, 0 }, new[] { s.p_yaw, s.i_yaw, s.d_yaw, s.f_yaw }, "yaw P / I / D / F");
                Assert.AreEqual(new[] { 65.0, 20, 70, 60 }, new[] { s.p_roll, s.i_roll, s.d_roll, s.d_min_roll }, "roll P / I / D / D min, the builder's");
                Assert.AreEqual(new[] { 60.0, 20, 65, 60 }, new[] { s.p_pitch, s.i_pitch, s.d_pitch, s.d_min_pitch }, "pitch P / I / D / D min, the builder's");
                // Everything else is the sim core's default.
                string[] fromProfile = { "deadband", "yaw_deadband", "rc_smoothing_auto_factor", "f_roll", "f_pitch", "f_yaw",
                    "feedforward_transition", "feedforward_jitter_factor", "feedforward_boost", "p_yaw", "i_yaw" };
                object player = s, core = FcSettings.Default;
                foreach (FieldInfo f in typeof(FcSettings).GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (!FcSettingRow.Rates.Any(r => r.Name == f.Name) && !fromProfile.Contains(f.Name))
                        Assert.AreEqual(f.GetValue(core), f.GetValue(player), f.Name + " is FcSettings.Default's");
                // The profile is silent on airmode, and its min_throttle is analog's (DShot ignores it): the pilot flies
                // without airmode (D-086, model 73; Betaflight 4.5's AIRMODE feature is on by default) and Betaflight's
                // dshot_idle_value, labelled in FcSettings.
                Assert.IsFalse(s.airmode, "no airmode (D-086)");
                Assert.AreEqual(550, s.dshot_idle_value, "dshot_idle_value");

                TestContext.WriteLine("defaults as the screen reads them:");
                foreach (FcSettingRow r in FcSettingRow.Rows)
                    TestContext.WriteLine("  " + r.Group + " " + r.Label + " = " + r.Shown(s).ToString(r.Format, CultureInfo.InvariantCulture) + r.Unit
                        + "   (" + r.Name + " " + r.Get(s).ToString("R", CultureInfo.InvariantCulture) + ")");
                TestContext.WriteLine("  airmode " + s.airmode);
            }
            finally
            {
                Clean(dir);
            }
        }

        // The preview is the controller's curve: at every sampled stick, the setpoint a frame of the flight's RC path
        // computes (FlightController.Frame's rawSetpoint) and Betaflight's formula, each within 0.1 °/s; the throttle as
        // the frame's rcCommand.
        [Test]
        public void ThePreviewIsTheControllersCurve()
        {
            FcSettings edited = FcSettings.Default;
            edited.roll_rc_rate = 7; edited.roll_srate = 30; edited.roll_expo = 50;
            edited.pitch_rc_rate = 4.5; edited.pitch_srate = 18; edited.pitch_expo = 0;
            edited.yaw_rc_rate = 10; edited.yaw_srate = 8; edited.yaw_expo = 100; // max under the centre: ACTUAL keeps the centre's line
            edited.deadband = 5; edited.yaw_deadband = 10;
            edited.thr_mid = 40; edited.thr_expo = 30;

            foreach ((string name, FcSettings s) in new[] { ("defaults", FcSettingsStore.PlayerDefault), ("edited", edited) })
            {
                var preview = new RatePreview();
                preview.From(s);
                var fc = new FlightController(s, Spins);
                double[] rc = { s.roll_rc_rate, s.pitch_rc_rate, s.yaw_rc_rate }, sr = { s.roll_srate, s.pitch_srate, s.yaw_srate };
                double[] ex = { s.roll_expo, s.pitch_expo, s.yaw_expo }, db = { s.deadband, s.deadband, s.yaw_deadband };
                double worstFrame = 0, worstFormula = 0, worstThrottleUs = 0;
                for (int i = 0; i < RatePreview.Points; i++)
                {
                    double x = RatePreview.Stick(i);
                    var st = new FcState();
                    fc.Reset(ref st, default);
                    bool armed = false;
                    fc.Frame(ref st, ref armed, new StickSample { Roll = x, Pitch = x, Yaw = x, Throttle = x });
                    for (int a = 0; a < 3; a++)
                    {
                        worstFrame = Math.Max(worstFrame, Math.Abs(preview.Rate[a][i] - st.RawSetpoint[a]));
                        worstFormula = Math.Max(worstFormula, Math.Abs(preview.Rate[a][i] - Actual(x, db[a], rc[a], sr[a], ex[a])));
                    }
                    worstThrottleUs = Math.Max(worstThrottleUs, Math.Abs(1000 + 1000 * preview.Throttle[i] - st.RcThrottle));
                }
                string At(double[] curve) => string.Join(", ", new[] { 0, 25, 50, 75, 100 }.Select(i => curve[i].ToString("0.000", CultureInfo.InvariantCulture)));
                TestContext.WriteLine(name + ": " + RatePreview.Points + " sticks 0…1 an axis; worst |preview − frame| " + worstFrame.ToString("G3", CultureInfo.InvariantCulture)
                    + " °/s, |preview − Betaflight's formula| " + worstFormula.ToString("G3", CultureInfo.InvariantCulture)
                    + " °/s, throttle |preview − rcCommand| " + worstThrottleUs.ToString("G3", CultureInfo.InvariantCulture) + " µs");
                TestContext.WriteLine("  at 0, 0.25, 0.5, 0.75, 1: roll " + At(preview.Rate[0]) + " | pitch " + At(preview.Rate[1]) + " | yaw " + At(preview.Rate[2])
                    + " °/s | throttle " + At(preview.Throttle));
                Assert.That(worstFrame, Is.LessThanOrEqualTo(0.1), name + ": the flight's RC frame");
                Assert.That(worstFormula, Is.LessThanOrEqualTo(0.1), name + ": Betaflight's formula");
                Assert.That(worstThrottleUs, Is.LessThanOrEqualTo(0.1), name + ": the throttle, µs");
            }

            // The ends of the default curves are the column's full-stick rates; the throttle reaches full.
            var d = new RatePreview();
            d.From(FcSettingsStore.PlayerDefault);
            Assert.That(d.Rate[0][RatePreview.Points - 1], Is.EqualTo(250).Within(1e-9));
            Assert.That(d.Rate[2][RatePreview.Points - 1], Is.EqualTo(300).Within(1e-9));
            Assert.That(d.Throttle[RatePreview.Points - 1], Is.EqualTo(1).Within(1e-12));
        }

        // Betaflight 4.5.0's range of each row (published, src/main/cli/settings.c and the constants it names: flight/pid.h
        // PID_GAIN_MAX 250, F_GAIN_MAX 1000, TPA_MAX 100; rx/rx.h RC_SMOOTHING_AUTO_FACTOR_MIN 0 and _MAX 250; PWM_RANGE_MIN
        // and _MAX 1000 and 2000; UINT8_MAX 255; the ACTUAL rates' limits of controlrate_profile.c over settings.c's
        // minimums), and whether it keeps a whole number. The rates' centre and max rate keep the sim default column's halves.
        static readonly (string name, double low, double high, bool whole)[] Betaflight =
        {
            ("roll_rc_rate", 1, 200, false), ("roll_srate", 0, 200, false), ("roll_expo", 0, 100, true),
            ("pitch_rc_rate", 1, 200, false), ("pitch_srate", 0, 200, false), ("pitch_expo", 0, 100, true),
            ("yaw_rc_rate", 1, 200, false), ("yaw_srate", 0, 200, false), ("yaw_expo", 0, 100, true),
            ("thr_mid", 0, 100, true), ("thr_expo", 0, 100, true),
            ("p_roll", 0, 250, true), ("i_roll", 0, 250, true), ("d_roll", 0, 250, true), ("f_roll", 0, 1000, true),
            ("p_pitch", 0, 250, true), ("i_pitch", 0, 250, true), ("d_pitch", 0, 250, true), ("f_pitch", 0, 1000, true),
            ("p_yaw", 0, 250, true), ("i_yaw", 0, 250, true), ("d_yaw", 0, 250, true), ("f_yaw", 0, 1000, true),
            ("feedforward_transition", 0, 100, true), ("feedforward_jitter_factor", 0, 20, true), ("feedforward_boost", 0, 50, true),
            ("dshot_idle_value", 0, 2000, true), ("tpa_rate", 0, 100, true), ("tpa_breakpoint", 1000, 2000, true),
            ("deadband", 0, 32, true), ("yaw_deadband", 0, 100, true),
            ("rc_smoothing_auto_factor", 0, 250, true), ("rc_smoothing_setpoint_cutoff", 0, 255, true), ("rc_smoothing_feedforward_cutoff", 0, 255, true),
        };

        // D-173: every row of both pages holds Betaflight's range. The screen's steps stop at its ends (as the configurator
        // clamps its fields), a file's value one step outside is refused (as Betaflight's CLI refuses it) and its ends are
        // taken, and the flight controller builds at each end of every row: the screen offers only what the model flies.
        [Test]
        public void EveryRowIsBetaflights()
        {
            Clauses.All(clause =>
            {
                clause.That(FcSettingRow.Rows.Select(r => r.Name), Is.EqualTo(Betaflight.Select(b => b.name)), "the rows, in the screen's order");
                clause.That(FcSettingRow.Pages[0].Concat(FcSettingRow.Pages[1]), Is.EqualTo(FcSettingRow.Rows), "Rates, then Tuning");
                clause.That(FcSettingRow.Pages[1].All(r => r.Curve == FcSettingRow.NoCurve), Is.True, "the Tuning page has no curves");
                foreach ((string name, double low, double high, bool whole) in Betaflight)
                {
                    FcSettingRow r = Row(name);
                    clause.That((r.Low, r.High, r.Whole), Is.EqualTo((low, high, whole)), name + ": Betaflight's range");
                    clause.That((r.Snap(low - 10 * r.Step), r.Snap(high + 10 * r.Step)), Is.EqualTo((low, high)), name + ": the steps stop at its ends");
                    clause.That((r.Check(low), r.Check(high)), Is.EqualTo(((string)null, (string)null)), name + ": its ends are taken");
                    clause.That(r.Check(low - r.Step), Does.Contain("is outside Betaflight's"), name + ": below is refused");
                    clause.That(r.Check(high + r.Step), Does.Contain("is outside Betaflight's"), name + ": above is refused");
                    clause.That(r.SliderLow >= low && r.SliderHigh <= high, Is.True, name + ": the slider within the range");
                    foreach (double end in new[] { low, high })
                    {
                        FcSettings s = FcSettingsStore.PlayerDefault;
                        r.Set(ref s, end);
                        string refused = null;
                        try
                        {
                            new FlightController(s, Spins);
                        }
                        catch (ArgumentException e)
                        {
                            refused = e.Message;
                        }
                        clause.That(refused, Is.Null, name + " " + end + ": the flight controller takes it");
                    }
                }
            });

            // In the configurator's units: the 4UMA configs' idle, TPA breakpoint, feedforward transition and RC smoothing cutoffs.
            FcSettings u = FcSettingsStore.PlayerDefault;
            u.dshot_idle_value = 900; u.tpa_breakpoint = 1750; u.rc_smoothing_setpoint_cutoff = 25;
            string Shown(string name) { FcSettingRow r = Row(name); return r.Shown(u).ToString(r.Format, CultureInfo.InvariantCulture) + r.Unit; }
            Assert.AreEqual(new[] { "9.00 %", "65 %", "1750 µs", "0.40", "25 Hz", "auto", "4 µs", "120" },
                new[] { Shown("dshot_idle_value"), Shown("tpa_rate"), Shown("tpa_breakpoint"), Shown("feedforward_transition"),
                    Shown("rc_smoothing_setpoint_cutoff"), Shown("rc_smoothing_feedforward_cutoff"), Shown("deadband"), Shown("p_yaw") });
        }

        // "Settings survive a restart" for the rates and the tuning: the screen's edits on its steps, and settings the screen
        // does not show (INP-07: a double that needs 17 digits, a bool, an enum), saved, then read afresh as the next start
        // reads them: every FcSettings field bit for bit.
        [Test]
        public void SettingsSurviveARestartBitForBit()
        {
            string dir = TempDir();
            try
            {
                FcSettings s = FcSettingsStore.Load(dir, out _);
                void Edit(string name, double cli)
                {
                    FcSettingRow r = Row(name);
                    r.Set(ref s, r.Snap(cli));
                }
                Edit("roll_rc_rate", 6.1);   // 60 °/s on the screen's 5 °/s step
                Edit("roll_srate", 24.8);    // 250 °/s
                Edit("pitch_expo", 45.4);    // 0.45
                Edit("yaw_srate", 28.5);     // 285 °/s
                Edit("thr_mid", 45);
                Edit("thr_expo", 25);
                Edit("p_yaw", 100.4);                       // 100
                Edit("dshot_idle_value", 904);              // 9.00 % on the screen's 0.1 % step
                Edit("rc_smoothing_setpoint_cutoff", 25);   // 25 Hz
                Assert.AreEqual(new[] { 6.0, 25, 45, 28.5, 45, 25, 100, 900, 25 }, new[] { s.roll_rc_rate, s.roll_srate, s.pitch_expo, s.yaw_srate,
                    s.thr_mid, s.thr_expo, s.p_yaw, s.dshot_idle_value, s.rc_smoothing_setpoint_cutoff });
                s.anti_gravity_p_gain = 100.0 / 3;
                s.airmode = true; // off the pilot's default (D-086)
                s.tpa_mode = TpaMode.PD;

                FcSettingsStore.Save(dir, s);
                string path = FcSettingsStore.PathIn(dir), text = File.ReadAllText(path);
                TestContext.WriteLine(path.Substring(dir.Length + 1) + ":\n" + text);

                FcSettings back = FcSettingsStore.Load(dir, out string error);
                Assert.IsNull(error);
                AssertSame(s, back, "after a restart");
                Assert.AreEqual(text, FcSettingsStore.ToJson(back), "written again, the same file");
                StringAssert.Contains("\"roll_rc_rate\": 6,", text);
                StringAssert.Contains("\"p_yaw\": 100,", text);
                StringAssert.Contains("\"p_roll\": 65,", text, "every row is written, a default too");
                StringAssert.Contains("\"anti_gravity_p_gain\": 33.33333333333333", text);
                StringAssert.DoesNotContain("\"d_min_roll\"", text, "a default the screen does not show is left to the defaults");

                FcSettingsStore.Save(dir, back); // the swap over an existing file
                Assert.AreEqual(new[] { FcSettingsStore.FileName }, Directory.GetFiles(dir).Select(Path.GetFileName).ToArray(), "no temporary file left");
                AssertSame(s, FcSettingsStore.Load(dir, out error), "after a second save");
                Assert.IsNull(error);
            }
            finally
            {
                Clean(dir);
            }
        }

        [Test]
        public void ACorruptFileFallsBackToTheDefaultsWithAMessage()
        {
            string Settings(string body) => "{\n  \"format\": \"fpv450 fc settings 4\",\n  \"settings\": {\n    " + body + "\n  }\n}\n";
            (string what, string text, string message)[] cases =
            {
                ("cut short", "{\n  \"format\": \"fpv450 fc settings 4\",\n  \"settings\": {\n    \"roll_rc_rate\": 5.5,", "JSON line"),
                ("not text", "\u0001\u0002\u0003", "JSON line 1"),
                ("another file", "{ \"format\": \"fpv450 calibration 1\", \"settings\": {} }", "is not fpv450 fc settings 4"),
                ("out of range", Settings("\"roll_rc_rate\": 300"), "'roll_rc_rate' 300 is outside Betaflight's 1–200"),
                ("not whole", Settings("\"thr_mid\": 50.5"), "'thr_mid' 50.5 is not a whole number"),
                ("a gain out of range", Settings("\"f_yaw\": 1001"), "'f_yaw' 1001 is outside Betaflight's 0–1000"),
                ("an idle not whole", Settings("\"dshot_idle_value\": 550.5"), "'dshot_idle_value' 550.5 is not a whole number"),
                ("a name Betaflight lacks", Settings("\"rol_rc_rate\": 5.5"), "no Betaflight setting 'rol_rc_rate'"),
                ("a mistyped value", Settings("\"airmode\": 1"), "'airmode' is not true or false"),
                ("refused by the controller", Settings("\"feedforward_averaging\": \"TWO_POINT\""), "the flight controller refuses them: feedforward_averaging"),
            };
            string dir = TempDir();
            try
            {
                Directory.CreateDirectory(dir);
                foreach ((string what, string text, string message) in cases)
                {
                    File.WriteAllText(FcSettingsStore.PathIn(dir), text);
                    FcSettings s = FcSettingsStore.Load(dir, out string error);
                    TestContext.WriteLine(what + ": " + error);
                    AssertSame(FcSettingsStore.PlayerDefault, s, what);
                    Assert.IsNotNull(error, what);
                    StringAssert.StartsWith(FcSettingsStore.FileName + " could not be read", error, what);
                    StringAssert.Contains(message, error, what);
                    StringAssert.EndsWith("the defaults are in use, and the next change replaces it.", error, what);
                    Assert.AreEqual(text, File.ReadAllText(FcSettingsStore.PathIn(dir)), what + ": the file is left as it was until a change is saved");
                }
            }
            finally
            {
                Clean(dir);
            }
        }

        // D-076, D-150, D-173: the defaults win over a stale save. Format 1 was written with the sim core's FcSettings.Default
        // (before D-066) or with D-066's player default; format 2 with D-076's player default, its throttle 52 / 50 or the
        // 65 / 43 D-125 settled as the default-to-be; format 3 with D-150's, the builder's yaw P 45 / I 30. Reading one,
        // today's defaults replace every value that was a default then, and a value the pilot changed stays. A file in
        // today's format keeps every value, even an old default's. Reading writes nothing; the next save writes today's
        // format, which reads back the same.
        [Test]
        public void AnOlderDefaultSetGivesWayAndThePilotsChangesStay()
        {
            string Json(string format, params string[] members) =>
                "{\n  \"format\": \"" + format + "\",\n  \"settings\": {\n    " + string.Join(",\n    ", members) + "\n  }\n}\n";
            string[] rows55 = { "\"roll_rc_rate\": 5.5", "\"roll_srate\": 22.5", "\"roll_expo\": 34", "\"pitch_rc_rate\": 5.5", "\"pitch_srate\": 22.5",
                "\"pitch_expo\": 34", "\"yaw_rc_rate\": 8.5", "\"yaw_srate\": 26", "\"yaw_expo\": 15" };
            string[] rows50 = { "\"roll_rc_rate\": 5", "\"roll_srate\": 22", "\"roll_expo\": 45", "\"pitch_rc_rate\": 5", "\"pitch_srate\": 22",
                "\"pitch_expo\": 45", "\"yaw_rc_rate\": 8" };
            // Format 2's rate rows as D-076's default wrote them, roll's max rate apart.
            string[] rows2 = { "\"roll_rc_rate\": 5", "\"roll_expo\": 45", "\"pitch_rc_rate\": 5", "\"pitch_srate\": 22", "\"pitch_expo\": 45",
                "\"yaw_rc_rate\": 8", "\"yaw_srate\": 24", "\"yaw_expo\": 20" };

            FcSettings midMoved = FcSettingsStore.PlayerDefault;
            midMoved.thr_mid = 78;
            FcSettings yawMoved = FcSettingsStore.PlayerDefault;
            yawMoved.yaw_srate = 28; yawMoved.thr_expo = 80; yawMoved.airmode = true;
            FcSettings rollMoved = FcSettingsStore.PlayerDefault;
            rollMoved.roll_srate = 27;
            FcSettings yawIMoved = FcSettingsStore.PlayerDefault;
            yawIMoved.i_yaw = 50;
            FcSettings oldValues = FcSettingsStore.PlayerDefault;
            oldValues.roll_rc_rate = oldValues.pitch_rc_rate = 5.5; oldValues.roll_srate = oldValues.pitch_srate = 22.5; oldValues.roll_expo = oldValues.pitch_expo = 34;
            oldValues.yaw_rc_rate = 8.5; oldValues.yaw_srate = 26; oldValues.yaw_expo = 15; oldValues.thr_mid = 50; oldValues.thr_expo = 10; oldValues.deadband = 2;
            oldValues.p_yaw = 45; oldValues.i_yaw = 30;
            (string what, string text, FcSettings expected)[] cases =
            {
                // The rows as the build before D-066 wrote them, thr_mid moved from its 50 (the shape of the pilot's own save).
                ("format 1 before D-066, thr_mid moved",
                    Json("fpv450 fc settings 1", rows55.Concat(new[] { "\"thr_mid\": 78", "\"thr_expo\": 10" }).ToArray()), midMoved),
                // The rows as D-066's build wrote them, yaw's max rate and thr_expo moved; and two settings off the screen,
                // one at its default then (deadband 2) and one changed (airmode on, off the default since D-086).
                ("format 1 from D-066, yaw_srate and thr_expo moved",
                    Json("fpv450 fc settings 1", rows50.Concat(new[] { "\"yaw_srate\": 28", "\"yaw_expo\": 20", "\"thr_mid\": 100", "\"thr_expo\": 80",
                        "\"deadband\": 2", "\"airmode\": true" }).ToArray()), yawMoved),
                // The rows as D-076's build wrote them with D-125's 52 / 50: every one today's default.
                ("format 2 of D-076's default, 52/50",
                    Json("fpv450 fc settings 2", rows2.Concat(new[] { "\"roll_srate\": 22", "\"thr_mid\": 52", "\"thr_expo\": 50" }).ToArray()),
                    FcSettingsStore.PlayerDefault),
                // The pilot's own save: D-076's rates and the 65 / 43 D-125 settled. Every one today's default.
                ("format 2 of the pilot's save, 65/43",
                    Json("fpv450 fc settings 2", rows2.Concat(new[] { "\"roll_srate\": 22", "\"thr_mid\": 65", "\"thr_expo\": 43" }).ToArray()),
                    FcSettingsStore.PlayerDefault),
                // The same with roll's max rate moved to 270 °/s: the pilot's roll stays, pitch and the rest move.
                ("format 2 of the pilot's save, roll_srate moved",
                    Json("fpv450 fc settings 2", rows2.Concat(new[] { "\"roll_srate\": 27", "\"thr_mid\": 65", "\"thr_expo\": 43" }).ToArray()), rollMoved),
                // Format 3 holding the builder's yaw P, its default then, and a yaw I the pilot moved: P is today's 120, I stays.
                ("format 3, p_yaw at its default then, i_yaw moved",
                    Json("fpv450 fc settings 3", "\"p_yaw\": 45", "\"i_yaw\": 50"), yawIMoved),
                // Today's format: the same values are the pilot's now.
                ("format 4 holding old defaults' values",
                    Json("fpv450 fc settings 4", rows55.Concat(new[] { "\"thr_mid\": 50", "\"thr_expo\": 10", "\"deadband\": 2", "\"p_yaw\": 45",
                        "\"i_yaw\": 30" }).ToArray()), oldValues),
            };
            string dir = TempDir();
            try
            {
                Directory.CreateDirectory(dir);
                foreach ((string what, string text, FcSettings expected) in cases)
                {
                    string path = FcSettingsStore.PathIn(dir);
                    File.WriteAllText(path, text);
                    FcSettings s = FcSettingsStore.Load(dir, out string error);
                    Assert.IsNull(error, what);
                    AssertSame(expected, s, what);
                    Assert.AreEqual(text, File.ReadAllText(path), what + ": reading writes nothing");
                    TestContext.WriteLine(what + ": " + string.Join(", ", FcSettingRow.Rows.Select(r => r.Name + " " + r.Get(s).ToString("R", CultureInfo.InvariantCulture))));

                    FcSettingsStore.Save(dir, s);
                    StringAssert.StartsWith("{\n  \"format\": \"fpv450 fc settings 4\",", File.ReadAllText(path), what + ": saved in today's format");
                    AssertSame(s, FcSettingsStore.Load(dir, out error), what + ": saved and read back");
                    Assert.IsNull(error, what);
                }
            }
            finally
            {
                Clean(dir);
            }
        }

        /// <summary>The pilot's own fc-settings.json as the Calibrate screen saved it, its text as it is (format 3, its eleven
        /// rows: FpvPrep's 4UMA rates, roll and pitch 5 / 22 / 45, yaw 8 / 24 / 20, and their throttle 12 / 12).</summary>
        const string PilotsFormat3File = "{\n  \"format\": \"fpv450 fc settings 3\",\n  \"settings\": {\n"
            + "    \"roll_rc_rate\": 5,\n    \"roll_srate\": 22,\n    \"roll_expo\": 45,\n"
            + "    \"pitch_rc_rate\": 5,\n    \"pitch_srate\": 22,\n    \"pitch_expo\": 45,\n"
            + "    \"yaw_rc_rate\": 8,\n    \"yaw_srate\": 24,\n    \"yaw_expo\": 20,\n"
            + "    \"thr_mid\": 12,\n    \"thr_expo\": 12\n  }\n}\n";

        // D-173's scenario "A saved file keeps the pilot's values": the pilot's format-3 file reads its eleven values bit for
        // bit, every setting it leaves out takes today's default (so the yaw is the 4UMA's 120 / 80), reading writes nothing,
        // and the first save writes format 4, every row in it, which reads back the same.
        [Test]
        public void ThePilotsFormat3FileKeepsItsValuesAndSavesAsFormat4()
        {
            (string name, double value)[] held =
            {
                ("roll_rc_rate", 5), ("roll_srate", 22), ("roll_expo", 45), ("pitch_rc_rate", 5), ("pitch_srate", 22), ("pitch_expo", 45),
                ("yaw_rc_rate", 8), ("yaw_srate", 24), ("yaw_expo", 20), ("thr_mid", 12), ("thr_expo", 12),
            };
            FcSettings expected = FcSettingsStore.PlayerDefault;
            foreach ((string name, double value) in held) Row(name).Set(ref expected, value);
            string dir = TempDir();
            try
            {
                Directory.CreateDirectory(dir);
                string path = FcSettingsStore.PathIn(dir);
                File.WriteAllText(path, PilotsFormat3File);
                FcSettings s = FcSettingsStore.Load(dir, out string error);
                Assert.IsNull(error, "it reads with no problem");
                Assert.AreEqual(PilotsFormat3File, File.ReadAllText(path), "reading writes nothing");
                AssertSame(expected, s, "its eleven values, the rest today's defaults");
                Assert.AreEqual(new[] { 120.0, 80 }, new[] { s.p_yaw, s.i_yaw }, "the yaw it flies: the 4UMA's (D-173)");

                FcSettingsStore.Save(dir, s);
                string saved = File.ReadAllText(path);
                TestContext.WriteLine(saved);
                StringAssert.StartsWith("{\n  \"format\": \"fpv450 fc settings 4\",", saved, "the first save writes format 4");
                foreach (FcSettingRow r in FcSettingRow.Rows)
                    StringAssert.Contains("\"" + r.Name + "\": " + r.Get(s).ToString("R", CultureInfo.InvariantCulture) + (r == FcSettingRow.Rows.Last() ? "\n" : ",\n"),
                        saved, r.Name + ": every row in the file");
                FcSettings back = FcSettingsStore.Load(dir, out error);
                Assert.IsNull(error);
                AssertSame(s, back, "format 4 read back");
                Assert.AreEqual(saved, FcSettingsStore.ToJson(back), "written again, the same file");
            }
            finally
            {
                Clean(dir);
            }
        }
    }
}
