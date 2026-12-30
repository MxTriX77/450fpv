using System;
using System.Linq;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// p7f-damage 1.6b (design 17, D-083): the motor's heat and dirt (Contact.MotorHealth), prop-motor-damage's "Each motor has a health
    /// from heat, dirt and wear" scenarios on HeatScenarios' rigs and the pilot's case.
    /// </summary>
    public class HeatTests
    {
        // "A stalled motor heats and fails": rr jammed at full throttle. Under a 40 A ESC limit (the compared variant, a current source)
        // the windings follow the two-node model's closed form within 1 % of their rise up to the class rating (90 s: the closed form
        // holds the air's conductance at its mean, which over the longer rise to the short is itself 1.06 % off); under the class's ESC (no
        // limit, about 200 A stalled) its magnets pass their maximum, a coil shorts at its hot spot's cut-through (at the class rating
        // before w27-pilot-flight 1.6b) and the motor fails at its breakdown, at printed times; Kt falls with the magnets' heat as 1 + α_B·θ_S. The known-wrong, no heat, never fails.
        // On model 124's ESC (HeatScenarios.Setup, w27-pilot-flight 1.6a's known-wrong switch): it isolates the heat of a motor driven on
        // while stalled. The flown firmware stops such a motor (EscProtectionTests).
        [Test]
        public void AStalledMotorHeatsAndFails()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            MotorInternals m = spec.Internals[HeatScenarios.Corner];
            HeatScenarios.Stall limited = HeatScenarios.Jammed(spec, 40, seconds: 300), rated = HeatScenarios.Jammed(spec, 40, seconds: 90);
            HeatScenarios.Stall free = HeatScenarios.Jammed(spec, double.PositiveInfinity, seconds: 5);
            HeatScenarios.Stall wrong = HeatScenarios.Jammed(spec, double.PositiveInfinity, heat: false, seconds: 5);
            foreach (HeatScenarios.Stall s in new[] { limited, rated, free, wrong }) TestContext.Out.WriteLine(s.Describe());
            Assert.That(limited.Amps, Is.EqualTo(40).Within(1e-9), "the limited stall is a current source");
            Assert.That(rated.ClosedFormError, Is.LessThan(0.01), "the windings follow the closed form within 1 % of their rise");
            foreach (HeatScenarios.Stall s in new[] { limited, free })
            {
                Assert.That(s.ShortAt, Is.Not.NaN, "a coil shorts");
                Assert.That(s.FailAt, Is.GreaterThan(s.ShortAt), "then the motor fails");
                Assert.That(s.PeakWinding, Is.GreaterThanOrEqualTo(m.InsulationBreakdown), "at its breakdown");
                Assert.That(s.KtBeforeShort, Is.EqualTo(s.KtExpected).Within(1e-12), "Kt follows the magnets' reversible coefficient");
                Assert.That(s.KtBeforeShort, Is.LessThan(1), "Kt falls with heat");
            }
            Assert.That(free.FailAt, Is.LessThan(limited.FailAt), "the unlimited stall's larger current fails it sooner");
            Assert.That(wrong.FailAt, Is.NaN, "the known-wrong (no heat) never fails");
            Assert.That(wrong.Events, Is.Zero);
            // The class's published peak (Hobbywing XRotor 3115 900 KV: 81 A for 9 s, its 220 °C wire), from a bench's 25 °C at the drone's
            // full-throttle speed, through the model's laws: drone.json's winding conductance is derived from it, so it reaches the
            // rating; and, information, the drone's own full throttle (47.7 A) held from the air's 15 °C for 30, 60 and 120 s.
            var rig = new HeatScenarios.Rig(HeatScenarios.Setup(spec), default, false);
            MotorHealth h = rig.Health;
            double alpha = rig.Core.Contacts.Spec.CopperTemperatureCoefficient, w = 1500, loss = rig.Core.Propulsion.NoLoadTorque(0) * w;
            foreach ((double amps, double s, double ta) in new[] { (81.0, 9.0, 25.0), (47.7, 30.0, 15.0), (47.7, 60.0, 15.0), (47.7, 120.0, 15.0) })
            {
                HeatScenarios.Burst(h, alpha, m.WindingResistance, amps, w, loss, ta, s, out double tw, out double tsr);
                TestContext.Out.WriteLine($"{amps:F1} A for {s:F0} s turning at {w:F0} rad/s from {ta:F0} °C: the windings {tw:F1} °C, the rest {tsr:F1} °C "
                    + $"(the rating {m.InsulationRating:F0} °C)");
                if (amps > 80) Assert.That(tw, Is.EqualTo(m.InsulationRating).Within(2), "the published peak reaches the rating, no more");
            }
        }

        // w27-pilot-flight 1.6b (w27-grinding 5.2, D-184): a coil shorts where its hot spot, the windings' mean plus the motor's margin,
        // passes the enamel's cut-through (300 °C), not where the mean passes the wire's class (220 °C, a 20,000-hour life). rr held
        // at a current and a speed (its ESC limited to the current at full duty, its speed held step by step) from the air's 15 °C, the
        // margin held at 25, 15 and 5 K. The times are the hand's (tools/flightbench/handcalc/w27_grinding.py, section 5, "HeatTests'
        // two rows"): the class rating, the short, and the failure after it, where the mean passes the cut-through: later than the
        // mean of a motor with no coil shorted (the margin at 0 K, coil and motor in one step), for the copper is without that coil's
        // twelfth of the heat and the coil's loop gives part of it back. The loop's heat at the failure is the hand's too: its coil links
        // its own whole flux (model 124's loop, from the Ke less that coil's share, is 16 % under it). The class rating is logged once
        // (band 11) and shorts nothing. The known-wrong, model 124's rule (ContactSpec.HotSpotShort off), shorts the coil at it.
        [TestCase(79.0, 2030, 10.23, new[] { 14.34, 15.05, 15.76 }, new[] { 17.23, 16.99, 16.57 }, new[] { 3.48, 3.51, 3.59 }, 16.10)]
        [TestCase(60.1, 11912, 40.09, new[] { 56.74, 59.99, 63.33 }, new[] { 68.27, 67.80, 67.15 }, new[] { 11.25, 11.25, 11.28 }, 65.03)]
        public void ACoilShortsAtItsHotSpotsCutThrough(double amps, double rpm, double rating, double[] shorts, double[] fails, double[] loops, double mean)
        {
            double[] margins = { 25, 15, 5 };
            var runs = margins.Select(m => Held(amps, rpm, m, true, fails[0] + 5)).ToArray();
            HeldRun whole = Held(amps, rpm, 0, true, mean + 5), wrong = Held(amps, rpm, 15, false, rating + 1);
            for (int i = 0; i < runs.Length; i++)
                TestContext.Out.WriteLine($"{amps:F1} A at {rpm:F0} rpm, margin {margins[i],2:F0} K: the class rating at {runs[i].Aged:F3} s (by hand {rating:F2}), a coil shorts at "
                    + $"{runs[i].Short:F3} s ({shorts[i]:F2}) at a mean of {runs[i].ShortMean:F2} °C, the motor fails at {runs[i].Fail:F3} s ({fails[i]:F2}), its loop {runs[i].Loop:F3} W ({loops[i]:F2})");
            TestContext.Out.WriteLine($"no margin: the coil and the motor at {whole.Short:F3} and {whole.Fail:F3} s ({mean:F2}); the known-wrong (the class rating's rule): a coil shorts at {wrong.Short:F3} s");
            Clauses.All(c =>
            {
                for (int i = 0; i < runs.Length; i++)
                {
                    string at = $", margin {margins[i]} K";
                    c.That(runs[i].Worst, Is.LessThan(1e-9), "the held current" + at);
                    c.That(runs[i].Aged, Is.EqualTo(rating).Within(0.1), "the class rating is passed at the hand's time" + at);
                    c.That(runs[i].Agings, Is.EqualTo(1), "and logged once" + at);
                    c.That(runs[i].Short, Is.EqualTo(shorts[i]).Within(0.1), "a coil shorts at the hand's time" + at);
                    c.That(runs[i].Fail, Is.EqualTo(fails[i]).Within(0.1), "the motor fails at the hand's time" + at);
                    c.That(runs[i].Loop, Is.EqualTo(loops[i]).Within(2).Percent, "the shorted coil's loop is the hand's" + at);
                }
                c.That(whole.Short, Is.EqualTo(mean).Within(0.1), "with no margin the coil shorts where the mean passes the cut-through");
                c.That(whole.Fail, Is.EqualTo(whole.Short), "and the motor fails with it");
                c.That(wrong.Short, Is.EqualTo(rating).Within(0.1), "the known-wrong shorts a coil at the class rating");
                c.That(wrong.Agings, Is.Zero, "and logs no ageing");
            });
        }

        struct HeldRun
        {
            public double Aged, Short, ShortMean, Fail, Loop, Worst; // s, °C, the loop's heat at the failure (W), the current's worst miss of the held one (A)
            public int Agings;
        }

        // rr at a held current (A) and speed (rpm) for seconds, or to its failure.
        static HeldRun Held(double amps, double rpm, double margin, bool hotSpot, double seconds)
        {
            const int rr = HeatScenarios.Corner;
            DroneSpec spec = RepositoryDrone.Spec();
            // HeatScenarios.Setup flies the unprotected ESC (PropulsionSpec.Esc null): the current limit holds the motor at amps for the heat's
            // law alone, where the flown firmware's limit by speed (42 % of duty at 2,030 rpm) would starve it as the winding heats.
            FlightSetup setup = HeatScenarios.Setup(spec, limit: amps);
            setup.Contacts.HotSpotShort = hotSpot;
            setup.Contacts.WindingHotSpotMin = setup.Contacts.WindingHotSpotMax = margin;
            double hover = StrikeScenarios.HoverDuty(spec);
            var duty = new Corners { FrontRight = hover, RearLeft = hover, FrontLeft = hover };
            duty[rr] = 1;
            var rig = new HeatScenarios.Rig(setup, duty, false);
            var r = new HeldRun { Aged = double.NaN, Short = double.NaN, ShortMean = double.NaN, Fail = double.NaN };
            // The step's start speed that ends it at the held one: the current's torque turns the free rotor by up to 10 rad/s a step.
            double held = rpm * 2 * Math.PI / 60, start = held;
            for (int k = 1; k <= (int)(seconds * 1000) && double.IsNaN(r.Fail); k++)
            {
                rig.Now.RotorSpeed[rr] = start;
                rig.Step();
                start += held - rig.Now.RotorSpeed[rr];
                r.Worst = Math.Max(r.Worst, Math.Abs(rig.Amps - amps));
                r.Loop = rig.Health.LoopHeat(rr);
                for (int i = 0; i < rig.Events.Count; i++)
                {
                    FlightEvent e = rig.Events[i];
                    if (e.Kind != EventKind.MotorDamaged || (e.Index & 0xF) != rr) continue;
                    if (e.Index >> 4 == 11 && r.Agings++ == 0) r.Aged = k / 1000.0;
                    if (e.Index >> 4 == 6) { r.Short = k / 1000.0; r.ShortMean = e.A; }
                    if (e.Index >> 4 == 7) r.Fail = k / 1000.0;
                }
            }
            return r;
        }

        // The hot spot's margin (w27-grinding 7): one draw a motor at the start from its own stream, motor.winding_hot_spot, inside its
        // bounds (5-25 K, assumed), recorded in the header with the switch, which a decoded header gives back; other seeds draw
        // others; every other draw of the flight is the same with or without it.
        [Test]
        public void TheHotSpotsMarginIsDrawnOnceAMotor()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightCore Core(ulong seed, bool on, out FlightSetup setup)
            {
                setup = StrikeScenarios.Setup(spec, StrikeScenarios.Sky, Quat.Identity, null, seed);
                setup.Contacts.HotSpotShort = on;
                return new FlightCore(setup);
            }
            ParameterDraw[] Margins(FlightCore core) => core.Random.Draws.Where(d => d.Stream == "motor.winding_hot_spot").ToArray();
            FlightCore flight = Core(1, true, out FlightSetup flown);
            ParameterDraw[] drawn = Margins(flight), others = flight.Random.Draws.Where(d => d.Stream != "motor.winding_hot_spot").ToArray();
            ParameterDraw[] without = Core(1, false, out _).Random.Draws.ToArray();
            double[] all = Enumerable.Range(1, 200).SelectMany(s => Margins(Core((ulong)s, true, out _))).Select(d => d.Value).ToArray();
            foreach (ParameterDraw d in drawn) TestContext.Out.WriteLine($"{d.Parameter} = {d.Value:F3} K in [{d.Lo}, {d.Hi}], draw {d.Index}");
            TestContext.Out.WriteLine($"200 seeds: {all.Min():F2} to {all.Max():F2} K, mean {all.Average():F2} K");
            flown.Contacts.WindingHotSpotMin = 7;
            LogHeader read = LogHeader.Read(new System.IO.MemoryStream(LogHeader.For(flown, flight).Encode()));
            string[] corners = { "rr", "fr", "rl", "fl" };
            Clauses.All(c =>
            {
                c.That(drawn.Length, Is.EqualTo(4), "a margin a motor");
                for (int k = 0; k < drawn.Length; k++)
                {
                    c.That(drawn[k].Parameter, Is.EqualTo("motor.winding_hot_spot." + corners[k]), "its name");
                    c.That((drawn[k].Lo, drawn[k].Hi, drawn[k].Index), Is.EqualTo((5.0, 25.0, (ulong)k)), drawn[k].Parameter + "'s bounds and index");
                }
                c.That(all.Min(), Is.InRange(5.0, 5.5), "200 seeds reach the least margin");
                c.That(all.Max(), Is.InRange(24.5, 25.0), "and the greatest, and pass neither");
                c.That(others.Select(d => (d.Parameter, d.Value)), Is.EqualTo(without.Select(d => (d.Parameter, d.Value))), "the flight's other draws");
                c.That((read.Contacts.HotSpotShort, read.Contacts.WindingHotSpotMin, read.Contacts.WindingHotSpotMax), Is.EqualTo((true, 7.0, 25.0)), "the header's entry");
            });
        }

        // "A spinning motor cools by its own air": the same current through rr turning at hover and stalled (its ESC limited to that
        // current), 60 s of each flown and printed: turning, its own air (the bell's spin over its side and top, the end turns in the
        // bell's air) takes the heat away, so it settles far cooler, though turning adds its no-load loss (14 W at hover: in the
        // first minute the turning motor runs warmer, the stalled one's rest taking minutes to heat; printed).
        // On model 124's ESC (HeatScenarios.Setup): it isolates the cooling at one current, turning and stalled, and the flown firmware
        // gives a stalled motor no such current.
        [Test]
        public void ASpinningMotorCoolsByItsOwnAir()
        {
            HeatScenarios.Cooling c = HeatScenarios.Cools(RepositoryDrone.Spec());
            TestContext.Out.WriteLine(c.Describe());
            Assert.That(c.StallAmps, Is.EqualTo(c.Amps).Within(1e-9), "the same current stalled");
            Assert.That(c.SteadySpinWinding, Is.LessThan(c.SteadyStallWinding), "settles cooler turning");
            Assert.That(c.SteadySpinStator, Is.LessThan(c.SteadyStallStator), "its stator and bell too");
            Assert.That(c.SpinAir, Is.GreaterThan(2 * c.StallAir), "the spin's air is most of its cooling");
        }

        // What enters the gap (w27-pilot-flight 1.11a, D-189; the literals are section 10's of tools/flightbench/handcalc/w27_dirt.py): of
        // the dry soil a prop carves or a bell scrapes only its dust, by the air, 4.762e-5: 476.2 µg of 10 g of dry crust. The known-wrong,
        // model 128's (ContactSpec.GapDust off), takes 70.7 mg of it from a carve 20 mm deep.
        [Test]
        public void TheGapTakesTheDustsShareOfDrySoil()
        {
            const int rr = HeatScenarios.Corner;
            DroneSpec spec = RepositoryDrone.Spec();
            SoilSet crust = HeatScenarios.Soil("dry_crust");
            MotorHealth carved = Gap(spec), scraped = Gap(spec), wrong = Gap(spec, false);
            HeatScenarios.Carve(carved, crust, 0.010);
            for (int k = 0; k < 1000; k++) scraped.Scrape(rr, 13, 7768 * 2 * Math.PI / 60 * 0.0186, 0.005, crust, 0.001);
            HeatScenarios.Carve(wrong, crust, 0.010);
            TestContext.Out.WriteLine($"of a dry soil {carved.DustShare(rr):E4}; 10 g of dry crust carved: {carved.DirtMass(rr) * 1e9:F2} µg; a bell bearing 13 N for 1 s: "
                + $"{scraped.DirtMass(rr) * 1e9:F2} µg; the known-wrong's 10 g {wrong.DirtMass(rr) * 1e6:F2} mg");
            Clauses.All(c =>
            {
                c.That(carved.DustShare(rr), Is.EqualTo(4.762e-5).Within(0.0005e-5), "the share of a dry soil that reaches the gap");
                c.That(carved.DirtMass(rr) * 1e9, Is.EqualTo(476.2).Within(0.1), "10 g of dry crust carved, µg");
                c.That(scraped.DirtMass(rr) * 1e9, Is.EqualTo(396.3).Within(0.1), "a bell bearing 13 N at 7,768 rpm for 1 s, µg");
                c.That(wrong.DirtMass(rr) * 1e6, Is.EqualTo(70.7).Within(0.05), "the known-wrong's half space, mg");
            });
        }

        // Wet ground gives no dust (1.11a, D-189: its water binds the grains): the same two flights on the dirt track, rr's prop carving it
        // and rr's bell scraping it, put dust in the gap when it is dry and none in Rain (wet) or Severe rain (saturated). The known-wrong
        // (ContactSpec.GapDust off) fills it in every weather.
        [Test]
        public void WetGroundPutsNoDustInTheGap()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double hover = StrikeScenarios.HoverDuty(spec);
            Clauses.All(c =>
            {
                foreach (RainLevel rain in new[] { RainLevel.Sunny, RainLevel.Rain, RainLevel.SevereThunderstorm })
                {
                    double dug = HeatScenarios.Dug(spec, rain, out int passes), wrongDug = HeatScenarios.Dug(spec, rain, out _, dust: false);
                    HeatScenarios.Fouled bell = HeatScenarios.Scraped(spec, hover, seconds: 0.2, rain: rain), wrongBell = HeatScenarios.Scraped(spec, hover, seconds: 0.2, dust: false, rain: rain);
                    TestContext.Out.WriteLine($"{rain}: rr's prop, {passes} passes in the soil, {dug * 1e9:F1} µg in the gap (the known-wrong {wrongDug * 1e6:F1} mg); its bell under "
                        + $"{bell.Normal:F1} N {bell.Mass.Max() * 1e9:F1} µg ({wrongBell.Mass.Max() * 1e6:F1} mg)");
                    c.That(passes, Is.GreaterThan(0), $"{rain}: the prop carves the soil");
                    c.That(bell.Normal, Is.GreaterThan(0), $"{rain}: the bell bears on it");
                    IResolveConstraint dust() => rain == RainLevel.Sunny ? (IResolveConstraint)Is.GreaterThan(0) : Is.Zero;
                    c.That(dug, dust(), $"{rain}: the carve's dust in the gap");
                    c.That(bell.Mass.Max(), dust(), $"{rain}: the scrape's");
                    c.That(wrongDug, Is.GreaterThan(0), $"{rain}: the known-wrong's carve");
                    c.That(wrongBell.Mass.Max(), Is.GreaterThan(0), $"{rain}: and its scrape");
                }
            });
        }

        // What a full gap does (1.11a, D-189; the hand's literals): it holds its loose fill however much comes, and rubs by the spin's press
        // alone, μ·m·ω²·(r_s + g/2)·r_s, nothing at rest. The known-wrong shears at the undisturbed soil's cohesion, 0.453 N·m of dry crust
        // at every speed and at rest.
        [TestCase("dry_crust", 635.5, new[] { 0.0012, 0.0042, 0.0268, 0.0612, 0.1439 }, 0.453)]
        [TestCase("meadow_sod", 525.9, new[] { 0.0008, 0.0026, 0.0166, 0.0380, 0.0893 }, 0.136)]
        [TestCase("dirt_track", 701.2, new[] { 0.0011, 0.0038, 0.0246, 0.0563, 0.1323 }, 0.679)]
        public void AFullGapRubsByTheSquareOfTheSpeed(string ground, double fill, double[] drags, double cohesion)
        {
            const int rr = HeatScenarios.Corner;
            double[] rpm = { 1094, 2030, 5140, 7768, 11912 };
            DroneSpec spec = RepositoryDrone.Spec();
            SoilSet soil = HeatScenarios.Soil(ground);
            MotorHealth part = Gap(spec), full = Gap(spec), wrong = Gap(spec, false);
            double once = fill * 1e-6 / part.DustShare(rr); // the soil carved to fill it, kg
            HeatScenarios.Carve(part, soil, 0.99 * once);
            for (int k = 0; k < 10; k++) HeatScenarios.Carve(full, soil, 1.01 * once);
            HeatScenarios.Carve(wrong, soil, 0.010);
            HeatScenarios.Carve(wrong, soil, 0.010 * (fill * 1.0002e-6 / wrong.DirtMass(rr) - 1)); // the known-wrong's gap just bridged
            double[] rubs = rpm.Select(n => Drag(full, n)).ToArray(), wrongs = rpm.Select(n => Drag(wrong, n)).ToArray();
            double rest = Drag(full, 0), riding = Drag(part, 11912), wrongRest = Drag(wrong, 0);
            TestContext.Out.WriteLine($"{ground}: full at {full.DirtMass(rr) * 1e6:F2} mg after ten fills; " + string.Join(", ", rpm.Select((n, i) => $"{rubs[i]:F5} N·m at {n:F0} rpm"))
                + $"; at rest {rest:F5}; 99 % full {riding:F5} at 11,912 rpm; the known-wrong {string.Join(" / ", wrongs.Select(x => x.ToString("F4")))}, at rest {wrongRest:F4}");
            Clauses.All(c =>
            {
                c.That(full.DirtMass(rr) * 1e6, Is.EqualTo(fill).Within(0.05), "ten fills leave the loose fill, mg");
                for (int i = 0; i < rpm.Length; i++)
                {
                    c.That(rubs[i], Is.EqualTo(drags[i]).Within(0.00006), $"its drag at {rpm[i]} rpm, N·m");
                    c.That(wrongs[i], Is.EqualTo(cohesion).Within(0.002), $"the known-wrong's at {rpm[i]} rpm");
                }
                c.That(rest, Is.Zero, "nothing at rest");
                c.That(riding, Is.Zero, "a layer thinner than the gap touches nothing");
                c.That(wrongRest, Is.EqualTo(cohesion).Within(0.002), "the known-wrong holds a rotor at rest");
            });
        }

        // The rub's work goes into the rest of the motor (1.11a): a full gap of dry crust gives 49.8 W at the hover's 7,768 rpm and 179.5 W at
        // 11,912, by the hand, over the same motor with a clean gap.
        [TestCase(7768, 49.8)]
        [TestCase(11912, 179.5)]
        public void TheDirtsDragHeatsTheMotor(double rpm, double watts)
        {
            const int rr = HeatScenarios.Corner;
            DroneSpec spec = RepositoryDrone.Spec();
            MotorHealth full = Gap(spec), clean = Gap(spec);
            HeatScenarios.Carve(full, HeatScenarios.Soil("dry_crust"), 100);
            Drag(full, rpm); // the step whose drag the next one's heat reads, as in flight
            Drag(clean, rpm);
            double before = full.StatorTemperature(rr) - clean.StatorTemperature(rr);
            Drag(full, rpm);
            Drag(clean, rpm);
            double heat = (full.StatorTemperature(rr) - clean.StatorTemperature(rr) - before) * full.StatorCapacity(rr) / FlightCore.Dt;
            TestContext.Out.WriteLine($"{rpm:F0} rpm: {heat:F2} W into the stator and bell (by hand {watts})");
            Assert.That(heat, Is.EqualTo(watts).Within(0.1));
        }

        // rr's gap in a flight over dry ground, clean at the start; dust false flies model 128's dirt.
        static MotorHealth Gap(DroneSpec spec, bool dust = true)
        {
            FlightSetup setup = StrikeScenarios.Setup(spec, StrikeScenarios.Sky, Quat.Identity, null, world: SoilScenarios.Floor("dry_crust"), table: SoilScenarios.Table());
            setup.Contacts.GapDust = dust;
            return new FlightCore(setup).Contacts.Health;
        }

        // rr's dirt's drag after a step at a speed (rpm), N·m.
        static double Drag(MotorHealth h, double rpm)
        {
            var trace = new StepTrace();
            h.Step(HeatScenarios.Corner, rpm * 2 * Math.PI / 60, 0, 0, FlightCore.Dt, new StepEvents(16), ref trace);
            return trace.DirtDrag[HeatScenarios.Corner];
        }

        // rr's turning bell pressed 0.05 mm into the dirt track (10 N) at the hover's duty, 5 s (1.11a, D-189): its scrape's dust does not
        // fill the gap; with the gap full from the start the dirt rubs by the square of the rotor's speed as it flies (the hand's 0.0563
        // N·m at 7,768 rpm), slows the rotor and never binds it (Propulsion.Bound, MotorBound). The known-wrong, model 128's dirt, packs
        // the gap and binds it.
        [Test]
        public void ATurningBellOnTheGroundIsRubbedByItsDirtAndNotBound()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double hover = StrikeScenarios.HoverDuty(spec);
            HeatScenarios.Fouled scraped = HeatScenarios.Scraped(spec, hover, seconds: 5), full = HeatScenarios.Scraped(spec, hover, seconds: 5, full: true);
            HeatScenarios.Fouled wrong = HeatScenarios.Scraped(spec, hover, seconds: 5, dust: false);
            foreach (HeatScenarios.Fouled f in new[] { scraped, full, wrong })
                TestContext.Out.WriteLine(f.Describe() + $"; {f.EndSpeed * 60 / (2 * Math.PI):F0} rpm at the end");
            Clauses.All(c =>
            {
                c.That(scraped.Normal, Is.GreaterThan(0), "the bell is loaded on the soil");
                c.That(scraped.Mass[0], Is.GreaterThan(0), "its dust enters at once");
                c.That(scraped.PackedAt, Is.NaN, "and does not fill the gap");
                c.That(scraped.Drag.Max(), Is.Zero, "so it drags nothing");
                c.That(full.PackedAt, Is.EqualTo(0.001), "a full gap is logged once, at its first step");
                for (int i = 0; i < full.Times.Length; i++)
                {
                    double turns = full.Speed[i] / (7768 * 2 * Math.PI / 60);
                    c.That(full.Drag[i], Is.EqualTo(0.0563 * turns * turns).Within(0.2).Percent, $"the full gap's drag at {full.Times[i]} s");
                }
                c.That(full.Bound, Is.Zero, "the full gap never binds the rotor");
                c.That(full.EndSpeed, Is.InRange(0.8 * scraped.EndSpeed, scraped.EndSpeed), "it only slows it");
                c.That(wrong.PackedAt, Is.LessThan(5), "the known-wrong packs the gap");
                c.That(wrong.BoundAt, Is.GreaterThanOrEqualTo(wrong.PackedAt), "and binds the rotor");
            });
        }

        // The dust's law recorded and replayed headless (1.11a) on the flown ESC and the groove: the upturned drone on the dry track, its
        // rotors turning as a crash leaves them, at stick 0.6 for 8 s, the three shares raised until its gaps fill inside the flight (the
        // mouth's 40 since 1.9a's reach, model 133; at 20 the rear right gap is then 39 % full at the end). Every step replays bit for bit, the filling and the rub in it, and allocates nothing.
        [Test]
        public void ADustyFlightReplaysBitForBitAndAllocatesNothing()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = HeatScenarios.UpsideSetup(spec, turning: 0.6);
            setup.Contacts.DustShare = setup.Contacts.VentPassage = 1;
            setup.Contacts.MouthShare = 40;
            var core = new FlightCore(setup);
            var stream = new System.IO.MemoryStream();
            LogHeader header = LogHeader.For(setup, core);
            header.WorldId = "track";
            header.SetDrone(spec, spec.Nominal);
            var recorder = new FlightRecorder(stream, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            long allocated = 0;
            int filled = 0;
            double rub = 0;
            for (int k = 0; k < 8000; k++)
            {
                var stick = new Control.StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = true, Throttle = 0.6 };
                long before = AllocProbe.Before();
                core.Advance(stick);
                if (k >= 100) allocated += AllocProbe.After(before);
                for (int i = 0; i < core.Events.Count; i++)
                    if (core.Events[i].Kind == EventKind.MotorDamaged && core.Events[i].Index >> 4 == 8) filled++;
                for (int c = 0; c < 4; c++) rub = Math.Max(rub, core.Trace.DirtDrag[c]);
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
            }
            recorder.Close();
            ContactScenarios.RepositoryMaterials(out ulong materials);
            ReplayResult replay = FlightReplay.Run(new System.IO.MemoryStream(stream.ToArray()), id => SoilScenarios.Floor("dirt_track"), spec.ContentHash, null,
                SoilScenarios.Table().Hash, materialsHash: materials);
            TestContext.Out.WriteLine($"{filled} gaps full, the most rub {rub:F4} N·m; {allocated} B allocated in the last 7.9 s; replay: {replay.Outcome}, {replay.Steps} steps; {replay.Message}");
            Clauses.All(c =>
            {
                c.That(recorder.Fault, Is.Null, "the recorder");
                c.That(filled, Is.EqualTo(4), "the four gaps fill, each logged once");
                c.That(rub, Is.GreaterThan(0), "and rubs");
                c.That(allocated, Is.Zero, AllocProbe.Report());
                c.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
                c.That(replay.Steps, Is.EqualTo(8000), "every step");
            });
        }

        // "A grind outlasts its dirt" (1.11a on 1.6d's groove; the literals are section 10's of tools/flightbench/handcalc/w27_dirt.py): a rotor
        // at the hover's command mills dry crust 20 mm deep for 10 s, slid at the speed that cuts what a sink of 0.07 m/s cuts there, which keeps it over 4,000 rpm, or of 0.12
        // m/s, under it from the start, where each blade pays along its way (1.9d). With its gap full from the start it turns on, slower than
        // the same rotor with a clean gap by the rub's own 93 rpm after 1 s and 104 after 10 s, when the rub has warmed the motor too, or 52 after
        // 10 s (near the limit's hump the two take 1.4 s to part that far); by the law's own shares the gap does not fill. The known-wrong, model 128's dirt, packs the gap and stops the rotor.
        [TestCase(0.5220, 4784, 4487, 93, 104)]
        [TestCase(0.8948, 3744, 3353, double.NaN, 52)]
        public void AGrindOutlastsItsDirt(double slide, double after1, double after10, double rub1, double rub10)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            const double hover = 0.4491;
            HeatScenarios.Mill clean = HeatScenarios.Milled(spec, hover, slide, false), full = HeatScenarios.Milled(spec, hover, slide, true);
            HeatScenarios.Mill wrong = HeatScenarios.Milled(spec, hover, slide, false, dust: false);
            TestContext.Out.WriteLine("a clean gap: " + clean.Describe());
            TestContext.Out.WriteLine("a full gap: " + full.Describe());
            TestContext.Out.WriteLine("model 128's dirt (the known-wrong): " + wrong.Describe());
            TestContext.Out.WriteLine($"the rub takes {clean.Rpm1 - full.Rpm1:F1} rpm after 1 s and {clean.Rpm10 - full.Rpm10:F1} after 10 s ({rub10})");
            Clauses.All(c =>
            {
                c.That(clean.Rpm1, Is.EqualTo(after1).Within(5).Percent, "the clean grind's speed after 1 s, rpm");
                c.That(clean.Rpm10, Is.EqualTo(after10).Within(5).Percent, "and after 10 s");
                c.That(clean.FullAt, Is.NaN, "its dust does not fill the gap");
                if (rub1 > 0) c.That(clean.Rpm1 - full.Rpm1, Is.EqualTo(rub1).Within(10).Percent, "the rub's part, rpm");
                c.That(clean.Rpm10 - full.Rpm10, Is.EqualTo(rub10).Within(10).Percent, "with 10 s of its heat in the motor, rpm");
                c.That(full.BoundAt, Is.NaN, "the full gap never binds it");
                c.That(full.StoppedAt, Is.NaN, "nor stops it");
                c.That(wrong.FullAt, Is.LessThan(10), "the known-wrong packs the gap");
                c.That(wrong.StoppedAt, Is.GreaterThan(wrong.FullAt).And.LessThan(10), "and stops the rotor");
            });
        }

        // The header keeps the switch and the three shares in their own entry (56); a log from before it (a model-126 flight on dry crust)
        // reads the switch off and flies model 128's dirt (BladeRestSoilTests.AModel126LogReadsOffAndReplaysAsFlown replays it).
        [Test]
        public void TheHeaderKeepsTheGapsDust()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = StrikeScenarios.Setup(spec, StrikeScenarios.Sky, Quat.Identity, null);
            (setup.Contacts.DustShare, setup.Contacts.VentPassage, setup.Contacts.MouthShare) = (0.27, 0.5, 0.25);
            ContactSpec Read() => LogHeader.Read(new System.IO.MemoryStream(LogHeader.For(setup, new FlightCore(setup)).Encode())).Contacts;
            ContactSpec on = Read();
            setup.Contacts.GapDust = false;
            ContactSpec off = Read();
            using var file = new System.IO.Compression.GZipStream(System.IO.File.OpenRead(TestFiles.Find("unity/Packages/com.fpv450.sim/Tests/Fixtures/model126-on-its-side.log.gz")),
                System.IO.Compression.CompressionMode.Decompress);
            var old = new System.IO.MemoryStream();
            file.CopyTo(old);
            old.Position = 0;
            Clauses.All(c =>
            {
                c.That((on.GapDust, on.DustShare, on.VentPassage, on.MouthShare), Is.EqualTo((true, 0.27, 0.5, 0.25)), "the entry");
                c.That(off.GapDust, Is.False, "the switch off");
                c.That(LogHeader.Read(old).Contacts.GapDust, Is.False, "a log without the entry flew model 128's dirt");
            });
        }

        // The pilot's case (P26, D-083) as D-186 restates it: a crash leaves the drone on its back on the dirt track with its rotors
        // turning under the throttle the pilot holds (HeatScenarios.Upside: begun flying, FlightSetup.StartFlying, the lowest point of
        // all its blades sweep 3 mm up), held at three levels for 30 s. The motors fail by heat, the insulation's breakdown
        // (MotorDamaged band 7), at different times set by their own loads: at the highest throttle two or more, more than 0.1 s
        // apart, and a higher throttle's first failure no later. An ESC that has stopped a cold motor has not failed it: only the
        // breakdown counts, and each ESC's stop is printed beside it with its windings' temperature then. The premise: the low
        // rotors' blades meet the soil. The known-wrong (a fixed timer: every motor gone a set time after the throttle) fails them
        // together. To model 126 the case began at rest, armed, with the throttle raised 2 s on; what the pilot's ESC does with a
        // rotor the ground holds from rest is ArmedFromRestOnItsBackTheBlockedRotorsAreTriedStoppedAndStayCold's.
        [Test]
        public void UpsideDownOnTheGroundWithThrottleTheMotorsFailOneAfterAnother()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double[] throttles = { 0.3, 0.45, 0.6 };
            var runs = throttles.Select(t => HeatScenarios.Upside(spec, t)).ToArray();
            foreach (HeatScenarios.Upturned u in runs) TestContext.Out.WriteLine(u.Describe());
            double First(HeatScenarios.Upturned u) => u.FailAt.Where(x => !double.IsNaN(x)).DefaultIfEmpty(double.PositiveInfinity).Min();
            HeatScenarios.Upturned top = runs[runs.Length - 1];
            double[] failed = top.FailAt.Where(x => !double.IsNaN(x)).ToArray();
            Clauses.All(c =>
            {
                foreach (HeatScenarios.Upturned u in runs)
                {
                    c.That(u.InSoil.Sum(), Is.GreaterThan(0), $"the premise at throttle {u.Throttle}: the turning blades meet the soil");
                    c.That(u.Tunnels, Is.Zero, $"no tunnel at throttle {u.Throttle}");
                }
                for (int i = 1; i < runs.Length; i++)
                    c.That(First(runs[i]), Is.LessThanOrEqualTo(First(runs[i - 1])), $"throttle {runs[i].Throttle} fails its first motor no later than {runs[i - 1].Throttle}");
                c.That(failed.Length, Is.GreaterThanOrEqualTo(2), "at the highest throttle the motors fail by heat");
                c.That(failed.Length < 2 ? 0 : failed.Max() - failed.Min(), Is.GreaterThan(0.1), "one after another, by their own loads");
            });
            // The known-wrong: a fixed timer, every motor gone the same set time after the throttle (here the physics' median).
            double timer = failed.OrderBy(x => x).ElementAt(failed.Length / 2);
            double[] wrong = { timer, timer, timer, timer };
            TestContext.Out.WriteLine($"the known-wrong fixed timer fails all four at {timer:F3} s at every throttle");
            Assert.That(wrong.Max() - wrong.Min(), Is.Not.GreaterThan(0.1), "the known-wrong fails them together");
        }

        // The true case of a start at rest (w27-pilot-flight 1.6a's law, D-183, D-186): the same drone fallen on its back, armed, the
        // throttle left down for 30 s. A rotor the ground holds never runs: its ESC tries it three times at the start's limit
        // (Bluejay 0.21: 5 of 255, the hand's 5.1 A, every FET off for 0.1 s between, EscProtectionTests) and stops until a disarm,
        // no later than the hand's 4.91 s after the arm, which is a rotor that never moves (one that turns some commutations in a
        // try ends that try sooner). By hand 5.1 A through the motor's 53 mΩ for those seconds is 7 J into 60 g of copper, a third
        // of a kelvin: its windings stay within 1 K of the 15 °C air, nothing shorts and no motor fails. An ESC's stop is not a
        // motor's failure. Which rotors the ground holds is the fall's (the premise is one or more), and with the throttle up the
        // free ones lift the others off it, so the throttle stays down. The known-wrong is model 124's ESC (PropulsionSpec.Esc
        // null), which stops nothing and drives a held rotor at the idle's duty for good: ten times the current or more over the
        // 30 s (a hundred times the heat), its windings out of that kelvin.
        [Test]
        public void ArmedFromRestOnItsBackTheBlockedRotorsAreTriedStoppedAndStayCold()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            HeatScenarios.Upturned u = HeatScenarios.Upside(spec, 0, crashed: false);
            HeatScenarios.Upturned wrong = HeatScenarios.Upside(spec, 0, crashed: false, edit: s => CrosswindScenario.UnprotectedEsc(s.Propulsion));
            TestContext.Out.WriteLine(u.Describe());
            TestContext.Out.WriteLine("known-wrong, model 124's ESC: " + wrong.Describe());
            int[] stopped = Enumerable.Range(0, 4).Where(i => !double.IsNaN(u.StoppedAt[i])).ToArray();
            double heldAmps = stopped.Length == 0 ? 0 : stopped.Max(i => u.Amps[i]);
            Clauses.All(c =>
            {
                c.That(stopped.Length, Is.GreaterThan(0), "the premise: the ground holds a rotor, and its ESC stops it");
                foreach (int i in stopped)
                {
                    string id = HeatScenarios.Ids[i];
                    c.That(u.Tries[i], Is.EqualTo(3), $"{id}: tried three times");
                    c.That(u.StoppedAt[i] + 2 - 0.008, Is.InRange(3.0, 4.95), $"{id}: stopped no later than a rotor that never moves, s after the arm");
                    c.That(u.PeakWinding[i], Is.LessThan(16), $"{id}: its windings stay cold, °C");
                }
                // Which rotors the known-wrong ESC holds is its own: its start's 25 of 255 turns a prop the pilot's 5 cannot.
                c.That(wrong.Amps.Max(), Is.GreaterThan(10 * heldAmps), "the known-wrong ESC drives a rotor it holds for good, A");
                c.That(wrong.PeakWinding.Max(), Is.GreaterThan(20), "and heats it, °C");
                c.That(u.FailAt.Count(x => !double.IsNaN(x)), Is.Zero, "no motor fails");
                c.That(u.ShortAt.Count(x => !double.IsNaN(x)), Is.Zero, "and no coil shorts");
                c.That(u.Tunnels, Is.Zero, "no tunnel");
                c.That(wrong.StoppedAt.Count(x => !double.IsNaN(x)), Is.Zero, "the known-wrong ESC stops nothing");
            });
        }

        // Motors that heat, short and fail on the flown laws, recorded and replayed headless: the ESC's firmware (1.6a, 1.9e), the groove
        // (1.6d) and the gap's dust (1.11a) at its own shares. The pilot's case at full throttle on crater spoil, the drone on its back with
        // its rotors turning as a crash leaves them. Every step replays bit for bit and allocates nothing. It lies 6° off flat, on its payload,
        // which holds all four props clear, and 56 s of full throttle heat its motors: fl's coil shorts at 44.9 s and it fails at 46.1 s, rl's
        // shorts at 55.7 s; the drone then rolls over and its other props cut grooves in the spoil and take its dust. Tipped 24°, as to model
        // 137, whether a motor heats turns on the seed, on this blade as on 137's: at full throttle on spoil one seed of three fails a motor
        // inside 45 s on each, and not the same seed. So the flat lie is the one held here. To model 129 this flew the track for 12 s on model 124's ESC, whose rotors the packed dirt stalled and burnt.
        [Test]
        public void TheUpturnedMotorsReplayBitForBitAndAllocateNothing()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = HeatScenarios.UpsideSetup(spec, turning: 1, tip: 6);
            setup.World = SoilScenarios.Floor("crater_spoil");
            var core = new FlightCore(setup);
            var stream = new System.IO.MemoryStream();
            LogHeader header = LogHeader.For(setup, core);
            header.WorldId = "crater spoil";
            header.SetDrone(spec, spec.Nominal);
            var recorder = new FlightRecorder(stream, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            long steps = 0, allocated = 0;
            int health = 0, shorts = 0, failures = 0;
            for (int k = 0; k < 56000; k++)
            {
                var stick = new Control.StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = true, Throttle = 1 };
                long before = AllocProbe.Before();
                core.Advance(stick);
                if (k >= 100) allocated += AllocProbe.After(before);
                for (int i = 0; i < core.Events.Count; i++)
                {
                    int band = core.Events[i].Index >> 4;
                    if (core.Events[i].Kind != EventKind.MotorDamaged || band < 5) continue;
                    health++;
                    if (band == 6) shorts++;
                    if (band == 7) failures++;
                    TestContext.Out.WriteLine($"  motor {core.Events[i].Index & 0xF}, band {band}, at {(k + 1) / 1000.0:F3} s");
                }
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
                steps++;
            }
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            TestContext.Out.WriteLine($"  {health} health events over {steps} steps; {allocated} B allocated in the last 55.9 s");
            Assert.That(health, Is.GreaterThan(3), "the motors heat");
            Assert.That(shorts, Is.GreaterThan(0), "a coil shorts");
            Assert.That(failures, Is.GreaterThan(0), "and a motor fails");
            Assert.That(Enumerable.Range(0, 4).Count(i => core.Trace.DirtMass[i] > 0 && core.Trace.GrooveDepth[i] > 0), Is.GreaterThanOrEqualTo(2), "rotors cut their grooves and take the dust");
            Assert.That(allocated, Is.Zero, AllocProbe.Report());
            ContactScenarios.RepositoryMaterials(out ulong materials);
            ReplayResult replay = FlightReplay.Run(new System.IO.MemoryStream(stream.ToArray()), id => SoilScenarios.Floor("crater_spoil"), spec.ContentHash, null,
                SoilScenarios.Table().Hash, materialsHash: materials);
            TestContext.Out.WriteLine($"  replay: {replay.Outcome}, {replay.Steps} steps; {replay.Message}");
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
            Assert.That(replay.Steps, Is.EqualTo(steps));
        }
    }
}
