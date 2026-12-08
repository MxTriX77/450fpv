using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fpv450.App.Session;
using Fpv450.Feed;
using Fpv450.Fiber;
using Fpv450.Input.Radio;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.UI;
using Fpv450.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using Num = System.Numerics;

namespace Fpv450.App
{
    /// <summary>
    /// The flight over Play's map (design 6, APP-04, D-100), put on its loaded scene by AppFlow: Village's FarmLand
    /// (w3-farmland-ground 3.1) or House's TestRange.
    /// It switches the scene's own camera off and draws the scene's look through its own (the friend's light, D-088; on the
    /// test range, its noclip rig off and its LookSetup taken over), keeps the terrain near the drone at full resolution
    /// (NearTerrain), then flies a FlightSessionHost:
    /// - the drone at the interpolated PoseFrame (PosePair.Interpolate on the host clock): p5-drone's D01 prefab for the
    ///   setup's legs (DroneModels) with D01_bottle on it at the payload's size, and D02, the launch stand, where the
    ///   flight's runtime object stands when the legs are off
    /// - the legs from the pose (p7g-legs 1.5, LegView): each turned by its set, a stub when broken, gone when off, its
    ///   skid half hanging or folded, a dropped piece where the pose puts it
    /// - the props at the sim's rotor angles over the camera's exposure (w13-props-in-frame, PropView), each FPV field's
    ///   rows at their own reads
    /// - the FPV camera at drone.json's camera.lens_m, 0° uptilt (FEED-02's rig, FpvCamera), through the analog feed and its
    ///   OSD, fed by the physics' signals (FlightFeedSignals)
    /// - the fiber (p7d-tether 1.14's FiberView): the line through the pose's nodes and its laid trail, and the coil's pack
    ///   at the line left on it, each flight's own, drawn at the pose the drone is drawn at
    /// - the setup's time of day and rain on the look (rain is the overcast preset's sky until the weather's look)
    /// - over the picture: the arming hint, the pause (Esc) and the post-flight summary, read from the log off the frame,
    ///   which shows only once the pilot has ended the flight (D-063); nothing else is drawn over a flight
    /// V switches between the FPV view and the third-person chase view in every build (D-055); only the camera moves,
    /// still through the feed and its OSD. Review builds add F (the feed off and on). R restarts the flight at once from
    /// the same setup and start point, and so does a flip of the radio's restart switch (the pilot, 2026-11-25: the active
    /// profile's, chosen in Calibrate; its flips counted on the input thread, RadioReader.RestartFlips) and the summary's
    /// Restart, one a frame (w24-flight-fixes 1.7), the next flight built off the frame over the last one's last frame
    /// (w25-async-start); C turns the feed's noise and X Betaflight's stick overlay on the OSD off and on,
    /// each for the rest of the app's run (D-078).
    /// In the FPV view the camera takes each PAL field at its own sim time (p7e-camera-feel): the scene is drawn once per
    /// whole field, with the camera at the field's reference instant on the flexing frame (FieldCamera), each line read
    /// through the field's rolling-shutter track, and held until the next field; the feed's fields follow the flight's.
    /// </summary>
    [DefaultExecutionOrder(100)] // after the host has ticked the session this frame
    public sealed class FlightScene : MonoBehaviour
    {
        public const string DroneName = "Svinoriz 10 Opto";

        /// <summary>The FPV camera's mount, body axes: drone.json's camera.lens_m (where the model draws the lens), looking
        /// along +z at 0° uptilt.</summary>
        public Vector3 CameraMount { get; private set; }

        /// <summary>The keys over the flight (D-055, D-078): V the view in every build, F the feed in review builds, R the
        /// restart, C the feed's noise, X the OSD's sticks. None is one of KeyboardFallback's, so the flight never sees them.</summary>
        public const Key ViewKey = Key.V, FeedKey = Key.F, RestartKey = Key.R, NoiseKey = Key.C, SticksKey = Key.X;

        /// <summary>The feed's noise (C) and the OSD's stick overlay (X), D-078: on and off at the app's start, then the
        /// pilot's for the rest of the run, across flights, restarts and the menu.</summary>
        public static bool FeedNoise { get; private set; } = true;
        public static bool StickOverlay { get; private set; }

        /// <summary>The chase view's offset behind and above the drone on its heading, m, and its pitch down, degrees.</summary>
        public static readonly Vector3 ChaseOffset = new Vector3(0f, 0.7f, -2.2f);
        const float ChasePitchDeg = 14f;

        /// <summary>The camera's height over the ground while a flight waits for the radio: about where the drone
        /// rests on its legs or on the stand (0.253 m), a preview only.</summary>
        const float PreviewHeightM = 0.25f;
        FlightChoices _previewed;

        public FlightSessionHost Host { get; private set; }

        /// <summary>The flight's camera, enabled or not: the FPV view holds a field by not rendering between fields
        /// (p7e-camera-feel), when Camera.main does not see it.</summary>
        public Transform Eye => _camera != null ? _camera.transform : null;

        /// <summary>The summary's Setup and Menu, for AppFlow.</summary>
        public event Action SetupRequested, MenuRequested;

        /// <summary>AppFlow draws the setup over the flight: draw nothing.</summary>
        public bool Covered;

        /// <summary>The third-person chase view (V), behind and above the drone; false: the FPV camera at the lens.</summary>
        public bool Chase;

