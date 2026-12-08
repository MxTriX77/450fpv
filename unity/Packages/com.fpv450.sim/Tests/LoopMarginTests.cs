using System;
using System.Numerics;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using NUnit.Framework;
using static Fpv450.Sim.Tests.LoopScenario;

namespace Fpv450.Sim.Tests
{
    // w26-pid-wobble 1.1: the rate loop's map (spec rate-loop-margins, requirements 1 and 2; design 2–7) from the flown code
    // (LoopScenario). The bands are the design's; the first run's map was compared with design 5 and every number outside its
    // band was corrected in the design with its cause (docs/reference-notes/loop-margins.md), never the code tuned to it.
    public class LoopMarginTests
    {
        static Drive Drone => LoopScenario.Drone(RepositoryDrone.Spec());
        static FcSettings Builder => FcSettings.Default;

        static Margins RollAt(Drive drive, double cargo, Regime regime, double pack, FcSettings settings, int axis = 0)
        {
            Trim t = TrimAt(drive, cargo, regime, pack, settings);
            Margins m = Measure(Loop(Snapshot(settings, t), PlantAt(t), axis));
            TestContext.Out.WriteLine($"{t.Describe()}\n  {AxisNames[axis]}: {m}");
            return m;
        }

        static bool Within(double x, double centre, double band) => Math.Abs(x - centre) <= band;

        // The spec's light hover, roll: every number in its band.
        static bool InTheLightHoversBand(in Margins m) =>
            Within(m.GainCrossoverHz, 6.5, 0.7) && Within(m.PhaseMarginDeg, 24, 5) && Within(m.PhaseCrossoverHz, 10.8, 0.8)
            && Within(m.GainMarginDb, 5.8, 1.2) && Within(m.Peak, 2.9, 0.5) && m.PeakHz >= 7 && m.PeakHz <= 9;

        [Test]
        public void TheLightHover()
        {
            Margins roll = RollAt(Drone, 1, Regime.Hover, 1, Builder);
            Margins pitch = RollAt(Drone, 1, Regime.Hover, 1, Builder, 1);
            Margins yaw = RollAt(Drone, 1, Regime.Hover, 1, Builder, 2);
            Assert.Multiple(() =>
            {
                Assert.That(roll.GainCrossoverHz, Is.InRange(6.5 - 0.7, 6.5 + 0.7), "roll's gain crossover, Hz");
                Assert.That(roll.PhaseMarginDeg, Is.InRange(24 - 5, 24 + 5), "roll's phase margin, °");
                Assert.That(roll.PhaseCrossoverHz, Is.InRange(10.8 - 0.8, 10.8 + 0.8), "roll's phase crossover, Hz");
                Assert.That(roll.GainMarginDb, Is.InRange(5.8 - 1.2, 5.8 + 1.2), "roll's gain margin, dB");
                Assert.That(roll.Peak, Is.InRange(2.9 - 0.5, 2.9 + 0.5), "the peak of 1/(1 + L)");
                Assert.That(roll.PeakHz, Is.InRange(7, 9), "the peak's frequency, Hz");
                Assert.That(pitch.GainMarginDb, Is.GreaterThanOrEqualTo(roll.GainMarginDb + 1), "pitch's gain margin, dB");
                Assert.That(yaw.GainMarginDb, Is.GreaterThanOrEqualTo(roll.GainMarginDb + 12), "yaw's gain margin, dB");
            });
        }

        [Test]
        public void TheEnvelopesEnds()
        {
            double full = RollAt(Drone, 0.8, Regime.Full, 1, Builder).GainMarginDb;
            double heavy = RollAt(Drone, 3, Regime.Hover, 1, Builder).GainMarginDb;
            double descent = RollAt(Drone, 0.8, Regime.Descent, 1, Builder).GainMarginDb;
            Assert.Multiple(() =>
            {
                Assert.That(full, Is.InRange(3.3 - 1.2, 3.3 + 1.2), "0.8 kg at full throttle, dB");
                Assert.That(heavy, Is.InRange(8.3 - 1.2, 8.3 + 1.2), "3 kg in a hover, dB");
                Assert.That(descent, Is.InRange(9.3 - 1.5, 9.3 + 1.5), "0.8 kg at 25 % throttle, dB");
                Assert.That(full < heavy && heavy < descent, Is.True, "least to most: full, the 3 kg hover, the descent");
                Assert.That(full, Is.GreaterThan(0), "no state under 0 dB");
            });
        }

