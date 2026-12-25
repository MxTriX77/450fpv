using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using Fpv450.Sim.Flight;

namespace Fpv450.App.Session
{
    /// <summary>
    /// The host's choice of its thread policy (r2-flight-threads, HostThreads): this machine's counts, unless the environment
    /// asks for another machine's (2.02), under Spin, unless it asks for Park and this host can wait (2.01). The session and the
    /// tools' hosts call Use before they make a flight; it is the one place a host's default is set.
    /// </summary>
    public static class HostPacing
    {
        /// <summary>The environment variable that asks for a policy: "spin", "park", or "park:N" for a spin of N µs before each
        /// step (FlightPacing.DefaultSpinUs without). Unset, empty or anything else is the default.</summary>
        public const string Variable = "FPV450_PACING";

        /// <summary>The environment variable that asks for the thread counts of a machine of N logical processors (HostThreads.For):
        /// "4". Unset, empty or anything else is this machine's.</summary>
        public const string ThreadsVariable = "FPV450_THREADS";

        /// <summary>The host's default pacing, by its name in the variable. Park becomes it only by measurement (2.18).</summary>
        public const string Default = "spin";

        /// <summary>Puts the policy the environment asks for in force (HostThreads.Current) and returns it. Park asked of a host
        /// with no wait (WindowsWait.Instance null) is Spin, and its name says so. The OS is asked for its timer only when Park
        /// is asked for.</summary>
        public static HostThreads Use()
        {
            string asked = Asked();
            FlightPacing pacing = Parse(asked, asked.StartsWith("park", StringComparison.Ordinal) ? WindowsWait.Instance : null);
            return HostThreads.Current = ParseThreads(Environment.GetEnvironmentVariable(ThreadsVariable)).With(pacing);
        }

        /// <summary>The thread counts text asks for, under Spin.</summary>
        public static HostThreads ParseThreads(string text) =>
            int.TryParse(text, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out int processors)
                && processors > 0 ? HostThreads.For(processors) : HostThreads.Default;

        /// <summary>The pacing text asks for on a host whose wait is wait (null for none).</summary>
        public static FlightPacing Parse(string text, IHostWait wait)
        {
            text = Normal(text);
            if (text == "park") return FlightPacing.Park(wait);
            if (text.StartsWith("park:", StringComparison.Ordinal)
                && long.TryParse(text.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out long spinUs))
                return FlightPacing.Park(wait, spinUs);
            return FlightPacing.Spin;
        }

        /// <summary>What a host prints of its policy: the pacing in force, why Park is not when it was asked for, and the counts.</summary>
        public static string Describe(HostThreads threads) => "pacing: " + Describe(threads.Pacing) + "; threads for "
            + threads.Processors.ToString(CultureInfo.InvariantCulture) + " logical processors: batch workers "
            + threads.BatchWorkers.ToString(CultureInfo.InvariantCulture) + ", wake grid helpers "
            + threads.WakeHelpers.ToString(CultureInfo.InvariantCulture);

        static string Describe(FlightPacing pacing)
        {
            if (pacing.Parks || !Asked().StartsWith("park", StringComparison.Ordinal)) return pacing.Name;
            return pacing.Name + (WindowsWait.Instance == null ? " (park was asked: this host has no wait for it)"
                : " (park was asked with a spin that is not a count of microseconds)");
        }