        /// <summary>The FPV view on the field latch: the scene drawn once a PAL field, each row at its own read (the rain in
        /// the air exposes its drops row by row then, w23-storm-and-rain 1.3).</summary>
        public bool FieldLatched => _driving && !Chase;

        /// <summary>This frame's interpolated pose, and the current flight's first (rest) pose; Flights 0 before any.</summary>
        public PoseFrame Pose;
        public PoseFrame RestPose;
        public int ShownFlight { get; private set; }

        /// <summary>The flight step the scene is drawn at this frame (the PAL field's reference instant in the FPV view, else the
        /// interpolated pose's), −1 before this flight's first pose: the plants' air is taken then (w16-plants-in-the-air 1.3).</summary>
        public long DrawnStep { get; private set; } = -1;

        /// <summary>The current flight's drawn bottle (D01_bottle on the drone) and stand (D02); null when it has none.</summary>
        public Transform Bottle { get; private set; }
        public Transform Stand => _stand != null ? _stand.transform : null;

        /// <summary>The ended flight's summary once read; null while reading or flying.</summary>
        public PostFlight Summary { get; private set; }

        /// <summary>The map Play chose, whose scene this is (D-100); the summary's title names it.</summary>
        public PlayMap Map { get; private set; }

        /// <summary>The summary's title as drawn: how the flight ended, on which map.</summary>
        public string SummaryTitle => _title;

        /// <summary>The OSD's content (p4-feed 1.5), as the feed draws it.</summary>
        public FlightOsd Osd => _signals.Osd;

        /// <summary>The feed's signals in this flight (the scene's luminance the camera's exposure reads; the pieces', 1.4).</summary>
        public FlightFeedSignals Signals => _signals;

        /// <summary>The props' drawing (w13-props-in-frame): the current flight's rotors, turning.</summary>
        public PropView Props => _props;

        /// <summary>The fiber's drawing (p7d-tether 1.14): the current flight's line, trail and coil.</summary>
        public FiberView Fiber => _fiber;

        /// <summary>The world map (M, w11-world-map 1.2): the flight's map, the drawn drone on it.</summary>
        public MapPanel WorldMap { get; private set; }

        LookSetup _look;
        Transform _body;
        Camera _camera;
        FpvCamera _rig;
        FiberView _fiber;
        readonly LegView _legs = new LegView();
        readonly PropView _props = new PropView();
        readonly LensView _lens = new LensView();
        bool _lensShown;
        FeedOutput _lensFeed;
        readonly FlightFeedSignals _signals = new FlightFeedSignals();
        GameObject _model, _stand;
        DroneSpec _spec;
        DroneModels _models;
        bool _armedOnce;
        readonly RestartRule _restart = new RestartRule();
        Task<PostFlight> _reading;
        int _readFor;
        List<string> _lines;
        string _title;

        // The field latch (p7e-camera-feel): the camera's rolling-shutter track, the history's samples it is built from,
        // the field last drawn, and the feed's field offset while the flight drives it.
        readonly RollingShutter _shutter = new RollingShutter();
        readonly Num.Quaternion[] _samples = new Num.Quaternion[RollingShutter.Samples];
        long _shownField = -1;
        int _fieldOffset;
        bool _driving;
        // The flight's light on the meter's surface, cd/m², and whether its sky is the rain's overcast (Expose, Meter).
        double _light;
        bool _overcast;

        /// <summary>False with <c>-camerafeel 0</c>: the camera as before p7e-camera-feel, drawn every frame at the render
        /// clock's pose and read as rendered, the feed on its own clock (the before half of its A/B, task 1.7).</summary>
        public static readonly bool CameraFeel = CameraFeelArg();

        static bool CameraFeelArg()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-camerafeel");
            return !(i >= 0 && i + 1 < args.Length && args[i + 1] == "0");
        }

        /// <summary>
        /// Takes the loaded test range over for a flight; call it from SceneManager.sceneLoaded, before the scene's Start.
        /// The noclip rig (its camera, keys, boot and NoclipFeed) is switched off whole, and the look's own preset start
        /// with it, so the setup's time of day is the first sky drawn.
        /// </summary>
        public static FlightScene Attach(UnityEngine.SceneManagement.Scene scene)
        {
            var boot = FindFirstObjectByType<TestRangeBoot>();
            if (boot != null) boot.gameObject.SetActive(false);
            // A scene with its own main camera (the farmland's, the friend's FreeFlyCamera on it, w3-farmland-ground 3.1):
            // the flight's camera draws the scene's look as that camera does (its post-processing volume and its far plane),
            // and that camera goes, so the flight's is the only one drawing.
            Camera own = Camera.main;
            if (own != null && own.gameObject.scene != scene) own = null;
            var go = new GameObject("Flight");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            var flight = go.AddComponent<FlightScene>();
            flight.Map = PlayMaps.ForScene(scene.name);
            flight._look = FindFirstObjectByType<LookSetup>();
            if (flight._look != null) flight._look.enabled = false;
            flight.Host = go.AddComponent<FlightSessionHost>();
            flight.Rig();
            flight.WorldMap = MapPanel.Add(go, () => flight.Host.Inputs?.WorldId, flight._body, () => flight.Covered); // M, w11-world-map 1.2
            go.AddComponent<RainView>(); // w23-storm-and-rain 1.3: the flight's rain in the air; a Sunny flight draws none
            if (own != null)
            {
                UniversalAdditionalCameraData theirs = own.GetUniversalAdditionalCameraData();
                flight._camera.GetUniversalAdditionalCameraData().renderPostProcessing = theirs.renderPostProcessing;
                flight._camera.farClipPlane = own.farClipPlane;
                flight._camera.gameObject.AddComponent<FarmlandFeedDetail>(); // w6-farmland-look 1.2: less of what the PAL feed can't show, as Explore
                if (scene.name == FarmlandExplore.Scene) go.AddComponent<FarmlandPlants>(); // w16-plants-in-the-air 1.3: the plants in the flight's air
                own.gameObject.SetActive(false);
                Debug.Log("[Flight] the scene's camera '" + own.name + "' off; the flight's draws its look: post-processing " +
                          (theirs.renderPostProcessing ? "on" : "off") + ", far plane " + own.farClipPlane + " m");
            }
            else if (scene.name == PlayMaps.HunterScene)
            {
                // w20-hunter-track 3.2a: Village's grass, through the feed and in the flight's air as on the farmland.
                flight._camera.gameObject.AddComponent<FarmlandFeedDetail>();
                go.AddComponent<FarmlandPlants>();
            }
            flight._terrains = Terrain.activeTerrains;
            flight._sceneErrors = Array.ConvertAll(flight._terrains, t => t.heightmapPixelError);
            return flight;
        }