        [Test]
        public void ThePlantAgreesWithTheFlownOne()
        {
            Trim t = TrimAt(Drone, 1, Regime.Hover, 1, Builder);
            Plant p = PlantAt(t);
            TestContext.Out.WriteLine(t.Describe());
            foreach (double hz in new[] { 5.0, 8.0, 11.0 })
            {
                FlownPoint flown = FlyPlant(t, p, Builder, hz), run = RunController(Builder, t, hz);
                TestContext.Out.WriteLine($"{F(hz, "0")} Hz: the flown plant {F(flown.SizeRatio, "0.0000")} × the map's, {F(flown.PhaseDeg, "0.00")}°"
                    + $" (map {F(flown.Map.Magnitude, "0.000")} °/s a unit of duty); the controller as run {F(run.SizeRatio, "0.0000")} × its sum,"
                    + $" {F(run.PhaseDeg, "0.00")}°");
                Assert.Multiple(() =>
                {
                    Assert.That(flown.SizeRatio, Is.InRange(0.95, 1.05), $"the flown plant's size at {hz} Hz over the map's");
                    Assert.That(Math.Abs(flown.PhaseDeg), Is.LessThanOrEqualTo(3), $"the flown plant's phase at {hz} Hz against the map's, °");
                    Assert.That(run.SizeRatio, Is.InRange(0.99, 1.01), $"the controller as run at {hz} Hz over its sum");
                    Assert.That(Math.Abs(run.PhaseDeg), Is.LessThanOrEqualTo(0.5), $"the controller as run at {hz} Hz against its sum, °");
                });
            }
        }

