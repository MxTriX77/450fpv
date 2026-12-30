using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w27-pilot-flight 1.6c (docs/reviews/w27-grinding.md design G1): a prop blade at rest bears on soil by the table's tip law, the
    // legs' tips' own, over its plan in the soil, and the rest of its overlap is its dent. The depths are the hand's
    // (tools/flightbench/handcalc/w27_grinding.py section 3, on drone.json's three-blade sheet and surfaces.json). The known-wrong
    // (ContactSpec.BladeRestSoil off) is model 127's: a resting blade bears nothing on soil and the disc lies 106 mm in.
    public sealed class BladeRestSoilTests
    {
        const int Fl = RestScenarios.FrontLeft, Blades = 3;

        // A prop's low blades' two tips pressed into a soil a hundredth of a millimetre at a time, the drone on its left side with its
        // rotors at angle 0: blades 1 and 2 of the front-left prop lie 60° either side of straight down, each 30° to the ground, as
        // the hand's. At 5, 10 and 15 N up on a tip its lowest point has sunk to the hand's depth within 3 %, on every soil row the hand
        // prints. A soil a quarter weaker or stronger is 9-13 % off, and so fails.
        [TestCase("dry_crust", RainLevel.Sunny, 5.7, 7.4, 8.6)]
        [TestCase("dry_crust", RainLevel.Rain, 8.9, 11.6, 13.5)]
        [TestCase("dry_crust", RainLevel.SevereThunderstorm, 11.6, 15.1, 17.7)]
        [TestCase("meadow_sod", RainLevel.Sunny, 7.4, 9.6, 11.1)]
        [TestCase("meadow_sod", RainLevel.Rain, 11.6, 15.1, 17.7)]
        [TestCase("meadow_sod", RainLevel.SevereThunderstorm, 15.1, 19.7, 23.0)]
        [TestCase("weeds", RainLevel.Sunny, 7.4, 9.6, 11.1)]
        [TestCase("weeds", RainLevel.Rain, 11.6, 15.1, 17.7)]
        [TestCase("weeds", RainLevel.SevereThunderstorm, 15.1, 19.7, 23.0)]
        [TestCase("tilled", RainLevel.Sunny, 12.1, 15.8, 18.5)]
        [TestCase("tilled", RainLevel.Rain, 19.2, 25.0, 29.1)]
        [TestCase("tilled", RainLevel.SevereThunderstorm, 25.0, 32.4, 37.6)]
        public void ABladeTipSinksToTheTipLaw(string surface, RainLevel rain, double at5, double at10, double at15)
        {
            double[] loads = { 5, 10, 15 }, hand = { at5, at10, at15 };
            var sink = new double[2, 3];
            var next = new int[2];
            Pressed(surface, rain, true, 50, (rig, depth) =>
            {
                for (int b = 0; b < 2; b++)
                {
                    ContactModel.RestLoad l = rig.Contacts.RestLoadOf(Fl * Blades + 1 + b);
                    if (next[b] < 3 && l.Force.Y >= loads[next[b]]) sink[b, next[b]++] = l.Sink * 1e3;
                }
                return next[0] < 3 || next[1] < 3;
            });
            double most = 0;
            Pressed(surface, rain, false, 50, (rig, depth) =>
            {
                for (int j = 0; j < 4 * Blades; j++) most = Math.Max(most, rig.Contacts.RestLoadOf(j).Force.Length());
                return true;
            });
            TestContext.Out.WriteLine($"{surface} {rain}: sunk {sink[0, 0]:F1} / {sink[0, 1]:F1} / {sink[0, 2]:F1} mm and {sink[1, 0]:F1} / {sink[1, 1]:F1} / {sink[1, 2]:F1} mm "
                + $"at 5 / 10 / 15 N a tip; by hand {at5:F1} / {at10:F1} / {at15:F1} mm; the known-wrong, 50 mm in: {most:F1} N");
            Clauses.All(c =>
            {
                for (int b = 0; b < 2; b++)
                    for (int k = 0; k < 3; k++) c.That(sink[b, k], Is.EqualTo(hand[k]).Within(3).Percent, $"blade {b + 1} at {loads[k]} N");
                c.That(most, Is.Zero, "the known-wrong's blades bear nothing");
            });
        }

        // The soil's cut across the blade's motion (the hand's c·N_c·h·ℓ, PropStrikes.Grind's plough): the two tips 20 mm in saturated sod,
        // the drone slid 20 mm along the ground in the disc's plane. Past the friction μ_k·N each blade is held by c·N_c on the area it
        // shows along the slide: its height h across its own motion times its depth, h·ℓ·sin 30° over the length ℓ that is in. By hand
        // from the sheet's sections, as deep as each edge's half is in.
        [Test]
        public void TheSoilsCutHoldsABladeAcrossItsMotion()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            PropBlade blade = spec.Blade;
            double R = spec.Props.Diameter / 2, held = 0, up = 0, sink = 0, friction = 0, cohesion = 0;
            Rig at = Pressed("meadow_sod", RainLevel.SevereThunderstorm, true, 22, (rig, depth) => true);
            Assert.That(at.Contacts.SurfaceSet(at.Surface, out SoilSet soil), Is.True);
            for (int k = 0; k < 40; k++) at.Move(new Double3(0, 0, 0.0005));
            for (int b = 1; b < 3; b++)
            {
                ContactModel.RestLoad l = at.Contacts.RestLoadOf(Fl * Blades + b);
                held -= l.Force.Z / 2;
                up += l.Force.Y / 2;
                sink += l.Sink / 2;
            }
            friction = soil.KineticFriction * up;
            // By hand: the tip's lowest point sink deep; each section up the blade stands tall along the ground's normal, half of it
            // under the blade's middle line, which rises by a half (sin 30°) of the way from the tip.
            double sum = 0, step = blade.Span * R, tip = 0;
            for (int k = blade.Stations.Length - 1; k >= 0; k--)
            {
                double c = blade.Chord[k], t = blade.Thickness[k], sin = Math.Sin(blade.SectionAngle[k]), cos = Math.Cos(blade.SectionAngle[k]);
                double tall = (c * cos + t * sin) * Math.Cos(Math.PI / 6);
                if (k == blade.Stations.Length - 1) tip = tall;
                double deep = sink - tip / 2 - R * (1 - blade.Stations[k]) * 0.5 + tall / 2;
                sum += (c * sin + t * cos) * step * Math.Max(0, Math.Min(1, deep / tall));
            }
            cohesion = soil.Cohesion * PropStrikes.BearingFactor * sum * 0.5;
            TestContext.Out.WriteLine($"{sink * 1e3:F1} mm in, {up:F2} N up a tip: held {held:F2} N along the slide, the friction {friction:F2} N and the cut {held - friction:F2} N; by hand {cohesion:F2} N");
            Assert.That(held - friction, Is.EqualTo(cohesion).Within(10).Percent, "the cut");
        }

        // The drone set down on its left side on dry sod stands on its two low props, two tips each (three blades: the prop turns until
        // two share the load), and on its left legs' tips. The hub lies R·sin 30° up the disc's lean, and the 3.4 mm a tip's lowest corner
        // hangs under its blade's middle line, over the tips' sink and their own bend (66.9 mm less both for a disc on edge; the sheet's thin
        // end gives 2.2 mm a newton flatwise, 1.8 mm on the blade whose leading edge is down), the bells clear of the ground. Each tip carries what its dent bears and no more: under 15 N, sunk past the hand's 11.1 mm at 15 N by the drop. The
        // known-wrong falls through its props onto its motors' bells, the discs 106 mm in.
        [Test]
        public void APropOnEdgeStandsOnTwoTips()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double R = spec.Props.Diameter / 2;
            foreach (bool on in new[] { true, false })
            {
                var core = new FlightCore(GrindScenarios.PilotSetup(spec, "meadow_sod", 1, edit: s => s.Contacts.BladeRestSoil = on));
                int tunnels = 0;
                for (int k = 0; k < 3000; k++)
                {
                    core.Advance(new Control.StickSample { HostUs = core.State.Step * FlightCore.StepUs });
                    for (int i = 0; i < core.Events.Count; i++)
                        if (core.Events[i].Kind == EventKind.Tunnel) tunnels++;
                }
                FlightState s = core.State;
                Double3 axis = s.Attitude.Rotate(new Double3(0, 1, 0));
                double lean = Math.Sqrt(1 - axis.Y * axis.Y);
                bool bells = false;
                for (int i = 0; i < core.Contacts.ShapeCount; i++)
                    if (core.Contacts.Shape(i).Name.StartsWith("motor_") && core.Contacts.Touching(i)) bells = true;
                TestContext.Out.WriteLine($"{(on ? "bearing" : "the known-wrong")}: {Math.Acos(axis.Y) * 57.29577951308232:F1}° over, {s.Velocity.Length() * 1e3:F2} mm/s, a bell on the ground: {bells}, {tunnels} tunnels");
                Assert.That(tunnels, Is.Zero);
                Assert.That(bells, Is.EqualTo(!on), "a bell on the ground");
                foreach (int c in new[] { 2, Fl }) // rl, fl
                {
                    double hub = (s.Position + s.Attitude.Rotate(spec.Motors[c].Position)).Y, share = 0, sunk = 0;
                    int bear = 0;
                    for (int b = 0; b < Blades; b++)
                    {
                        ContactModel.RestLoad l = core.Contacts.RestLoadOf(c * Blades + b);
                        if (!(l.Force.Y > 0)) continue;
                        bear++;
                        share += l.Force.Y;
                        sunk += (l.Sink + l.Deflection) / 2;
                        TestContext.Out.WriteLine($"  {GrindScenarios.Ids[c]} blade {b}: {l.Force.Y:F2} N up, sunk {l.Sink * 1e3:F1} mm");
                        Assert.That(l.Force.Y, Is.LessThan(15), "within what its dent bears");
                        Assert.That(l.Sink, Is.GreaterThan(0.0111), "past the hand's depth at 15 N, from the drop");
                    }
                    double hand = R * 0.5 * lean + 0.0034 - sunk;
                    TestContext.Out.WriteLine($"  {GrindScenarios.Ids[c]}: {share:F1} N on {bear} tips, the hub {hub * 1e3:F1} mm up{(on ? $", by hand {hand * 1e3:F1}" : "")}, the disc's rim {(R * lean - hub) * 1e3:F0} mm in");
                    if (!on)
                    {
                        Assert.That(bear, Is.Zero, "the known-wrong's blades bear nothing");
                        Assert.That(R * lean - hub, Is.GreaterThan(0.09), "and its disc lies in the ground");
                        continue;
                    }
                    Assert.That(bear, Is.EqualTo(2), "it stands on two tips");
                    Assert.That(hub, Is.EqualTo(hand).Within(0.0005), "the hub, by hand (its mount gives a few tenths of a millimetre)");
                }
            }
        }

        // A blade the flight's start sets down inside a soil lies in its dent unloaded: the drone on its left side with its low props' tips
        // 20 mm in dry sod as placed carries nothing on them in its first step, and from there it only settles. Its overlap taken as a pressed
        // spring throws it up.
        [Test]
        public void ABladeSetDownInASoilLiesInItsDent()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = GrindScenarios.PilotSetup(spec, "meadow_sod", 1);
            double hub = (setup.StartPosition + setup.StartAttitude.Rotate(spec.Motors[Fl].Position)).Y;
            setup.StartPosition = setup.StartPosition + new Double3(0, spec.Props.Diameter / 4 - 0.020 - hub, 0);
            var core = new FlightCore(setup);
            double rise = 0, sunk = 0, load = 0;
            for (int k = 0; k < 500; k++)
            {
                core.Advance(new Control.StickSample { HostUs = core.State.Step * FlightCore.StepUs });
                rise = Math.Max(rise, core.State.Velocity.Y);
                if (k > 0) continue;
                ContactModel.RestLoad l = core.Contacts.RestLoadOf(Fl * Blades + 1);
                sunk = l.Sink;
                load = l.Force.Length();
            }
            TestContext.Out.WriteLine($"set down {sunk * 1e3:F1} mm in: {load:F2} N in the first step, {rise:F3} m/s up at most in 0.5 s");
            Assert.That(sunk, Is.EqualTo(0.0234).Within(0.001), "a low blade starts in the soil");
            Assert.That(load, Is.LessThan(1), "nothing pressed it there");
            Assert.That(rise, Is.LessThan(0.3), "and nothing throws it out");
        }

        // A blade that stops inside a soil its rotor carried it into lies there unloaded: a prop braking above its rest speed is neither a
        // part at rest nor, between two passes, a strike, so the drone's fall takes it in unresisted (a gap of its own), and no motion
        // pressed its spring. Turned once while it goes 30 mm into dry crust and stopped there it carries nothing; pressed a
        // millimetre further its tips bear. The whole depth read as a spring gave 420 N in a step and broke tips in a tipped landing.
        // A rotor past its rest speed for one step, its blades still over their dents, keeps their load.
        [Test]
        public void ABladeCarriedIntoASoilByABrakingPropLiesUnloaded()
        {
            Rig rig = Pressed("dry_crust", RainLevel.Sunny, true, -3, (r, depth) => true); // the tips 3 mm clear
            double Load() => rig.Contacts.RestLoadOf(Fl * Blades + 1).Force.Length() + rig.Contacts.RestLoadOf(Fl * Blades + 2).Force.Length();
            for (int k = 0; k < 330; k++) rig.Move(new Double3(0, -0.0001, 0), 1.1 * rig.RestSpeed, 2 * Math.PI / 330);
            Assert.That(Load(), Is.Zero, "turning, no part at rest");
            rig.Move(default);
            double first = Load(), sunk = rig.Contacts.RestLoadOf(Fl * Blades + 1).Sink;
            for (int k = 0; k < 100; k++) rig.Move(new Double3(0, -0.00001, 0));
            double pressed = Load();
            rig.Move(default, 1.1 * rig.RestSpeed, 1.1 * rig.RestSpeed * FlightCore.Dt);
            rig.Move(default);
            double again = Load();
            TestContext.Out.WriteLine($"stopped {sunk * 1e3:F1} mm in: {first:F2} N; a millimetre further {pressed:F1} N on two tips; after a step past the rest speed {again:F1} N");
            Clauses.All(c =>
            {
                c.That(sunk, Is.GreaterThan(0.025), "the tip stopped in the soil");
                c.That(first, Is.Zero, "nothing pressed it there");
                c.That(pressed, Is.GreaterThan(10), "and it bears what presses it from there");
                c.That(again, Is.GreaterThan(0.8 * pressed), "a step past the rest speed keeps the load");
            });
        }

        // What a start would have to turn (the note's section 2.1): a prop standing on its tips turned a third of a turn at 0.2 rad/s, the
        // drone free to be lifted. By hand the drive lifts the prop's share W over a tip, W·R·sin 60°, and the soil's cut comes on top;
        // the ESC's start gives 0.040 N·m (Bluejay 0.21) or 0.258 N·m (BLHeli_S) past the motor's friction, so it cannot. The
        // upturned drone (the pilot's P26) lies on its low blades nearly flat, so there the cut comes first: by hand c·N_c on
        // each section's height as far as it is in, at its own radius, is the most the pose can hold were its blades stiff. The sheet's thin ends
        // bend up out of the soil under their share (2.2 mm a newton), so it peaks at half of that.
        [TestCase(false)]
        [TestCase(true)]
        public void TurningAPropOnItsTipsTakesMoreThanAStartGives(bool upturned)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            // On its side the left props bear. Upturned the drone lies as it fell (HeatScenarios.UpsideSetup, since w27-pilot-flight 1.10
            // from its lowest disc's rim 3 mm up): the props that bear are the fall's, so each that does is turned, one or more.
            int bearing = 0;
            foreach (int c in upturned ? new[] { 0, 1, 2, Fl } : new[] { 2, Fl })
            {
                var core = new FlightCore(upturned ? HeatScenarios.UpsideSetup(spec) : GrindScenarios.PilotSetup(spec, "meadow_sod", 1));
                for (int k = 0; k < 3000; k++) core.Advance(new Control.StickSample { HostUs = core.State.Step * FlightCore.StepUs });
                double share = 0, most = 0, turned = 0, spin = spec.Motors[c].Clockwise ? -1 : 1, cut = 0;
                for (int b = 0; b < Blades; b++)
                {
                    share += core.Contacts.RestLoadOf(c * Blades + b).Force.Y;
                    if (upturned) cut += CutMoment(spec, core, "dirt_track", c, b);
                }
                if (upturned && share <= BladeLoadFloor) continue;
                bearing++;
                var rig = new Rig(core);
                for (int k = 0; k < 10472; k++)
                {
                    rig.Turn(c, 0.0002);
                    double against = 0;
                    for (int b = 0; b < Blades; b++)
                    {
                        ContactModel.RestLoad l = rig.Contacts.RestLoadOf(c * Blades + b);
                        double a = rig.State.RotorAngle[c] + 2 * Math.PI * b / Blades;
                        against -= l.Radius * Double3.Dot(rig.State.Attitude.InverseRotate(l.Force), new Double3(-Math.Sin(a), 0, spin * Math.Cos(a)));
                    }
                    if (against <= most) continue;
                    most = against;
                    turned = k * 0.0002 * 57.29577951308232;
                }
                double lift = share * spec.Props.Diameter / 2 * Math.Sin(Math.PI / 3);
                TestContext.Out.WriteLine($"{(upturned ? "upturned" : "on its side")}, {GrindScenarios.Ids[c]}: {share:F2} N on the prop, {most:F2} N·m at most, {turned:F0}° on; the lift alone by hand {lift:F2} N·m{(upturned ? $", the cut {cut:F2}" : "")}");
                Assert.That(share, Is.GreaterThan(BladeLoadFloor), "the prop bears");
                Assert.That(most, Is.GreaterThan(lift), "at least the lift over a tip");
                Assert.That(most, Is.GreaterThan(0.258), "past what either firmware's start gives");
                if (upturned) Assert.That(most, Is.LessThan(1.1 * cut), "no more than the soil's cut on stiff blades");
            }
            Assert.That(bearing, Is.GreaterThan(0), "the premise: a prop bears");
        }

        // By hand: the soil's cut's moment about corner c's shaft on blade b where it lies, N·m: c·N_c on each section's frontal height, as
        // far as the section is in the ground (at 0), times its radius.
        static double CutMoment(DroneSpec spec, FlightCore core, string surface, int c, int b)
        {
            SoilSet soil = Array.Find(SoilScenarios.Table().Surfaces, x => x.Name == surface).Dry;
            PropBlade blade = spec.Blade;
            BladeState state = core.Propulsion.Rotor(c).Blade(b);
            double R = spec.Props.Diameter / 2, spin = spec.Motors[c].Clockwise ? -1 : 1, a = core.State.RotorAngle[c] + 2 * Math.PI * b / Blades, sum = 0;
            Double3 up = core.State.Attitude.InverseRotate(new Double3(0, 1, 0)), radial = new Double3(Math.Cos(a), 0, spin * Math.Sin(a)), motion = new Double3(-Math.Sin(a), 0, spin * Math.Cos(a));
            for (int k = 0; k < blade.Stations.Length; k++)
            {
                double th = blade.SectionAngle[k] + state.FactoryPitch, st = Math.Sin(th), ct = Math.Cos(th), ch = blade.Chord[k], t = blade.Thickness[k], x = blade.Stations[k] * R;
                double middle = -(core.State.Position + core.State.Attitude.Rotate(spec.Motors[c].Position + radial * x)).Y;
                double tall = ch * Math.Abs(Double3.Dot(up, motion * ct + new Double3(0, st, 0))) + t * Math.Abs(Double3.Dot(up, motion * -st + new Double3(0, ct, 0)));
                sum += (ch * st + t * ct) * blade.Span * R * x * Math.Max(0, Math.Min(1, (middle + tall / 2) / tall));
            }
            return soil.Cohesion * PropStrikes.BearingFactor * sum;
        }

        // The grinding note's section 8, now that the ESC flies its firmware's start (1.6a): a drone lying on its side on its low props' tips
        // is armed, the throttle down. Its low rotors cannot lift it over a tip: tried 4 times, their ESCs give up, the props not a degree
        // on, the windings under the hand's 24.8 °C (`w27_upturned.py`, section 2). It is the blades that hold them, the bells clear of the
        // ground: their moment is all the start drives, by hand 0.138 N·m past the motor's friction at the idle's command, which is under
        // the start's 25 of 255 on Bluejay 0.19.2 (w27-pilot-flight 1.10f, D-195; `w27_grinding.py`, section 1: the four tries drive 0.138,
        // 0.193, 0.247 and 0.258): the mean over the first try, for the blades ring on a drive put on at once. Bluejay 0.21, flown to model
        // 139, drove 0.040 N·m three times. The two in the air run.
        [Test]
        public void AStartCannotTurnAPropOnItsTips()
        {
            var core = new FlightCore(GrindScenarios.PilotSetup(RepositoryDrone.Spec(), "meadow_sod", 1));
            double[] turned = new double[4], rest = new double[4], held = new double[4];
            const int from = 2101, to = 3500; // the first try: 0.101 s with every FET off after the arm, then 1.54 s of start
            for (int k = 0; k < 9000; k++)
            {
                Corners was = core.State.RotorAngle;
                core.Advance(new Control.StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = k >= 2000 });
                for (int c = 0; c < 4; c++)
                {
                    if (k == 1999) rest[c] = core.Propulsion.ShaftTorque(c);
                    if (k < 2000) continue;
                    turned[c] += Math.Abs(Math.IEEERemainder(core.State.RotorAngle[c] - was[c], 2 * Math.PI)) * 57.29577951308232;
                    if (k >= from && k < to) held[c] += (rest[c] - core.Propulsion.ShaftTorque(c)) / (to - from);
                }
            }
            var mode = new EscMode[4];
            for (int c = 0; c < 4; c++) mode[c] = (EscMode)(core.Propulsion.EscModes >> (8 * c) & 0xF);
            TestContext.Out.WriteLine("armed 7 s: " + string.Join("; ", new[] { 0, 1, 2, 3 }.Select(c =>
                $"{GrindScenarios.Ids[c]} {mode[c]}, turned {turned[c]:F2}°, held by {held[c]:F3} N·m, windings {core.Contacts.Health.WindingTemperature(c):F1} °C")));
            Clauses.All(t =>
            {
                foreach (int c in new[] { 2, Fl })
                {
                    t.That(turned[c], Is.LessThan(1), "no turn");
                    t.That(mode[c], Is.EqualTo(EscMode.Stopped), "given up");
                    t.That(held[c], Is.EqualTo(0.138).Within(25).Percent, "its blades hold what the first try drives");
                    t.That(core.Contacts.Health.WindingTemperature(c), Is.LessThan(25.3), "its windings under the hand's 24.8 °C");
                }
                t.That(mode[0] == EscMode.Run && mode[1] == EscMode.Run, Is.True, "the two in the air run");
            });
        }

        // A blade pointing straight down shows the soil no plan but its tip's end: pressed 20 mm in dry crust it carries q_t·z/z_ref on
        // the end face, fill·c·t of the last section, 2.8 N by hand.
        [Test]
        public void ABladeStraightDownBearsOnItsEnd()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            PropBlade b = spec.Blade;
            int tip = b.Stations.Length - 1;
            Rig rig = Pressed("dry_crust", RainLevel.Sunny, true, double.NaN, null, Math.PI, clear: spec.Props.Diameter / 4 + 0.004);
            for (int k = 0; k < 2400; k++) rig.Move(new Double3(0, -0.00001, 0));
            double deep = spec.Props.Diameter / 2 - rig.Hub, hand = 3e6 * deep / 0.025 * b.Fill[tip] * b.Chord[tip] * b.Thickness[tip], load = rig.Contacts.RestLoadOf(Fl * Blades).Force.Y;
            TestContext.Out.WriteLine($"{deep * 1e3:F1} mm in: {load:F2} N, by hand {hand:F2} N");
            Assert.That(hand, Is.GreaterThan(2.5));
            Assert.That(load, Is.EqualTo(hand).Within(3).Percent, "the end face alone");
        }

        // The soil's strength is all a sinking blade meets: pressed on at 5 m/s it carries what it does pressed on slowly at the same depth, no
        // more by its damper.
        [Test]
        public void AFastBladeMeetsNoMoreThanTheSoilsStrength()
        {
            var load = new double[2];
            for (int fast = 0; fast < 2; fast++)
            {
                Rig rig = Pressed("dry_crust", RainLevel.Sunny, true, 12, (r, depth) => true);
                rig.Fall = fast * 5;
                rig.Move(new Double3(0, -0.0005, 0));
                load[fast] = rig.Contacts.RestLoadOf(Fl * Blades + 1).Force.Y;
            }
            TestContext.Out.WriteLine($"{load[0]:F4} N slowly, {load[1]:F4} N at 5 m/s");
            Assert.That(load[0], Is.GreaterThan(10));
            Assert.That(load[1], Is.EqualTo(load[0]).Within(1e-6), "the cap holds the damper too");
        }

        // A sunk blade reads the ground where it is: slid at one height over a ridge's crest (SlopeScenarios.Ridge, 16.7° either side), 20 mm past it
        // its tip lies as deep as the far side has it there, and further on it comes out of the ground as that falls away. The near side's
        // plane, kept as a rigid face's is, rises on past the crest and has it 11 mm deeper.
        [Test]
        public void ABladeSlidOverACrestReadsTheFarSide()
        {
            const double z = SlopeScenarios.RidgeZ;
            MapWorld ridge = SlopeScenarios.Ridge();
            Rig rig = Pressed("meadow_sod", RainLevel.Sunny, true, double.NaN, null, 0, new FlightWorld(ridge), clear: 5);
            int blade = rig.Tip(1).Z < rig.Tip(2).Z ? 1 : 2; // the tip in front as it slides toward −z
            ContactModel.RestLoad Load() => rig.Contacts.RestLoadOf(Fl * Blades + blade);
            double Under() => SlopeScenarios.Ground(ridge, 0, rig.Tip(blade).Z).Height - rig.Tip(blade).Y; // the tip's middle line's, straight down
            rig.Move(new Double3(0, 0, z + 0.04 - rig.Tip(blade).Z));
            rig.Move(new Double3(0, 0.003 + Under(), 0));
            for (int k = 0; k < 1000; k++) rig.Move(new Double3(0, -0.00001, 0));
            double before = Load().Force.Y;
            for (int k = 0; k < 120; k++) rig.Move(new Double3(0, 0, -0.0005));
            double sink = Load().Sink, hand = Under() * Math.Cos(Math.Atan(0.3)) + 0.0034; // square to the face, the tip's lowest corner's
            for (int k = 0; k < 140; k++) rig.Move(new Double3(0, 0, -0.0005));
            TestContext.Out.WriteLine($"{before:F1} N before the crest; {sink * 1e3:F1} mm in 20 mm past it, by hand {hand * 1e3:F1}; {-Under() * 1e3:F0} mm over the ground 90 mm past it, {Load().Force.Length():F1} N");
            Assert.That(before, Is.GreaterThan(1), "it bears on the near side");
            Assert.That(sink, Is.EqualTo(hand).Within(0.0015), "the far side's depth (the blade and its mount give under 1.5 mm)");
            Assert.That(Under(), Is.LessThan(-0.005), "clear of the far side");
            Assert.That(Load().Force.Length(), Is.Zero, "so it carries nothing there");
        }

        // A blade slid out of the side of a soil shape is free of it at once, no Tunnel (a physics bug's event): a box of dry sod 5 m up, the low
        // tips 10 mm in its top, so 17 mm of each along it, slid 300 mm along it and out: 40 mm past the side all of the blade is out. Kept on
        // the top's plane it bore on nothing for the 0.1 m the query still finds the box in, and then would have logged a tunnel.
        [Test]
        public void ABladeSlidOutOfASoilsSideIsFree()
        {
            const double top = 5;
            FlightWorld sod = SoilScenarios.Floor("meadow_sod");
            var ground = new GroundSample[1];
            sod.SampleGround(new[] { new XZ(0, 0) }, ground);
            var box = new ShapeGeometry
            {
                Kind = ShapeKind.Box, Center = new Double3(5, top - 0.25, 0), AxisX = new Double3(1, 0, 0), AxisY = new Double3(0, 1, 0), AxisZ = new Double3(0, 0, 1),
                HalfExtents = new Double3(1, 0.25, 0.2), Surface = ground[0].Surface,
            };
            Rig rig = Pressed("meadow_sod", RainLevel.Sunny, true, double.NaN, null, 0, sod, StrikeScenarios.One(box), clear: 2 * top);
            rig.Move(new Double3(5, 0, 0)); // over it from beside, never through it
            rig.Move(new Double3(0, 0.004 - top, 0));
            for (int k = 0; k < 1400; k++) rig.Move(new Double3(0, -0.00001, 0));
            int blade = rig.Tip(1).Z < rig.Tip(2).Z ? 1 : 2;
            double before = rig.Contacts.RestLoadOf(Fl * Blades + blade).Force.Y, beside = 0;
            for (int k = 0; k < 600; k++)
            {
                rig.Move(new Double3(0, 0, -0.0005));
                if (rig.Tip(blade).Z < -0.24) beside = Math.Max(beside, rig.Contacts.RestLoadOf(Fl * Blades + blade).Force.Length());
            }
            TestContext.Out.WriteLine($"{before:F1} N in the soil, {beside:F2} N at most beside it, {rig.Tunnels} tunnels");
            Assert.That(before, Is.GreaterThan(3), "it bears in the soil");
            Assert.That(rig.Tip(blade).Z, Is.LessThan(-0.31), "it went out past the query's reach");
            Assert.That(beside, Is.Zero, "beside the soil it bears on nothing");
            Assert.That(rig.Tunnels, Is.Zero);
        }

        // The torque a resting prop hands its rotor is its moment with no turn, the moment it feels less its damping's share of the turn
        // (Propulsion.SetShaftLoad, for the rotor's implicit step). So with the damping right, the soil's cut's with the friction's, it hands over
        // the same torque whatever the rate, while the moment itself changes: a disc lying level 4 mm in a dirt track, dragged across it at
        // 0.5 m/s, turning at 0.1 and at 0.5 rad/s, settled at each.
        [Test]
        public void TheShaftsDampingCountsTheSoilsCut()
        {
            var moment = new double[2];
            var handed = new double[2];
            for (int k = 0; k < 2; k++)
            {
                double turn = (0.1 + 0.4 * k) * FlightCore.Dt;
                Rig rig = Pressed("dirt_track", RainLevel.Sunny, true, double.NaN, null, -60 * turn, clear: 0.01, roll: 180);
                rig.Move(new Double3(0, -0.004 - rig.Hub, 0));
                for (int j = 0; j < 60; j++) rig.Move(new Double3(0.0005, 0, 0), 1, turn);
                moment[k] = rig.Moment(Fl);
                handed[k] = rig.ShaftTorque(Fl);
            }
            TestContext.Out.WriteLine($"at 0.1 and 0.5 rad/s: the moment {moment[0]:F4} and {moment[1]:F4} N·m, the torque handed over {handed[0]:F4} and {handed[1]:F4}");
            Assert.That(moment[0] - moment[1], Is.GreaterThan(0.1), "the turn is damped");
            Assert.That(Math.Abs(handed[1] - handed[0]), Is.LessThan(0.15 * (moment[0] - moment[1])), "and the damping takes all of it back out");
        }

        // Soil only takes energy: over closed cycles, back where they began clear of the ground, the blades' contacts do negative work on the drone,
        // and lifting never gives back what pressing put in: pressed and lifted; five times over the same dent (each pays again: the dent
        // shrinks as the blade lifts); with a step past the rest speed; slid along; stopped, turned 60° in the air of its rotor and pressed again.
        [TestCase("dry_crust")]
        [TestCase("meadow_sod")]
        [TestCase("tilled")]
        public void SoilOnlyTakesEnergy(string surface)
        {
            var cycles = new (string Name, Action<Rig, Action<double>> Between)[]
            {
                ("pressed and lifted", (r, y) => { }),
                ("five times over its dent", (r, y) => { for (int k = 0; k < 4; k++) { y(5); y(-5); } }),
                ("a step past the rest speed", (r, y) => { r.Move(default, 1.1 * r.RestSpeed, 1.1 * r.RestSpeed * FlightCore.Dt); r.Move(default); }),
                ("slid 30 mm", (r, y) => { for (int k = 0; k < 300; k++) r.Move(new Double3(0, 0, 0.0001)); }),
                ("its rotor turned 60° and a millimetre more", (r, y) => { r.Move(default, 9 * r.RestSpeed, Math.PI / 3); r.Move(default); y(-1); }),
            };
            Clauses.All(c =>
            {
                foreach ((string name, Action<Rig, Action<double>> between) in cycles)
                {
                    Rig rig = Pressed(surface, RainLevel.Sunny, true, -2, (r, depth) => true); // the tips 2 mm clear
                    rig.Work = 0;
                    void Y(double mm) { for (int k = 0; k < Math.Abs(mm) * 20; k++) rig.Move(new Double3(0, Math.Sign(mm) * 0.00005, 0)); }
                    Y(-14);
                    double pressed = rig.Work;
                    between(rig, Y);
                    double low = rig.Work;
                    Y(30);
                    TestContext.Out.WriteLine($"{surface}, {name}: {pressed * 1e3:F1} mJ pressing, {(low - pressed) * 1e3:F1} between, {(rig.Work - low) * 1e3:F1} lifting; the cycle {rig.Work * 1e3:F1} mJ");
                    c.That(pressed, Is.LessThan(0), name + ": pressing takes work");
                    c.That(low, Is.LessThanOrEqualTo(pressed), name + ": what comes between gives none");
                    c.That(rig.Work - low, Is.InRange(0, -0.25 * low), name + ": lifting gives back the blade's own bend at most");
                    c.That(rig.Contacts.RestLoadOf(Fl * Blades + 1).Force.Length(), Is.Zero, name + ": clear again");
                }
            });
        }

        const double BladeLoadFloor = 1; // N: over fifteen times a blade's own weight

        // The header keeps the switch both ways, the last field of its contacts entry, and a model-126 log, whose entry ends before it, reads it
        // off and replays as it was flown, every step and event bit for bit. The log is a real one: 150 steps of model 126 at acf7cec0,
        // the pilot's drone falling on its left side onto dry crust, its low props' tips going 20 mm in with nothing to hold them. The
        // replay refuses another model's log, so the header's number is set to this build's for it: what differs since 126 is then
        // the switches the header carries. With the switch set on, the blades bear and the replay parts from the log.
        [Test]
        public void AModel126LogReadsOffAndReplaysAsFlown()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            foreach (bool on in new[] { true, false })
            {
                FlightSetup setup = GrindScenarios.PilotSetup(spec, "dry_crust", 1, edit: s => s.Contacts.BladeRestSoil = on);
                LogHeader header = LogHeader.For(setup, new FlightCore(setup));
                header.SetDrone(spec, spec.Nominal);
                Assert.That(LogHeader.Read(new MemoryStream(header.Encode())).Contacts.BladeRestSoil, Is.EqualTo(on), "the header keeps the switch");
            }

            byte[] log = Model126Log();
            LogHeader old = LogHeader.Read(new MemoryStream(log));
            Assert.That(old.ModelVersion, Is.EqualTo(126));
            Assert.That(old.Unknown, Is.Empty);
            Assert.That(old.Contacts.BladeRestSoil, Is.False, "a log without the field flew without it");
            foreach (bool on in new[] { false, true })
            {
                using var reader = new FlightLogReader(new MemoryStream(log));
                LogHeader h = reader.Header;
                h.ModelVersion = LogFormat.ModelVersion;
                // The controller's settings made since 126 (ANGLE's), at their defaults: a flight without an accelerometer reads none.
                h.Settings = h.Settings.Concat(LogHeader.SettingsOf(FcSettings.Default).Where(s => !h.Settings.Any(x => x.Name == s.Name))).ToArray();
                h.Contacts.BladeRestSoil |= on;
                ReplayResult r = FlightReplay.Run(reader, SoilScenarios.Floor("dry_crust"), h.DroneHash, null, h.Contacts.Surfaces.Hash, materialsHash: h.Contacts.MaterialsHash);
                TestContext.Out.WriteLine($"  the switch {(on ? "on" : "as read")}: {r.Outcome}, {r.Steps} steps; {r.Message}");
                Assert.That(r.Outcome, Is.EqualTo(on ? ReplayOutcome.Diverged : ReplayOutcome.Match), r.Message);
                if (!on) Assert.That(r.Steps, Is.EqualTo(150));
            }
        }

        static byte[] Model126Log()
        {
            using var file = new GZipStream(File.OpenRead(TestFiles.Find("unity/Packages/com.fpv450.sim/Tests/Fixtures/model126-on-its-side.log.gz")), CompressionMode.Decompress);
            var bytes = new MemoryStream();
            file.CopyTo(bytes);
            return bytes.ToArray();
        }

        // Standing on its props' tips in soil a step allocates nothing.
        [Test]
        public void APropStandingInSoilAllocatesNothing()
        {
            var core = new FlightCore(GrindScenarios.PilotSetup(RepositoryDrone.Spec(), "meadow_sod", 1));
            long start = 0;
            for (int k = 0; k < 2000; k++)
            {
                if (k == 1000) start = AllocProbe.Before();
                core.Advance(new Control.StickSample { HostUs = core.State.Step * FlightCore.StepUs });
            }
            long allocated = AllocProbe.After(start);
            Assert.That(core.Contacts.RestLoadOf(Fl * Blades + 1).Force.Y, Is.GreaterThan(BladeLoadFloor), "standing on it");
            Assert.That(allocated, Is.Zero, AllocProbe.Report());
        }

        // A flight's contacts moved by hand, a step at a time: the drone placed (Move) or free under its weight and its contacts while
        // one rotor is turned (Turn).
        sealed class Rig
        {
            readonly FlightCore _core;
            readonly DroneSpec _spec = RepositoryDrone.Spec();
            readonly StepEvents _events;
            public FlightState State;
            public ContactModel Contacts => _core.Contacts;
            public byte Surface;
            public double Fall;       // a speed down its moves do not show, m/s
            public double Work;       // the blades' contacts' work on the drone over its moves, J
            public int Tunnels;
            Double3 _force;

            /// <summary>The front-left hub's height, m, and its blade b's tip on the middle line (world).</summary>
            public double Hub => (State.Position + State.Attitude.Rotate(_spec.Motors[Fl].Position)).Y;
            public Double3 Tip(int b) => State.Position + State.Attitude.Rotate(_spec.Motors[Fl].Position + Radial(Fl, b) * (_spec.Props.Diameter / 2));

            /// <summary>The moment on corner c's shaft along its turn as the blades' loads make it, and as the rotor is handed it, N·m.</summary>
            public double Moment(int c)
            {
                double sum = 0;
                for (int b = 0; b < Blades; b++)
                {
                    ContactModel.RestLoad l = Contacts.RestLoadOf(c * Blades + b);
                    Double3 e = Radial(c, b);
                    double spin = _spec.Motors[c].Clockwise ? -1 : 1;
                    sum += l.Radius * Double3.Dot(State.Attitude.InverseRotate(l.Force), new Double3(-e.Z * spin, 0, e.X * spin));
                }
                return sum;
            }

            public double ShaftTorque(int c) => _core.Propulsion.ShaftTorque(c);

            Double3 Radial(int c, int b)
            {
                double a = State.RotorAngle[c] + 2 * Math.PI * b / Blades;
                return new Double3(Math.Cos(a), 0, (_spec.Motors[c].Clockwise ? -1 : 1) * Math.Sin(a));
            }

            public double RestSpeed { get; }

            public Rig(FlightCore core, double restSpeed = 0)
            {
                _core = core;
                RestSpeed = restSpeed;
                _events = new StepEvents(StepEvents.ForContacts(core.Contacts.ShapeCount));
                State = core.State;
            }

            public void Move(Double3 by, double spin = 0, double turn = 0)
            {
                FlightState was = State;
                State.Position = State.Position + by;
                for (int c = 0; c < 4; c++)
                {
                    double a = State.RotorAngle[c] + turn;
                    State.RotorSpeed[c] = spin;
                    State.RotorAngle[c] = a > Math.PI ? a - 2 * Math.PI : a;
                }
                State.Velocity = new Double3(by.X, 0, by.Z) * (1 / FlightCore.Dt) + new Double3(0, -Fall, 0); // pressed at rest, slid at its speed
                Sense(was);
                Double3 f = default, m = default;
                StepTrace t = default;
                Contacts.Forces(ref State, _core.Body, ref f, ref m, ref t, _events);
                Double3 force = default;
                for (int j = 0; j < 4 * Blades; j++) force = force + Contacts.RestLoadOf(j).Force;
                Work += 0.5 * Double3.Dot(force + _force, by);
                _force = force;
            }

            public void Turn(int corner, double angle)
            {
                FlightState was = State;
                Double3 f = default, m = default;
                StepTrace t = default;
                Contacts.Step(ref State, _core.Body, Contacts.Passes(State), ref f, ref m, ref t, _events);
                double a = State.RotorAngle[corner] + angle;
                State.RotorAngle[corner] = a > Math.PI ? a - 2 * Math.PI : a;
                Sense(was);
            }

            void Sense(in FlightState was)
            {
                State.Step++;
                _events.Clear();
                Contacts.Sense(was, ref State, _events);
                for (int i = 0; i < _events.Count; i++)
                    if (_events[i].Kind == EventKind.Tunnel && Contacts.Shape(_events[i].Index).Role == ContactRole.Blade) Tunnels++;
            }
        }

        // The drone on its left side (roll) over surface, its low discs on edge and its rotors at angle, let down from where the front-left
        // prop's tips are clear (m) of the ground until they are depth mm in or pressing says stop; depth NaN leaves it up there.
        // world and objects: another ground than surface's floor.
        static Rig Pressed(string surface, RainLevel rain, bool on, double depth, Func<Rig, double, bool> pressing, double angle = 0, FlightWorld world = null,
            RuntimeObject[] objects = null, double clear = 0.004, double roll = GrindScenarios.Roll)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double rest = 0;
            var core = new FlightCore(GrindScenarios.PilotSetup(spec, surface, 1, rain, roll, s =>
            {
                s.Contacts.BladeRestSoil = on;
                s.Asymmetry = null; // the sheet's own blades, no drawn pitch
                rest = s.Contacts.BladeRestSpeed;
                if (world != null) s.World = world;
                if (objects != null) s.RuntimeObjects = objects;
            }));
            var rig = new Rig(core, rest);
            var ground = new GroundSample[1];
            core.World.SampleGround(new[] { new XZ(0, 0) }, ground);
            rig.Surface = ground[0].Surface;
            for (int c = 0; c < 4; c++) rig.State.RotorAngle[c] = angle;
            Double3 hub = rig.State.Position + rig.State.Attitude.Rotate(spec.Motors[Fl].Position);
            rig.Move(new Double3(-hub.X, spec.Props.Diameter / 4 + clear - hub.Y, -hub.Z));
            for (double down = -1e3 * clear; down < depth; down += 0.01)
            {
                rig.Move(new Double3(0, -0.00001, 0));
                if (!pressing(rig, down)) break;
            }
            return rig;
        }
    }
}
