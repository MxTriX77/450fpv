using System;
using System.Runtime.InteropServices;
using System.Threading;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;

namespace Fpv450.App.Session
{
    /// <summary>
    /// The host's readings for one flight's log (r1-measurements 1.10; PLT-07, the physics audit's P0, P7 and P8): what
    /// HostState's host half holds, read as the header is made and as the log closes (IHostState.Read), on the session's
    /// thread. On Windows, flightbench's readings (tools/flightbench/Power.cs), from the OS's own calls, never a child process:
    /// - the power source (GetSystemPowerStatus)
    /// - the power plan, the active scheme's GUID as the OS names its own plans, "custom" for any other (one the user or the
    ///   maker named); the power mode, the effective overlay's GUID by the same fixed list as flightbench's. No text the user
    ///   wrote reaches the log (LOG-05)
    /// - the CPU's clock now and its maximum, the fastest processor's (CallNtPowerInformation)
    /// - this process's priority class, by .NET's name for it
    /// - the machine's logical processors, every processor group's (GetActiveProcessorCount)
    /// - at the close, the flight threads' own CPU time and their time alive, summed over the flight's threads (one a pause):
    ///   each flight thread opens its own handle at its first record (Watch), and the session reads its times once it has
    ///   stopped (Stopped)
    /// On every OS, the app's plant threads as the app's plants report them (PlantThreads). On another OS nothing else: the
    /// readings stay unknown. Read never throws: a reading that fails stays unknown.
    /// </summary>
    public sealed class HostReadings : IHostState
    {
        static readonly bool Windows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        /// <summary>
        /// The app's plant threads beside the flight (PlantField's helpers), as the app's plants report them; −1 unknown, which
        /// each flight starts from. The plants build a flight's field a frame after it starts, so the header's copy reads −1
        /// and the close block's the count then.
        /// </summary>
        public int PlantThreads = -1;

        IntPtr _thread; // the running flight thread's handle, opened on it at its first record; zero between threads
        long _cpuUs, _wallUs;
        int _threads; // flight threads whose times are summed

        public void Read(HostState s)
        {
            s.PlantThreads = PlantThreads;
            if (_threads > 0)
            {
                s.FlightThreadCpuUs = _cpuUs;
                s.FlightThreadWallUs = _wallUs;
            }
            if (!Windows) return;
            s.Power = Source();
            s.PowerPlan = Plan();
            s.PowerMode = Mode();
            Clock(out s.CpuMhz, out s.CpuMaxMhz);
            s.Priority = Priority();
            s.MachineProcessors = Processors();
        }

        /// <summary>The log as a flight thread records into it: the thread opens its own handle at its first record, then every
        /// record goes on to log. One per flight thread (FlightSession.Step), never on another thread's steps.</summary>
        public IFlightRecorder Watch(IFlightRecorder log) => new Watcher(this, log);

        /// <summary>After a flight thread has stopped (FlightScheduler.Stop has joined it), on the session's thread: its CPU time
        /// and its time alive go into the flight's sums, and its handle is closed.</summary>
        public void Stopped()
        {
            IntPtr thread = Interlocked.Exchange(ref _thread, IntPtr.Zero);
            if (thread == IntPtr.Zero) return;
            try
            {
                if (!GetThreadTimes(thread, out long created, out long exited, out long kernel, out long user)) return;
                GetSystemTimeAsFileTime(out long now);
                // A thread the runtime has joined may still be leaving the OS, its exit time not yet set: now, then.
                long end = exited >= created && exited <= now ? exited : now;
                _cpuUs += (kernel + user) / 10; // FILETIME's 100 ns
                _wallUs += (end - created) / 10;
                _threads++;
            }
            catch (Exception)
            {
            }
            finally
            {
                CloseHandle(thread);
            }
        }

        // On the flight thread, once, at its first record: one OS call, no allocation. A failure leaves the thread unmeasured.
        void Mark()
        {
            if (!Windows) return;
            try
            {
                _thread = OpenThread(ThreadQueryLimitedInformation, false, GetCurrentThreadId());
            }
            catch (Exception)
            {
            }
        }

        sealed class Watcher : IFlightRecorder
        {
            readonly HostReadings _host;
            readonly IFlightRecorder _log;
            bool _marked;

            public Watcher(HostReadings host, IFlightRecorder log)
            {
                _host = host;
                _log = log;
            }

            public void RecordStep(in FlightState state, in StickSample stick, in StepTrace trace, StepEvents events)
            {
                if (!_marked) Mark();
                _log.RecordStep(state, stick, trace, events);
            }

            public void RecordHitch(in Hitch hitch)
            {
                if (!_marked) Mark();
                _log.RecordHitch(hitch);
            }

            void Mark()
            {
                _marked = true;
                _host.Mark();
            }
        }

        static PowerSource Source()
        {
            try
            {
                if (!GetSystemPowerStatus(out SystemPowerStatus status)) return PowerSource.Unknown;
                return status.ACLineStatus == 1 ? PowerSource.Ac : status.ACLineStatus == 0 ? PowerSource.Battery : PowerSource.Unknown;
            }
            catch (Exception)
            {
                return PowerSource.Unknown;
            }
        }

