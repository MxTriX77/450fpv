using System;
using System.Diagnostics;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // step-budget, "A step's time is split by phase" (r1-measurements 1.04, PLT-04): the core's phase timer (FlightCore.Phases,
    // on by default, null for off) changes no result, its phases hold the whole step, it allocates nothing, and its
    // histogram's bins hold their values. The flights set the timer themselves, so only TheTimerIsOnFromTheCoresBuild reads
    // the default.
    public sealed class PhaseTimesTests
    {
        // A flight's hash as GoldenFlights takes it: every step's record, then its events.
        static ulong Hash(FlightCore core, int steps, Func<int, StickSample> stick)
        {
            var record = new byte[LogFormat.StepSize];
            var e = new byte[LogFormat.EventSize];
            ulong hash = 0xCBF29CE484222325UL;
            for (int k = 0; k < steps; k++)
            {
                StickSample s = stick(k);
                core.Advance(s);
                LogFormat.EncodeStep(record, core.State, s, core.Trace);
                hash = GoldenFlights.Fnv(hash, record, 0, record.Length);
                for (int i = 0; i < core.Events.Count; i++)
                {
                    LogFormat.EncodeEvent(e, core.State.Step, core.Events[i]);
                    hash = GoldenFlights.Fnv(hash, e, 0, e.Length);
                }
            }
            return hash;
        }

        // The powered golden's setup and sticks (GoldenFlights.PoweredSetup, PoweredStick), the timer on or off from the first step.
        static ulong Powered(bool timed, out FlightCore core)
        {
            core = new FlightCore(GoldenFlights.PoweredSetup(RepositoryDrone.Spec()));
            core.Phases = timed ? new PhaseTimes() : null;
            return Hash(core, GoldenFlights.PoweredSteps, GoldenFlights.PoweredStick);
        }

        const int LineSteps = 7000;

        // The line's flight: the tether scenarios' drone on its legs with its line laid and its cuts on, in the Windy wind (so the
        // wind's worker runs) and Severe rain; up 3 m, out at 8 m/s, back at 4 m/s (TetherScenarios.Fly's loop, the core built here).
        static FlightCore Line(bool timed, out Func<int, StickSample> stick)
        {
            FlightSetup setup = TetherScenarios.Setup(RepositoryDrone.Spec(), WindLevel.Windy, RainLevel.SevereThunderstorm, cuts: true);
            var core = new FlightCore(setup);
            core.Phases = timed ? new PhaseTimes() : null;
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            TetherScenarios.Plan plan = TetherScenarios.OutAndBack(TetherScenarios.Stand(setup), 3, 2, 8, 5, 4);
            stick = k =>
            {
                if (k < 20) return new StickSample { HostUs = k * FlightCore.StepUs, Arm = k >= 10 };
                plan(k * FlightCore.Dt, core, pilot);
                return pilot.Sticks(core, k * FlightCore.StepUs);
            };
            return core;
        }

        [Test]
        public void TheTimerIsOnFromTheCoresBuild()
        {
            FlightCore core = Line(true, out _);
            var fresh = new FlightCore(TetherScenarios.Setup(RepositoryDrone.Spec()));
            Assert.That(fresh.Phases, Is.Not.Null, "on by default: the player's flights are timed");
            Assert.That(fresh.Tether.Phases, Is.SameAs(fresh.Phases), "the line marks the core's timer");
            Assert.That(fresh.Strikes.Phases, Is.SameAs(fresh.Phases), "the strikes mark the core's timer");
            core.Phases = null;
            Assert.That(core.Tether.Phases == null && core.Strikes.Phases == null, "off in the line and the strikes too");
        }

        [Test]
        public void ThePoweredGoldenIsTheSameBitsWithTheTimerOnAndOff()
        {
            ulong on = Powered(true, out FlightCore timed);
            ulong off = Powered(false, out FlightCore bare);
            Assert.That(timed.Phases.Steps, Is.EqualTo(GoldenFlights.PoweredSteps), "the timer ran every step");
            Assert.That(bare.Phases, Is.Null, "the timer is off");
            Assert.That(off, Is.EqualTo(on), "every step's record and events");
        }

        [Test]
        public void TheLinesFlightIsTheSameBitsWithTheTimerOnAndOff()
        {
            FlightCore timed = Line(true, out Func<int, StickSample> stick);
            ulong on = Hash(timed, LineSteps, stick);
            FlightCore bare = Line(false, out stick);
            ulong off = Hash(bare, LineSteps, stick);
            Assert.That(timed.Tether.PaidOut, Is.GreaterThan(1), "the line paid out");
            Assert.That(timed.Strikes, Is.Not.Null, "the strikes' parts are marked");
            Assert.That(timed.Rain, Is.Not.Null);
            Assert.That(timed.WindBatch, Is.Not.Null, "the wind's worker runs");
            Assert.That(timed.Phases.Steps, Is.EqualTo(LineSteps), "the timer ran every step");
            Assert.That(bare.Phases, Is.Null, "the timer is off");
            Assert.That(off, Is.EqualTo(on), "every step's record and events");
        }

        // The pinned tether golden (GoldenFlightTests flies it with the timer on, the default), here with the timer switched off
        // after its first step: FlyContact hands out its core only after a step.
        [Test]
        public void TheTetherGoldenKeepsItsPinWithTheTimerSwitchedOffInFlight()
        {
            ulong hash = GoldenFlights.FlyContact(RepositoryDrone.Spec(), out FlightCore core, tether: true, beforeDesign25: false, after: c => c.Phases = null,
                layout: GoldenFlights.GrooveLayout);
            Assert.That(core.Phases, Is.Null, "the timer is off");
            Assert.That(hash, Is.EqualTo(GoldenFlights.TetherHash));
        }

        // Each step timed around Advance against its phases' sum: the phases lie inside the step, and what the step holds beyond
        // them is two clock reads and the timer's own end of step, about 1 µs. On the heavy logged flight that is under the
        // spec's 1 % (flightbench --replay-step --phases checks it there); this flight's step is some 100 µs, so 3 % here
        // (assumed: three times the timer's end, far under any phase a missing mark would lose). By the median step, not the
        // mean: on a shared machine one preemption between the two clocks outweighs every other step's gap.
        [Test]
        public void ThePhasesHoldTheWholeStep()
        {
            const int steps = 3000, unread = 1000; // the first second, the launch, is left out of the medians
            FlightCore core = Line(true, out Func<int, StickSample> stick);
            PhaseTimes phases = core.Phases;
            double us = 1e6 / Stopwatch.Frequency, last = 0;
            var around = new double[steps - unread];
            var beyond = new double[steps - unread];
            for (int k = 0; k < steps; k++)
            {
                StickSample s = stick(k);
                long t0 = Stopwatch.GetTimestamp();
                core.Advance(s);
                long t1 = Stopwatch.GetTimestamp();
                if (k < unread - 1) continue;
                double sum = 0;
                for (int p = 0; p < PhaseTimes.Rows; p++) sum += phases.TotalUs((StepPhase)p);
                if (k >= unread)
                {
                    around[k - unread] = (t1 - t0) * us;
                    beyond[k - unread] = (t1 - t0) * us - (sum - last);
                }
                last = sum;
            }
            double line = 0, strikes = 0;
            for (int p = 0; p < PhaseTimes.Count; p++)
            {
                double total = phases.TotalUs((StepPhase)p);
                if (p >= PhaseTimes.Rows && p <= (int)StepPhase.LineTrail) line += total;
                else if (p > (int)StepPhase.LineTrail) strikes += total;
                PhaseTime t = phases.Summary((StepPhase)p);
                Assert.That(t.Steps, Is.EqualTo(steps), ((StepPhase)p).ToString());
                Assert.That(t.MeanUs * steps, Is.EqualTo(total).Within(1e-6 * total + 1e-9), (StepPhase)p + ": the mean is the total over the steps");
                Assert.That(t.P50Us <= t.P99Us && t.P99Us <= t.MaxUs && t.MeanUs <= t.MaxUs, (StepPhase)p + $": p50 {t.P50Us}, p99 {t.P99Us}, max {t.MaxUs}, mean {t.MeanUs} µs");
            }
            Assert.That(line, Is.EqualTo(phases.TotalUs(StepPhase.Line)).Within(1e-6 * line), "the line's parts hold the line's step");
            Assert.That(strikes, Is.EqualTo(phases.TotalUs(StepPhase.Strikes)).Within(1e-6 * strikes), "the strikes' parts hold the strikes");
            Assert.That(phases.TotalUs(StepPhase.LineSolve) > 0 && phases.TotalUs(StepPhase.Propulsion) > 0 && phases.TotalUs(StepPhase.Passes) > 0, "the parts are marked");
            Array.Sort(around);
            Array.Sort(beyond);
            double step = around[around.Length / 2], gap = beyond[beyond.Length / 2];
            TestContext.Out.WriteLine($"the median step {step:F2} µs around Advance; beyond its phases {gap:F3} µs at the median, {beyond[0]:F3} µs at the least; "
                + $"the line {line / steps:F2} µs a step, the strikes {strikes / steps:F2} µs");
            Assert.That(beyond[0], Is.GreaterThan(-1e-6), "the phases lie inside the step");
            Assert.That(gap, Is.LessThan(0.03 * step), "the phases' sum is the step within 3 %");
        }

        [Test]
        public void TheTimerAllocatesNothingInTheSteps()
        {
            FlightCore core = Line(true, out Func<int, StickSample> stick);
            AllocProbe.Report();
            long allocated = 0;
            for (int k = 0; k < 4000; k++)
            {
                StickSample s = stick(k);
                long before = AllocProbe.Before();
                core.Advance(s);
                if (k >= 2000) allocated += AllocProbe.After(before);
            }
            Assert.That(core.Phases.Steps, Is.EqualTo(4000));
            Assert.That(allocated, Is.Zero, "0 B in the steps with the timer on" + AllocProbe.Report());
        }

        [Test]
        public void ABinHoldsItsValuesWithinAThirtySecond()
        {
            int last = 0;
            for (long t = 0; t < 1L << 32; t += t < 4100 ? 1 : t / 257 + 1)
            {
                int bin = PhaseTimes.BinOf(t);
                Assert.That(bin >= last && bin < PhaseTimes.Bins, $"{t} ticks: bin {bin} after {last}");
                last = bin;
                if (bin == PhaseTimes.Bins - 1) continue; // the top bin reads as the max
                double middle = PhaseTimes.BinMiddle(bin);
                Assert.That(Math.Abs(middle - t) <= t / 32.0, $"{t} ticks: bin {bin}, its middle {middle}");
                if (t < 32) Assert.That(middle == t, $"{t} ticks: one bin a tick");
            }
            Assert.That(PhaseTimes.BinOf((31L << 26) - 1), Is.EqualTo(PhaseTimes.Bins - 2), "the last bin below the top");
            Assert.That(PhaseTimes.BinOf(31L << 26), Is.EqualTo(PhaseTimes.Bins - 1), "the top bin's first value");
            Assert.That(PhaseTimes.BinOf(long.MaxValue), Is.EqualTo(PhaseTimes.Bins - 1), "everything past it");
        }
    }
}
