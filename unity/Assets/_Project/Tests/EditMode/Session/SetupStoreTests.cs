using System;
using System.IO;
using System.Linq;
using Fpv450.App.Session;
using Fpv450.Sim.Wind;
using NUnit.Framework;

namespace Fpv450.Tests.Session
{
    // setup.json through the one JSON store (refactor 2.44, APP-03, APP-05): a file as today's builds write it, written
    // here as a sample (never the pilot's own), loads unchanged and writes back the same; the rain's three saved names map
    // both ways in one place, and the Severe thunderstorm's old name loads and saves as the new one (D-146); an empty, broken or foreign file gives the default setup, and a partly broken one keeps every
    // choice it can read, each time with a message and without a throw.
    public sealed class SetupStoreTests
    {
        string _dir;

        [SetUp]
        public void MakeDir()
        {
            _dir = Path.Combine(Path.GetTempPath(), "fpv450-setup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        static string Setup(string payload, string wind, string rain) => string.Join("\n",
            "{",
            "  \"format\": \"fpv450 setup 1\",",
            "  \"payload_kg\": " + payload + ",",
            "  \"legs\": false,",
            "  \"time_of_day_h\": 5.25,",
            "  \"wind\": " + wind + ",",
            "  \"rain\": " + rain + ",",
            "  \"start_point\": \"origin\"",
            "}") + "\n";

        string Write(string text)
        {
            File.WriteAllText(SetupStore.PathIn(_dir), text);
            return text;
        }

        [Test]
        public void TodaysSetupFileLoadsUnchangedAndWritesBackTheSame()
        {
            string text = Write(Setup("1.7", "\"Severe\"", "\"SevereThunderstorm\""));
            FlightChoices c = SetupStore.Load(_dir, out string error);
            Assert.IsNull(error);
            Assert.AreEqual((1.7, false, 5.25, WindLevel.Severe, Rain.SevereThunderstorm, "origin"), (c.Payload, c.Legs, c.TimeOfDay, c.Wind, c.Rain, c.StartPoint));
            Assert.AreEqual(text, SetupStore.ToJson(c), "read field for field");
            SetupStore.Save(_dir, c);
            Assert.AreEqual(text, File.ReadAllText(SetupStore.PathIn(_dir)), "saved, the same file");
            Assert.AreEqual(new[] { SetupStore.FileName }, Directory.GetFiles(_dir).Select(Path.GetFileName).ToArray(), "no temporary file left");
        }

        [Test]
        public void TheRainsSavedNamesMapBothWays()
        {
            foreach ((Rain rain, string name) in new[] { (Rain.Sunny, "Sunny"), (Rain.Rain, "Rain"), (Rain.SevereThunderstorm, "SevereThunderstorm") })
            {
                SetupStore.Save(_dir, new FlightChoices { Rain = rain });
                StringAssert.Contains("\"rain\": \"" + name + "\"", File.ReadAllText(SetupStore.PathIn(_dir)), name);
                Write(Setup("1", "\"Calm\"", "\"" + name + "\""));
                Assert.AreEqual(rain, SetupStore.Load(_dir, out string error).Rain, name);
                Assert.IsNull(error, name);
            }
        }

        [Test]
        public void ASetupWithSevereRainLoadsAsTheSevereThunderstorm()
        {
            string old = Write(Setup("1.7", "\"Severe\"", "\"SevereRain\""));
            FlightChoices c = SetupStore.Load(_dir, out string error);
            Assert.IsNull(error, "the old name is no error");
            Assert.AreEqual(Rain.SevereThunderstorm, c.Rain);
            Assert.AreEqual(old, File.ReadAllText(SetupStore.PathIn(_dir)), "loading writes nothing");
            SetupStore.Save(_dir, c);
            Assert.AreEqual(old.Replace("\"SevereRain\"", "\"SevereThunderstorm\""), File.ReadAllText(SetupStore.PathIn(_dir)), "saved under the new name");
        }

        [Test]
        public void APartlyBrokenSetupKeepsEveryChoiceItCanRead()
        {
            string text = Write(Setup("3.5", "\"Gale\"", "\"severe rain\""));
            FlightChoices c = SetupStore.Load(_dir, out string error);
            TestContext.WriteLine(error);
            var d = new FlightChoices();
            Assert.AreEqual((d.Payload, false, 5.25, d.Wind, d.Rain, "origin"), (c.Payload, c.Legs, c.TimeOfDay, c.Wind, c.Rain, c.StartPoint));
            Assert.AreEqual("setup.json could not be read in part (the payload is outside 0–2.0 kg; 'wind' is not one of Still, Calm, Windy, Severe, Steady; "
                + "'rain' is not one of Sunny, Rain, SevereThunderstorm): those take their defaults, and the next flight replaces it.", error);
            Assert.AreEqual(text, File.ReadAllText(SetupStore.PathIn(_dir)), "loading writes nothing");

            // Each choice is checked as Check checks the whole: a wind the sim has but the setup does not offer, too.
            Write(Setup("1.25", "\"Steady\"", "\"Rain\"").Replace("  \"legs\": false,\n", "").Replace("5.25", "24"));
            c = SetupStore.Load(_dir, out error);
            TestContext.WriteLine(error);
            Assert.AreEqual((d.Payload, d.Legs, d.TimeOfDay, d.Wind, Rain.Rain), (c.Payload, c.Legs, c.TimeOfDay, c.Wind, c.Rain));
            StringAssert.Contains("the payload is not in 0.1 kg steps", error);
            StringAssert.Contains("missing 'legs'", error);
            StringAssert.Contains("the time of day is outside 0–24 h", error);
            StringAssert.Contains("the wind is not Calm, Windy or Severe", error);
        }

        [Test]
        public void AnEmptyBrokenOrForeignSetupGivesTheDefaults()
        {
            foreach ((string text, string reason) in new[] { ("", "the file is empty"), ("{ not json", "JSON line 1"),
                ("{ \"format\": \"fpv450 quality 1\", \"preset\": \"Low\" }", "the file is not fpv450 setup 1") })
            {
                Write(text);
                FlightChoices c = SetupStore.Load(_dir, out string error);
                Assert.AreEqual(SetupStore.ToJson(new FlightChoices()), SetupStore.ToJson(c), reason);
                StringAssert.StartsWith("setup.json could not be read (" + reason, error);
                StringAssert.EndsWith("): the default setup is in use, and the next flight replaces it.", error);
                Assert.AreEqual(text, File.ReadAllText(SetupStore.PathIn(_dir)), reason + ": the file stays until the next save");
            }
            File.Delete(SetupStore.PathIn(_dir));
            Assert.AreEqual(SetupStore.ToJson(new FlightChoices()), SetupStore.ToJson(SetupStore.Load(_dir, out string none)), "no file yet");
            Assert.IsNull(none);
        }
    }
}
