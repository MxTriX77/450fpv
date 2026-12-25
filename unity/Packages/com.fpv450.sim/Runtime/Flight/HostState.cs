using System;

namespace Fpv450.Sim.Flight
{
    /// <summary>Where the host's power comes from: AC, the only budget evidence on a laptop (PLT-07), or a battery.</summary>
    public enum PowerSource : byte { Unknown = 0, Ac = 1, Battery = 2 }

    /// <summary>
    /// The machine's state around a flight (r1-measurements 1.07; PLT-07, the physics audit's P0, P7 and P8, the mobile audit's
    /// MOB-2): the readings a host takes (its power, its CPU's clock, this process's share of the machine, the flight thread's
    /// own time, the app's helper threads) and what the core runs the flight with (its pacing, its workers). The log holds it
    /// twice: in the header as the flight starts (LogHeader.Host) and in the close block as the log closes (LogClose.Host).
    /// It never feeds the flight's state, and a replay ignores it.
    ///
    /// Machine state only (LOG-05): never a machine name, user name, path or serial. A host gives its texts from fixed lists
    /// (the OS's own plan names; a plan the user named reads "custom"), and the log withholds any text that holds a path's
    /// separator or the machine's or the user's name (Clean).
    ///
    /// A host that reports nothing leaves the stated defaults: every reading unknown ("unknown", or −1), beside the core's
    /// own values (Of).
    /// </summary>
    public sealed class HostState
    {
        /// <summary>A text the host did not report.</summary>
        public const string Unknown = "unknown";

        /// <summary>A text the log would not hold (Clean).</summary>
        public const string Withheld = "withheld";

        /// <summary>The flight thread's wait for its next step in FlightScheduler.Run, the default policy (FlightPacing.Spin): it
        /// sleeps 1 ms while more than 2 ms remain and yields otherwise (the mobile audit's Spin).</summary>
        public const string Spin = "spin";

        /// <summary>The first word of the other policy's name (FlightPacing.Park), which goes on with the host's wait and the spin.</summary>
        public const string Park = "park";

        /// <summary>The longest text the log holds.</summary>
        public const int MaxText = 64;

        public PowerSource Power;

        /// <summary>The OS's power plan and power mode, by name. The mode's OS call waits up to 0.4 s, so the app reads them on a
        /// thread of their own at each change the OS reports: the readings in force since the last change, as of the last
        /// read, which finishes within about 0.4 s of a change; else unknown (HostReadings.PowerWatch).</summary>
        public string PowerPlan = Unknown, PowerMode = Unknown;

        /// <summary>The CPU's clock as read and its maximum, MHz (the fastest core's); −1 unknown.</summary>
        public int CpuMhz = -1, CpuMaxMhz = -1;

        /// <summary>This process's priority class, by name.</summary>
        public string Priority = Unknown;

        /// <summary>The machine's logical processors, all of them, the host's (on Windows GetActiveProcessorCount of every group);
        /// and the logical processors the flight's thread policy is for, the core's (HostThreads.Processors: by default those the
        /// runtime gives this process, which on .NET follow its affinity mask); −1 unknown. A process held to part of the machine,
        /// or a policy for a smaller one, shows as the second under the first.</summary>
        public int MachineProcessors = -1, UsableProcessors = -1;

        /// <summary>The flight thread's own CPU time and its time alive, µs, summed over the flight's threads (one a pause);
        /// −1 unknown. Their ratio tells a thread that ran slowly (near 1) from one that was not running (well under 1). Read at
        /// the close; −1 in the header.</summary>
        public long FlightThreadCpuUs = -1, FlightThreadWallUs = -1;

        /// <summary>How the flight thread waits for its next step (FlightPacing.Name: Spin, or Park with its wait and spin), the
        /// policy the flight carries (WindField.Threads), the core's.</summary>
        public string Pacing = Unknown;

        /// <summary>The threads beside the flight thread: the wind's batch worker and the wake grid's worker with its helpers,
        /// the core's; the app's plant helpers, the host's; −1 unknown.</summary>
        public int WindWorkers = -1, WakeThreads = -1, PlantThreads = -1;

        /// <summary>Whether the host reported any of its readings (the core's own values aside).</summary>
        public bool Reported => Power != PowerSource.Unknown || PowerPlan != Unknown || PowerMode != Unknown || CpuMhz >= 0 || CpuMaxMhz >= 0
            || Priority != Unknown || MachineProcessors >= 0 || FlightThreadCpuUs >= 0 || FlightThreadWallUs >= 0 || PlantThreads >= 0;

        /// <summary>The core's own values for a flight, every host reading unknown: what LogHeader.For starts from.</summary>
        public static HostState Of(FlightCore core) => new HostState
        {
            UsableProcessors = core.Wind.Threads.Processors,
            Pacing = core.Wind.Threads.Pacing.Name,
            WindWorkers = core.WindBatch != null ? core.WindBatch.Workers : 0,
            WakeThreads = core.Wind.Wakes != null ? 1 + core.Wind.Wakes.Helpers : 0,
        };

        /// <summary>A new state with this one's core values and every host reading unknown: what the close block starts from.</summary>
        public HostState CoreValues() => new HostState
        {
            UsableProcessors = UsableProcessors,
            Pacing = Pacing,
            WindWorkers = WindWorkers,
            WakeThreads = WakeThreads,
        };

        /// <summary>
        /// A host's text as the log holds it: "unknown" for none; "withheld" for one longer than MaxText or holding a path's
        /// separator, the machine's name or the user's (of three letters or more, any case).
        /// </summary>
        public static string Clean(string text) => Clean(text, MachineName(), UserName());

        /// <summary>The same with the machine's name and the user's given (null for none).</summary>
        public static string Clean(string text, string machine, string user)
        {
            if (string.IsNullOrEmpty(text)) return Unknown;
            if (text == Unknown || text == Spin) return text; // the core's own texts, the same on every machine (the pin's)
            if (text.Length > MaxText || text.IndexOf('/') >= 0 || text.IndexOf('\\') >= 0) return Withheld;
            if (text.StartsWith(Park + ",", StringComparison.Ordinal)) return text; // the core's own too (FlightPacing.Name)
            if (Holds(text, machine) || Holds(text, user)) return Withheld;
            return text;
        }

        static bool Holds(string text, string name) =>
            name != null && name.Length >= 3 && text.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0;

        static string MachineName()
        {
            try
            {
                return Environment.MachineName;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        static string UserName()
        {
            try
            {
                return Environment.UserName;
            }
            catch (PlatformNotSupportedException)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// The host's readings (r1-measurements 1.07): what a host fills a HostState with. Read is called when the flight's header
    /// is made (LogHeader.For) and when its log closes (FlightRecorder.Close), on the host's thread, never on the flight thread
    /// nor in a step, so a CPU's clock is read off the flight thread. It fills what the host knows and leaves the rest as it
    /// finds it: the defaults, and the core's own values. Read must not throw; the recorder survives it (the close block then
    /// holds the core's own values and every reading unknown, and the end block follows).
    /// </summary>
    public interface IHostState
    {
        void Read(HostState state);
    }
}
