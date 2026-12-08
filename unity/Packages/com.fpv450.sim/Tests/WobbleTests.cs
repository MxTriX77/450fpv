using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using NUnit.Framework;
using static Fpv450.Sim.Tests.WobbleScenario;

namespace Fpv450.Sim.Tests
{
    // rate-loop-margins requirement 3 ("The PID wobble emerges where the margin is thin, and nowhere else") and gyro-sensor
    // requirements 3 and 4 (the damaged prop; the propwash wobble through the sensor): w26-pid-wobble 1.4, design 8, 11, 12.
    // One test a scenario, its numbers the spec's (the design's hand map, "computed"). A number the flown model misses is
    // reported in the test's message with the flown value; nothing here or in the loop is tuned to meet it (the loop is the
    // builder's; which loop the sim flies, D-TBD-2, is decided against the clips in 1.5).
    // Seed sets (D-053's rule, a false failure under 1 % on a fresh set) are the spec's; each claim's margin on them is noted
    // above it from flightbench --wobble (seeds 1–200, model 113). The flights are shared between the tests (one cell each).
    public class WobbleTests
    {
        const int Punches = 200, Hovers = 40, Descents = 40, Pairs = 4;

        static readonly DroneSpec Spec = RepositoryDrone.Spec();

        static Measure[] Fly(int seeds, Func<ulong, Measure> fly)
        {
            var runs = new Measure[seeds];
            Parallel.For(0, seeds, i => runs[i] = fly((ulong)(i + 1)));
            return runs;
        }

        static readonly Lazy<Measure[]> Loop = new Lazy<Measure[]>(() => Fly(Punches, s => Punch(Setup(Spec, 0.8, s, BuildersLoop))));
        static readonly Lazy<Measure[]> Numbers = new Lazy<Measure[]>(() => Fly(Punches, s => Punch(Setup(Spec, 0.8, s, BuildersNumbers))));
        static readonly Lazy<Measure[]> Bare = new Lazy<Measure[]>(() => Fly(Punches, s => Punch(Setup(Spec, 0.8, s, NoFilters(BusRatio)))));
        static readonly Lazy<Measure[]> Heavy = new Lazy<Measure[]>(() => Fly(Punches, s => Punch(Setup(Spec, 3, s, BuildersLoop))));
        static readonly Lazy<Measure[]> SensorArrest = new Lazy<Measure[]>(() => Fly(Punches, s => Arrest(Setup(Spec, 0.8, s, BuildersNumbers))));
        static readonly Lazy<Measure[]> IdealArrest = new Lazy<Measure[]>(() => Fly(Punches, s => Arrest(Setup(Spec, 0.8, s, BuildersNumbers, gyro: Ideal))));

        // The damaged prop against sound props on the same seed, in pairs (sound, damaged).
        static readonly Lazy<Damage[,]> DamagePairs = new Lazy<Damage[,]>(() =>
        {
            var pairs = new Damage[Pairs, 2];
            Parallel.For(0, 2 * Pairs, i =>
            {
                FlightSetup setup = DamageSetup(Spec, (ulong)(i / 2 + 1));
                pairs[i / 2, i % 2] = Damaged(setup, i % 2 == 0 ? null : DamageScenario.Trim(DamagedCorner, DamagedTip));
            });
            return pairs;
        });

        static double Median(double[] x)
        {
            double[] a = x.OrderBy(v => v).ToArray();
            return a.Length % 2 == 1 ? a[a.Length / 2] : 0.5 * (a[a.Length / 2 - 1] + a[a.Length / 2]);
        }

        static string Spread(double[] x, string format = "0.0000") =>
            $"{F(x.Min(), format)} / {F(Median(x), format)} / {F(x.Max(), format)}";

        // The cell's RMS over its seeds of a per-flight RMS.
        static double Pooled(double[] x) => Math.Sqrt(x.Sum(v => v * v) / x.Length);

