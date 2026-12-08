using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using static Fpv450.Sim.Tests.WobbleScenario;

namespace Fpv450.FlightBench
{
    // The PID wobble's, the propwash's and the damaged prop's scenarios (w26-pid-wobble 1.4, design 8, 11, 12; WobbleScenario):
    // `--wobble [seeds]` prints each flight's table on its seeds, the amplitudes against the design's, and the map at the punch's
    // state on the board's gyro and on the ideal one. seeds (200 by default) is the punches' and the arrests' count; the 60 s
    // hovers and the descents fly a fifth of it (40), the damaged prop DamageSeeds pairs. It prints; the bands and their
    // known-wrongs are WobbleTests'.
    internal static class WobbleCase
    {
        public const int DamageSeeds = 4;

        static readonly DroneSpec Spec = PoweredFlightCase.Drone();

        public static bool Run(int seeds)
        {
            var clock = Stopwatch.StartNew();
            Console.WriteLine($"flights on {seeds} seeds (1–{seeds}) a punch and arrest cell, {Math.Max(1, seeds / 5)} a hover and descent cell; " + Power.Describe());

            PrintMap();
            Console.WriteLine($"  [{clock.Elapsed.TotalSeconds:F0} s]");

            // The punches: the light, fresh, hard punch on the builder's loop and on its numbers; the known-wrongs.
            Console.WriteLine();
            Console.WriteLine($"== The punch: hover {HoverSeconds:F0} s, then the throttle stick to full for {PunchSeconds:F1} s, sticks centred; a full pack; measured over the hold ==");
            Measure[] loop = Cell("0.8 kg, the builder's loop (× 1.34)", seeds, s => Punch(Setup(Spec, 0.8, s, BuildersLoop)), "the design: 0.1–0.5° (§8); the spec: at least 0.10° on half the seeds, above 3.5° on none, roll at least 1.2 × pitch on the median seed (the design's hand 1.5)");
            Measure[] numbers = Cell("0.8 kg, the builder's numbers", seeds, s => Punch(Setup(Spec, 0.8, s, BuildersNumbers)), "the design: 0.10° (§8); the spec: the median at most 0.8 of the builder's loop's (the design's hand 0.7)");
            Measure[] bare = Cell("0.8 kg, the builder's loop, no filter chain (known-wrong)", seeds, s => Punch(Setup(Spec, 0.8, s, NoFilters(BusRatio))), "must not peak at 8.5–11 Hz above twice its 4–6 Hz level");
            Measure[] heavy = Cell("3 kg, the builder's loop (known-wrong)", seeds, s => Punch(Setup(Spec, 3, s, BuildersLoop)), "fewer than half the seeds at 0.10°");
            Cell("0.8 kg, the builder's loop with pitch flying roll's loop (known-wrong)", seeds, s => Punch(Setup(Spec, 0.8, s, PitchFliesRollsLoop(Spec, 0.8))), "roll over pitch under 1.2 on the median seed");
            Console.WriteLine($"  the builder's numbers' median over the builder's loop's: {F(Median(numbers.Select(m => m.Roll)) / Median(loop.Select(m => m.Roll)), "0.000")} (spec at most 0.8; the design's hand 0.7)");
            Console.WriteLine($"  [{clock.Elapsed.TotalSeconds:F0} s]");

            // The arrest of a 9 m/s descent, on the board's gyro and on the ideal one, the same seeds.
            Console.WriteLine();
            Console.WriteLine($"== The arrest: hover, the chop for {ArrestDrop:F1} s, a full punch until the descent stops (ShakeScenario.Fly); 0.8 kg, a full pack; measured {ArrestSeconds:F1} s from the punch ==");
            Measure[] sensor = Cell("the board's gyro", seeds, s => Arrest(Setup(Spec, 0.8, s, BuildersNumbers)), "the design: peaks at 8–11 Hz; 6–12 Hz 1.17 ± 0.08 of the ideal gyro's");
            Measure[] ideal = Cell("the ideal gyro (known-wrong)", seeds, s => Arrest(Setup(Spec, 0.8, s, BuildersNumbers, gyro: Ideal)), "");
            ArrestRatio(sensor, ideal);
            Console.WriteLine($"  [{clock.Elapsed.TotalSeconds:F0} s]");

            // The descent into the ring.
            int few = Math.Max(1, seeds / 5);
            Console.WriteLine();
            Console.WriteLine($"== The descent: hover, then {DescentThrottle * 100:F0} % mixer throttle held, SimPilot keeping it level; 0.8 kg; measured {DescentFrom:F1}–{DescentTo:F1} s after the cut (in the ring) ==");
            Measure[] descent = Cell("0.8 kg, the board's gyro", few, s => Descent(Setup(Spec, 0.8, s, BuildersNumbers)), "the design: about 0.3° on roll and pitch (§8); the spec: both over 0.088°, a peak at 3–6 Hz (the design's hand 4–7 Hz)");
            Wallow(descent);
            Measure[] fast = Cell($"0.8 kg, the builder's numbers × {F(ArrestGain, "0.00")}, the arrest's loop gain (known-wrong)", few, s => Descent(Setup(Spec, 0.8, s, LoopScenario.Scaled(BuildersNumbers, ArrestGain))), "must peak above 6 Hz");
            Wallow(fast);
            Measure[] ringless = Cell("0.8 kg, no ring (known-wrong)", few, s =>
            {
                FlightSetup setup = Setup(Spec, 0.8, s, BuildersNumbers);
                setup.VortexRing = null;
                return Descent(setup);
            }, "must not wallow: an axis under 0.088°");
            Wallow(ringless);
            Console.WriteLine($"  [{clock.Elapsed.TotalSeconds:F0} s]");

            // The heavy, gentle hover.
            Console.WriteLine();
            Console.WriteLine("== The heavy hover: 3 kg, 60 s in Calm, 20 m up, held by SimPilot; the builder's numbers ==");
            Cell("3 kg", few, s => Hover(CalmSetup(Spec, 3, s), 60), "the design: 0.03°; the spec: under 0.05° on every seed, a D-108 field on at most 4 of 40 seeds (the design's hand: none)");
            Console.WriteLine($"  [{clock.Elapsed.TotalSeconds:F0} s]");

            // The damaged prop.
            Console.WriteLine();
            Console.WriteLine($"== The damaged prop: one blade of the rear-right prop {DamagedTip * 1000:F1} mm short; 1 kg, a full pack; hover {DamageHoverSeconds:F0} s (its second half measured), then {DamageDescentThrottle * 100:F0} % mixer throttle ==");
            DamagePairs();
            Console.WriteLine($"  [{clock.Elapsed.TotalSeconds:F0} s]");
            return true;
        }

