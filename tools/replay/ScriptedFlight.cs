using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Tether;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;

namespace Fpv450.Replay
{
    // The scripted flight that exercises the log end to end (physics-log, "Replay matches the flight"): drone.json at
    // its nominal loadout with its Betaflight 4.5 controller and propulsion (1.4), its drag in a stand-in wind (1.5;
    // Windy unless asked otherwise) and its contacts (1.6; with surfaces.json's table, p7a-ground 1.1, which the header
    // records and the replay checks), from rest on the stub's floor, or on a map's legs-on start point facing its heading
    // (--map, 1.6b). A pilot watching the published pose (SimPilot, as a pilot watches the feed) arms, climbs to 20 m,
    // flies a circuit with a sharp reverse every 15 s, comes back, lands on the slow glide path with the sticks held, cuts
    // the throttle after the touch and disarms. It is
    // flown either through the scheduler on a virtual clock, with three 40 ms process stalls for the hitches, or in real
    // time on the flight thread with the stick reports from an input thread. Both log through the ring and the flush
    // worker; the replay only needs the logged sticks.
    internal static class ScriptedFlight
    {
        public const ulong Seed = 0x450F;

        const long StartUs = 1000000;
        const long TickUs = 250;
        const long StallUs = 40000;
        static readonly long[] StallsAtUs = { StartUs + 30000000, StartUs + 60500000, StartUs + 90250000 };

        public sealed class Recorded
        {
            public LogEnd Counts;
            public long Bytes, HeaderBytes;
            public ulong Seed, DroneHash;
            public double WallSeconds;
            public Exception Fault;
            public string Landing = "";
            public string Line;

            /// <summary>A real-time flight's pacing by its name (FlightPacing.Name), and how late each step started behind its
            /// host time (FlightScheduler.Lags) with the scheduler's hitches: after the first SettleSteps, and in them (a
            /// flight no longer than that: the whole of it in Lags).</summary>
            public string Pacing = "";
            public StepTimeSummary Lags, EarlyLags;
            public long Hitches, EarlyHitches;
        }

        /// <summary>
        /// The steps a real-time flight's lags and hitches are reported apart for: its first 10 s (assumed). They are the
        /// runtime's more than the pacing's: the step's code is compiled as it first runs, tens of ms for the first step,
        /// and the lag cap drops that backlog.
        /// </summary>
        public const long SettleSteps = 10000;

        // On the flight thread, before the log: at step SettleSteps the lags so far are kept and the scheduler's started
        // afresh, and the hitches are counted on either side of it.
        sealed class Settling : IFlightRecorder
        {
            public IFlightRecorder Inner;
            public FlightScheduler Scheduler;
            public StepTimeSummary EarlyLags;
            public long Hitches, EarlyHitches;

            public void RecordStep(in FlightState state, in StickSample stick, in StepTrace trace, StepEvents events)
            {
                if (state.Step == SettleSteps)
                {
                    EarlyLags = Scheduler.Lags.Summary();
                    Scheduler.Lags.Reset();
                    EarlyHitches = Hitches;
                    Hitches = 0;
                }
                Inner.RecordStep(state, stick, trace, events);
            }

            public void RecordHitch(in Hitch hitch)
            {
                Hitches++;
                Inner.RecordHitch(hitch);
            }
        }

        sealed class VirtualClock : IHostClock
        {
            public long Now;
            public long NowUs() => Now;
        }

        /// <summary>
        /// The world a log names by its header's id: "floor" is the stub's floor; any other id is the repository's map
        /// maps/&lt;id&gt; (MapWorld.Load), as the app names its flights on the test range (FlightWorlds). Null when there is
        /// neither; where says what was opened, or why nothing was. The replay checks its content hash against the log's.
        /// </summary>
        public static FlightWorld OpenWorld(string id, out string where)
        {
            if (id == "floor")
            {
                where = "the stub's floor";
                return FlightWorld.Floor();
            }
            if (id == PadsWorld)
            {
                where = "the stub's floor with the damage flight's fabric and straw";
                return Pads();
            }
            if (id.Length == 0 || !id.All(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-' || c == '_'))
            {
                where = "it is not a map id";
                return null;
            }
            string placements = Repository(Path.Combine("maps", id, "placements.json"));
            if (placements == null)
            {
                where = "no maps/" + id + "/placements.json in a repository above " + Directory.GetCurrentDirectory();
                return null;
            }
            string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(placements)));
            try
            {
                where = "the map " + placements;
                return new FlightWorld(MapWorld.Load(root, id));
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is ArgumentException)
            {
                where = "the map " + placements + " cannot be loaded: " + e.Message;
                return null;
            }
        }

