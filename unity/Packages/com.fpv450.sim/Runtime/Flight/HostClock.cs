using System.Diagnostics;
using System.Globalization;
using System.Threading;

namespace Fpv450.Sim.Flight
{
    /// <summary>
    /// The host's monotonic clock in µs. The FlightScheduler reads it to pace and time the steps, and the step's phase
    /// timer reads it inside a step (PhaseTimes, on Stopwatch): a reading goes to the timers only, never into the state
    /// (PHB-01). The input layer stamps StickSample.HostUs with the same clock on arrival.
    /// </summary>
    public interface IHostClock
    {
        long NowUs();
    }

    /// <summary>The process's Stopwatch (QueryPerformanceCounter on Windows) as µs.</summary>
    public sealed class HostClock : IHostClock
    {
        public static readonly HostClock Instance = new HostClock();

        HostClock()
        {
        }

        public long NowUs() => TicksToUs(Stopwatch.GetTimestamp());

        /// <summary>A Stopwatch timestamp as µs, without overflowing for any uptime.</summary>
        public static long TicksToUs(long ticks)
        {
            long f = Stopwatch.Frequency;
            return ticks / f * 1000000L + ticks % f * 1000000L / f;
        }
    }

    /// <summary>
    /// The host's wait (r2-flight-threads 2.01): how the flight thread gives its core up between two steps, on the host
    /// clock's µs. The host supplies it beside its clock; one thread waits on it at a time.
    /// </summary>
    public interface IHostWait
    {
        /// <summary>The shortest time the host can wait, µs: Wait returns false for less.</summary>
        long LeastUs { get; }

        /// <summary>
        /// Gives the core up for at most about us µs and returns true; returns false at once for less than LeastUs, and the
        /// caller then spins. It may return sooner, so the caller reads its clock again; how much later it may return is
        /// the host's error, which the policy's spin (FlightPacing.SpinUs) is there to cover.
        /// </summary>
        bool Wait(long us);
    }

    /// <summary>
    /// How the sim's threads wait (r2-flight-threads 2.01; PLT-04, INP-04): the flight thread for its next step's host
    /// time (FlightScheduler.Run) and the wind's worker for its next batch (WindBatch). The host's policy: it sets Current
    /// before a flight, and each thread reads it where it is made. Pacing changes when a step runs and never what it
    /// computes: a step's inputs are the state and the stick in force at its host time.
    /// - **Spin**, the default, holds a core for each thread: the flight thread yields until its step is due (it sleeps
    ///   1 ms only while more than 2 ms remain), and the worker spins between batches (it sleeps after 3 ms without one).
    /// - **Park** gives the cores up: the flight thread waits on the host's wait while more than SpinUs and the wait's
    ///   least remain, then spins up to the step's host time; the worker takes a batch's points and waits on its event
    ///   for the next. Asked of a host with no wait, it is Spin.
    /// </summary>
    public sealed class FlightPacing
    {
        /// <summary>The worker's spin for its next batch under Spin, µs (assumed: three steps, so a flight at 1 kHz never
        /// lets it sleep).</summary>
        public const long SpinWorkerUs = 3 * FlightCore.StepUs;

        /// <summary>
        /// Park's spin before a step unless the host gives its own, µs (assumed; tunable): what a wait may return late by
        /// without making its step late. Measured on the Windows wait (FlightSession's): its 90th percentile came 12 to
        /// 74 µs after its median.
        /// </summary>
        public const long DefaultSpinUs = 50;

        public static readonly FlightPacing Spin = new FlightPacing(null, 0, SpinWorkerUs, HostState.Spin);

        static FlightPacing _current = Spin;

        /// <summary>The policy in force: the host sets it before a flight (null for Spin); the flight thread, the wind's
        /// worker and the log's host block read it as the flight is made.</summary>
        public static FlightPacing Current
        {
            get => Volatile.Read(ref _current);
            set => Volatile.Write(ref _current, value ?? Spin);
        }

        /// <summary>Park on the host's wait, spinning the last spinUs before a step; Spin when the host has no wait.</summary>
        public static FlightPacing Park(IHostWait wait, long spinUs = DefaultSpinUs)
        {
            if (wait == null) return Spin;
            if (spinUs < 0) spinUs = 0;
            CultureInfo c = CultureInfo.InvariantCulture;
            return new FlightPacing(wait, spinUs, 0,
                HostState.Park + ", waits from " + wait.LeastUs.ToString(c) + " us, spin " + spinUs.ToString(c) + " us");
        }

        FlightPacing(IHostWait wait, long spinUs, long workerSpinUs, string name)
        {
            Wait = wait;
            SpinUs = spinUs;
            WorkerSpinUs = workerSpinUs;
            Name = name;
        }

        /// <summary>The host's wait under Park; null under Spin.</summary>
        public readonly IHostWait Wait;

        /// <summary>Under Park, the flight thread's spin before a step's host time, µs.</summary>
        public readonly long SpinUs;

        /// <summary>The wind worker's spin for its next batch before it waits on its event, µs: none under Park.</summary>
        public readonly long WorkerSpinUs;

        /// <summary>The policy as the log's host block names it: "spin", or "park" with the wait's least and the spin.</summary>
        public readonly string Name;

        public bool Parks => Wait != null;
    }
}
