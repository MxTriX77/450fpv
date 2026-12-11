using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Fpv450.Sim.Control;

namespace Fpv450.Input.Radio
{
    /// <summary>
    /// One setting the Calibrate screen edits (INP-03): the FcSettings field of its Betaflight CLI name, shown in the
    /// configurator's units (Shown = CLI value × Mul / Div), stepped as the screen steps it, and checked against
    /// Betaflight 4.5's own range when a file is read. Curve names the screen's preview: 0–2 a rate axis, 3 the throttle,
    /// NoCurve none (the Tuning page's rows).
    /// </summary>
    public sealed class FcSettingRow
    {
        public const int ThrottleCurve = 3, NoCurve = -1;

        public readonly string Name, Group, Label, Format, Unit;
        public readonly int Curve;
        public readonly double Mul, Div;

        /// <summary>CLI units: the screen's step, Betaflight's range, and the slider's range (the screen's, assumed).</summary>
        public readonly double Step, Low, High, SliderLow, SliderHigh;

        /// <summary>Betaflight keeps it a whole number (a uint8 setting).</summary>
        public readonly bool Whole;

        readonly FieldInfo _field;

        FcSettingRow(string name, string group, int curve, string label, string format, string unit, double mul, double div,
            double step, double low, double high, double sliderLow, double sliderHigh, bool whole)
        {
            Name = name; Group = group; Curve = curve; Label = label; Format = format; Unit = unit; Mul = mul; Div = div;
            Step = step; Low = low; High = high; SliderLow = sliderLow; SliderHigh = sliderHigh; Whole = whole;
            _field = FcSettingsStore.Field(name) ?? throw new ArgumentException("FcSettings has no field " + name);
        }

        public double Get(in FcSettings s) => (double)_field.GetValue(s);

        public void Set(ref FcSettings s, double cli)
        {
            object box = s;
            _field.SetValue(box, cli);
            s = (FcSettings)box;
        }

        public double Shown(in FcSettings s) => Get(s) * Mul / Div;

        /// <summary>A CLI value on the screen's step, within Betaflight's range.</summary>
        public double Snap(double cli)
        {
            double v = Math.Round(cli / Step) * Step;
            return v < Low ? Low : v > High ? High : v;
        }

        /// <summary>Null when cli is a value Betaflight takes for this setting, otherwise why not.</summary>
        public string Check(double cli)
        {
            if (!(cli >= Low && cli <= High)) return "'" + Name + "' " + N(cli) + " is outside Betaflight's " + N(Low) + "–" + N(High);
            if (Whole && cli != Math.Floor(cli)) return "'" + Name + "' " + N(cli) + " is not a whole number";
            return null;
        }

        static string N(double v) => v.ToString(CultureInfo.InvariantCulture);

        // ACTUAL rates in tens of °/s: the centre sensitivity and the full-stick rate on 5 °/s steps (the sim default
        // column's halves); Betaflight's range is controlrate_profile.c's ACTUAL limits (rc_rate and srate 200, expo
        // 100) over settings.c's minimums (1, 0, 0). The sliders' 10–250 and 50–1000 °/s are the screen's (assumed).
        static FcSettingRow Centre(string name, string group, int axis) =>
            new FcSettingRow(name, group, axis, "Centre", "0", " °/s", 10, 1, 0.5, 1, 200, 1, 25, false);

        static FcSettingRow MaxRate(string name, string group, int axis) =>
            new FcSettingRow(name, group, axis, "Max rate", "0", " °/s", 10, 1, 0.5, 0, 200, 5, 100, false);

        // Expo, thr_mid and thr_expo: 0–100 whole in the CLI, shown 0.00–1.00 as the configurator shows them.
        static FcSettingRow Hundredths(string name, string group, int curve, string label) =>
            new FcSettingRow(name, group, curve, label, "0.00", "", 1, 100, 1, 0, 100, 0, 100, true);

