using Fpv450.App.Session;
using Fpv450.Feed;
using Fpv450.Sim;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Wind;
using UnityEngine;

namespace Fpv450.App
{
    /// <summary>
    /// The rain in the air from the flight (w23-storm-and-rain 1.3, design 3, D-145): for each flight, <see cref="RainAir"/>
    /// begun with the flight's rain (RainField's rate and its preset's drop spectrum, none when Sunny) and seed; each drawn
    /// frame, the drops at the frame's flight time (the PAL field's reference instant in the FPV view, FlightScene.DrawnStep)
    /// with the flight's wind at the corners of a box about the camera (PlantAir on the flight's own field, as the plants read
    /// it), the camera's velocity from the pose drawn, and the camera's exposure under the rain's cloud at the sun's height as
    /// drawn (the feed's own signal once it is measured). Render side only: nothing here reaches the flight.
    /// <c>-rainair 0</c> draws no drop in the air (the frame rate's A/B: its before).
    /// </summary>
    [DefaultExecutionOrder(110)] // after FlightScene has placed the drone and the camera for the frame
    public sealed class RainView : MonoBehaviour
    {
        /// <summary>False with <c>-rainair 0</c>.</summary>
        public static readonly bool On = Arg("-rainair");

        FlightScene _flight;
        LookSetup _look;
        Light _sun;
        PlantAir _air;
        double _rate;
        Terrain[] _terrains = new Terrain[0];
        int _built = -1;
        readonly Vector3[] _wind = new Vector3[RainAir.WindCorners];
        readonly float[] _ground = new float[4];

        /// <summary>The exposure the last drawn frame's drops took, s (the captures' and the tests').</summary>
        public double ExposureS { get; private set; }

        void Start()
        {
            _flight = GetComponent<FlightScene>();
            _look = FindFirstObjectByType<LookSetup>(FindObjectsInactive.Include);
            _sun = RenderSettings.sun;
            if (_sun == null)
                foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && (_sun == null || l.intensity > _sun.intensity)) _sun = l;
        }

        void LateUpdate()
        {
            FlightSession session = _flight != null && _flight.Host != null ? _flight.Host.Session : null;
            if (session == null || session.Flights == 0)
            {
                Stop();
                return;
            }
            if (session.Flights != _built) Build(session);
            if (!RainAir.On || _flight.DrawnStep < 0) return; // Sunny, or the last flight's pose still
            Transform eye = _flight.Eye;
            Camera camera = eye != null ? eye.GetComponent<Camera>() : null;
            if (camera == null || !camera.enabled) return; // a held field: nothing is drawn this frame

            long step = _flight.DrawnStep;
            double time = step * FlightCore.Dt;
            PoseFrame pose = session.Poses.TryRead(step, out PoseFrame held) ? held : _flight.Pose;
            // The camera's velocity: the body's, and at the lens the lever arm's (the chase camera rides the body's alone).
            Double3 velocity = pose.Velocity;
            if (!_flight.Chase)
            {
                Vector3 mount = _flight.CameraMount;
                velocity = velocity + pose.Attitude.Rotate(Double3.Cross(pose.BodyRate, new Double3(mount.x, mount.y, mount.z)));
            }

            // The wind at the box's corners: 4 columns, each over its own ground, at the box's floor and top.
            Vector3 at = eye.position;
            float half = (float)(RainStreaks.WindBoxM / 2), floor = float.NegativeInfinity;
            for (int c = 0; c < 4; c++)
            {
                _ground[c] = Ground(at.x + ((c & 1) != 0 ? half : -half), at.z + ((c & 2) != 0 ? half : -half));
                floor = Mathf.Max(floor, _ground[c]);
            }
            float low = Mathf.Max(at.y - half, floor + (float)RainStreaks.WindFloorM), high = Mathf.Max(at.y + half, low + 1f);
            Vector3 windAtCamera = Vector3.zero;
            if (_air != null)
            {
                _air.Begin(time);
                for (int i = 0; i < RainAir.WindCorners; i++)
                {
                    int column = (i & 1) | ((i & 4) >> 1); // x + 2·z
                    var point = new Double3(at.x + ((i & 1) != 0 ? half : -half), (i & 2) != 0 ? high : low, at.z + ((i & 4) != 0 ? half : -half));
                    _wind[i] = V(_air.Air(point, _ground[column]));
                }
                windAtCamera = V(_air.Air(new Double3(at.x, at.y, at.z), Ground(at.x, at.z)));
            }

            float measured = _flight.Signals.SceneLuminance;
            ExposureS = measured > 0f ? RollingShutter.ExposureS(measured) : RainStreaks.ExposureS(_rate, SunElevationDeg());
            FpvCamera rig = eye.GetComponent<FpvCamera>();
            bool feed = rig != null && rig.Running;
            RainAir.Frame(new RainAirFrame
            {
                Camera = camera,
                TimeS = time,
                CameraVelocity = V(velocity),
                WindAtCamera = windAtCamera,
                WindBoxMin = new Vector3(-half, low - at.y, -half),
                WindBoxSize = new Vector3(2f * half, high - low, 2f * half),
                ExposureS = ExposureS,
                RowTimed = _flight.FieldLatched,
                Feed = feed ? rig.settings : null,
                RenderCoverage = feed ? rig.RenderCoverage : 0f,
            }, _wind);
        }

