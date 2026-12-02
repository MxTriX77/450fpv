using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tests;
using Fpv450.Sim.World;

namespace Fpv450.FlightBench
{
    // A flight log's steps timed headless (w3-farmland-ground 2.1, PLT-04): the log's own flight replayed on this core, every
    // step record compared with the log's bit for bit (so every time is the pilot's flight, not a re-flight), and a window of it
    // timed twice. The first pass times the step alone (no timer inside it); the second wraps the world in TimedQuery for the
    // world queries' time in each step (its clock reads cost tens of ns a call, so its step is not the step). The window's
    // p50, p99 and maximum of both, the steps' share over 1 ms, and what the step allocated in it, are printed against PLT-04's
    // 300 µs and 60 µs lines, with the recording host's own step times (the log's end block: the pilot's player for a pilot's
    // log) and this machine's conditions (Power: a shared machine, or this process at idle priority, makes no evidence). The
    // pilot's worst stretch so far is the laid line over the ruin (w9 step budget): the model 100 log 86cdca27 from 19.4 s.
    // A log of an older QueryVersion is replayed with a note: a query answer that changed would show as a diverging record.
    // Both passes fly with the core's phase timer off (FlightCore.Phases null). `--phases` adds a third with it on over the
    // window (r1-measurements 1.04): every record checked again, so the flight replays bit for bit with either setting; each
    // phase's mean, p50, p99 and share of the step; the phases' sum against the step timed around Advance in the same pass
    // (within 1 %); the step's p50 with it on beside the first pass's; and 0 B allocated with it on.
    internal static class ReplayStepCase
    {
        public static bool Run(string path, double fromS, double toS, bool phases = false)
        {
            Console.WriteLine($"flightbench: the timed replay of {Path.GetFileName(path)}, flight seconds {fromS:F1} to {(toS < double.MaxValue ? toS.ToString("F1") : "the end")}; " + Power.Describe());
            if (!Pass(path, fromS, toS, false, null, out long[] steps, out int n, out long allocated, out string note)) return false;
            if (!Pass(path, fromS, toS, true, null, out long[] queries, out int nq, out _, out _)) return false;
            if (n == 0)
            {
                Console.WriteLine("  the window holds no step");
                return false;
            }
            double us = 1e6 / Stopwatch.Frequency;
            Array.Sort(steps, 0, n);
            Array.Sort(queries, 0, nq);
            double p99 = steps[n * 99 / 100] * us, q99 = queries[nq * 99 / 100] * us;
            int over = 0;
            for (int i = 0; i < n; i++) over += steps[i] * us > 1000 ? 1 : 0;
            bool ok = p99 <= 300 && q99 < 60 && allocated == 0;
            Console.WriteLine($"  {note}");
            Console.WriteLine($"  the window's {n} steps: the step p50 {steps[n / 2] * us:F1} µs, p99 {p99:F1} µs, max {steps[n - 1] * us:F1} µs, "
                + $"{100.0 * over / n:F1} % over 1 ms; its world queries p50 {queries[nq / 2] * us:F1} µs, p99 {q99:F1} µs, max {queries[nq - 1] * us:F1} µs; "
                + $"allocated {allocated} B: " + (ok ? "PASS" : "FAIL") + " (PLT-04: the step's p99 ≤ 300 µs, its world queries < 60 µs at p99, 0 B)");
            if (!phases) return ok;
            var timer = new PhaseTimes();
            if (!Pass(path, fromS, toS, false, timer, out long[] on, out int np, out long allocatedOn, out _)) return false;
            double step = 0;
            for (int i = 0; i < np; i++) step += on[i] * us;
            step /= np;
            Array.Sort(on, 0, np);
            double sum = PhaseTable(timer);
            double apart = 100 * Math.Abs(sum - step) / step;
            bool pok = np == n && timer.Steps == np && apart <= 1 && allocatedOn == 0;
            Console.WriteLine($"  the phases' means sum to {sum:F2} µs and the step around Advance in the same pass took {step:F2} µs: {apart:F3} % apart; "
                + $"the step's p50 with the timer on {on[np / 2] * us:F1} µs, off {steps[n / 2] * us:F1} µs; "
                + $"{np} records equal the log's with the timer on, allocated {allocatedOn} B: " + (pok ? "PASS" : "FAIL")
                + " (the phases sum to the step within 1 %, 0 B, bit for bit on and off)");
            return ok && pok;
        }

