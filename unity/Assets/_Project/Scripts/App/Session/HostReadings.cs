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
    ///   wrote reaches the log (LOG-05). Both the session's watch's, read off this thread at each change the OS reports
    ///   (PowerWatch)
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

        readonly PowerWatch _power;
        IntPtr _thread; // the running flight thread's handle, opened on it at its first record; zero between threads
        long _cpuUs, _wallUs;
        int _threads; // flight threads whose times are summed

        /// <summary>A flight's readings, its power plan and mode the session's watch's.</summary>
        public HostReadings(PowerWatch power) => _power = power;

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
            s.PowerPlan = _power.Plan;
            s.PowerMode = _power.Mode;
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

        /// <summary>
        /// The power plan and mode, read on a thread of their own, one for the process, at each change the OS reports while a
        /// session holds a watch. The mode's OS call (Mode) waits 0.2–0.4 s on the OS's power service, which spends about 0.2 s
        /// of a core on it, and the plan's (Plan) waits behind one under way (110–160 ms): on the scene's thread they froze the
        /// picture at each flight's start and end, and re-read on a timer they would load the service all through a flight.
        /// With the first watch held the thread registers for the OS's notices, the effective power mode's and the active
        /// scheme's, each sent once as it is made and then at each change, and reads both at each notice (notices that come
        /// during a read take one more); once none is held it unregisters. Plan and Mode give the readings in force since the
        /// last change, as of the last read, which finishes within about 0.4 s of a change; unknown before the first (about
        /// 0.3 s after the first watch; the session holds one from its making, its first flight starting after a 1.3 s
        /// preparation) and once no watch is held. Where the OS takes no registration, the thread reads once as it starts and
        /// once at each flight's start and end (Refresh), never on a timer.
        /// </summary>
        public sealed class PowerWatch : IDisposable
        {
            static readonly object Gate = new object();
            static readonly AutoResetEvent Wake = new AutoResetEvent(false); // a notice, a Refresh, or the last hold's end
            static readonly ModeCallback OnMode = ModeChanged; // the OS holds these while registered: alive with the domain
            static readonly PlanCallback OnPlan = PlanChanged;
            static int _held; // watches not yet disposed
            static bool _running; // the thread is up, or starting
            static volatile bool _notified; // both registrations in place
            static string _plan = HostState.Unknown, _mode = HostState.Unknown;
            static int _reads;
            static IntPtr _modeHandle, _planHandle, _planRecipient; // the thread's registrations; zero when none
            bool _disposed;

            // A domain reload (the editor's) right after the last watch's release could come before the thread unregisters,
            // and the OS would call into the unloaded domain.
            static PowerWatch()
            {
                if (Windows) AppDomain.CurrentDomain.DomainUnload += (sender, e) => Unregister();
            }

            /// <summary>A hold on the readings: the thread starts with the first, and unregisters and leaves once none is held.</summary>
            public PowerWatch()
            {
                if (!Windows) return;
                lock (Gate)
                {
                    if (_held++ > 0 || _running) return; // a thread still leaving registers again for this hold
                    _running = true;
                }
                new Thread(Run) { IsBackground = true, Name = "fpv450 power plan and mode" }.Start();
            }

            /// <summary>The readings in force since the last change, as of the last read; else unknown. Any thread: no wait, no
            /// allocation.</summary>
            public string Plan => Volatile.Read(ref _plan);
            public string Mode => Volatile.Read(ref _mode);

            /// <summary>The reads taken since the process started (the tests': none while nothing changes).</summary>
            public static int Reads => Volatile.Read(ref _reads);

            /// <summary>Whether the OS's notices are in place; without them, Refresh reads.</summary>
            public static bool Notified => _notified;

            /// <summary>A flight's start or end, from any thread, without a wait: one more read off the thread where the OS took no
            /// registration; else nothing, the notices bringing every change.</summary>
            public void Refresh()
            {
                if (Windows && !_notified) Wake.Set();
            }

            public void Dispose()
            {
                if (!Windows) return;
                lock (Gate)
                {
                    if (_disposed) return;
                    _disposed = true;
                    if (--_held > 0) return;
                }
                Wake.Set(); // the thread unregisters and leaves
            }

            /// <summary>The effective power mode's notice (PowerRegisterForEffectivePowerModeNotifications), on an OS thread: one
            /// read off it. Public as the tests' way in: a notice with the mode left as it is.</summary>
            [AOT.MonoPInvokeCallback(typeof(ModeCallback))]
            public static void ModeChanged(int mode, IntPtr context) => Wake.Set();

            /// <summary>The active scheme's notice (PowerSettingRegisterNotification, GUID_ACTIVE_POWERSCHEME), as ModeChanged;
            /// ERROR_SUCCESS to the OS.</summary>
            [AOT.MonoPInvokeCallback(typeof(PlanCallback))]
            public static uint PlanChanged(IntPtr context, uint type, IntPtr setting)
            {
                Wake.Set();
                return 0;
            }

            static void Run()
            {
                while (true)
                {
                    Register();
                    while (true)
                    {
                        Wake.WaitOne();
                        if (Volatile.Read(ref _held) == 0) break;
                        Read();
                    }
                    Unregister();
                    lock (Gate)
                    {
                        if (_held > 0) continue; // a watch came while it unregistered
                        _plan = _mode = HostState.Unknown; // no notices now: the next watch reads afresh
                        _running = false;
                        return;
                    }
                }
            }

            static void Read()
            {
                string plan = HostReadings.Plan(), mode = HostReadings.Mode();
                Volatile.Write(ref _plan, plan);
                Volatile.Write(ref _mode, mode);
                Interlocked.Increment(ref _reads);
            }

            // Both registrations (about 10 ms), each sending its first notice, a read. The mode's at V1, whose modes follow the
            // slider: V2's game mode would hide a slider move under it. Where either fails (the mode's before Windows 10 1809),
            // one read now and Refresh's.
            static void Register()
            {
                try
                {
                    if (PowerRegisterForEffectivePowerModeNotifications(EffectivePowerModeV1, OnMode, IntPtr.Zero, out IntPtr mode) == 0)
                        _modeHandle = mode;
                }
                catch (Exception)
                {
                }
                IntPtr recipient = Marshal.AllocHGlobal(2 * IntPtr.Size); // DEVICE_NOTIFY_SUBSCRIBE_PARAMETERS, kept while registered
                Marshal.WriteIntPtr(recipient, Marshal.GetFunctionPointerForDelegate(OnPlan));
                Marshal.WriteIntPtr(recipient, IntPtr.Size, IntPtr.Zero);
                bool plan = false;
                try
                {
                    Guid scheme = ActivePowerScheme;
                    if (PowerSettingRegisterNotification(ref scheme, DeviceNotifyCallback, recipient, out IntPtr handle) == 0)
                    {
                        _planRecipient = recipient;
                        _planHandle = handle;
                        plan = true;
                    }
                }
                catch (Exception)
                {
                }
                if (!plan) Marshal.FreeHGlobal(recipient);
                _notified = _modeHandle != IntPtr.Zero && plan;
                if (!_notified) Wake.Set();
            }

            // Each registration once, by whoever takes its handle: the thread as it leaves, or the domain's unload before it.
            static void Unregister()
            {
                _notified = false;
                IntPtr mode = Interlocked.Exchange(ref _modeHandle, IntPtr.Zero);
                if (mode != IntPtr.Zero) PowerUnregisterFromEffectivePowerModeNotifications(mode);
                IntPtr plan = Interlocked.Exchange(ref _planHandle, IntPtr.Zero);
                if (plan == IntPtr.Zero) return;
                PowerSettingUnregisterNotification(plan);
                Marshal.FreeHGlobal(_planRecipient);
                _planRecipient = IntPtr.Zero;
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
        // GUID_MAX_POWER_SAVINGS, and Ultimate Performance's); any other scheme is one someone named: "custom". It waits behind a
        // Mode under way: PowerWatch's thread only.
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

        // The power mode's overlay, flightbench's list (Power.Mode). It waits 0.2–0.4 s on the OS: PowerWatch's thread only.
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
        const uint EffectivePowerModeV1 = 1;
        const uint DeviceNotifyCallback = 2;
        static readonly Guid ActivePowerScheme = new Guid("31f9f286-5084-42fe-b720-2b0264993763"); // GUID_ACTIVE_POWERSCHEME

        // EFFECTIVE_POWER_MODE_CALLBACK and DEVICE_NOTIFY_CALLBACK_ROUTINE (powersetting.h, powrprof.h).
        delegate void ModeCallback(int mode, IntPtr context);
        delegate uint PlanCallback(IntPtr context, uint type, IntPtr setting);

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
        static extern int PowerRegisterForEffectivePowerModeNotifications(uint version, ModeCallback callback, IntPtr context, out IntPtr handle);

        [DllImport("powrprof.dll")]
        static extern int PowerUnregisterFromEffectivePowerModeNotifications(IntPtr handle);

        [DllImport("powrprof.dll")]
        static extern uint PowerSettingRegisterNotification(ref Guid setting, uint flags, IntPtr recipient, out IntPtr handle);

        [DllImport("powrprof.dll")]
        static extern uint PowerSettingUnregisterNotification(IntPtr handle);

        [DllImport("powrprof.dll")]
        static extern uint CallNtPowerInformation(int level, IntPtr input, uint inputLength,
            [Out] ProcessorPowerInformation[] output, uint outputLength);
    }
}

namespace AOT
{
    /// <summary>IL2CPP's mark on a static method the OS calls back, which it then compiles an entry point for. IL2CPP knows it
    /// by its name; Unity's own is UnityEngine's, which this engine-free assembly does not reference.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    sealed class MonoPInvokeCallbackAttribute : Attribute
    {
        public MonoPInvokeCallbackAttribute(Type type)
        {
        }
    }
}
