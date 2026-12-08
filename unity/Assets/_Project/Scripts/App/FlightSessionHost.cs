using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fpv450.App.Session;
using Fpv450.Input;
using Fpv450.Input.Radio;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tether;
using UnityEngine;

namespace Fpv450.App
{
    /// <summary>
    /// The flight session in a scene (design 6): it builds a FlightSession from the user's profile folder (the last
    /// setup, the settings, the active calibration) on the app's radio over its scene's map (PlayMaps.ForScene, D-100:
    /// House's test range or Village's farmland), with
    /// surfaces.json's ground and tether.json's line, each read once,
    /// prepares its flights off the frame (SessionSetup.Prepare, Preparing), then
    /// starts a flight once the radio is connected (or after StartWaitSeconds on the development keyboard), each built off
    /// the frame and handed over once built (FlightSession.BeginStart, FinishStart: w25-async-start), ticks it
    /// once a frame and ends it when disabled. FlightScene draws it: Session's Poses, State and summary. Without a radio
    /// where the keyboard may not fly, it waits for one; it never gives up on the pilot's radio.
    /// </summary>
    public sealed class FlightSessionHost : MonoBehaviour
    {
        /// <summary>How long a scene waits for the radio before the keyboard flies (development builds only).</summary>
        public const float StartWaitSeconds = 1;

        float _enabledAt;

        public FlightSession Session { get; private set; }

        /// <summary>What the session flies; set Inputs.Choices before a flight started from the summary's setup.</summary>
        public SessionInputs Inputs { get; private set; }

        /// <summary>The keyboard fallback's keys each frame: the physical keys, or a smoke test's script.</summary>
        public Func<KeyboardKeys> Keys = KeyboardFallback.ReadKeys;

        /// <summary>Why no flight could start, or a profile file that could not be read; empty when all is well.</summary>
        public readonly List<string> Problems = new List<string>();

        /// <summary>Why the next flight could not start after the last ended (w24-flight-fixes 1.7): its error and seed,
        /// shown on the last flight's summary, which stays up with Restart; null once a flight starts.</summary>
        public string StartError { get; private set; }

        // The seed of the start under way, told before its flight is built (FlightSession.Starting); null before it.
        ulong? _starting;

        // The start under way's wall time, from the press to the hand-over, for Player.log (w25-async-start).
        readonly System.Diagnostics.Stopwatch _startTime = new System.Diagnostics.Stopwatch();

        // A flight is wanted: the first once enabled, then one for each Fly. It starts when it can.
        bool _wanted;

        // The flight's preparation off the frame (SessionSetup.Prepare: the rotor interference table, about 1.3 s).
        Task _prepared;

        /// <summary>The first flight is being prepared off the frame; AppFlow keeps the loading screen up meanwhile, and no
        /// flight starts.</summary>
        public bool Preparing => _prepared != null && !_prepared.IsCompleted;

        /// <summary>A flight is wanted (the first, a Fly or a Restart), no radio is connected and the keyboard may not fly:
        /// the scene asks for the radio.</summary>
        public bool WaitingForRadio => Session != null && _wanted && !AppRadio.Reader.Connected && !Inputs.KeyboardAllowed;

        void OnEnable()
        {
            _enabledAt = Time.unscaledTime;
            _wanted = true;
            Problems.Clear();
            try
            {
                DroneSpec drone = DroneSpec.Parse(AppData.ReadText(AppData.DroneFile));
                MaterialRow[] materials = PhysicsMaterials.Parse(AppData.ReadText(PhysicsMaterials.RelativePath), out ulong hash);
                SessionInputs inputs = SessionInputs.FromProfile(Application.persistentDataPath, drone, materials, hash, Problems);
                inputs.Surfaces = SurfaceTable.Parse(AppData.ReadText(SurfaceTable.RelativePath));
                inputs.Tether = TetherTable.Parse(AppData.ReadText(TetherTable.RelativePath));
                PlayMap map = PlayMaps.ForScene(gameObject.scene.name) ?? throw new InvalidOperationException("no map flies in the scene '" + gameObject.scene.name + "'");
                map.World(AppData.Root).ApplyTo(inputs);
                inputs.Reader = AppRadio.Reader;
                inputs.KeyboardAllowed = KeyboardFallback.Allowed;
                inputs.Build = Application.version;
                Inputs = inputs;
                Session = new FlightSession(inputs) { Ended = LogStepTimes, Starting = LogSeed };
                _prepared = Task.Run(() =>
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    SessionSetup.Prepare(drone);
                    Debug.Log("[FlightSessionHost] the rotor interference table in " + watch.ElapsedMilliseconds + " ms, off the frame");
                });
            }
            catch (Exception e)
            {
                Problems.Add(e.Message);
                Debug.LogError("[FlightSessionHost] " + e.Message);
            }
        }

