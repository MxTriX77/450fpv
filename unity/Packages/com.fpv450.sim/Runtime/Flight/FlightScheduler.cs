using System;
using System.Threading;
using Fpv450.Sim.Control;

namespace Fpv450.Sim.Flight
{
    /// <summary>
    /// Runs the flight in real time on its own thread (design 2, PHB-01, PLT-04), and is the only code that paces the
    /// steps on the host clock (the step's phase timer reads it too, for its own counts). Step k is due at StepHostUs(k) =
    /// StartUs + k ms, the instant its stick input is complete; it then
    /// consumes the sample in force at that instant, advances 1 ms, hands the state to the recorder and publishes the
    /// pose. A pass that finds two or more steps due runs them all, back to back, as real 1 ms steps and logs one
    /// hitch: a thread late by no more than the cap (below) changes when a step runs, never what it computes.
    ///
    /// Timing (p7h-step-budget 1.1): it times each step's Advance on the same clock into Times, which only the log's end
    /// and the player's line read; and how late each step started behind its host time into Lags (r2-flight-threads 2.01),
    /// for the host's report. Timing never feeds the state.
    ///
    /// The lag cap (p7h-step-budget 2.1, design 2 and 3): a step about to start more than MaxOwedUs after its host time moves
    /// the time base (StartUs) later, so that it starts exactly MaxOwedUs late. The backlog past the cap is dropped, never
    /// run: no step is skipped and every step is still 1 ms, but the sticks are read at the moved host times, so no step
    /// reads a stick older than the cap. Each move is a Drop hitch; the poses and the sticks' hold follow it.
    ///
    /// Waiting (r2-flight-threads 2.01) is the host's policy, FlightPacing.Current as the thread starts. Spin, the default:
    /// the thread sleeps 1 ms while more than 2 ms remain and yields otherwise, so it holds a core near 1 kHz. Park: it
    /// waits on the host's wait while that fits before the policy's spin, a step at a time, and spins the rest; a host
    /// whose wait is coarser than what remains spins as far as that. Either way a step runs once the clock has reached its
    /// host time and reads the stick in force then, so the policy moves when a step starts (Lags) and never what it
    /// computes. Tests and drivers without a thread call Begin and then RunDue with their own clock.
    /// </summary>
    public sealed class FlightScheduler
    {
        /// <summary>
        /// B, the most a step may start after its host time, µs: one PAL field (FlightCore.FieldSteps, 20 ms; derived from
        /// the pilot's control loop, which closes through the feed, design 2 of p7h-step-budget). Never tuned.
        /// </summary>
        public const long MaxOwedUs = FlightCore.FieldSteps * FlightCore.StepUs;

        // Park's spin between two reads of the clock: pause instructions (assumed: about 1 µs of them, under any spin budget).
        const int ParkSpins = 20;

        readonly FlightCore _core;
        readonly StickInbox _sticks;
        readonly PoseBuffer _poses;
        readonly IHostClock _clock;
        readonly IFlightRecorder _recorder;
        readonly StepTimes _times, _lags;
        FlightPacing _pacing = FlightPacing.Spin;
        Thread _thread;
        volatile bool _stop;
        long _startUs;
        long _hitches;
        bool _begun;

        /// <summary>times, lags: the flight's step timer and its start lags, kept across the schedulers of one flight (its
        /// pauses); new ones when null.</summary>
        public FlightScheduler(FlightCore core, StickInbox sticks, PoseBuffer poses, IHostClock clock, IFlightRecorder recorder = null, StepTimes times = null,
            StepTimes lags = null)
        {
            _core = core ?? throw new ArgumentNullException(nameof(core));
            _sticks = sticks ?? throw new ArgumentNullException(nameof(sticks));
            _poses = poses ?? throw new ArgumentNullException(nameof(poses));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _recorder = recorder;
            _times = times ?? new StepTimes();
            _lags = lags ?? new StepTimes();
        }

        /// <summary>HostClock µs of step 0 on the current time base: Begin's, moved later by every drop.</summary>
        public long StartUs => _startUs;

        /// <summary>Each step's Advance on the host clock; read it once the flight thread has stopped.</summary>
        public StepTimes Times => _times;

        /// <summary>How late each step started behind its host time, µs on the host clock (r2-flight-threads 2.01): the wait's
        /// error, a late thread, and in a catch-up pass the steps before it. Read it once the flight thread has stopped.</summary>
        public StepTimes Lags => _lags;

        /// <summary>The pacing the flight thread runs under: FlightPacing.Current as Start made the thread; Spin before.</summary>
        public FlightPacing Pacing => _pacing;

        /// <summary>Hitches logged so far.</summary>
        public long HitchCount => Volatile.Read(ref _hitches);

        /// <summary>The exception that stopped the flight thread, if one did.</summary>
        public Exception Fault { get; private set; }

