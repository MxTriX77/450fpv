using System;
using System.Threading;
using Fpv450.Sim.World;

namespace Fpv450.Sim.Flight
{
    /// <summary>What a thread the sim uses is for (HostThreads).</summary>
    public enum SimThread
    {
        /// <summary>The flight thread (FlightScheduler): the 1 kHz steps.</summary>
        Flight,

        /// <summary>A batch worker beside the step (WindBatch).</summary>
        Batch,

        /// <summary>The wake grid's worker and its helpers (WakeGridWorker): the rebuilds.</summary>
        WakeGrid,
        WakeGridHelper,

        /// <summary>The app's plants (PlantField): the wind's mean, and a wash grid's.</summary>
        PlantMean,
        PlantWash,
    }

    /// <summary>
    /// The host's one policy for the sim's threads (r2-flight-threads 2.02; PLT-04): how many there are, their priorities, how they
    /// wait (FlightPacing: the spin budgets) and the hook each calls as it starts. The host sets Current before a flight; the
    /// flight's WindField reads it once, as the flight is built, and carries it (WindField.Threads): the flight's batch worker, its
    /// wake grid's threads, its flight thread (a resumed one's too), its plants and its log's host block all take that one, so a log
    /// never names a policy its threads did not fly. The world's folder knows no flight, so it is handed numbers: the wake grid's
    /// worker its helpers and priority (WakeWorker), a map its region caches (MapWorld.RegionCaches, set with Current).
    ///
    /// The policy decides when work is done and by which thread, never what it computes: every count gives the same bits.
    /// Nothing else in the sim core reads the machine's processor count or names a priority (HostThreadsTests).
    /// </summary>
    public sealed class HostThreads
    {
        /// <summary>The most batch workers: the wind's one, until the batch runner of r2-flight-threads 2.03 takes up to three.</summary>
        public const int MaxBatchWorkers = 1;

        /// <summary>The plants' helpers on every machine, a loop each: the wind's mean, and one a wash grid (PlantField).</summary>
        public const int PlantHelpers = 3;

        /// <summary>The policy of this machine: For the logical processors the runtime gives this process (on .NET they follow the
        /// affinity mask the process starts with).</summary>
        public static readonly HostThreads Default = For(Environment.ProcessorCount);

        static HostThreads _current = Default;

        /// <summary>The policy the next flight is built under, and the next map loaded: the host's (null for Default).</summary>
        public static HostThreads Current
        {
            get => Volatile.Read(ref _current);
            set
            {
                HostThreads threads = value ?? Default;
                MapWorld.RegionCaches = threads.RegionCaches;
                Volatile.Write(ref _current, threads);
            }
        }

        /// <summary>
        /// The policy for a machine of so many logical processors, under Spin (the counts are assumed, design 6, to be measured
        /// on such machines; at 12 and up they are those the dev laptop's 16 always had):
        /// - under 4 (not a supported machine): no batch worker and no wake helper
        /// - 4 and 5: no batch worker, 1 wake helper
        /// - 6 to 11: 1 batch worker, 2 wake helpers
        /// - 12 and up: 1 batch worker, 3 wake helpers
        /// </summary>
        public static HostThreads For(int processors) =>
            new HostThreads(processors, processors < 6 ? 0 : 1, processors < 4 ? 0 : processors < 6 ? 1 : processors < 12 ? 2 : 3);

        readonly Action<SimThread> _started;

        /// <summary>A policy of the host's own counts. started: the host's hook (Started), null for none; pacing: null for Spin.</summary>
        public HostThreads(int processors, int batchWorkers, int wakeHelpers, FlightPacing pacing = null, Action<SimThread> started = null)
        {
            if (processors < 1) throw new ArgumentOutOfRangeException(nameof(processors));
            if (batchWorkers < 0 || batchWorkers > MaxBatchWorkers) throw new ArgumentOutOfRangeException(nameof(batchWorkers));
            if (wakeHelpers < 0) throw new ArgumentOutOfRangeException(nameof(wakeHelpers));
            Processors = processors;
            BatchWorkers = batchWorkers;
            WakeHelpers = wakeHelpers;
            Pacing = pacing ?? FlightPacing.Spin;
            _started = started;
        }

        /// <summary>The same counts and hook under another pacing (null for Spin).</summary>
        public HostThreads With(FlightPacing pacing) => new HostThreads(Processors, BatchWorkers, WakeHelpers, pacing, _started);

        /// <summary>The logical processors the policy is for.</summary>
        public readonly int Processors;

        /// <summary>The workers that take the step's batched points beside the flight thread; at 0 it evaluates them all.</summary>
        public readonly int BatchWorkers;

        /// <summary>The threads that share a wake grid's rebuild with its worker; at 0 the worker rebuilds alone.</summary>
        public readonly int WakeHelpers;

        /// <summary>How the flight thread and the batch worker wait, with their spin budgets.</summary>
        public readonly FlightPacing Pacing;

        /// <summary>The region caches a map makes: twice the processors, at least 8, so every thread can query at once.</summary>
        public int RegionCaches => Processors < 4 ? 8 : 2 * Processors;

        /// <summary>The wake grid's worker, started on `first` with the policy's helpers, priority and hook.</summary>
        public WakeGridWorker WakeWorker(WakeGrid first) => new WakeGridWorker(first, WakeHelpers, PriorityOf(SimThread.WakeGrid),
            helper => Started(helper ? SimThread.WakeGridHelper : SimThread.WakeGrid));

        /// <summary>The priority a thread is made with (a wake grid's helpers have its worker's).</summary>
        public ThreadPriority PriorityOf(SimThread thread)
        {
            switch (thread)
            {
                // The batch's points are on the step's path.
                case SimThread.Flight:
                case SimThread.Batch:
                    return ThreadPriority.Highest;
                // Precomputes: they yield to the flight thread whenever they share a core.
                case SimThread.WakeGrid:
                case SimThread.WakeGridHelper:
                case SimThread.PlantMean:
                    return ThreadPriority.BelowNormal;
                // The frame's own: below it, with the machine busy, a tick of about 15 ms of work was held for up to 0.28 s, and the
                // drawn wash fell 0.4 s behind the drone.
                case SimThread.PlantWash:
                    return ThreadPriority.Normal;
                default:
                    throw new ArgumentOutOfRangeException(nameof(thread));
            }
        }

        /// <summary>
        /// Called by the flight thread, each batch worker, the wake grid's worker and each of its helpers, once each, on the
        /// thread itself before its first work: the host's hook, where it may set the thread's core or another priority (none on
        /// Windows; a phone's are the port's). The hook must not throw.
        /// </summary>
        public void Started(SimThread thread) => _started?.Invoke(thread);
    }
}
