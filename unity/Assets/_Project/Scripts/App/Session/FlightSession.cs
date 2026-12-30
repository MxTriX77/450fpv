using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Fpv450.Input.Radio;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tether;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;

namespace Fpv450.App.Session
{
    /// <summary>A start point (APP-03): where the drone stands, or its launch stand does, and its heading.</summary>
    public struct StartPoint
    {
        public string Name;

        /// <summary>World, m: the drone's (or the stand's) centre on the ground.</summary>
        public double X, Z;

        /// <summary>The heading, rad: positive turns north towards east, as the drone's yaw.</summary>
        public double Yaw;

        /// <summary>The world lists it as a start from the launch stand (legs off); otherwise from the ground. A hint for
        /// the screens and the smoke test: the setup's legs decide what the flight stands on.</summary>
        public bool Stand;

        /// <summary>The floor's one start point, for tests (the test range lists its own).</summary>
        public static StartPoint Origin => new StartPoint { Name = "origin" };
    }

    /// <summary>What a flight session is built from: the drone, the pilot's persisted calibration, settings and setup,
    /// the app's radio, and the host's clock and folders.</summary>
    public sealed class SessionInputs
    {
        public DroneSpec Drone;
        public MaterialRow[] Materials;
        public ulong MaterialsHash;

        /// <summary>surfaces.json's ground (SurfaceTable.Parse, p7a-ground 1.1), loaded once: each flight's contacts carry it,
        /// and the flight's rain picks its moisture set. Null for none (a test's rigid ground).</summary>
        public SurfaceTable Surfaces;

        /// <summary>tether.json's fiber (TetherTable.Parse, p7d-tether 1.1), loaded once: each flight flies the line, laid
        /// from the table's launch behind the start, the coil full. Null for none (a test without the line).</summary>
        public TetherTable Tether;

        public FlightChoices Choices = new FlightChoices();
        public FcSettings Settings = FcSettings.Default;

        /// <summary>The active calibration profile, or null for RadioReader's raw map.</summary>
        public CalibrationProfile Calibration;

        /// <summary>The app's radio (its input thread running), or null for none.</summary>
        public RadioReader Reader;

        /// <summary>The keyboard may fly when no radio is connected: development builds only (INP-06).</summary>
        public bool KeyboardAllowed;

        public IHostClock Clock = HostClock.Instance;

        /// <summary>The flight thread runs the steps (the app). False: Tick runs the steps due, on the caller's clock (tests).</summary>
        public bool Threaded = true;

        /// <summary>The logs' folder; null for LogStore.Folder.</summary>
        public string LogFolder;

        public string Build = "";

        /// <summary>A new world per flight: the world-query stub's floor for tests; the app's is the test range (FlightWorlds).</summary>
        public Func<FlightWorld> World = FlightWorld.Floor;

        public string WorldId = "floor";
        public StartPoint[] StartPoints = { StartPoint.Origin };

        /// <summary>The flights' world by a log's world id (the summary's names), or null for another id.</summary>
        public IWorldQuery OpenWorld(string id) => id == WorldId ? World().Query : null;

        /// <summary>Each flight's seed; null for a random one.</summary>
        public Func<ulong> NewSeed;

        /// <summary>A test's or a bench's change to the setup before the flight is built (a start state, an obstacle);
        /// the log header records the result.</summary>
        public Action<FlightSetup> Adjust;

        /// <summary>
        /// The inputs from the user's profile folder (APP-05): the last setup, the settings and the active calibration.
        /// A file that cannot be read gives its defaults, and its reason goes into problems.
        /// </summary>
        public static SessionInputs FromProfile(string directory, DroneSpec drone, MaterialRow[] materials, ulong materialsHash, List<string> problems)
        {
            var inputs = new SessionInputs { Drone = drone, Materials = materials, MaterialsHash = materialsHash };
            inputs.Choices = SetupStore.Load(directory, out string setupError);
            inputs.Settings = FcSettingsStore.Load(directory, out string settingsError);
            if (setupError != null) problems?.Add(setupError);
            if (settingsError != null) problems?.Add(settingsError);
            try
            {
                inputs.Calibration = CalibrationStore.Load(directory).ActiveProfile;
            }
            catch (Exception e)
            {
                problems?.Add(CalibrationStore.FileName + " could not be read (" + e.Message + "): the radio's raw map is in use.");
            }
            return inputs;
        }

