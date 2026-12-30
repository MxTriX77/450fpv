using System;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// A blade broken in flight at the pilot's setup (w27-prop-damage (b)): drone.json at GrindScenarios.Payload with the legs
    /// on, the airframe's effects as a session's, the pilot's settings, still air; SimPilot hovers (or cruises at Cruise), then
    /// one blade of one rotor is cut back to a tip radius (a root break, a half span, a tip chip) and SimPilot flies on for
    /// After s. Each flight measures what the cut took (the thrust and torque shares DamagedRotor finds, the mass and its centre,
    /// the 1/rev pull m·r·ω² at the hub), where the pull went (the arm's load, twist and bend, the bearings' events, the gyro's
    /// peak, the camera's band) and what the controller did (the corner's command, the P, D and I terms), and whether the
    /// attitude, the height and the heading held.
    /// </summary>
    public static class BreakScenarios
    {
        /// <summary>The hover before the cut, s; the cruise's run-up, s; the flight after it, s; the cruise, m/s (the brief's 15).</summary>
        public const double HoverBefore = 3, CruiseBefore = 12, After = 5, Cruise = 15;

        /// <summary>The cuts: at the root (the blade's first station: the whole blade off), at half span, a tip chip (r/R 0.95, 6.35 mm).</summary>
        public static readonly string[] CutNames = { "root", "half span", "tip chip" };

        public static double CutTip(DroneSpec spec, int cut) => cut == 0 ? spec.Blade.Stations[0] : cut == 1 ? 0.5 : 0.95;

        const double RadToDeg = 57.29577951308232, RpmPerRad = 60 / (2 * Math.PI);

        public struct Result
        {
            public int Corner, Cut;
            public bool Cruising;
            public ulong Seed;

            /// <summary>The cut rotor's thrust and torque shares left (DamagedRotor at hover's inflow), the mass cut off, g, its centre
            /// from the shaft, mm, the pull at the hub at the cut's speed, N, and its largest over the flight after, N.</summary>
            public double ThrustShare, TorqueShare, LostGrams, CentreMm, Pull, PullPeak;

            /// <summary>The cut rotor's speed before and over the flight after, rpm (means); its command's mean after and the share of
            /// the flight it spent past 0.98; its winding's peak, °C.</summary>
            public double RpmBefore, RpmAfter, Command, Saturated, Winding;

            /// <summary>The largest turn of the body's up from its up at the cut, degrees, and when it passed 45°, s (NaN never); the
            /// height lost, m (the lowest against the cut's), and at the end; the yaw rate's peak and end, °/s, and the heading's
            /// turn by the end, degrees.</summary>
            public double Upset, UpsetAt, Drop, DropEnd, YawPeak, YawEnd, Heading;

            /// <summary>The body rates' RMS over the flight after (roll and pitch, °/s) against the same before; the gyro's peak,
            /// °/s (the board's sensor: the rigid rate and the frame's vibration); the camera's 50–200 Hz band, m/s² RMS, before and
            /// after.</summary>
            public double RateRms, RateRmsBefore, GyroPeak, Band, BandBefore;

            /// <summary>The cut corner's arm: its root's load (stress over strength), twist, degrees, bend, mm, broken at, s (NaN
            /// never); the bearings' and the shaft's damage events after the cut.</summary>
            public double ArmLoad, Twist, Bend, BrokeAt;
            public int MotorEvents;

            /// <summary>The cut corner's bearings at the end (MotorShaft, w27-pilot-flight 1.7): the upper's and the lower's dents, m,
            /// the largest radial loads they passed, N, their drag at the rotor's thrust, N·m, and the shares of their drawn fatigue
            /// lives spent (Miner's sums), with those lives over L10.</summary>
            public double DentUpper, DentLower, PeakUpper, PeakLower, BearingDrag, SpentUpper, SpentLower, LifeUpper, LifeLower;

            /// <summary>The roll and pitch P, D and I terms' largest magnitude after the cut, PID units, and the same before.</summary>
            public double PPeak, DPeak, IPeak, PBefore, DBefore, IBefore;

            /// <summary>LossScenarios.BladeHolds' sense: never 45°, no arm break, under half the flight saturated, under 1 m lost.</summary>
            public bool Holds => double.IsNaN(UpsetAt) && double.IsNaN(BrokeAt) && Saturated < 0.5 && Drop < 1;

            public string Describe() => (
                $"{GrindScenarios.Ids[Corner]} {CutNames[Cut]}, {(Cruising ? "cruise" : "hover")}, seed {Seed}: {(Holds ? "HOLDS" : "LOST")}; thrust {ThrustShare:F3}, torque {TorqueShare:F3}; "
                + $"{LostGrams:F2} g off at {CentreMm:F0} mm, pull {Pull:F0} N (peak {PullPeak:F0}); {RpmBefore:F0} -> {RpmAfter:F0} rpm, cmd {Command:F2} ({Saturated * 100:F0} % full), "
                + $"wind {Winding:F0} °C; upset {Upset:F1}°{(double.IsNaN(UpsetAt) ? "" : $" (45° at {UpsetAt:F2} s)")}, drop {Drop:F2} m (end {DropEnd:F2}), yaw {YawPeak:F0}°/s peak, "
                + $"{YawEnd:F0} at the end, heading {Heading:F0}°; rates {RateRmsBefore:F1} -> {RateRms:F1} °/s RMS, gyro peak {GyroPeak:F0}°/s; camera {BandBefore:F2} -> {Band:F2} m/s²; "
                + $"arm load {ArmLoad:F3}, twist {Twist:F2}°, bend {Bend:F2} mm{(double.IsNaN(BrokeAt) ? "" : $", BROKE at {BrokeAt:F2} s")}, {MotorEvents} motor events; "
                + $"bearings {DentUpper * 1e6:F2} / {DentLower * 1e6:F2} µm at {PeakUpper:F0} / {PeakLower:F0} N, drag {BearingDrag:E1} N·m, life spent {SpentUpper:E1} / {SpentLower:E1} of {LifeUpper:F2} / {LifeLower:F2} L10; "
                + $"P {PBefore:F0} -> {PPeak:F0}, D {DBefore:F0} -> {DPeak:F0}, I {IBefore:F0} -> {IPeak:F0}");
        }

        /// <summary>The flight's setup on a seed: LossScenarios' at GrindScenarios.Payload (the hover's effects, the sensors, the
        /// motors' heat), with the session's placement, ground effect and interference, the legs' stiffness drawn and the
        /// pilot's settings. Fly's edit then changes it (a known-wrong's switch).</summary>
        public static FlightSetup Setup(DroneSpec spec, ulong seed)
        {
            FlightSetup s = LossScenarios.Setup(spec, seed, GrindScenarios.Payload, false);
            s.Contacts.Legs?.DrawStiffness();
            s.Placement = spec.BuildPlacement();
            s.GroundEffect = spec.BuildGroundEffect();
            s.Interference = spec.BuildInterference();
            s.Settings = GrindScenarios.PilotSettings();
            return s;
        }

        /// <summary>One flight: the hover (or the cruise's run-up), blade 0 of corner cut back to the cut's tip, After s flown on by
        /// SimPilot. stepped sees the core and the time since the cut after each step (a table's); edit changes the setup first.</summary>
        public static Result Fly(DroneSpec spec, int corner, int cut, bool cruising, ulong seed, double after = After, Action<FlightCore, double> stepped = null,
            Action<FlightSetup> edit = null)
        {
            FlightSetup setup = Setup(spec, seed);
            edit?.Invoke(setup);
            var core = new FlightCore(setup);
            CrosswindScenario.Arm(core);
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            if (cruising)
            {
                pilot.HoldVelocity = true;
                pilot.TargetVelocity = new Double3(0, 0, Cruise);
            }
            var r = new Result { Corner = corner, Cut = cut, Cruising = cruising, Seed = seed, UpsetAt = double.NaN, BrokeAt = double.NaN };
            int before = (int)((cruising ? CruiseBefore : HoverBefore) * 1000), window = 1000;
            double rates = 0, band = 0;
            for (int k = 0; k < before; k++)
            {
                core.Advance(pilot.Sticks(core, core.State.Step * FlightCore.StepUs));
                if (k >= before - window)
                {
                    ref readonly FlightState s = ref core.State;
                    rates += (s.BodyRate.X * s.BodyRate.X + s.BodyRate.Z * s.BodyRate.Z) * RadToDeg * RadToDeg / window;
                    band += core.Vibration.Last.Y * core.Vibration.Last.Y / window;
                    r.RpmBefore += s.RotorSpeed[corner] * RpmPerRad / window;
                    r.PBefore = Math.Max(r.PBefore, Math.Max(Math.Abs(core.Controller.PTerm.Roll), Math.Abs(core.Controller.PTerm.Pitch)));
                    r.DBefore = Math.Max(r.DBefore, Math.Max(Math.Abs(core.Controller.DTerm.Roll), Math.Abs(core.Controller.DTerm.Pitch)));
                    r.IBefore = Math.Max(r.IBefore, Math.Max(Math.Abs(s.Fc.ITerm.Roll), Math.Abs(s.Fc.ITerm.Pitch)));
                }
            }
            r.RateRmsBefore = Math.Sqrt(rates);
            r.BandBefore = Math.Sqrt(band);

            Propulsion p = core.Propulsion;
            DamagedRotor rotor = p.Rotor(corner);
            double radius = spec.Props.Diameter / 2, whole = GrindScenarios.BladeMass(spec.Blade, rotor.Blade(0), radius);
            rotor.Blade(0).Trim(CutTip(spec, cut));
            p.Rebuild(corner);
            r.ThrustShare = rotor.ThrustRatio(0);
            r.TorqueShare = rotor.TorqueRatio(0);
            double lost = whole - GrindScenarios.BladeMass(spec.Blade, rotor.Blade(0), radius), u = Math.Sqrt(rotor.UnbalanceP * rotor.UnbalanceP + rotor.UnbalanceQ * rotor.UnbalanceQ);
            r.LostGrams = lost * 1e3;
            r.CentreMm = lost > 0 ? u / lost * 1e3 : 0;
            double w0 = core.State.RotorSpeed[corner];
            r.Pull = u * w0 * w0;

            Double3 up0 = core.State.Attitude.Rotate(new Double3(0, 1, 0)), nose0 = core.State.Attitude.Rotate(new Double3(0, 0, 1));
            double y0 = core.State.Position.Y;
            int steps = (int)(after * 1000), motorEvents = 0;
            rates = band = 0;
            for (int k = 1; k <= steps; k++)
            {
                core.Advance(pilot.Sticks(core, core.State.Step * FlightCore.StepUs));
                ref readonly FlightState s = ref core.State;
                double t = k * FlightCore.Dt, w = s.RotorSpeed[corner];
                stepped?.Invoke(core, t);
                double upset = Math.Acos(Math.Max(-1, Math.Min(1, Double3.Dot(s.Attitude.Rotate(new Double3(0, 1, 0)), up0)))) * RadToDeg;
                r.Upset = Math.Max(r.Upset, upset);
                if (double.IsNaN(r.UpsetAt) && upset > 45) r.UpsetAt = t;
                r.Drop = Math.Max(r.Drop, y0 - s.Position.Y);
                r.YawPeak = Math.Max(r.YawPeak, Math.Abs(s.BodyRate.Y) * RadToDeg);
                r.PullPeak = Math.Max(r.PullPeak, u * w * w);
                r.RpmAfter += w * RpmPerRad / steps;
                r.Command += s.EscCommand[corner] / steps;
                if (s.EscCommand[corner] > 0.98) r.Saturated += 1.0 / steps;
                r.Winding = Math.Max(r.Winding, core.Trace.WindingTemperature[corner]);
                rates += (s.BodyRate.X * s.BodyRate.X + s.BodyRate.Z * s.BodyRate.Z) * RadToDeg * RadToDeg / steps;
                band += core.Vibration.Last.Y * core.Vibration.Last.Y / steps;
                Axes3 rigid = FlightCore.Gyro(s.BodyRate);
                r.GyroPeak = Math.Max(r.GyroPeak, Math.Max(core.Trace.GyroPeak, Math.Max(Math.Abs(rigid.Roll), Math.Abs(rigid.Pitch))));
                r.ArmLoad = Math.Max(r.ArmLoad, core.Trace.ArmLoad[corner]);
                r.Twist = Math.Max(r.Twist, Math.Abs(s.ArmTwist[corner]) * RadToDeg);
                r.Bend = Math.Max(r.Bend, Math.Abs(s.ArmBend[corner]) * 1e3);
                if (double.IsNaN(r.BrokeAt) && (s.ArmBroken & 1 << corner) != 0) r.BrokeAt = t;
                r.PPeak = Math.Max(r.PPeak, Math.Max(Math.Abs(core.Controller.PTerm.Roll), Math.Abs(core.Controller.PTerm.Pitch)));
                r.DPeak = Math.Max(r.DPeak, Math.Max(Math.Abs(core.Controller.DTerm.Roll), Math.Abs(core.Controller.DTerm.Pitch)));
                r.IPeak = Math.Max(r.IPeak, Math.Max(Math.Abs(s.Fc.ITerm.Roll), Math.Abs(s.Fc.ITerm.Pitch)));
                for (int i = 0; i < core.Events.Count; i++)
                    if (core.Events[i].Kind == EventKind.MotorDamaged && (core.Events[i].Index & 0xF) == corner) motorEvents++;
                if (k == steps)
                {
                    r.DropEnd = y0 - s.Position.Y;
                    r.YawEnd = Math.Abs(s.BodyRate.Y) * RadToDeg;
                    Double3 nose = s.Attitude.Rotate(new Double3(0, 0, 1));
                    double a0 = Math.Atan2(nose0.X, nose0.Z), a1 = Math.Atan2(nose.X, nose.Z), d = (a1 - a0) * RadToDeg;
                    while (d > 180) d -= 360;
                    while (d < -180) d += 360;
                    r.Heading = d;
                }
            }
            r.RateRms = Math.Sqrt(rates);
            r.Band = Math.Sqrt(band);
            r.MotorEvents = motorEvents;
            MotorShaft shafts = core.Contacts?.Shafts;
            if (shafts != null)
            {
                r.DentUpper = shafts.DentUpper(corner);
                r.DentLower = shafts.DentLower(corner);
                r.PeakUpper = shafts.PeakUpper(corner);
                r.PeakLower = shafts.PeakLower(corner);
                r.BearingDrag = shafts.BearingDrag(corner, p.Thrust(corner));
                r.SpentUpper = shafts.SpentUpper(corner);
                r.SpentLower = shafts.SpentLower(corner);
                r.LifeUpper = shafts.LifeUpper(corner);
                r.LifeLower = shafts.LifeLower(corner);
            }
            return r;
        }
            // ---- (c) Strikes a pilot expects to break a blade -------------------------------------------------------------------

        public enum Target { Wall, Pole, Branch, Ground }

        public static readonly string[] TargetNames = { "masonry wall", "steel pole 80 mm", "timber branch 30 mm", "dry crust at a 20° descent" };

        /// <summary>The speeds each target is met at, m/s.</summary>
        public static readonly double[] StrikeSpeeds = { 3, 6, 10 };

        public struct StrikeResult
        {
            public Target Target;
            public double Speed;
            public ulong Seed;

            /// <summary>The blades' passes that met a face, and their damage events: crushes, breaks, bends, wear; jams; props lost
            /// (the shaft broke); crashes, tunnels.</summary>
            public int Passes, Crushes, Breaks, Bends, Wear, Jams, PropsLost, Crashes, Tunnels;

            /// <summary>The speed at the first touch, m/s; the blades that lost a piece (of 8); the mass the blades lost, g; the
            /// shortest blade left, mm.</summary>
            public double TouchSpeed, Lost, Shortest;
            public int Shortened;

            /// <summary>At the end: tilt, degrees, height over the floor, m, body rate, °/s; whether it flies (under 30° of tilt,
            /// 0.5 m up, under 120 °/s).</summary>
            public double EndTilt, EndHeight, EndRate;
            public bool Flies => EndTilt < 30 && EndHeight > 0.5 && EndRate < 120;

            public string Describe() =>
                $"{TargetNames[(int)Target]} at {Speed:F0} m/s, seed {Seed}: touched at {TouchSpeed:F1} m/s; {Passes} passes, {Crushes} crushes, {Breaks} breaks, {Bends} bends, "
                + $"{Wear} wear, {Jams} jams, {PropsLost} props lost; {Shortened} blades shortened, {Lost:F2} g lost, the shortest {Shortest:F1} mm; "
                + $"{(Flies ? "FLIES" : "DOWN")} (tilt {EndTilt:F0}°, {EndHeight:F2} m up, {EndRate:F0}°/s); {Crashes} crashes, {Tunnels} tunnels";
        }

        /// <summary>
        /// A strike flown at the pilot's setup: SimPilot flies the drone level along +z at 1.5 m (the ground: down a 20° slope
        /// from 1.2 m, its height loop led down the path) at speed into the target on a dry crust floor (the wall's face, the pole and the branch at z = 0; the pole
        /// on fl's hub line, the branch 60 mm outboard of it, so it meets the blades and not the bell), holding the velocity until
        /// 0.2 s after the first touch, then backs off 1 m and climbs 1 m and flies on for after s.
        /// </summary>
        public static StrikeResult Strike(DroneSpec spec, Target target, double speed, ulong seed, double after = 3, Action<FlightCore, double> stepped = null,
            Action<ContactSpec> edit = null)
        {
            FlightSetup setup = Setup(spec, seed);
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            Loadout l = spec.Nominal;
            l.Payload = GrindScenarios.Payload;
            setup.Contacts = spec.BuildContacts(l, materials, hash, SoilScenarios.Table());
            setup.Contacts.Legs?.DrawStiffness();
            setup.World = new FlightWorld(new FloorWorld(0, "dry_crust", "masonry", "steel", "timber"));
            double x = spec.Motors[3].Position.X;
            ShapeGeometry Rod(ushort material, double cx, double radius) => new ShapeGeometry
            {
                Kind = ShapeKind.Capsule, Center = new Double3(cx, 2, radius), AxisX = new Double3(1, 0, 0), AxisY = new Double3(0, 1, 0),
                AxisZ = new Double3(0, 0, 1), Radius = radius, HalfLength = 2, Material = material,
            };
            ShapeGeometry shape = target == Target.Wall
                ? new ShapeGeometry
                {
                    Kind = ShapeKind.Box, Center = new Double3(0, 2, 0.25), AxisX = new Double3(1, 0, 0), AxisY = new Double3(0, 1, 0),
                    AxisZ = new Double3(0, 0, 1), HalfExtents = new Double3(4, 2, 0.25), Material = 1,
                }
                : target == Target.Pole ? Rod(2, x, 0.04) : Rod(3, x - 0.06, 0.015);
            setup.RuntimeObjects = target == Target.Ground ? new RuntimeObject[0] : new[] { new RuntimeObject("target", new[] { shape }) };
            bool ground = target == Target.Ground;
            Double3 v = ground ? new Double3(0, -speed * 0.3420201433256687, speed * 0.9396926207859084) : new Double3(0, 0, speed);
            double lead = 0.5 + speed * 1.0; // a second's run-up to the face
            setup.StartPosition = ground ? new Double3(0, 1.2 + 0.3420201433256687 * lead, -lead) : new Double3(0, 1.5, -lead - 0.4);
            setup.StartVelocity = v;
            edit?.Invoke(setup.Contacts);
            var core = new FlightCore(setup);
            CrosswindScenario.Arm(core);
            var pilot = new SimPilot(core.Controller, setup.StartPosition) { HoldVelocity = true, TargetVelocity = v };
            var r = new StrikeResult { Target = target, Speed = speed, Seed = seed, TouchSpeed = double.NaN };
            int touched = -1, end = (int)((lead / speed + 3) * 1000);
            for (int k = 0; k < end; k++)
            {
                if (touched >= 0 && k == touched + 200)
                {
                    pilot.HoldVelocity = false;
                    pilot.Target = core.State.Position + new Double3(0, 1, -1);
                }
                else if (touched < 0) // the height along the path: level, or down the slope
                    pilot.Target = new Double3(core.State.Position.X, setup.StartPosition.Y + v.Y * k * FlightCore.Dt, core.State.Position.Z);
                core.Advance(pilot.Sticks(core, core.State.Step * FlightCore.StepUs));
                stepped?.Invoke(core, touched < 0 ? double.NaN : (k - touched) * FlightCore.Dt);
                for (int i = 0; i < core.Events.Count; i++)
                {
                    FlightEvent e = core.Events[i];
                    switch (e.Kind)
                    {
                        case EventKind.BladeStrike: r.Passes++; break;
                        case EventKind.BladeDamaged:
                            var mode = (StrikeMode)(e.Index >> 4);
                            if (mode == StrikeMode.Crush) r.Crushes++;
                            else if (mode == StrikeMode.Break) r.Breaks++;
                            else if (mode == StrikeMode.Bend) r.Bends++;
                            else if (mode == StrikeMode.Wear) r.Wear++;
                            break;
                        case EventKind.RotorJammed: r.Jams++; break;
                        case EventKind.PropLost: r.PropsLost++; break;
                        case EventKind.Crash: r.Crashes++; break;
                        case EventKind.Tunnel: r.Tunnels++; break;
                    }
                    if ((e.Kind == EventKind.PropStrike || e.Kind == EventKind.BladeStrike || e.Kind == EventKind.Crash || e.Kind == EventKind.ContactMade) && touched < 0)
                    {
                        touched = k;
                        r.TouchSpeed = core.State.Velocity.Length();
                        end = k + (int)(after * 1000);
                    }
                }
            }
            double radius = spec.Props.Diameter / 2, whole = GrindScenarios.BladeMass(spec.Blade, new BladeState(spec.Blade.Stations.Length), radius);
            r.Shortest = double.PositiveInfinity;
            for (int c = 0; c < 4; c++)
                for (int b = 0; b < spec.Props.Blades; b++)
                {
                    BladeState st = core.Propulsion.Rotor(c).Blade(b);
                    double tip = (core.Propulsion.Lost & 1 << c) != 0 ? 0 : st.TipRadius;
                    r.Shortest = Math.Min(r.Shortest, tip * radius * 1e3);
                    if (tip < 0.995) r.Shortened++;
                    r.Lost += (whole - ((core.Propulsion.Lost & 1 << c) != 0 ? 0 : GrindScenarios.BladeMass(spec.Blade, st, radius))) * 1e3;
                }
            ref readonly FlightState s = ref core.State;
            r.EndTilt = Math.Acos(Math.Max(-1, Math.Min(1, s.Attitude.Rotate(new Double3(0, 1, 0)).Y))) * RadToDeg;
            r.EndHeight = s.Position.Y;
            r.EndRate = s.BodyRate.Length() * RadToDeg;
            return r;
        }
    }
}