        // A new flight's rain: its rate and spectrum, or none (Sunny: nothing is begun, so nothing is drawn).
        void Build(FlightSession session)
        {
            Stop();
            _built = session.Flights;
            FlightCore core = session.Core;
            RainField rain = core != null ? core.Rain : null;
            if (rain == null)
            {
                Debug.Log("[Rain] flight " + session.Flights + ": Sunny, no drop is drawn in the air");
                return;
            }
            if (!On)
            {
                Debug.Log("[Rain] -rainair 0: no drop is drawn in the air");
                return;
            }
            RainPreset p = rain.Preset;
            _rate = rain.RateMmPerHour;
            if (!RainAir.Begin(rain.RateMmPerHour, p.DropScale, p.DropExponent, p.FallA, p.FallB, p.FallC, session.Seed, FeedSettings.Load()))
                return;
            _air = new PlantAir(core.Wind);
            _terrains = Terrain.activeTerrains;
            Debug.Log($"[Rain] flight {session.Flights}: {rain.RateMmPerHour:0.0} mm/h in the air, {RainAir.Drops} drops in {RainAir.Bins.Length} windows " +
                      $"(the largest {RainAir.Bins[RainAir.Bins.Length - 1].Side:0.0} m across), exposed {RainStreaks.ExposureS(_rate, SunElevationDeg()) * 1e3:0.00} ms " +
                      $"under the rain's own cloud with the sun {SunElevationDeg():0.0}° up");
        }

        void Stop()
        {
            RainAir.End();
            _air = null;
            _built = -1;
        }

        void OnDisable() => Stop();

        // The sun's height as the scene draws it, degrees: the look's, else the scene's sun light's, else assumed.
        float SunElevationDeg()
        {
            if (_look != null) return _look.State.SunElevationDeg;
            if (_sun != null) return Mathf.Asin(Mathf.Clamp(-_sun.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            return (float)RollingShutter.AssumedSunDeg;
        }

        // The drawn ground's height under a point, m: the terrain there (the farmland's hills, the sim's heightfield), or the
        // plane at 0 (the test range's ground), as FlightScene's preview takes it.
        float Ground(float x, float z)
        {
            for (int i = 0; i < _terrains.Length; i++)
            {
                Terrain t = _terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 o = t.transform.position, size = t.terrainData.size;
                if (x < o.x || z < o.z || x > o.x + size.x || z > o.z + size.z) continue;
                return t.SampleHeight(new Vector3(x, 0f, z)) + o.y;
            }
            return 0f;
        }

        static bool Arg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return !(i >= 0 && i + 1 < args.Length && args[i + 1] == "0");
        }

        static Vector3 V(in Double3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
    }
}