        static void PrintMap()
        {
            Console.WriteLine();
            Console.WriteLine("== The map at the punch's state (0.8 kg, a full pack, the rotors at full throttle with no inflow), roll ==");
            LoopScenario.Margins board = PunchMap(Spec, new GyroSpec(), BuildersNumbers), ideal = PunchMap(Spec, Ideal, BuildersNumbers);
            LoopScenario.Trim t = LoopScenario.TrimAt(LoopScenario.Drone(Spec), 0.8, LoopScenario.Regime.Full, 1, BuildersNumbers);
            LoopScenario.Margins ramp = LoopScenario.Measure(LoopScenario.Loop(LoopScenario.Snapshot(BuildersNumbers, t), LoopScenario.PlantAt(t), 0));
            Console.WriteLine($"  the board's gyro (model 113): {board}  [the spec: a peak of 7.5 ± 1.0 at 8–10.5 Hz; the design's hand 6.0]");
            Console.WriteLine($"  the ideal gyro:               {ideal}  [the spec: 0.76 ± 0.05 of the board's, under 6.5; the design's hand 0.73, 4.4]");
            Console.WriteLine($"  model 112's ramp (1.1's map): {ramp}  [design: 5.3; 1.1's bench 6.99]");
            Console.WriteLine($"  the ideal gyro's peak over the board's: {F(ideal.Peak / board.Peak, "0.000")}");
            LoopScenario.Trim h = LoopScenario.TrimAt(LoopScenario.Drone(Spec), 1, LoopScenario.Regime.Hover, 1, BuildersNumbers);
            LoopScenario.Margins hover = LoopScenario.Measure(BoardLoop(LoopScenario.Snapshot(BuildersNumbers, h), LoopScenario.PlantAt(h), 0, new GyroSpec()));
            LoopScenario.Margins hoverRamp = LoopScenario.Measure(LoopScenario.Loop(LoopScenario.Snapshot(BuildersNumbers, h), LoopScenario.PlantAt(h), 0));
            Console.WriteLine($"  the light hover (1 kg) on the board's gyro: {hover}");
            Console.WriteLine($"  the light hover (1 kg) on model 112's ramp: {hoverRamp}  [design: −0.2 dB for the sensor's chain, §5]");
            foreach (double k in new[] { 1.34 })
            {
                FcSettings s = LoopScenario.Scaled(BuildersNumbers, k);
                Console.WriteLine($"  the punch's state, the builder's loop (× {F(k, "0.00")}), the board's gyro: {PunchMap(Spec, new GyroSpec(), s)}");
            }
        }