        // The OS's own plans by their fixed GUIDs (winnt.h's GUID_TYPICAL_POWER_SAVINGS, GUID_MIN_POWER_SAVINGS,
        // GUID_MAX_POWER_SAVINGS, and Ultimate Performance's); any other scheme is one someone named: "custom".
        static string Plan()
        {
            try
            {
                if (PowerGetActiveScheme(IntPtr.Zero, out IntPtr active) != 0) return HostState.Unknown;
                Guid g;
                try
                {
                    g = (Guid)Marshal.PtrToStructure(active, typeof(Guid));
                }
                finally
                {
                    LocalFree(active);
                }
                switch (g.ToString())
                {
                    case "381b4222-f694-41f0-9685-ff5bb260df2e": return "Balanced";
                    case "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c": return "High performance";
                    case "a1841308-3541-4fab-bc81-f71556f20b4a": return "Power saver";
                    case "e9a42b02-d5df-448d-aa00-03f14749eb61": return "Ultimate Performance";
                    default: return "custom";
                }
            }
            catch (Exception)
            {
                return HostState.Unknown;
            }
        }

        // The power mode's overlay, flightbench's list (Power.Mode).
        static string Mode()
        {
            try
            {
                if (PowerGetEffectiveOverlayScheme(out Guid g) != 0) return HostState.Unknown;
                switch (g.ToString())
                {
                    case "961cc777-2547-4f9d-8174-7d86181b8a7a": return "best power efficiency";
                    case "00000000-0000-0000-0000-000000000000": return "balanced";
                    case "3af9b8d9-7c97-431d-ad78-34a8bfea439f": return "better performance";
                    case "ded574b5-45a0-4f42-8737-46345c09c238": return "best performance";
                    default: return HostState.Unknown;
                }
            }
            catch (Exception)
            {
                return HostState.Unknown;
            }
        }

        // The fastest processor's clock now and its maximum, MHz. The buffer holds every processor of the machine: sized by the
        // process's own count (affinity), the call fails as too small.
        static void Clock(out int mhz, out int maxMhz)
        {
            mhz = maxMhz = -1;
            try
            {
                int count = Processors();
                if (count <= 0) return;
                var info = new ProcessorPowerInformation[count];
                uint size = (uint)(Marshal.SizeOf(typeof(ProcessorPowerInformation)) * count);
                if (CallNtPowerInformation(ProcessorInformation, IntPtr.Zero, 0, info, size) != 0) return;
                uint current = 0, max = 0;
                foreach (ProcessorPowerInformation p in info)
                {
                    current = Math.Max(current, p.CurrentMhz);
                    max = Math.Max(max, p.MaxMhz);
                }
                mhz = (int)current;
                maxMhz = (int)max;
            }
            catch (Exception)
            {
            }
        }

        // GetPriorityClass's value by ProcessPriorityClass's name.
        static string Priority()
        {
            try
            {
                switch (GetPriorityClass(GetCurrentProcess()))
                {
                    case 0x40: return "Idle";
                    case 0x4000: return "BelowNormal";
                    case 0x20: return "Normal";
                    case 0x8000: return "AboveNormal";
                    case 0x80: return "High";
                    case 0x100: return "RealTime";
                    default: return HostState.Unknown;
                }
            }
            catch (Exception)
            {
                return HostState.Unknown;
            }
        }

        static int Processors()
        {
            try
            {
                uint n = GetActiveProcessorCount(AllProcessorGroups);
                return n > 0 ? (int)n : -1;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        const ushort AllProcessorGroups = 0xffff;
        const uint ThreadQueryLimitedInformation = 0x0800;
        const int ProcessorInformation = 11;

        [StructLayout(LayoutKind.Sequential)]
        struct SystemPowerStatus
        {
            public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
            public int BatteryLifeTime, BatteryFullLifeTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ProcessorPowerInformation
        {
            public uint Number, MaxMhz, CurrentMhz, MhzLimit, MaxIdleState, CurrentIdleState;
        }

        [DllImport("kernel32.dll")]
        static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

        [DllImport("kernel32.dll")]
        static extern uint GetActiveProcessorCount(ushort group);

        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        static extern uint GetPriorityClass(IntPtr process);

        [DllImport("kernel32.dll")]
        static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll")]
        static extern IntPtr OpenThread(uint access, bool inherit, uint threadId);

        [DllImport("kernel32.dll")]
        static extern bool GetThreadTimes(IntPtr thread, out long created, out long exited, out long kernel, out long user);

        [DllImport("kernel32.dll")]
        static extern void GetSystemTimeAsFileTime(out long now);

        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr memory);

        [DllImport("powrprof.dll")]
        static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

        [DllImport("powrprof.dll")]
        static extern uint PowerGetEffectiveOverlayScheme(out Guid scheme);

        [DllImport("powrprof.dll")]
        static extern uint CallNtPowerInformation(int level, IntPtr input, uint inputLength,
            [Out] ProcessorPowerInformation[] output, uint outputLength);
    }
}