        /// <summary>The repository's drone.json, found from the working directory upwards; null when there is none.</summary>
        public static string RepositoryDrone() => Repository(Path.Combine("assets-src", "drone", "drone.json"));

        /// <summary>The repository's surfaces.json (p7a-ground 1.1), found the same way; null when there is none.</summary>
        public static string RepositorySurfaces() => Repository(Path.Combine("assets-src", "surfaces.json"));

        /// <summary>The repository's physics_materials.json, found as drone.json is; null when there is none.</summary>
        public static string RepositoryMaterials() => Repository(Path.Combine("assets-src", "physics_materials.json"));

        static string Repository(string relative)
        {
            for (string dir = Directory.GetCurrentDirectory(); dir != null; dir = Path.GetDirectoryName(dir))
            {
                string path = Path.Combine(dir, relative);
                if (File.Exists(path)) return path;
            }
            return null;
        }

        /// <summary>DroneSpec.ContentHash of the file, or 0 with problem set when it cannot be read or is not valid.</summary>
        public static ulong DroneHash(string path, out string problem)
        {
            try
            {
                problem = null;
                return DroneSpec.Parse(File.ReadAllText(path)).ContentHash;
            }
            catch (DroneSpecException e)
            {
                problem = e.Message;
            }
            catch (IOException e)
            {
                problem = "drone.json cannot be read: " + e.Message;
            }
            return 0;
        }

        /// <summary>SurfaceTable.Hash of the file, or 0 with problem set when it cannot be read or is not valid.</summary>
        public static ulong SurfacesHash(string path, out string problem)
        {
            try
            {
                problem = null;
                return SurfaceTable.Parse(File.ReadAllText(path)).Hash;
            }
            catch (FormatException e)
            {
                problem = e.Message;
            }
            catch (IOException e)
            {
                problem = "surfaces.json cannot be read: " + e.Message;
            }
            return 0;
        }

        /// <summary>PhysicsMaterials.Parse's hash of the file, or 0 with problem set when it cannot be read or is not valid.</summary>
        public static ulong MaterialsHash(string path, out string problem)
        {
            try
            {
                problem = null;
                PhysicsMaterials.Parse(File.ReadAllText(path), out ulong hash);
                return hash;
            }
            catch (FormatException e)
            {
                problem = e.Message;
            }
            catch (IOException e)
            {
                problem = "physics_materials.json cannot be read: " + e.Message;
            }
            return 0;
        }

        /// <summary>The repository's tether.json, found from the working directory upwards; null when there is none.</summary>
        public static string RepositoryTether() => Repository(TetherTable.RelativePath);

        /// <summary>TetherTable.ContentHash of the file, or 0 with problem set when it cannot be read or is not valid.</summary>
        public static ulong TetherHash(string path, out string problem)
        {
            try
            {
                problem = null;
                return TetherTable.Parse(File.ReadAllText(path)).ContentHash;
            }
            catch (TetherTableException e)
            {
                problem = e.Message;
            }
            catch (IOException e)
            {
                problem = "tether.json cannot be read: " + e.Message;
            }
            return 0;
        }

        /// <summary>
        /// The pilot: SimPilot on the published pose, with a plan. Disarmed on the floor to 0.2 s, armed with the throttle
        /// low to 0.5 s; up to 20 m by 12 s; then a 30 m circuit at 8 m/s, its target reversed for 0.6 s every 15 s (a full
        /// sharp reverse); from 80 s back over the start at 20 m; from 92 s down at 2 m/s, and at 0.5 m/s from 3 m; with
        /// the skids 0.1 m up the sticks are held (roll, pitch and yaw centred) through the touch; 0.5 s after the legs
        /// first compress the throttle is cut, and 2 s later the switch goes off (with DisarmAtTouch the switch goes off as
        /// they first compress, the rotors at the hover's speed). TX12 resolution on every axis. Every height and target is
        /// over the start's foot.
        /// </summary>
        sealed class Pilot
        {
            const double Cruise = 8, Radius = 30, Height = 20;
            readonly SimPilot _p;
            readonly Double3 _foot;
            readonly double _stand;
            StickSample _held;
            bool _holding;
            double _slowFrom = -1, _slowY, _touchAt = -1;
            readonly double _descent;

