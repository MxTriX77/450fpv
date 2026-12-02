using System.Diagnostics;
using System.Globalization;

namespace Fpv450.Sim.Flight
{
    /// <summary>
    /// A flight's step times (p7h-step-budget 1.1, PLT-04): how long each step's FlightCore.Advance took on the host
    /// clock, as the scheduler measured it. Only the log's end block and the player's line read them: timing never
    /// feeds the state.
    /// </summary>
    public struct StepTimeSummary
    {
        /// <summary>Steps timed.</summary>
        public long Count;

        /// <summary>Steps whose advance took longer than a step's 1 ms (FlightCore.StepUs).</summary>
        public long Overruns;

        /// <summary>The nearest-rank percentiles, µs; at most the max.</summary>
        public long P50Us, P99Us, P999Us;

        /// <summary>The slowest step, µs.</summary>
        public long MaxUs;

        public override string ToString()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return Count.ToString(c) + " steps, " + Overruns.ToString(c) + " over 1 ms, p50 " + P50Us.ToString(c) + " us, p99 " + P99Us.ToString(c)
                + " us, p99.9 " + P999Us.ToString(c) + " us, max " + MaxUs.ToString(c) + " us";
        }
    }

    /// <summary>
    /// The scheduler's step timer (p7h-step-budget 1.1): a fixed-bin histogram of each step's advance in µs, its count,
    /// overruns and max. Add allocates nothing; the bins are allocated once. Written on the flight thread; read it (Summary)
    /// once that thread has stopped. Reset starts a new flight.
    /// </summary>
    public sealed class StepTimes
    {
        /// <summary>
        /// The bins are the host clock's µs (HostClock), so a percentile below TopUs is exact; every step from TopUs on
        /// shares the top bin, whose percentile reads as the max. Assumed: ten steps' budgets, 80 KB.
        /// </summary>
        public const int TopUs = 10 * (int)FlightCore.StepUs;

        readonly long[] _bins = new long[TopUs + 1];
        long _count, _overruns, _maxUs;

        /// <summary>One step's advance, µs on the host clock (monotonic, so never negative).</summary>
        public void Add(long us)
        {
            _bins[us < TopUs ? us : TopUs]++;
            _count++;
            if (us > FlightCore.StepUs) _overruns++;
            if (us > _maxUs) _maxUs = us;
        }

        public void Reset()
        {
            System.Array.Clear(_bins, 0, _bins.Length);
            _count = _overruns = _maxUs = 0;
        }

        public StepTimeSummary Summary() => new StepTimeSummary
        {
            Count = _count,
            Overruns = _overruns,
            P50Us = Percentile(500),
            P99Us = Percentile(990),
            P999Us = Percentile(999),
            MaxUs = _maxUs,
        };

        // The nearest-rank percentile in thousandths: the smallest bin that holds at least ceil(count × permille / 1000)
        // steps at or below it; 0 with no steps.
        long Percentile(long permille)
        {
            long rank = (_count * permille + 999) / 1000, seen = 0;
            for (int us = 0; us < TopUs; us++)
            {
                seen += _bins[us];
                if (seen >= rank && seen > 0) return us;
            }
            return _maxUs;
        }
    }

    /// <summary>
    /// A step's phases (r1-measurements 1.04, PLT-04). The first PhaseTimes.Rows are FlightCore.Advance's and hold the whole
    /// step between them; the Line… ones are the parts of Line and hold it between them, and StemsBegin, PartStems and Passes
    /// the parts of Strikes. The code marks the phases that are no sum: Line and Strikes are never marked.
    /// </summary>
    public enum StepPhase
    {
        /// <summary>The fiber line's step (FiberLine.Step) and the core's share around it: the sum of the Line… parts.</summary>
        Line,
        /// <summary>Prop strikes and stems (PropStrikes.Apply): the sum of StemsBegin, PartStems and Passes.</summary>
        Strikes,
        /// <summary>Propulsion and the 4 kHz controller (FlightCore.Propel).</summary>
        Propulsion,
        /// <summary>Contact sweeps (ContactModel.Sense).</summary>
        Sweeps,
        /// <summary>Contact forces (ContactModel.Forces).</summary>
        Forces,
        /// <summary>The wind's frame and posting at the step's start, and its record at the step's end.</summary>
        Wind,
        /// <summary>Drag and rain (FlightCore.Drag, the rain film's fill).</summary>
        Drag,
        /// <summary>The rest: the step's head, the line's force, the modes and the rigid body, loose pieces, shafts, the trace.</summary>
        Rest,

        /// <summary>The core's share of the line (its grounding, the coil's mass, the link) and FiberLine.Step's head.</summary>
        LineCore,
        /// <summary>FiberContacts.Prepare.</summary>
        LinePrepare,
        /// <summary>The ground under the nodes and hubs, one batch.</summary>
        LineGround,
        /// <summary>The rotors' air.</summary>
        LineRotors,
        /// <summary>The nodes' loads: wind and drag.</summary>
        LineLoads,
        /// <summary>FiberContacts.Assign.</summary>
        LineAssign,
        /// <summary>The chain's solve (CableChain.Step).</summary>
        LineSolve,
        /// <summary>FiberContacts.Finish.</summary>
        LineFinish,
        /// <summary>The cuts and the link.</summary>
        LineCuts,
        /// <summary>The coil's rebuild, the trail, the crests, the line's force and its trace.</summary>
        LineTrail,

        /// <summary>The stems' pass begun (PropStrikes.StemsBegin).</summary>
        StemsBegin,
        /// <summary>The stems the parts push (PropStrikes.PartStems).</summary>
        PartStems,
        /// <summary>The rest of the strikes: a crown's leaves, each disc's stems and passes, the resting blades.</summary>
        Passes,
    }

    /// <summary>One phase's time a step over the steps timed, µs on the host clock.</summary>
    public struct PhaseTime
    {
        /// <summary>Steps timed.</summary>
        public long Steps;

        /// <summary>The mean (exact), the nearest-rank percentiles (a bin's middle: within 1/32 of the value) and the max (exact).</summary>
        public double MeanUs, P50Us, P99Us, MaxUs;
    }

    /// <summary>
    /// The step's phase timer (r1-measurements 1.04, PLT-04): how long each phase of each step took on the host clock, as
    /// one fixed-bin histogram a phase, its sum and its max. FlightCore.Advance begins and ends it and marks where a phase
    /// starts; the line's step and the strikes mark their parts. It reads the clock and writes its own counts: timing never
    /// feeds the state, so a flight is the same bit for bit with it on, off (FlightCore.Phases null) or switched between
    /// steps. Nothing in it allocates after its constructor. Written on the flight thread; read it between steps on that
    /// thread, or once that thread has stopped.
    /// </summary>
    public sealed class PhaseTimes
    {
        /// <summary>The phases, and how many of them are Advance's own (the whole step between them).</summary>
        public const int Count = (int)StepPhase.Passes + 1, Rows = (int)StepPhase.Rest + 1;

        /// <summary>
        /// A phase's bins. They are clock ticks (Stopwatch: 100 ns on Windows), read as µs only in Summary: below 2·Sub
        /// ticks one bin a tick, then Sub bins an octave, so a bin is at most 1/16 of its value wide. The top bin holds
        /// everything from 31·2^26 ticks on (208 s at 100 ns; assumed: past any step) and its percentile reads as the max.
        /// 75 KB a flight.
        /// </summary>
        public const int Bins = Sub * 28;

        const int Sub = 16;

        /// <summary>The bin a time of ticks ≥ 0 falls in.</summary>
        public static int BinOf(long ticks)
        {
            int e = 0;
            while (ticks >> e >= 2 * Sub) e++;
            int bin = Sub * e + (int)(ticks >> e);
            return bin < Bins ? bin : Bins - 1;
        }

        /// <summary>The middle of a bin's ticks (the top bin's: of its first 2^26).</summary>
        public static double BinMiddle(int bin)
        {
            int e = bin < 2 * Sub ? 0 : bin / Sub - 1;
            return ((long)(bin - Sub * e) << e) + ((1L << e) - 1) * 0.5;
        }

        readonly long[] _step = new long[Count]; // this step's ticks so far
        readonly long[] _total = new long[Count], _max = new long[Count];
        readonly long[] _bins = new long[Count * Bins];
        long _steps, _last;
        int _phase;

        /// <summary>Steps timed.</summary>
        public long Steps => _steps;

        /// <summary>The phase being timed now (inside a step).</summary>
        public StepPhase Current => (StepPhase)_phase;

        /// <summary>A step starts, in its Rest.</summary>
        public void Begin()
        {
            _phase = (int)StepPhase.Rest;
            _last = Stopwatch.GetTimestamp();
        }

        /// <summary>The phase so far ends here and next starts: one clock read.</summary>
        public void Mark(StepPhase next)
        {
            long now = Stopwatch.GetTimestamp();
            _step[_phase] += now - _last;
            _last = now;
            _phase = (int)next;
        }

        /// <summary>The step ends: its parts sum into Line and Strikes, and every phase's time goes to its histogram.</summary>
        public void End()
        {
            Mark(StepPhase.Rest);
            for (int p = Rows; p < Count; p++) _step[p <= (int)StepPhase.LineTrail ? (int)StepPhase.Line : (int)StepPhase.Strikes] += _step[p];
            for (int p = 0; p < Count; p++)
            {
                long t = _step[p];
                _step[p] = 0;
                _total[p] += t;
                if (t > _max[p]) _max[p] = t;
                _bins[p * Bins + BinOf(t)]++;
            }
            _steps++;
        }

        /// <summary>A phase's time over the steps so far, µs.</summary>
        public double TotalUs(StepPhase phase) => _total[(int)phase] * (1e6 / Stopwatch.Frequency);

        public PhaseTime Summary(StepPhase phase)
        {
            int p = (int)phase;
            double us = 1e6 / Stopwatch.Frequency;
            return new PhaseTime
            {
                Steps = _steps,
                MeanUs = _steps > 0 ? _total[p] * us / _steps : 0,
                P50Us = Percentile(p, 500) * us,
                P99Us = Percentile(p, 990) * us,
                MaxUs = _max[p] * us,
            };
        }

        // The nearest-rank percentile in thousandths, ticks: the middle of the smallest bin that holds at least
        // ceil(steps × permille / 1000) steps at or below it, at most the max; 0 with no steps.
        double Percentile(int p, long permille)
        {
            long rank = (_steps * permille + 999) / 1000, seen = 0;
            for (int bin = 0; bin < Bins - 1; bin++)
            {
                seen += _bins[p * Bins + bin];
                if (seen < rank || seen == 0) continue;
                double middle = BinMiddle(bin);
                return middle < _max[p] ? middle : _max[p];
            }
            return _max[p];
        }
    }
}
