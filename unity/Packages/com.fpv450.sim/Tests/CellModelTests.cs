using System;
using System.Globalization;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // air-and-battery's "The pack is an equivalent circuit from published data" (w26-air-and-battery 1.2, design 2.3-2.6): the cell of
    // drone.json's block (design 2.4's provisional set until task 1.3) driven through Battery as the core drives it, a step's
    // coefficients and four sub-steps' sources and pairs; and a pack without the block, model 121's. The literals are
    // tools/flightbench/handcalc/cell_model.py's, from the file's block.
    public sealed class CellModelTests
    {
        const double H = FlightController.LoopDt, Dt = FlightCore.Dt;

        static string F(double x, string format = "0.0000") => x.ToString(format, CultureInfo.InvariantCulture);

        static DronePack Pack => RepositoryDrone.Spec().Packs[0];

        // The cell alone on a bench (cell_model.py's bare): the P50B's own cylinder, Ø21.45 × 70.05 mm (published, the pack's note),
        // no wash and no pack wrap.
        internal static CellSpec Bare()
        {
            CellSpec c = Pack.Cell.Clone();
            const double d = 0.02145, l = 0.07005;
            c.Surface = Math.PI * d * l + 2 * Math.PI * (d / 2) * (d / 2);
            c.Width = d;
            c.WashShare = 0;
            c.WrapResistance = 0;
            return c;
        }

        // One cell in still air at its own temperature, a constant current from rest: the terminal voltage each sub-step (V), with
        // its rest voltage, as the core steps it (Begin once a step, Source and Advance each sub-step, Cool at the step's end).
        internal struct Run
        {
            public double Rest, Lowest, LowestAt, Charge, Temperature;
            public double[] Volts; // a sub-step's terminal voltage, by sub-step
        }

        internal static Run Constant(CellSpec cell, double temperature, double amps, double seconds, double charge, double capacity)
        {
            var b = new Battery(cell, 1, 1);
            var air = new Air(new AirSpec { Temperature = temperature });
            b.SetAir(temperature, air.ConductivityRatio, air.KinematicRatio);
            double fast = 0, slow = 0, t = temperature;
            int steps = (int)Math.Round(seconds / Dt);
            var run = new Run { Volts = new double[steps * FlightController.LoopsPerStep], Lowest = double.MaxValue };
            b.Begin(charge, t);
            run.Rest = b.OpenCircuit;
            int n = 0;
            for (int k = 0; k < steps; k++)
            {
                b.Begin(charge, t);
                for (int j = 0; j < FlightController.LoopsPerStep; j++)
                {
                    b.Source(H, fast, slow, out double e, out double g);
                    double v = e - amps / g;
                    b.Advance(amps, ref fast, ref slow);
                    charge -= amps * H / (capacity * 3600);
                    run.Volts[n++] = v;
                    if (v < run.Lowest)
                    {
                        run.Lowest = v;
                        run.LowestAt = n * H;
                    }
                }
                t = b.Cool(t, 0, 0, Dt);
            }
            run.Charge = charge;
            run.Temperature = t;
            return run;
        }

        static double At(in Run r, double seconds) => r.Volts[(int)Math.Round(seconds / H) - 1];

        // cell_model.py, section 2: a 5 A step at 23 °C and half charge, a bare cell in still air.
        const double HandFirst = 7.30036e-3, Hand2s = 9.6520e-3, Hand10s = 13.2770e-3;
        // Section 3: 5 A from −40 °C, a bare full cell in still air at −40 °C, the lowest voltage in its first 100 mA·h.
        const double HandColdLowest = 2.9393;

        // spec "The rows the cell is built from", its first half, and the lag: the step's resistance (rest − V)/I is R0's at the
        // first sub-step, then grows over seconds as the pairs charge.
        [Test]
        public void AStepSagsAtOnceThenWithALag()
        {
            Run r = Constant(Bare(), 23, 5, 10, 0.5, Pack.CellCapacity);
            double first = (r.Rest - r.Volts[0]) / 5, two = (r.Rest - At(r, 2)) / 5, ten = (r.Rest - At(r, 10)) / 5;
            TestContext.Out.WriteLine($"5 A at 23 °C, half charge: {F(1e3 * first, "0.00000")} mΩ at the first sub-step (hand {F(1e3 * HandFirst, "0.00000")}), "
                + $"{F(1e3 * two)} at 2 s (hand {F(1e3 * Hand2s)}), {F(1e3 * ten)} at 10 s (hand {F(1e3 * Hand10s)}); the cell {F(r.Temperature - 23, "+0.0000;-0.0000")} K");
            Clauses.All(c =>
            {
                c.That(first, Is.EqualTo(HandFirst).Within(1e-3).Percent, "the first sub-step: R0 and the pairs' first sub-step, the hand's");
                c.That(two, Is.EqualTo(Hand2s).Within(0.2).Percent, "2 s: the fast pair most of the way, the hand's");
                c.That(ten, Is.EqualTo(Hand10s).Within(0.2).Percent, "10 s: the hand's");
                c.That(two - first, Is.GreaterThan(2e-3), "a lag: over 2 mΩ more by 2 s");
                c.That(ten - two, Is.GreaterThan(2e-3), "and more by 10 s");
            });
        }

        // spec "The rows the cell is built from": the 10 s resistance at 23 °C and half charge 12.8 mΩ within 10 %, the first sub-step's
        // 6.5-8.2 mΩ, and from −40 °C at 5 A the lowest voltage in the first 100 mA·h within 0.25 V of the sheet's 2.63 V. Design 2.4's
        // provisional set is too conductive at −40 °C by hand (2.94 V): task 1.3 identifies the law's cold end on this row.
        [Test]
        public void TheRowsTheCellIsBuiltFrom()
        {
            Run step = Constant(Bare(), 23, 5, 10, 0.5, Pack.CellCapacity);
            double first = (step.Rest - step.Volts[0]) / 5, ten = (step.Rest - At(step, 10)) / 5;
            Run cold = Constant(Bare(), -40, 5, 0.1 / 5 * 3600, 1, Pack.CellCapacity);
            TestContext.Out.WriteLine($"10 s {F(1e3 * ten)} mΩ (12.8 ± 10 %), first sub-step {F(1e3 * first)} mΩ (6.5-8.2); from −40 °C at 5 A: rest {F(cold.Rest)} V, "
                + $"lowest {F(cold.Lowest)} V at {F(cold.LowestAt, "0.000")} s (hand {F(HandColdLowest)}; the sheet 2.63 ± 0.25), {F(At(cold, 72))} V at 100 mA·h, "
                + $"the cell then {F(cold.Temperature, "0.00")} °C");
            Clauses.All(c =>
            {
                c.That(ten, Is.EqualTo(12.8e-3).Within(10).Percent, "the 10 s resistance, S1's DC");
                c.That(first, Is.InRange(6.5e-3, 8.2e-3), "the first sub-step's: above S1's AC, at S4's 0.2 s share");
                c.That(cold.Lowest, Is.EqualTo(HandColdLowest).Within(0.01), "the cold dip, the hand's");
                c.That(cold.Lowest, Is.EqualTo(2.63).Within(0.25), "the cold dip, the sheet's");
            });
        }

        // spec "Energy is conserved": over any current history the chemical energy drawn, Σ U·i·h, is the terminal energy Σ V·i·h, the
        // resistors' heat (Battery.Losses, backward Euler's own share in it) and the pairs' stored energy ½C·v², within 1e-9 of it; with
        // the charge, the temperature and so every coefficient moving, and the current both ways (a braking rotor charges).
        [Test]
        public void EnergyIsConserved()
        {
            CellSpec cell = Pack.Cell;
            var b = new Battery(cell, 1, 1);
            var random = new Random(7);
            double fast = 0, slow = 0, charge = 0.9, t = -5, chemical = 0, terminal = 0, heat = 0, drawn = 0;
            double amps = 0;
            for (int k = 0; k < 120000; k++)
            {
                if (k % 50 == 0) amps = 60 * random.NextDouble() - 10;
                b.Begin(charge, t);
                for (int j = 0; j < FlightController.LoopsPerStep; j++)
                {
                    b.Source(H, fast, slow, out double e, out double g);
                    double v = e - amps / g;
                    b.Advance(amps, ref fast, ref slow);
                    charge -= amps * H / (5 * 3600);
                    chemical += b.OpenCircuit * amps * H;
                    terminal += v * amps * H;
                    drawn += Math.Abs(b.OpenCircuit * amps * H);
                }
                heat += b.Losses;
                t = b.Cool(t, 12, 3, Dt);
            }
            double stored = 0.5 * cell.C1 * fast * fast + 0.5 * cell.C2 * slow * slow;
            double gap = chemical - (terminal + heat + stored);
            TestContext.Out.WriteLine($"120 s of a random current: chemical {F(chemical, "0.000")} J, terminal {F(terminal, "0.000")}, heat {F(heat, "0.000")}, "
                + $"stored {F(stored, "0.000")}; the gap {gap:E2} J of {F(drawn, "0.0")} J moved; the cell ends at {F(charge)} charge, {F(t, "0.00")} °C");
            Assert.That(Math.Abs(gap), Is.LessThan(1e-9 * drawn), "the energy closes to rounding");
        }

        // The charge: each pair's Kirchhoff law over any history, C·Δv + Σ h·v'/R = Σ h·i (backward Euler's exactly), and the packs'
        // charge in a flight's propulsion the bus's current it gave, Σ I·h = n_p·Q·Δs, both packs alike.
        [Test]
        public void ChargeIsConserved()
        {
            CellSpec cell = Pack.Cell;
            var b = new Battery(cell, 1, 1);
            var random = new Random(11);
            double fast = 0, slow = 0, charge = 0.8, t = 10, through = 0, fastLeak = 0, slowLeak = 0, amps = 0;
            for (int k = 0; k < 60000; k++)
            {
                if (k % 37 == 0) amps = 50 * random.NextDouble() - 5;
                b.Begin(charge, t);
                double r1 = b.FastResistance, r2 = b.SlowResistance;
                for (int j = 0; j < FlightController.LoopsPerStep; j++)
                {
                    b.Source(H, fast, slow, out _, out _);
                    b.Advance(amps, ref fast, ref slow);
                    charge -= amps * H / (5 * 3600);
                    through += amps * H;
                    fastLeak += fast / r1 * H;
                    slowLeak += slow / r2 * H;
                }
                t = b.Cool(t, 0, 0, Dt);
            }
            double fastGap = through - (cell.C1 * fast + fastLeak), slowGap = through - (cell.C2 * slow + slowLeak);

            DroneSpec spec = RepositoryDrone.Spec();
            var prop = new Propulsion(spec.BuildPropulsion());
            var s = new FlightState { Attitude = Quat.Identity, PackCharge0 = 1, PackCharge1 = 1 };
            prop.StartPacks(ref s, 15);
            var full = new Corners { RearRight = 1, FrontRight = 1, RearLeft = 1, FrontLeft = 1 };
            double bus0 = 0, bus1 = 0, worst = 0;
            for (int k = 0; k < 2000; k++)
            {
                prop.BeginStep(s);
                var loads = new RotorLoads();
                for (int j = 0; j < FlightController.LoopsPerStep; j++)
                {
                    prop.SubStep(ref s, full, true, H, ref loads);
                    bus0 += loads.Amps0 * H;
                    bus1 += loads.Amps1 * H;
                    worst = Math.Max(worst, Math.Abs(loads.Amps0 - loads.Amps1));
                }
                prop.StepPacks(ref s, Dt);
            }
            DronePack p = spec.Packs[0];
            double drawn0 = (1 - s.PackCharge0) * p.Parallel * p.CellCapacity * 3600, drawn1 = (1 - s.PackCharge1) * p.Parallel * p.CellCapacity * 3600;
            TestContext.Out.WriteLine($"a cell, 60 s: {F(through, "0.000")} C through it; the fast pair's Kirchhoff gap {fastGap:E2} C, the slow's {slowGap:E2}. "
                + $"Full duty 2 s: the packs gave {F(bus0, "0.000")} and {F(bus1, "0.000")} C, their charge fell by {F(drawn0, "0.000")} and {F(drawn1, "0.000")} C");
            Clauses.All(c =>
            {
                c.That(Math.Abs(fastGap), Is.LessThan(1e-9 * through), "the fast pair's charge");
                c.That(Math.Abs(slowGap), Is.LessThan(1e-9 * through), "the slow pair's charge");
                c.That(drawn0, Is.EqualTo(bus0).Within(1e-9).Percent, "the first pack's charge is the current it gave");
                c.That(drawn1, Is.EqualTo(bus1).Within(1e-9).Percent, "the second's");
                c.That(worst, Is.EqualTo(0), "two alike packs share the bus alike");
            });
        }

        // The temperature law a(T): exactly 1 at T_r, where the step's coefficients are the file's tables and U its U0 exactly; the
        // hand's a(T) at the design's temperatures (cell_model.py, section 1).
        [Test]
        public void TheTemperatureLawIsOneAtItsReference()
        {
            CellSpec cell = Pack.Cell;
            var b = new Battery(cell, 1, 1);
            double[] temps = { -40, -15, -5, 0, 10, 15, 20, 30, 45, 60 };
            double[] hand = { 32.4216, 3.3072, 2.0477, 1.7132, 1.2986, 1.1626, 1.0547, 0.8943, 0.7364, 0.6341 };
            string line = "a(T):";
            for (int i = 0; i < temps.Length; i++) line += $" {temps[i]} °C {F(b.Law(temps[i]))} (hand {F(hand[i])});";
            TestContext.Out.WriteLine(line);
            b.Begin(0.5, cell.ReferenceTemperature);
            int half = Array.IndexOf(cell.Soc, 0.5);
            Clauses.All(c =>
            {
                c.That(b.Law(cell.ReferenceTemperature), Is.EqualTo(1.0), "exactly 1 at T_r");
                c.That(b.SeriesResistance, Is.EqualTo(cell.R0[half]), "R0 the table's at T_r");
                c.That(b.FastResistance, Is.EqualTo(cell.R1[half]), "R1");
                c.That(b.SlowResistance, Is.EqualTo(cell.R2[half]), "R2");
                c.That(b.OpenCircuit, Is.EqualTo(cell.Ocv[half]), "U is U0: no entropic term at T_r");
                for (int i = 0; i < temps.Length; i++)
                    c.That(b.Law(temps[i]), Is.EqualTo(hand[i]).Within(1e-4), temps[i] + " °C, the hand's");
            });
        }

        // spec "Replay and allocations", its allocations (the replay is the task's owed tools/replay run): the powered golden's flight in
        // Frost on cold-soaked packs (the air's −15 °C) allocates nothing a step after the first, and its packs warm.
        [Test]
        public void AFrostFlightOnColdPacksAllocatesNothing()
        {
            FlightSetup setup = GoldenFlights.PoweredSetup(RepositoryDrone.Spec());
            setup.Air = AirScenario.Frost;
            var core = new FlightCore(setup);
            double start = core.State.PackTemperature0;
            long allocated = 0;
            for (int k = 0; k < 3000; k++)
            {
                long before = AllocProbe.Before();
                core.Advance(GoldenFlights.PoweredStick(k));
                if (k >= 1) allocated += AllocProbe.After(before);
            }
            TestContext.Out.WriteLine($"3 s in Frost: the packs from {F(start, "0.00")} °C to {F(core.State.PackTemperature0, "0.0000")} °C, {allocated} B after the first step");
            Clauses.All(c =>
            {
                c.That(start, Is.EqualTo(-15.0), "cold-soaked: the air's temperature");
                c.That(core.State.PackTemperature0, Is.GreaterThan(start), "the packs' losses warm them");
                c.That(allocated, Is.Zero, "0 B a step after the first" + AllocProbe.Report());
            });
        }

        // spec "No golden moves" for the packs (design 2.6): a pack without the cell block flies model 121's lines bit for bit. Each golden
        // over model 121's record (GoldenFlights.Model121Layout: drone.json's packs without their blocks, GoldenFlights.Model121Packs) is
        // the line's model-121 flight at 2a3cbea9, every record and event, and its packs' 48 bytes stay zero.
        [Test]
        public void APackWithoutTheBlockFliesModel121()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            Assert.That(spec.Packs[0].Cell, Is.Not.Null, "drone.json's packs carry their cells: the stripped flight is the test");
            const int at = GoldenFlights.Model121Layout;
            WindSetup calm = WindSetup.Of(WindLevel.Calm);
            int nonzero = 0;
            Action<byte[]> Zero() => r =>
            {
                for (int i = at; i < LogFormat.StepSize; i++)
                    if (r[i] != 0) nonzero++;
            };
            ulong powered = GoldenFlights.FlyPowered(spec, out _, layout: at, onRecord: Zero());
            ulong rain = GoldenFlights.FlyPowered(spec, out _, wind: calm, rain: RainLevel.SevereThunderstorm, layout: at, onRecord: Zero());
            ulong storm = GoldenFlights.FlyPowered(spec, out _, wind: calm, rain: RainLevel.SevereThunderstorm, storm: true, layout: at, onRecord: Zero());
            ulong contact = GoldenFlights.FlyContact(spec, out _, layout: at, onRecord: Zero());
            ulong range = GoldenFlights.FlyRange(spec, out _, layout: at, onRecord: Zero());
            ulong tether = GoldenFlights.FlyContact(spec, out _, tether: true, beforeDesign25: false, layout: at, onRecord: Zero());
            ulong tumble = GoldenFlights.FlyTumble(spec, out _, out _, layout: at);
            TestContext.Out.WriteLine($"over model 121's record without the cells: powered 0x{powered:X16}, rain 0x{rain:X16}, storm 0x{storm:X16}, contact 0x{contact:X16}, "
                + $"range 0x{range:X16}, tether 0x{tether:X16}, tumble 0x{tumble:X16}; {nonzero} nonzero bytes in the cells' block");
            Clauses.All(c =>
            {
                c.That(powered, Is.EqualTo(GoldenFlights.Model121PoweredHash), "powered");
                c.That(rain, Is.EqualTo(GoldenFlights.Model121RainPoweredHash), "rain");
                c.That(storm, Is.EqualTo(GoldenFlights.Model121StormPoweredHash), "storm");
                c.That(contact, Is.EqualTo(GoldenFlights.Model121ContactHash), "contact");
                c.That(range, Is.EqualTo(GoldenFlights.Model121RangeHash), "range");
                c.That(tether, Is.EqualTo(GoldenFlights.Model121TetherHash), "tether");
                c.That(tumble, Is.EqualTo(GoldenFlights.Model121TumbleHash), "tumble");
                c.That(nonzero, Is.EqualTo(0), "the cells' 48 bytes are zero without the block");
            });
        }
    }
}