            public Pilot(FlightCore core, Double3 foot, Double3 nose, double stand, double descent)
            {
                _descent = descent;
                _p = new SimPilot(core.Controller, foot + new Double3(0, stand, 0)) { Period = 1, Heading = nose };
                _foot = foot;
                _stand = stand;
            }

            public string Landing = "";

            public bool DisarmAtTouch;

            public StickSample Sticks(double t, in PoseFrame pose, long hostUs)
            {
                if (t < 0.5) return new StickSample { HostUs = hostUs, Arm = t >= 0.2 };
                double clearance = pose.Position.Y - _foot.Y - _stand;
                if (_touchAt < 0 && _holding && (pose.LegCompression.RearRight > 0 || pose.LegCompression.FrontRight > 0
                    || pose.LegCompression.RearLeft > 0 || pose.LegCompression.FrontLeft > 0))
                {
                    _touchAt = t;
                    Landing = $"touched at {t:F3} s at {-pose.Velocity.Y:F3} m/s down";
                }
                StickSample s;
                if (_holding) s = _held;
                else
                {
                    if (t < 12)
                    {
                        _p.Target = _foot + new Double3(0, _stand + Math.Min(Height, 2 * (t - 0.5)), 0);
                    }
                    else if (t < 80)
                    {
                        double a = (t - 12) * Cruise / Radius;
                        Double3 along = new Double3(Math.Cos(a), 0, Math.Sin(a)) * Cruise;
                        if ((t - 12) % 15 >= 7 && (t - 12) % 15 < 7.6) along = along * -1;
                        _p.HoldVelocity = true;
                        _p.TargetVelocity = along;
                        _p.Target = _foot + new Double3(0, _stand + Height, 0);
                    }
                    else
                    {
                        _p.HoldVelocity = false;
                        double y = t < 92 ? Height : Math.Max(0, Height - 2 * (t - 92));
                        if (_slowFrom < 0 && t >= 92 && clearance < 3)
                        {
                            _slowFrom = t;
                            _slowY = clearance;
                        }
                        if (_slowFrom >= 0) y = _slowY - 0.8 - _descent * (t - _slowFrom);
                        _p.Target = _foot + new Double3(0, _stand + y, 0);
                    }
                    s = _p.Sticks(pose, hostUs);
                    if (_slowFrom >= 0 && clearance < 0.1 && pose.Velocity.Y < 0)
                    {
                        _holding = true;
                        _held = s;
                        _held.Roll = _held.Pitch = _held.Yaw = 0;
                        s = _held;
                    }
                }
                if (_touchAt >= 0 && t >= _touchAt + 0.5) s.Throttle = 0;
                if (_touchAt >= 0 && (DisarmAtTouch || t >= _touchAt + 2.5)) s.Arm = false;
                s.HostUs = hostUs;
                s.Roll = Axis(s.Roll);
                s.Pitch = Axis(s.Pitch);
                s.Yaw = Axis(s.Yaw);
                s.Throttle = Math.Round(Math.Clamp(s.Throttle, 0, 1) * 1000) / 1000;
                return s;
            }
        }

        static double Axis(double v) => Math.Round(Math.Clamp(v, -1, 1) * 500) / 500;

        // Each leg's state and set angle at the end (p7g-legs 1.2), or "elastic" without the legs' law.
        static string Legs(FlightCore core)
        {
            if (core.Contacts?.Legs == null) return "elastic";
            var parts = new string[LegDamage.Legs];
            for (int c = 0; c < LegDamage.Legs; c++)
            {
                Double3 set = core.Contacts.Legs.Set(c);
                parts[c] = $"{LegDamage.Names[c]} {core.Contacts.Legs.Flags(c)} {Math.Sqrt(set.X * set.X + set.Z * set.Z) * 180 / Math.PI:F2}°";
            }
            return string.Join(", ", parts);
        }