        static Measure[] Cell(string name, int seeds, Func<ulong, Measure> fly, string design)
        {
            var runs = new Measure[seeds];
            Parallel.For(0, seeds, i => runs[i] = fly((ulong)(i + 1)));
            double[] roll = runs.Select(m => m.Roll).ToArray(), pitch = runs.Select(m => m.Pitch).ToArray();
            double[] spectrum = MeanSpectrum(runs);
            (double hz, double peak) = PeakOf(spectrum);
            int inBand = runs.Count(m => m.PeakHz >= 8.5 && m.PeakHz <= 11);
            Console.WriteLine($"  {name}:");
            Console.WriteLine($"    roll {FromHz:F0}–{ToHz:F0} Hz, °: {Spread(roll)}; at 0.10° or more on {roll.Count(r => r >= 0.10)} of {seeds}, above 3.5° on {roll.Count(r => r > 3.5)}, under 0.05° on {roll.Count(r => r < 0.05)}");
            Console.WriteLine($"    pitch, °: {Spread(pitch)}; roll over pitch, the median seed's ratio {F(Median(runs.Select(m => m.Roll / m.Pitch)), "0.00")}");
            Console.WriteLine($"    roll rate {FromHz:F0}–{ToHz:F0} Hz, °/s: {Spread(runs.Select(m => m.RollRate).ToArray())}");
            Console.WriteLine($"    the seeds' mean spectrum peaks at {F(hz, "0.0")} Hz ({F(peak, "0.000")} °/s; its 4–6 Hz level {F(LevelOf(spectrum, 4, 6), "0.000")} °/s, 8.5–11 Hz peak {F(PeakOf(spectrum, 8.5, 11).Amplitude, "0.000")} °/s): "
                + $"{(PeaksIn(spectrum, 8.5, 11) ? "peaks at 8.5–11 Hz" : "no peak at 8.5–11 Hz above twice its 4–6 Hz level")}; each seed's own peak at 8.5–11 Hz on {inBand} of {seeds}, "
                + $"the seeds' peaks {Spread(runs.Select(m => m.PeakHz).ToArray(), "0.0")} Hz");
            Console.WriteLine($"    D-108's fields: {runs.Count(m => m.Fields > 0)} of {seeds} flights show one ({runs.Sum(m => m.Fields)} fields); the field peak, °: {Spread(runs.Select(m => m.FieldPeak).ToArray())}; the threshold, °: {Spread(runs.Select(m => m.Threshold).ToArray())}");
            if (!double.IsNaN(runs[0].ArrestedAfter) || runs[0].Descent != 0)
                Console.WriteLine($"    the flight: {Spread(runs.Select(m => m.Descent).ToArray(), "0.00")} m/s down; arrested after {Spread(runs.Select(m => m.ArrestedAfter).ToArray(), "0.000")} s; in the ring {Spread(runs.Select(m => m.InRing).ToArray(), "0.00")} of the window");
            if (runs[0].RotorSpeed > 0)
                Console.WriteLine($"    rotors {Spread(runs.Select(m => m.RotorSpeed).ToArray(), "0")} rad/s; mixer throttle {Spread(runs.Select(m => m.MixerThrottle).ToArray(), "0.000")}");
            if (design.Length > 0) Console.WriteLine($"    [{design}]");
            return runs;
        }