        [Test]
        public void TheRingDownAgreesWithTheMap()
        {
            Trim t = TrimAt(Drone, 1, Regime.Hover, 1, Builder);
            Controller c = Snapshot(Builder, t);
            Func<double, Complex> loop = Loop(c, PlantAt(t), 0);
            Margins m = Measure(loop);
            var (hz, perCycle) = RingOf(Pole(loop, m.PeakHz));
            // The band: how far the pole moves with the plant check's own tolerance, 5 % in size and 3° in phase.
            double bandHz = 0, bandCycle = 0;
            foreach (Complex k in new[]
            {
                new Complex(1.05, 0), new Complex(0.95, 0), Complex.FromPolarCoordinates(1, 3 * Math.PI / 180),
                Complex.FromPolarCoordinates(1, -3 * Math.PI / 180),
            })
            {
                var (kHz, kCycle) = RingOf(Pole(f => k * loop(f), m.PeakHz));
                bandHz = Math.Max(bandHz, Math.Abs(kHz - hz));
                bandCycle = Math.Max(bandCycle, Math.Abs(kCycle - perCycle));
            }
            // The design's first rule, a damping ratio of one over twice the peak of 1/(1 + L): the known-wrong reading.
            double zeta = 1 / (2 * m.Peak), rule = Math.Exp(-2 * Math.PI * zeta / Math.Sqrt(1 - zeta * zeta));
            TestContext.Out.WriteLine($"map: {m}");
            for (int order = 1; order <= 4; order++)
            {
                Complex p = Pole(loop, m.PeakHz, order);
                var (oHz, oCycle) = RingOf(p);
                TestContext.Out.WriteLine($"pole, Taylor order {order}: {F(p.Real, "0.00")} ± j{F(p.Imaginary, "0.00")} /s, "
                    + $"{F(oHz, "0.000")} Hz, {F(oCycle, "0.000")} a cycle, damping ratio {F(-p.Real / p.Magnitude, "0.000")}");
            }
            TestContext.Out.WriteLine($"band from the plant check: ± {F(bandHz, "0.000")} Hz, ± {F(bandCycle, "0.000")} a cycle");
            TestContext.Out.WriteLine($"one over twice the peak: damping ratio {F(zeta, "0.000")}, {F(rule, "0.000")} a cycle");
            foreach (double dMin in new[] { Builder.d_min_roll / Builder.d_roll, 1.0 })
            {
                Controller e = Snapshot(Builder, t);
                e.DMinOverride = dMin;
                var (eHz, eCycle) = RingOf(Pole(Loop(e, PlantAt(t), 0), m.PeakHz));
                TestContext.Out.WriteLine($"D at {(dMin < 1 ? "d_min" : "d_max")}: {F(eHz, "0.000")} Hz, {F(eCycle, "0.000")} a cycle");
            }
            Ring ring = RingDown(t, Builder);
            for (int k = 0; k < ring.Peaks.Length; k++)
                TestContext.Out.WriteLine($"extremum {k}: {F(ring.Peaks[k], "0.000")} °/s at {F(ring.Times[k] * 1000, "0.0")} ms"
                    + (k >= 2 ? $", {F(ring.Ratios[k - 2], "0.000")} of the one before on its side" : "")
                    + (k >= 3 ? $", swing {F(ring.Swings[k - 3], "0.000")} of the one a cycle before" : ""));
            TestContext.Out.WriteLine($"rings at {F(ring.Hz, "0.000")} Hz");
            Assert.That(ring.Swings.Length, Is.GreaterThanOrEqualTo(2), "at least two swings a cycle apart above 2 % of the first extremum");
            Assert.Multiple(() =>
            {
                Assert.That(ring.Hz, Is.InRange(hz - bandHz, hz + bandHz), "the ringing's frequency against the map's pole, Hz");
                foreach (double r in ring.Swings)
                    Assert.That(r, Is.InRange(perCycle - bandCycle, perCycle + bandCycle), "each swing over the one a cycle before");
                Assert.That(Math.Abs(rule - perCycle), Is.GreaterThan(bandCycle), "the peak's rule falls outside the band");
            });
        }

        [Test]
        public void WithoutTheFilterChainTheLoopIsWellDamped()
        {
            Margins builder = RollAt(Drone, 1, Regime.Hover, 1, Builder), none = RollAt(Drone, 1, Regime.Hover, 1, NoFilters());
            Assert.Multiple(() =>
            {
                Assert.That(none.PhaseMarginDeg, Is.GreaterThan(40), "roll's phase margin without the filters, °");
                Assert.That(InTheLightHoversBand(none), Is.False, "the known-wrong fails the light hover's band");
                Assert.That(InTheLightHoversBand(builder), Is.True, "the builder's chain holds it");
            });
        }

        [Test]
        public void CargoPackAndThrustEachMoveIt()
        {
            var cargo = new[] { 0.8, 1, 2, 3 };
            var hover = new double[cargo.Length];
            for (int k = 0; k < cargo.Length; k++) hover[k] = RollAt(Drone, cargo[k], Regime.Hover, 1, Builder).GainMarginDb;
            double used = RollAt(Drone, 1, Regime.Hover, 0.2, Builder).GainMarginDb;
            double full = RollAt(Drone, 0.8, Regime.Full, 1, Builder).GainMarginDb;
            Assert.Multiple(() =>
            {
                for (int k = 1; k < cargo.Length; k++)
                    Assert.That(hover[k], Is.GreaterThan(hover[k - 1]), $"the gain margin rises from {cargo[k - 1]} to {cargo[k]} kg");
                Assert.That(hover[3] - hover[0], Is.InRange(2.7 - 0.7, 2.7 + 0.7), "from 0.8 to 3 kg, dB");
                Assert.That(used - hover[1], Is.InRange(1.6 - 0.5, 1.6 + 0.5), "from a full pack to 20 %, 1 kg hover, dB");
                Assert.That(hover[0] - full, Is.InRange(2.3 - 0.8, 2.3 + 0.8), "from the hover to full throttle, 0.8 kg, dB (the fall)");
            });
        }

