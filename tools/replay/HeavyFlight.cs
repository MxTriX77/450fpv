using System;
using System.IO;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Tether;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;

namespace Fpv450.Replay
{
    // The heavy case (r1-measurements 1.09, design decision 8; the physics audit's P9): the pilot's slow flights as a scripted,
    // seeded flight anyone can repeat, so the speed lane has one public heavy case. flightbench's `--bench heavy-step` times it
    // (HeavyStepCase) and `replay --record <log> --heavy` logs it, from this one script; both compile this file.
    // - Its world and loadout are the slow flights' own (measured, the audit's §1.1 and §1.4: every slow flight is hunter-09,
    //   Severe wind, Severe rain, 1.5 kg, the legs on, the line on), set up as the app sets up a flight (SessionSetup.Build): the
    //   map's legs-on start point, the drone standing on the ground there level at its heading, the map's own wind (its wakes,
    //   canopy and cuts: WindSetup.ForMap), the legs' stiffness drawn from the seed, the line laid from tether.json's launch
    //   behind the start, the coil full. The builder's controller settings.
    // - Its stretches are flight A's that cost (the audit's §1.2 "by flight phase"): standing armed in the spawn's grass for
    //   Stand s (flight A's first 2 s, the stems on the legs and the idling props), a climb over the spawn to Height, then a low
    //   pass at Height over the grass: first along the slalom's north-west side ("run-in"), then from the north house's west end
    //   along the backs of the north and north-east houses, east of the cone lane, round the south end of the south house and
    //   up its porch side ("buildings"), with the brake to rest at its end and Hold s there. The legs keep 6.6–10 m from the
    //   houses (their porches and eaves included), 3.5 m or more from every other placed object's footprint (the gates' and
    //   frames' taken as 2 m discs, assumed) and 4.6 m from the race's ribbons (positions from maps/hunter-09's placements and
    //   layout, measured), so the drone meets nothing and the line lies in the grass beside the buildings; the one object
    //   nearer is the concrete block beside the spawn, which the climb leaves under it.
    // - The pilot: SimPilot on the core's state, the nose along each leg, the route's point at its speed with a pull onto it
    //   (as FarmlandLineCase flies its route), the height Height over the ground at the route's point; and, because SimPilot
    //   holds height on a proportional throttle (an offset of (hover stick − 0.5) / 0.1 m at a hover), a slow integrator on its
    //   throttle base from the route's start, so the pass holds Height and not a metre under it. TX12 resolution on every axis.
    // + − × ÷, √ and DetMath only, so the sticks are the same bits in any compiler (simbench, 1.11); nothing in Sticks allocates.
    internal sealed class HeavyFlight
    {
        public const string Map = "hunter-09";

        /// <summary>The flight's seed (assumed: any; the stream draws the wind, the legs, the motors and the line's strengths).</summary>
        public const ulong Seed = 1;

        /// <summary>The slow flights' payload, kg (measured).</summary>
        public const double Payload = 1.5;

        // The schedule, s: armed at ArmAt (as the scripted flights), standing to Stand (§1.2's first stretch of flight A, its first
        // 2 s on the ground in grass), the climb's target rising ClimbRate to Height for Climb s, Hold s at the route's end (assumed).
        public const double ArmAt = 0.2, Stand = 2, ClimbRate = 1, Climb = 2, Hold = 1;

        /// <summary>
        /// The pass's height of the body's origin over the ground, m (assumed): the hubs under PropStems.StemWakeTop (2.5 m),
        /// so the props' stems and their wash on the grass are on, as in flight A's low stretches (the audit's §1.2: the stems
        /// 157 µs a step there against 54 away from things), with the legs' feet clear of the drawn grass's tops.
        /// </summary>
        public const double Height = 2;

        // The route's speed, m/s, its acceleration from rest and its brake to rest, m/s², and the pull onto it, 1/s (assumed:
        // TurnsCase's low turns fly 6.5 m/s; the pull is FarmlandLineCase's).
        public const double Speed = 6, Accel = 1.5, Brake = 2.4, Pull = 0.5;

        /// <summary>The throttle base's integrator, stick per m·s of height error (assumed: it trims the hover's offset in about
        /// 2 s, slow beside SimPilot's height loop, whose Routh margin it keeps about 3×), and its bounds.</summary>
        public const double ThrottleIntegral = 0.05, ThrottleLo = 0.2, ThrottleHi = 0.9;

        /// <summary>The route after the spawn and the first leg along its heading (FirstLeg m), world X, Z, m (chosen from the
        /// map's placements: see the class comment).</summary>
        static readonly XZ[] Fixed =
        {
            new XZ(406, 488), new XZ(426, 514), new XZ(452, 534), new XZ(478, 552), new XZ(512, 554), new XZ(528, 540),
            new XZ(538, 522), new XZ(538, 470), new XZ(530, 450), new XZ(530, 430), new XZ(525, 421), new XZ(513, 421),
            new XZ(507, 428), new XZ(506, 446), new XZ(504, 462),
        };