        /// <summary>Whether the environment asks for a policy at all: a tool then prints the one in force.</summary>
        public static bool Chosen => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ThreadsVariable));

        static string Asked() => Normal(Environment.GetEnvironmentVariable(Variable));

        static string Normal(string text) => string.IsNullOrWhiteSpace(text) ? Default : text.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// The Windows host's wait for Park (IHostWait): a high-resolution waitable timer (CreateWaitableTimerExW with
    /// CREATE_WAITABLE_TIMER_HIGH_RESOLUTION; published: Windows 10 version 1803 and later), set and waited on by the
    /// flight thread. Instance is null on another OS or an older Windows, and Park is then Spin.
    ///
    /// What it can do is one clock interrupt, not microseconds. Published: a high-resolution timer's accuracy is limited by
    /// the system clock's maximum rate, and a relative one expires up to about 1 ms late and never early (Microsoft's
    /// driver documentation, "High-Resolution Timers"); that rate is one interrupt per 0.5 ms (Microsoft's Go team gives
    /// the same timer "~0.5 ms" in Go 1.23). Measured here (Windows 11 26300, a Ryzen 7 7735HS on AC, the 1 ms timer
    /// period held or not, 3000 waits a row, other work on 16 to 36 % of the machine): the timer's finest resolution reads
    /// 500 µs; a wait asked for 50 to 200 µs took 522 to 543 µs at the median, 547 to 619 at the 90th percentile, 856 to
    /// 1242 at the 99th and 1205 to 1894 at the 99.9th, counted from the call whatever the clock's phase; asked for 300 to
    /// 450 µs it took a second interrupt one time in ten (794 to 1053 µs at the 90th percentile); a periodic timer of 1 ms
    /// fired every 1.5 ms. So a wait here is whole interrupts: TickUs each, the first asked for well inside its interrupt
    /// (AskUs). Not measured: a hybrid processor's efficiency cores, battery power, a power-saving mode (published: Windows
    /// may run a process it rates as background at a lower clock and on efficiency cores, and since Windows 11 need not
    /// honour the timer period of a process whose window is hidden; the session's 1 ms period is unchanged, and this timer
    /// does not depend on it).
    /// </summary>
    public sealed class WindowsWait : IHostWait
    {
        /// <summary>The clock interrupt's shortest period, µs (measured and published: 0.5 ms).</summary>
        public const long TickUs = 500;

        /// <summary>What the first interrupt's wait took over TickUs at the 90th percentile, µs (measured: 47 to 119; assumed
        /// 60, tunable): the shortest wait is TickUs and this.</summary>
        public const long WakeUs = 60;

        // What the timer is asked for inside its last interrupt, µs (measured: 50 to 200 wake on that interrupt nine times
        // in ten or more, 300 and up on the next one time in ten).
        const long AskUs = 100;

        /// <summary>This process's wait, or null where the OS has no high-resolution timer. It is one timer, whose set moves any
        /// wait under way and whose wake frees one thread, so one thread waits on it at a time: another flight's thread asking
        /// meanwhile is refused and spins (Wait). The OS closes it with the process.</summary>
        public static readonly WindowsWait Instance = Make();

        readonly IntPtr _timer;
        int _waiting; // 1 while a thread has the timer

        WindowsWait(IntPtr timer) => _timer = timer;

        static WindowsWait Make()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return null;
            try
            {
                IntPtr timer = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, HighResolution, Synchronize | TimerModifyState);
                return timer == IntPtr.Zero ? null : new WindowsWait(timer);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public long LeastUs => TickUs + WakeUs;

        /// <summary>Waits the whole interrupts that fit in us, at least one, and returns true; false for less than LeastUs, while
        /// another thread waits, or when the timer cannot be set. Two calls and no allocation.</summary>
        public bool Wait(long us)
        {
            long ticks = (us - WakeUs) / TickUs;
            if (ticks < 1) return false;
            if (Interlocked.CompareExchange(ref _waiting, 1, 0) != 0) return false;
            long due = -((ticks - 1) * TickUs + AskUs) * 10; // relative, in 100 ns
            bool set = SetWaitableTimer(_timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false);
            if (set) WaitForSingleObject(_timer, (uint)(ticks / 2 + 20)); // ms: well past any wait, so a timer that never fires cannot hang it
            Volatile.Write(ref _waiting, 0);
            return set;
        }

        const uint HighResolution = 0x2, Synchronize = 0x00100000, TimerModifyState = 0x2;

        [DllImport("kernel32.dll")]
        static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, IntPtr name, uint flags, uint access);

        [DllImport("kernel32.dll")]
        static extern bool SetWaitableTimer(IntPtr timer, ref long due, int period, IntPtr routine, IntPtr argument, bool resume);

        [DllImport("kernel32.dll")]
        static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    }
}