        /// <summary>
        /// The drawn terrain near the drone (w3-farmland-ground 3.1 and 3.2, WLD-11, VIS-01): a terrain tile within NearM of
        /// the lens is drawn at pixel error 0.05 (set from a script, Unity takes values under the Inspector's 1), so its
        /// patches round the drone are its full heightmap, the sim's heightfield, and what is drawn is what is touched; every
        /// other tile keeps the scene's own. Why 0.05: Unity simplifies a patch only where the error that leaves is under that
        /// many of the camera's pixels, and the least a simplification leaves on these tiles, half a height unit (120 m /
        /// 32766 / 2 = 1.83 mm), is 0.05 of the FPV render's pixel (965 px/rad) at 35 m, past NearM.
        /// </summary>
        public const float NearPixelError = 0.05f, NearM = 30f;

        /// <summary>False: every tile keeps the scene's own pixel error, the rule's A/B (AppFlow's -terrainab, 3.2).</summary>
        public bool NearOn = true;

        Terrain[] _terrains = new Terrain[0];
        float[] _sceneErrors = new float[0];

        /// <summary>The scene's own pixel error of one of its terrains (the friend's settings), before the flight's.</summary>
        public float SceneError(Terrain t)
        {
            int i = Array.IndexOf(_terrains, t);
            return i >= 0 ? _sceneErrors[i] : t.heightmapPixelError;
        }

        void NearTerrain(Vector3 lens)
        {
            for (int i = 0; i < _terrains.Length; i++)
            {
                Terrain t = _terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 o = t.transform.position, size = t.terrainData.size;
                float dx = Mathf.Max(0f, Mathf.Max(o.x - lens.x, lens.x - (o.x + size.x)));
                float dz = Mathf.Max(0f, Mathf.Max(o.z - lens.z, lens.z - (o.z + size.z)));
                float error = NearOn && dx * dx + dz * dz <= NearM * NearM ? NearPixelError : _sceneErrors[i];
                if (t.heightmapPixelError != error) t.heightmapPixelError = error;
            }
        }

        void Rig()
        {
            _body = new GameObject("Drone").transform;
            _body.SetParent(transform, false);
            var fiber = new GameObject("Fiber"); // unscaled, at the origin: its meshes sit in world m
            fiber.transform.SetParent(transform, false);
            _fiber = fiber.AddComponent<FiberView>();
            var go = new GameObject("FpvCamera") { tag = "MainCamera" };
            go.transform.SetParent(_body, false);
            _camera = go.AddComponent<Camera>();
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 3000f;
            _camera.clearFlags = CameraClearFlags.Skybox;
            _camera.allowHDR = true;
            _signals.Osd.StickOverlay = StickOverlay;
            UniversalAdditionalCameraData data = _camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            go.AddComponent<AudioListener>();
            FeedSettings settings = FeedSettings.Load();
            if (settings == null)
            {
                Debug.LogError("[Flight] no Resources/FeedSettings asset; the feed is off.");
                return;
            }
            _rig = go.AddComponent<FpvCamera>(); // it begins at Start, once it has its settings and signals
            _rig.settings = settings;
            _rig.Signals = _signals;
            _rig.Noise = FeedNoise;
            if (CameraFeel) _rig.Shutter = _shutter;
            else Debug.Log("[Flight] -camerafeel 0: the camera at the render clock's pose, read as rendered (p7e-camera-feel's before)");
            if (_look != null) _look.viewCamera = _camera;
        }

        void Start()
        {
            try
            {
                _spec = DroneSpec.Parse(System.IO.File.ReadAllText(AppData.File(AppData.DroneFile)));
                _signals.Osd.Cells = _spec.Packs[0].Series; // Propulsion.SeriesCells, PackLow's
                if (_spec.CameraLens is Double3 lens) CameraMount = V(lens);
                else Debug.LogError("[Flight] drone.json gives no camera.lens_m: the FPV camera sits at the body origin");
            }
            catch (Exception e)
            {
                Debug.LogError("[Flight] " + e.Message);
            }
            _models = DroneModels.Load();
            if (_models == null || _models.legsOn == null || _models.legsOff == null || _models.bottle == null || _models.stand == null)
                Debug.LogError("[Flight] no Resources/" + DroneModels.ResourceName + " with both D01 prefabs, D01_bottle and D02: run Fpv450.EditorSetup.ProjectSetup.Apply");
            _camera.transform.localPosition = CameraMount;
        }