        // The Tuning page's settings (D-173), each a whole number in the CLI (Betaflight's uint8 and uint16 settings), with
        // Betaflight 4.5.0's range from src/main/cli/settings.c and the constants it names (flight/pid.h PID_GAIN_MAX 250,
        // F_GAIN_MAX 1000, TPA_MAX 100; rx/rx.h RC_SMOOTHING_AUTO_FACTOR_MIN 0 and _MAX 250; PWM_RANGE_MIN 1000 and _MAX
        // 2000; UINT8_MAX 255) (published). The slider spans that range, but for F's (assumed, 0–250: the pilot's quads fly
        // 0–100); the steps reach the whole range.
        static FcSettingRow Integer(string name, string group, string label, string format, string unit, double div,
            double step, double low, double high, double sliderHigh) =>
            new FcSettingRow(name, group, NoCurve, label, format, unit, 1, div, step, low, high, low, sliderHigh, true);

        // P, I and D 0–250, F 0–1000, as the configurator shows them.
        static FcSettingRow[] Pid(string axis, string group) => new[]
        {
            Integer("p_" + axis, group, "P", "0", "", 1, 1, 0, 250, 250),
            Integer("i_" + axis, group, "I", "0", "", 1, 1, 0, 250, 250),
            Integer("d_" + axis, group, "D", "0", "", 1, 1, 0, 250, 250),
            Integer("f_" + axis, group, "F", "0", "", 1, 1, 0, 1000, 250),
        };

        // An RC smoothing cutoff, Hz, 0–255: 0 is auto.
        static FcSettingRow Cutoff(string name, string label) => Integer(name, "RC smoothing", label, "0' Hz';;'auto'", "", 1, 1, 0, 255, 255);

        /// <summary>The Rates page: the rates and the throttle curve, a column a group under its curve.</summary>
        public static readonly FcSettingRow[] Rates =
        {
            Centre("roll_rc_rate", "Roll", 0), MaxRate("roll_srate", "Roll", 0), Hundredths("roll_expo", "Roll", 0, "Expo"),
            Centre("pitch_rc_rate", "Pitch", 1), MaxRate("pitch_srate", "Pitch", 1), Hundredths("pitch_expo", "Pitch", 1, "Expo"),
            Centre("yaw_rc_rate", "Yaw", 2), MaxRate("yaw_srate", "Yaw", 2), Hundredths("yaw_expo", "Yaw", 2, "Expo"),
            Hundredths("thr_mid", "Throttle", ThrottleCurve, "Mid"), Hundredths("thr_expo", "Throttle", ThrottleCurve, "Expo"),
        };

        /// <summary>
        /// The Tuning page (D-173): the PIDs per axis; feedforward's shaping; the motor idle (dshot_idle_value, hundredths
        /// of a percent, shown in %) and TPA; the deadbands, in the stick's µs; and RC smoothing. Only what the flight
        /// controller models: dyn_idle_min_rpm (dynamic idle) is not, so it has no row.
        /// </summary>
        public static readonly FcSettingRow[] Tuning = Join(
            Pid("roll", "Roll"), Pid("pitch", "Pitch"), Pid("yaw", "Yaw"),
            new[]
            {
                Integer("feedforward_transition", "Feedforward", "Transition", "0.00", "", 100, 1, 0, 100, 100),
                Integer("feedforward_jitter_factor", "Feedforward", "Jitter", "0", "", 1, 1, 0, 20, 20),
                Integer("feedforward_boost", "Feedforward", "Boost", "0", "", 1, 1, 0, 50, 50),
                Integer("dshot_idle_value", "Idle and TPA", "Motor idle", "0.00", " %", 100, 10, 0, 2000, 2000),
                Integer("tpa_rate", "Idle and TPA", "TPA rate", "0", " %", 1, 1, 0, 100, 100),
                Integer("tpa_breakpoint", "Idle and TPA", "TPA breakpoint", "0", " µs", 1, 10, 1000, 2000, 2000),
                Integer("deadband", "Deadband", "Roll, pitch", "0", " µs", 1, 1, 0, 32, 32),
                Integer("yaw_deadband", "Deadband", "Yaw", "0", " µs", 1, 1, 0, 100, 100),
                Integer("rc_smoothing_auto_factor", "RC smoothing", "Auto factor", "0", "", 1, 1, 0, 250, 250),
                Cutoff("rc_smoothing_setpoint_cutoff", "Setpoint"),
                Cutoff("rc_smoothing_feedforward_cutoff", "Feedforward"),
            });