        void Update()
        {
            if (Session == null) return;
            if (Session.State == SessionState.Starting) Handover();
            else if (_wanted && !Preparing && (AppRadio.Reader.Connected || (Inputs.KeyboardAllowed && Time.unscaledTime - _enabledAt >= StartWaitSeconds)))
                Begin();
            Session?.Tick(Keys());
        }

        void OnDisable()
        {
            Session?.Dispose();
            Session = null;
        }

        /// <summary>A new flight after the last has ended (the setup's Fly): it starts once the radio is in, at once when it
        /// is (or on the development keyboard).</summary>
        public void Fly()
        {
            if (Session == null || Session.State == SessionState.Flying || Session.State == SessionState.Paused || Session.State == SessionState.Starting) return;
            _wanted = true;
        }

        // The wanted flight begins: its build off the frame (FlightSession.BeginStart), handed over by Update once built.
        void Begin()
        {
            _wanted = false;
            _starting = null;
            _startTime.Restart();
            try
            {
                Session.BeginStart();
            }
            catch (Exception e)
            {
                StartFailed(e);
            }
        }

        // Each frame while Starting: the built flight handed over on this thread once its build is done (w25-async-start).
        void Handover()
        {
            try
            {
                if (Session.FinishStart()) Logged();
            }
            catch (Exception e)
            {
                StartFailed(e);
            }
        }

        // A start that threw, as it began or as its build ended: after a flight, the last flight's summary stays with the
        // error; the first flight's leaves no session, its error the scene's hint.
        void StartFailed(Exception e)
        {
            if (Session.Flights > 0)
            {
                Failed(e); // a Restart, one that waited for the radio, or the setup's Fly: the last flight's summary stays
                return;
            }
            Problems.Add(e.Message);
            Debug.LogError("[FlightSessionHost] " + e.Message + Seed());
            Session.Dispose();
            Session = null;
        }

        public void Pause() => Session?.Pause();
        public void Resume() => Session?.Resume();

        /// <summary>Ends the flight by the pilot and starts a new one from the start point (APP-04), its build off the frame
        /// (FlightSession.BeginRestart, w25-async-start): the scene keeps drawing while it builds, and Update hands it over.
        /// Without the radio the new one is wanted, as Fly's, and starts once the radio is in. While a start is under way,
        /// nothing: it is the new flight. A new flight that throws as it starts leaves the session Ended with the last
        /// flight's summary, StartError set (w24-flight-fixes 1.7).</summary>
        public void Restart()
        {
            if (Session == null || Session.State == SessionState.Starting) return;
            _starting = null;
            _startTime.Restart();
            try
            {
                if (!Session.BeginRestart()) _wanted = true;
            }
            catch (Exception e)
            {
                Failed(e);
            }
        }

        // A start that threw after a flight: the session stays, Ended, and the scene shows the error on the last flight's
        // summary with Restart; Player.log has it with the seed that failed and its stack, for the replay.
        void Failed(Exception e)
        {
            StartError = e.Message + Seed();
            Debug.LogError("[Flight] the next flight could not start: " + StartError + "\n" + e);
        }

        string Seed() => _starting is ulong seed ? ", seed 0x" + seed.ToString("X16") : "";

        // Each start's seed in Player.log before its flight is built (FlightSession.Starting).
        void LogSeed(ulong seed)
        {
            _starting = seed;
            Debug.Log("[Flight] flight " + (Session.Flights + 1) + " starting, seed 0x" + seed.ToString("X16"));
        }

        // One line a flight in Player.log once it has ended (p7h-step-budget 1.1): its steps' own times on the host clock.
        void LogStepTimes() => Debug.Log("[Flight] flight " + Session.Flights + " step times: " + Session.StepTimes.Summary());

        void Logged()
        {
            StartError = null;
            Debug.Log("[Flight] flight " + Session.Flights + " at '" + Session.StartPoint.Name + "' on " + Session.Input + ", legs "
                      + (Session.Choices.Legs ? "on" : "off") + ", payload " + Session.Choices.Payload.ToString("0.0") + " kg, wind " + Session.Choices.Wind
                      + ", seed 0x" + Session.Seed.ToString("X16") + ", built off the frame in " + _startTime.ElapsedMilliseconds + " ms, log "
                      + Session.LogPath);
        }
    }
}