        // ------------------------------------------------------------------------------------------- the map (gyro-sensor, 4)

        // The punch state's peak: 1.1's map (LoopScenario) with 1.2's sensor in place of model 112's ramp (BoardLoop).
        // Flown on model 113: 7.46 at 8.51 Hz (gain margin 2.59 dB), outside 6.0 ± 1.0. Its two causes: the base, model 112's
        // ramp map at this state, reads 6.99 at 8.54 Hz against the design's hand 5.3 (1.1's bench, its hand map's 0.2–0.5 dB
        // offset made large by a 2.8 dB margin); the sensor adds 6.7 % on it, not the design's 13 % (4.4 → 6.0 less the
        // ideal gyro's own offset). Deterministic: no seeds.
        [Test]
        public void ThePunchStatesPeakIsSixOnTheSensor()
        {
            LoopScenario.Margins board = PunchMap(Spec, new GyroSpec(), BuildersNumbers);
            string at = "the board's gyro at the punch's state: " + board + " [design: 6.0 ± 1.0 at 8–10.5 Hz]";
            TestContext.WriteLine(at);
            Assert.Multiple(() =>
            {
                Assert.That(board.Peak, Is.InRange(5.0, 7.0), at);
                Assert.That(board.PeakHz, Is.InRange(8.0, 10.5), at);
            });
        }

        // The ideal gyro fails it: flown, 5.66 at 8.63 Hz, 0.759 of the board's (inside 0.73 ± 0.08), but not under the
        // scenario's lower edge (5.0), since the board's own peak is above the design's.
        [Test]
        public void TheIdealGyroFailsThePunchStatesPeak()
        {
            LoopScenario.Margins board = PunchMap(Spec, new GyroSpec(), BuildersNumbers), ideal = PunchMap(Spec, Ideal, BuildersNumbers);
            double ratio = ideal.Peak / board.Peak;
            string at = $"the ideal gyro: {ideal}; {F(ratio, "0.000")} of the board's {F(board.Peak, "0.00")} [design: 0.73 ± 0.08, 4.4, under 5.0]";
            TestContext.WriteLine(at);
            Assert.Multiple(() =>
            {
                Assert.That(ratio, Is.InRange(0.65, 0.81), at);
                Assert.That(ideal.Peak, Is.LessThan(5.0), "the known-wrong must fail the scenario: " + at);
            });
        }

        // ------------------------------------------------------------------------------- the PID wobble (rate-loop-margins, 3)

        // Heavy and gentle does not wobble: 3 kg, 60 s in Calm, 40 seeds. Flown: 0.0256–0.0319° (median 0.0288, design
        // 0.03), a spread of about 0.0015°, so 0.05° is some 14 of it away (on seeds 41–240 at most 0.0327°); no D-108 field
        // on any seed, the closest seed's field peak 0.92 of its threshold. The field clause does not meet D-053's rule: on
        // the fresh seeds 41–240, 3 of 200 hovers show a field (their peaks up to 1.04 of the threshold), so a fresh 40 shows
        // none only about half the time (0.985⁴⁰ = 0.55). No seed count mends an "on every seed" clause; the spec's to restate
        // (at most 3 of 40 would fail a fresh set 0.3 % of the time). The known-wrong that must fail it is the punch below
        // (0.8 kg on the builder's loop reaches 0.10° on 118 of 200).
        [Test]
        public void HeavyAndGentleDoesNotWobble()
        {
            Measure[] runs = Fly(Hovers, s => Hover(CalmSetup(Spec, 3, s), 60));
            double[] roll = runs.Select(m => m.Roll).ToArray();
            double closest = runs.Max(m => m.FieldPeak / m.Threshold);
            string at = $"3 kg, 60 s, {Hovers} seeds: roll 6–14 Hz {Spread(roll)}°; fields on {runs.Count(m => m.Fields > 0)}; the closest seed's field peak "
                + $"{F(closest, "0.00")} of its threshold [design: 0.03°, under 0.05° on every seed, no field]";
            TestContext.WriteLine(at);
            Assert.Multiple(() =>
            {
                Assert.That(roll.Max(), Is.LessThan(0.05), at);
                Assert.That(runs.Sum(m => m.Fields), Is.EqualTo(0), at);
            });
        }