        /// <summary>A timer's table: each of the step's phases, the line's and the strikes' parts under them, as the mean, p50,
        /// p99 and max µs a step and the mean's share of the step's; returns the step's mean, the phases' sum.</summary>
        internal static double PhaseTable(PhaseTimes timer)
        {
            double sum = 0;
            for (int p = 0; p < PhaseTimes.Rows; p++) sum += timer.Summary((StepPhase)p).MeanUs;
            Console.WriteLine($"  the phases over {timer.Steps} steps, µs a step (the share is of the step's mean, {sum:F1} µs):");
            Console.WriteLine("    phase            |    mean |     p50 |     p99 |      max | share");
            for (int p = 0; p < PhaseTimes.Rows; p++)
            {
                Row((StepPhase)p, "", timer, sum);
                for (int q = PhaseTimes.Rows; q < PhaseTimes.Count; q++)
                    if (p == (int)StepPhase.Line && q <= (int)StepPhase.LineTrail || p == (int)StepPhase.Strikes && q > (int)StepPhase.LineTrail)
                        Row((StepPhase)q, "  ", timer, sum);
            }
            return sum;
        }

        static void Row(StepPhase phase, string indent, PhaseTimes timer, double step)
        {
            PhaseTime t = timer.Summary(phase);
            Console.WriteLine($"    {indent + phase,-16} | {t.MeanUs,7:F1} | {t.P50Us,7:F1} | {t.P99Us,7:F1} | {t.MaxUs,8:F1} | {100 * t.MeanUs / step,5:F1} %");
        }

        // One pass over the log: every step replayed and checked; the window's step times (or, timed, its queries' times).
        // timer: the core's phase timer over the window's steps, or null for none; outside the window it is off either way.
        static bool Pass(string path, double fromS, double toS, bool timed, PhaseTimes timer, out long[] times, out int count, out long allocated, out string note)
        {
            times = Array.Empty<long>();
            count = 0;
            allocated = 0;
            note = null;
            using FlightLogReader log = FlightLogReader.Open(path);
            LogHeader h = log.Header;
            if (h.ModelVersion != LogFormat.ModelVersion)
            {
                Console.WriteLine($"  refused: the log is of model {h.ModelVersion}, this core is model {LogFormat.ModelVersion}");
                return false;
            }
            IWorldQuery map = h.WorldId == "floor" ? FlightWorld.Floor().Query : MapWorld.Load(RangeScenarios.Root, h.WorldId);
            TimedQuery clock = timed ? new TimedQuery(map) : null;
            var world = new FlightWorld(timed ? clock : map, map as MapWorld); // the map's hills for the wind either way (w7-farmland-wind 1.1)
            if (world.ContentHash != h.WorldHash)
            {
                Console.WriteLine($"  refused: the world '{h.WorldId}' differs from the log's");
                return false;
            }
            var problems = new List<string>();
            FlightSetup setup = h.ToSetup(world, problems);
            if (problems.Count > 0)
            {
                Console.WriteLine("  refused: " + problems[0]);
                return false;
            }
            note = $"seed 0x{h.Seed:X16}, model {h.ModelVersion}, world '{h.WorldId}'"
                + (h.QueryVersion != world.QueryVersion ? $", logged at QueryVersion {h.QueryVersion} and replayed at {world.QueryVersion}" : "")
                + $"; recorded on {h.Runtime}, replayed on {LogHeader.CurrentRuntime()}";
            var core = new FlightCore(setup);
            using Fpv450.Sim.Wind.WindField air = core.Wind;
            long first = (long)Math.Round(fromS * 1000), last = toS < double.MaxValue ? (long)Math.Round(toS * 1000) : long.MaxValue;
            times = new long[(int)Math.Max(0, Math.Min(last, 1000000) - first + 1)];
            var replayed = new byte[LogFormat.StepSize];
            long records = 0;
            while (log.Next())
            {
                if (log.Kind != LogFormat.StepBlock) continue;
                LogFormat.DecodeStick(log.Payload, out StickSample stick);
                long next = core.State.Step + 1;
                core.Phases = next >= first && next <= last && count < times.Length ? timer : null;
                long a = AllocProbe.Before(), q = timed ? clock.Ticks : 0, t0 = Stopwatch.GetTimestamp();
                core.Advance(stick);
                long dt = Stopwatch.GetTimestamp() - t0, b = a + AllocProbe.After(a);
                long step = core.State.Step;
                LogFormat.EncodeStep(replayed, core.State, stick, core.Trace);
                if (LogFormat.StepOf(log.Payload) != step || !log.Payload.SequenceEqual(replayed))
                {
                    Console.WriteLine($"  DIVERGED at step {step}: the replayed record differs from the log's");
                    return false;
                }
                records++;
                if (step < first || step > last || count == times.Length) continue;
                times[count++] = timed ? clock.Ticks - q : dt;
                allocated += b - a;
            }
            note += $"; {records} step records equal the log's bit for bit";
            // The flight's own step times as its host measured them (the end block, the whole flight), beside this host's window.
            if (log.Complete && log.End.Times.Count > 0) note += $"; the recording host's: {log.End.Times}";
            return true;
        }
    }
}