        /// <summary>The first leg, m, along the start's heading: the drone leaves its line's launch nose first.</summary>
        public const double FirstLeg = 5;

        /// <summary>The route's point where the stretch along the buildings begins, counting the spawn as 0 (Fixed's (478, 552),
        /// off the north house's west end).</summary>
        public const int BuildingsFrom = 5;

        public enum Stretch { Standing, Climb, RunIn, Buildings }

        public static readonly string[] StretchNames = { "standing in grass", "the climb", "the run-in", "along the buildings" };

        public readonly FlightSetup Setup;
        public readonly Loadout Loadout;
        public readonly MapWorld World;

        /// <summary>The flight's steps.</summary>
        public readonly int Steps;

        /// <summary>The route's length, m.</summary>
        public readonly double Length;

        readonly Double3 _foot, _nose;
        readonly double _stand;
        readonly XZ[] _route;
        readonly double[] _at; // the route's distance at each point
        readonly XZ[] _here = new XZ[1];
        readonly GroundSample[] _ground = new GroundSample[1];
        SimPilot _pilot;

        /// <summary>The flight's setup on the map (hunter-09, from MapWorld.Load) with drone.json's spec.</summary>
        public HeavyFlight(DroneSpec spec, MapWorld map)
        {
            World = map;
            StartPoint start = Array.Find(map.StartPoints, p => p.LegsOn && !p.Stand);
            if (start.Id == null) throw new ArgumentException(Map + " has no legs-on start point off a stand");
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong materialsHash);
            SurfaceTable surfaces = SurfaceTable.Parse(File.ReadAllText(Path.Combine(RangeScenarios.Root, SurfaceTable.RelativePath)));
            Loadout = new Loadout { Payload = Payload, Legs = true, CoilPaidOut = 0 };
            ContactSpec contacts = spec.BuildContacts(Loadout, materials, materialsHash, surfaces);
            contacts.Legs?.DrawStiffness(); // a pilot's flight: the hand-made legs as this seed draws them (SessionSetup.Build)
            _stand = 0; // the body's origin over the ground standing on the legs, unloaded (SessionSetup.Standing)
            foreach (ContactShape s in contacts.Shapes)
                if (s.Role == ContactRole.Support)
                    _stand = DetMath.Max(_stand, s.Radius - DetMath.Min(s.A.Y, s.B.Y));
            _here[0] = new XZ(start.Position.X, start.Position.Z);
            map.SampleGround(_here, _ground);
            _foot = new Double3(start.Position.X, _ground[0].Height, start.Position.Z);
            double heading = start.HeadingDeg * (3.141592653589793 / 180); // D-019: positive turns north towards east
            DetMath.SinCos(heading / 2, out double sinHalf, out double cosHalf);
            DetMath.SinCos(heading, out double sin, out double cos);
            _nose = new Double3(sin, 0, cos);

            _route = new XZ[Fixed.Length + 2];
            _route[0] = new XZ(_foot.X, _foot.Z);
            _route[1] = new XZ(_foot.X + FirstLeg * sin, _foot.Z + FirstLeg * cos);
            Array.Copy(Fixed, 0, _route, 2, Fixed.Length);
            _at = new double[_route.Length];
            for (int i = 1; i < _route.Length; i++) _at[i] = _at[i - 1] + Distance(_route[i - 1], _route[i]);
            Length = _at[_route.Length - 1];
            Steps = (int)Math.Round((Stand + Climb + RouteSeconds() + Hold) * 1000);

            Setup = new FlightSetup
            {
                Seed = Seed,
                World = new FlightWorld(map),
                Mass = spec.BuildMass(Loadout),
                Propulsion = spec.BuildPropulsion(),
                Aero = spec.BuildAero(),
                Wind = WindSetup.ForMap(map, WindLevel.Severe),
                Rain = RainLevel.SevereThunderstorm,
                RainWithoutStorm = true, // model 109's Severe rain alone, so the bench stays comparable (w23-storm-and-rain 2.8)
                CameraPosition = spec.CameraPosition,
                Contacts = contacts,
                Asymmetry = spec.BuildAsymmetry(),
                Placement = spec.BuildPlacement(),
                VortexRing = spec.BuildVortexRing(),
                GroundEffect = spec.BuildGroundEffect(),
                RotorWake = spec.BuildRotorWake(),
                Flapping = spec.BuildFlapping(),
                Interference = spec.BuildInterference(),
                Modes = spec.BuildModes(),
                StartPosition = _foot + new Double3(0, _stand, 0),
                StartAttitude = new Quat(0, sinHalf, 0, cosHalf),
                Tether = TetherTable.Parse(File.ReadAllText(Path.Combine(RangeScenarios.Root, TetherTable.RelativePath))),
                TetherCoilPart = spec.Coil.Part,
                TetherSpoolMass = spec.Coil.SpoolMass,
            };
        }