        /// <summary>The screen's pages: Rates, then Tuning.</summary>
        public static readonly FcSettingRow[][] Pages = { Rates, Tuning };

        /// <summary>Every row the screen edits, page by page. A new Betaflight setting is a new row.</summary>
        public static readonly FcSettingRow[] Rows = Join(Rates, Tuning);

        static FcSettingRow[] Join(params FcSettingRow[][] parts)
        {
            var all = new List<FcSettingRow>();
            foreach (FcSettingRow[] part in parts) all.AddRange(part);
            return all.ToArray();
        }
    }

    /// <summary>
    /// The pilot's flight-controller settings (INP-03, INP-07, APP-05): fc-settings.json in the user's profile folder
    /// (Unity's persistentDataPath), beside calibration.json, as Betaflight CLI names and CLI values. With no file the
    /// settings are PlayerDefault. The file holds every row the screen edits and any
    /// other FcSettings field that is not its default, so a setting the screen does not show yet survives a save and an
    /// imported `diff all` can write the same form. Reading takes any FcSettings field by its CLI name, checks the rows
    /// against Betaflight's ranges and the whole set against the flight controller, and starts from the defaults for
    /// every name the file leaves out. Saving writes a temporary file and then swaps it in, as CalibrationStore does.
    /// The format's number names the defaults a file was written with (D-076, D-150, D-173): a file of an older format is
    /// read with today's defaults in place of every value that was a default then, and every other value, one the pilot
    /// changed, kept. Reading writes nothing; the next change saves it in today's format.
    /// </summary>
    public static class FcSettingsStore
    {
        public const string FileName = "fc-settings.json";
        const string Format = "fpv450 fc settings 4", Format3 = "fpv450 fc settings 3", Format2 = "fpv450 fc settings 2",
            Format1 = "fpv450 fc settings 1";

        /// <summary>
        /// The player's defaults (D-150; fc-profiles.md §2d): FcSettings.Default with the rates the pilot named their own
        /// (fc-profiles §2: roll and pitch 50 / 250 °/s, expo 0.45; yaw 90 / 300 °/s, expo 0.20); the rest of the rate
        /// profile the pilot flies, as FpvPrep's presets and the pilot's saved quad configs hold it (D-076, §2b): the
        /// deadband, the RC smoothing and the feedforward's shaping; the feedforward gains of the builder whose roll and
        /// pitch PIDs the sim flies (fc-profiles §1; D-165, D-166); the yaw PIDs of the pilot's latest 4UMA configs (D-173);
        /// and a throttle curve of the pilot's quads, `thr_mid` 100 / `thr_expo` 48, on which the drone with the pilot's
        /// usual 2 kg bottle lifts off at about 35 % of stick, measured headless (LiftoffTests). The sim core's
        /// FcSettings.Default stays the controller of its tests and golden flights.
        /// </summary>
        public static FcSettings PlayerDefault
        {
            get
            {
                FcSettings s = FcSettings.Default;
                s.roll_rc_rate = s.pitch_rc_rate = 5; s.roll_srate = s.pitch_srate = 25; s.roll_expo = s.pitch_expo = 45;
                s.yaw_rc_rate = 9; s.yaw_srate = 30; s.yaw_expo = 20;
                s.thr_mid = 100; s.thr_expo = 48;
                s.deadband = 4; s.yaw_deadband = 5;
                s.rc_smoothing_auto_factor = 80;
                s.f_roll = 80; s.f_pitch = 80;
                s.feedforward_transition = 40; s.feedforward_jitter_factor = 12; s.feedforward_boost = 0;
                // pilot: the latest 4UMA configs' yaw (D-173; docs/reviews/w27-liftoff-yaw.md, "Whose tune"): p_yaw 120 and
                // f_yaw 0 set in their PID profile; i_yaw and d_yaw left at Betaflight 4.5.0's PID_YAW_DEFAULT, 80 and 0
                // (published, flight/pid.h). Roll and pitch stay the builder's, FcSettings.Default's (D-165, D-166).
                s.p_yaw = 120; s.i_yaw = 80; s.d_yaw = 0; s.f_yaw = 0;
                return s;
            }
        }