        // Light, fresh and hard wobbles on the builder's loop (× 1.34), 200 seeds. Flown on model 113:
        // - the seeds' mean spectrum peaks at 9.4 Hz (8.31 °/s against a 4–6 Hz level of 0.80);
        // - at least 0.10° on 118 of 200 (median 0.108°; on a fresh 200 at that rate, fewer than 100 has a chance of 0.4 %);
        // - at most 0.255° (3.5° nowhere near);
        // - roll over pitch on the median seed 1.32, under the design's 1.5: pitch wobbles too (median 0.085° against roll's
        //   0.108°). Pitch's loop is thin at this state as well (× 1.34 on the board's gyro: 1.45 dB, a peak of 12.7 at 9.2 Hz,
        //   against roll's 0.05 dB and 380 at 9.8 Hz); and, the likely reason the two come out alike, roll's barely damped mode
        //   (ζ about 0.001, a decay time of some 12 s) is still building over a 1 s hold while pitch's (ζ about 0.04) has
        //   settled, so the hold does not see the peaks' ratio.
        [Test]
        public void LightFreshAndHardWobblesOnTheBuildersLoop()
        {
            Measure[] runs = Loop.Value;
            double[] roll = runs.Select(m => m.Roll).ToArray(), spectrum = MeanSpectrum(runs);
            (double hz, double peak) = PeakOf(spectrum);
            int reach = roll.Count(r => r >= 0.10), above = roll.Count(r => r > 3.5);
            double ratio = Median(runs.Select(m => m.Roll / m.Pitch).ToArray());
            string at = $"0.8 kg, the builder's loop, {Punches} seeds: the mean spectrum's peak {F(hz, "0.0")} Hz ({F(peak, "0.000")} °/s, its 4–6 Hz level "
                + $"{F(LevelOf(spectrum, 4, 6), "0.000")}); roll 6–14 Hz {Spread(roll)}°, at 0.10° or more on {reach}, above 3.5° on {above}; roll over pitch, "
                + $"the median seed's {F(ratio, "0.00")} [design: a peak at 8.5–11 Hz, 0.10° on at least half, none above 3.5°, roll at least 1.5 × pitch]";
            TestContext.WriteLine(at);
            Assert.Multiple(() =>
            {
                Assert.That(PeaksIn(spectrum, 8.5, 11), Is.True, at);
                Assert.That(reach, Is.GreaterThanOrEqualTo(Punches / 2), at);
                Assert.That(above, Is.EqualTo(0), at);
                Assert.That(ratio, Is.GreaterThanOrEqualTo(1.5), at);
            });
        }

        // On the numbers as flown the same punch is smaller. Flown: the median 0.0783° against the builder's loop's 0.1081°,
        // 0.724, over the design's 0.7. The numbers' punch is near the design's 0.10°; the builder's loop's is at the bottom of
        // the design's 0.1–0.5°: at its 0.05 dB the mode is barely damped, not growing, and a 1 s hold leaves it near what the
        // step and the wash put in (above).
        [Test]
        public void OnTheNumbersAsFlownTheSamePunchIsSmaller()
        {
            double numbers = Median(Numbers.Value.Select(m => m.Roll).ToArray()), loop = Median(Loop.Value.Select(m => m.Roll).ToArray());
            string at = $"the median roll 6–14 Hz: the builder's numbers {F(numbers, "0.0000")}°, the builder's loop {F(loop, "0.0000")}°, "
                + $"{F(numbers / loop, "0.000")} [design: at most 0.7; 0.10° against 0.2° and more]";
            TestContext.WriteLine(at);
            Assert.That(numbers / loop, Is.LessThanOrEqualTo(0.7), at);
        }