        /// <summary>A copy for one flight's build off the scene's thread (FlightSession.BeginStart): its own choices, so the
        /// scene may change the setup while it builds.</summary>
        internal SessionInputs Snapshot()
        {
            var copy = (SessionInputs)MemberwiseClone();
            copy.Choices = Choices?.Clone();
            return copy;
        }
    }

    /// <summary>The session's state. Starting: the next flight builds off the scene's thread (BeginStart, BeginRestart)
    /// until FinishStart hands it over; the last flight's values stay meanwhile.</summary>
    public enum SessionState { Ready, Flying, Paused, Ended, Starting }

    /// <summary>
    /// One pilot's flights over a world (design 6, APP-04), engine-free: a scene drives it once a frame with Tick and
    /// shows Poses. Each flight:
    /// - **is built** from the setup's choices (SessionSetup.Build): the loadout, the wind level, the start point, the
    ///   launch stand as a runtime object with the legs off; the persisted settings; a new seed and a new log
    ///   (LogStore), whose header holds the input's source and the step-0 host time (StartHostUs). The app builds it off the
    ///   frame (w25-async-start: BeginStart, BeginRestart): the setup and the FlightCore on a worker from a copy of the inputs,
    ///   the session Starting meanwhile, then FinishStart hands it over on the scene's thread, where its log and radio begin
    /// - **flies** on the app's radio, its map the active calibration and its arm switch held off until it is seen off
    ///   (RadioReader.HoldArm); the keyboard only when no radio is connected, and only where it is allowed
    /// - **arms and disarms** by the flight controller's own rules (the switch on with the throttle low)
    /// - **runs** on the flight thread (FlightScheduler) under the 1 ms timer period, which the session holds while it
    ///   lives, paced by the host's thread policy (HostPacing.Use as the session is made: Spin, or Park on the host's wait,
    ///   r2-flight-threads 2.01), which each flight takes as it is built and keeps through its pauses (2.02). Pause stops
    ///   the stepping and Resume goes on with every later step's host time moved
    ///   by the pause, logged as a Pause hitch. A radio lost during the pause is the failsafe in force for the first RC frame after it, even
    ///   when plugged back in before Resume, so the log has it with its stamp and an armed drone disarms; the pilot's end
    ///   of a paused flight runs that frame first
    /// - **ends only by the pilot** (D-063): Restart, EndFlight and Dispose. A crash, an upside-down rest, the failsafe
    ///   or the battery cut-off ends nothing: the drone stays under physics, each step goes to the log, and PostFlight
    ///   lists them when the pilot ends the flight. A failed flight thread ends it too (Fault).
    /// - **is timed** (p7h-step-budget 1.1): each step's advance on the host clock, across its pauses (StepTimes), goes to
    ///   its log's end block, and Ended tells the host once it has ended; how late each step started behind its host time
    ///   (StartLags) is the host's to report
    /// - **logs its host** (r1-measurements 1.10): the host's readings (HostReadings) fill the log's host block as the flight
    ///   starts and again as it closes, the close with the flight threads' own time and the core's phase times; the power
    ///   plan and mode are its watch's, read off the scene's thread at each change the OS reports (HostReadings.PowerWatch)
    /// The session never starts or stops the app's radio (the app does, on quit and on a domain reload); it sets the
    /// reader's inbox for each flight and clears it at the end, and its map and restart switch (the profile's) at each
    /// start on the radio.
    /// </summary>
    public sealed class FlightSession : IDisposable
    {
        /// <summary>Step 0 comes this long after Start, so the log's file and header are written before it is due.</summary>
        public const long StartLeadUs = 20000;

        /// <summary>The window of report intervals the header records (design 2).</summary>
        public const long IntervalWindowUs = 10000000;

        /// <summary>Steps an RC frame: a loss during a pause is in force this long after Resume, so one frame reads it.</summary>
        public const long RcFrameSteps = FlightController.LoopsPerRcFrame / FlightController.LoopsPerStep;

        readonly SessionInputs _in;
        readonly StepTimes _times = new StepTimes(), _lags = new StepTimes();
        IDisposable _period;
        FlightCore _core;
        FlightScheduler _scheduler;
        FlightRecorder _log;
        HostReadings _host;
        readonly HostReadings.PowerWatch _power; // a hold on the power plan and mode, read off the scene's thread, for every log
        StickInbox _inbox;
        KeyboardSticks _keyboard;
        long _startUs, _shiftUs, _pausedAtUs, _hitches;
        bool _stepping, _lostWhilePaused;
        StickSample _pausedLoss;
        long _heldToStep; // the kept loss is held in force at the steps before this one