        public static Recorded Fly(string path, string dronePath, long steps, bool realtime, WindLevel wind = WindLevel.Windy, bool wakes = false,
            RainLevel rain = RainLevel.Sunny, bool canopy = false, string map = null, double[] footAt = null, string tetherPath = null,
            bool disarmAtTouch = false, double descent = 0.5, double coilLeft = -1, AirSpec atmosphere = null)
        {
            DroneSpec spec = DroneSpec.Parse(File.ReadAllText(dronePath));
            string materialsPath = RepositoryMaterials()
                ?? throw new FileNotFoundException("assets-src/physics_materials.json was not found");
            MaterialRow[] materials = PhysicsMaterials.Parse(File.ReadAllText(materialsPath), out ulong materialsHash);
            SurfaceTable surfaces = SurfaceTable.Parse(File.ReadAllText(RepositorySurfaces()
                ?? throw new FileNotFoundException("assets-src/surfaces.json was not found")));
            Loadout loadout = spec.Nominal;
            if (coilLeft >= 0) loadout.CoilPaidOut = spec.Coil.FiberLength - coilLeft; // --coil-left: the coil runs out, the line holds the drone (p7d-tether 1.8)
            ContactSpec contacts = spec.BuildContacts(loadout, materials, materialsHash, surfaces);
            contacts.Legs?.DrawStiffness(); // a pilot's flight: the hand-made legs as this seed drew them (w9-village-physics 2.9, D-086)
            double stand = 0; // the body origin's height standing on the floor, the skids unloaded
            foreach (ContactShape s in contacts.Shapes)
                if (s.Role == ContactRole.Support) stand = Math.Max(stand, s.Radius - s.A.Y);
            if (map != null && (wakes || canopy))
                throw new ArgumentException("--map " + map + " flies the map's own wind (WindSetup.ForMap): not with --wakes or --canopy");
            WindSetup air = WindSetup.Of(wind);
            // --wakes (p7c-wind 1.5): the wake grid's synthetic layout (a maple row along X through the start, with a gap,
            // and a solid house), so the replay rebuilds the grid and its worker's handovers from the header. --canopy: a
            // wooded strip as the wind harness's (16.6 m tall, 141 m wide, λ 0.3) through the start, along X, so the replay
            // rebuilds the canopy's flow from the header.
            if (wakes) air.Wakes = new WakeLayout { OriginX = -300, OriginZ = -300, NX = 300, NZ = 300, Volumes = Fpv450.Sim.Tests.WakeGridFixture.Volumes() };
            if (canopy)
                air.Canopies = new[]
                {
                    new CanopyStrip { CentreX = 0, CentreZ = 0, AxisDeg = 90, Length = 1000, Width = 141, Height = 16.6, FrontalAreaIndex = 0.3 },
                };
            // --map: the map's first legs-on start point off a stand, its foot and heading (D-019's yaw: the body turned
            // about +y, the nose's bearing (sin, 0, cos), as ContactScenarios.Site turns it), and the map's own wind
            // (WindSetup.ForMap: its obstacles' wakes, its belt's canopy and its cuts' cavity flow, as the app flies it).
            // --foot x,y,z,heading: that foot (world, m) and heading (degrees) instead, such as E01's run floor (p7c-wind 1.10).
            FlightWorld world = FlightWorld.Floor();
            Double3 foot = default, nose = new Double3(0, 0, 1);
            Quat attitude = Quat.Identity;
            if (map != null)
            {
                world = OpenWorld(map, out string where) ?? throw new ArgumentException("--map " + map + ": " + where);
                StartPoint start = Array.Find(((MapWorld)world.Query).StartPoints, p => p.LegsOn && !p.Stand);
                if (start.Id == null && footAt == null) throw new ArgumentException("--map " + map + ": no legs-on start point off a stand (give --foot)");
                foot = start.Position;
                double headingDeg = start.HeadingDeg;
                if (footAt != null)
                {
                    foot = new Double3(footAt[0], footAt[1], footAt[2]);
                    headingDeg = footAt[3];
                }
                air = WindSetup.ForMap((MapWorld)world.Query, wind);
                double heading = headingDeg * (Math.PI / 180);
                DetMath.SinCos(heading / 2, out double sin, out double cos);
                attitude = new Quat(0, sin, 0, cos);
                DetMath.SinCos(heading, out sin, out cos);
                nose = new Double3(sin, 0, cos);
            }
            var setup = new FlightSetup
            {
                Seed = Seed,
                World = world,
                Mass = spec.BuildMass(loadout),
                Propulsion = spec.BuildPropulsion(),
                Aero = spec.BuildAero(),
                Contacts = contacts,
                Wind = air,
                Asymmetry = spec.BuildAsymmetry(), // a pilot's flight: the motors as this seed drew them (p7b-airframe 1.1)
                Placement = spec.BuildPlacement(), // and the build as the pilot's hands set it (D-066, PHY-24)
                VortexRing = spec.BuildVortexRing(), // and the rotors' vortex rings (1.2)
                GroundEffect = spec.BuildGroundEffect(), // and their ground and ceiling effect and recirculation (1.3)
                RotorWake = spec.BuildRotorWake(), // and each rotor's own wake unsteadiness (D-064)
                Flapping = spec.BuildFlapping(), // and their edgewise-flow moments (1.3c)
                Interference = spec.BuildInterference(), // and each other's wake (1.3d)
                Modes = spec.BuildModes(), // and the airframe's modes (1.4)
                StartPosition = foot + new Double3(0, stand, 0),
                StartAttitude = attitude,
                Rain = rain,
                Air = atmosphere,
                CameraPosition = spec.CameraPosition,
            };
            // --line (p7d-tether 1.6): the fiber laid from the table's launch behind the start, drone.json's coil paying out.
            if (tetherPath != null)
            {
                setup.Tether = TetherTable.Parse(File.ReadAllText(tetherPath));
                setup.TetherCoilPart = spec.Coil.Part;
                setup.TetherSpoolMass = spec.Coil.SpoolMass;
            }
            else
            {
                // Without the line the props' stems still read the rotors' air by tether.json's law (w9-village-physics 2.13).
                string table = RepositoryTether();
                if (table != null) setup.StemAir = TetherTable.Parse(File.ReadAllText(table));
            }
            var core = new FlightCore(setup);
            LogHeader header = LogHeader.For(setup, core);
            header.Build = Host.Build;
            header.Isa = Host.Isa;
            header.WorldId = map ?? "floor";
            header.SetDrone(spec, loadout);

            var inbox = new StickInbox();
            var poses = new PoseBuffer();
            var pilot = new Pilot(core, foot, nose, stand, descent) { DisarmAtTouch = disarmAtTouch };
            var wall = Stopwatch.StartNew();
            var recorder = new FlightRecorder(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16), header);
            Exception fault;
            StepTimeSummary times = default, lags = default;
            string pacing = "";
            Settling settling = null;
            if (realtime)
                fault = RealTime(core, inbox, poses, recorder, steps, pilot, out times, out lags, out pacing, out settling);
            else
                fault = Virtual(core, inbox, poses, recorder, steps, pilot);
            recorder.Close(inbox.Dropped, times, core.Phases);
            return new Recorded
            {
                Counts = recorder.Counts,
                Bytes = new FileInfo(path).Length,
                HeaderBytes = header.Length,
                Seed = Seed,
                DroneHash = header.DroneHash,
                WallSeconds = wall.Elapsed.TotalSeconds,
                Fault = fault ?? recorder.Fault,
                Pacing = pacing,
                Lags = lags,
                EarlyLags = settling?.EarlyLags ?? default,
                Hitches = settling?.Hitches ?? 0,
                EarlyHitches = settling?.EarlyHitches ?? 0,
                Landing = pilot.Landing + $"; ends at {core.State.Position.Y - foot.Y - stand:F4} m over standing, {core.Trace.ContactsTouching} touching pairs, "
                    + $"{core.Contacts.ImpactCount} impacts, armed {core.State.Armed}, crashed {core.State.Crashed}; legs {Legs(core)}",
                Line = core.Tether == null ? null
                    : $"tether.json 0x{setup.Tether.ContentHash:X16}, G₀ {core.Tether.PeelEnergy:F4} J/m: {core.Tether.PaidOut:F2} m paid out, "
                        + $"{core.Tether.Chain.Count} nodes, {core.Tether.TrailCount} trail points; the chain's guards: {core.Tether.Chain.Corrections} extra solves, "
                        + $"{core.Tether.Chain.Clips} clips, {core.Tether.Chain.SafeSteps} safe steps, {core.Tether.Chain.MergeClips} merge clips, "
                        + $"{core.Tether.Chain.Wedges} wedges; "
                        + (core.Tether.Broken
                            ? $"broken at step {core.Tether.BrokenAt} by {core.Tether.LastBreak.Mechanism} at {(Fpv450.Sim.Tether.FiberMember)core.Tether.LastBreak.Kind}, "
                                + $"σ {core.Tether.LastBreak.Stress / 1e9:F3} GPa against {core.Tether.LastBreak.Strength / 1e9:F3}, the failsafe at stage {core.Failsafe?.Stage}"
                            : $"whole, the link's margin {core.Tether.Link?.Margin:F2} dB, {core.Tether.Link?.Dips} dips"),
            };
        }

