using System;
using System.Collections.Generic;
using System.Text;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Wind;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// w27-prop-damage (a): props grinding the ground, flown as the pilot flies (the pilot's words, 2026-12-11: "when you grind props
    /// they get damaged, as well as motors overheat ... and eventually pretty soon they get out of order, or one by one"). The drone at
    /// the pilot's setup (PilotSetup: 1.7 kg of payload, legs on, the pilot's Betaflight rates and throttle curve, the airframe's
    /// effects as a session flies them, each leg's stiffness drawn) set down rolled onto its left side on a ground, disarmed for
    /// SettleSeconds, armed with the throttle down for ArmSeconds, then the throttle stick held for the run with the other sticks
    /// centred (acro). Every 10 ms a Sample per corner: the blades' contact force and the work they paid, their length and mass
    /// left, the motor's torque, current and speed, the windings' and the magnets' temperatures, the ESC's command and state; and
    /// every damage, jam, bind, short or failure as it happens. GrindTests asserts what physics fixes; tools/flightbench --grind
    /// prints the tables.
    /// </summary>
    public static class GrindScenarios
    {
        /// <summary>The pilot's payload, kg (their saved setup).</summary>
        public const double Payload = 1.7;

        /// <summary>The grounds: the brief's asphalt, dry soil, sod and grass (surfaces.json's asphalt, dry_crust, meadow_sod and
        /// weeds: firm loam under weeds, the grass cover's ground).</summary>
        public static readonly string[] Grounds = { "asphalt", "dry_crust", "meadow_sod", "weeds" };

        /// <summary>The throttle sticks the brief holds, 0–1 (through the pilot's curve: 19, 37 and 56 % of the range).</summary>
        public static readonly double[] Sticks = { 0.2, 0.4, 0.6 };

        public const double SettleSeconds = 2, ArmSeconds = 0.5;

        /// <summary>The roll onto the left side, degrees: the left skids' feet and the left props' rims on the ground together
        /// (RestRoll's geometry for the drawn drone, 62°), and 5° more, so the left discs start a few millimetres in it.</summary>
        public const double Roll = 90;

        public static readonly string[] Ids = { "rr", "fr", "rl", "fl" };

        /// <summary>The pilot's saved Betaflight settings (w27-pilot-words: FpvPrep's 4UMA rates; thr_mid 12, thr_expo 12) on the
        /// builder's defaults for the rest (D-166).</summary>
        public static FcSettings PilotSettings()
        {
            FcSettings s = FcSettings.Default;
            s.roll_rc_rate = s.pitch_rc_rate = 5;
            s.roll_srate = s.pitch_srate = 22;
            s.roll_expo = s.pitch_expo = 45;
            s.yaw_rc_rate = 8;
            s.yaw_srate = 24;
            s.yaw_expo = 20;
            s.thr_mid = 12;
            s.thr_expo = 12;
            return s;
        }

        /// <summary>
        /// The pilot's flight's setup on a floor of surface (SoilScenarios.Floor) at a rain level: drone.json at Payload, legs on, on
        /// surfaces.json's ground, the airframe's effects as a session's (SessionSetup.Build: the asymmetry, the placement, the
        /// rings, the ground effect, the wakes, the flapping, the interference, the modes), the legs' stiffness drawn, the board's
        /// gyro, the pilot's settings; rolled roll degrees onto its left side and set 3 mm over the floor by its lowest part (a disc by its rim), to fall onto
        /// whatever bears it.
        /// edit changes the setup last (a known-wrong's switch).
        /// </summary>
        public static FlightSetup PilotSetup(DroneSpec spec, string surface, ulong seed, RainLevel rain = RainLevel.Sunny, double roll = Roll,
            Action<FlightSetup> edit = null)
        {
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            Loadout l = spec.Nominal;
            l.Payload = Payload;
            ContactSpec contacts = spec.BuildContacts(l, materials, hash, SoilScenarios.Table());
            contacts.Legs?.DrawStiffness();
            double h = roll * Math.PI / 360;
            var q = new Quat(0, 0, Math.Sin(h), Math.Cos(h)); // about body z (forward): +x (right) up, the left side down
            // The lowest shape: a disc by its rim (the blades at rest lie in it, at any angle), the blades' own capsules aside.
            double low = 0, axis = q.Rotate(new Double3(0, 1, 0)).Y;
            foreach (ContactShape c in contacts.Shapes)
            {
                if (c.Role == ContactRole.Blade) continue;
                double y = c.Role == ContactRole.Disc
                    ? q.Rotate(c.A).Y - c.Radius * Math.Sqrt(Math.Max(0, 1 - axis * axis)) - c.HalfThickness * Math.Abs(axis)
                    : Math.Min(q.Rotate(c.A).Y, q.Rotate(c.B).Y) - c.Radius;
                low = Math.Min(low, y);
            }
            var setup = new FlightSetup
            {
                Seed = seed, Settings = PilotSettings(), World = SoilScenarios.Floor(surface), Mass = spec.BuildMass(l), Propulsion = spec.BuildPropulsion(),
                Aero = spec.BuildAero(), Rain = rain, CameraPosition = spec.CameraPosition, Contacts = contacts, StartPackCharge = 0.9,
                Asymmetry = spec.BuildAsymmetry(), Placement = spec.BuildPlacement(), VortexRing = spec.BuildVortexRing(), GroundEffect = spec.BuildGroundEffect(),
                RotorWake = spec.BuildRotorWake(), Flapping = spec.BuildFlapping(), Interference = spec.BuildInterference(), Modes = spec.BuildModes(),
                StartAttitude = q, StartPosition = new Double3(0, -low + 0.003, 0), StemAir = SoilScenarios.StemAir(),
            };
            edit?.Invoke(setup);
            return setup;
        }

        /// <summary>One corner's state over 10 ms (the means of its steps, the temperatures and the blades at its end).</summary>
        public struct Corner
        {
            /// <summary>The blades' contact force, N: a turning rotor's strikes' impulse over the time, a resting one's load.</summary>
            public double Force;

            /// <summary>The work the blades' contacts took from the rotor and the body, W (J over the 10 ms).</summary>
            public double Power;

            /// <summary>The bell's scrape moment against the rotor, N·m.</summary>
            public double Scrape;

            /// <summary>Each blade's length from the shaft, mm, and mass left, g (at the sample's end).</summary>
            public double Tip0, Tip1, Tip2, Mass0, Mass1, Mass2;

            /// <summary>The motor's torque Kt·i_rms, N·m; the winding's rms current, A; the rotor's speed, rpm.</summary>
            public double Torque, Amps, Rpm;

            /// <summary>The windings' and the magnets' (the stator and bell node's) temperatures, °C; the Kt factor heat leaves.</summary>
            public double Winding, Magnets, Kt;

            /// <summary>The ESC's command, 0–1 (its mean); its state: "run", "bound" (its drive cannot turn the motor), "jam" (a carve
            /// holds the rotor), "short" (a coil), "fail" (the motor: no drive).</summary>
            public double Command;
            public string Esc;

            /// <summary>The floor of the rotor's groove past the face, mm (w27-pilot-flight 1.6d; 0 without one).</summary>
            public double Groove;
        }

        public struct Sample
        {
            public double Time;
            public Corner[] Corners;
            public double Tilt, Height, Speed;
        }

        /// <summary>A run: its rows every 10 ms from the throttle's start, and its events (time from the throttle, s, and what).</summary>
        public sealed class Run
        {
            public string Surface;
            /// <summary>The throttle stick held (NaN in a tip-in, whose fl flies the duty Power), and a tip-in's feed, m/s (NaN otherwise).</summary>
            public double Stick, Power, Seconds, Feed = double.NaN;
            public RainLevel Rain;
            public ulong Seed;
            public readonly List<Sample> Samples = new List<Sample>();
            public readonly List<(double Time, string What)> Events = new List<(double, string)>();
            public string Resting;

            /// <summary>Per corner: the first blade damage, the first break, a short, a failure, a bind, the gap packed (s from the
            /// throttle; NaN never); the strikes that did work, the jams, the breaks, the wear events, the work the blades paid (J).</summary>
            public double[] FirstDamage = Nan(), FirstBreak = Nan(), ShortAt = Nan(), FailAt = Nan(), BoundAt = Nan(), PackedAt = Nan(), HotAt = Nan();
            public int[] Strikes = new int[4], Jams = new int[4], Breaks = new int[4], Worn = new int[4];
            public double[] Work = new double[4], PeakWinding = new double[4], PeakMagnets = new double[4], MeanAmps = new double[4];
            public int Tunnels, Crashes, Lost;
            public double MaxTilt, EndTilt;

            /// <summary>The corners that turned in the ground at some point: a strike with work, or the bell's scrape.</summary>
            public int Grinding;

            public int Failed
            {
                get
                {
                    int n = 0;
                    for (int c = 0; c < 4; c++)
                        if (!double.IsNaN(FailAt[c])) n++;
                    return n;
                }
            }

            public string Summary()
            {
                var s = new StringBuilder($"{Surface}{(Rain != RainLevel.Sunny ? " (" + Rain + ")" : "")}, "
                    + (double.IsNaN(Feed) ? $"stick {Stick:F2} ({Power * 100:F0} % power)" : $"fed at {Feed:F2} m/s on a duty of {Power:F3}") + $", seed {Seed}, "
                    + $"{Seconds:F0} s: resting on{Resting}; tilt {MaxTilt:F0}° max, {EndTilt:F0}° at the end; {Tunnels} tunnels, {Crashes} crashes, {Lost} events lost");
                for (int c = 0; c < 4; c++)
                {
                    Sample last = Samples.Count > 0 ? Samples[Samples.Count - 1] : default;
                    Corner k = last.Corners != null ? last.Corners[c] : default;
                    s.Append($"\n    {Ids[c]}: {Strikes[c]} strikes ({Work[c]:F0} J), {Jams[c]} jams, {Worn[c]} wear, {Breaks[c]} breaks; blades {k.Tip0:F1} / {k.Tip1:F1} / {k.Tip2:F1} mm, "
                        + $"{k.Mass0:F2} / {k.Mass1:F2} / {k.Mass2:F2} g; {MeanAmps[c]:F1} A mean; windings {PeakWinding[c]:F0} °C peak, magnets {PeakMagnets[c]:F0} °C; "
                        + $"first damage {At(FirstDamage[c])}, break {At(FirstBreak[c])}, hot {At(HotAt[c])}, bound {At(BoundAt[c])}, packed {At(PackedAt[c])}, "
                        + $"short {At(ShortAt[c])}, FAIL {At(FailAt[c])}");
                }
                return s.ToString();
            }

            /// <summary>The run's rows every `every` s for one corner, a table.</summary>
            public string Table(int corner, double every)
            {
                var s = new StringBuilder($"      {Ids[corner]}:     t   force N  power W  scrape Nm  tip0/tip1/tip2 mm    mass g   torque Nm    amps     rpm  wind °C  magn °C   Kt   cmd  esc   tilt°  groove mm\n");
                double next = 0;
                foreach (Sample x in Samples)
                {
                    if (x.Time + 1e-9 < next) continue;
                    next += every;
                    Corner k = x.Corners[corner];
                    s.Append($"          {x.Time,6:F2} {k.Force,8:F1} {k.Power,8:F1} {k.Scrape,9:F3} {k.Tip0,7:F1}/{k.Tip1:F1}/{k.Tip2,-6:F1} {k.Mass0 + k.Mass1 + k.Mass2,7:F2} {k.Torque,9:F3} "
                        + $"{k.Amps,8:F1} {k.Rpm,7:F0} {k.Winding,8:F0} {k.Magnets,8:F0} {k.Kt,5:F3} {k.Command,5:F2}  {k.Esc,-5} {x.Tilt,5:F0} {k.Groove,10:F1}\n");
                }
                return s.ToString();
            }

            /// <summary>Every row, every corner, as CSV.</summary>
            public string Csv()
            {
                var s = new StringBuilder("t,tilt_deg,height_m,speed_m_s");
                foreach (string id in Ids)
                    s.Append($",{id}_force_n,{id}_power_w,{id}_scrape_nm,{id}_tip0_mm,{id}_tip1_mm,{id}_tip2_mm,{id}_mass0_g,{id}_mass1_g,{id}_mass2_g,{id}_torque_nm,{id}_amps,{id}_rpm,"
                        + $"{id}_winding_c,{id}_magnets_c,{id}_kt,{id}_command,{id}_esc,{id}_groove_mm");
                s.Append('\n');
                foreach (Sample x in Samples)
                {
                    s.Append(FormattableString.Invariant($"{x.Time:F3},{x.Tilt:F2},{x.Height:F4},{x.Speed:F3}"));
                    foreach (Corner k in x.Corners)
                        s.Append(FormattableString.Invariant($",{k.Force:F3},{k.Power:F3},{k.Scrape:F5},{k.Tip0:F2},{k.Tip1:F2},{k.Tip2:F2},{k.Mass0:F4},{k.Mass1:F4},{k.Mass2:F4},{k.Torque:F5},{k.Amps:F3},{k.Rpm:F1},{k.Winding:F2},{k.Magnets:F2},{k.Kt:F5},{k.Command:F4},{k.Esc},{k.Groove:F2}"));
                    s.Append('\n');
                }
                return s.ToString();
            }
        }

        static string At(double t) => double.IsNaN(t) ? "never" : $"{t:F2} s";

        static double[] Nan() => new[] { double.NaN, double.NaN, double.NaN, double.NaN };

        /// <summary>The share of the throttle range a stick gives through the pilot's curve (Betaflight's rcCommand lookup), 0–1.</summary>
        public static double CurvePower(double stick)
        {
            FcSettings s = PilotSettings();
            double mid = s.thr_mid, expo = s.thr_expo, x = stick * 100, tmp = x - mid, y = tmp > 0 ? 100 - mid : mid;
            return (mid + tmp * (100 - expo + expo * tmp * tmp / (y * y)) / 100) / 100;
        }

        /// <summary>
        /// The grind: the drone rolled onto its left side on surface (PilotSetup), disarmed SettleSeconds, armed ArmSeconds with the
        /// throttle down, then the throttle stick held seconds. edit changes the setup (a known-wrong's switch); seconds of 30 by
        /// default.
        /// </summary>
        public static Run Grind(DroneSpec spec, string surface, double stick, ulong seed, double seconds = 30, RainLevel rain = RainLevel.Sunny,
            double roll = Roll, Action<FlightSetup> edit = null, Action<FlightCore, double> stepped = null)
        {
            var core = new FlightCore(PilotSetup(spec, surface, seed, rain, roll, edit));
            var r = new Run { Surface = surface, Stick = stick, Power = CurvePower(stick), Seconds = seconds, Rain = rain, Seed = seed };
            int settle = (int)(SettleSeconds * 1000), arm = settle + (int)(ArmSeconds * 1000), steps = arm + (int)(seconds * 1000);
            var meter = new Meter(spec, core, r, steps - arm);
            var resting = new bool[core.Contacts.ShapeCount];
            for (int k = 0; k < steps; k++)
            {
                var sample = new StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = k >= settle, Throttle = k < arm ? 0 : stick };
                core.Advance(sample);
                double t = (k + 1 - arm) / 1000.0;
                ref readonly FlightState s = ref core.State;
                stepped?.Invoke(core, t);
                for (int i = 0; i < core.Events.Count; i++) Note(spec, core, core.Events[i], t, k >= arm, r);
                r.Lost += core.Events.Lost;
                if (k == arm - 1)
                {
                    for (int i = 0; i < core.Contacts.ShapeCount; i++) resting[i] = core.Contacts.Touching(i);
                    continue;
                }
                if (k < arm) continue;
                meter.Step(s, core.Trace, t, k == steps - 1);
            }
            var names = new StringBuilder();
            for (int i = 0; i < core.Contacts.ShapeCount; i++)
                if (resting[i] && core.Contacts.Shape(i).Role != ContactRole.Disc) names.Append(" " + core.Contacts.Shape(i).Name);
            r.Resting = names.Length > 0 ? names.ToString() : " nothing";
            return r;
        }

        /// <summary>The corner whose disc a tip-in feeds: fl.</summary>
        public const int TipCorner = 3;

        /// <summary>The 1.7 kg hover's duty on a full pack, which the other three rotors fly through a tip-in: 46.00 % at 24.00 V (flightbench
        /// --aero-validation motor-prop), the volts of the hand's 44.91 % at 24.59 V (w27_grinding.py, section 2).</summary>
        public const double HoverDuty = 0.46;

        /// <summary>How far a tip-in sinks the disc, m: the motor's can then meets the ground.</summary>
        public const double TipDepth = 0.1;

        /// <summary>fl's duty in a tip-in at a throttle stick: the idle and the rest by the pilot's curve (the hand's 0.405 at 0.4).</summary>
        public static double Command(double stick)
        {
            double idle = PilotSettings().dshot_idle_value / 10000.0;
            return idle + (1 - idle) * CurvePower(stick);
        }

        /// <summary>
        /// The tip-in (w27-pilot-flight 1.6d, w27-grinding 2.3): the pilot's drone in a low hover, tipped over its front left arm until
        /// fl's disc stands upright with its rim on the ground, its rotors turning; a stand then feeds it into the ground at feed (m/s)
        /// down to TipDepth and holds it there, fl's ESC at command (0-1) and the others at the hover's duty, on a full pack. The
        /// motors' heat, the bells, the dirt, the wear and the stones are flown; the body is not (in free flight the legs keep a rim off
        /// flat ground to 61° of roll, and past it the drone falls in at metres a second and snaps its blades: no grind to read against
        /// the hand). stones false takes the soil's out (the carve's own claims).
        /// </summary>
        public static Run TipIn(DroneSpec spec, string surface, double command, double feed, ulong seed, double seconds, bool stones = true,
            Action<FlightSetup> edit = null, Action<FlightCore, FlightState, double> stepped = null)
        {
            double h = 0.5, s = Math.Sqrt(0.25); // 90° about body (1, 0, 1)/√2: fl's arm straight down
            var tipped = new Quat(h, 0, s, Math.Sqrt(0.5));
            Double3 up = new Double3(0, 1, 0), at = StrikeScenarios.RimInto(spec, tipped, TipCorner, default, up, 0, 0);
            FlightSetup setup = PilotSetup(spec, surface, seed, edit: x =>
            {
                x.StartAttitude = tipped;
                x.StartPosition = at;
                x.StartPackCharge = 1;
                if (!stones)
                {
                    x.Contacts.Surfaces = x.Contacts.Surfaces.Clone();
                    for (int i = 0; i < x.Contacts.Surfaces.Surfaces.Length; i++) x.Contacts.Surfaces.Surfaces[i].Dry.StoneFraction = 0;
                }
                edit?.Invoke(x);
            });
            var core = new FlightCore(setup);
            var r = new Run { Surface = surface, Stick = double.NaN, Power = command, Feed = feed, Seconds = seconds, Seed = seed, Resting = " a stand" };
            var duty = new Corners { RearRight = HoverDuty, FrontRight = HoverDuty, RearLeft = HoverDuty, FrontLeft = command };
            int free = 500, steps = free + (int)(seconds * 1000); // the rotors at their free speeds first, 0.5 s clear of the ground
            var meter = new Meter(spec, core, r, steps - free);
            var events = new StepEvents(StepEvents.ForContacts(core.Contacts.ShapeCount));
            FlightState now = core.State;
            now.Armed = true;
            now.Attitude = tipped;
            for (int c = 0; c < 4; c++)
            {
                now.EscCommand[c] = duty[c];
                now.RotorSpeed[c] = 7768 * Math.PI / 30;
            }
            core.Propulsion.StartRunning(now); // the stand's rotors turn under their ESCs: in the run, no start to do
            for (int k = 1 - free; k <= steps - free; k++)
            {
                double t = k / 1000.0, sunk = k < 0 ? -0.001 : Math.Min(feed * t, TipDepth);
                now.BladeStrikes = default;
                Corners angles = now.RotorAngle;
                Propulsion p = core.Propulsion;
                p.BeginStep(now);
                var loads = new RotorLoads();
                for (int j = 0; j < Control.FlightController.LoopsPerStep; j++) p.SubStep(ref now, duty, true, Control.FlightController.LoopDt, ref loads);
                events.Clear();
                Double3 force = default, moment = default;
                StepTrace trace = default;
                core.Contacts.Forces(ref now, core.Body, ref force, ref moment, ref trace, events);
                FlightState was = now;
                now.Position = at - up * sunk;
                now.Velocity = k > 0 && sunk < TipDepth ? up * -feed : default;
                now.Attitude = tipped;
                now.BodyRate = default;
                now.Step++;
                core.Contacts.Sense(was, ref now, events);
                core.Strikes.Apply(angles, ref now, core.Body, events);
                core.Strikes.Trace(ref trace);
                now.Velocity = k > 0 && sunk < TipDepth ? up * -feed : default;
                now.BodyRate = default;
                stepped?.Invoke(core, now, t);
                for (int i = 0; i < events.Count; i++) Note(spec, core, events[i], t, k > 0, r);
                r.Lost += events.Lost;
                if (k > 0) meter.Step(now, trace, t, k == steps - free);
            }
            return r;
        }

        // A run's rows and means: a step's state and trace into each corner's sums, a Sample every 10 ms and at the last step.
        sealed class Meter
        {
            readonly FlightCore core;
            readonly Run r;
            readonly PropBlade blade;
            readonly double radius;
            readonly int steps;
            readonly Corner[] acc = new Corner[4];
            int n;

            public Meter(DroneSpec spec, FlightCore core, Run r, int steps)
            {
                this.core = core;
                this.r = r;
                this.steps = steps;
                blade = spec.Blade;
                radius = spec.Props.Diameter / 2;
            }

            public void Step(in FlightState s, in StepTrace tr, double t, bool last)
            {
                Propulsion p = core.Propulsion;
                double tilt = Math.Acos(Math.Max(-1, Math.Min(1, s.Attitude.Rotate(new Double3(0, 1, 0)).Y))) * 180 / Math.PI;
                r.MaxTilt = Math.Max(r.MaxTilt, tilt);
                r.EndTilt = tilt;
                for (int c = 0; c < 4; c++)
                {
                    double force = 0, energy = 0;
                    for (int b = 0; b < p.Rotor(c).Blades; b++)
                    {
                        BladeStrike st = s.BladeStrikes[BladeStrikes.Slot(c, b)];
                        force += st.Impulse / FlightCore.Dt;
                        energy += st.Energy;
                    }
                    force += Math.Abs(tr.BladeLoad0[c]) + Math.Abs(tr.BladeLoad1[c]) + Math.Abs(tr.BladeLoad2[c]);
                    if (energy > 0 || tr.BellScrape[c] != 0) r.Grinding |= 1 << c;
                    double amps = Math.Sqrt(p.CurrentSquared(c) / FlightCore.Dt);
                    acc[c].Force += force;
                    acc[c].Power += energy / FlightCore.Dt;
                    acc[c].Scrape += Math.Abs(tr.BellScrape[c]);
                    acc[c].Torque += p.TorqueConstant(c) * amps;
                    acc[c].Amps += amps;
                    acc[c].Rpm += s.RotorSpeed[c] * 30 / Math.PI;
                    acc[c].Command += s.EscCommand[c];
                    r.MeanAmps[c] += amps / steps;
                    if (core.Contacts.Health != null)
                    {
                        r.PeakWinding[c] = Math.Max(r.PeakWinding[c], core.Contacts.Health.WindingTemperature(c));
                        r.PeakMagnets[c] = Math.Max(r.PeakMagnets[c], core.Contacts.Health.StatorTemperature(c));
                    }
                }
                if (++n < 10 && !last) return;
                var row = new Sample { Time = t, Corners = new Corner[4], Tilt = tilt, Height = s.Position.Y, Speed = s.Velocity.Length() };
                for (int c = 0; c < 4; c++)
                {
                    Corner x = acc[c];
                    x.Force /= n;
                    x.Power /= n;
                    x.Scrape /= n;
                    x.Torque /= n;
                    x.Amps /= n;
                    x.Rpm /= n;
                    x.Command /= n;
                    DamagedRotor rotor = p.Rotor(c);
                    x.Tip0 = rotor.Blade(0).TipRadius * radius * 1e3;
                    x.Tip1 = rotor.Blade(1).TipRadius * radius * 1e3;
                    x.Tip2 = rotor.Blade(2).TipRadius * radius * 1e3;
                    x.Mass0 = BladeMass(blade, rotor.Blade(0), radius) * 1e3;
                    x.Mass1 = BladeMass(blade, rotor.Blade(1), radius) * 1e3;
                    x.Mass2 = BladeMass(blade, rotor.Blade(2), radius) * 1e3;
                    MotorHealth h = core.Contacts.Health;
                    x.Winding = h != null ? h.WindingTemperature(c) : double.NaN;
                    x.Magnets = h != null ? h.StatorTemperature(c) : double.NaN;
                    x.Kt = h != null ? h.KtFactor(c) : 1;
                    int bit = 1 << c, state = h != null ? h.State(c) : 0;
                    x.Esc = (p.Failed & bit) != 0 ? "fail" : (p.Bound & bit) != 0 ? "bound" : s.RotorSpeed[c] == 0 && s.EscCommand[c] > 0.1 ? "jam"
                        : state == MotorHealth.Shorted ? "short" : "run";
                    x.Groove = tr.GrooveDepth[c] * 1e3;
                    row.Corners[c] = x;
                    acc[c] = default;
                }
                r.Samples.Add(row);
                n = 0;
            }
        }

        /// <summary>A blade's mass left, kg: its stations inside its tip on their chord shares (DamagedRotor's material law).</summary>
        public static double BladeMass(PropBlade b, BladeState s, double radius)
        {
            double sum = 0, h = b.Span;
            for (int k = 0; k < b.Stations.Length; k++)
                sum += b.Density * b.Fill[k] * b.Chord[k] * b.Thickness[k] * radius * h * s.ChordShare[k] * s.Inside(b.Stations[k], h);
            return sum;
        }

        static void Note(DroneSpec spec, FlightCore core, in FlightEvent e, double t, bool running, Run r)
        {
            int c = -1;
            if (e.Part != FlightEvent.NoPart && e.Part < spec.Parts.Length)
            {
                string name = spec.Parts[e.Part].Name;
                c = Array.IndexOf(Ids, name.Substring(name.IndexOf('_') + 1));
            }
            switch (e.Kind)
            {
                case EventKind.Tunnel:
                    r.Tunnels++;
                    r.Events.Add((t, "TUNNEL " + spec.Parts[e.Part].Name));
                    return;
                case EventKind.Crash:
                    r.Crashes++;
                    return;
            }
            if (!running) return;
            switch (e.Kind)
            {
                case EventKind.BladeStrike when c >= 0 && (StrikeMode)(e.Index >> 4) != StrikeMode.Glance:
                    r.Strikes[c]++;
                    r.Work[c] += e.A;
                    break;
                case EventKind.BladeDamaged when c >= 0:
                {
                    var mode = (StrikeMode)(e.Index >> 4);
                    if (double.IsNaN(r.FirstDamage[c])) r.FirstDamage[c] = t;
                    if (mode == StrikeMode.Wear) r.Worn[c]++;
                    if (mode == StrikeMode.Break)
                    {
                        r.Breaks[c]++;
                        if (double.IsNaN(r.FirstBreak[c])) r.FirstBreak[c] = t;
                    }
                    if (mode != StrikeMode.Wear || r.Worn[c] <= 3)
                        r.Events.Add((t, $"{Ids[c]} blade {e.Index & 0xF} {mode}: {e.B * 1e6:F0} mg lost, tip {e.A * spec.Props.Diameter * 500:F1} mm"));
                    break;
                }
                case EventKind.RotorJammed when e.Index < 4:
                    r.Jams[e.Index]++;
                    if (r.Jams[e.Index] <= 3) r.Events.Add((t, $"{Ids[e.Index]} jammed: the pass's work {e.A:F2} J against the rotor's {e.B:F2} J"));
                    break;
                case EventKind.MotorBound when e.Index < 4:
                    if (e.A > 0 && double.IsNaN(r.BoundAt[e.Index]))
                    {
                        r.BoundAt[e.Index] = t;
                        r.Events.Add((t, $"{Ids[e.Index]} BOUND: drive {e.A:F2} N·m against its drag"));
                    }
                    break;
                case EventKind.MotorDamaged when (e.Index & 0xF) < 4:
                {
                    int m = e.Index & 0xF, band = e.Index >> 4;
                    if (band == 5 && double.IsNaN(r.HotAt[m])) r.HotAt[m] = t;
                    if (band == 6 && double.IsNaN(r.ShortAt[m])) r.ShortAt[m] = t;
                    if (band == 7 && double.IsNaN(r.FailAt[m])) r.FailAt[m] = t;
                    if (band == 8 && double.IsNaN(r.PackedAt[m])) r.PackedAt[m] = t;
                    string what = band == 5 ? "magnets past their maximum" : band == 6 ? "a coil SHORTED" : band == 7 ? "the motor FAILED" : band == 8 ? "the gap packed with dirt"
                        : "damaged (band " + band + ")";
                    r.Events.Add((t, $"{Ids[m]} {what} ({e.A:F1} against {e.B:F1})"));
                    break;
                }
            }
        }
    }
}