        /// <summary>The route's seconds from rest to rest.</summary>
        double RouteSeconds()
        {
            double ta = Speed / Accel, sa = 0.5 * Speed * ta, sb = Speed * Speed / (2 * Brake);
            return ta + (Length - sa - sb) / Speed + Speed / Brake;
        }

        /// <summary>The route's distance τ s after its start and the speed there: from rest at Accel to Speed, then on, then at
        /// Brake to rest at the route's end.</summary>
        double Progress(double tau, out double speed)
        {
            double ta = Speed / Accel, sa = 0.5 * Speed * ta, sb = Speed * Speed / (2 * Brake), tc = ta + (Length - sa - sb) / Speed;
            if (tau < ta)
            {
                speed = Accel * tau;
                return 0.5 * Accel * tau * tau;
            }
            if (tau < tc)
            {
                speed = Speed;
                return sa + Speed * (tau - ta);
            }
            double u = tau - tc;
            if (u < Speed / Brake)
            {
                speed = Speed - Brake * u;
                return Length - sb + Speed * u - 0.5 * Brake * u * u;
            }
            speed = 0;
            return Length;
        }

        /// <summary>The stretch the step that starts at state step `step` belongs to.</summary>
        public Stretch StretchOf(long step)
        {
            double t = step * FlightCore.Dt;
            if (t < Stand) return Stretch.Standing;
            if (t < Stand + Climb) return Stretch.Climb;
            return Progress(t - Stand - Climb, out _) < _at[BuildingsFrom] ? Stretch.RunIn : Stretch.Buildings;
        }

        /// <summary>The pilot of this flight on its core; call once, right after the core is built.</summary>
        public void Begin(FlightCore core) => _pilot = new SimPilot(core.Controller, _foot + new Double3(0, _stand, 0)) { Heading = _nose };

        /// <summary>The sticks for the core's next step.</summary>
        public StickSample Sticks(FlightCore core)
        {
            ref readonly FlightState state = ref core.State;
            double t = state.Step * FlightCore.Dt;
            long hostUs = state.Step * FlightCore.StepUs;
            if (t < Stand) return new StickSample { HostUs = hostUs, Arm = t >= ArmAt };
            if (t < Stand + Climb)
            {
                _pilot.HoldVelocity = false;
                _pilot.Target = _foot + new Double3(0, DetMath.Min(Height, _stand + ClimbRate * (t - Stand)), 0);
            }
            else
            {
                double s = Progress(t - Stand - Climb, out double speed);
                int leg = 1;
                while (leg < _route.Length - 1 && s > _at[leg]) leg++;
                XZ a = _route[leg - 1], b = _route[leg];
                double l = _at[leg] - _at[leg - 1], f = DetMath.Min(1, (s - _at[leg - 1]) / l);
                var at = new XZ(a.X + (b.X - a.X) * f, a.Z + (b.Z - a.Z) * f);
                _here[0] = at;
                World.SampleGround(_here, _ground);
                var along = new Double3((b.X - a.X) / l, 0, (b.Z - a.Z) / l);
                _pilot.Target = new Double3(at.X, _ground[0].Height + Height, at.Z);
                _pilot.Heading = along;
                _pilot.HoldVelocity = speed > 0;
                if (speed > 0)
                    _pilot.TargetVelocity = new Double3(along.X * speed + Pull * (at.X - state.Position.X), 0, along.Z * speed + Pull * (at.Z - state.Position.Z));
                double trim = _pilot.ThrottleBase + ThrottleIntegral * (_pilot.Target.Y - state.Position.Y) * FlightCore.Dt;
                _pilot.ThrottleBase = trim < ThrottleLo ? ThrottleLo : trim > ThrottleHi ? ThrottleHi : trim;
            }
            StickSample k = _pilot.Sticks(core, hostUs);
            k.Roll = Axis(k.Roll);
            k.Pitch = Axis(k.Pitch);
            k.Yaw = Axis(k.Yaw);
            k.Throttle = Math.Round(Math.Clamp(k.Throttle, 0, 1) * 1000) / 1000;
            return k;
        }

        /// <summary>Whether the line is whole and the drone up.</summary>
        public static bool Whole(FlightCore core) => !core.Tether.Broken && !core.State.Crashed;

        /// <summary>The line and the drone at the end.</summary>
        public static string Outcome(FlightCore core)
        {
            FiberLine line = core.Tether;
            return $"the line {line.PaidOut:F1} m paid out, {line.Chain.Count} nodes, {line.TrailCount} trail points"
                + (line.Broken ? $", broken at step {line.BrokenAt} ({line.LastBreak.Mechanism})" : ", whole")
                + (core.State.Crashed ? ", the drone crashed" : ", the drone up");
        }

        static double Axis(double v) => Math.Round(Math.Clamp(v, -1, 1) * 500) / 500;

        static double Distance(XZ a, XZ b) => DetMath.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
    }
}