        /// <summary>
        /// The graze (p7f-damage 1.3, `--record --graze`): on the test range, StrikeScenarios.Graze's flight with a pilot's effects
        /// on the seed: along H01_D's south wall at 2 m/s, the front-left rim asked 3 mm into the masonry for 0.3 s from its first
        /// strike, then back off and hover 3 s; every step logged as it is flown (no scheduler: the replay needs only the sticks).
        /// </summary>
        public static Recorded FlyGraze(string path, string dronePath, out string outcome)
        {
            DroneSpec spec = DroneSpec.Parse(File.ReadAllText(dronePath));
            FlightRecorder recorder = null;
            LogHeader header = null;
            var wall = Stopwatch.StartNew();
            Fpv450.Sim.Tests.StrikeScenarios.GrazeResult g = Fpv450.Sim.Tests.StrikeScenarios.Graze(spec, 2, 0.003, 0.3, 3, Seed, true,
                Fpv450.Sim.Tests.StrikeScenarios.Airframe(spec),
                (setup, core) =>
                {
                    header = LogHeader.For(setup, core);
                    header.Build = Host.Build;
                    header.Isa = Host.Isa;
                    header.WorldId = "test-range";
                    header.SetDrone(spec, spec.Nominal);
                    recorder = new FlightRecorder(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16), header);
                },
                (core, stick) => recorder.RecordStep(core.State, stick, core.Trace, core.Events));
            recorder.Close();
            outcome = g.Describe();
            return new Recorded
            {
                Counts = recorder.Counts,
                Bytes = new FileInfo(path).Length,
                HeaderBytes = header.Length,
                Seed = Seed,
                DroneHash = header.DroneHash,
                WallSeconds = wall.Elapsed.TotalSeconds,
                Fault = recorder.Fault,
                Landing = "none (a hover beside the wall)",
            };
        }

        /// <summary>
        /// The heavy case (r1-measurements 1.09, `--record --heavy`): HeavyFlight's script on hunter-09, the slow flights' setup,
        /// as flightbench's heavy-step flies it; every step logged as it is flown (no scheduler: the replay needs only the sticks),
        /// the core's phase times in the close block. Its log is the heavy case for `replay`, `flightbench --replay-step` and
        /// simbench.
        /// </summary>
        public static Recorded FlyHeavy(string path, string dronePath)
        {
            DroneSpec spec = DroneSpec.Parse(File.ReadAllText(dronePath));
            FlightWorld world = OpenWorld(HeavyFlight.Map, out string where) ?? throw new ArgumentException(HeavyFlight.Map + ": " + where);
            var flight = new HeavyFlight(spec, (MapWorld)world.Query);
            var core = new FlightCore(flight.Setup);
            flight.Begin(core);
            LogHeader header = LogHeader.For(flight.Setup, core);
            header.Build = Host.Build;
            header.Isa = Host.Isa;
            header.WorldId = HeavyFlight.Map;
            header.SetDrone(spec, flight.Loadout);
            var recorder = new FlightRecorder(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16), header);
            var wall = Stopwatch.StartNew();
            for (int k = 0; k < flight.Steps; k++)
            {
                StickSample stick = flight.Sticks(core);
                core.Advance(stick);
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
            }
            recorder.Close(0, default, core.Phases);
            string outcome = HeavyFlight.Outcome(core);
            core.Wind.Dispose();
            return new Recorded
            {
                Counts = recorder.Counts, Bytes = new FileInfo(path).Length, HeaderBytes = header.Length, Seed = header.Seed, DroneHash = header.DroneHash,
                WallSeconds = wall.Elapsed.TotalSeconds, Fault = recorder.Fault, Line = outcome,
            };
        }

        /// <summary>The stub's floor with the materials of the legs' damage flight's cushion and pad (p7g-legs 1.3).</summary>
        public const string PadsWorld = "floor-pads";

        static FlightWorld Pads() => new FlightWorld(new FloorWorld(0, "belt_bare", "steel", "timber", "fabric", "straw"));

        static RuntimeObject Slab(FlightWorld world, string name, string material, Double3 centre, Double3 half) => new RuntimeObject(name, new[]
        {
            new ShapeGeometry
            {
                Kind = ShapeKind.Box, Center = centre, AxisX = new Double3(1, 0, 0), AxisY = new Double3(0, 1, 0), AxisZ = new Double3(0, 0, 1),
                HalfExtents = half, Material = world.Query.MaterialId(material),
            },
        });

        /// <summary>
        /// p7g-legs 1.3's damage flight (the spec's "Replay through a broken and a detached leg"): the drone's free body (no
        /// propulsion, the throttle cut) at its nominal loadout, seed 11, 0.385 m up over a 0.125 m straw pad, rising at 6 m/s
        /// with leg_rr's skid overhang under a steel bar (1.2's "A leg comes off": its clamp lets the tube slide out), a 1.5 m
        /// fabric cushion (the damped mattress row) 0.1 m over the drone's top to take the rise, then down onto the pad: leg_rr
        /// lost, leg_fr broken, leg_rl and leg_fl bent, their pieces loose. 4 s, logged through the recorder.
        /// </summary>
        public static Recorded FlyLegs(string path, string dronePath)
        {
            DroneSpec spec = DroneSpec.Parse(File.ReadAllText(dronePath));
            string materialsPath = Repository(Path.Combine("assets-src", "physics_materials.json"))
                ?? throw new FileNotFoundException("assets-src/physics_materials.json was not found");
            MaterialRow[] materials = PhysicsMaterials.Parse(File.ReadAllText(materialsPath), out ulong materialsHash);
            FlightWorld world = Pads();
            const double pad = 0.125, y0 = 0.26 + pad, gap = 0.1;
            Double3 foot = spec.BuildContacts(spec.Nominal, materials, materialsHash).Legs.Foot[0];
            double skidTop = y0 + foot.Y + 0.015;
            var setup = new FlightSetup
            {
                Seed = 11, World = world, Mass = spec.BuildMass(spec.Nominal), Contacts = spec.BuildContacts(spec.Nominal, materials, materialsHash),
                StartPosition = new Double3(0, y0, 0), StartVelocity = new Double3(0, 6, 0),
                RuntimeObjects = new[]
                {
                    Slab(world, "bar", "steel", new Double3(foot.X, skidTop + 0.012, foot.Z - 0.06), new Double3(0.03, 0.01, 0.01)),
                    Slab(world, "cushion", "fabric", new Double3(0, y0 + 0.11 + gap + 0.75, 0), new Double3(1.5, 0.75, 1.5)),
                    Slab(world, "pad", "straw", new Double3(0, pad / 2, 0), new Double3(1.5, pad / 2, 1.5)),
                },
            };
            var core = new FlightCore(setup);
            LogHeader header = LogHeader.For(setup, core);
            header.Build = Host.Build;
            header.Isa = Host.Isa;
            header.WorldId = PadsWorld;
            header.SetDrone(spec, spec.Nominal);
            var recorder = new FlightRecorder(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16), header);
            var wall = Stopwatch.StartNew();
            for (int k = 0; k < 4000; k++)
            {
                var stick = new StickSample { HostUs = StartUs + k * FlightCore.StepUs };
                core.Advance(stick);
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
            }
            recorder.Close();
            int pieces = core.Loose.Count;
            return new Recorded
            {
                Counts = recorder.Counts, Bytes = new FileInfo(path).Length, HeaderBytes = header.Length, Seed = setup.Seed, DroneHash = header.DroneHash,
                WallSeconds = wall.Elapsed.TotalSeconds, Fault = recorder.Fault,
                Landing = $"legs {Legs(core)}; {pieces} pieces loose; crashed {core.State.Crashed}",
            };
        }

        /// <summary>
        /// The tipped landing (p7f-damage 1.3's soil carve, `--record --tip [--disarm]`): on the test range's S04 soil at its track
        /// start, in rain, StrikeScenarios.TippedLanding's flight with surfaces.json: from a hover, 0.5 m/s down and 2.5 m/s across
        /// the skids, the throttle cut (or the drone disarmed) at the touch, so the drone rolls over and its lower props carve the
        /// soil; every step logged as it is flown (no scheduler: the replay needs only the sticks).
        /// </summary>
        public static Recorded FlyTip(string path, string dronePath, RainLevel rain, bool disarm, out string outcome)
        {
            DroneSpec spec = DroneSpec.Parse(File.ReadAllText(dronePath));
            SurfaceTable surfaces = SurfaceTable.Parse(File.ReadAllText(RepositorySurfaces()
                ?? throw new FileNotFoundException("assets-src/surfaces.json was not found")));
            FlightRecorder recorder = null;
            LogHeader header = null;
            var wall = Stopwatch.StartNew();
            FlightWorld world = Fpv450.Sim.Tests.StrikeScenarios.BeltWorld(out Double3 at);
            Fpv450.Sim.Tests.StrikeScenarios.TipResult t = Fpv450.Sim.Tests.StrikeScenarios.TippedLanding(spec, world, at, rain, surfaces, disarm,
                started: (setup, core) =>
                {
                    header = LogHeader.For(setup, core);
                    header.Build = Host.Build;
                    header.Isa = Host.Isa;
                    header.WorldId = "test-range";
                    header.SetDrone(spec, spec.Nominal);
                    recorder = new FlightRecorder(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16), header);
                },
                stepped: (core, stick) => recorder.RecordStep(core.State, stick, core.Trace, core.Events));
            recorder.Close();
            outcome = t.Describe();
            return new Recorded
            {
                Counts = recorder.Counts,
                Bytes = new FileInfo(path).Length,
                HeaderBytes = header.Length,
                Seed = header.Seed,
                DroneHash = header.DroneHash,
                WallSeconds = wall.Elapsed.TotalSeconds,
                Fault = recorder.Fault,
                Landing = "tipped over onto S04's soil",
            };
        }

        static Exception Virtual(FlightCore core, StickInbox inbox, PoseBuffer poses, FlightRecorder recorder, long steps, Pilot pilot)
        {
            var clock = new VirtualClock { Now = StartUs };
            var scheduler = new FlightScheduler(core, inbox, poses, clock, recorder);
            scheduler.Begin(StartUs);
            long report = StartUs - 2000;
            for (int i = 0, t = 0; core.State.Step < steps; t++)
            {
                long now = StartUs + t * TickUs;
                clock.Now = now;
                for (; report <= now; i++)
                {
                    inbox.TryWrite(pilot.Sticks((report - StartUs) * 1e-6, poses.Read().Current, report));
                    report += 3700 + i * 131 % 600;
                }
                if (!Stalled(now)) scheduler.RunDue(now);
            }
            return null;
        }

        static bool Stalled(long now)
        {
            foreach (long at in StallsAtUs)
                if (now >= at && now < at + StallUs)
                    return true;
            return false;
        }

        static Exception RealTime(FlightCore core, StickInbox inbox, PoseBuffer poses, FlightRecorder recorder, long steps, Pilot pilot,
            out StepTimeSummary times, out StepTimeSummary lags, out string pacing, out Settling settling)
        {
            using (Host.FineTimer())
            {
                IHostClock clock = HostClock.Instance;
                settling = new Settling { Inner = recorder };
                var scheduler = settling.Scheduler = new FlightScheduler(core, inbox, poses, clock, settling);
                long start = clock.NowUs() + 20000;
                bool stop = false;
                var input = new Thread(() =>
                {
                    while (!Volatile.Read(ref stop))
                    {
                        long now = clock.NowUs();
                        inbox.TryWrite(pilot.Sticks((now - start) * 1e-6, poses.Read().Current, now));
                        Thread.Sleep(4);
                    }
                }) { Name = "scripted pilot", IsBackground = true };
                input.Start();
                scheduler.Start(start);
                while (core.State.Step < steps && scheduler.Fault == null)
                    Thread.Sleep(50);
                scheduler.Stop();
                Volatile.Write(ref stop, true);
                input.Join();
                times = scheduler.Times.Summary();
                lags = scheduler.Lags.Summary();
                pacing = scheduler.Pacing.Name;
                return scheduler.Fault;
            }
        }
    }
}
