using System;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// The pilot's "fly underneath a house and go full throttle" (w20-hunter-track design 11): a pilot's flight (the airframe's
    /// effects, the ground and ceiling effect, the rotors' interference) armed in the air 60 m over the test range under a timber
    /// slab the size and thickness of T02's floor (6 × 6 × 0.06 m, its underside 0.15 m over the drone's top), hovered 1 s by
    /// SimPilot, then at full throttle held for the rest (SimPilot holding still; or, from 3 s, pinned, a roll stick held: the pilot
    /// leaning it).
    /// The physics decides what meets the floor: with drone.json's bottle strapped on top (D-050), the bottle; without it, the
    /// props. No step is scripted past the throttle and the sticks. The floor may be tilted (its underside sloping down toward the
    /// drone's nose about the body's x axis), so a drone held level meets it at that angle (design 11's addendum: 0–15°).
    /// Pressed: the same angles on a clamped rig (StrikeScenarios.Rig), the lead disc held a set depth into the slab.
    /// </summary>
    public static class FloorScenarios
    {
        /// <summary>T02's floor box: 6 m square here (wider than the drone's reach), 0.06 m thick (T02_north_east's).</summary>
        public const double FloorHalfWidth = 3, FloorThickness = 0.06;

        /// <summary>The gap from the drone's top to the floor's underside at the start, m.</summary>
        public const double StartGap = 0.15;

        /// <summary>Design 11's addendum's floor angles, degrees (the props flat on it to leaned), and how long each is flown, s.</summary>
        public static readonly double[] Tilts = { 0, 1, 2, 5, 15 };

        public const double TiltSeconds = 6;

        /// <summary>The pilot's payload in flights 30–39 on hunter-09 (their logs' headers: 2.000 kg), drone.json's top.</summary>
        public const double PilotPayload = 2.0;

        /// <summary>What happened under the floor: when the drone was first pressed to it (s from the start, NaN never) and how
        /// hard on average after (N, the contacts' downward force); the props' least clearance to it along their axes after the
        /// press (m: the rotors' ceiling distance); the blades' passes (and those before the first motor failed), damage events and
        /// jams, and the first of each (s, NaN never); each motor's first time hot (its
        /// magnets past their maximum), shorted and failed (s, NaN never) and its windings' peak (°C); the pack current's mean while
        /// pressed (A); the shortest blade at the end (r/R); the rotors' least speed over the last second (rad/s, the slowest of
        /// the four's); tunnels and crashes.</summary>
        public struct Pinned
        {
            public double PressedAt, Push, Clearance, Amps, ShortestTip, FirstPassAt, FirstJamAt, FirstDamageAt, SlowestLate;
            public int Passes, PassesBeforeFailure, Damaged, Jams, Tunnels, Crashes;

            /// <summary>The steps flown and the bytes FlightCore.Advance allocated from 2 s on (AllocProbe; a recorded flight's).</summary>
            public long Steps, Allocated;
            public double[] HotAt, ShortedAt, FailedAt, PeakWinding;

            /// <summary>The blades' damage events by mode (StrikeMode: crush, break, bend, wear).</summary>
            public int[] DamageModes;

            public double FirstFailure()
            {
                double t = double.PositiveInfinity;
                foreach (double x in FailedAt)
                    if (!double.IsNaN(x) && x < t) t = x;
                return t;
            }

            public double FirstShort()
            {
                double t = double.PositiveInfinity;
                foreach (double x in ShortedAt)
                    if (!double.IsNaN(x) && x < t) t = x;
                return t;
            }

            public string Describe()
            {
                string motors = "";
                for (int c = 0; c < 4; c++)
                    motors += $" {Corner(c)} {PeakWinding[c]:F0} °C (hot {At(HotAt[c])}, shorted {At(ShortedAt[c])}, failed {At(FailedAt[c])});";
                return $"pressed at {At(PressedAt)} with {Push:F0} N, the props' least clearance {Clearance * 1000:F1} mm, {Amps:F0} A; "
                    + $"{Passes} blade passes ({PassesBeforeFailure} before a motor failed; the first at {At(FirstPassAt)}), {Damaged} damage events "
                    + $"(the first at {At(FirstDamageAt)}: {DamageModes[1]} crush, {DamageModes[2]} break, {DamageModes[3]} bend, {DamageModes[4]} wear), {Jams} jams (the first at {At(FirstJamAt)}), the shortest blade {ShortestTip:F3} R, "
                    + $"the slowest rotor's least speed in the last second {SlowestLate:F0} rad/s;{motors} {Tunnels} tunnels, {Crashes} crashes";
            }

            static string At(double t) => double.IsNaN(t) ? "never" : t.ToString("F3") + " s";
            static string Corner(int c) => c == 0 ? "rr" : c == 1 ? "fr" : c == 2 ? "rl" : "fl";
        }

        /// <summary>The flight under the floor: payload kg (drone.json's 2 kg bottle, or 0 for none), seconds in all (full throttle
        /// from 1 s), a roll stick held from 3 s (0: SimPilot holds still), the floor's material, its tilt (degrees, about the x
        /// axis through the point over the drone's origin), and the flat faces' law (ContactSpec.FlatFaces; false: model 108's). With
        /// log, every step is recorded there (its world "test-range", the floor a runtime object) and Advance's bytes are counted.</summary>
        public static Pinned UnderTheFloor(DroneSpec spec, double payload, double seconds, double roll = 0, string material = "timber",
            ulong seed = 0x450F, double tilt = 0, bool faces = true, System.IO.Stream log = null)
        {
            Loadout load = spec.Nominal;
            load.Payload = payload;
            FlightSetup setup = Setup(spec, load, material, seed, tilt, faces, out Double3 start, out _);
            var core = new FlightCore(setup);
            FlightRecorder recorder = null;
            if (log != null)
            {
                LogHeader header = LogHeader.For(setup, core);
                header.WorldId = "test-range";
                header.SetDrone(spec, load);
                recorder = new FlightRecorder(log, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            }
            for (int k = 0; k < 16; k++) // armed in the air
            {
                var arm = new StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = k >= 8 };
                core.Advance(arm);
                recorder?.RecordStep(core.State, arm, core.Trace, core.Events);
            }
            var pilot = new SimPilot(core.Controller, start);
            var r = new Pinned
            {
                PressedAt = double.NaN, Clearance = double.PositiveInfinity, HotAt = Nan(), ShortedAt = Nan(), FailedAt = Nan(),
                PeakWinding = new double[4], DamageModes = new int[6], FirstPassAt = double.NaN, FirstJamAt = double.NaN, FirstDamageAt = double.NaN,
                SlowestLate = double.PositiveInfinity,
            };
            long full = 1000, lean = 3000, end = (long)(seconds * 1000), first = core.State.Step;
            double push = 0, amps = 0;
            int pressed = 0;
            for (long k = 0; k < end; k++)
            {
                if (k == full) pilot.HeldThrottle = 1.0;
                StickSample stick = pilot.Sticks(core, core.State.Step * FlightCore.StepUs);
                if (k >= lean && roll != 0) stick.Roll = roll;
                if (recorder == null) core.Advance(stick);
                else
                {
                    long before = AllocProbe.Before();
                    core.Advance(stick);
                    if (k >= 2000) r.Allocated += AllocProbe.After(before);
                    recorder.RecordStep(core.State, stick, core.Trace, core.Events);
                }
                double t = (core.State.Step - first) * FlightCore.Dt;
                for (int i = 0; i < core.Events.Count; i++)
                {
                    FlightEvent e = core.Events[i];
                    if (e.Kind == EventKind.BladeStrike)
                    {
                        r.Passes++;
                        if (double.IsNaN(r.FirstPassAt)) r.FirstPassAt = t;
                    }
                    else if (e.Kind == EventKind.BladeDamaged)
                    {
                        r.Damaged++;
                        r.DamageModes[(e.Index >> 4) % 6]++;
                        if (double.IsNaN(r.FirstDamageAt)) r.FirstDamageAt = t;
                    }
                    else if (e.Kind == EventKind.RotorJammed)
                    {
                        r.Jams++;
                        if (double.IsNaN(r.FirstJamAt)) r.FirstJamAt = t;
                    }
                    else if (e.Kind == EventKind.Tunnel) r.Tunnels++;
                    else if (e.Kind == EventKind.Crash) r.Crashes++;
                }
                ref readonly StepTrace tr = ref core.Trace;
                for (int c = 0; c < 4; c++)
                {
                    double state = tr.MotorState[c];
                    if (state >= MotorHealth.Hot && double.IsNaN(r.HotAt[c])) r.HotAt[c] = t;
                    if (state >= MotorHealth.Shorted && double.IsNaN(r.ShortedAt[c])) r.ShortedAt[c] = t;
                    if (state >= MotorHealth.Failed && double.IsNaN(r.FailedAt[c])) r.FailedAt[c] = t;
                    r.PeakWinding[c] = Math.Max(r.PeakWinding[c], tr.WindingTemperature[c]);
                }
                if (r.FirstFailure() == double.PositiveInfinity) r.PassesBeforeFailure = r.Passes;
                if (k >= end - 1000)
                    for (int c = 0; c < 4; c++) r.SlowestLate = Math.Min(r.SlowestLate, core.State.RotorSpeed[c]);
                if (k < full) continue;
                if (tr.ContactsTouching > 0 && tr.ContactForce.Y < 0)
                {
                    if (double.IsNaN(r.PressedAt)) r.PressedAt = t;
                    push -= tr.ContactForce.Y;
                    amps += tr.PackAmps0 + tr.PackAmps1;
                    pressed++;
                }
                if (!double.IsNaN(r.PressedAt))
                    for (int c = 0; c < 4; c++) r.Clearance = Math.Min(r.Clearance, tr.CeilingDistance[c]);
            }
            if (recorder != null)
            {
                recorder.Close();
                if (recorder.Fault != null) throw new InvalidOperationException("the floor's log failed", recorder.Fault);
            }
            r.Steps = 16 + end;
            r.Push = pressed > 0 ? push / pressed : 0;
            r.Amps = pressed > 0 ? amps / pressed : 0;
            r.ShortestTip = 1;
            for (int c = 0; c < 4; c++)
            {
                DamagedRotor rotor = core.Propulsion.Rotor(c);
                for (int b = 0; b < rotor.Blades; b++) r.ShortestTip = Math.Min(r.ShortestTip, rotor.Blade(b).TipRadius);
            }
            return r;
        }

        // The flight's setup under the floor (UnderTheFloor's and RolledUnderTheFloor's): the drone at StrikeScenarios.Sky, level,
        // the floor's underside StartGap over its top (under: that point over the drone's origin), the blade strikes on.
        static FlightSetup Setup(DroneSpec spec, Loadout load, string material, ulong seed, double tilt, bool faces, out Double3 start, out Double3 under)
        {
            start = StrikeScenarios.Sky;
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            SurfaceTable table = SoilScenarios.Table();
            ContactSpec contacts = spec.BuildContacts(load, materials, hash, table);
            double top = double.NegativeInfinity; // the drone's top over its origin: the highest point of its shapes
            foreach (ContactShape s in contacts.Shapes)
            {
                if (s.Role == ContactRole.Support) continue;
                top = Math.Max(top, Math.Max(s.A.Y, s.B.Y) + (s.Role == ContactRole.Disc ? s.HalfThickness : s.Radius));
            }
            under = start + new Double3(0, top + StartGap, 0);
            var floor = StrikeScenarios.Box(material, under + new Double3(0, FloorThickness / 2, 0), new Double3(FloorHalfWidth, FloorThickness / 2, FloorHalfWidth));
            if (tilt != 0) floor = Tilted(floor, under, tilt * StrikeScenarios.DegToRad);
            FlightSetup setup = StrikeScenarios.Setup(spec, start, Quat.Identity, StrikeScenarios.One(floor), seed, true, null, table);
            setup.Mass = spec.BuildMass(load);
            setup.Contacts = contacts;
            setup.Contacts.BladeStrikes = true;
            setup.Contacts.FlatFaces = faces;
            StrikeScenarios.Airframe(spec)(setup);
            setup.GroundEffect = spec.BuildGroundEffect();
            setup.Interference = spec.BuildInterference();
            return setup;
        }

        /// <summary>One lean of RolledUnderTheFloor: the lean asked and the most reached (degrees, + the right side up: rolled left);
        /// the raised side's blade passes and damage events, the other side's passes; the raised side's shortest blade before and
        /// after (r/R); the raised side's first pass (s from the start, NaN never); the fastest roll back toward level within 50 ms
        /// of it (the strike's kick) and the fastest roll the lean loop made before it (rad/s, about the body's fore-aft axis).</summary>
        public struct Lean
        {
            public double Asked, Reached, TipBefore, TipAfter, FirstPassAt, Kick, Leaning;
            public int Passes, Damaged, OtherPasses;

            public string Describe() => $"asked {Asked:F0}°, reached {Reached:F1}°: the raised side's first pass at "
                + (double.IsNaN(FirstPassAt) ? "never" : FirstPassAt.ToString("F3") + " s") + $", {Passes} passes, {Damaged} damage events, "
                + $"its shortest blade {TipBefore:F3} → {TipAfter:F3} R; the lowered side's passes {OtherPasses}; the kick back {Kick:F2} rad/s "
                + $"against the lean's {Leaning:F2} rad/s";
        }

        /// <summary>RolledUnderTheFloor's outcome: the two leans; the press on the floor while level (N, the contacts' mean downward
        /// force while touching, from 2 s to the first lean); the most any turning blade's reach (its rotor's longest blade, its slab's half
        /// thickness) passed the floor's underside under it (m, negative while it stays under) and when (s); tunnels and crashes.</summary>
        public struct Rolled
        {
            public Lean Left, Right;
            public double Push, Over, OverAt;
            public int Tunnels, Crashes;

            public string Describe() => $"pressed with {Push:F0} N; left: {Left.Describe()}; right: {Right.Describe()}; the blades' reach past "
                + $"the underside at most {Over * 1000:F1} mm (at {OverAt:F3} s); {Tunnels} tunnels, {Crashes} crashes";
        }

        /// <summary>The lean loop's gain on its error, 1/s (assumed), and its fastest asked roll, °/s (measured: the pilot's flight
        /// under T02_south's floor leaned at 15–25 °/s); the pilot's hold of the stick after the raised side's first strike before
        /// centring it, s (measured: that flight's 0.46 s).</summary>
        public const double LeanGain = 3, LeanRate = 20, Reaction = 0.46;

        /// <summary>The bottle's press on the floor the throttle loop holds before the leans, N (measured: the pilot's flight under
        /// T02_south's floor pressed with 27–35 N as it leaned), and the loop's gain, stick per N·s (assumed: settles in about 0.2 s).
        /// Until the bottle touches, the loop climbs at ClimbSpeed (m/s, assumed: a gentle climb to the floor) on ClimbGain (stick
        /// per m/s per s) and Damping (stick per m/s) (assumed: a well damped climb, about 3 rad/s).</summary>
        public const double PressForce = 30, PressGain = 0.02, ClimbSpeed = 0.3, ClimbGain = 0.24, Damping = 0.14;

        /// <summary>
        /// D-151's lean under a floor (w25-pilot-asks 1.1): the drone with payload kg of bottle hovers under the floor (SimPilot,
        /// 0.5 s), a throttle loop climbs it to the floor and presses the bottle up to it with PressForce (SimPilot holding level, to
        /// 3 s), then, the throttle held where the loop left it as the pilot held theirs, a roll loop on the roll stick leans it lean
        /// degrees left, the right side up (2 s), SimPilot levels it (1.5 s), the roll loop leans it lean degrees right (2 s) and
        /// SimPilot levels it (1 s). The roll loop asks LeanGain of its error, at most LeanRate, through the controller's own rate
        /// curve; from the raised side's first strike it holds its stick for Reaction, as the pilot did, then centres it (acro: the
        /// attitude held) until the level. strikes false is the known-wrong: the blades pass into the floor without a strike. No
        /// step is scripted past the sticks.
        /// </summary>
        public static Rolled RolledUnderTheFloor(DroneSpec spec, double payload, double lean, bool strikes = true, ulong seed = 0x450F)
        {
            Loadout load = spec.Nominal;
            load.Payload = payload;
            FlightSetup setup = Setup(spec, load, "timber", seed, 0, true, out Double3 start, out Double3 under);
            setup.Contacts.BladeStrikes = strikes;
            ContactShape[] shapes = setup.Contacts.Shapes;
            var core = new FlightCore(setup);
            for (int k = 0; k < 16; k++) core.Advance(new StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = k >= 8 });
            var pilot = new SimPilot(core.Controller, start);
            int[] part = { spec.PartIndex("prop_rr"), spec.PartIndex("prop_fr"), spec.PartIndex("prop_rl"), spec.PartIndex("prop_fl") };
            const long press = 500, left = 3000, levelLeft = 5000, right = 6500, levelRight = 8500, end = 9500;
            var r = new Rolled { Over = double.NegativeInfinity };
            r.Left = new Lean { Asked = lean, FirstPassAt = double.NaN };
            r.Right = new Lean { Asked = -lean, FirstPassAt = double.NaN };
            double throttle = 0, push = 0, roll = 0;
            int pushed = 0;
            long first = core.State.Step, kickUntil = -1, centred = -1;
            for (long k = 0; k < end; k++)
            {
                if (k == press) throttle = pilot.Throttle;
                if (k >= press && k < left && k % pilot.Period == 0)
                {
                    double vy = core.State.Velocity.Y, now = core.Trace.ContactsTouching > 0 ? -core.Trace.ContactForce.Y : 0;
                    throttle += (now > 0 ? PressGain * (PressForce - DetMath.Min(now, 2 * PressForce)) : ClimbGain * (ClimbSpeed - vy))
                        * FlightCore.Dt * pilot.Period;
                    throttle = DetMath.Max(0, DetMath.Min(1, throttle));
                    pilot.HeldThrottle = DetMath.Max(0, DetMath.Min(1, throttle - Damping * vy));
                }
                StickSample stick = pilot.Sticks(core, core.State.Step * FlightCore.StepUs);
                bool leaning = k >= left && k < levelLeft || k >= right && k < levelRight;
                ref Lean phase = ref (k < right ? ref r.Left : ref r.Right);
                if (leaning)
                {
                    if (centred >= 0 && k >= centred) roll = 0;
                    else if (double.IsNaN(phase.FirstPassAt) && k % pilot.Period == 0)
                        roll = RollStick(core.Controller, DetMath.Max(-LeanRate, DetMath.Min(LeanRate, LeanGain * (Angle(core) - phase.Asked))));
                    stick.Roll = roll; // roll right is a positive stick and turns the right side down
                }
                if (k == left || k == right) phase.TipBefore = Shortest(core, phase.Asked > 0 ? 0 : 2);
                core.Advance(stick);
                double t = (core.State.Step - first) * FlightCore.Dt, angle = Angle(core);
                double toLevel = (phase.Asked > 0 ? -1 : 1) * core.State.BodyRate.Z; // the angle's rate is the body's fore-aft rate
                for (int i = 0; i < core.Events.Count; i++)
                {
                    FlightEvent e = core.Events[i];
                    if (e.Kind == EventKind.Tunnel) r.Tunnels++;
                    else if (e.Kind == EventKind.Crash) r.Crashes++;
                    if (!leaning || e.Kind != EventKind.BladeStrike && e.Kind != EventKind.BladeDamaged) continue;
                    int c = Array.IndexOf(part, e.Part);
                    if (c < 0) continue;
                    bool raised = phase.Asked > 0 ? c < 2 : c >= 2;
                    if (e.Kind == EventKind.BladeDamaged)
                    {
                        if (raised) phase.Damaged++;
                    }
                    else if (!raised) phase.OtherPasses++;
                    else
                    {
                        phase.Passes++;
                        if (double.IsNaN(phase.FirstPassAt))
                        {
                            phase.FirstPassAt = t;
                            kickUntil = k + 50;
                            centred = k + (long)(Reaction / FlightCore.Dt + 0.5);
                        }
                    }
                }
                if (leaning)
                {
                    phase.Reached = phase.Asked > 0 ? DetMath.Max(phase.Reached, angle) : DetMath.Min(phase.Reached, angle);
                    if (double.IsNaN(phase.FirstPassAt)) phase.Leaning = DetMath.Max(phase.Leaning, -toLevel);
                    else if (k <= kickUntil) phase.Kick = DetMath.Max(phase.Kick, toLevel);
                }
                if (k == levelLeft - 1) centred = -1;
                if (k == levelLeft - 1 || k == levelRight - 1) phase.TipAfter = Shortest(core, phase.Asked > 0 ? 0 : 2);
                if (k >= 2000 && k < left && core.Trace.ContactsTouching > 0 && core.Trace.ContactForce.Y < 0)
                {
                    push -= core.Trace.ContactForce.Y;
                    pushed++;
                }
                // Every turning blade's reach against the underside while its hub is under the floor: its disc's rim at its rotor's
                // longest blade, its slab's half thickness. A resting rotor's blades are the contact model's parts (its tunnels count
                // them), not a disc.
                Double3 up = core.State.Attitude.Rotate(new Double3(0, 1, 0));
                double tilt = DetMath.Sqrt(DetMath.Max(0, 1 - up.Y * up.Y));
                foreach (ContactShape d in shapes)
                {
                    if (d.Role != ContactRole.Disc || core.Contacts.Resting(d.Corner)) continue;
                    DamagedRotor rotor = core.Propulsion.Rotor(d.Corner);
                    double tip = 0;
                    for (int b = 0; b < rotor.Blades; b++) tip = DetMath.Max(tip, rotor.Blade(b).TipRadius);
                    Double3 hub = core.State.Position + core.State.Attitude.Rotate(d.A);
                    if (hub.Y > under.Y || DetMath.Abs(hub.X - under.X) > FloorHalfWidth || DetMath.Abs(hub.Z - under.Z) > FloorHalfWidth) continue;
                    double over = hub.Y + d.Radius * tip * tilt + d.HalfThickness * up.Y - under.Y;
                    if (over > r.Over)
                    {
                        r.Over = over;
                        r.OverAt = t;
                    }
                }
            }
            r.Push = pushed > 0 ? push / pushed : 0;
            return r;
        }

        // The roll angle, degrees: the body's right side over the level (+ rolled left).
        static double Angle(FlightCore core)
        {
            Double3 side = core.State.Attitude.Rotate(new Double3(1, 0, 0));
            return DetMath.Atan2(side.Y, DetMath.Sqrt(DetMath.Max(0, 1 - side.Y * side.Y))) / StrikeScenarios.DegToRad;
        }

        // The shortest blade of a side's two rotors (from corner c: rr and fr from 0, rl and fl from 2), r/R.
        static double Shortest(FlightCore core, int c)
        {
            double tip = 1;
            for (int i = c; i < c + 2; i++)
            {
                DamagedRotor rotor = core.Propulsion.Rotor(i);
                for (int b = 0; b < rotor.Blades; b++) tip = DetMath.Min(tip, rotor.Blade(b).TipRadius);
            }
            return tip;
        }

        // The roll stick whose ACTUAL setpoint is this rate (°/s, roll right positive), by bisection on the controller's curve.
        static double RollStick(FlightController fc, double rate)
        {
            double lo = -1, hi = 1;
            if (!(rate < fc.SetpointOf(0, 1))) return 1;
            if (!(rate > fc.SetpointOf(0, -1))) return -1;
            for (int i = 0; i < 40; i++)
            {
                double mid = (lo + hi) / 2;
                if (fc.SetpointOf(0, mid) < rate) lo = mid; else hi = mid;
            }
            return (lo + hi) / 2;
        }

        static double[] Nan() => new[] { double.NaN, double.NaN, double.NaN, double.NaN };

        // A box turned by angle (rad) about the world x axis through pivot: its axes and its centre.
        static ShapeGeometry Tilted(ShapeGeometry box, Double3 pivot, double angle)
        {
            DetMath.SinCos(angle, out double sn, out double cs);
            Double3 Turn(Double3 v) => new Double3(v.X, cs * v.Y - sn * v.Z, sn * v.Y + cs * v.Z);
            box.AxisX = Turn(box.AxisX);
            box.AxisY = Turn(box.AxisY);
            box.AxisZ = Turn(box.AxisZ);
            box.Center = pivot + Turn(box.Center - pivot);
            return box;
        }

        /// <summary>The clamped rig's outcome: the first pass's record (Mode Glance and Radius NaN for none), the passes, jams and
        /// damage events in all, the first jam's and the first damage's time (s, NaN never), the lead rotor's mean speed over the
        /// last 0.5 s (rad/s) and its shortest blade at the end (r/R).</summary>
        public struct Press
        {
            public PropStrikes.PassRecord First;
            public int Passes, Jams, Damaged;
            public double FirstJamAt, FirstDamageAt, MeanSpeed, ShortestTip;

            public string Describe() => $"{Passes} passes, {Jams} jams (the first at {At(FirstJamAt)}), {Damaged} damage events (the first at "
                + $"{At(FirstDamageAt)}), the rotor at {MeanSpeed:F0} rad/s over the last 0.5 s, the shortest blade {ShortestTip:F3} R; the first pass: "
                + (double.IsNaN(First.Radius) ? "none" : StrikeScenarios.Line(First));

            static string At(double t) => double.IsNaN(t) ? "never" : t.ToString("F3") + " s";
        }

        /// <summary>
        /// The lead disc (fl) on a clamped rig at full duty under a face at an angle (degrees) to its plane: a slab of a material over
        /// the drone held level, its underside sloping down toward fl, placed so the slab's deepest point (its rim's top edge on the
        /// face's low side, BladeCut's) is depth (m) past it; held there for seconds, the rotor spun up free first (0.3 s, the face
        /// 20 mm off). faces: the flat faces' law (false: model 108's).
        /// </summary>
        public static Press Pressed(DroneSpec spec, double angle, double depth, double seconds, string material = "timber", bool faces = true)
        {
            const int corner = 3;
            double a = angle * StrikeScenarios.DegToRad;
            DetMath.SinCos(a, out double sn, out double cs);
            Quat level = StrikeScenarios.Heading(StrikeScenarios.LeadHeading);
            Double3 hub = level.Rotate(spec.Motors[corner].Position), outward = new Double3(hub.X, 0, hub.Z);
            outward = outward * (1 / outward.Length());
            // The face's outward normal points down and away from the disc's low side; the slab's top edge reaches farthest along −n
            // at the rim on that side, h above the hub's plane.
            Double3 n = new Double3(0, -cs, 0) - outward * sn;
            double h = 0, radius = spec.Props.Diameter / 2;
            ContactSpec probe = spec.BuildContacts(spec.Nominal, ContactScenarios.RepositoryMaterials(out ulong hash), hash, SoilScenarios.Table());
            foreach (ContactShape s in probe.Shapes)
                if (s.Role == ContactRole.Disc && s.Corner == corner) h = s.HalfThickness;
            Double3 origin = StrikeScenarios.Sky, deepest = origin + hub + outward * radius + new Double3(0, h, 0);
            Double3 onFace = deepest + n * depth; // the face's plane passes depth past the deepest point, along its outward normal
            Double3 ex = outward, ey = n * -1, ez = Double3.Cross(ex, ey);
            ex = Double3.Cross(ey, ez);
            var slab = new ShapeGeometry
            {
                Kind = ShapeKind.Box, AxisX = ex * (1 / ex.Length()), AxisY = ey, AxisZ = ez * (1 / ez.Length()),
                HalfExtents = new Double3(FloorHalfWidth, FloorThickness / 2, FloorHalfWidth), Center = onFace + ey * (FloorThickness / 2),
                Material = RangeScenarios.World.MaterialId(material),
            };
            FlightSetup setup = StrikeScenarios.Setup(spec, origin, level, StrikeScenarios.One(slab), 0x450F, true, null, SoilScenarios.Table());
            setup.Contacts.FlatFaces = faces;
            var rig = new StrikeScenarios.Rig(setup, 1.0);
            rig.Core.Strikes.Record = new System.Collections.Generic.List<PropStrikes.PassRecord>();
            Double3 away = origin + n * 0.02;
            rig.Hold(away, 300);
            int log = rig.Log.Count, records = rig.Core.Strikes.Record.Count, part = spec.PartIndex("prop_fl");
            var r = new Press { FirstJamAt = double.NaN, FirstDamageAt = double.NaN };
            r.First.Radius = double.NaN;
            int steps = (int)(seconds * 1000);
            double sum = 0;
            for (int k = 0; k < steps; k++)
            {
                rig.Step(origin, default);
                double t = (k + 1) * 0.001;
                for (int j = log; j < rig.Log.Count; j++)
                {
                    FlightEvent e = rig.Log[j];
                    if (e.Part != part) continue;
                    if (e.Kind == EventKind.BladeStrike) r.Passes++;
                    else if (e.Kind == EventKind.RotorJammed)
                    {
                        r.Jams++;
                        if (double.IsNaN(r.FirstJamAt)) r.FirstJamAt = t;
                    }
                    else if (e.Kind == EventKind.BladeDamaged)
                    {
                        r.Damaged++;
                        if (double.IsNaN(r.FirstDamageAt)) r.FirstDamageAt = t;
                    }
                }
                log = rig.Log.Count;
                for (; double.IsNaN(r.First.Radius) && records < rig.Core.Strikes.Record.Count; records++)
                    if (rig.Core.Strikes.Record[records].Corner == corner && !rig.Core.Strikes.Record[records].Grind) r.First = rig.Core.Strikes.Record[records];
                if (k >= steps - 500) sum += rig.Now.RotorSpeed[corner];
            }
            r.MeanSpeed = sum / 500;
            r.ShortestTip = 1;
            DamagedRotor rotor = rig.Core.Propulsion.Rotor(corner);
            for (int b = 0; b < rotor.Blades; b++) r.ShortestTip = Math.Min(r.ShortestTip, rotor.Blade(b).TipRadius);
            return r;
        }
    }
}