        void LateUpdate()
        {
            FlightSession session = Host.Session;
            Keys();
            // The thin-wire rule at the feed's sample spacing while the feed reads the render (p7d-tether 1.14).
            FiberView.SetFeedRead(_rig != null && _rig.Running ? FiberCoverage.FeedRead(_rig.settings.K1, _rig.RenderCoverage) : Vector4.zero);
            if (session == null) return;
            // The first flight building off the frame (w25-async-start) is previewed as a wait for the radio is; a later
            // one keeps the last flight's last frame drawn until it is handed over.
            if (Host.WaitingForRadio || session.State == SessionState.Starting && session.Flights == 0)
            {
                Unlatch();
                Preview(Host.Inputs);
                PlaceCamera(_camera.transform, _body, CameraMount, Chase);
                NearTerrain(_body.position);
                return;
            }
            if (session.Flights == 0) return;
            if (session.Flights != ShownFlight) Show(session);

            // The buffer is reused by every flight: a pair from before this flight's step 0 is the last flight's.
            ref readonly PosePair pair = ref session.Poses.Read();
            bool thisFlight = pair.StartUs >= session.StartUs;
            DrawnStep = -1;
            if (thisFlight)
            {
                pair.Interpolate(HostClock.Instance.NowUs(), out Pose);
                DrawnStep = Pose.Step;
                _body.SetPositionAndRotation(V(Pose.Position), Q(Pose.Attitude));
                Meter();
                _fiber.Draw(Pose);
                _legs.Draw(Pose);
                _props.Draw(Pose, RollingShutter.ExposureS(_signals.SceneLuminance));
                _armedOnce |= Pose.Armed;
                Double3 home = Pose.Position - RestPose.Position;
                _signals.Update(pair.Signals, Pose.Armed, Pose.Position.Y - RestPose.Position.Y, Math.Sqrt(home.X * home.X + home.Z * home.Z), Pose.TimeS);
            }
            PlaceCamera(_camera.transform, _body, CameraMount, Chase);
            Latch(session, thisFlight);
            if (thisFlight) Lens(session, pair.Signals);
            NearTerrain(_body.position);
            if (_look != null) _look.UpdateFog(_camera);
            Cursor.visible = session.State != SessionState.Flying && session.State != SessionState.Starting || Covered;
            Summarise(session);
        }

        /// <summary>The water on the FPV camera's lens (w21-rain-on-camera 1.2): the current flight's, from its physics.</summary>
        public LensView LensWater => _lens;

        // The water on the lens (w21-rain-on-camera 1.2, FEED-13): the flight's LensWater from its first pose's rain rate (0 when
        // Sunny: the lens stays dry), stepped on the published poses every frame, and its drops drawn through the feed in the FPV
        // view only (the chase camera has no glass). The map is uploaded when its water moved, the view changed or the feed restarted.
        void Lens(FlightSession session, in FeedSignals signals)
        {
            if (_rig == null || !_rig.Running || _spec == null) return;
            if (_lens.Flight != session.Flights)
            {
                if ((signals.Live & FeedSignalSet.RainRate) == 0) return;
                _lens.Begin(session.Flights, _spec, session.Setup.Mass, signals.RainRateMmPerHour, session.Seed);
                _lensShown = false;
                Debug.Log($"[Flight] lens: {signals.RainRateMmPerHour:0.0} mm/h of rain from the physics, the lens's water drawn from its LensWater " +
                          (signals.RainRateMmPerHour > 0 ? "(drops, trails' pearls)" : "(Sunny: dry)"));
            }
            bool changed = _lens.Advance(session.Poses);
            bool show = !Chase && _lens.Map.Wet;
            if (changed || show != _lensShown || _rig.Feed != _lensFeed)
            {
                _rig.ShowLens(show ? _lens.Map : null);
                _lensShown = show;
                _lensFeed = _rig.Feed;
            }
        }

        // No water drawn until the next flight's lens begins.
        void DryLens()
        {
            if (_rig != null && _rig.Running) _rig.ShowLens(null);
            _lensShown = false;
        }

        /// <summary>The view (D-055): the camera, a child of the drone's body, at the lens (the mount, looking along +z),
        /// or behind and above the drone on its heading, pitched down. Only the camera moves: the feed and its OSD ride it.</summary>
        public static void PlaceCamera(Transform camera, Transform body, Vector3 mount, bool chase)
        {
            if (chase)
            {
                Vector3 forward = Vector3.ProjectOnPlane(body.forward, Vector3.up);
                if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
                Quaternion heading = Quaternion.LookRotation(forward.normalized, Vector3.up);
                camera.SetPositionAndRotation(body.position + heading * ChaseOffset, heading * Quaternion.Euler(ChasePitchDeg, 0f, 0f));
            }
            else
            {
                camera.localPosition = mount;
                camera.localRotation = Quaternion.identity;
            }
        }

        /// <summary>The field to draw this frame (p7e-camera-feel): the newest whole field when it is not the one shown,
        /// else −1 (the shown field is held).</summary>
        public static long NewField(long latestStep, long shownField)
        {
            long field = FieldCamera.LatestField(latestStep);
            return field >= 0 && field != shownField ? field : -1;
        }