        static void ArrestRatio(Measure[] sensor, Measure[] ideal)
        {
            double s2 = 0, i2 = 0;
            var ratios = new double[sensor.Length];
            for (int k = 0; k < sensor.Length; k++)
            {
                double s = BandRms(sensor[k].RollY, 6, 12, false), i = BandRms(ideal[k].RollY, 6, 12, false);
                s2 += s * s;
                i2 += i * i;
                ratios[k] = s / i;
            }
            Console.WriteLine($"  the roll rate's 6–12 Hz RMS, the board's over the ideal gyro's: {F(Math.Sqrt(s2 / i2), "0.000")} over the seeds (per seed {Spread(ratios, "0.000")}) [design 1.17 ± 0.08]");
            Console.WriteLine($"  the board's spectrum {(PeaksIn(MeanSpectrum(sensor), 8, 11) ? "peaks" : "does not peak")} at 8–11 Hz; the ideal's {(PeaksIn(MeanSpectrum(ideal), 8, 11) ? "peaks" : "does not peak")}");
        }

        static void Wallow(Measure[] runs)
        {
            double[] roll = runs.Select(m => BandRms(m.RollY, 3, 8, true)).ToArray(), pitch = runs.Select(m => BandRms(m.PitchY, 3, 8, true)).ToArray();
            double[] ratio = roll.Zip(pitch, (r, p) => r / p).ToArray();
            (double hz, _) = PeakOf(MeanSpectrum(runs));
            Console.WriteLine($"  3–8 Hz, °: roll {Spread(roll)}, pitch {Spread(pitch)}; roll over pitch {Spread(ratio, "0.00")}, within a factor of 2 on {ratio.Count(r => r >= 0.5 && r <= 2)} of {runs.Length}");
            Console.WriteLine($"  the seeds' mean roll rate spectrum peaks at {F(hz, "0.0")} Hz [the spec 3–6 Hz; the design's hand 4–7 Hz]; each seed's own peak {Spread(runs.Select(m => m.PeakHz).ToArray(), "0.0")} Hz");
        }

