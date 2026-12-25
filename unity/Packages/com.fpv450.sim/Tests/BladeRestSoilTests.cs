using System;
using System.IO;
using System.IO.Compression;
using Fpv450.Sim.Contact;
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
    // (ContactSpec.BladeRestSoil off) is model 126's: a resting blade bears nothing on soil and the disc lies 106 mm in.
    public sealed class BladeRestSoilTests
    {
        const int Fl = RestScenarios.FrontLeft, Blades = 3;

        // A prop's low blades' two tips pressed into a soil a hundredth of a millimetre at a time, the drone on its left side with its
        // rotors at angle 0: blades 1 and 2 of the front-left prop lie 60° either side of straight down, each 30° to the ground, as
        // the hand's. At 5, 10 and 15 N up on a tip it has sunk to the hand's depth within 10 %, on every soil row the hand prints.
        // The tip's sink is its lowest point's; the hand's strips lie on one line at that depth, the sim's two edges each bear half the
        // section at their own, and the lower edge of a widening blade rises slower than its middle line: the sim reads 3–9 % shallower.
        [TestCase("dry_crust", RainLevel.Sunny, 5.2, 6.9, 8.1)]
        [TestCase("dry_crust", RainLevel.Rain, 8.5, 11.3, 13.3)]
        [TestCase("dry_crust", RainLevel.SevereThunderstorm, 11.3, 14.9, 17.5)]
        [TestCase("meadow_sod", RainLevel.Sunny, 6.9, 9.1, 10.8)]
        [TestCase("meadow_sod", RainLevel.Rain, 11.3, 14.9, 17.5)]
        [TestCase("meadow_sod", RainLevel.SevereThunderstorm, 14.9, 19.7, 23.1)]
        [TestCase("weeds", RainLevel.Sunny, 6.9, 9.1, 10.8)]
        [TestCase("weeds", RainLevel.Rain, 11.3, 14.9, 17.5)]
        [TestCase("weeds", RainLevel.SevereThunderstorm, 14.9, 19.7, 23.1)]
        [TestCase("tilled", RainLevel.Sunny, 11.8, 15.6, 18.4)]
        [TestCase("tilled", RainLevel.Rain, 19.2, 25.2, 29.5)]
        [TestCase("tilled", RainLevel.SevereThunderstorm, 25.2, 32.9, 38.3)]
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
                    for (int k = 0; k < 3; k++) c.That(sink[b, k], Is.EqualTo(hand[k]).Within(10).Percent, $"blade {b + 1} at {loads[k]} N");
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
        // two share the load), and on its left legs' tips. The hub lies R·sin 30° up the disc's lean over the tips' sink (63.5 mm for a
        // disc on edge), the bells clear of the ground. Each tip carries what its dent bears and no more: under 15 N, sunk past the
        // hand's 10.8 mm at 15 N by the drop. The known-wrong falls through its props onto its motors' bells, the discs 106 mm in.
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
                        sunk += l.Sink / 2;
                        TestContext.Out.WriteLine($"  {GrindScenarios.Ids[c]} blade {b}: {l.Force.Y:F2} N up, sunk {l.Sink * 1e3:F1} mm");
                        Assert.That(l.Force.Y, Is.LessThan(15), "within what its dent bears");
                        Assert.That(l.Sink, Is.GreaterThan(0.0108), "past the hand's depth at 15 N, from the drop");
                    }
                    double hand = R * 0.5 * lean - sunk;
                    TestContext.Out.WriteLine($"  {GrindScenarios.Ids[c]}: {share:F1} N on {bear} tips, the hub {hub * 1e3:F1} mm up{(on ? $", by hand {hand * 1e3:F1}" : "")}, the disc's rim {(R * lean - hub) * 1e3:F0} mm in");
                    if (!on)
                    {
                        Assert.That(bear, Is.Zero, "the known-wrong's blades bear nothing");
                        Assert.That(R * lean - hub, Is.GreaterThan(0.09), "and its disc lies in the ground");
                        continue;
                    }
                    Assert.That(bear, Is.EqualTo(2), "it stands on two tips");
                    // The tip's lower edge lies 1.6 mm under the blade's middle line, the blade and its mount give under 1 mm.
                    Assert.That(hub, Is.EqualTo(hand).Within(0.002), "the hub, by hand");
                }
            }
        }

        // A blade the flight's start sets down inside a soil lies in its dent unloaded: the pilot's upturned drone (HeatScenarios.UpsideSetup,
        // its low blades 19 mm in as placed) stays as it was laid. Its overlap taken as a pressed spring threw it over at 6 rad/s
        // from the first step and dented both bells.
        [Test]
        public void ABladeSetDownInASoilLiesInItsDent()
        {
            var core = new FlightCore(HeatScenarios.UpsideSetup(RepositoryDrone.Spec()));
            double spin = 0, sunk = 0;
            int damaged = 0;
            for (int k = 0; k < 2000; k++)
            {
                core.Advance(new Control.StickSample { HostUs = core.State.Step * FlightCore.StepUs });
                spin = Math.Max(spin, core.State.BodyRate.Length());
                if (k == 0) sunk = core.Contacts.RestLoadOf(Fl * Blades + 1).Sink;
                for (int i = 0; i < core.Events.Count; i++)
                    if (core.Events[i].Kind == EventKind.MotorDamaged || core.Events[i].Kind == EventKind.BladeDamaged) damaged++;
            }
            TestContext.Out.WriteLine($"set down {sunk * 1e3:F1} mm in: {spin:F2} rad/s at most in 2 s, {damaged} damage events");
            Assert.That(sunk, Is.GreaterThan(0.01), "a low blade starts in the soil");
            Assert.That(spin, Is.LessThan(2), "it settles, 3 mm down onto its payload");
            Assert.That(damaged, Is.Zero);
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
        // upturned drone (the pilot's P26) lies on its low blades nearly flat, so there the cut is most of it.
        [TestCase(false)]
        [TestCase(true)]
        public void TurningAPropOnItsTipsTakesMoreThanAStartGives(bool upturned)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            foreach (int c in new[] { 2, Fl })
            {
                var core = new FlightCore(upturned ? HeatScenarios.UpsideSetup(spec) : GrindScenarios.PilotSetup(spec, "meadow_sod", 1));
                for (int k = 0; k < 3000; k++) core.Advance(new Control.StickSample { HostUs = core.State.Step * FlightCore.StepUs });
                double share = 0, most = 0, turned = 0, spin = spec.Motors[c].Clockwise ? -1 : 1;
                for (int b = 0; b < Blades; b++) share += core.Contacts.RestLoadOf(c * Blades + b).Force.Y;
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
                TestContext.Out.WriteLine($"{(upturned ? "upturned" : "on its side")}, {GrindScenarios.Ids[c]}: {share:F2} N on the prop, {most:F2} N·m at most, {turned:F0}° on; the lift alone by hand {lift:F2} N·m");
                Assert.That(share, Is.GreaterThan(BladeLoadFloor), "the prop bears");
                Assert.That(most, Is.GreaterThan(lift), "at least the lift over a tip");
                Assert.That(most, Is.GreaterThan(0.258), "past what either firmware's start gives");
            }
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
            readonly StepEvents _events;
            public FlightState State;
            public ContactModel Contacts => _core.Contacts;
            public byte Surface;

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
                State.Velocity = new Double3(by.X, 0, by.Z) * (1 / FlightCore.Dt); // pressed at rest, slid at its speed
                Sense(was);
                Double3 f = default, m = default;
                StepTrace t = default;
                Contacts.Forces(ref State, _core.Body, ref f, ref m, ref t, _events);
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
            }
        }

        // The drone on its left side over surface, its low discs on edge and its rotors at angle 0, let down from where the front-left
        // prop's tips are 4 mm clear until they are depth mm in or pressing says stop.
        static Rig Pressed(string surface, RainLevel rain, bool on, double depth, Func<Rig, double, bool> pressing)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double rest = 0;
            var core = new FlightCore(GrindScenarios.PilotSetup(spec, surface, 1, rain, edit: s =>
            {
                s.Contacts.BladeRestSoil = on;
                s.Asymmetry = null; // the sheet's own blades, no drawn pitch
                rest = s.Contacts.BladeRestSpeed;
            }));
            var rig = new Rig(core, rest);
            var ground = new GroundSample[1];
            core.World.SampleGround(new[] { new XZ(0, 0) }, ground);
            rig.Surface = ground[0].Surface;
            for (int c = 0; c < 4; c++) rig.State.RotorAngle[c] = 0;
            double hub = (rig.State.Position + rig.State.Attitude.Rotate(spec.Motors[Fl].Position)).Y;
            rig.Move(new Double3(0, spec.Props.Diameter / 4 + 0.004 - hub, 0));
            for (double down = -4; down < depth; down += 0.01)
            {
                rig.Move(new Double3(0, -0.00001, 0));
                if (!pressing(rig, down)) break;
            }
            return rig;
        }
    }
}