        // The field latch while this flight flies or pauses with the feed running (p7e-camera-feel, design 2): the feed at
        // the flight's field; in the FPV view the scene drawn once per whole field, the body and the camera at the field's
        // reference instant and its rows through the field's track; in the chase view every frame, read as rendered.
        void Latch(FlightSession session, bool thisFlight)
        {
            bool flying = CameraFeel && thisFlight && (session.State == SessionState.Flying || session.State == SessionState.Paused)
                && _rig != null && _rig.Running;
            long latest = flying ? FieldCamera.LatestField(session.Poses.LatestStep) : -1;
            if (latest < 0)
            {
                Unlatch();
                return;
            }
            if (!_driving)
            {
                _fieldOffset = _rig.Events.Field + 1 - (int)latest; // the feed runs on, never back
                _driving = _rig.Driven = true;
            }
            _rig.Drive(_fieldOffset + (int)latest);
            long field = NewField(session.Poses.LatestStep, _shownField);
            if (Chase)
            {
                _camera.enabled = true;
                if (field >= 0 && _shutter.Turning)
                {
                    _shutter.Clear();
                    _rig.UploadShutter();
                }
                _shownField = latest;
                return;
            }
            if (field < 0)
            {
                _camera.enabled = false; // the field shown is held: the feed reads the last render
                return;
            }
            _shownField = field;
            _camera.enabled = true;
            long start = FieldCamera.FieldStartUs(field);
            if (!FieldCamera.At(session.Poses, start + (long)RollingShutter.ReferenceUs, out PoseFrame at))
            {
                // The history has lost the field (a render stalled past it): this frame's pose, read as rendered.
                _shutter.Clear();
                _rig.UploadShutter();
                return;
            }
            // The camera renders at the mount on the rigid body; the frame's elastic turn, the reference row's included,
            // is in the track, so the camera's transform stays the lens's (D-055) and the read turns the picture.
            _body.SetPositionAndRotation(V(at.Position), Q(at.Attitude));
            Meter();
            DrawnStep = at.Step;
            _fiber.Draw(at); // the line at the field's instant, as the body
            _legs.Draw(at);
            double exposure = RollingShutter.ExposureS(_signals.SceneLuminance);
            _props.Field(session.Poses, start, at, exposure, _rig.settings); // each row's read (w13-props-in-frame)
            FillSamples(session.Poses, start, at.Attitude);
            _shutter.Build(_samples, exposure, _rig.settings.PixelsPerRad);
            _rig.UploadShutter();
        }

        // The camera on the flexing frame (FieldCamera.Attitude) against the rigid body's attitude at the field's reference
        // instant, at the history's steps from SampleLead before the field to its end; a
        // step the history does not hold (before the flight began) takes the nearest one it does, none the identity.
        void FillSamples(PoseBuffer poses, long fieldStartUs, Quat reference)
        {
            Quat inverse = reference.Conjugate();
            long first = fieldStartUs / FlightCore.StepUs - RollingShutter.SampleLead;
            Num.Quaternion held = Num.Quaternion.Identity;
            bool any = false;
            for (int i = 0; i < RollingShutter.Samples; i++)
            {
                if (poses.TryRead(first + i, out PoseFrame p))
                {
                    Quat q = inverse * FieldCamera.Attitude(p);
                    held = new Num.Quaternion((float)q.X, (float)q.Y, (float)q.Z, (float)q.W);
                    if (!any)
                        for (int b = 0; b < i; b++) _samples[b] = held;
                    any = true;
                }
                _samples[i] = held;
            }
        }

        // Back to the render clock: the camera drawn every frame, read as rendered, the feed on its own clock.
        void Unlatch()
        {
            if (_camera != null) _camera.enabled = true;
            _shownField = -1;
            if (!_driving) return;
            _driving = false;
            if (_rig != null) _rig.Driven = false;
            if (_shutter.Turning)
            {
                _shutter.Clear();
                if (_rig != null) _rig.UploadShutter();
            }
        }