        // The next flight's build on a worker (BeginStart), and the state, seed and input it began from; null when none.
        Task<Built> _build;
        SessionState _before;
        ulong _buildSeed;
        bool _buildRadio;

        // A flight's setup and core as its build made them, and the choices it was built from.
        sealed class Built
        {
            public FlightChoices Choices;
            public FlightSetup Setup;
            public FlightCore Core;
            public Loadout Loadout;
            public StartPoint Start;
        }

        public FlightSession(SessionInputs inputs)
        {
            _in = inputs ?? throw new ArgumentNullException(nameof(inputs));
            if (inputs.Drone == null) throw new ArgumentException("the session needs the drone", nameof(inputs));
            if (inputs.Materials == null) throw new ArgumentException("the session needs the physics materials", nameof(inputs));
            if (inputs.Clock == null) throw new ArgumentException("the session needs a clock", nameof(inputs));
            if (inputs.Threaded)
            {
                _period = TimerPeriod.Begin();
                HostPacing.Use(); // before any flight is built: it carries the policy to its threads and its log's host block
            }
            _power = new HostReadings.PowerWatch();
        }

        public SessionState State { get; private set; }

        /// <summary>The drone's pose for the scene to interpolate (PosePair.Interpolate); reused by every flight.</summary>
        public PoseBuffer Poses { get; } = new PoseBuffer();

        /// <summary>The current (or last) flight's seed, log, input source, loadout and start.</summary>
        public ulong Seed { get; private set; }
        public string LogPath { get; private set; }
        public InputSource Input { get; private set; }
        public Loadout Loadout { get; private set; }
        public StartPoint StartPoint { get; private set; }
        public FlightChoices Choices { get; private set; }

        /// <summary>The current (or last) flight's setup and core: read them only while the flight is not stepping.</summary>
        public FlightSetup Setup { get; private set; }
        public FlightCore Core => _core;

        /// <summary>HostClock µs of the flight's step 0, and how far its pauses have moved the later steps.</summary>
        public long StartUs => _startUs;
        public long PausedUs => _shiftUs;

        /// <summary>The flight's late scheduler passes and drops so far (the pauses are not among them).</summary>
        public long Hitches => _hitches + (_stepping ? _scheduler.HitchCount : 0);

        /// <summary>Flights started in this session.</summary>
        public int Flights { get; private set; }

        /// <summary>The current (or last) flight's step times on the host clock: read them only while the flight is not stepping.</summary>
        public StepTimes StepTimes => _times;

        /// <summary>How late each of the current (or last) flight's steps started behind its host time, on its flight threads
        /// (FlightScheduler.Lags, r2-flight-threads 2.01): read them only while the flight is not stepping.</summary>
        public StepTimes StartLags => _lags;

        /// <summary>
        /// The app's plant threads beside the current flight, for its log's host block (r1-measurements 1.10): the app's plants
        /// set it, on the scene's thread, to their field's threads once they have built it for this flight and to 0 when they
        /// stop or are off (FarmlandPlants); −1 unknown, which each flight starts from. They build a flight's field a frame
        /// after it starts, so the header's copy reads −1 and the close block's the count as the log closes.
        /// </summary>
        public int PlantThreads
        {
            get => _host != null ? _host.PlantThreads : -1;
            set
            {
                if (_host != null) _host.PlantThreads = value;
            }
        }

        /// <summary>The power mode a log's host block would carry now (HostReadings.PowerWatch): unknown until the watch's
        /// first read, about 0.3 s after the session is made (the first of the sessions alive together).</summary>
        public string PowerMode => _power.Mode;

        /// <summary>Called on the scene's thread once each flight has ended and its log is closed (before a Restart's new
        /// flight starts): Flights, End, StepTimes and LogPath are the ended flight's.</summary>
        public Action Ended;

        /// <summary>Called with each start's seed before its flight is built (w24-flight-fixes 1.7), so a start that throws
        /// or hangs has its seed in the host's log. A start that throws leaves the session as it was: after a flight, Ended
        /// with that flight's seed, log and summary.</summary>
        public Action<ulong> Starting;