        // The defaults format 3 was written with (D-150): today's, but for the yaw PIDs, which were the builder's, the sim
        // core's FcSettings.Default's (P 45, I 30). A value in a format-3 file equal to that field's was a default; any
        // other value the pilot changed. The rows the screen edited then (the rates and the throttle curve) have the same
        // defaults today, so a format-3 file's rows read as it holds them.
        static readonly object[] Format3Defaults = { Format3PlayerDefault() };

        static FcSettings Format3PlayerDefault()
        {
            FcSettings s = PlayerDefault;
            s.p_yaw = FcSettings.Default.p_yaw; s.i_yaw = FcSettings.Default.i_yaw;
            return s;
        }

        // The defaults format 1 was written with: the sim core's FcSettings.Default, then D-066's player default (FpvPrep's
        // rates, the throttle 100 / 100). A value in a format-1 file equal to that field's in either was a default; any
        // other value the pilot changed.
        static readonly object[] Format1Defaults = { FcSettings.Default, Format1PlayerDefault() };

        static FcSettings Format1PlayerDefault()
        {
            FcSettings s = FcSettings.Default;
            s.roll_rc_rate = s.pitch_rc_rate = 5; s.roll_srate = s.pitch_srate = 22; s.roll_expo = s.pitch_expo = 45;
            s.yaw_rc_rate = 8; s.yaw_srate = 24; s.yaw_expo = 20;
            s.thr_mid = 100; s.thr_expo = 100;
            return s;
        }

        // The defaults format 2 was written with: D-076's player default (FpvPrep's rates, the rest as format 3's) with its
        // throttle 52 / 50 (D-125), and with the 65 / 43 D-125 settled as the default-to-be, which the pilot's save holds.
        // A value in a format-2 file equal to that field's in either was a default; any other value the pilot changed.
        static readonly object[] Format2Defaults = { Format2PlayerDefault(52, 50), Format2PlayerDefault(65, 43) };

        static FcSettings Format2PlayerDefault(double thrMid, double thrExpo)
        {
            FcSettings s = Format3PlayerDefault();
            s.roll_rc_rate = s.pitch_rc_rate = 5; s.roll_srate = s.pitch_srate = 22; s.roll_expo = s.pitch_expo = 45;
            s.yaw_rc_rate = 8; s.yaw_srate = 24; s.yaw_expo = 20;
            s.thr_mid = thrMid; s.thr_expo = thrExpo;
            return s;
        }

        static Dictionary<string, FieldInfo> _fields;

        /// <summary>The FcSettings field of a CLI name, or null.</summary>
        public static FieldInfo Field(string name)
        {
            if (_fields == null)
            {
                var fields = new Dictionary<string, FieldInfo>();
                foreach (FieldInfo f in typeof(FcSettings).GetFields(BindingFlags.Public | BindingFlags.Instance)) fields[f.Name] = f;
                _fields = fields;
            }
            return _fields.TryGetValue(name, out FieldInfo field) ? field : null;
        }

        public static string PathIn(string directory) => Path.Combine(directory, FileName);

        /// <summary>
        /// The settings in directory, through JsonStore: the defaults when there is no file yet, when the file cannot be
        /// read, or when the flight controller refuses the set; a setting that cannot be read, that Betaflight lacks, or
        /// that is outside its range keeps its default and the rest are the file's. error says why, or is null.
        /// </summary>
        public static FcSettings Load(string directory, out string error)
        {
            var problems = new List<string>();
            Dictionary<string, object> root = JsonStore.Load(PathIn(directory), problems, Format, Format3, Format2, Format1);
            bool whole = true;
            FcSettings settings = root != null ? Read(root, problems, out whole) : PlayerDefault;
            error = JsonStore.Message(FileName, problems, whole, (whole ? "" : "for those, ") + "the defaults are in use, and the next change replaces it.");
            return settings;
        }

        public static void Save(string directory, in FcSettings settings) => JsonStore.Save(PathIn(directory), ToJson(settings));