        // The known-wrongs fail it. Flown: with no gyro or D-term filter the mean spectrum's 8.5–11 Hz peak is 0.93 °/s against
        // a 4–6 Hz level of 0.62 (twice it 1.23): no peak; with 3 kg, 0 of 200 reach 0.10° (at most 0.085°).
        [Test]
        public void TheKnownWrongsFailThePunch()
        {
            double[] bare = MeanSpectrum(Bare.Value);
            int heavy = Heavy.Value.Count(m => m.Roll >= 0.10);
            string at = $"no filter chain: the 8.5–11 Hz peak {F(PeakOf(bare, 8.5, 11).Amplitude, "0.000")} °/s against its 4–6 Hz level {F(LevelOf(bare, 4, 6), "0.000")}; "
                + $"3 kg: at 0.10° or more on {heavy} of {Punches}";
            TestContext.WriteLine(at);
            Assert.Multiple(() =>
            {
                Assert.That(PeaksIn(bare, 8.5, 11), Is.False, "no filters must have no peak: " + at);
                Assert.That(heavy, Is.LessThan(Punches / 2), "3 kg must reach 0.10° on fewer than half: " + at);
            });
        }

        // The wobble is the body's: a wobbling punch's log replays bit for bit, and the camera's roll in the pose history
        // (FieldCamera.Attitude: the body's attitude times the frame's elastic turn), its turn step to step, has the same 6–14 Hz
        // RMS as the body's rate with the frame's elastic turn rate (FeedSignals.CameraAngularVelocity, what WobbleScenario
        // measures). The two differ only by the attitude's and the turn's first-order integration (the turn's (½θ, 1)
        // quaternion and the product of the two rotations), terms of the angles' squares: flown, 3.5e-7 apart on seed 2 (the
        // first that wobbles), the rates' worst step 1.8e-4 °/s apart against their 6.0 °/s RMS.
        [Test]
        public void TheWobbleIsTheBodys()
        {
            int pick = Array.FindIndex(Loop.Value, m => m.Roll >= 0.10);
            Assert.That(pick, Is.GreaterThanOrEqualTo(0), "no seed of the builder's loop wobbles");
            FlightSetup setup = Setup(Spec, 0.8, (ulong)(pick + 1), BuildersLoop);
            var core = new FlightCore(setup);
            LogHeader h = LogHeader.For(setup, core);
            h.Build = "simtests";
            h.Isa = "test";
            h.WorldId = "floor";
            h.SetDrone(Spec, new Loadout { Payload = 0.8, Legs = true });
            var log = new MemoryStream();
            var recorder = new FlightRecorder(log, h, FlightRecorder.DefaultCapacity, ownsStream: false);

            int hover = (int)(HoverSeconds * 1000), n = (int)(PunchSeconds * 1000), arm = 16, step = 0;
            var poseRoll = new double[hover + n];
            var signalRoll = new double[hover + n];
            Quat last = default;
            Measure m = Punch(core, setup, PunchSeconds, (c, sticks) =>
            {
                recorder.RecordStep(c.State, sticks, c.Trace, c.Events);
                c.GetPose(out PoseFrame pose);
                Quat camera = FieldCamera.Attitude(pose);
                int k = step++ - arm;
                if (k >= 0)
                {
                    Quat turn = last.Conjugate() * camera; // the step's turn in the camera's own axes: (½ω·dt, 1) to first order
                    double sign = turn.W < 0 ? -1 : 1;
                    poseRoll[k] = -2 * sign * turn.Z / FlightCore.Dt;
                    c.GetSignals(out FeedSignals signals);
                    signalRoll[k] = -signals.CameraAngularVelocity.Z;
                }
                last = camera;
            });
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            log.Position = 0;
            ReplayResult replay = FlightReplay.Run(log, id => id == "floor" ? FlightWorld.Floor() : null, Spec.ContentHash);

            double fromPose = BandRms(Detrend(poseRoll, hover, n), FromHz, ToHz, true);
            double fromSignal = BandRms(Detrend(signalRoll, hover, n), FromHz, ToHz, true);
            double worst = 0, rms = 0;
            for (int k = hover; k < hover + n; k++)
            {
                worst = Math.Max(worst, Math.Abs(poseRoll[k] - signalRoll[k]));
                rms += signalRoll[k] * signalRoll[k] / n;
            }
            string at = $"seed {pick + 1}: {replay.Message}, {replay.Steps} steps; roll 6–14 Hz from the pose history {F(fromPose, "0.000000")}°, from the body's rate "
                + $"with the elastic turn {F(fromSignal, "0.000000")}° (the measure's {F(m.Roll, "0.000000")}°), {F(Math.Abs(fromPose / fromSignal - 1), "0.0E+0")} apart; "
                + $"the rates' worst step apart {F(worst * 57.29577951308232, "0.0E+0")} °/s against their RMS {F(Math.Sqrt(rms) * 57.29577951308232, "0.0")} °/s";
            TestContext.WriteLine(at);
            Assert.Multiple(() =>
            {
                Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
                Assert.That(m.Roll, Is.GreaterThanOrEqualTo(0.10), at);
                Assert.That(fromSignal, Is.EqualTo(m.Roll).Within(1e-12), at);
                Assert.That(Math.Abs(fromPose / fromSignal - 1), Is.LessThan(1e-5), at);
            });
        }

