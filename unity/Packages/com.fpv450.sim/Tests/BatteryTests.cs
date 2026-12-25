using System;
using System.Globalization;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // airframe-effects: "The battery's margin and the inertia character" (PHY-11; p7b-airframe 1.5): the heavy corner's
    // margin lost to the sag, the OSD's low-voltage signal, and the pack running to its cut-off. drone.json's packs, two
    // 6S2P of Molicel P50B, on K§5.2's 6.5 kg heavy corner (PropulsionTests.Heavy). Every figure printed is derived.
    // Since w26-air-and-battery 1.2 the packs are their cells' circuit at 15 °C (design 2.3–2.6, the provisional set until task
    // 1.3): the three tests re-derived on it; then air-and-battery's punch, cold hover, controller and OSD (BatteryScenario).
    // w27-pilot-flight 1.12 restates the first two on the three-blade plant (model 121) by hand
    // (tools/flightbench/handcalc/w27_low_voltage_liftoff.py sections 1a–3, docs/reviews/w27-low-voltage-liftoff.md): D-048's
    // "about 13 %", "above 3.00 V at 20 %" and "no margin left at the cut-off" were its own plant's, which each test flies again
    // as its known-wrong (the skids' file: the two-blade prop, R 0.11 Ω, the packs without their cells).
    public sealed class BatteryTests
    {
        const double G = 9.80665;

        static string F(double x, string format = "0.000") => x.ToString(format, CultureInfo.InvariantCulture);

        static double Thrust(in RotorLoads l) => (l.Thrust.RearRight + l.Thrust.FrontRight + l.Thrust.RearLeft + l.Thrust.FrontLeft) / l.SubSteps;

        // Full throttle on a body held at rest from the pairs at rest, 2 s of full duty after 1.5 s at the idle: the thrust over
        // the heavy corner's weight and the loaded voltage a cell. The flown ESC takes its own start from the arm (0.75 s on a
        // full pack, w27-pilot-flight 1.6a; longer on a low bus, so a second of idle left an empty pack's rotors at 143 rpm and
        // its full draw 0.5 s late). With the full duty given at once the "2 s" held only 1.2 s of the full draw: the warning
        // then read 27 % for the hand's 33 and the empty pack's T/W 1.15 for its 1.09. The idle draws 0.2 A.
        static void FullThrottle(DroneSpec spec, double charge, double weight, out double tw, out double cellVolts)
        {
            var prop = new Propulsion(spec.BuildPropulsion());
            var s = new FlightState { Attitude = Quat.Identity, PackCharge0 = charge, PackCharge1 = charge };
            prop.StartPacks(ref s, Air.ReferenceTemperature);
            double idle = FcSettings.Default.dshot_idle_value / 10000;
            var loads = new RotorLoads();
            for (int k = 0; k < 3500; k++)
            {
                double d = k < 1500 ? idle : 1;
                var duty = new Corners { RearRight = d, FrontRight = d, RearLeft = d, FrontLeft = d };
                prop.BeginStep(s);
                loads = new RotorLoads();
                for (int j = 0; j < FlightController.LoopsPerStep; j++) prop.SubStep(ref s, duty, true, FlightController.LoopDt, ref loads);
                prop.StepPacks(ref s, FlightCore.Dt);
            }
            tw = Thrust(loads) / weight;
            cellVolts = loads.Volts / spec.Packs[0].Series;
        }

        // The loaded cell a second into full throttle in free air (the field's mean), and the OSD's raw signal then: the corner
        // 500 m up from rest, on an ESC that starts at once (PropulsionTests.Core); `propulsion` null flies the skids' file.
        static double PunchInFlight(double charge, PropulsionSpec propulsion, int series, out bool low)
        {
            FlightCore core = PropulsionTests.Core(PropulsionTests.Heavy, charge, propulsion: propulsion);
            PropulsionTests.Arm(core);
            for (int k = 0; k < 1000; k++) core.Advance(new StickSample { Throttle = 1, Arm = true });
            core.GetSignals(out FeedSignals signals);
            low = signals.PackLow;
            return signals.PackVolts / series;
        }

        [Test]
        public void TheHeavyCornerAtLowCharge()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double weight = PropulsionTests.Heavy.Properties.Mass * G;
            FullThrottle(spec, 1.0, weight, out double twFull, out double vFull);
            FullThrottle(spec, 0.2, weight, out double twLow, out double vLow);

            // Known-wrong: a stiff pack, its voltage not falling with the charge (the tables flat at the full cell's 4.2 V: the
            // pack's and, since w26-air-and-battery 1.2, its cells').
            DroneSpec stiff = DroneSpec.Parse(RepositoryDrone.Text());
            for (int k = 0; k < stiff.Packs.Length; k++)
            {
                for (int j = 0; j < stiff.Packs[k].Ocv.Length; j++) stiff.Packs[k].Ocv[j] = 4.2;
                for (int j = 0; j < stiff.Packs[k].Cell.Ocv.Length; j++) stiff.Packs[k].Cell.Ocv[j] = 4.2;
            }
            FullThrottle(stiff, 0.2, weight, out double twStiff, out _);

            // The OSD's signal in flight: the 6.5 kg corner at 20 % and at 40 % charge, full throttle for 1 s from rest in free
            // air, on the file's packs (since w26-air-and-battery 1.2; the skids' file has no cells), at the reference air's 15 °C.
            // By hand with every rotor at full duty (section 3): 2.956 V a cell at 20 %, the signal set, and 3.075 V at 40 %, not
            // set. The flight reads 23 mV over both: its controller keeps the drone level with its rotors unequal (10,956 and
            // 11,310 rpm at 20 %), which draws 210 A where four rotors at full draw 218.
            int series = spec.Packs[0].Series;
            double vFlight = PunchInFlight(0.2, spec.BuildPropulsion(), series, out bool low);
            double vFlight40 = PunchInFlight(0.4, spec.BuildPropulsion(), series, out bool low40);
            // Known-wrong: D-048's own plant, the skids' two-blade prop on the packs without their cells: by hand 3.085 V at 20 %.
            double vOld = PunchInFlight(0.2, null, series, out bool lowOld);

            TestContext.Out.WriteLine($"6.5 kg corner, full throttle: full pack {F(vFull)} V a cell loaded, T/W {F(twFull)} (margin {F(twFull - 1)}); "
                + $"20 % charge {F(vLow)} V, T/W {F(twLow)} (margin {F(twLow - 1)}), {F(100 * (1 - (twLow - 1) / (twFull - 1)), "0.0")} % of the margin lost; "
                + $"known-wrong stiff pack at 20 %: T/W {F(twStiff)}. In flight after 1 s: {F(vFlight)} V a cell at 20 %, low-voltage signal {low}; "
                + $"{F(vFlight40)} V at 40 %, signal {low40}; the known-wrong two-blade plant at 20 % {F(vOld)} V, signal {lowOld} "
                + $"(threshold {F(FeedSignals.LowCellVolts, "0.00")} V a cell)");
            Assert.That(twLow, Is.LessThan(twFull), "the sag takes the margin");
            Assert.That(twStiff, Is.GreaterThan(twLow), "the known-wrong stiff pack keeps it");
            Assert.That(twFull, Is.EqualTo(2.45).Within(0.03), "the full pack's margin: the hand's T/W 2.45");
            Assert.That(twLow, Is.EqualTo(1.90).Within(0.03), "and at 20 %: the hand's 1.90, 37.7 % of the margin lost (D-048's 19.6 % was model 12's plant)");
            Assert.That(low, Is.EqualTo(vFlight < FeedSignals.LowCellVolts), "the signal is the loaded voltage against its threshold");
            Assert.That(vFlight, Is.EqualTo(2.956).Within(0.04), "at 20 % a second into full throttle: the hand's 2.956 V a cell");
            Assert.That(low, Is.True, "so at 20 % the signal is set");
            Assert.That(vFlight40, Is.EqualTo(3.075).Within(0.04), "at 40 %: the hand's 3.075 V");
            Assert.That(low40, Is.False, "and the signal is not set");
            Assert.That(lowOld, Is.False, "the known-wrong two-blade plant holds over 3.00 V at 20 %: D-048's \"not at 20 %\" was its plant's");
        }

        // Full throttle on the heavy corner from 50 % to empty, in 1 % steps: where the low-voltage signal first sets, and
        // the margin at the cut-off. By hand (w27_low_voltage_liftoff.py section 2; cell_model.py section 5: held 2 s from the
        // pairs at rest at 15 °C, on the three-blade plant since model 121): the 3.00 V warning sets at 33 % and below; the
        // loaded cell passes the P50B's 2.5 V at 4.0 %, the corner's T/W 1.48 there; and at the cut-off, the empty pack, T/W
        // 1.09: the corner still holds its weight. D-048's numbers (the warning at about 13 %, T/W 0.94 empty) were the
        // two-blade plant's, flown here as the known-wrong: 11 % and 0.95 by hand.
        [Test]
        public void TheLowVoltageSignalAndTheCutOffUnderFullThrottle()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double weight = PropulsionTests.Heavy.Properties.Mass * G;
            Sweep(spec, weight, out string line, out double setBelow, out double passes, out double twThere, out double twEmpty);
            TestContext.Out.WriteLine(line + $"; the cell passes 2.5 V at {F(passes, "0.0")} % (T/W {F(twThere, "0.00")})");
            Sweep(SkidsDrone.Spec(), weight, out string old, out double setOld, out _, out _, out double twOld);
            TestContext.Out.WriteLine("the known-wrong two-blade plant: " + old);
            Assert.That(setBelow, Is.InRange(32, 34), "the warning under full throttle: the hand's 33 %, within 1 %");
            Assert.That(passes, Is.EqualTo(4.0).Within(0.5), "the loaded cell passes its 2.5 V cut-off voltage at the hand's 4.0 %");
            Assert.That(twThere, Is.EqualTo(1.48).Within(0.03), "the corner's T/W there: the hand's 1.48");
            Assert.That(twEmpty, Is.EqualTo(1.09).Within(0.04), "at the cut-off, the empty pack, the corner still holds its weight: the hand's T/W 1.09");
            Assert.That(setOld, Is.InRange(10, 14), "the known-wrong two-blade plant warns at D-048's knee, about 13 % (the hand's 11)");
            Assert.That(twOld, Is.LessThan(1), "and cannot hold the corner's weight at the cut-off, as D-048 has it (the hand's 0.95)");
        }

        // The corner's full throttle from 50 % to empty: the line of loaded volts and T/W, where the signal first sets, the
        // charge at which the loaded cell passes the 2.5 V cut-off voltage (linear between the whole charges either side) with the
        // T/W there, and the empty pack's T/W.
        static void Sweep(DroneSpec spec, double weight, out string line, out double setBelow, out double passes, out double twThere, out double twEmpty)
        {
            line = "6.5 kg corner, full throttle, loaded V a cell (T/W):";
            double lastV = double.MaxValue, lastTw = double.MaxValue;
            setBelow = passes = twThere = twEmpty = double.NaN;
            for (int pct = 50; pct >= 0; pct -= 1)
            {
                FullThrottle(spec, pct / 100.0, weight, out double tw, out double v);
                if (pct % 5 == 0) line += $" {pct} % {F(v)} ({F(tw, "0.00")})";
                Assert.That(v, Is.LessThan(lastV), "the loaded voltage falls with the charge");
                Assert.That(tw, Is.LessThan(lastTw), "and the thrust with it");
                if (double.IsNaN(setBelow) && v < FeedSignals.LowCellVolts) setBelow = pct;
                if (double.IsNaN(passes) && v < 2.5)
                {
                    double x = (2.5 - v) / (lastV - v);
                    passes = pct + x;
                    twThere = tw + x * (lastTw - tw);
                }
                lastV = v;
                lastTw = tw;
                twEmpty = tw;
            }
            line += $"; the low-voltage signal sets at {setBelow} % and below";
        }

        // A hover from a full pack to the cut-off, held (the propulsion at rest, its duty holding the thrust at the weight as
        // BatteryScenario's bench does), the packs from 15 °C and warming: the charge at which the loaded cell first reads under
        // the warning's 17.99 V on 6S, the charge at which the hover first asks for more than full duty (NaN if never), and the
        // mixer throttle as the pack empties.
        static void HoverToTheCutOff(DroneSpec spec, double cargo, out double warning, out double sinks, out double mixerEmpty)
        {
            double weight = spec.BuildMass(new Loadout { Payload = cargo, Legs = true }).Properties.Mass * G;
            double idle = FcSettings.Default.dshot_idle_value / 10000, d = 0.4;
            var prop = new Propulsion(spec.BuildPropulsion());
            var s = new FlightState { Attitude = Quat.Identity, PackCharge0 = 1, PackCharge1 = 1 };
            prop.StartPacks(ref s, Air.ReferenceTemperature);
            warning = sinks = mixerEmpty = double.NaN;
            for (int k = 0; k < 3000000 && s.PackCharge0 > 0 && double.IsNaN(sinks); k++)
            {
                var duty = new Corners { RearRight = d, FrontRight = d, RearLeft = d, FrontLeft = d };
                prop.BeginStep(s);
                var loads = new RotorLoads();
                for (int j = 0; j < FlightController.LoopsPerStep; j++) prop.SubStep(ref s, duty, true, FlightController.LoopDt, ref loads);
                prop.StepPacks(ref s, FlightCore.Dt);
                if (k < 2000) continue; // the ESC's start and the rotors' spin-up
                d += BatteryScenario.HoldGain * (weight - Thrust(loads)) / weight;
                if (double.IsNaN(warning) && loads.Volts < FeedSignals.LowCellVolts * spec.Packs[0].Series - 0.01) warning = 100 * s.PackCharge0;
                if (d > 1) sinks = 100 * s.PackCharge0;
                mixerEmpty = 100 * (d - idle) / (1 - idle);
            }
        }

        // The heaviest bottle at the cut-off (w27-pilot-flight 1.12; w27_low_voltage_liftoff.py section 4, Mild): with 3 kg the
        // hover's own warning comes at 9.5 % of charge and the hover asks for more than full duty from 0.4 %, so the drone sinks
        // before its pack is empty; with 2 kg the warning comes at 8.3 % and the hover holds to the empty pack at 91.1 % of mixer.
        [Test]
        public void TheHeaviestBottleSinksBeforeTheCutOff()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            HoverToTheCutOff(spec, 3, out double warning3, out double sinks3, out _);
            HoverToTheCutOff(spec, 2, out double warning2, out double sinks2, out double mixer2);
            TestContext.Out.WriteLine($"a held hover from a full pack: with 3 kg the warning at {F(warning3, "0.0")} % of charge, more than full duty asked from {F(sinks3, "0.00")} %; "
                + $"with 2 kg the warning at {F(warning2, "0.0")} %, more than full duty from {F(sinks2, "0.00")} %, the mixer {F(mixer2, "0.0")} % as the pack empties");
            Clauses.All(c =>
            {
                c.That(warning3, Is.EqualTo(9.5).Within(0.5), "3 kg: the hover's own warning at the hand's 9.5 %");
                c.That(sinks3, Is.EqualTo(0.4).Within(0.3), "3 kg: the hover asks for more than full duty from the hand's 0.4 %: it sinks before the cut-off");
                c.That(warning2, Is.EqualTo(8.3).Within(0.5), "2 kg: the warning at the hand's 8.3 %");
                c.That(sinks2, Is.NaN, "2 kg: the hover holds to the empty pack");
                c.That(mixer2, Is.EqualTo(91.1).Within(2), "2 kg: at the hand's 91.1 % of mixer");
            });
        }

        // A long flight: the packs from 10 % charge at a steady 60 % duty, a body held at rest, until the loaded voltage
        // passes the P50B's 2.5 V cut-off (published), so a session's battery end can fire. Before model 12 the table stopped
        // at 3.0 V and the model held it below charge 0, so the pack never emptied.
        [Test]
        public void ThePackReachesItsCutOffInALongFlight()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            var prop = new Propulsion(spec.BuildPropulsion());
            int series = spec.Packs[0].Series;
            var s = new FlightState { Attitude = Quat.Identity, PackCharge0 = 0.1, PackCharge1 = 0.1 };
            prop.StartPacks(ref s, Air.ReferenceTemperature);
            var duty = new Corners { RearRight = 0.6, FrontRight = 0.6, RearLeft = 0.6, FrontLeft = 0.6 };
            double tLow = double.NaN, cLow = double.NaN, tCut = double.NaN, cCut = double.NaN, amps = 0;
            for (int k = 0; k < 600000 && double.IsNaN(tCut); k++)
            {
                prop.BeginStep(s);
                var loads = new RotorLoads();
                for (int j = 0; j < FlightController.LoopsPerStep; j++) prop.SubStep(ref s, duty, true, FlightController.LoopDt, ref loads);
                prop.StepPacks(ref s, FlightCore.Dt);
                double cell = loads.Volts / series;
                amps = loads.Amps0 + loads.Amps1;
                if (double.IsNaN(tLow) && cell < FeedSignals.LowCellVolts) { tLow = k / 1000.0; cLow = s.PackCharge0; }
                if (cell < 2.5) { tCut = k / 1000.0; cCut = s.PackCharge0; }
            }
            TestContext.Out.WriteLine($"From 10 % at 60 % duty: the low-voltage signal at {F(tLow, "0.0")} s (charge {F(cLow, "0.0000")}), "
                + $"the 2.5 V cut-off at {F(tCut, "0.0")} s (charge {F(cCut, "0.0000")}), {F(amps, "0.0")} A from the packs then, "
                + $"the packs at {F(s.PackTemperature0, "0.0")} °C");
            Assert.That(tCut, Is.Not.NaN, "the loaded pack reaches its cut-off");
            Assert.That(tLow, Is.LessThan(tCut), "the warning comes first");
            Assert.That(cCut, Is.GreaterThan(-0.02).And.LessThan(0.05), "at the knee, near empty");
        }

        // ---- air-and-battery (w26-air-and-battery 1.2): the pack's lag, its temperature, and who reads it ----

        static string Punch(in BatteryScenario.Punch r) =>
            $"before {F(r.Before, "0.00")} V; full command 0.2 s in {F(r.At02, "0.00")} V (T/W {F(r.Tw02, "0.00")}), 3 s in {F(r.At3, "0.00")} V (T/W {F(r.Tw3, "0.00")}), "
            + $"the drop {F(r.Drop)} V; under the twin's hover 0.5 s after {F(r.Under05)} V, 5 s {F(r.Under5)} V, 30 s {F(r.Under30)} V; the packs end at {F(r.Temperature, "0.0")} °C";

        // spec "The lag and the recovery" (design 2.7): the 3 kg drone's punch 60 s into a hover on full packs at 15 °C, held (the load
        // the hover's and full command's; BatteryScenario.Bench). By hand (cell_model.py, section 4, Mild): the drop 0.70 V, under the
        // twin 0.97 V at 0.5 s, 0.48 V at 5 s, 0.05 V at 30 s (the three-blade plant since model 121).
        [Test]
        public void APunchOutSagsWithALagAndRecovers()
        {
            BatteryScenario.Punch r = BatteryScenario.Bench(RepositoryDrone.Spec());
            TestContext.Out.WriteLine("the cells' pack: " + Punch(r));
            Clauses.All(c =>
            {
                c.That(r.Drop, Is.GreaterThanOrEqualTo(0.3), "the bus falls on through the punch as the pairs charge");
                c.That(r.Under05, Is.GreaterThanOrEqualTo(0.3), "released, it sits under the hover's own level");
                c.That(Math.Abs(r.Under30), Is.LessThanOrEqualTo(0.1), "and comes back to it in 30 s");
                c.That(r.Under5, Is.LessThan(r.Under05), "coming back over seconds");
                c.That(r.Passes, Is.True, "the scenario");
            });
        }

        // spec "A pure resistor fails it": one resistor of the pack's own 10 s resistance and no pairs (BatteryScenario.PureResistor).
        [Test]
        public void APureResistorFailsTheRecovery()
        {
            BatteryScenario.Punch r = BatteryScenario.Bench(BatteryScenario.PureResistor());
            TestContext.Out.WriteLine("the known-wrong pure resistor: " + Punch(r));
            Clauses.All(c =>
            {
                c.That(r.Drop, Is.LessThan(0.3), "its bus is level through the punch: no lag");
                c.That(r.Under05, Is.LessThan(0.3), "and at its hover level at once: nothing to recover");
                c.That(r.Passes, Is.False, "it fails \"The lag and the recovery\"");
            });
        }

        static string Hover(string name, in BatteryScenario.Hover h)
        {
            int n = h.Mixer.Length;
            return $"{name}: mixer at liftoff {F(100 * h.Liftoff, "0.0")} %, at 2 min {F(100 * h.Mixer[119], "0.0")} %, at 5 min {F(100 * h.Mixer[n - 1], "0.0")} %; "
                + $"bus {F(h.Bus[4], "0.00")} V at liftoff, {F(h.Bus[n - 1], "0.00")} V at 5 min; the packs {F(h.Start, "0.0")} °C at the start, "
                + $"{F(h.Temperature[119], "0.0")} at 2 min, {F(h.End, "0.0")} at 5 min";
        }

        static string Cold(string name, in BatteryScenario.Cold k) =>
            $"{name} over the kept-warm: {F(100 * k.Over, "0.00")} points at liftoff, warmed {F(k.Warming, "0.0")} K, its excess at its largest "
            + $"{F(100 * k.Largest, "0.00")} points ({k.LargestAt} s), {F(100 * k.AtEnd, "0.00")} over the last 10 s: back {F(100 * k.Back, "0.00")} points";

        // spec "A cold pack sags hard and warms in flight": the 3 kg drone lifts off in Frost on cold-soaked packs (the air's −15 °C)
        // and on kept-warm ones (20 °C) and hovers 5 minutes. By hand (cell_model.py, section 4's cold hover; a static hover): over the
        // warm 4.00 points at liftoff, 29.1 K warmer, the excess 7.17 points at its largest (33 s) and 1.85 at 5 min, 5.32 back.
        [Test]
        public void AColdPackSagsHardAndWarms()
        {
            BatteryScenario.Hover warm = BatteryScenario.FrostKeptWarm, cold = BatteryScenario.FrostColdSoaked;
            BatteryScenario.Cold k = BatteryScenario.Compare(cold, warm);
            TestContext.Out.WriteLine(Hover("kept warm", warm));
            TestContext.Out.WriteLine(Hover("cold-soaked", cold));
            TestContext.Out.WriteLine(Cold("cold-soaked", k));
            Clauses.All(c =>
            {
                c.That(k.Over, Is.GreaterThanOrEqualTo(0.03), "a cold pack takes at least 3 points more throttle at liftoff");
                c.That(k.Warming, Is.GreaterThanOrEqualTo(15), "its losses warm it at least 15 K in 5 minutes");
                c.That(k.Back, Is.GreaterThanOrEqualTo(0.02), "and its throttle comes back at least 2 points");
                c.That(k.Passes, Is.True, "the scenario");
            });
        }

        // spec "An isothermal pack fails it": the same cold flight on packs of an infinite heat capacity (BatteryScenario.Isothermal).
        // By hand: its excess grows to 27.99 points at 5 min, never back.
        [Test]
        public void AnIsothermalPackFailsIt()
        {
            BatteryScenario.Hover warm = BatteryScenario.FrostKeptWarm, iso = BatteryScenario.FrostIsothermal;
            BatteryScenario.Cold k = BatteryScenario.Compare(iso, warm);
            TestContext.Out.WriteLine(Hover("isothermal, cold-soaked", iso));
            TestContext.Out.WriteLine(Cold("the isothermal", k));
            Clauses.All(c =>
            {
                c.That(iso.End, Is.EqualTo(iso.Start), "its temperature is held");
                c.That(k.Back, Is.LessThan(0.02), "its throttle does not come back");
                c.That(k.Passes, Is.False, "it fails \"A cold pack sags hard and warms in flight\"");
            });
        }

        // The kept-warm pack (design 1.6's Packs row, D-TBD-c's 20 °C): in Frost its losses hold it near its start against the cold air
        // and the wash, so its bus stays above the cold-soaked pack's throughout. By hand: within 4.1 K of 20 °C over the 5 minutes.
        [Test]
        public void AKeptWarmPackHolds()
        {
            BatteryScenario.Hover warm = BatteryScenario.FrostKeptWarm, cold = BatteryScenario.FrostColdSoaked;
            double worst = 0, closest = double.MaxValue;
            for (int t = 0; t < warm.Temperature.Length; t++)
            {
                worst = Math.Max(worst, Math.Abs(warm.Temperature[t] - BatteryScenario.KeptWarm));
                closest = Math.Min(closest, warm.Bus[t] - cold.Bus[t]);
            }
            TestContext.Out.WriteLine(Hover("kept warm", warm) + $"; at most {F(worst, "0.0")} K from {F(BatteryScenario.KeptWarm, "0")} °C, "
                + $"its bus at least {F(closest, "0.00")} V over the cold-soaked pack's");
            Clauses.All(c =>
            {
                c.That(warm.Start, Is.EqualTo(BatteryScenario.KeptWarm), "it starts at the setup's temperature, not the air's");
                c.That(worst, Is.LessThan(5), "it holds within 5 K of its start for 5 minutes in Frost");
                c.That(closest, Is.GreaterThan(0), "its bus is over the cold-soaked pack's every second");
            });
        }

        // spec "Sag compensation follows the lagged sag": the punch flown (BatteryScenario.FlyPunch, Mild, full packs at 15 °C, 60 s in)
        // with vbat_sag_compensation 100: the controller's sag filter (Betaflight's PT1 at 5 Hz, its battery task at 200 Hz) within
        // 0.1 V of the bus 1 s, 2 s and 3 s into the punch; and the share off the motors' top Betaflight's law of that voltage
        // (mixer_init.c 245–256: (420 − 300)/420 × the goodness of the whole cell cV, 1 at 4.20 V and 0 at the 3.00 V warning).
        [Test]
        public void SagCompensationFollowsTheLaggedSag()
        {
            FcSettings settings = FcSettings.Default;
            settings.vbat_sag_compensation = 100;
            BatteryScenario.Flown f = BatteryScenario.FlyPunch(BatteryScenario.Setup(RepositoryDrone.Spec(), null, settings: settings), (int)BatteryScenario.PunchAt, 5);
            int[] at = { 1000, 2000, 3000 };
            string line = $"sag compensation 100, {f.Cells} cells: the bus at the punch {F(f.Bus[0], "0.00")} V";
            double worstLaw = 0;
            for (int k = 0; k < f.Sag.Length; k++)
            {
                int cellCv = (int)(f.Sag[k] * 100) / f.Cells;
                double goodness = 1 - Math.Min(Math.Max((420 - cellCv) / 120.0, 0), 1);
                worstLaw = Math.Max(worstLaw, Math.Abs(f.Share[k] - 120.0 / 420 * goodness));
            }
            foreach (int k in at)
                line += $"; {k / 1000} s in: bus {F(f.Bus[k - 1], "0.00")} V, the filter {F(f.Sag[k - 1], "0.00")} V, the share off the top {F(f.Share[k - 1])}";
            TestContext.Out.WriteLine(line + $"; the law's largest difference {worstLaw:E1}");
            Clauses.All(c =>
            {
                c.That(f.Cells, Is.EqualTo(6), "the controller counts the 6S pack");
                foreach (int k in at)
                    c.That(Math.Abs(f.Sag[k - 1] - f.Bus[k - 1]), Is.LessThan(0.1), $"the filter follows the bus {k / 1000} s into the punch");
                c.That(f.Sag[2999], Is.LessThan(f.Sag[999]), "and follows it down as the pairs charge");
                c.That(worstLaw, Is.LessThan(1e-12), "the share off the motors' top is Betaflight's law of the filtered voltage");
            });
        }

        // spec "The OSD's voltage": the punch flown on cold-soaked packs in Frost at half charge (10 s in, design 2.7's cold column),
        // where the bus crosses the 3.0 V a cell warning: each field's published voltage is its steps' mean bus within 0.05 V, and its
        // low-voltage flag is set exactly when that mean is under 3.0 V a cell.
        [Test]
        public void TheOsdsVoltsAreTheBus()
        {
            BatteryScenario.Flown f = BatteryScenario.FlyPunch(BatteryScenario.Setup(RepositoryDrone.Spec(), AirScenario.Frost, charge: 0.5), 10, 5);
            double worst = 0, lowest = double.MaxValue, highest = 0;
            int low = 0, wrongFlag = 0;
            for (int k = 0; k < f.FieldMean.Length; k++)
            {
                worst = Math.Max(worst, Math.Abs(f.Published[k] - f.FieldMean[k]));
                lowest = Math.Min(lowest, f.FieldMean[k]);
                highest = Math.Max(highest, f.FieldMean[k]);
                if (f.Low[k]) low++;
                if (f.Low[k] != (f.FieldMean[k] < 6 * FeedSignals.LowCellVolts)) wrongFlag++;
            }
            TestContext.Out.WriteLine($"cold-soaked at half charge, {f.FieldMean.Length} fields: the field means {F(lowest, "0.00")}–{F(highest, "0.00")} V, "
                + $"published within {worst:E1} V of them; {low} fields flagged low, {wrongFlag} flags against their mean");
            Clauses.All(c =>
            {
                c.That(worst, Is.LessThan(0.05), "the published voltage is the field's mean bus");
                c.That(wrongFlag, Is.EqualTo(0), "the flag is the mean against 3.0 V a cell");
                c.That(low, Is.GreaterThan(0).And.LessThan(f.FieldMean.Length), "the flight crosses the warning: the flag both set and clear");
            });
        }
    }
}
