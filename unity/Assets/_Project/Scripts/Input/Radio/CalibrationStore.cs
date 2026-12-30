using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Fpv450.Input.Radio
{
    /// <summary>
    /// The pilot's named calibration profiles (INP-02, APP-05): one JSON file, calibration.json, in the user's profile
    /// folder (Unity's persistentDataPath), with the active profile's name. A profile saved under a name it already has
    /// replaces it. Saving writes a temporary file and then swaps it in, so a crash never leaves half a file.
    /// </summary>
    public sealed class CalibrationStore
    {
        public const string FileName = "calibration.json";
        const string Format = "fpv450 calibration 1";

        public CalibrationStore(string directory) => FilePath = Path.Combine(directory, FileName);

        public string FilePath { get; }

        public List<CalibrationProfile> Profiles { get; } = new List<CalibrationProfile>();

        /// <summary>The active profile's name, or "" for none.</summary>
        public string Active = "";

        public CalibrationProfile Find(string name) => Profiles.Find(p => p.Name == name);

        public CalibrationProfile ActiveProfile => Find(Active);

        /// <summary>Adds the profile (a copy), replacing one of its name, and makes it the active one.</summary>
        public void Put(CalibrationProfile profile)
        {
            Profiles.RemoveAll(p => p.Name == profile.Name);
            Profiles.Add(profile.Clone());
            Active = profile.Name;
        }

        /// <summary>
        /// The store in directory, through JsonStore, never throwing: empty when it has no file yet or the file cannot be
        /// read; a profile that cannot be read in full is left out (a calibration has no default to stand in for a stick),
        /// and an "active" that cannot be read is none. error says why, or is null.
        /// </summary>
        public static CalibrationStore Load(string directory, out string error)
        {
            var problems = new List<string>();
            CalibrationStore store = Load(directory, problems, out bool whole);
            error = JsonStore.Message(FileName, problems, whole, whole
                ? "no profile is in use, and a new calibration replaces it."
                : "those are left out, and a new calibration replaces them.");
            return store;
        }

        /// <summary>The store in directory, as its callers before the tolerant load expect: empty when it has no file yet,
        /// and a FormatException with the reasons when anything in the file cannot be read.</summary>
        public static CalibrationStore Load(string directory)
        {
            var problems = new List<string>();
            CalibrationStore store = Load(directory, problems, out _);
            return problems.Count == 0 ? store : throw new FormatException(string.Join("; ", problems));
        }

        static CalibrationStore Load(string directory, List<string> problems, out bool whole)
        {
            var store = new CalibrationStore(directory);
            Dictionary<string, object> root = JsonStore.Load(store.FilePath, problems, Format);
            whole = root == null;
            if (root != null) store.Read(root, problems);
            return store;
        }

        public void Save() => JsonStore.Save(FilePath, ToJson());

        public string ToJson()
        {
            var b = new StringBuilder();
            b.Append("{\n  \"format\": ").Append(MiniJson.Quote(Format)).Append(",\n");
            b.Append("  \"active\": ").Append(MiniJson.Quote(Active)).Append(",\n");
            b.Append("  \"profiles\": [");
            for (int i = 0; i < Profiles.Count; i++)
            {
                CalibrationProfile p = Profiles[i];
                b.Append(i == 0 ? "\n" : ",\n");
                b.Append("    {\n");
                b.Append("      \"name\": ").Append(MiniJson.Quote(p.Name)).Append(",\n");
                b.Append("      \"device\": ").Append(MiniJson.Quote(p.Device)).Append(",\n");
                b.Append("      \"order\": ").Append(MiniJson.Quote(p.Order)).Append(",\n");
                Stick(b, "roll", p.Roll);
                Stick(b, "pitch", p.Pitch);
                Stick(b, "yaw", p.Yaw);
                Stick(b, "throttle", p.Throttle);
                Switch(b, "arm", p.Arm).Append(",\n");
                Switch(b, "restart", p.Restart);
                if (p.Angle.Control != ArmControl.None) Angle(b.Append(",\n"), p.Angle);
                b.Append("\n");
                b.Append("    }");
            }
            b.Append(Profiles.Count > 0 ? "\n  ]\n}\n" : "]\n}\n");
            return b.ToString();
        }

        static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

        static void Stick(StringBuilder b, string key, StickCalibration c) =>
            b.Append("      \"").Append(key).Append("\": { \"axis\": ").Append(I(c.Axis))
                .Append(", \"reversed\": ").Append(c.Reversed ? "true" : "false")
                .Append(", \"min\": ").Append(I(c.Min)).Append(", \"centre\": ").Append(I(c.Centre)).Append(", \"max\": ").Append(I(c.Max))
                .Append(", \"deadband\": ").Append(I(c.Deadband)).Append(" },\n");

        static StringBuilder Switch(StringBuilder b, string key, ArmCalibration a) =>
            b.Append("      \"").Append(key).Append("\": { \"control\": ").Append(MiniJson.Quote(a.Control.ToString().ToLowerInvariant()))
                .Append(", \"index\": ").Append(I(a.Index)).Append(", \"threshold\": ").Append(I(a.Threshold))
                .Append(", \"on_high\": ").Append(a.OnHigh ? "true" : "false").Append(" }");

        static void Angle(StringBuilder b, SwitchWindow w) =>
            b.Append("      \"angle\": { \"control\": ").Append(MiniJson.Quote(w.Control.ToString().ToLowerInvariant()))
                .Append(", \"index\": ").Append(I(w.Index)).Append(", \"low\": ").Append(I(w.Low)).Append(", \"high\": ").Append(I(w.High)).Append(" }");

        void Read(Dictionary<string, object> root, List<string> problems)
        {
            Active = JsonStore.Field(problems, "", () => JsonRead.Text(root, "active"));
            List<object> list = JsonStore.Field(problems, new List<object>(),
                () => JsonRead.Member(root, "profiles") as List<object> ?? throw new FormatException("'profiles' is not a list"));
            for (int i = 0; i < list.Count; i++)
            {
                try
                {
                    Profiles.Add(Profile(list[i]));
                }
                catch (FormatException e)
                {
                    problems.Add("profile " + (i + 1) + ": " + e.Message);
                }
            }
        }

        static CalibrationProfile Profile(object item)
        {
            Dictionary<string, object> o = JsonRead.Object(item, "a profile");
            var p = new CalibrationProfile
            {
                Name = JsonRead.Text(o, "name"),
                Device = JsonRead.Text(o, "device"),
                Roll = Stick(o, "roll"),
                Pitch = Stick(o, "pitch"),
                Yaw = Stick(o, "yaw"),
                Throttle = Stick(o, "throttle"),
                Arm = Switch(o, "arm"),
                // A profile saved before the restart switch (2026-11-25) has none.
                Restart = o.ContainsKey("restart") ? Switch(o, "restart") : new ArmCalibration(),
            };
            p.Angle = Angle(o, p);
            return p;
        }

        // Written only when bound, so a profile without one, or saved before it (D-196), has none. A damaged entry is none
        // too, and no problem of the file's: the profile's sticks must not go with it, and the row shows "not set".
        static SwitchWindow Angle(Dictionary<string, object> profile, CalibrationProfile p)
        {
            try
            {
                Dictionary<string, object> o = JsonRead.Object(JsonRead.Member(profile, "angle"), "'angle'");
                var w = new SwitchWindow { Control = Control(o), Index = JsonRead.Int(o, "index"), Low = JsonRead.Int(o, "low"), High = JsonRead.Int(o, "high") };
                if (Enum.IsDefined(typeof(ArmControl), w.Control) && w.Index >= 0 && w.Index < 64 && w.Low <= w.High && AngleChoice.Free(p, w)) return w;
            }
            catch (FormatException)
            {
            }
            return new SwitchWindow();
        }

        static ArmCalibration Switch(Dictionary<string, object> profile, string key)
        {
            Dictionary<string, object> o = JsonRead.Object(JsonRead.Member(profile, key), "'" + key + "'");
            return new ArmCalibration
            {
                Control = Control(o),
                Index = JsonRead.Int(o, "index"),
                Threshold = JsonRead.Int(o, "threshold"),
                OnHigh = JsonRead.Bool(o, "on_high"),
            };
        }

        static ArmControl Control(Dictionary<string, object> o) =>
            Enum.TryParse(JsonRead.Text(o, "control"), true, out ArmControl control) ? control
                : throw new FormatException("'control' is not one of " + string.Join(", ", Enum.GetNames(typeof(ArmControl))));

        static StickCalibration Stick(Dictionary<string, object> profile, string key)
        {
            Dictionary<string, object> o = JsonRead.Object(JsonRead.Member(profile, key), "'" + key + "'");
            return new StickCalibration
            {
                Axis = JsonRead.Int(o, "axis"),
                Reversed = JsonRead.Bool(o, "reversed"),
                Min = JsonRead.Int(o, "min"),
                Centre = JsonRead.Int(o, "centre"),
                Max = JsonRead.Int(o, "max"),
                Deadband = JsonRead.Int(o, "deadband"),
            };
        }
    }
}