        /// <summary>How the last flight ended (None while one flies).</summary>
        public FlightEnd End { get; private set; }

        /// <summary>The exception that stopped the flight thread, for an end of Fault; the log's failed write, if one did.</summary>
        public Exception Fault { get; private set; }
        public Exception LogFault { get; private set; }

        /// <summary>
        /// Starts a flight from the choices' start point (after a flight has ended, or before the first). Throws when no
        /// radio is connected and the keyboard may not fly.
        /// </summary>
        public void Start()
        {
            if (!TryStart()) throw new InvalidOperationException("no radio is connected");
        }

        /// <summary>
        /// Start off the scene's thread (w25-async-start: R and Fly must not freeze the picture). The checks, the seed and
        /// Starting run here, as Start's; the flight's build (SessionSetup.Build and the FlightCore: the wind's wake grid, the
        /// set-down and a refused start's settle, up to about 1.3 s in the storm) on a worker, from a copy of the inputs as
        /// they are now, the same bits as Start's. The session is Starting, the last flight's values kept, until FinishStart
        /// hands the flight over. Throws when no radio is connected and the keyboard may not fly; while Starting, nothing (one
        /// build at a time).
        /// </summary>
        public void BeginStart()
        {
            if (State == SessionState.Starting) return;
            if (!TryBegin()) throw new InvalidOperationException("no radio is connected");
        }

        /// <summary>
        /// Restart off the scene's thread: the flight ends by the pilot here (EndFlight, its thread stopped before the next
        /// is built over the same world), and the next begins as BeginStart's; true when it began. Without a radio where the
        /// keyboard may not fly, false and the session stays Ended, as Restart's. While Starting, nothing: the start under
        /// way is the next flight (a second R builds no second one).
        /// </summary>
        public bool BeginRestart()
        {
            if (State == SessionState.Starting) return true;
            EndFlight();
            return TryBegin();
        }

        /// <summary>
        /// On the scene's thread, once a frame while Starting: false while the flight builds (or when no start is under way);
        /// true once it has been handed over and flies (its log, its radio, step 0 StartLeadUs from now), as Start leaves it.
        /// A build that threw leaves the session as it was before the start (Ready, or Ended with the last flight's seed, log
        /// and summary) and throws its exception here.
        /// </summary>
        public bool FinishStart()
        {
            if (State != SessionState.Starting || !_build.IsCompleted) return false;
            Task<Built> build = _build;
            _build = null;
            State = _before;
            Fly(build.GetAwaiter().GetResult(), _buildSeed, _buildRadio); // a faulted build's own exception
            return true;
        }

        // Start's work; false, with nothing changed, when no radio is connected and the keyboard may not fly.
        bool TryStart()
        {
            if (!Begin(out ulong seed, out bool radio)) return false;
            Fly(Build(_in.Snapshot(), seed), seed, radio);
            return true;
        }

        // BeginStart's work: the build on a worker; false, with nothing changed, as TryStart's.
        bool TryBegin()
        {
            if (!Begin(out ulong seed, out bool radio)) return false;
            SessionInputs inputs = _in.Snapshot();
            _before = State;
            _buildSeed = seed;
            _buildRadio = radio;
            _build = Task.Run(() => Build(inputs, seed));
            State = SessionState.Starting;
            return true;
        }

        // A start's checks on the scene's thread: false when no radio is connected and the keyboard may not fly; else its
        // seed, told (Starting) before its flight is built, and whether it flies the radio.
        bool Begin(out ulong seed, out bool radio)
        {
            if (State == SessionState.Flying || State == SessionState.Paused || State == SessionState.Starting)
                throw new InvalidOperationException("a flight is under way");
            RadioReader reader = _in.Reader;
            radio = reader != null && reader.Connected;
            seed = 0;
            if (!radio && !_in.KeyboardAllowed) return false;
            seed = _in.NewSeed != null ? _in.NewSeed() : RandomSeed();
            Starting?.Invoke(seed);
            _power.Refresh(); // a read where the OS sends no notices
            return true;
        }