        [Test]
        public void AntiGravitysPushIsBetaflights()
        {
            Trim t = TrimAt(Drone, 1, Regime.Hover, 1, Builder);
            Push on = AntiGravity(Builder, t);
            FcSettings off = Builder;
            off.anti_gravity = false;
            Push none = AntiGravity(off, t);
            foreach ((string name, Push p) in new[] { ("on", on), ("off", none) })
                TestContext.Out.WriteLine($"anti-gravity {name}: P × {F(p.PeakP, "0.000")} at its peak, {F(p.LateP, "0.000")} from 0.4 s; I × {F(p.PeakI, "0.00")}"
                    + $" at its peak, {F(p.LateI, "0.000")} from 0.4 s; the I gain at rest {F(p.RestI, "0.0000")} of K_i; the filtered rate's peak {F(p.PeakAntiGravity, "0.000")}");
            Assert.Multiple(() =>
            {
                Assert.That(on.RestI, Is.InRange(0.99, 1.01), "the I gain at rest is K_i");
                Assert.That(on.PeakP, Is.InRange(1.3, 1.5), "the roll P boost's peak");
                Assert.That(on.PeakI, Is.InRange(8, 11), "the roll I gain's peak over its rest");
                Assert.That(on.LateP, Is.LessThanOrEqualTo(1.1), "the P boost within 10 % of rest from 0.4 s");
                Assert.That(on.LateI, Is.LessThanOrEqualTo(1.1), "the I gain within 10 % of rest from 0.4 s");
                Assert.That(none.PeakP, Is.EqualTo(1).Within(1e-12), "off: no P boost");
                Assert.That(none.PeakI, Is.InRange(0.99, 1.01), "off: the I gain stays");
            });
        }

        [Test]
        public void TheBuildersBusMakesMoreGain()
        {
            Drive eight = EightS(RepositoryDrone.Spec());
            Trim t6 = TrimAt(Drone, 1, Regime.Hover, 1, Builder), t8 = TrimAt(eight, 1, Regime.Hover, 1, Builder);
            Plant p6 = PlantAt(t6), p8 = PlantAt(t8);
            Controller c134 = Snapshot(Scaled(Builder, 1.34), t6), c8 = Snapshot(Builder, t8);
            double thrust = p8.Acceleration(0, 10).Magnitude / p6.Acceleration(0, 10).Magnitude;
            double l134 = (c134.At(0, 10) * p6.At(0, 10)).Magnitude, l8 = (c8.At(0, 10) * p8.At(0, 10)).Magnitude;
            TestContext.Out.WriteLine(t6.Describe() + "\n" + t8.Describe());
            TestContext.Out.WriteLine($"at 10 Hz: the fixture's thrust a unit of duty × {F(thrust, "0.0000")} the drone's; |L| of × 1.34 on 6S {F(l134, "0.0000")},"
                + $" of the builder's numbers on 8S {F(l8, "0.0000")} (× {F(l8 / l134, "0.0000")}); the mixer × {F(c134.Transition, "0.000")} against"
                + $" {F(c8.Transition, "0.000")}, TPA {F(c134.State.TpaFactor, "0.000")} against {F(c8.State.TpaFactor, "0.000")}");
            Assert.Multiple(() =>
            {
                Assert.That(thrust, Is.InRange(1.35 - 0.05, 1.35 + 0.05), "the 8S fixture's thrust a unit of duty over the drone's at 10 Hz");
                Assert.That(l8 / l134, Is.InRange(0.95, 1.05), "the builder's loop on 8S over the drone's × 1.34 at 10 Hz");
            });
        }
    }
}
