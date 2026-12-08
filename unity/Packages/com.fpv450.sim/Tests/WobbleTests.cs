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
    // One test a scenario, its numbers the spec's. 1.4 flew the design's hand numbers and eight missed; 1.4b corrected each in
    // the design with its cause and re-pinned the bound on the flown band (design 8, 11, 12; docs/reference-notes/loop-margins.md
    // §5–§6). Nothing here or in the loop is tuned to a number (the loop is the builder's; which loop the sim flies, D-TBD-2, is
    // decided against the clips in 1.5).
    // Seed sets (D-053's rule, a false failure under 1 % on a fresh set): each statistical bound's rate on a fresh set is noted
    // above it, from fresh flights on model 113 (punches 1–1000, descents 1–400, hovers 41–1040, damaged pairs 1–40), with the
    // known-wrong or the mutation that fails it. The flights are shared between the tests (one cell each).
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
        static readonly Lazy<Measure[]> Alike = new Lazy<Measure[]>(() => Fly(Punches, s => Punch(Setup(Spec, 0.8, s, PitchFliesRollsLoop(Spec, 0.8)))));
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

        // Two cells' RMS over their seeds, the second's over the first's (the damaged pairs' band read on the cell).
        static double PooledRatio(double[] over, double[] of) => Math.Sqrt(over.Sum(v => v * v) / of.Sum(v => v * v));

        // ------------------------------------------------------------------------------------------- the map (gyro-sensor, 4)

        // The punch state's peak: 1.1's map (LoopScenario) with 1.2's sensor in place of model 112's ramp (BoardLoop).
        // Flown on model 113: 7.46 at 8.51 Hz (gain margin 2.59 dB). The design's hand 6.0 ± 1.0 missed by two causes (1.4b,
        // design 12): the base, model 112's ramp map at this state, reads 6.99 at 8.54 Hz against the hand's 5.3 (1.1's bench:
        // its margin 0.5 dB under the hand's, made large by a margin of 2.8 dB); and the sensor adds 6.7 %, not 13 %: its chain
        // is 0.952 ms, and the ramp it replaces lags the board's own-instant reading by 0.750 ms, not the hand's net 0.63 ms (the
        // sub-steps' 0.125 ms lead is the board's predictor's too), so the board reads 0.20 ms after the ramp, not 0.35 ms:
        // 0.6° at the 8.1 Hz crossover. Deterministic: no seeds. The known-wrong, the ideal gyro, reads 5.66: under the band
        // (the next test).
        [Test]
        public void ThePunchStatesPeakIsSevenAndAHalfOnTheSensor()
        {
            LoopScenario.Margins board = PunchMap(Spec, new GyroSpec(), BuildersNumbers);
            string at = "the board's gyro at the punch's state: " + board + " [7.5 ± 1.0 at 8–10.5 Hz; the design's hand 6.0]";
            TestContext.WriteLine(at);
            Clauses.All(clause =>
            {
                clause.That(board.Peak, Is.InRange(6.5, 8.5), at);
                clause.That(board.PeakHz, Is.InRange(8.0, 10.5), at);
            });
        }

        // The ideal gyro fails it: flown, 5.66 at 8.63 Hz, 0.759 of the board's (the hand's 0.73 held; its 4.4 and 6.0 both
        // moved with the base, above), under the scenario's lower edge, 6.5. The chain's 0.952 ms is 2.9° at 8.5 Hz. Were the
        // chain gone from the board's reading (the mutation: the board read as the ideal), the ratio would be 1.000.
        [Test]
        public void TheIdealGyroFailsThePunchStatesPeak()
        {
            LoopScenario.Margins board = PunchMap(Spec, new GyroSpec(), BuildersNumbers), ideal = PunchMap(Spec, Ideal, BuildersNumbers);
            double ratio = ideal.Peak / board.Peak;
            string at = $"the ideal gyro: {ideal}; {F(ratio, "0.000")} of the board's {F(board.Peak, "0.00")} [0.76 ± 0.05, under 6.5; the design's hand 0.73, 4.4]";
            TestContext.WriteLine(at);
            Clauses.All(clause =>
            {
                clause.That(ratio, Is.InRange(0.71, 0.81), at);
                clause.That(ideal.Peak, Is.LessThan(6.5), "the known-wrong must fail the scenario: " + at);
            });
        }

        // ------------------------------------------------------------------------------- the PID wobble (rate-loop-margins, 3)

        // Heavy and gentle does not wobble: 3 kg, 60 s in Calm, 40 seeds. Flown: 0.0256–0.0319° (median 0.0288, design
        // 0.03); on the fresh seeds 41–1040 0.0329° at most, so 0.05° on every seed holds with room. No D-108 field on seeds
        // 1–40 (the closest seed's peak 0.92 of its threshold), but "no field on every seed" is not a rate D-053 can size: on
        // seeds 41–1040 a field shows on 14 of 1000 (peaks up to 1.13 of the threshold), so a fresh 40 shows none only about
        // half the time. The cause (1.4b, design 8): D-108's margin is the largest peak of 10 000 null 3 s windows (about 150
        // fields, 0–2 kg); a 60 s hover reads twenty of them against the same threshold (0.2 % by that alone), and the 3 kg
        // hover's own statistics, outside D-108's calibration, the rest. Restated: at most 4 of 40 seeds show a field. A
        // fresh 40 fails it 0.02 % of the time at the flown 1.4 % and 0.17 % at its upper 95 % bound, 2.2 %. Of the 25
        // disjoint 40-seed sets of 41–1040, 13 show none, 10 one and 2 two.
        // The mutation that must fail it, the same hover at a thin margin (the numbers × ArrestGain: 0.4 dB of its 7.9):
        // 0.052–0.064° on 40 of 40 seeds (1–40), every one over the roll bound; it shows a field on only 3 of them, since D-108
        // reads an excess over the flight's own floor, so the roll clause is what catches a wobbling heavy hover.
        [Test]
        public void HeavyAndGentleDoesNotWobble()
        {
            Measure[] runs = Fly(Hovers, s => Hover(CalmSetup(Spec, 3, s), 60));
            double[] roll = runs.Select(m => m.Roll).ToArray();
            double closest = runs.Max(m => m.FieldPeak / m.Threshold);
            int showing = runs.Count(m => m.Fields > 0);
            string at = $"3 kg, 60 s, {Hovers} seeds: roll 6–14 Hz {Spread(roll)}°; fields on {showing}; the closest seed's field peak "
                + $"{F(closest, "0.00")} of its threshold [under 0.05° on every seed, a field on at most 4; the design's hand 0.03°, no field]";
            TestContext.WriteLine(at);
            Clauses.All(clause =>
            {
                clause.That(roll.Max(), Is.LessThan(0.05), at);
                clause.That(showing, Is.LessThanOrEqualTo(4), at);
            });
        }

        // Light, fresh and hard wobbles on the builder's loop (× 1.34), 200 seeds. Flown on model 113:
        // - the seeds' mean spectrum peaks at 9.4 Hz (8.31 °/s against a 4–6 Hz level of 0.80);
        // - at least 0.10° on 118 of 200 (median 0.108°); on punches 1–1000 the rate is 0.65, and a fresh 200 drawn from them
        //   reaches it on at least 112 at its 0.5 % (fewer than 100 never in 20 000 draws);
        // - at most 0.255° (3.5° nowhere near; 0.315° at most on 1000);
        // - roll over pitch on the median seed 1.32 (1.36–1.43 on the other four 200-seed sets of 1–1000), not the design's
        //   1.5. 1.4b separated the cause: roll's lead is smaller, not still building. The design's 1.5 read the frozen map at
        //   full throttle with no inflow, where roll's mode is barely damped (ζ 0.0015) against pitch's 0.046. Flown, the punch
        //   climbs (3.4 m/s at 0.25 s, 13 m/s at 1 s) and the inflow takes loop gain from both axes: on the frozen loop at the
        //   flown climb roll's ζ is 0.010 / 0.018 / 0.031 at 0.25 / 0.5 / 1 s and pitch's 0.054 / 0.063 / 0.076. Roll's band
        //   is level over the first two half seconds (0.126°, 0.126° on the cell) and falls after (0.084° from 1.0 to 1.5 s),
        //   and over a hold of 1.5, 2 or 3 s the lead is 1.41, 1.40, 1.39: it never reaches 1.5. A resonance under the same
        //   broadband torque goes as 1/√(ζ·f³): √(0.076/0.031)·(8.74/9.34)^1.5 = 1.40.
        //   The bound, 1.2: drawn from 1–1000, a fresh 200's median falls under it 0.03 % of the time (1.26 at its 1 %). The
        //   mutation, pitch flying roll's loop, gives 0.99 (TheKnownWrongsFailThePunch).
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
                + $"the median seed's {F(ratio, "0.00")} [a peak at 8.5–11 Hz, 0.10° on at least half, none above 3.5°, roll at least 1.2 × pitch; the design's hand 1.5]";
            TestContext.WriteLine(at);
            Clauses.All(clause =>
            {
                clause.That(PeaksIn(spectrum, 8.5, 11), Is.True, at);
                clause.That(reach, Is.GreaterThanOrEqualTo(Punches / 2), at);
                clause.That(above, Is.EqualTo(0), at);
                clause.That(ratio, Is.GreaterThanOrEqualTo(1.2), at);
            });
        }

        // On the numbers as flown the same punch is smaller. Flown: the median 0.0783° against the builder's loop's 0.1081°,
        // 0.724 (0.67–0.72 on the other four 200-seed sets of 1–1000; 0.71 on all 1000), not the design's at most 0.7. The
        // design's 0.10° against "0.2° and more" took the builder's loop as thin through the hold as at no inflow; flown, the
        // climb thickens both loops (above), and the ratio is the two loops' at the climb: on the frozen loop at 1 s roll's ζ is
        // 0.113 on the numbers against 0.031 on the loop. The numbers' punch is the design's 0.08–0.10°; the loop's is at the
        // bottom of the design's 0.1–0.5°.
        // The bound, 0.8: drawn from 1–1000, a fresh 200's ratio passes 0.762 at its 99 % and 0.784 at its 99.9 % (over 0.8
        // never in 20 000 draws). Were the loop's gain no matter (the same tune on both cells), the ratio would be 1.
        [Test]
        public void OnTheNumbersAsFlownTheSamePunchIsSmaller()
        {
            double numbers = Median(Numbers.Value.Select(m => m.Roll).ToArray()), loop = Median(Loop.Value.Select(m => m.Roll).ToArray());
            string at = $"the median roll 6–14 Hz: the builder's numbers {F(numbers, "0.0000")}°, the builder's loop {F(loop, "0.0000")}°, "
                + $"{F(numbers / loop, "0.000")} [at most 0.8; the design's hand 0.7, 0.10° against 0.2° and more]";
            TestContext.WriteLine(at);
            Assert.That(numbers / loop, Is.LessThanOrEqualTo(0.8), at);
        }

        // The known-wrongs fail it. Flown: with no gyro or D-term filter the mean spectrum's 8.5–11 Hz peak is 0.93 °/s against
        // a 4–6 Hz level of 0.62 (twice it 1.23): no peak; with 3 kg, 0 of 200 reach 0.10° (at most 0.085°); with pitch
        // flying roll's loop (PitchFliesRollsLoop), roll over pitch on the median seed is 0.99 (1.4b), under the 1.2 roll's lead
        // must reach.
        [Test]
        public void TheKnownWrongsFailThePunch()
        {
            double[] bare = MeanSpectrum(Bare.Value);
            int heavy = Heavy.Value.Count(m => m.Roll >= 0.10);
            double alike = Median(Alike.Value.Select(m => m.Roll / m.Pitch).ToArray());
            string at = $"no filter chain: the 8.5–11 Hz peak {F(PeakOf(bare, 8.5, 11).Amplitude, "0.000")} °/s against its 4–6 Hz level {F(LevelOf(bare, 4, 6), "0.000")}; "
                + $"3 kg: at 0.10° or more on {heavy} of {Punches}; pitch flying roll's loop: roll over pitch, the median seed's {F(alike, "0.00")}";
            TestContext.WriteLine(at);
            Clauses.All(clause =>
            {
                clause.That(PeaksIn(bare, 8.5, 11), Is.False, "no filters must have no peak: " + at);
                clause.That(heavy, Is.LessThan(Punches / 2), "3 kg must reach 0.10° on fewer than half: " + at);
                clause.That(alike, Is.LessThan(1.2), "pitch on roll's loop must take roll's lead: " + at);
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
            Clauses.All(clause =>
            {
                clause.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
                clause.That(m.Roll, Is.GreaterThanOrEqualTo(0.10), at);
                clause.That(fromSignal, Is.EqualTo(m.Roll).Within(1e-12), at);
                clause.That(Math.Abs(fromPose / fromSignal - 1), Is.LessThan(1e-5), at);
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
            Clauses.All(clause =>
            {
                clause.That(PeaksIn(spectrum, 8, 11), Is.True, at);
                clause.That(ratio, Is.InRange(1.09, 1.25), at);
            });
        }

        // The descent wallows on every axis: 25 % mixer throttle, 0.8 kg, 40 seeds, measured 1.0–2.6 s after the cut, in the
        // ring (latched 91–100 % of the window). Read on the cell: each axis's RMS over the seeds, "both move" as D-108's
        // visible turn (0.088°). Flown: 3–8 Hz roll 0.138° and pitch 0.135° on the cell, within a factor of 2 of each other
        // (and on 37 of 40 seeds alone; the cell's ratio 0.88–1.20 at its 0.5 % and 99.5 % over descents 1–400); the mean roll
        // rate spectrum peaks at 3.8 Hz on seeds 1–40, 4.8 Hz over 1–400 (the seeds' own peaks 2.7–6.6 Hz at their 5 % and
        // 95 %, median 4.6). The design's 4–7 Hz took the loop's own peak (5.6 Hz); the rate under the ring's torque peaks
        // lower, since the body integrates the torque: |1/(1 + L)|/f on the descent's map peaks at 4.6–4.8 Hz for the ring's
        // first-order corner anywhere from 8 Hz up. Seeds 1–40 sit at the 1 % of a 40-seed cell's peak (1.4b, design 12).
        // The band, 3–6 Hz: a fresh 40 drawn from 1–400 peaks at 3.5–5.8 Hz (3.7 and 5.4 at its 0.5 % and 99.5 %; outside the
        // band never in 5000 draws). The known-wrongs: the descent at the arrest's loop gain (the numbers × ArrestGain) peaks
        // at 8.6 Hz; with no ring roll and pitch are 0.045° and 0.044°, under the visible line.
        [Test]
        public void TheDescentWallowsOnEveryAxis()
        {
            Measure[] runs = Fly(Descents, s => Descent(Setup(Spec, 0.8, s, BuildersNumbers)));
            Measure[] fast = Fly(Descents, s => Descent(Setup(Spec, 0.8, s, LoopScenario.Scaled(BuildersNumbers, ArrestGain))));
            Measure[] ringless = Fly(Descents, s =>
            {
                FlightSetup setup = Setup(Spec, 0.8, s, BuildersNumbers);
                setup.VortexRing = null;
                return Descent(setup);
            });
            double[] roll = runs.Select(m => BandRms(m.RollY, 3, 8, true)).ToArray(), pitch = runs.Select(m => BandRms(m.PitchY, 3, 8, true)).ToArray();
            double r = Pooled(roll), p = Pooled(pitch);
            double ringlessMoves = Math.Min(Pooled(ringless.Select(m => BandRms(m.RollY, 3, 8, true)).ToArray()), Pooled(ringless.Select(m => BandRms(m.PitchY, 3, 8, true)).ToArray()));
            int within = roll.Zip(pitch, (a, b) => a / b).Count(x => x >= 0.5 && x <= 2);
            (double hz, double peak) = PeakOf(MeanSpectrum(runs));
            double fastHz = PeakOf(MeanSpectrum(fast)).Hz;
            string at = $"the descent, {Descents} seeds, in the ring {Spread(runs.Select(m => m.InRing).ToArray(), "0.00")}: 3–8 Hz roll {F(r, "0.000")}°, pitch {F(p, "0.000")}° "
                + $"(within a factor of 2 on {within} seeds alone); the mean roll rate spectrum's peak {F(hz, "0.0")} Hz ({F(peak, "0.000")} °/s) [both move, "
                + $"within a factor of 2, a peak at 3–6 Hz; the design's hand 4–7 Hz]; known-wrongs: at the arrest's loop gain the peak {F(fastHz, "0.0")} Hz, "
                + $"with no ring the lesser axis {F(ringlessMoves, "0.000")}°";
            TestContext.WriteLine(at);
            Clauses.All(clause =>
            {
                clause.That(Math.Min(r, p), Is.GreaterThanOrEqualTo(ShakeScenario.Visible), at);
                clause.That(r / p, Is.InRange(0.5, 2.0), at);
                clause.That(hz, Is.InRange(3.0, 6.0), at);
                clause.That(fastHz, Is.GreaterThan(6.0), "the descent at the arrest's gain must peak above the band: " + at);
                clause.That(ringlessMoves, Is.LessThan(ShakeScenario.Visible), "with no ring the descent must not wallow: " + at);
            });
        }

        // ------------------------------------------------------------------------------------ the damaged prop (gyro-sensor, 3)

        // The pairs: DamageScenario's 300 m of still air, 1 kg, a full pack, the rear-right prop's one blade 12.7 mm short
        // against sound props on seeds 1–4. A claim on a level is every pair's; a ratio of two bands whose sound floor varies
        // between seeds (yaw, the descent's D term) is read on the cell, the four pairs' RMS over the four sound drones'.
        // Rates on a fresh four from pairs 1–40 (1.4b), with a log-normal fit to the forty where its tail is the heavier.
        // Each claim's known-wrong is the sound drone itself: against itself every ratio is 1 and every difference 0.

        // The gyro reads it. Flown, 100–250 Hz: roll × 16.6–26.4 on pairs 1–4 (× 16.6–50.1 on 1–40, design 13); every pair
        // at least × 5 fails a fresh four about 4e-9 of the time (the fit). Yaw × 2.1–4.2 (× 1.6–9.1 on 1–40), 3.09 on the
        // cell of 1–4, not the design's × 40. The causes (1.4b, design 11): the sound drone's floor is the frame's own vibration
        // (0.04–0.17 °/s on yaw over 1–40; with the airframe's modes off 0.02–0.03, and the sensor's noise off barely moves it),
        // not the sensor's noise in the band (0.036 °/s) the design divided by, and it varies four times between seeds; and the
        // damaged rotor's in-plane pull reaches the body's yaw through the arms' in-plane bend (ArmFlex, 88 Hz) at about 0.15
        // of it, not the design's 0.7 (0.27–0.46 °/s flown; with the arms rigid in-plane 2.2). The cell at least × 1.5: a fresh
        // four's falls under it never in 200 000 draws from 1–40 and 0.07 % of the time on the fit (× 2.1 at the draws' 0.1 %).
        [Test]
        public void TheGyroReadsADamagedProp()
        {
            Damage[,] pairs = DamagePairs.Value;
            double[] soundYaw = new double[Pairs], damagedYaw = new double[Pairs];
            for (int k = 0; k < Pairs; k++)
            {
                soundYaw[k] = pairs[k, 0].GyroYaw;
                damagedYaw[k] = pairs[k, 1].GyroYaw;
            }
            double yaw = PooledRatio(damagedYaw, soundYaw);
            Clauses.All(clause =>
            {
                for (int k = 0; k < Pairs; k++)
                {
                    Damage s = pairs[k, 0], d = pairs[k, 1];
                    string at = $"seed {k + 1}: 100–250 Hz roll {F(s.GyroRoll, "0.0000")} → {F(d.GyroRoll, "0.0000")} °/s (× {F(d.GyroRoll / s.GyroRoll, "0.0")}), "
                        + $"yaw {F(s.GyroYaw, "0.0000")} → {F(d.GyroYaw, "0.0000")} °/s (× {F(d.GyroYaw / s.GyroYaw, "0.0")}) [roll at least × 5 on every pair]";
                    TestContext.WriteLine(at);
                    clause.That(d.GyroRoll / s.GyroRoll, Is.GreaterThanOrEqualTo(5), at);
                }
                string cell = $"the yaw's 100–250 Hz over the {Pairs} pairs × {F(yaw, "0.00")} [at least × 1.5; the design's hand × 40, at least × 15]";
                TestContext.WriteLine(cell);
                clause.That(yaw, Is.GreaterThanOrEqualTo(1.5), cell);
            });
        }

        // The D term carries a line, not work. Flown: in the hover 0.00007–0.00025 unit at the rotor's 148–149 Hz (at most
        // 0.00037 on 1–40; design under 0.01). In the descent at 15 % 0.022–0.034 unit against the sound drone's
        // 0.0015–0.0052, × 6.5–14.8 a pair and 8.7 on the cell of 1–4 (6.5 on the cell of 1–40), not the design's × 137
        // (at least × 30). The causes (1.4b, design 11): at 15 % the drone falls through its ring into the windmill state
        // (18 m/s, in the ring 5 % of the window), whose broadband buffeting is the sound drone's floor at the rotor's
        // 64–67 Hz: 0.0002–0.013 unit over 1–40, 0.4–22 times the design's 0.0006 and spread sixty-fold between seeds; and the
        // damaged line is 0.016–0.042, under the design's 0.08. The cell at least × 2: a fresh four's falls under it never in
        // 200 000 draws from 1–40 and 0.5 % of the time on the fit (× 3.1 at the draws' 0.1 %). Under 0.5 unit on every pair:
        // the damaged line's largest on 1–40 is 0.042.
        [Test]
        public void TheDTermCarriesALineNotWork()
        {
            Damage[,] pairs = DamagePairs.Value;
            double[] soundDescent = new double[Pairs], damagedDescent = new double[Pairs];
            for (int k = 0; k < Pairs; k++)
            {
                soundDescent[k] = pairs[k, 0].DDescent;
                damagedDescent[k] = pairs[k, 1].DDescent;
            }
            double line = PooledRatio(damagedDescent, soundDescent);
            Clauses.All(clause =>
            {
                for (int k = 0; k < Pairs; k++)
                {
                    Damage s = pairs[k, 0], d = pairs[k, 1];
                    string at = $"seed {k + 1}: the roll D term at the rotor's frequency: hover {F(d.DHover, "0.00000")} unit at {F(d.HoverHz, "0.0")} Hz; descent "
                        + $"{F(s.DDescent, "0.00000")} → {F(d.DDescent, "0.00000")} (× {F(d.DDescent / s.DDescent, "0.0")}) at {F(d.DescentHz, "0.0")} Hz, "
                        + $"{F(d.DescentSink, "0.0")} m/s, in the ring {F(d.DescentInRing, "0.00")} [under 0.01 in the hover and 0.5 in the descent on every pair]";
                    TestContext.WriteLine(at);
                    clause.That(d.DHover, Is.LessThan(0.01), at);
                    clause.That(d.DDescent, Is.LessThan(0.5), at);
                }
                string cell = $"the descent's line over the {Pairs} pairs × {F(line, "0.0")} [at least × 2; the design's hand × 137, at least × 30]";
                TestContext.WriteLine(cell);
                clause.That(line, Is.GreaterThanOrEqualTo(2), cell);
            });
        }

        // Its motor turns faster and runs cooler: the design's "runs hotter" reversed by the blades' own law (1.4b, design 11).
        // The trimmed rotor keeps 0.932 of its thrust and 0.907 of its torque (DamagedRotor's BET), so at the thrust it must
        // make up it turns 3.6 % faster at 2.7 % less torque; the yaw loop's trim of that lost torque turns it a little faster
        // still, and its current falls by the torque's share of it. Flown against the same seed's sound drone (its own rear-right
        // motor; the others' mean is a poor reference, on sound props the rear-right motor sits −4.3 to +3.7 % from it by the
        // seed's spreads): +4.0 to +4.15 % faster, 2.05–2.11 % less current, 0.58–0.80 °C cooler after 120 s on pairs 1–40
        // (on a fresh four the bounds' rates are under 1e-12: the spreads are 0.04 %, 0.01 % and 0.05 °C). The mutation, its
        // torque ratio set to its thrust ratio (the design's reading), turns it 3.6–3.8 % faster at 0.08–0.20 % less current
        // and −0.01 to +0.03 °C: it fails the current and the winding.
        [Test]
        public void ItsMotorTurnsFasterAndRunsCooler()
        {
            Damage[,] pairs = DamagePairs.Value;
            Clauses.All(clause =>
            {
                for (int k = 0; k < Pairs; k++)
                {
                    Damage s = pairs[k, 0], d = pairs[k, 1];
                    double faster = d.HoverHz / s.HoverHz - 1, amps = d.Amps[DamagedCorner] / s.Amps[DamagedCorner] - 1;
                    double cooler = d.Winding[DamagedCorner] - s.Winding[DamagedCorner];
                    string at = $"seed {k + 1}: the damaged rotor against its sound self: {F(s.HoverHz, "0.0")} → {F(d.HoverHz, "0.0")} Hz ({F(faster * 100, "+0.00;-0.00")} %), "
                        + $"{F(s.Amps[DamagedCorner], "0.000")} → {F(d.Amps[DamagedCorner], "0.000")} A ({F(amps * 100, "+0.00;-0.00")} %), its winding {F(cooler, "+0.00;-0.00")} °C "
                        + $"(over the others' mean {F(d.AmpsExcess * 100, "+0.00;-0.00")} %, {F(d.WindingExcess, "+0.00;-0.00")} °C) [at least 2 % faster, 1 % less current, "
                        + "0.3 °C cooler; the design's hand: at least +1.5 % and +0.5 °C over the others]";
                    TestContext.WriteLine(at);
                    clause.That(faster, Is.GreaterThanOrEqualTo(0.02), at);
                    clause.That(amps, Is.LessThanOrEqualTo(-0.01), at);
                    clause.That(cooler, Is.LessThanOrEqualTo(-0.3), at);
                }
            });
        }
    }
}