        static void DamagePairs()
        {
            var sound = new Damage[DamageSeeds];
            var damaged = new Damage[DamageSeeds];
            Parallel.For(0, 2 * DamageSeeds, i =>
            {
                ulong seed = (ulong)(i / 2 + 1);
                if (i % 2 == 0) sound[i / 2] = Damaged(DamageSetup(Spec, seed), null);
                else damaged[i / 2] = Damaged(DamageSetup(Spec, seed), DamageScenario.Trim(DamagedCorner, DamagedTip));
            });
            for (int k = 0; k < DamageSeeds; k++)
            {
                Damage s = sound[k], d = damaged[k];
                Console.WriteLine($"  seed {k + 1}: the gyro's {GyroFromHz:F0}–{GyroToHz:F0} Hz, °/s: roll {F(s.GyroRoll, "0.0000")} → {F(d.GyroRoll, "0.0000")} (× {F(d.GyroRoll / s.GyroRoll, "0.0")}), "
                    + $"pitch {F(s.GyroPitch, "0.0000")} → {F(d.GyroPitch, "0.0000")} (× {F(d.GyroPitch / s.GyroPitch, "0.0")}), yaw {F(s.GyroYaw, "0.0000")} → {F(d.GyroYaw, "0.0000")} (× {F(d.GyroYaw / s.GyroYaw, "0.0")}) [the spec: roll at least × 5 a pair; the design's hand × 13 roll, × 40 yaw]");
                Console.WriteLine($"    the roll D term at rr's rotation: hover {F(s.DHover, "0.00000")} → {F(d.DHover, "0.00000")} unit at {F(s.HoverHz, "0.0")} → {F(d.HoverHz, "0.0")} Hz [under 0.01]; "
                    + $"descent {F(s.DDescent, "0.00000")} → {F(d.DDescent, "0.00000")} unit (× {F(d.DDescent / s.DDescent, "0.0")}) at {F(s.DescentHz, "0.0")} → {F(d.DescentHz, "0.0")} Hz "
                    + $"[under 0.5; the design's hand 0.0006 → 0.08, × 137]; the descent {F(d.DescentSink, "0.0")} m/s, in the ring {F(d.DescentInRing, "0.00")}");
                Console.WriteLine($"    rr against its sound self: {F(s.HoverHz, "0.0")} → {F(d.HoverHz, "0.0")} Hz ({F((d.HoverHz / s.HoverHz - 1) * 100, "+0.00;-0.00")} %), {F(s.Amps[0], "0.000")} → {F(d.Amps[0], "0.000")} A "
                    + $"({F((d.Amps[0] / s.Amps[0] - 1) * 100, "+0.00;-0.00")} %), its winding {F(s.Winding[0], "0.00")} → {F(d.Winding[0], "0.00")} °C ({F(d.Winding[0] - s.Winding[0], "+0.00;-0.00")} °C) "
                    + $"[the spec: at least 2 % faster, 1 % less current, 0.3 °C cooler; the design's hand: hotter]; over the others' mean {F(s.AmpsExcess * 100, "0.00")} % → {F(d.AmpsExcess * 100, "0.00")} %, "
                    + $"{F(s.WindingExcess, "0.00")} → {F(d.WindingExcess, "0.00")} °C");
            }
            double Pool(Func<Damage, double> x, Damage[] of) => Math.Sqrt(of.Sum(v => x(v) * x(v)));
            Console.WriteLine($"  on the cell of {DamageSeeds} pairs: the gyro's yaw × {F(Pool(v => v.GyroYaw, damaged) / Pool(v => v.GyroYaw, sound), "0.00")} [the spec at least × 1.5]; "
                + $"the descent's D-term line × {F(Pool(v => v.DDescent, damaged) / Pool(v => v.DDescent, sound), "0.0")} [the spec at least × 2]");
        }

        static double Median(System.Collections.Generic.IEnumerable<double> x)
        {
            double[] a = x.OrderBy(v => v).ToArray();
            return a.Length % 2 == 1 ? a[a.Length / 2] : 0.5 * (a[a.Length / 2 - 1] + a[a.Length / 2]);
        }

        // min / 5 % / median / 95 % / max.
        static string Spread(double[] x, string format = "0.0000")
        {
            double[] a = x.Where(v => !double.IsNaN(v)).OrderBy(v => v).ToArray();
            if (a.Length == 0) return "—";
            double Q(double q) => a[(int)Math.Min(a.Length - 1, Math.Round(q * (a.Length - 1)))];
            return $"{F(a[0], format)} / {F(Q(0.05), format)} / {F(Median(a), format)} / {F(Q(0.95), format)} / {F(a[a.Length - 1], format)}"
                + (a.Length < x.Length ? $" ({x.Length - a.Length} none)" : "");
        }
    }
}