        public static string ToJson(in FcSettings settings)
        {
            var b = new StringBuilder();
            b.Append("{\n  \"format\": ").Append(MiniJson.Quote(Format)).Append(",\n  \"settings\": {");
            var written = new HashSet<string>();
            bool first = true;
            foreach (FcSettingRow row in FcSettingRow.Rows)
            {
                Member(b, ref first, row.Name, row.Get(settings));
                written.Add(row.Name);
            }
            object value = settings, defaults = PlayerDefault;
            foreach (FieldInfo f in typeof(FcSettings).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object v = f.GetValue(value);
                if (written.Contains(f.Name) || Same(v, f.GetValue(defaults))) continue;
                Member(b, ref first, f.Name, v);
            }
            return b.Append("\n  }\n}\n").ToString();
        }

        /// <summary>The settings of a file's text, read as Load reads them, but throwing at anything Load would give its default.</summary>
        public static FcSettings FromJson(string json)
        {
            var problems = new List<string>();
            FcSettings settings = Read(JsonStore.Parse(json, Format, Format3, Format2, Format1), problems, out _);
            return problems.Count == 0 ? settings : throw new FormatException(string.Join("; ", problems));
        }

        // Field by field from the defaults; refused (all the defaults) when the flight controller takes no such set.
        static FcSettings Read(Dictionary<string, object> root, List<string> problems, out bool refused)
        {
            string format = JsonRead.Text(root, "format");
            object[] past = format == Format1 ? Format1Defaults : format == Format2 ? Format2Defaults : format == Format3 ? Format3Defaults : null;
            Dictionary<string, object> set = JsonStore.Field(problems, new Dictionary<string, object>(),
                () => JsonRead.Object(JsonRead.Member(root, "settings"), "'settings'"));
            object box = PlayerDefault;
            foreach (KeyValuePair<string, object> kv in set)
            {
                FieldInfo f = Field(kv.Key);
                if (f == null)
                {
                    problems.Add("no Betaflight setting '" + kv.Key + "' here");
                    continue;
                }
                object v = JsonStore.Field(problems, null, () => Value(f, kv.Key, kv.Value));
                if (v == null) continue;
                if (past != null && Array.Exists(past, d => Same(v, f.GetValue(d)))) continue; // today's default
                f.SetValue(box, v);
            }
            var settings = (FcSettings)box;
            FcSettings defaults = PlayerDefault;
            foreach (FcSettingRow row in FcSettingRow.Rows)
            {
                string problem = row.Check(row.Get(settings));
                if (problem == null) continue;
                problems.Add(problem);
                row.Set(ref settings, row.Get(defaults));
            }
            refused = false;
            try
            {
                new FlightController(settings, RatePreview.AnySpins);
            }
            catch (ArgumentException e)
            {
                problems.Add("the flight controller refuses them: " + e.Message);
                refused = true;
                return PlayerDefault;
            }
            return settings;
        }

        static object Value(FieldInfo f, string key, object v)
        {
            if (f.FieldType == typeof(double))
                return v is double d ? d : throw new FormatException("'" + key + "' is not a number");
            if (f.FieldType == typeof(bool))
                return v is bool b ? b : throw new FormatException("'" + key + "' is not true or false");
            if (f.FieldType.IsEnum && v is string t && Enum.IsDefined(f.FieldType, t)) return Enum.Parse(f.FieldType, t);
            throw new FormatException("'" + key + "' is not one of " + string.Join(", ", Enum.GetNames(f.FieldType)));
        }

        static void Member(StringBuilder b, ref bool first, string name, object v)
        {
            b.Append(first ? "\n" : ",\n").Append("    ").Append(MiniJson.Quote(name)).Append(": ");
            first = false;
            if (v is double d) b.Append(Number(d));
            else if (v is bool on) b.Append(on ? "true" : "false");
            else b.Append(MiniJson.Quote(v.ToString()));
        }

        // The shortest text that reads back to the same double; G17 where a runtime's "R" falls short.
        static string Number(double v)
        {
            string t = v.ToString("R", CultureInfo.InvariantCulture);
            return double.Parse(t, NumberStyles.Float, CultureInfo.InvariantCulture) == v ? t : v.ToString("G17", CultureInfo.InvariantCulture);
        }

        static bool Same(object a, object b) =>
            a is double x && b is double y ? BitConverter.DoubleToInt64Bits(x) == BitConverter.DoubleToInt64Bits(y) : a.Equals(b);
    }
}