        // A new flight: its drone for the legs, its line and coil, its stand, its rest pose and its look. A restart (R, the
        // pause's) is a new flight: the last flight's line, trail and coil go with its drone.
        void Show(FlightSession session)
        {
            Unlatch();
            DryLens(); // the last flight's water goes with its drone; this one's begins at its first pose
            ShownFlight = session.Flights;
            _previewed = null; // the next wait for the radio previews again
            _armedOnce = false;
            Summary = null;
            _lines = null;
            _reading = null; // a read the pilot flew again before it finished is the last flight's
            _fiber.End(); // the coil's meshes back to the last model before it goes
            if (_model != null) Destroy(_model);
            if (_stand != null) Destroy(_stand);
            Bottle = null;
            GameObject prefab = _models != null ? _models.For(session.Loadout.Legs) : null;
            // Drawn in both views (the parts in the lens's frustum, and the chase view).
            _model = prefab != null ? Drawn(prefab, _body) : null;
            // Its legs from the pose (p7g-legs 1.5): a new model, so a restart's are drawn intact.
            LegDamageSpec legs = session.Core.Contacts?.Spec.Legs;
            _legs.Bind(_model, legs);
            // Its props turning with the sim's rotors (w13-props-in-frame): the model's still blades hidden.
            _props.Bind(_model, _spec);
            if (legs != null && _model != null && _legs.Count == 0)
                Debug.LogWarning("[Flight] the drone model has no leg parts of their own (<variant>_LOD<n>_leg_rr and the rest): its legs are drawn as built, never damaged");
            // The flight's line from its start, and the coil's pack full on the model's own meshes, before the bottle goes on.
            _fiber.Begin(session.Core.Tether, session.Setup.Tether, _model, _spec != null ? CoilShape.D01(_spec) : default);
            if (_model != null)
            {
                _model.name = DroneName;
                // The bottle on its seat, sized by the payload's mass as the physics' part (D-050); none at 0 kg.
                float scale = DroneModels.BottleScale(session.Loadout.Payload);
                if (scale > 0 && _models.bottle != null)
                {
                    Bottle = Drawn(_models.bottle, _model.transform).transform;
                    Bottle.localPosition = DroneModels.BottleSeat;
                    Bottle.localScale = new Vector3(scale, scale, scale);
                }
            }
            foreach (RuntimeObject o in session.Setup.RuntimeObjects ?? new RuntimeObject[0])
                if (o.Name == LaunchStand.Name && _models != null && _models.stand != null)
                {
                    DroneModels.StandPose(o, out Vector3 foot, out Quaternion turn);
                    _stand = Drawn(_models.stand, transform);
                    _stand.transform.SetPositionAndRotation(foot, turn);
                }
            FlightSetup setup = session.Setup;
            RestPose = new PoseFrame { Position = setup.StartPosition, Attitude = setup.StartAttitude };
            Pose = RestPose;
            _body.SetPositionAndRotation(V(Pose.Position), Q(Pose.Attitude));
            _signals.Osd.Reset(); // a fresh pack: the filters and the charge used start again
            _signals.Osd.MinCheck = setup.Settings.min_check; // the throttle element's 0 %
            if (_rig != null && _rig.Running) NewFlightFeed(_rig.Events); // a whole line: the last flight's loss ends (D-087)
            Look(session.Choices, session.Core.Rain?.RateMmPerHour ?? 0);
        }

        // A prefab's instance, drawn only: its colliders go, since PhysX stays out of the flight, whose contacts are
        // drone.json's and the runtime stand's.
        static GameObject Drawn(GameObject prefab, Transform parent)
        {
            GameObject go = Instantiate(prefab, parent, false);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            return go;
        }

        // The look of the choices; rateMmPerHour is the flight's rain rate (RainField's draw), or its class's middle before one.
        void Look(FlightChoices c, double rateMmPerHour)
        {
            _signals.Stub.TimeOfDayHours = (float)c.TimeOfDay;
            if (_look == null)
            {
                // The farmland keeps the friend's light (D-088, w3-farmland-ground design 3.1): its sun, sky, fog and volume
                // as the scene has them. The setup's time of day goes to the log and the physics, not to the look; the rain
                // wets its surfaces (w21-rain-on-camera 1.3) under that light.
                Debug.Log($"[Flight] look: the scene's own light; the setup's {SetupScreen.Clock(c.TimeOfDay)} leaves it as it is, {c.Rain} wets it");
                Wet(c, rateMmPerHour);
                Expose(c, rateMmPerHour, SceneSunDeg());
                return;
            }
            LookPreset sky = Preset(c.Rain == Rain.Sunny ? "day" : "overcast");
            _look.hour = (float)c.TimeOfDay;
            if (sky != null)
            {
                _look.cloudCover = sky.cloud_cover;
                _look.fogExtinctionPerKm = sky.fog_extinction_per_km;
                _look.fogScaleHeightM = sky.fog_scale_height_m;
            }
            _look.Apply();
            Wet(c, rateMmPerHour); // after the light: the rain's extinction takes the fog's colour
            Debug.Log($"[Flight] look: {SetupScreen.Clock(c.TimeOfDay)}, {c.Rain} as the {(sky != null ? sky.name : "scene's")} sky, cover {_look.cloudCover:0.##}, " +
                      $"sun {_look.State.SunElevationDeg:0.0}° up");
            Expose(c, rateMmPerHour, _look.State.SunElevationDeg);
        }

        // The scene's light on the camera's meter (w23-storm-and-rain design 3b.5): the clear sky's with the sun as high as the
        // scene draws it, under the rain's own cloud in a rain (its rate's, 3b.6). One light a flight, so the props, the
        // plants' pieces, the shutter's track and the rain's drops are exposed alike. It stays the stub's signal: the drawn
        // light's by that law, not the render's measure (the AE loop, p4-feed 1.7).
        void Expose(FlightChoices c, double rateMmPerHour, float sunDeg)
        {
            _overcast = c.Rain != Rain.Sunny;
            _light = RollingShutter.SceneLuminance(sunDeg, _overcast ? RainStreaks.CloudShare(rateMmPerHour, sunDeg) : 1.0);
            Meter();
            string sky = _overcast ? $"under the cloud of {rateMmPerHour:0.0} mm/h" : "under a clear sky";
            Debug.Log($"[Flight] light: the sun {sunDeg:0.0}° up {sky}, {_light:0.0} cd/m² on the meter's surface, {_signals.SceneLuminance:0.0} in the camera's frame now " +
                      $"(the stub's signal, from the drawn light), exposed {RollingShutter.ExposureS(_signals.SceneLuminance) * 1e3:0.000} ms");
        }