        // The flight's setup and core, the start's slow part: engine-free, from its own copy of the inputs and touching nothing
        // of the session's, so a worker may run it. The caches it fills are each behind their own lock (HillFlow.Of,
        // WakeGridCache with its clearance, the rotor interference table) and the map's queries take any thread; the map's
        // runtime objects it resets are the stopped last flight's.
        static Built Build(SessionInputs inputs, ulong seed)
        {
            FlightSetup setup = SessionSetup.Build(inputs, seed, out Loadout loadout, out StartPoint start);
            return new Built { Choices = inputs.Choices, Setup = setup, Core = new FlightCore(setup), Loadout = loadout, Start = start };
        }

        // The built flight flies, on the scene's thread: its header and log, the radio's inbox (or the keyboard), step 0
        // StartLeadUs from now. A log that cannot be made leaves the session as it was, the core's threads stopped.
        void Fly(Built built, ulong seed, bool radio)
        {
            FlightSetup setup = built.Setup;
            FlightCore core = built.Core;
            Loadout loadout = built.Loadout;
            RadioReader reader = _in.Reader;
            var host = new HostReadings(_power);
            LogHeader header;
            long startUs;
            string path;
            FlightRecorder log;
            try
            {
                header = LogHeader.For(setup, core, host);
                header.SetDrone(_in.Drone, loadout);
                header.Build = _in.Build ?? "";
                header.Isa = HostIsa.Flags;
                header.WorldId = _in.WorldId ?? "";
                header.Input = radio ? reader.Source : InputSource.Keyboard;
                header.InputDevice = radio ? reader.DeviceName : "keyboard";
                header.InputIntervals = radio ? reader.Intervals(IntervalWindowUs) : null;
                startUs = _in.Clock.NowUs() + StartLeadUs;
                header.StartHostUs = startUs;
                path = LogStore.NewPath(seed, _in.LogFolder);
                log = FlightRecorder.Create(path, header);
            }
            catch
            {
                core.Wind.Dispose(); // the flight that will not fly: its wake grid's and wind batch's threads
                throw;
            }

            _core = core;
            _log = log;
            _host = host;
            _inbox = new StickInbox();
            _keyboard = null;
            if (radio)
            {
                reader.Map = _in.Calibration != null ? new CalibratedStickMap(_in.Calibration) : null;
                reader.RestartSwitch = _in.Calibration?.Restart; // counted on every report, through the summary too
                reader.HoldArm();
                reader.Inbox = _inbox;
            }
            else
            {
                _keyboard = new KeyboardSticks();
            }
            Setup = setup;
            Seed = seed;
            LogPath = path;
            Input = header.Input;
            Loadout = loadout;
            StartPoint = built.Start;
            Choices = built.Choices; // the build's own copy
            _startUs = startUs;
            _shiftUs = 0;
            _hitches = 0;
            _times.Reset();
            _lags.Reset();
            _lostWhilePaused = false;
            _heldToStep = 0;
            End = default;
            Fault = LogFault = null;
            Flights++;
            Step(startUs);
            State = SessionState.Flying;
        }

        /// <summary>
        /// Once a frame on the scene's thread: the keyboard's sample when it flies (keys held now), the steps due when
        /// not threaded, the radio's samples drained while paused, and the end once the flight thread has failed.
        /// </summary>
        public void Tick(KeyboardKeys keys = KeyboardKeys.None)
        {
            if (State != SessionState.Flying && State != SessionState.Paused) return;
            long now = _in.Clock.NowUs();
            if (State == SessionState.Flying)
            {
                if (_keyboard != null)
                {
                    _keyboard.Update(keys, now, out StickSample s);
                    _inbox.TryWrite(s);
                }
                if (!_in.Threaded) _scheduler.RunDue(now);
            }
            else if (_keyboard != null)
            {
                _keyboard.Update(KeyboardKeys.None, now, out _); // the pause's time does not move the throttle
            }
            else
            {
                DrainPaused(now);
            }

            if (_scheduler.Fault != null)
            {
                Fault = _scheduler.Fault;
                Finish(new FlightEnd { Kind = FlightEndKind.Fault, Step = _core.State.Step });
            }
        }

        /// <summary>Stops the stepping (APP-04); the flight's state stays as it was.</summary>
        public void Pause()
        {
            if (State != SessionState.Flying) return;
            StopStepping();
            _pausedAtUs = _in.Clock.NowUs();
            _lostWhilePaused &= _core.State.Step < _heldToStep; // a loss whose held steps have not all run stays kept
            State = SessionState.Paused;
        }

