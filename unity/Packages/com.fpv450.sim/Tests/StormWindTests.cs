using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w23-storm-and-rain 1.2 (design 2, D-146): the Severe thunderstorm's wind. The storm's history inside the pilot's
    // bounds (its mean 3 m/s over the chosen wind's, no burst past 7 m/s over it) with its bursts, lulls, half-strength
    // spells and turns; the field that flies it (the mean, the bearing, the fluctuations' gain) and the field without it;
    // the rain's choice that carries it, its switch and its names; the header's entry; and the storm against the rain
    // golden. The bounds fail a known-wrong storm (the other reading of the pilot's 7 m/s).
    public sealed class StormWindTests
    {
        const int Horizon = 7200;

        static string F(double x, string format = "0.000") => x.ToString(format, CultureInfo.InvariantCulture);

        static double Centre(WindLevel level) =>
            level == WindLevel.Calm ? WindPreset.CalmCentre : level == WindLevel.Windy ? WindPreset.WindyCentre : WindPreset.SevereCentre;

        // The pooled mean and the largest speed of `seeds` histories of the horizon at a strength.
        static void Pool(StormPreset preset, double strength, int seeds, out double mean, out double largest, out double least)
        {
            double sum = 0;
            largest = 0;
            least = double.PositiveInfinity;
            for (ulong seed = 1; seed <= (ulong)seeds; seed++)
            {
                var storm = new StormWind(preset, new FlightRandom(seed), strength, 0, Horizon);
                for (int i = 0; i < storm.Seconds; i++)
                {
                    double s = storm.SpeedAt(i);
                    sum += s;
                    largest = Math.Max(largest, s);
                    least = Math.Min(least, s);
                }
            }
            mean = sum / (seeds * (double)(Horizon + 1));
        }

        [Test]
        public void TheStormKeepsThePilotsMeanAndTop()
        {
            foreach (WindLevel level in new[] { WindLevel.Calm, WindLevel.Windy, WindLevel.Severe })
            {
                double u = Centre(level);
                Pool(new StormPreset(), u, 60, out double mean, out double largest, out double least);
                TestContext.Out.WriteLine($"{level}, U {F(u)} m/s, 60 histories of {Horizon} s: mean {F(mean)} (the bound {F(u + 3)}), "
                    + $"largest {F(largest)} (the bound {F(u + 7)}), least {F(least)}");
                // The pilot's mean: design 2.3's Monte Carlo reads it within 0.3 %; 60 histories scatter about 1 %.
                Assert.That(mean, Is.EqualTo(u + 3).Within(0.04 * (u + 3)), level + ": the storm's mean is 3 m/s over the chosen wind's");
                Assert.That(largest, Is.LessThanOrEqualTo(u + 7), level + ": no burst passes 7 m/s over the chosen wind");
                Assert.That(largest, Is.GreaterThan(u + 6.5), level + ": the strongest bursts reach the top");
                Assert.That(least, Is.GreaterThanOrEqualTo(0).And.LessThan(0.05 * (u + 7)), level + ": the lulls fall to near calm");

                // The known-wrong: the other reading of the pilot's 7 m/s (over the storm's mean: bursts to U + 10) passes the top.
                Pool(new StormPreset { GustRise = 10, BurstRiseLeast = 8 }, u, 5, out _, out double wrong, out _);
                Assert.That(wrong, Is.GreaterThan(u + 7), level + ": bursts to U + 10 fail the pilot's top");
            }
        }

        [Test]
        public void TheSpellsAreBurstsLullsAndHalvesWithTurns()
        {
            var preset = new StormPreset();
            foreach (WindLevel level in new[] { WindLevel.Calm, WindLevel.Windy, WindLevel.Severe })
            {
                double u = Centre(level);
                int bursts = 0, halves = 0, lulls = 0, sequence = 0;
                double burstHold = 0, restHold = 0, held = 0, heldBurst = 0;
                var turns = new List<double>();
                for (ulong seed = 1; seed <= 40; seed++)
                {
                    var storm = new StormWind(preset, new FlightRandom(seed), u, 0, Horizon);
                    double top = storm.Top, last = double.NaN;
                    for (int k = 0; k < storm.Spells.Length; k++)
                    {
                        StormSpell s = storm.Spells[k];
                        Assert.That(s.Ramp == 0 || (s.Ramp >= preset.RampLo - 1e-9 && s.Ramp <= preset.RampHi + 1e-9), "a ramp of 10-200 s, or the chain's first spell");
                        Assert.That(Math.Abs(s.TurnDeg), Is.LessThanOrEqualTo(preset.TurnMostDeg), "a bearing within 45 degrees of the flight's");
                        double mean = s.Kind == StormKind.Burst ? storm.BurstHold : storm.RestHold;
                        Assert.That(s.Hold, Is.GreaterThanOrEqualTo(preset.HoldLeast * mean - 1e-9).And.LessThanOrEqualTo(preset.HoldMost * mean + 1e-9), "a hold of 0.4 to 4 means");
                        if (s.Kind == StormKind.Burst)
                        {
                            Assert.That(s.Speed, Is.InRange(u + preset.BurstRiseLeast, u + preset.GustRise), "a burst of U + 5 to U + 7 m/s");
                            if (!double.IsNaN(last)) turns.Add(Math.Abs(s.TurnDeg - last));
                            last = s.TurnDeg;
                            bursts++;
                            burstHold += s.Hold;
                            heldBurst += s.Hold;
                        }
                        else
                        {
                            if (s.Kind == StormKind.Half) Assert.That(s.Speed, Is.InRange(preset.HalfLo * top, preset.HalfHi * top), "a half-strength spell");
                            else Assert.That(s.Speed, Is.InRange(0, preset.LullMost * top), "a lull");
                            if (s.Kind == StormKind.Half) halves++;
                            else lulls++;
                            restHold += s.Hold;
                        }
                        held += s.Hold;
                        if (k == 0) continue;
                        StormSpell before = storm.Spells[k - 1];
                        Assert.That(s.Kind, Is.Not.EqualTo(before.Kind), "a spell is followed by another kind");
                        Assert.That(s.RampStart, Is.EqualTo(before.HoldEnd), "a ramp starts where the hold before it ends");
                        if (s.Kind != StormKind.Burst) Assert.That(s.TurnDeg, Is.EqualTo(before.TurnDeg), "a rest holds the burst's bearing");
                        // The pilot's own sequence: a burst, a lull, a half-strength spell, a burst.
                        if (k >= 3 && s.Kind == StormKind.Burst && before.Kind == StormKind.Half && storm.Spells[k - 2].Kind == StormKind.Lull
                            && storm.Spells[k - 3].Kind == StormKind.Burst) sequence++;
                    }
                }
                turns.Sort();
                double median = turns[turns.Count / 2], rests = (halves + lulls) / (double)bursts;
                var one = new StormWind(preset, new FlightRandom(1), u, 0, Horizon);
                TestContext.Out.WriteLine($"{level}: 40 histories of {Horizon} s: {bursts} bursts of {F(burstHold / bursts, "0")} s (design {F(one.BurstHold, "0")}), "
                    + $"{halves} halves and {lulls} lulls of {F(restHold / (halves + lulls), "0")} s (design {F(one.RestHold, "0")}); {F(rests, "0.00")} rests a burst; "
                    + $"the held time in bursts {F(heldBurst / held, "0.00")}; burst to burst the bearing turns {F(median, "0")} degrees at the median, "
                    + $"{F(turns[turns.Count * 9 / 10], "0")} at the 90th percentile; the pilot's sequence {sequence} times");
                Assert.That(halves, Is.GreaterThan(0));
                Assert.That(lulls, Is.GreaterThan(0));
                Assert.That(sequence, Is.GreaterThan(0), "a burst, nothing, half strength, a burst again");
                Assert.That(rests, Is.EqualTo(1 / preset.BurstAfterRest).Within(0.2), "1.5 rests a burst");
                Assert.That(burstHold / bursts, Is.EqualTo(one.BurstHold).Within(0.15 * one.BurstHold), "the bursts' mean hold");
                Assert.That(restHold / (halves + lulls), Is.EqualTo(one.RestHold).Within(0.15 * one.RestHold), "the rests' mean hold");
                Assert.That(median, Is.InRange(15.0, 40.0), "a bit other direction: the records' 10-60 degrees");
                Assert.That(turns[turns.Count - 1], Is.LessThanOrEqualTo(2 * preset.TurnMostDeg), "never past 90 degrees between two bursts");
            }
        }

        [Test]
        public void TheFieldFliesTheStormsSpeedBearingAndGain()
        {
            foreach (WindLevel level in new[] { WindLevel.Calm, WindLevel.Severe })
            {
                WindSetup setup = WindSetup.Of(level);
                var plain = new WindField(setup, new FlightRandom(7));
                var field = new WindField(setup, new FlightRandom(7), null, new StormPreset());
                Assert.That(plain.Storm, Is.Null);
                Assert.That(field.Storm, Is.Not.Null);
                Assert.That(field.MeanSpeed, Is.EqualTo(plain.MeanSpeed), "the chosen wind's strength is the flight's own draw");
                Assert.That(field.FromDeg, Is.EqualTo(plain.FromDeg), "and its bearing");
                Assert.That(field.Storm.Strength, Is.EqualTo(plain.MeanSpeed));
                Assert.That(field.Storm.Top, Is.EqualTo(plain.MeanSpeed + 7));
                Assert.That(field.Storm.Mean, Is.EqualTo(plain.MeanSpeed + 3));

                double height = field.Preset.ReferenceHeight, far = 0, worstPlain = 0, worstStorm = 0, least = double.PositiveInfinity, most = 0;
                for (int second = 0; second <= Horizon; second += 7)
                {
                    Assert.That(field.StrengthAt(second), Is.EqualTo(field.Storm.SpeedAt(second)));
                    Assert.That(plain.StrengthAt(second), Is.EqualTo(plain.MeanSpeed));
                    Assert.That(field.FromDegAt(second) - plain.FromDegAt(second), Is.EqualTo(field.Storm.TurnDegAt(second)).Within(1e-9),
                        "the storm's turn on the flight's direction history");

                    // At the reference height over a plane the profile is 1 and the taper 1: the wind is the mean plus the open
                    // modes times the gain, the storm's speed over the strength; without a storm the gain is 1.
                    var point = new Double3(3.0 * second, height, -2.0 * second);
                    long step = second * 1000L;
                    field.Begin(step, point, 0);
                    plain.Begin(step, point, 0);
                    double gain = field.GainAt(second);
                    Assert.That(gain, Is.EqualTo(field.Storm.SpeedAt(second) / field.MeanSpeed).Within(1e-12));
                    Assert.That(plain.GainAt(second), Is.EqualTo(1));
                    Assert.That(field.Mean.Length(), Is.EqualTo(field.Storm.SpeedAt(second)).Within(1e-9), "the mean's speed is the storm's");
                    Assert.That(plain.Mean.Length(), Is.EqualTo(plain.MeanSpeed).Within(1e-9));
                    worstStorm = Math.Max(worstStorm, (field.At(point) - (field.Mean + field.Turbulence(point) * gain)).Length());
                    worstPlain = Math.Max(worstPlain, (plain.At(point) - (plain.Mean + plain.Turbulence(point))).Length());
                    far = Math.Max(far, (field.At(point) - plain.At(point)).Length());
                    least = Math.Min(least, gain);
                    most = Math.Max(most, gain);
                }
                TestContext.Out.WriteLine($"{level}: 2 h of the field at 35 m: the gain {F(least)} to {F(most)}; the storm's wind is up to {F(far)} m/s off the "
                    + $"level's; mean + modes x gain off by {worstStorm:E1} m/s, the level's own by {worstPlain:E1}");
                Assert.That(worstStorm, Is.LessThan(1e-9), "the fluctuations follow the storm's speed");
                Assert.That(worstPlain, Is.LessThan(1e-9));
                Assert.That(far, Is.GreaterThan(1), "the storm is not the level's wind");
                Assert.That(least, Is.LessThan(0.5));
                Assert.That(most, Is.GreaterThan(1));
            }
            Assert.Throws<ArgumentException>(() => new WindField(WindSetup.Of(WindLevel.Still), new FlightRandom(1), null, new StormPreset()),
                "bench air carries no storm");
        }

        [Test]
        public void TheSevereThunderstormCarriesTheStormAtAPilotsLevelOnly()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup Setup(WindLevel wind, RainLevel rain, bool rainOnly)
            {
                FlightSetup s = GoldenFlights.PoweredSetup(spec);
                s.Wind = WindSetup.Of(wind);
                s.Rain = rain;
                s.RainWithoutStorm = rainOnly;
                return s;
            }
            var storm = new FlightCore(Setup(WindLevel.Windy, RainLevel.SevereThunderstorm, false));
            var alone = new FlightCore(Setup(WindLevel.Windy, RainLevel.SevereThunderstorm, true));
            Assert.That(storm.Wind.Storm, Is.Not.Null, "the Severe thunderstorm at a pilot's level flies the storm's wind");
            Assert.That(alone.Wind.Storm, Is.Null, "the switch flies the rain alone (model 109's Severe rain)");
            Assert.That(new FlightCore(Setup(WindLevel.Windy, RainLevel.Rain, false)).Wind.Storm, Is.Null, "Rain has no storm");
            Assert.That(new FlightCore(Setup(WindLevel.Windy, RainLevel.Sunny, false)).Wind.Storm, Is.Null, "Sunny has no storm");
            Assert.That(new FlightCore(Setup(WindLevel.Still, RainLevel.SevereThunderstorm, false)).Wind.Storm, Is.Null, "still air stays a bench's");

            // The storm keeps Severe rain's rain and the chosen wind's draws: every per-flight draw is the same, and the storm
            // opens one stream more.
            var stormDraws = new List<string>();
            var aloneDraws = new List<string>();
            foreach (ParameterDraw d in storm.Random.Draws) stormDraws.Add(d.Stream + " " + d.Parameter + " " + d.Value.ToString("R", CultureInfo.InvariantCulture));
            foreach (ParameterDraw d in alone.Random.Draws) aloneDraws.Add(d.Stream + " " + d.Parameter + " " + d.Value.ToString("R", CultureInfo.InvariantCulture));
            Assert.That(stormDraws, Is.EqualTo(aloneDraws), "the rain's and the chosen wind's draws");
            Assert.That(storm.Rain.RateMmPerHour, Is.EqualTo(alone.Rain.RateMmPerHour));
            var opened = new List<string>(storm.Random.Opened);
            Assert.That(opened.Remove(StormPreset.Stream), Is.True, "the storm's stream is opened and logged by name");
            Assert.That(opened, Is.EqualTo(new List<string>(alone.Random.Opened)), "and no other stream moves");

            // The header: the switch and the storm's preset in their own entry, read back; a replay's setup flies the same.
            foreach (bool flag in new[] { false, true })
            {
                FlightSetup setup = Setup(WindLevel.Windy, RainLevel.SevereThunderstorm, flag);
                LogHeader back = LogHeader.Read(new MemoryStream(LogHeader.For(setup, new FlightCore(setup)).Encode()));
                Assert.That(back.Rain, Is.EqualTo(RainLevel.SevereThunderstorm));
                Assert.That(back.RainWithoutStorm, Is.EqualTo(flag));
                Assert.That(back.StormParameters.Length, Is.EqualTo(flag ? 0 : new StormPreset().Named().Length));
                if (!flag)
                {
                    Assert.That(back.StormParameters[0].Name, Is.EqualTo("mean_rise_m_s"));
                    Assert.That(back.StormParameters[0].Value, Is.EqualTo(3));
                    Assert.That(back.StormParameters[1].Name, Is.EqualTo("gust_rise_m_s"));
                    Assert.That(back.StormParameters[1].Value, Is.EqualTo(7));
                }
                var problems = new List<string>();
                FlightSetup again = back.ToSetup(setup.World, problems);
                Assert.That(again.RainWithoutStorm, Is.EqualTo(flag));
                Assert.That(again.Rain, Is.EqualTo(RainLevel.SevereThunderstorm));
            }
        }

        [Test]
        public void TheOldNameReadsAsTheSevereThunderstorm()
        {
            Assert.That((byte)RainLevel.SevereThunderstorm, Is.EqualTo(2), "the log's byte");
            foreach (string name in new[] { "SevereRain", "severerain", "SevereThunderstorm", "severethunderstorm" })
            {
                Assert.That(RainLevels.TryParse(name, out RainLevel level), Is.True, name);
                Assert.That(level, Is.EqualTo(RainLevel.SevereThunderstorm), name);
            }
            Assert.That(RainLevels.TryParse("Sunny", out RainLevel sunny) && sunny == RainLevel.Sunny);
            Assert.That(RainLevels.TryParse("rain", out RainLevel rain) && rain == RainLevel.Rain);
            Assert.That(RainLevels.TryParse("Severe rain", out _), Is.False);
            Assert.That(RainLevels.TryParse(null, out _), Is.False);
            Assert.That(RainLevels.Name(RainLevel.SevereThunderstorm), Is.EqualTo("SevereThunderstorm"));
            Assert.That(RainLevels.Name(RainLevel.Rain), Is.EqualTo("Rain"));
            Assert.That(RainLevels.Name(RainLevel.Sunny), Is.EqualTo("Sunny"));
            Assert.That(RainLevels.Label(RainLevel.SevereThunderstorm), Is.EqualTo("Severe thunderstorm"));
            // The Severe thunderstorm keeps Severe rain's rain: the heavy class.
            Assert.That(RainPreset.Of(RainLevel.SevereThunderstorm).RateLo, Is.EqualTo(10));
            Assert.That(RainPreset.Of(RainLevel.SevereThunderstorm).RateHi, Is.EqualTo(50));
        }

        // The storm against the rain golden (design 2.8's audit): with the switch the flight is the rain golden, model 109's,
        // every record and event; with the storm it differs and repeats bit for bit. Prints the storm's hash for its pin.
        [Test]
        public void TheStormMovesTheRainGoldenAndReplays()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            WindSetup calm = WindSetup.Of(WindLevel.Calm);
            var alone = new List<ulong>();
            var stormy = new List<ulong>();
            Action<byte[]> Keep(List<ulong> into) => r => into.Add(GoldenFlights.Fnv(0xCBF29CE484222325UL, r, 0, r.Length));
            ulong rain = GoldenFlights.FlyPowered(spec, out FlightCore a, wind: calm, rain: RainLevel.SevereThunderstorm, onRecord: Keep(alone),
                layout: LogFormat.StepSize);
            Assert.That(a.Wind.Storm, Is.Null);
            Assert.That(rain, Is.EqualTo(GoldenFlights.RainPoweredHash), "the rain alone is the rain golden: a flight without the storm steps as model 109");
            ulong storm = GoldenFlights.FlyPowered(spec, out FlightCore b, wind: calm, rain: RainLevel.SevereThunderstorm, onRecord: Keep(stormy), storm: true,
                layout: LogFormat.StepSize);
            ulong again = GoldenFlights.FlyPowered(spec, out _, wind: calm, rain: RainLevel.SevereThunderstorm, storm: true, layout: LogFormat.StepSize);
            Assert.That(b.Wind.Storm, Is.Not.Null);
            int first = 0;
            while (first < alone.Count && first < stormy.Count && alone[first] == stormy[first]) first++;
            StormWind s = b.Wind.Storm;
            TestContext.Progress.WriteLine($"storm golden: Calm ({F(s.Strength)} m/s) and the Severe thunderstorm, hash 0x{storm:X16} (the rain alone 0x{rain:X16}); "
                + $"the records part at step {first} of {stormy.Count}; the storm's speed {F(s.SpeedAt(0))} m/s at the start and {F(s.SpeedAt(10))} at 10 s "
                + $"(top {F(s.Top)}, mean {F(s.Mean)}), its turn {F(s.TurnDegAt(0), "0.0")} degrees; the ends {F((a.State.Position - b.State.Position).Length(), "0.00")} m apart, "
                + $"the storm's flight {F(b.State.Position.Y, "0.00")} m up, crashed {b.State.Crashed}");
            Assert.That(again, Is.EqualTo(storm), "the storm's flight repeats bit for bit from its seed");
            Assert.That(storm, Is.EqualTo(GoldenFlights.StormPoweredHash), "the storm golden is pinned");
            Assert.That(storm, Is.Not.EqualTo(rain), "the storm's wind moves the flight");
            Assert.That(first, Is.LessThan(stormy.Count), "and the records part");
        }
    }
}
