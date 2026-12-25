using System;
using System.Linq;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using NUnit.Framework;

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

        // "Dirt in the gap drags, then binds": rr's turning bell pressed 0.05 mm into the dirt track (10 N) at the hover's duty: the dirt
        // in its gap and its drag rise, and past the gap's capacity it binds by the bind law (Propulsion.Bound, MotorBound), then its
        // stalled current heats it (printed). At a low duty, 0.15, the dirt's drag slows the rotor so it scrapes in little more
        // (printed). The known-wrong, no dirt, never binds.
        [Test]
        public void DirtInTheGapDragsThenBinds()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double hover = StrikeScenarios.HoverDuty(spec);
            HeatScenarios.Fouled f = HeatScenarios.Scraped(spec, hover, seconds: 5), wrong = HeatScenarios.Scraped(spec, hover, heat: false, seconds: 5);
            HeatScenarios.Fouled slow = HeatScenarios.Scraped(spec, 0.15);
            TestContext.Out.WriteLine(f.Describe());
            TestContext.Out.WriteLine(slow.Describe());
            TestContext.Out.WriteLine(wrong.Describe());
            Assert.That(f.Normal, Is.GreaterThan(0), "the bell is loaded on the soil");
            for (int i = 1; i < f.Times.Length; i++)
            {
                Assert.That(f.Mass[i], Is.GreaterThanOrEqualTo(f.Mass[i - 1]), "the dirt only grows");
                Assert.That(f.Drag[i], Is.GreaterThanOrEqualTo(f.Drag[i - 1]), "and its drag");
            }
            Assert.That(f.Mass[0], Is.GreaterThan(0), "dirt enters at once");
            Assert.That(f.PackedAt, Is.Not.NaN, "the gap packs");
            Assert.That(f.BoundAt, Is.GreaterThanOrEqualTo(f.PackedAt), "and then the motor binds");
            Assert.That(wrong.Bound, Is.Zero, "without dirt it never binds");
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

        // The pilot's case at its top throttle recorded and replayed headless: heating, shorting, failing and fouling motors, every step
        // bit for bit; and its steps through them allocate nothing. 12 s of throttle since the board's gyro (w26-pid-wobble 1.2, model
        // 113; 7 s before): on it the first short comes at 8.94 s of throttle (8.30 s with the chip's chain but no noise, 5.47 s on
        // model 112's reading, 1.70 s on the ideal gyro: the chain moves it, not the noise), so the window holds the four gaps
        // packing, three shorts and a failure (8 events at band 5 or more; 2 in the first 7 s). On model 124's ESC (w27-pilot-flight
        // 1.6a's known-wrong switch): the replay needs motors that short and fail, and the flown firmware stops them cold.
        // Since w27-pilot-flight 1.10 it begins as the pilot's case does, its rotors turning under the throttle as a crash leaves
        // them, for 14 s: from rest, dropped from its lowest disc's rim, model 128's drone lies on its payload and heats nothing.
        // 4 events at band 5 or more, and a flight begun flying on the ground replays through them.
        [Test]
        public void TheUpturnedMotorsReplayBitForBitAndAllocateNothing()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = HeatScenarios.UpsideSetup(spec, turning: 0.6);
            setup.Propulsion.Esc = null;
            var core = new FlightCore(setup);
            var stream = new System.IO.MemoryStream();
            LogHeader header = LogHeader.For(setup, core);
            header.WorldId = "track";
            header.SetDrone(spec, spec.Nominal);
            var recorder = new FlightRecorder(stream, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            long steps = 0, allocated = 0;
            int health = 0;
            for (int k = 0; k < 14000; k++)
            {
                var stick = new Control.StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = true, Throttle = 0.6 };
                long before = AllocProbe.Before();
                core.Advance(stick);
                if (k >= 100) allocated += AllocProbe.After(before);
                for (int i = 0; i < core.Events.Count; i++)
                    if (core.Events[i].Kind == EventKind.MotorDamaged && core.Events[i].Index >> 4 >= 5) health++;
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
                steps++;
            }
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            TestContext.Out.WriteLine($"  {health} health events over {steps} steps; {allocated} B allocated in the 13.9 s after its first 0.1");
            Assert.That(health, Is.GreaterThan(3), "the motors short and fail");
            Assert.That(allocated, Is.Zero, AllocProbe.Report());
            ContactScenarios.RepositoryMaterials(out ulong materials);
            ReplayResult replay = FlightReplay.Run(new System.IO.MemoryStream(stream.ToArray()), id => SoilScenarios.Floor("dirt_track"), spec.ContentHash, null,
                SoilScenarios.Table().Hash, materialsHash: materials);
            TestContext.Out.WriteLine($"  replay: {replay.Outcome}, {replay.Steps} steps; {replay.Message}");
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
            Assert.That(replay.Steps, Is.EqualTo(steps));
        }
    }
}