        /// <summary>
        /// Steps again: every later step's host time moves by the pause, which the log records before the next step as a
        /// Pause hitch. A step that was already due when the pause began is due at once. A loss the paused frames
        /// drained is the sample in force for the first RC frame's steps, whatever reports came after it. Those steps
        /// are counted by index, so a pause among them holds it again for the rest.
        /// </summary>
        public void Resume()
        {
            if (State != SessionState.Paused) return;
            if (_scheduler.Fault != null)
            {
                Tick(); // it failed before the pause
                return;
            }
            Step(Unpause());
            State = SessionState.Flying;
        }

        /// <summary>
        /// Ends the flight by the pilot and starts a new one from the start point, with a new seed and log, when one can
        /// start; true when it did. Without a radio where the keyboard may not fly, the session stays Ended and the next
        /// Start begins the new flight (the host's, once the radio is in).
        /// </summary>
        public bool Restart()
        {
            EndFlight();
            return TryStart();
        }

        /// <summary>
        /// Ends a flight under way by the pilot (the pause's End flight and Restart, quit, back to the menu). A radio lost
        /// during the pause is still the failsafe (INP-05): the first RC frame after the pause runs here, with the loss in
        /// force, as Resume would have it, so the log has the failsafe with its stamp and an armed drone disarms; the
        /// summary lists it.
        /// </summary>
        public void EndFlight()
        {
            if (State == SessionState.Paused && _scheduler.Fault == null)
            {
                DrainPaused(_in.Clock.NowUs());
                if (_lostWhilePaused) RunHeldFrame(Unpause());
            }
            if (State == SessionState.Flying || State == SessionState.Paused)
                Finish(new FlightEnd { Kind = FlightEndKind.Pilot, Step = _core.State.Step });
        }

        /// <summary>The ended flight's summary, from its log (design 7). It reads the whole log, so call it off the frame.</summary>
        public PostFlight ReadSummary()
        {
            if (State != SessionState.Ended) throw new InvalidOperationException("the flight has not ended");
            return PostFlight.Read(LogPath, _in.OpenWorld);
        }

        public void Dispose()
        {
            EndFlight();
            Abandon();
            _period?.Dispose();
            _period = null;
            _power.Dispose();
        }