        /// <summary>Host time of step k: it may run once the clock reaches this, and consumes the sample in force then.</summary>
        public long StepHostUs(long step) => _startUs + step * FlightCore.StepUs;

        /// <summary>Fixes the start time and publishes the initial pose. Once per flight.</summary>
        public void Begin(long startUs)
        {
            if (_begun) throw new InvalidOperationException("the flight has already begun");
            _begun = true;
            _startUs = startUs;
            _core.GetPose(out PoseFrame pose);
            _core.GetSignals(out FeedSignals signals);
            _poses.Begin(startUs, pose, signals);
        }

        /// <summary>
        /// One scheduler pass at host time nowUs: runs every step due by then and returns how many it ran. Two or more
        /// make a hitch. A step that would start more than MaxOwedUs late first moves the time base (a drop), so a pass
        /// owes at most MaxOwedUs when it begins, and each later step of it is capped again as it starts, on the clock.
        /// </summary>
        public long RunDue(long nowUs)
        {
            long done = _core.State.Step;
            if (nowUs < StepHostUs(done)) return 0;
            Cap(done, nowUs);
            long due = (nowUs - _startUs) / FlightCore.StepUs + 1;
            long pending = due - done;
            long passUs = 0;
            if (pending >= 2)
            {
                passUs = _clock.NowUs();
                var hitch = new Hitch { Step = done, Steps = pending, LateUs = nowUs - StepHostUs(done) };
                Volatile.Write(ref _hitches, _hitches + 1);
                _recorder?.RecordHitch(hitch);
            }
            // Stop ends a pass between steps: a late thread's catch-up never holds up the pilot's end, pause or restart.
            for (long k = done; k < due && !_stop; k++)
            {
                if (k > done) Cap(k, nowUs + _clock.NowUs() - passUs); // the pass's own time so far
                _sticks.Consume(StepHostUs(k), out StickSample stick);
                long t0 = _clock.NowUs();
                long lag = t0 - StepHostUs(k);
                _lags.Add(lag > 0 ? lag : 0); // a driver's pass may name a time ahead of its clock
                _core.Advance(stick);
                _times.Add(_clock.NowUs() - t0);
                _recorder?.RecordStep(_core.State, stick, _core.Trace, _core.Events);
                _core.GetPose(out PoseFrame pose);
                _core.GetSignals(out FeedSignals signals);
                _poses.Publish(pose, signals);
            }
            return pending;
        }

        // Step `step` starts at host time atUs. Past MaxOwedUs late, the time base moves later by the excess so that it
        // starts exactly MaxOwedUs late: the excess is dropped (a Drop hitch), and the poses and the sticks' hold follow.
        void Cap(long step, long atUs)
        {
            long lateUs = atUs - StepHostUs(step);
            if (lateUs <= MaxOwedUs) return;
            long dropUs = lateUs - MaxOwedUs;
            _startUs += dropUs;
            _poses.MoveStart(_startUs);
            _sticks.MoveHold(dropUs);
            var hitch = new Hitch { Step = step, LateUs = lateUs, DroppedUs = dropUs };
            Volatile.Write(ref _hitches, _hitches + 1);
            _recorder?.RecordHitch(hitch);
        }

        /// <summary>Begins now and runs the flight on its own thread.</summary>
        public void Start() => Start(_clock.NowUs());

        /// <summary>Begins at startUs (now or later) and runs the flight on its own thread.</summary>
        public void Start(long startUs)
        {
            Begin(startUs);
            _pacing = FlightPacing.Current;
            _thread = new Thread(Run) { Name = "fpv450 flight", IsBackground = true, Priority = ThreadPriority.Highest };
            _thread.Start();
        }

        /// <summary>Stops the flight thread and waits for it: at most the step it is in, never the rest of a catch-up pass.</summary>
        public void Stop()
        {
            _stop = true;
            _thread?.Join();
            _thread = null;
        }

        void Run()
        {
            try
            {
                FlightPacing pacing = _pacing;
                IHostWait park = pacing.Wait;
                while (!_stop)
                {
                    RunDue(_clock.NowUs());
                    long wait = StepHostUs(_core.State.Step) - _clock.NowUs();
                    if (park != null)
                    {
                        // One wait is a step at most (or the host's least), so Stop is seen within it. What the host
                        // cannot wait, and the last SpinUs, are spun: pause instructions, the clock read again each round.
                        long free = wait - pacing.SpinUs, least = park.LeastUs, most = least > FlightCore.StepUs ? least : FlightCore.StepUs;
                        if (free >= least && park.Wait(free < most ? free : most)) continue;
                        if (wait > 0) Thread.SpinWait(ParkSpins);
                    }
                    else if (wait > 2 * FlightCore.StepUs)
                        Thread.Sleep(1);
                    else if (wait > 0)
                        Thread.Yield();
                }
            }
            catch (Exception e)
            {
                Fault = e;
            }
        }
    }
}