        // ------------------------------------------------------------------------------ the propwash wobble (gyro-sensor, 4)

        // The arrest rings at the loop's mode: the builder's numbers, 0.8 kg from 9 m/s, 200 seeds, the board's gyro and the
        // ideal one on the same seeds. Flown: the mean spectrum peaks at 8.4 Hz (11.5 °/s against a 4–6 Hz level of 3.2); the
        // 6–12 Hz RMS 1.166 of the ideal gyro's over the seeds (per seed 1.01–1.25, their spread about 0.055, so the cell's
        // ratio is within 0.004 of it on a fresh 200). The known-wrong is the ideal gyro itself: flown as the sim's gyro its
        // ratio to the ideal is 1, under the band's 1.09.
        [Test]
        public void TheArrestRingsAtTheLoopsMode()
        {
            Measure[] sensor = SensorArrest.Value, ideal = IdealArrest.Value;
            double[] spectrum = MeanSpectrum(sensor);
            (double hz, double peak) = PeakOf(spectrum);
            double ratio = Pooled(sensor.Select(m => BandRms(m.RollY, 6, 12, false)).ToArray()) / Pooled(ideal.Select(m => BandRms(m.RollY, 6, 12, false)).ToArray());
            string at = $"the arrest, {Punches} seeds: the mean spectrum's peak {F(hz, "0.0")} Hz ({F(peak, "0.000")} °/s, its 4–6 Hz level {F(LevelOf(spectrum, 4, 6), "0.000")}); "
                + $"the 6–12 Hz roll rate {F(ratio, "0.000")} of the ideal gyro's [design: a peak at 8–11 Hz; 1.17 ± 0.08]";
            TestContext.WriteLine(at);
            Assert.Multiple(() =>
            {
                Assert.That(PeaksIn(spectrum, 8, 11), Is.True, at);
                Assert.That(ratio, Is.InRange(1.09, 1.25), at);
            });
        }

