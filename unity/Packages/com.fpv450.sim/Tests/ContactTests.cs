using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // ground-contact (p6-flight-core 1.6) on the world-query stub: drone.json's contact shapes, physics_materials.json,
    // the scenarios (ContactScenarios), and the log's contacts and runtime objects through a replay.
    public sealed class ContactTests
    {
        static MaterialRow[] Materials(out ulong hash) => ContactScenarios.RepositoryMaterials(out hash);

        static ulong MaterialsHash()
        {
            Materials(out ulong hash);
            return hash;
        }

        // ---- drone.json's contacts block ---------------------------------------------------------------------------------

        [Test]
        public void TheDroneCarriesItsContactShapes()
        {
            // w17-four-legs 1.3: model 105's drone on its skids (the fixture), the file this was written on, until the four legs' tubes are refined (photo W).
            DroneSpec spec = SkidsDrone.Spec();
            Assert.That(spec.Contacts, Is.Not.Null);
            var roles = new Dictionary<ContactRole, int>();
            foreach (ContactShape s in spec.Contacts.Shapes) roles[s.Role] = roles.TryGetValue(s.Role, out int n) ? n + 1 : 1;
            Assert.That(roles[ContactRole.Support], Is.EqualTo(8), "two spheres a leg: the overhang end and the T-joint (P3)");
            Assert.That(roles[ContactRole.Skid], Is.EqualTo(4));
            Assert.That(roles[ContactRole.Disc], Is.EqualTo(4));
            Assert.That(spec.Contacts.Margin, Is.EqualTo(0.1));
            foreach (ContactShape s in spec.Contacts.Shapes)
            {
                if (s.Role == ContactRole.Support)
                {
                    Assert.That(s.A.Y - s.Radius, Is.EqualTo(-0.253).Within(1e-12), s.Name + ": the skid's bottom (p5-drone 1.2)");
                    Assert.That(s.Material, Is.EqualTo("polymer"), "the plastic skid (p7g-legs 1.1)");
                }
                if (s.Name == "arm_rr_a")
                {
                    Assert.That(s.Radius, Is.EqualTo(0.003), "the 6 mm plate's half-thickness (P5)");
                    Assert.That(s.StiffnessUp, Is.EqualTo(18000), "1.8e4 N/m out of its plane at the post (P5)");
                    Assert.That(s.Stiffness, Is.GreaterThan(s.StiffnessUp), "a plate is stiffer in its plane");
                }
            }
        }

        [Test]
        public void ShapesFollowTheirPartsThroughTheLoadout()
        {
            // w17-four-legs 1.3: model 105's drone on its skids (the fixture), the file this was written on, until the four legs' tubes are refined (photo W).
            DroneSpec spec = SkidsDrone.Spec();
            MaterialRow[] m = Materials(out ulong h);
            ContactSpec on = spec.BuildContacts(spec.Nominal, m, h);
            Loadout offLoadout = spec.Nominal;
            offLoadout.Legs = false;
            ContactSpec off = spec.BuildContacts(offLoadout, m, h);
            // Since model 52 (p7f-damage 1.3b) each prop's blades follow every other shape: 4 rotors × the prop's blades (the skids drone's two) × 4 span segments
            // × their 2 edges.
            int blades = 4 * spec.Props.Blades * ContactSpec.BladeSegmentEnds.Length * 2;
            Assert.That(on.Shapes.Length, Is.EqualTo(spec.Contacts.Shapes.Length + blades));
            Assert.That(Array.FindAll(on.Shapes, s => s.Role == ContactRole.Blade).Length, Is.EqualTo(blades));
            foreach (ContactShape s in off.Shapes)
                Assert.That(s.Role == ContactRole.Support || s.Role == ContactRole.Skid || s.Name.StartsWith("leg_"), Is.False, s.Name + " comes off with the legs");
            Assert.That(off.Shapes.Length, Is.EqualTo(on.Shapes.Length - 16));
            ContactShape coilOn = Array.Find(on.Shapes, s => s.Name == "coil"), coilOff = Array.Find(off.Shapes, s => s.Name == "coil");
            // Since model 64 the coil's shapes are D01's canister's (its part, coil.housing): the body's aft core end at y −0.126729
            // (drone.json, derived), the pack inside it hidden.
            Assert.That(coilOn.Part, Is.EqualTo(spec.Coil.Housing), "the canister's shape");
            Assert.That(coilOn.A.Y, Is.EqualTo(-0.126729), "the canister beneath the frame (D-050)");
            Assert.That(coilOff.A.Y, Is.EqualTo(-0.126729), "legs off it stays where it is (D-050: the build moves nothing)");
            Assert.That(coilOff.A.Z - coilOff.B.Z, Is.EqualTo(coilOn.A.Z - coilOn.B.Z).Within(1e-12));
            Assert.That(LaunchStand.RestingOrigin(spec, off, default).Y, Is.EqualTo(0.253), "the arms' undersides on the 0.25 m posts");

            Loadout none = spec.Nominal;
            none.Payload = 0;
            Assert.That(Array.Exists(spec.BuildContacts(none, m, h).Shapes, s => s.Name.StartsWith("payload")), Is.False, "no payload, no payload shapes");
            Loadout two = spec.Nominal;
            two.Payload = 2;
            ContactShape big = Array.Find(spec.BuildContacts(two, m, h).Shapes, s => s.Name == "payload");
            ContactShape one = Array.Find(on.Shapes, s => s.Name == "payload");
            Assert.That(big.Radius / one.Radius, Is.EqualTo(Math.Pow(2, 1.0 / 3)).Within(1e-12), "the payload's shapes scale with it (DRN-03)");
            Assert.That(big.A.Y - big.Radius, Is.EqualTo(one.A.Y - one.Radius).Within(1e-12), "the bottle on top grows upwards, its underside stays put");
        }

        [TestCase("\"radius_m\": {\"value\": 0.005, \"label\": \"measured\", \"note\": \"legs.foot_radius_m\"}", "\"radius_m\": {\"value\": 0.006, \"label\": \"measured\"}", "legs.foot_radius_m")]
        [TestCase("\"role\": \"disc\", \"corner\": \"rr\"", "\"role\": \"disc\", \"corner\": \"fr\"", "motor's position_m")]
        [TestCase("\"stiffness_up_n_per_m\": {\"value\": 18000", "\"stiffness_upward\": {\"value\": 18000", "not a field of the schema")]
        [TestCase("\"role\": \"skid\"", "\"role\": \"sled\"", "is not one of")]
        public void AFaultyContactsBlockIsRefused(string from, string to, string expected)
        {
            // w17-four-legs 1.3: model 105's drone on its skids (the fixture), the file this was written on, until the four legs' tubes are refined (photo W).
            string text = SkidsDrone.Text();
            int at = text.IndexOf(from, StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThan(0), "the fixture text is in drone.json");
            string broken = text.Substring(0, at) + to + text.Substring(at + from.Length);
            var e = Assert.Throws<DroneSpecException>(() => DroneSpec.Parse(broken));
            StringAssert.Contains(expected, e.Message);
        }

        [Test]
        public void TheBootstrapFixtureHasNoContacts() => Assert.That(BootstrapDrone.Spec().Contacts, Is.Null);

        // ---- physics_materials.json -------------------------------------------------------------------------------------

        [Test]
        public void ThePhysicsMaterialsAreRead()
        {
            MaterialRow[] rows = Materials(out ulong hash);
            Assert.That(hash, Is.Not.EqualTo(0UL));
            var steel = Array.Find(rows, r => r.Name == "steel");
            var sheet = Array.Find(rows, r => r.Name == "sheet_metal");
            Assert.That(steel.Rigid, Is.True, "steel is rigid per part");
            Assert.That(steel.StaticFriction, Is.EqualTo(0.35));
            Assert.That(steel.KineticFriction, Is.EqualTo(0.28));
            Assert.That(sheet.Rigid, Is.False);
            Assert.That(sheet.Stiffness, Is.EqualTo(20000));
            Assert.That(sheet.DampingRatio, Is.EqualTo(0.03));
            Assert.That(Array.Exists(rows, r => r.Name == "timber" && r.Rigid), Is.True);
            Assert.Throws<FormatException>(() => PhysicsMaterials.Parse("{\"materials\": {\"x\": {\"friction_static\": 0.2, \"friction_kinetic\": 0.3}}}", out _));
            Assert.Throws<FormatException>(() => PhysicsMaterials.Parse("{\"materials\": {\"x\": {\"friction_static\": 0.4, \"friction_kinetic\": 0.3, \"stiffness_n_per_m\": 100}}}", out _));
        }

        // asset-pipeline (p7f-damage 1.1a) "Every row says what a blade meets", the loader's half (tools/blender's
        // test_every_row_says_what_a_blade_meets is the validator's): every row's hardness, crush strength (0 for the file's
        // null) and density are read; the hard rows are harder than the blade's props.blade hardness_pa, the soft ones softer;
        // and a copy whose concrete row lacks hardness_pa is refused, naming the row and the field.
        [Test]
        public void EveryRowSaysWhatABladeMeets()
        {
            MaterialRow[] rows = Materials(out _);
            double blade = RepositoryDrone.Spec().Blade.Hardness;
            foreach (MaterialRow r in rows)
            {
                TestContext.Out.WriteLine($"{r.Name}: hardness {r.Hardness:E2} Pa ({r.Hardness / blade:F3} × the blade's), crush "
                    + (r.CrushStrength == 0 ? "null" : r.CrushStrength.ToString("E2")) + $" Pa, density {r.Density} kg/m³");
                Assert.That(r.Hardness, Is.GreaterThan(0), r.Name);
                Assert.That(r.Density, Is.GreaterThan(0), r.Name);
            }
            foreach (string hard in new[] { "concrete", "masonry", "steel", "glass" })
                Assert.That(Array.Find(rows, r => r.Name == hard).Hardness, Is.GreaterThan(blade), hard);
            foreach (string soft in new[] { "timber", "bark", "rubber" })
                Assert.That(Array.Find(rows, r => r.Name == soft).Hardness, Is.LessThan(blade), soft);
            Assert.That(Array.FindAll(rows, r => r.CrushStrength == 0).Length, Is.EqualTo(5), "the thin compliant rows' null crush");

            string text = File.ReadAllText(ContactScenarios.RepositoryFile(PhysicsMaterials.RelativePath));
            int concrete = text.IndexOf("\"concrete\": {", StringComparison.Ordinal);
            int at = text.IndexOf("\"hardness_pa\": {", concrete, StringComparison.Ordinal);
            int end = text.IndexOf('}', at) + 1;
            string without = text.Substring(0, at) + "\"no_hardness\": 0" + text.Substring(end);
            var e = Assert.Throws<FormatException>(() => PhysicsMaterials.Parse(without, out _));
            StringAssert.Contains("materials.concrete.hardness_pa: missing", e.Message);
        }

        [Test]
        public void AWorldMaterialWithoutARowIsRefused()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            MaterialRow[] m = Materials(out ulong h);
            var setup = ContactScenarios.Setup(spec, m, h, true, new Double3(0, 1, 0));
            setup.World = new FlightWorld(new FloorWorld(0, "belt_bare", "steel", "unobtainium"));
            var e = Assert.Throws<ArgumentException>(() => new FlightCore(setup));
            StringAssert.Contains("unobtainium", e.Message);
        }

        // ---- the scenarios ----------------------------------------------------------------------------------------------

        [Test]
        public void HoldTheSticksAndItLeavesTheGround()
        {
            MaterialRow[] m = Materials(out ulong h);
            // w17-four-legs 1.3: model 105's drone on its skids (the fixture), the file this was written on, until the four legs' landings are re-derived (the sockets' play rocks the body; the legs-off build takes the sockets).
            ContactScenarios.Landing held = ContactScenarios.Land(SkidsDrone.Spec(), m, h, false);
            ContactScenarios.Landing cut = ContactScenarios.Land(SkidsDrone.Spec(), m, h, true);
            TestContext.Out.WriteLine($"held: touch {held.TouchSpeed:F3} m/s, left at {held.LeaveSpeed:F3} m/s, rose {held.SeparationHeight * 1e3:F1} mm; "
                + $"cut: rose {cut.SeparationHeight * 1e3:F1} mm, at rest {cut.Settled:F3} s after the touch "
                + "(model 26's assumed 10 kN/m legs: left at 0.281 m/s, rose 209.5 mm; cut: rose 2.8 mm, at rest 0.239 s)");
            Assert.That(held.TouchSpeed, Is.EqualTo(0.5).Within(0.05), "the slow glide path's 0.5 m/s");
            Assert.That(held.Separated, Is.True, "held: the legs throw it back into the air (manifesto §2.6)");
            Assert.That(held.SeparationHeight, Is.GreaterThan(0.05), "and visibly so");
            Assert.That(double.IsNaN(held.Settled), Is.True, "held, it is not at rest 4 s later");
            Assert.That(cut.Settled, Is.LessThanOrEqualTo(2), "cut: it stays down within 2 s");
            Assert.That(cut.SeparationHeight, Is.LessThan(held.SeparationHeight / 10), "cut: at most a hop");
            foreach (ContactScenarios.Landing r in new[] { held, cut })
                Assert.That(r.Tunnels + r.Crashes + r.Lost, Is.EqualTo(0));
        }

        [Test]
        public void LiftoffFromTheStand()
        {
            MaterialRow[] m = Materials(out ulong h);
            // w17-four-legs 1.3: model 105's drone on its skids (the fixture), the file this was written on, until the four legs' landings are re-derived (the sockets' play rocks the body; the legs-off build takes the sockets).
            ContactScenarios.Liftoff r = ContactScenarios.FromStand(SkidsDrone.Spec(), m, h);
            TestContext.Out.WriteLine($"{r.Made} made, {r.Broken} broken, off at throttle {r.Throttle:F3} (duty {r.Duty:F3}) {r.Time:F3} s into the ramp");
            Assert.That(r.MadeSteel, Is.EqualTo(8), "each arm's two edges on its post, in steel");
            Assert.That(r.RestDepth, Is.EqualTo(4.626 * 9.80665 / (8 * 18000)).Within(2e-6), "resting m·g/(8·k_up) deep: the arms' out-of-plane give");
            Assert.That(r.BrokenSteel, Is.EqualTo(r.Broken));
            Assert.That(r.Broken, Is.GreaterThanOrEqualTo(8), "it leaves all four posts");
            Assert.That(r.Duty, Is.InRange(0.45, 0.65), "near hover's duty (1.4: 47–49 % at L4)");
            Assert.That(r.ClimbAfter, Is.GreaterThan(0.05));
            Assert.That(r.Slide, Is.LessThan(0.005), "it does not slide off a post on the way");
            Assert.That(r.Tunnels + r.Crashes + r.Lost, Is.EqualTo(0));
        }

        [Test]
        public void IntoAPole()
        {
            MaterialRow[] m = Materials(out ulong h);
            ContactScenarios.PoleStrike r = ContactScenarios.IntoPole(RepositoryDrone.Spec(), m, h);
            TestContext.Out.WriteLine($"crash ({r.Cause}) by {r.Part} on {r.Object} ({r.Material}) at {r.Speed:F2} m/s flying {r.FlightSpeed:F2} m/s; "
                + $"first touch by {r.FirstPart} flying {r.FirstFlightSpeed:F2} m/s; peak {r.PeakAccel:F0} m/s², impulse {r.Impulse:F2} N·s; {r.Tunnels} tunnels; "
                + string.Join(" | ", r.Order));
            // Since model 46 (p7g-legs on the line) the front legs' tubes part on the pole a step or two after the prop's strike
            // (74 N·m at their clamps' edges, past 3.1–3.3), their pieces leave, and the payload makes the crash a few
            // milliseconds later, the drone pitched by the strike (|v| 11.2 m/s): the flight's speed is judged at the first touch.
            // The props' carve of the pole pushes it as it may (p7f-damage 1.3's tip slide: the leading face's push, 11.0 m/s at the
            // crash on model 45, 10.8 on model 43, without the legs).
            Assert.That(r.FirstFlightSpeed, Is.EqualTo(10).Within(1), "at 10 m/s");
            Assert.That(r.Object, Is.EqualTo("L01_straight"));
            Assert.That(r.Material, Is.EqualTo("timber"));
            Assert.That(r.Part, Is.Not.Null.And.Not.Empty, "named by the part that hit");
            Assert.That(r.PeakAccel, Is.GreaterThan(490.3), "past the 50 g threshold");
            Assert.That(r.Impulse, Is.GreaterThan(4.8 * 5), "most of its momentum");
            Assert.That(r.Tunnels, Is.EqualTo(0), "no tunnel");
            Assert.That(r.Lost, Is.EqualTo(0));
        }

        // The contacts' force and moment (body) on the legs-off drone level over the floor, its canister's aft cap (coil_aft) `cap` m into
        // it, its body moving down at `sink` m/s.
        static (double Up, double Pitch) OnTheCanister(double cap, double sink)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            MaterialRow[] m = Materials(out ulong h);
            Loadout off = spec.Nominal;
            off.Legs = false;
            ContactSpec contacts = spec.BuildContacts(off, m, h);
            MassModel mass = spec.BuildMass(off);
            ContactShape aft = Array.Find(contacts.Shapes, x => x.Name == "coil_aft");
            var model = new ContactModel(contacts, FlightWorld.Floor(), mass.Properties.Mass, random: new FlightRandom(1));
            var s = new FlightState { Attitude = Quat.Identity, Position = new Double3(0, aft.Radius - aft.A.Y - cap, 0), Velocity = new Double3(0, -sink, 0) };
            var events = new StepEvents();
            model.Sense(s, ref s, events);
            Double3 f = default, moment = default;
            var trace = new StepTrace();
            model.Forces(ref s, mass.Properties, ref f, ref moment, ref trace, events);
            return (f.Y, moment.X);
        }

        [TestCase(0.0)]
        [TestCase(0.2)]
        public void ASphereTouchingByAHairTakesNoCapsulesForceOff(double sink)
        {
            // w25 (w24-flight-fixes 1.1's flag): a capsule's touch a sphere of its part bears beside it is that sphere's up to the
            // sphere's own depth, and the capsule's own past it (ContactModel.SameSupport). The legs-off drone level over the floor,
            // lowered through its canister's aft cap's first touch in 10 µm steps: its cone (0.53 mm below the cap) and nozzle (0.70
            // mm) already bear, each 100 kN/m, so the force rises 2 N a step on either side of the touch and across it, and its
            // damping (sinking at 0.2 m/s) runs on: the cone's damper reads its overlap's rate past the cap's, which the cap's own
            // takes up. Model 111 took the cone's whole overlap off the step the cap touched: 123.5 N → 72.2 N, the pitch moment
            // 22.6 → 16.2 N·m (the known-wrong, the same sweep on 111's carry).
            double worst = 0, worstMoment = 0, lastUp = double.NaN, lastPitch = double.NaN;
            var line = new System.Text.StringBuilder();
            for (int i = -5; i <= 5; i++)
            {
                (double up, double pitch) = OnTheCanister(i * 1e-5, sink);
                if (i > -5)
                {
                    worst = Math.Max(worst, Math.Abs(up - lastUp - 2));
                    worstMoment = Math.Max(worstMoment, Math.Abs(pitch - lastPitch));
                }
                line.Append($" {i * 1e-2:+0.00;-0.00;0.00} mm {up:F3} N {pitch:F4} N.m;");
                lastUp = up;
                lastPitch = pitch;
            }
            TestContext.Progress.WriteLine($"sinking {sink} m/s, the aft cap's depth:" + line);
            TestContext.Progress.WriteLine($"a step's force off the springs' 2 N by up to {worst:G3} N; the pitch moment moves up to {worstMoment:G3} N.m a step");
            Assert.That(worst, Is.LessThan(1e-6), "the force runs on at the springs' rate through the cap's first touch");
            if (sink == 0) Assert.That(worstMoment, Is.LessThan(0.5), "at rest the moment runs on too: the springs' 2 N a step at their levers");
        }

        // One model through the cap's first touch: the legs-off drone level over the floor, its canister's aft cap (coil_aft) 0.3 mm
        // clear of it at first, sinking 10 µm a step and creeping 1 µm a step across (x). Each step's contact force across (N, world
        // x) at its pose, and the shapes whose pairs were made and broken after the first Sense.
        static double[] SinkingAcross(bool byDepth, List<string> made, List<string> broken)
        {
            const double sink = 1e-5, creep = 1e-6;
            DroneSpec spec = RepositoryDrone.Spec();
            MaterialRow[] m = Materials(out ulong h);
            Loadout off = spec.Nominal;
            off.Legs = false;
            ContactSpec contacts = spec.BuildContacts(off, m, h);
            contacts.SupportByDepth = byDepth;
            MassModel mass = spec.BuildMass(off);
            ContactShape aft = Array.Find(contacts.Shapes, x => x.Name == "coil_aft");
            var model = new ContactModel(contacts, FlightWorld.Floor(), mass.Properties.Mass, random: new FlightRandom(1));
            var s = new FlightState
            {
                Attitude = Quat.Identity, Position = new Double3(0, aft.Radius - aft.A.Y + 3e-4, 0),
                Velocity = new Double3(creep / FlightCore.Dt, -sink / FlightCore.Dt, 0),
            };
            var events = new StepEvents();
            model.Sense(s, ref s, events);
            var across = new double[60];
            for (int k = 0; k < across.Length; k++)
            {
                Double3 f = default, moment = default;
                var trace = new StepTrace();
                events.Clear();
                model.Forces(ref s, mass.Properties, ref f, ref moment, ref trace, events);
                across[k] = f.X;
                FlightState was = s;
                s.Step++;
                s.Position = s.Position + new Double3(creep, -sink, 0);
                model.Sense(was, ref s, events);
                for (int i = 0; i < events.Count; i++)
                {
                    if (events[i].Kind == EventKind.ContactMade) made.Add(contacts.Shapes[events[i].Index].Name);
                    if (events[i].Kind == EventKind.ContactBroken) broken.Add(contacts.Shapes[events[i].Index].Name);
                }
            }
            return across;
        }

        [Test]
        public void ASphereStartingToBearLeavesTheCapsulesAnchor()
        {
            // w26-contact-step 1.14: the carry resets no friction anchor. The cone and the nozzle bear from the start, each stick
            // anchor stretching 1 µm a step on its 50 kN/m (half its pair's 100 kN/m): 0.05 N a step each, over their dampers'
            // 0.19 N. After 30 steps the aft cap touches and carries the cone's touch up to its own depth: the cone's pair lives on
            // with its anchor, so the force across runs on at the anchors' rate (the cap's own anchor and its damper's 0.09 N
            // joining), 3.1 N by then and 7.6 N at the end, and nothing breaks. The known-wrong is the whole carry (SupportByDepth
            // off: model 100's, and model 111's here, where the cap bears by its own depth): the cone's pair breaks as the cap
            // touches, and its anchor's hold, about 1.5 N by then, goes in that step.
            var made = new List<string>();
            var broken = new List<string>();
            double[] across = SinkingAcross(true, made, broken);
            double worst = 0;
            for (int k = 1; k < across.Length; k++) worst = Math.Max(worst, Math.Abs(across[k] - across[k - 1]));
            TestContext.Progress.WriteLine($"by depth: across {across[0]:F3} N at first, {across[29]:F3} N after 30 steps, {across[across.Length - 1]:F3} N at the end; "
                + $"a step moves it by up to {worst:G3} N; made {string.Join(", ", made)}; broken {string.Join(", ", broken)}");
            Assert.That(broken, Is.Empty, "no pair breaks as the cap starts to bear");
            Assert.That(made, Is.EqualTo(new[] { "coil_aft" }), "the cap's own pair is the only one made");
            Assert.That(worst, Is.LessThan(0.3), "the force across runs on: the anchors' 0.05 N a step each and the cap's damper once");
            Assert.That(across[across.Length - 1], Is.LessThan(-7), "three anchors hold at the end");

            var wrongMade = new List<string>();
            var wrongBroken = new List<string>();
            double[] wrong = SinkingAcross(false, wrongMade, wrongBroken);
            double wrongWorst = 0;
            for (int k = 1; k < wrong.Length; k++) wrongWorst = Math.Max(wrongWorst, Math.Abs(wrong[k] - wrong[k - 1]));
            TestContext.Progress.WriteLine($"model 100's whole carry: a step moves it by up to {wrongWorst:G3} N; broken {string.Join(", ", wrongBroken)}");
            Assert.That(wrongBroken, Does.Contain("coil_cone"), "the known-wrong breaks the cone's pair");
            Assert.That(wrongWorst, Is.GreaterThan(1), "and its anchor's hold goes in a step");
        }

        // A stack of `plates` timber plates 1 mm apart, the lowest 10 mm over the bottle of a drone hovering at `under` (x, m), 1 m
        // up: every plate lies within the 0.1 m margin of the bottle's three shapes.
        static ShapeGeometry[] Plates(ContactSpec contacts, FlightWorld world, int plates, double under)
        {
            ContactShape bottle = Array.Find(contacts.Shapes, x => x.Name == "payload");
            var stack = new ShapeGeometry[plates];
            for (int i = 0; i < plates; i++)
                stack[i] = new ShapeGeometry
                {
                    Kind = ShapeKind.Box, Center = new Double3(under, 1 + bottle.A.Y + bottle.Radius + 0.01 + 0.001 * i, 0), AxisX = new Double3(1, 0, 0),
                    AxisY = new Double3(0, 1, 0), AxisZ = new Double3(0, 0, 1), HalfExtents = new Double3(0.05, 0.0004, 0.05), Material = world.Query.MaterialId("timber"),
                };
            return stack;
        }

        [TestCase(60)]
        [TestCase(70)]
        public void AShapeAmongMoreBoxesThanItsTableHeldLosesNone(int plates)
        {
            // w26-contact-step 1.14: a shape's table holds two sweeps' contacts (ContactModel.PairsPerShape = 2 x Buffer), so it
            // drops none the query gave. Under one stack each of the bottle's three shapes finds every plate; a hop in one step to
            // under a second stack finds that one's while the first one's pairs are still in the table. 60 plates: 120 pairs at
            // once, none lost (model 112's table of 24 under its query's 32 dropped 36 of each sweep's 60). 70 plates, more than a
            // sweep's buffer gives: each sweep leaves 6 out, and every one of them is logged (ContactsLost), never silent.
            DroneSpec spec = RepositoryDrone.Spec();
            MaterialRow[] m = Materials(out ulong h);
            ContactSpec contacts = spec.BuildContacts(spec.Nominal, m, h);
            FlightWorld world = FlightWorld.Floor();
            world.Query.AddObject("plates_a", Plates(contacts, world, plates, 0));
            world.Query.AddObject("plates_b", Plates(contacts, world, plates, 0.5));
            var model = new ContactModel(contacts, world, spec.BuildMass(spec.Nominal).Properties.Mass, random: new FlightRandom(1));
            var events = new StepEvents(StepEvents.ForContacts(contacts.Shapes.Length));
            var s = new FlightState { Attitude = Quat.Identity, Position = new Double3(0, 1, 0) };
            model.Sense(s, ref s, events);
            int lostEvents = 0;
            double lostEach = 0;
            for (int hop = 0; hop < 2; hop++)
            {
                for (int i = 0; i < events.Count; i++)
                {
                    if (events[i].Kind != EventKind.ContactsLost) continue;
                    lostEvents++;
                    lostEach = Math.Max(lostEach, events[i].A);
                }
                if (hop == 1) break;
                FlightState was = s;
                s.Step++;
                s.Position = new Double3(0.5, 1, 0);
                events.Clear();
                model.Sense(was, ref s, events);
            }
            TestContext.Progress.WriteLine($"{plates} plates: the most contacts a sweep found {model.MostContacts}, {model.LostContacts} dropped in {lostEvents} events, "
                + $"at most {lostEach} an event");
            Assert.That(model.MostContacts, Is.EqualTo(plates), "a sweep finds every plate of the stack over it");
            int over = Math.Max(0, plates - ContactModel.Buffer);
            Assert.That(model.LostContacts, Is.EqualTo(over * 6), "what a sweep's buffer leaves out, of the bottle's three shapes' two sweeps: no more");
            Assert.That(lostEvents, Is.EqualTo(over > 0 ? 6 : 0), "each of them logged");
            Assert.That(lostEach, Is.EqualTo(over));
        }

        [Test]
        public void OnTheGroundNoSweepNearsItsBuffer()
        {
            // w26-contact-step 1.14: the pilot's drone on the ground, the contact golden's flight (from the floor, a held bounce, a cut
            // and the rest) and the range golden's (the same on S04's straw mat, its tiles all the ground there is): no contact
            // dropped, and no sweep fills half the query's buffer.
            DroneSpec spec = RepositoryDrone.Spec();
            GoldenFlights.FlyContact(spec, out FlightCore floor);
            GoldenFlights.FlyRange(spec, out FlightCore straw);
            foreach ((string name, FlightCore core) in new[] { ("the floor", floor), ("the straw mat", straw) })
            {
                TestContext.Out.WriteLine($"on {name}: the most contacts a sweep found {core.Contacts.MostContacts} of {ContactModel.Buffer}, "
                    + $"{core.Contacts.LostContacts} dropped");
                Assert.That(core.Contacts.LostContacts, Is.EqualTo(0), "on " + name + ": no contact dropped");
                Assert.That(core.Contacts.MostContacts, Is.InRange(1, ContactModel.Buffer / 2), "on " + name + ": a sweep fills at most half the buffer");
            }
        }

        // w26-contact-step 1.17: in the range golden's landing on S04's straw (the tips 67–78 mm into the 125 mm mat) no leg's tube
        // takes a pair on a tile's far face, normal down: a part inside a layer's piece presses the face it came in by, and its tip
        // bears what the tube meets there (ContactSpec.LayerFace). The landing comes to rest under the landings' 1 cm/s at 12 s
        // (TheRangeGoldenFlightIsPinned's check). Known-wrong: model 115's nearest face, 38 tube pairs on bottom faces from step
        // 9,166 (26.6 N on average, 41.0 N at most, held 1–5 ms) and 16.3 mm/s at 12 s.
        [Test]
        public void InTheRangeLandingNoTubePressesAFarFace()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            (int down, int made, double speed) = RangeTubes(spec, true);
            (int wrongDown, int wrongMade, double wrongSpeed) = RangeTubes(spec, false);
            TestContext.Out.WriteLine($"the range landing: {made} tube pairs made on the mat, {down} on a far face, {speed * 1e3:F2} mm/s at "
                + $"12 s; model 115's nearest face {wrongMade} made, {wrongDown} on a far face, {wrongSpeed * 1e3:F2} mm/s");
            Assert.That(down, Is.EqualTo(0), "no tube pair on a far face");
            Assert.That(speed, Is.LessThan(1e-2), "at rest under the landings' 1 cm/s");
            Assert.That(wrongDown, Is.GreaterThan(0), "known-wrong: model 115's nearest face pushes a tube down");
            Assert.That(wrongSpeed, Is.GreaterThan(1e-2), "known-wrong: and the landing is not at rest");
        }

        // The range golden's flight: the leg tubes' pairs made on the world's boxes (a tube: a body shape on a tip's part), those on
        // a face whose outward normal points down (by the made point's face), and the speed at the end.
        static (int Down, int Made, double Speed) RangeTubes(DroneSpec spec, bool layerFace)
        {
            int down = 0, made = 0;
            bool[] tube = null;
            GoldenFlights.FlyRange(spec, out FlightCore core, edit: s => s.Contacts.LayerFace = layerFace, observe: c =>
            {
                ContactModel m = c.Contacts;
                if (tube == null)
                {
                    tube = new bool[m.ShapeCount];
                    for (int i = 0; i < tube.Length; i++)
                        for (int t = 0; t < tube.Length; t++)
                            tube[i] |= m.Shape(i).Role == ContactRole.Body && m.Shape(t).Role == ContactRole.Support && m.Shape(t).Part == m.Shape(i).Part;
                }
                for (int k = 0; k < c.Events.Count; k++)
                {
                    FlightEvent e = c.Events[k];
                    if (e.Kind != EventKind.ContactMade || e.Index >= tube.Length || !tube[e.Index] || e.Object == WorldIds.Ground
                        || !c.World.Query.Geometry(e.Object, e.Shape, out ShapeGeometry g) || g.Kind != ShapeKind.Box) continue;
                    made++;
                    if (BoxFace(g, e.Point).Y < -0.5) down++;
                }
            });
            ref readonly FlightState s = ref core.State;
            return (down, made, DetMath.Sqrt(Double3.Dot(s.Velocity, s.Velocity)));
        }

        // The outward normal of box g's face that x lies on (the nearest).
        static Double3 BoxFace(in ShapeGeometry g, Double3 x)
        {
            Double3 d = x - g.Center;
            double px = Double3.Dot(d, g.AxisX), py = Double3.Dot(d, g.AxisY), pz = Double3.Dot(d, g.AxisZ);
            double ex = Math.Abs(Math.Abs(px) - g.HalfExtents.X), ey = Math.Abs(Math.Abs(py) - g.HalfExtents.Y), ez = Math.Abs(Math.Abs(pz) - g.HalfExtents.Z);
            if (ey <= ex && ey <= ez) return py < 0 ? -g.AxisY : g.AxisY;
            if (ex <= ez) return px < 0 ? -g.AxisX : g.AxisX;
            return pz < 0 ? -g.AxisZ : g.AxisZ;
        }

        [Test]
        public void ATunnelIsLoggedAsABug()
        {
            MaterialRow[] m = Materials(out ulong h);
            // w17-four-legs 1.3: model 105's drone on its skids (the fixture), the file this was written on, until the four legs' tubes are refined (photo W).
            Assert.That(ContactScenarios.Overdriven(SkidsDrone.Spec(), m, h, 2, out string slow), Is.EqualTo(0), slow);
            Assert.That(ContactScenarios.Overdriven(SkidsDrone.Spec(), m, h, 40, out string fast), Is.GreaterThanOrEqualTo(1), fast);
        }

        // ---- the log -------------------------------------------------------------------------------------------------------

        // The stand's liftoff, logged through the recorder: its header holds the contacts and the stand, and a replay that
        // opens a bare floor places the stand again from it and matches bit for bit.
        static byte[] StandFlight(out LogHeader header, int steps = 4000)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            MaterialRow[] m = Materials(out ulong h);
            Loadout off = spec.Nominal;
            off.Legs = false;
            ContactSpec contacts = spec.BuildContacts(off, m, h);
            FlightSetup setup = ContactScenarios.Setup(spec, m, h, false, LaunchStand.RestingOrigin(spec, contacts, default));
            setup.RuntimeObjects = new[] { LaunchStand.Build(spec, default, 0, setup.World.Query.MaterialId("steel")) };
            var core = new FlightCore(setup);
            header = LogHeader.For(setup, core);
            header.WorldId = "floor";
            header.SetDrone(spec, off);
            var stream = new MemoryStream();
            var recorder = new FlightRecorder(stream, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            for (int k = 0; k < steps; k++)
            {
                var stick = new StickSample { HostUs = k * FlightCore.StepUs, Arm = k >= 8, Throttle = k < 500 ? 0 : DetMath.Min(0.7, 0.7 * (k - 500) / 2500.0) };
                core.Advance(stick);
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
            }
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            return stream.ToArray();
        }

        static FlightWorld OpenWorld(string id) => id == "floor" ? FlightWorld.Floor() : null;

        [Test]
        public void TheStandAndTheContactsReplayFromTheLog()
        {
            byte[] log = StandFlight(out LogHeader written);
            var reader = new FlightLogReader(new MemoryStream(log));
            LogHeader h = reader.Header;
            Assert.That(h.Contacts, Is.Not.Null);
            Assert.That(h.Contacts.Shapes.Length, Is.EqualTo(written.Contacts.Shapes.Length));
            Assert.That(h.Contacts.MaterialsHash, Is.EqualTo(written.Contacts.MaterialsHash));
            Assert.That(h.Contacts.Shapes[5].Name, Is.EqualTo(written.Contacts.Shapes[5].Name));
            Assert.That(h.RuntimeObjects.Length, Is.EqualTo(1));
            Assert.That(h.RuntimeObjects[0].Name, Is.EqualTo(LaunchStand.Name));
            Assert.That(h.RuntimeIds[0], Is.EqualTo(0));
            Assert.That(h.RuntimeObjects[0].Shapes[2].Center.X, Is.EqualTo(written.RuntimeObjects[0].Shapes[2].Center.X));

            ReplayResult r = FlightReplay.Run(new MemoryStream(log), OpenWorld, RepositoryDrone.Spec().ContentHash, materialsHash: MaterialsHash());
            TestContext.Out.WriteLine(r.Message);
            Assert.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), r.Message);
            Assert.That(r.Events, Is.GreaterThanOrEqualTo(16), "the posts' contacts made and broken, replayed bit for bit");

            var summary = new StringWriter();
            FlightSummary.Read(new MemoryStream(log)).Print(summary);
            StringAssert.Contains("runtime object 0 'launch_stand'", summary.ToString());
            StringAssert.Contains("leaves 'launch_stand' shape", summary.ToString());
        }

        // asset-pipeline (p7f-damage 1.1a) "The materials hash covers the new fields": the stand's liftoff logs every row's
        // hardness, crush strength and density under physics_materials.json's hash; one row's hardness_pa changed (concrete's,
        // 4.5e8 to 4.6e8) changes the hash, and a replay of the log holding the changed table is refused, as is one holding
        // none; holding the flight's own, it matches.
        [Test]
        public void TheMaterialsHashCoversTheNewFields()
        {
            byte[] log = StandFlight(out LogHeader written, 1000);
            LogHeader h = new FlightLogReader(new MemoryStream(log)).Header;
            Assert.That(h.Contacts.MaterialsHash, Is.EqualTo(MaterialsHash()));
            for (int i = 0; i < written.Contacts.Materials.Length; i++)
            {
                MaterialRow a = written.Contacts.Materials[i], b = h.Contacts.Materials[i];
                Assert.That((b.Name, b.Hardness, b.CrushStrength, b.Density), Is.EqualTo((a.Name, a.Hardness, a.CrushStrength, a.Density)), a.Name);
            }

            string text = File.ReadAllText(ContactScenarios.RepositoryFile(PhysicsMaterials.RelativePath));
            const string from = "\"hardness_pa\": {\"value\": 4.5e8", to = "\"hardness_pa\": {\"value\": 4.6e8";
            int at = text.IndexOf(from, text.IndexOf("\"concrete\": {", StringComparison.Ordinal), StringComparison.Ordinal);
            MaterialRow[] changed = PhysicsMaterials.Parse(text.Substring(0, at) + to + text.Substring(at + from.Length), out ulong changedHash);
            Assert.That(Array.Find(changed, r => r.Name == "concrete").Hardness, Is.EqualTo(4.6e8));
            Assert.That(changedHash, Is.Not.EqualTo(MaterialsHash()), "the hash covers hardness_pa");

            ulong drone = RepositoryDrone.Spec().ContentHash;
            ReplayResult refused = FlightReplay.Run(new MemoryStream(log), OpenWorld, drone, materialsHash: changedHash);
            TestContext.Out.WriteLine(refused.Message);
            Assert.That(refused.Outcome, Is.EqualTo(ReplayOutcome.Refused));
            StringAssert.Contains("physics_materials.json differs", refused.Message);
            Assert.That(FlightReplay.Run(new MemoryStream(log), OpenWorld, drone).Outcome, Is.EqualTo(ReplayOutcome.Refused), "holding no table");
            ReplayResult same = FlightReplay.Run(new MemoryStream(log), OpenWorld, drone, materialsHash: MaterialsHash());
            Assert.That(same.Outcome, Is.EqualTo(ReplayOutcome.Match), same.Message);
        }

        // QA review-base finding 4: a cut between a step's record and its events is a cut, not a divergence.
        [Test]
        public void ACutBetweenAStepAndItsEventsStillMatches()
        {
            byte[] log = StandFlight(out _);
            // The first step with events after the start: its record block, then its first event block; cut between them.
            var reader = new FlightLogReader(new MemoryStream(log));
            long recordEnd = -1, at = reader.Header.Length;
            int seenStepWithEvents = 0;
            long lastStepEnd = -1;
            while (reader.Next())
            {
                long next = at + LogFormat.BlockHeaderSize + reader.Payload.Length;
                if (reader.Kind == LogFormat.StepBlock) lastStepEnd = next;
                else if (reader.Kind == LogFormat.EventBlock && lastStepEnd > 0 && LogFormat.StepOf(reader.Payload) > 600 && seenStepWithEvents++ == 0)
                    recordEnd = lastStepEnd;
                at = next;
            }
            Assert.That(recordEnd, Is.GreaterThan(0), "the flight makes events after its start");
            var cut = new byte[recordEnd];
            Array.Copy(log, cut, recordEnd);
            ReplayResult r = FlightReplay.Run(new MemoryStream(cut), OpenWorld, RepositoryDrone.Spec().ContentHash, materialsHash: MaterialsHash());
            TestContext.Out.WriteLine(r.Message + " / " + string.Join(" / ", r.Notes));
            Assert.That(r.Outcome, Is.EqualTo(ReplayOutcome.MatchCut), r.Message);
        }

        [Test]
        public void TheHeaderCoversTheContactTypes()
        {
            Assert.That(Fields(typeof(ContactSpec)), Is.EquivalentTo(LogHeader.ContactFieldsLogged));
            Assert.That(Fields(typeof(ContactShape)), Is.EquivalentTo(LogHeader.ContactShapeFieldsLogged));
            Assert.That(Fields(typeof(MaterialRow)), Is.EquivalentTo(LogHeader.MaterialRowFieldsLogged));
            Assert.That(Fields(typeof(RuntimeObject)), Is.EquivalentTo(LogHeader.RuntimeObjectFieldsLogged));
            Assert.That(Fields(typeof(ShapeGeometry)), Is.EquivalentTo(LogHeader.ShapeGeometryFieldsLogged));
        }

        static string[] Fields(Type t)
        {
            var names = new List<string>();
            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)) names.Add(f.Name);
            return names.ToArray();
        }
    }
}