        // The AE meters its frame (design 3b.9): under the rain's cloud the sky in the picture is several times the ground, so
        // the camera's pitch sets what the meter reads, each drawn instant. The AE's lag is left out: the exposure follows the
        // pitch at once.
        void Meter()
        {
            float pitchUpDeg = Mathf.Asin(Mathf.Clamp(_body.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            _signals.Stub.SceneLuminance = (float)(_light * (_overcast ? RollingShutter.OvercastFrame(pitchUpDeg) : 1.0));
        }

        /// <summary>The sun's height as a scene with its own light draws it, degrees: its sun light's, else assumed.</summary>
        public static float SceneSunDeg()
        {
            Light sun = RenderSettings.sun;
            if (sun == null)
                foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && (sun == null || l.intensity > sun.intensity)) sun = l;
            return sun != null ? Mathf.Asin(Mathf.Clamp(-sun.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg : (float)RollingShutter.AssumedSunDeg;
        }

        // The wet look (w21-rain-on-camera 1.3, VIS-03): the sim's moisture for the rain, its drops' extinction at the rate, and
        // the sim's rigid surfaces for Severe rain's standing water. Sunny restores what a rain changed, and nothing else.
        void Wet(FlightChoices c, double rateMmPerHour)
        {
            SessionInputs inputs = Host.Inputs;
            WetSurfaces.Apply(WetSurfaces.LevelOf(c.Rain), rateMmPerHour, inputs?.Materials, inputs?.Surfaces);
        }

        // While the radio is awaited (before the first flight, or after a Fly or a Restart): the view from the chosen
        // start at the chosen time, once for each choice the setup hands over and once after each flight. The last
        // flight's drone, line and stand go, and its OSD values. LateUpdate places the camera (V's view) every frame.
        void Preview(SessionInputs inputs)
        {
            FlightChoices c = inputs.Choices;
            if (ReferenceEquals(c, _previewed)) return;
            _previewed = c;
            DryLens();
            _fiber.End();
            _legs.Bind(null, null);
            _props.Bind(null, null);
            if (_model != null) Destroy(_model);
            if (_stand != null) Destroy(_stand);
            StartPoint at = Array.Find(inputs.StartPoints, s => s.Name == c.StartPoint);
            if (at.Name == null) at = inputs.StartPoints[0];
            // Over the drawn terrain there (the farmland's hills), or the plane at 0 (the test range's ground).
            float ground = FarmlandExplore.Ground(gameObject.scene, (float)at.X, (float)at.Z, out float h) ? h : 0f;
            _body.SetPositionAndRotation(new Vector3((float)at.X, ground + PreviewHeightM, (float)at.Z), Quaternion.Euler(0f, (float)(at.Yaw * 180 / Math.PI), 0f));
            _signals.Osd.Reset(); // the OSD as before the first flight, disarmed, not the last flight's end
            _signals.Update(default, false, 0, 0, 0);
            Look(c, WetSurfaces.ClassMiddle(WetSurfaces.LevelOf(c.Rain)));
        }

        LookPreset Preset(string name)
        {
            foreach (TextAsset asset in _look.presets)
                if (asset != null && asset.name == name)
                    return LookPreset.FromJson(asset.text, asset.name);
            return null;
        }

        // This frame's keys over the flight (LateUpdate reads them first): V the view in every build (D-055), F the feed
        // in review builds, R the restart, C the noise and X the OSD's sticks (D-078), and the radio's restart switch,
        // which does what R does. None reaches the flight, whose keys are KeyboardFallback's.
        void Keys()
        {
            // The restart switch's flips the input thread counted since the last frame (w24-flight-fixes 1.7), taken
            // every frame, covered or not, so a flip made under the setup is dropped, not taken when it closes.
            bool restart = _restart.Flipped(AppRadio.Reader.RestartFlips, Covered);
            Keyboard k = Keyboard.current;
            if (Covered) return;
            if (k != null)
            {
                Pressed(k[ViewKey].wasPressedThisFrame, AppData.Review && k[FeedKey].wasPressedThisFrame, k[NoiseKey].wasPressedThisFrame,
                    k[SticksKey].wasPressedThisFrame);
                restart |= k[RestartKey].wasPressedThisFrame;
            }
            if (restart) Restart();
        }

        /// <summary>
        /// R (D-078, D-087), the radio's restart switch, and the pause's and the summary's Restart (w24-flight-fixes 1.7): the
        /// flight again from the same setup and start point, with a new seed and log, in every state: flying or paused (a
        /// lost link, a broken fiber, any failsafe stage, a crash), the flight ends by the pilot in this frame and the next
        /// starts (D-063: nothing else ends it); after End flight, from the summary, the next starts as well. The next is
        /// built off the frame (w25-async-start): the last flight's last frame stays drawn, "Starting the flight" over it,
        /// until it flies; an R while it builds does nothing. At most one a frame, whatever asked (RestartRule). Without the
        /// radio where the keyboard may not fly, the next waits for it; a flight already waiting for the radio is left to
        /// wait. A next flight that cannot start leaves the summary up with its error (FlightSessionHost.StartError) and
        /// Restart.
        /// </summary>
        public void Restart()
        {
            FlightSession session = Host != null ? Host.Session : null;
            if (session == null || Host.WaitingForRadio || session.State == SessionState.Ready || session.State == SessionState.Starting
                || !_restart.Take(Time.frameCount))
                return;
            Host.Restart();
        }

        /// <summary>Over the last frame while the next flight builds off the frame (w25-async-start).</summary>
        public const string StartingHint = "Starting the flight";

        /// <summary>The summary's line above Restart (w24-flight-fixes 1.7): R, and the radio's restart switch where it is,
        /// or where to set it.</summary>
        public static string RestartHint(ArmCalibration restartSwitch) => restartSwitch != null && restartSwitch.Control != ArmControl.None
            ? "Restart: R, or the radio's restart switch (" + restartSwitch.Where + ")"
            : "Restart: R  ·  set the radio's restart switch in Calibrate";

        /// <summary>A new flight's feed (D-087): whatever loss the last flight's feed was playing ends now, a recovering
        /// dropout (the fiber's dip or Godot's timer, D-085), the staged loss or the terminal blue, so the new flight's
        /// first field is the picture. The link's reading then counts the new flight's dips.</summary>
        public static void NewFlightFeed(FeedEvents events) => events?.Loss.Reset();

        /// <summary>What this frame's presses of the view, feed, noise and sticks keys do: the view flips between the lens
        /// and the chase view, the feed goes off or on, its noise off or on (the picture and the OSD stay), the OSD's stick
        /// overlay on or off. Nothing else.</summary>
        public void Pressed(bool view, bool feed, bool noise = false, bool sticks = false)
        {
            if (view) Chase = !Chase;
            if (feed && _rig != null) _rig.enabled = !_rig.enabled;
            if (noise) FeedNoise = !FeedNoise;
            if (sticks) StickOverlay = !StickOverlay;
            if (_rig != null) _rig.Noise = FeedNoise;
            _signals.Osd.StickOverlay = StickOverlay;
        }

        /// <summary>Esc over the flight (AppFlow routes it, one action a press): pause and resume, and the menu while no
        /// flight can start.</summary>
        public void Escape()
        {
            FlightSession session = Host.Session;
            if (session != null && session.State == SessionState.Flying) Host.Pause();
            else if (session != null && session.State == SessionState.Paused) Host.Resume();
            else if (session == null || Host.WaitingForRadio) MenuRequested?.Invoke();
        }

        // The ended flight's summary, read from its log on a worker thread (PostFlight reads the whole log).
        void Summarise(FlightSession session)
        {
            if (session.State != SessionState.Ended || _readFor == session.Flights) return;
            if (_reading == null)
            {
                string path = session.LogPath;
                SessionInputs inputs = Host.Inputs;
                _reading = Task.Run(() => PostFlight.Read(path, inputs.OpenWorld));
                return;
            }
            if (!_reading.IsCompleted) return;
            _readFor = session.Flights;
            if (_reading.IsFaulted)
            {
                _title = "The log could not be read";
                _lines = new List<string> { _reading.Exception?.GetBaseException().Message ?? "", "log " + session.LogPath };
                Debug.LogError("[Flight] summary: " + _lines[0]);
            }
            else
            {
                Summary = _reading.Result;
                _title = Title(Summary.End.Kind) + (Map != null ? "  ·  " + Map.Name : "");
                _lines = Summary.Lines();
                Debug.Log("[Flight] summary of flight " + session.Flights + ": " + string.Join(" | ", _lines));
            }
            _reading = null;
        }

        static string Title(FlightEndKind kind)
        {
            switch (kind)
            {
                case FlightEndKind.Pilot: return "Flight ended";
                case FlightEndKind.Fault: return "The flight stopped";
                default: return "The log was cut";
            }
        }

        void OnGUI()
        {
            if (Covered) return;
            FlightSession session = Host.Session;
            if (session == null)
            {
                if (Host.Problems.Count > 0) FlightScreens.Hint(Host.Problems[Host.Problems.Count - 1] + "  ·  Esc for the menu");
                return;
            }
            if (Host.WaitingForRadio)
            {
                FlightScreens.Hint("Connect the radio by USB, in joystick mode  ·  Esc for the menu");
                return;
            }
            switch (session.State)
            {
                case SessionState.Starting:
                    FlightScreens.Hint(StartingHint);
                    break;
                case SessionState.Flying:
                    if (!_armedOnce) FlightScreens.Hint(ArmHint(session.Input) + "  ·  V: 1st / 3rd person  ·  M: map  ·  Esc pauses");
                    break;
                case SessionState.Paused:
                    switch (FlightScreens.Pause())
                    {
                        case PauseChoice.Resume: Host.Resume(); break;
                        case PauseChoice.Restart: Restart(); break;
                        case PauseChoice.End: session.EndFlight(); break;
                    }
                    break;
                case SessionState.Ended:
                    string error = Host.StartError;
                    string title = error != null ? "The next flight could not start" : _lines != null ? _title : "Flight over";
                    switch (FlightScreens.Summary(title, _lines, RestartHint(Host.Inputs?.Calibration?.Restart), error))
                    {
                        case SummaryChoice.Restart: Restart(); break;
                        case SummaryChoice.Setup: SetupRequested?.Invoke(); break;
                        case SummaryChoice.Menu: MenuRequested?.Invoke(); break;
                    }
                    break;
            }
        }

        /// <summary>How the flight's input arms: the radio's switch (held off until seen off), or the development
        /// keyboard's Enter, a toggle, with its throttle (W up, S down) at the bottom.</summary>
        public static string ArmHint(InputSource input) => input == InputSource.Keyboard
            ? "Arm: Enter, with the throttle down (S)"
            : "Arm: switch off, then on, with the throttle down";

        void OnDisable()
        {
            Cursor.visible = true;
            WetLook.Restore(); // the rain's twins and keyword go with the flight
        }

        static Vector3 V(in Double3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
        static Quaternion Q(in Quat q) => new Quaternion((float)q.X, (float)q.Y, (float)q.Z, (float)q.W);
    }
}