        // The descent wallows on every axis: 25 % mixer throttle, 0.8 kg, 40 seeds, measured 1.0–2.6 s after the cut, in the
        // ring (latched 91–100 % of the window). Read on the cell: each axis's RMS over the seeds, "both move" as D-108's
        // visible turn (0.088°). Flown: 3–8 Hz roll 0.138° and pitch 0.135° on the cell, within a factor of 2 of each other
        // (and on 37 of 40 seeds alone); the mean roll rate spectrum peaks at 3.8 Hz, under the design's 4–7 Hz
        // (the seeds' own peaks 2.8–8.4 Hz, median 4.7; the window's own resolution 0.63 Hz).
        [Test]
        public void TheDescentWallowsOnEveryAxis()
        {
            Measure[] runs = Fly(Descents, s => Descent(Setup(Spec, 0.8, s, BuildersNumbers)));
            double[] roll = runs.Select(m => BandRms(m.RollY, 3, 8, true)).ToArray(), pitch = runs.Select(m => BandRms(m.PitchY, 3, 8, true)).ToArray();
            double r = Pooled(roll), p = Pooled(pitch);
            int within = roll.Zip(pitch, (a, b) => a / b).Count(x => x >= 0.5 && x <= 2);
            (double hz, double peak) = PeakOf(MeanSpectrum(runs));
            string at = $"the descent, {Descents} seeds, in the ring {Spread(runs.Select(m => m.InRing).ToArray(), "0.00")}: 3–8 Hz roll {F(r, "0.000")}°, pitch {F(p, "0.000")}° "
                + $"(within a factor of 2 on {within} seeds alone); the mean roll rate spectrum's peak {F(hz, "0.0")} Hz ({F(peak, "0.000")} °/s) [design: both move, "
                + "within a factor of 2, a peak at 4–7 Hz]";
            TestContext.WriteLine(at);
            Assert.Multiple(() =>
            {
                Assert.That(Math.Min(r, p), Is.GreaterThanOrEqualTo(ShakeScenario.Visible), at);
                Assert.That(r / p, Is.InRange(0.5, 2.0), at);
                Assert.That(hz, Is.InRange(4.0, 7.0), at);
            });
        }

        // ------------------------------------------------------------------------------------ the damaged prop (gyro-sensor, 3)

        // The pairs: DamageScenario's 300 m of still air, 1 kg, a full pack, the rear-right prop's one blade 12.7 mm short
        // against sound props on seeds 1–4. Each claim is a pair's, on every pair.

        // The gyro reads it. Flown, 100–250 Hz: roll × 16.6–26.4 (design 13); yaw × 2.1–4.2, under the design's × 15 (× 40).
        // The causes: the sound drone's floor is the frame's own vibration (0.10–0.16 °/s on yaw; with the airframe's modes off
        // it is 0.02–0.03, and the sensor's noise off barely moves it), not the sensor's noise in the band (0.036 °/s) the
        // design divided by; and the damaged rotor's in-plane pull reaches the body's yaw through the arms' in-plane bend
        // (ArmFlex, 88 Hz) at about 0.15 of it, not the design's 0.7 (0.34–0.45 °/s flown; with the arms rigid in-plane 2.2).
        [Test]
        public void TheGyroReadsADamagedProp()
        {
            Damage[,] pairs = DamagePairs.Value;
            Assert.Multiple(() =>
            {
                for (int k = 0; k < Pairs; k++)
                {
                    Damage s = pairs[k, 0], d = pairs[k, 1];
                    string at = $"seed {k + 1}: 100–250 Hz roll {F(s.GyroRoll, "0.0000")} → {F(d.GyroRoll, "0.0000")} °/s (× {F(d.GyroRoll / s.GyroRoll, "0.0")}), "
                        + $"yaw {F(s.GyroYaw, "0.0000")} → {F(d.GyroYaw, "0.0000")} °/s (× {F(d.GyroYaw / s.GyroYaw, "0.0")}) [design: at least × 5 and × 15]";
                    TestContext.WriteLine(at);
                    Assert.That(d.GyroRoll / s.GyroRoll, Is.GreaterThanOrEqualTo(5), at);
                    Assert.That(d.GyroYaw / s.GyroYaw, Is.GreaterThanOrEqualTo(15), at);
                }
            });
        }

