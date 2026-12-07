using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Fpv450.Input.Radio;
using Fpv450.Sim.Wind;

namespace Fpv450.App.Session
{
    /// <summary>The setup's rain (APP-03). The look's (p4-feed, the weather); the G7 physics has no rain.</summary>
    public enum Rain { Sunny, Rain, SevereThunderstorm }

    /// <summary>
    /// The setup screen's choices (APP-03), and nothing else: the payload, the legs (off: the launch stand), the time of
    /// day, the wind, the rain and the start point. The physics takes the payload, the legs, the wind and the start
    /// point; the time of day and the rain are the scene's (the sky, the weather's look).
    /// </summary>
    public sealed class FlightChoices
    {
        /// <summary>The payload's range and step, kg: the pilot's cargo, 0.8–3.0 (D-149).</summary>
        public const double PayloadMin = 0.8, PayloadMax = 3.0, PayloadStep = 0.1;

        /// <summary>
        /// The label beside the payload, kg: the drone without cargo is about this (D-149, the pilot's 3.8). drone.json's
        /// mass build, legs on, without cargo: 3.61 kg with half the line paid out, 3.96 kg on a full spool (derived;
        /// CargoTests keeps both within 0.2 kg of it).
        /// </summary>
        public const double DroneWithoutCargo = 3.8;

        /// <summary>kg, 0.8–3.0 in 0.1 kg steps.</summary>
        public double Payload = 1.0;

        public bool Legs = true;

        /// <summary>Hours, 0 to under 24, continuous: night included.</summary>
        public double TimeOfDay = 12;

        /// <summary>Calm, Windy or Severe (the stand-in wind's levels).</summary>
        public WindLevel Wind = WindLevel.Calm;

        public Rain Rain = Rain.Sunny;

        /// <summary>The start point's name in the world's list; empty for the world's first.</summary>
        public string StartPoint = "";

        public FlightChoices Clone() => (FlightChoices)MemberwiseClone();

        /// <summary>A payload brought into the setup's range.</summary>
        public static double IntoRange(double payload) => Math.Min(PayloadMax, Math.Max(PayloadMin, payload));

        /// <summary>Why these choices cannot fly, or null.</summary>
        public string Check()
        {
            if (!(Payload >= PayloadMin && Payload <= PayloadMax)) return "the payload is outside 0.8–3.0 kg";
            if (Math.Abs(Payload / PayloadStep - Math.Round(Payload / PayloadStep)) > 1e-9) return "the payload is not in 0.1 kg steps";
            if (!(TimeOfDay >= 0 && TimeOfDay < 24)) return "the time of day is outside 0–24 h";
            if (Wind != WindLevel.Calm && Wind != WindLevel.Windy && Wind != WindLevel.Severe) return "the wind is not Calm, Windy or Severe";
            if (Rain != Rain.Sunny && Rain != Rain.Rain && Rain != Rain.SevereThunderstorm) return "the rain is not Sunny, Rain or Severe thunderstorm";
            return null;
        }
    }

    /// <summary>
    /// The last setup (APP-03, APP-05): setup.json beside calibration.json and fc-settings.json in the user's profile
    /// folder, saved and loaded through JsonStore. A file that cannot be read gives the defaults; a choice it holds that
    /// cannot be read, or is one Check refuses, gives that choice's default. Either way error says why, and the file
    /// stays until the next save. A payload outside the setup's range, as the 0–2.0 kg before D-149 could save, is
    /// brought into it, with no error.
    /// </summary>
    public static class SetupStore
    {
        public const string FileName = "setup.json";
        const string Format = "fpv450 setup 1";

        /// <summary>The rain's saved names, by Rain: the one place the rain maps to and from its saved string.</summary>
        static readonly string[] RainNames = { "Sunny", "Rain", "SevereThunderstorm" };

        /// <summary>The Severe thunderstorm's saved name before D-146: a setup that holds it still loads, and the next save
        /// writes the new one.</summary>
        const string OldSevereName = "SevereRain";

        static readonly CultureInfo C = CultureInfo.InvariantCulture;

        public static string PathIn(string directory) => Path.Combine(directory, FileName);

        public static FlightChoices Load(string directory, out string error)
        {
            var problems = new List<string>();
            Dictionary<string, object> o = JsonStore.Load(PathIn(directory), problems, Format);
            FlightChoices choices = o != null ? Read(o, problems) : new FlightChoices();
            error = JsonStore.Message(FileName, problems, o == null, o == null
                ? "the default setup is in use, and the next flight replaces it."
                : "those take their defaults, and the next flight replaces it.");
            return choices;
        }

        public static void Save(string directory, FlightChoices choices) => JsonStore.Save(PathIn(directory), ToJson(choices));

        public static string ToJson(FlightChoices c)
        {
            var b = new StringBuilder();
            b.Append("{\n  \"format\": ").Append(MiniJson.Quote(Format));
            b.Append(",\n  \"payload_kg\": ").Append(c.Payload.ToString("R", C));
            b.Append(",\n  \"legs\": ").Append(c.Legs ? "true" : "false");
            b.Append(",\n  \"time_of_day_h\": ").Append(c.TimeOfDay.ToString("R", C));
            b.Append(",\n  \"wind\": ").Append(MiniJson.Quote(c.Wind.ToString()));
            b.Append(",\n  \"rain\": ").Append(MiniJson.Quote(RainNames[(int)c.Rain]));
            b.Append(",\n  \"start_point\": ").Append(MiniJson.Quote(c.StartPoint ?? ""));
            return b.Append("\n}\n").ToString();
        }

        static FlightChoices Read(Dictionary<string, object> o, List<string> problems)
        {
            var d = new FlightChoices();
            return new FlightChoices
            {
                Payload = JsonStore.Field(problems, d.Payload, () => Checked(new FlightChoices { Payload = FlightChoices.IntoRange(Number(o, "payload_kg")) }).Payload),
                Legs = JsonStore.Field(problems, d.Legs, () => JsonRead.Bool(o, "legs")),
                TimeOfDay = JsonStore.Field(problems, d.TimeOfDay, () => Checked(new FlightChoices { TimeOfDay = Number(o, "time_of_day_h") }).TimeOfDay),
                Wind = JsonStore.Field(problems, d.Wind, () => Checked(new FlightChoices { Wind = Named<WindLevel>(o, "wind") }).Wind),
                Rain = JsonStore.Field(problems, d.Rain, () => RainOf(JsonRead.Text(o, "rain"))),
                StartPoint = JsonStore.Field(problems, d.StartPoint, () => JsonRead.Text(o, "start_point")),
            };
        }

        // One choice read into the defaults, checked as Check checks the whole.
        static FlightChoices Checked(FlightChoices c) => c.Check() is string problem ? throw new FormatException(problem) : c;

        static Rain RainOf(string name)
        {
            if (name == OldSevereName) return Rain.SevereThunderstorm;
            int i = Array.IndexOf(RainNames, name);
            return i >= 0 ? (Rain)i : throw new FormatException("'rain' is not one of " + string.Join(", ", RainNames));
        }

        static double Number(Dictionary<string, object> o, string key) =>
            JsonRead.Member(o, key) is double d ? d : throw new FormatException("'" + key + "' is not a number");

        static T Named<T>(Dictionary<string, object> o, string key) where T : struct
        {
            string text = JsonRead.Text(o, key);
            if (text.Length > 0 && !char.IsDigit(text[0]) && Enum.TryParse(text, false, out T value) && Enum.IsDefined(typeof(T), value)) return value;
            throw new FormatException("'" + key + "' is not one of " + string.Join(", ", Enum.GetNames(typeof(T))));
        }
    }
}