        // A start under way that will never fly (the session disposed while Starting): the session is as before it, and its
        // core's threads stop once it is built.
        void Abandon()
        {
            if (_build == null) return;
            _build.ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion) t.Result.Core.Wind.Dispose();
                else _ = t.Exception; // observed: nobody will read it
            });
            _build = null;
            State = _before;
        }

        // A scheduler for the steps from the core's state on, step 0 at startUs (a resumed flight's moved start). A flight
        // thread records through the host's watch, which takes its own time (HostReadings.Watch); Tick's steps do not.
        void Step(long startUs)
        {
            IFlightRecorder log = _in.Threaded ? _host.Watch(_log) : _log;
            _scheduler = new FlightScheduler(_core, _inbox, Poses, _in.Clock, log, _times, _lags);
            if (_in.Threaded) _scheduler.Start(startUs);
            else _scheduler.Begin(startUs);
            _stepping = true;
        }

        // While paused the flight thread is stopped, so this thread is the inbox's consumer. The first loss is kept.
        void DrainPaused(long now)
        {
            if (_inbox.Drain(now, out StickSample lost) && !_lostWhilePaused)
            {
                _pausedLoss = lost;
                _lostWhilePaused = true;
            }
        }

        // The end of a pause: step 0's host time moved by it (a step already due when it began is due now), the move
        // logged before the next step as a Pause hitch, and a loss the pause drained held for the first RC frame after it.
        // The stopped scheduler's time base already holds the pauses and drops before this one (FlightScheduler.MaxOwedUs).
        long Unpause()
        {
            long now = _in.Clock.NowUs();
            long k = _core.State.Step;
            long start = _scheduler.StartUs + (now - _pausedAtUs);
            if (start + k * FlightCore.StepUs < now) start = now - k * FlightCore.StepUs;
            long moved = start - _scheduler.StartUs;
            _shiftUs += moved;
            _log.RecordPause(k + 1, moved);
            if (_lostWhilePaused)
            {
                if (_heldToStep <= k) _heldToStep = k + RcFrameSteps; // a new loss; a kept one keeps its steps
                _inbox.Hold(_pausedLoss, start + _heldToStep * FlightCore.StepUs);
            }
            return start;
        }

        // A paused flight's held RC frame, on this thread, one step a pass at its own host time (no hitch), until the
        // frame has run.
        void RunHeldFrame(long startUs)
        {
            _scheduler = new FlightScheduler(_core, _inbox, Poses, _in.Clock, _log, _times);
            _scheduler.Begin(startUs);
            while (_core.State.Step < _heldToStep)
                _scheduler.RunDue(_scheduler.StepHostUs(_core.State.Step));
        }

        void StopStepping()
        {
            _scheduler.Stop();
            _host.Stopped();
            _hitches += _scheduler.HitchCount;
            _stepping = false;
        }

        void Finish(FlightEnd end)
        {
            if (_stepping) StopStepping();
            // A map's wake grid: its worker thread and about 17 MB. Off the scene's thread (w25-async-start): its Dispose waits
            // for a rebuild under way (the wind turned past 5°: up to seconds on the farmland), which R must not.
            Task.Run(_core.Wind.Dispose);
            if (_keyboard == null && _in.Reader != null && _in.Reader.Inbox == _inbox) _in.Reader.Inbox = null;
            _log.Close(_inbox.Dropped, _times.Summary(), _core.Phases, _host);
            _power.Refresh();
            LogFault = _log.Fault;
            End = end;
            State = SessionState.Ended;
            Ended?.Invoke();
        }

        static ulong RandomSeed()
        {
            var bytes = new byte[8];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return BitConverter.ToUInt64(bytes, 0);
        }
    }

    /// <summary>The setup's choices as a flight (APP-03, design 6).</summary>
    public static class SessionSetup
    {
        /// <summary>
        /// The FlightSetup of inputs' choices: drone.json's mass, propulsion, aero and contacts at the loadout (the
        /// payload, the legs, the coil full at take-off) on surfaces.json's ground, the wind level (over a map, with its
        /// wakes, its belt's canopy and its cuts' cavity flow: WindSetup.ForMap), the rain (the ground's moisture with the
        /// table), the fiber line with tether.json, the airframe's effects as the powered golden's, the settings, a new world, and the start point:
        /// legs on, the drone standing on the ground there, its skids unloaded; legs off, the launch stand placed there
        /// as a runtime object and the drone resting on its posts; both at the start point's heading. Legs on, each leg's
        /// stiffness is drawn from the flight's seed (LegDamageSpec.DrawStiffness: the hand-made legs, w9-village-physics 2.9,
        /// D-086), as the replay's pilot flies them (ScriptedFlight); the log's header records the spread and the draws. The board
        /// has its accelerometer, so the ANGLE switch flies, with its level's error drawn from the seed (angle-mode 2.2).
        /// </summary>
        public static FlightSetup Build(SessionInputs inputs, ulong seed, out Loadout loadout, out StartPoint start)
        {
            FlightChoices c = inputs.Choices ?? throw new ArgumentException("the session needs the setup's choices", nameof(inputs));
            string problem = c.Check();
            if (problem != null) throw new ArgumentException(problem, nameof(inputs));
            DroneSpec spec = inputs.Drone;
            loadout = new Loadout { Payload = c.Payload, Legs = c.Legs, CoilPaidOut = 0 };
            start = Find(inputs.StartPoints, c.StartPoint);
            FlightWorld world = inputs.World();
            ContactSpec contacts = spec.BuildContacts(loadout, inputs.Materials, inputs.MaterialsHash, inputs.Surfaces);
            contacts.Legs?.DrawStiffness(); // a pilot's flight: the hand-made legs as this seed draws them (none with the legs off)
            var foot = new Double3(start.X, GroundAt(world, start), start.Z);
            DetMath.SinCos(start.Yaw / 2, out double sin, out double cos);
            var setup = new FlightSetup
            {
                Seed = seed,
                Settings = inputs.Settings,
                World = world,
                Mass = spec.BuildMass(loadout),
                Propulsion = spec.BuildPropulsion(),
                Aero = spec.BuildAero(),
                Wind = world.Query is MapWorld map ? WindSetup.ForMap(map, c.Wind) : WindSetup.Of(c.Wind),
                Rain = c.Rain == Rain.SevereThunderstorm ? RainLevel.SevereThunderstorm : c.Rain == Rain.Rain ? RainLevel.Rain : RainLevel.Sunny,
                CameraPosition = spec.CameraPosition,
                Contacts = contacts,
                // The airframe's effects, as the powered golden flies them (GoldenFlights.PoweredSetup): the motors'
                // asymmetry (drawn from the flight's seed; Calm keeps it, only the wind harness grades Calm without it),
                // the vortex rings, the ground and ceiling effect, each rotor's wake unsteadiness (D-064), flapping, the
                // rotors in each other's wake (its table built once, behind the loading screen: Prepare), and the
                // airframe's modes; and, as the replay's pilot flies it (ScriptedFlight), the build as the pilot's hands
                // set it (D-066).
                Asymmetry = spec.BuildAsymmetry(),
                Placement = spec.BuildPlacement(),
                VortexRing = spec.BuildVortexRing(),
                GroundEffect = spec.BuildGroundEffect(),
                RotorWake = spec.BuildRotorWake(),
                Flapping = spec.BuildFlapping(),
                Interference = spec.BuildInterference(),
                Modes = spec.BuildModes(),
                Accel = spec.BuildAccel(),
                StartAttitude = new Quat(0, sin, 0, cos),
            };
            if (c.Legs)
            {
                setup.StartPosition = foot + new Double3(0, Standing(contacts), 0);
            }
            else
            {
                setup.StartPosition = LaunchStand.RestingOrigin(spec, contacts, foot);
                setup.RuntimeObjects = new[] { LaunchStand.Build(spec, foot, start.Yaw, world.Query.MaterialId(spec.Stand.Material)) };
            }
            // The fiber (p7d-tether 1.6), as the replay's --line flies it: laid from the table's launch behind the start
            // (TetherLayout null, legs on or off), one-way, drone.json's coil full at take-off paying out.
            if (inputs.Tether != null)
            {
                setup.Tether = inputs.Tether;
                setup.TetherCoilPart = spec.Coil.Part;
                setup.TetherSpoolMass = spec.Coil.SpoolMass;
            }
            inputs.Adjust?.Invoke(setup);
            return setup;
        }

        /// <summary>
        /// Builds the rotor interference table of the drone's layout (RotorInterferenceSpec.Table, about 1.3 s), which the
        /// sim caches for the process, so every flight's FlightCore finds it built: run it off the frame, behind the
        /// loading screen, before the first flight (FlightSessionHost). Returns the table.
        /// </summary>
        public static RotorInterferenceTable Prepare(DroneSpec spec)
        {
            var hubs = new Double3[4];
            for (int i = 0; i < 4; i++) hubs[i] = spec.Motors[i].Position; // Propulsion's hubs
            return spec.BuildInterference().Table(hubs);
        }

        /// <summary>The body origin's height over the ground of the legs-on drone standing on its skids, unloaded.</summary>
        public static double Standing(ContactSpec contacts)
        {
            double low = 0;
            foreach (ContactShape s in contacts.Shapes)
                if (s.Role == ContactRole.Support)
                    low = Math.Min(low, Math.Min(s.A.Y, s.B.Y) - s.Radius);
            return -low;
        }

        static StartPoint Find(StartPoint[] points, string name)
        {
            if (points == null || points.Length == 0) throw new ArgumentException("the world lists no start point");
            if (string.IsNullOrEmpty(name)) return points[0];
            foreach (StartPoint p in points)
                if (p.Name == name)
                    return p;
            return points[0]; // a start point the world no longer has: its first
        }

        static double GroundAt(FlightWorld world, StartPoint start)
        {
            var results = new GroundSample[1];
            world.SampleGround(new[] { new XZ(start.X, start.Z) }, results);
            double h = results[0].Height;
            if (double.IsInfinity(h) || double.IsNaN(h)) throw new ArgumentException("the start point '" + start.Name + "' has no ground");
            return h;
        }
    }

    /// <summary>The host's 1 ms timer period while a flight may run (p6-flight-core 1.2's note), so the flight thread's
    /// 1 ms sleeps last about 1 ms; nothing elsewhere.</summary>
    static class TimerPeriod
    {
        public static IDisposable Begin() => RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? new Period() : null;

        sealed class Period : IDisposable
        {
            [DllImport("winmm.dll")]
            static extern uint timeBeginPeriod(uint period);

            [DllImport("winmm.dll")]
            static extern uint timeEndPeriod(uint period);

            int _held = 1;

            public Period() => timeBeginPeriod(1);

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _held, 0) == 1) timeEndPeriod(1);
            }
        }
    }
}