        // The D term carries a line, not work. Flown: in the hover 0.00007–0.00025 unit at the rotor's 148–149 Hz (design under
        // 0.01); in the descent at 15 % 0.022–0.034 unit against the sound drone's 0.0015–0.0052, × 6.5–14.8, under the
        // design's × 30 (× 137). The causes: at 15 % the drone falls through its ring into the windmill state (18 m/s, in the
        // ring 5 % of the window), whose broadband buffeting is the sound drone's floor at the rotor's 64–67 Hz, 3–9 times the
        // design's 0.0006; and the damaged line is 0.022–0.034, under the design's 0.08.
        [Test]
        public void TheDTermCarriesALineNotWork()
        {
            Damage[,] pairs = DamagePairs.Value;
            Assert.Multiple(() =>
            {
                for (int k = 0; k < Pairs; k++)
                {
                    Damage s = pairs[k, 0], d = pairs[k, 1];
                    string at = $"seed {k + 1}: the roll D term at the rotor's frequency: hover {F(d.DHover, "0.00000")} unit at {F(d.HoverHz, "0.0")} Hz; descent "
                        + $"{F(s.DDescent, "0.00000")} → {F(d.DDescent, "0.00000")} (× {F(d.DDescent / s.DDescent, "0.0")}) at {F(d.DescentHz, "0.0")} Hz, "
                        + $"{F(d.DescentSink, "0.0")} m/s, in the ring {F(d.DescentInRing, "0.00")} [design: under 0.01; at least × 30 and under 0.5]";
                    TestContext.WriteLine(at);
                    Assert.That(d.DHover, Is.LessThan(0.01), at);
                    Assert.That(d.DDescent / s.DDescent, Is.GreaterThanOrEqualTo(30), at);
                    Assert.That(d.DDescent, Is.LessThan(0.5), at);
                }
            });
        }

        // Its motor runs hotter. Flown: the damaged rotor's motor draws less, not more: −6.0 to +1.8 % against the other three's
        // mean (design at least +1.5 %), its winding −1.8 to +0.8 °C over theirs (design at least +0.5 °C). The cause is the
        // blades' own law: the trimmed rotor's thrust falls to 0.932 and its torque to 0.907 (DamagedRotor's BET), so at the
        // thrust it must make up its speed rises 3.6 % and its torque, hence its current, falls 2.7 %; paired with the sound
        // drone's own rear-right motor on the same seed it draws 2.0–2.1 % less and runs 0.6–0.7 °C cooler. The design's
        // reading, more current for the thrust made up, does not follow from the laws flown. The others' mean is a poor
        // reference besides: on sound props the rear-right motor sits −4.3 to +3.7 % from it by the seed's spreads.
        [Test]
        public void ItsMotorRunsHotter()
        {
            Damage[,] pairs = DamagePairs.Value;
            Assert.Multiple(() =>
            {
                for (int k = 0; k < Pairs; k++)
                {
                    Damage s = pairs[k, 0], d = pairs[k, 1];
                    string at = $"seed {k + 1}: the damaged rotor's current over the others' mean {F(d.AmpsExcess * 100, "0.00")} % (sound props {F(s.AmpsExcess * 100, "0.00")} %; "
                        + $"over its sound self {F((d.Amps[DamagedCorner] / s.Amps[DamagedCorner] - 1) * 100, "0.00")} %), its winding over theirs {F(d.WindingExcess, "0.00")} °C "
                        + $"(sound {F(s.WindingExcess, "0.00")} °C; over its sound self {F(d.Winding[DamagedCorner] - s.Winding[DamagedCorner], "0.00")} °C) [design: at least +1.5 %, +0.5 °C]";
                    TestContext.WriteLine(at);
                    Assert.That(d.AmpsExcess, Is.GreaterThanOrEqualTo(0.015), at);
                    Assert.That(d.WindingExcess, Is.GreaterThanOrEqualTo(0.5), at);
                }
            });
        }
    }
}
