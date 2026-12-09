using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w4b-farmland-ruins' scenarios: the farmland village's ruin N01/Ruin_RoofCollapsed (the friend's Country House
    // FREE ruin, its physics read from the vendor mesh by tools/blender/vendor_build.py) alone on a flat map, at the
    // origin, yaw 0. The repository's drone on its legs, seeded as every contact scenario is (ContactScenarios.Setup's
    // seed), flown by SimPilot in still air through ContactScenarios.Into.
    // - Into its wall: 8 m/s north at 1.5 m into the back wall's outer face (z -4.55, the siding) at x -3.0, between
    //   back windows 2 and 3 and away from the collapsed corner: the crash names the ruin, the part (its collision
    //   shape's "part") and the material, and the contact holds the drone at the wall's surface.
    // - Through its door: from the back-left room (Room09) north at 3 m/s through partition_door1 (x -6.09..-4.79,
    //   floor to 2.79 m, 1.30 m wide: wider than the drone's 0.574 m span) along its centre line at 1.6 m: nothing
    //   touches the doorway or anything before it.
    // Each checks its premise with the map's own raycasts, so a regenerated ruin fails there, not downstream.
    // w26-contact-step 1.14 reads the doorway flight's contact tables: the skids' drone ends it lodged in the next room's window
    // frame (z 3.0 to 3.3) for 12 s with the sticks held, the densest set of boxes any flight of the suite lies in.
    public sealed class RuinContactTests
    {
        // w17-four-legs 1.3: model 105's drone on its skids (the fixture), the file this was written on, until the four legs' tubes are refined (photo W).
        const string Variant = "Ruin_RoofCollapsed";
        const string MetaPath = "unity/Assets/_Project/Art/Models/ruins/N01/" + Variant + ".assetmeta.json";

        static MapWorld _world;
        static string[] _parts;

        static MapWorld World => _world ?? (_world = new MapWorld(Placements,
            model => System.IO.File.ReadAllText(ContactScenarios.RepositoryFile(MapWorld.ModelsRoot + "/" + model)),
            MapWorld.MaterialNames(System.IO.File.ReadAllText(ContactScenarios.RepositoryFile(MapWorld.MaterialsFile)))));

        const string Placements = "{\"format\": \"fpv450-placements\", \"format_version\": 1, \"map\": \"ruin-test\", "
            + "\"frame\": \"unity-lh-yup\", \"extent_m\": [-64.0, -64.0, 64.0, 64.0], "
            + "\"ground\": {\"plane\": {\"y_m\": 0.0, \"surface\": \"meadow_sod\"}, \"patches\": [], \"holes\": []}, "
            + "\"instances\": [{\"id\": 0, \"group\": \"village\", \"asset\": \"N01\", \"variant\": \"" + Variant + "\", "
            + "\"class\": \"ruins\", \"position_m\": [0.0, 0.0, 0.0], \"yaw_deg\": 0.0}], \"start_points\": []}";

        /// <summary>Each collision shape's "part", in the metadata's order (the shape index a contact names). The writer
        /// (lib.meta.dumps) puts one "part" in every shape and none before "gaps", so a scan of that span reads them.</summary>
        static string[] Parts
        {
            get
            {
                if (_parts != null) return _parts;
                string text = System.IO.File.ReadAllText(ContactScenarios.RepositoryFile(MetaPath));
                int from = text.IndexOf("\"collision\": [", System.StringComparison.Ordinal);
                int to = text.IndexOf("\"gaps\": [", from, System.StringComparison.Ordinal);
                var parts = new List<string>();
                foreach (Match m in Regex.Matches(text.Substring(from, to - from), "\"part\": \"([a-z_]+)\""))
                    parts.Add(m.Groups[1].Value);
                return _parts = parts.ToArray();
            }
        }

        static RayHit Cast(Double3 origin, Double3 direction)
        {
            var hits = new RayHit[1];
            World.Raycast(new[] { new Ray(origin, direction) }, 100, hits);
            return hits[0];
        }

        static ContactScenarios.PoleStrike Fly(Double3 foot, double height, double speed, List<FlightEvent> events, DroneSpec spec = null,
            System.Action<FlightCore> observe = null, System.Action<FlightCore, StickSample> advance = null, System.Action<FlightSetup> edit = null)
        {
            MaterialRow[] m = ContactScenarios.RepositoryMaterials(out ulong hash);
            var site = new ContactScenarios.Site(new FlightWorld(World), foot, 0);
            ContactScenarios.PoleStrike r = ContactScenarios.Into(spec ?? SkidsDrone.Spec(), m, hash, site, height, speed, _ => 0, null, 3000, 0, events,
                edit, observe, advance);
            TestContext.Out.WriteLine($"first {r.FirstPart} on {r.FirstObject} ({r.FirstMaterial}) at {r.FirstFlightSpeed:F2} m/s; "
                + $"crash ({r.Cause}) by {r.Part} on {r.Object} ({r.Material}) at {r.FlightSpeed:F2} m/s, {r.Height:F2} m up; "
                + $"peak {r.PeakAccel:F0} m/s², impulse {r.Impulse:F2} N·s; {r.Tunnels} tunnels, {r.Lost} lost");
            return r;
        }

        // The doorway's centre line, the room behind it and the doorway's plane (ThroughItsDoorNothingTouchesTheDoorway's premise).
        const double DoorX = -5.44, DoorFrom = -3.2, DoorZ = -0.94;

        /// <summary>One flight through the doorway, with its contact tables' readings (w26-contact-step 1.14).</summary>
        sealed class Doorway
        {
            public ContactScenarios.PoleStrike Flight;
            public readonly List<FlightEvent> Events = new List<FlightEvent>();

            /// <summary>The most contacts one sweep found (ContactModel.MostContacts), the contacts dropped (LostContacts), and
            /// the shape that held the most pairs at once, with how many.</summary>
            public int MostContacts, LostContacts, MostPairs;
            public string MostPairsShape;

            /// <summary>Each ContactMade's pair, "the drone's shape on the ruin's part and shape", with how often it was made; and
            /// how many were made past a carry (a capsule's own overlap past its part's sphere, ContactModel.SameSupport).</summary>
            public readonly Dictionary<string, int> Made = new Dictionary<string, int>();
            public int Makes, CarriedMakes;

            /// <summary>The steps flown after the first touch of the ruin, and the bytes they allocated (AllocProbe, around each
            /// step's core.Advance alone).</summary>
            public int TouchedSteps;
            public long Allocated;
        }

        static readonly Dictionary<DroneSpec, Doorway> Flown = new Dictionary<DroneSpec, Doorway>();

        // The pair tables, for a made pair's carry and each shape's pairs: the model's own fields (as SweepScenarios reads them).
        static readonly FieldInfo Pairs = typeof(ContactModel).GetField("_pairs", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo Counts = typeof(ContactModel).GetField("_count", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>The drone from Room09's floor north at 3 m/s through partition_door1 along its centre line at 1.6 m, flown once
        /// a drone (the skids' fixture ends lodged in the next room's window frame; the pilot's meets the same frame and crashes).
        /// On model 112's gyro (FlightSetup.Gyro null, as the kept audits fly), the reading 1.14 found and proved its table on: on the
        /// board's gyro (model 113) the skids' fixture meets the frame elsewhere and no shape holds more than 17 pairs, so the
        /// window frame's 26 boxes, the most any flight of the suite finds, would go untested.</summary>
        static Doorway Through(DroneSpec spec)
        {
            if (Flown.TryGetValue(spec, out Doorway d)) return d;
            d = new Doorway();
            RayHit floor = Cast(new Double3(DoorX, 2.0, DoorFrom), new Double3(0, -1, 0));
            bool touched = false;
            d.Flight = Fly(new Double3(DoorX, floor.Point.Y, DoorFrom), 1.6 - floor.Point.Y, 3, d.Events, spec, core =>
            {
                ContactModel model = core.Contacts;
                var count = (int[])Counts.GetValue(model);
                for (int i = 0; i < model.ShapeCount; i++)
                {
                    if (count[i] <= d.MostPairs) continue;
                    d.MostPairs = count[i];
                    d.MostPairsShape = model.Shape(i).Name;
                }
                d.MostContacts = model.MostContacts;
                d.LostContacts = model.LostContacts;
                System.Array pairs = null;
                for (int i = 0; i < core.Events.Count; i++)
                {
                    FlightEvent e = core.Events[i];
                    if ((e.Kind == EventKind.ContactMade || e.Kind == EventKind.PropStrike) && e.Object == 0) touched = true;
                    if (e.Kind != EventKind.ContactMade) continue;
                    d.Makes++;
                    string name = model.Shape(e.Index).Name + " on " + (e.Object == WorldIds.Ground ? "the ground" : Parts[e.Shape] + " " + e.Shape);
                    d.Made[name] = d.Made.TryGetValue(name, out int n) ? n + 1 : 1;
                    pairs ??= (System.Array)Pairs.GetValue(model);
                    for (int k = 0; k < count[e.Index]; k++)
                    {
                        object p = pairs.GetValue(e.Index * ContactModel.PairsPerShape + k);
                        System.Type t = p.GetType();
                        if ((int)t.GetField("Object").GetValue(p) != e.Object || (int)t.GetField("Shape").GetValue(p) != e.Shape) continue;
                        if ((double)t.GetField("Carry").GetValue(p) > 0) d.CarriedMakes++;
                        break;
                    }
                }
            }, (core, stick) =>
            {
                long before = AllocProbe.Before();
                core.Advance(stick);
                if (!touched) return;
                d.Allocated += AllocProbe.After(before);
                d.TouchedSteps++;
            }, s => s.Gyro = null);
            return Flown[spec] = d;
        }

        [Test]
        public void TheMetadataNamesEveryShapesPart()
        {
            string text = System.IO.File.ReadAllText(ContactScenarios.RepositoryFile(MetaPath));
            int from = text.IndexOf("\"collision\": [", System.StringComparison.Ordinal);
            int shapes = Regex.Matches(text.Substring(from, text.IndexOf("\"gaps\": [", from, System.StringComparison.Ordinal) - from), "\"shape\": ").Count;
            Assert.That(Parts.Length, Is.EqualTo(shapes), "one part per collision shape");
            Assert.That(Parts, Does.Contain("wall_back").And.Contain("roof").And.Contain("floor"));
            Assert.That(World.PlacedObjects, Is.EqualTo(1));
        }

        [Test]
        public void IntoItsWallTheCrashNamesTheRuinThePartAndTheMaterial()
        {
            // The premise: at 1.5 m, 0.45 m either side of x -3.0, a ray north meets the back wall's siding first, at
            // its outer face.
            const double x = -3.0, height = 1.5, face = -4.55;
            foreach (double dx in new[] { -0.45, 0.0, 0.45 })
                foreach (double y in new[] { 1.2, 1.5, 1.8 })
                {
                    RayHit h = Cast(new Double3(x + dx, y, -30), new Double3(0, 0, 1));
                    Assert.That(h.Object, Is.EqualTo(0), $"the ray at x {x + dx}, y {y} meets the ruin");
                    Assert.That(Parts[h.Shape], Is.EqualTo("wall_back"));
                    Assert.That(h.Point.Z, Is.EqualTo(face).Within(0.03), "at the siding's face");
                }

            var events = new List<FlightEvent>();
            ContactScenarios.PoleStrike r = Fly(new Double3(x, 0, -30), height, 8, events);
            Assert.That(r.Tunnels, Is.EqualTo(0), "no tunnel: " + string.Join(", ", r.TunnelThrough));
            Assert.That(r.Lost, Is.EqualTo(0));
            Assert.That(r.FirstFlightSpeed, Is.EqualTo(8).Within(1), "the approach at 8 m/s");
            FlightEvent crash = events.Find(e => e.Kind == EventKind.Crash);
            Assert.That(r.Crashes, Is.GreaterThan(0), "a crash");
            TestContext.Out.WriteLine($"the crash's shape {crash.Shape} ({Parts[crash.Shape]}), point {crash.Point.X:F3} {crash.Point.Y:F3} {crash.Point.Z:F4}");
            Assert.That((r.Object, Parts[crash.Shape], r.Material), Is.EqualTo((Variant, "wall_back", "timber")));
            Assert.That(crash.Point.Z, Is.EqualTo(face).Within(0.03), "the contact holds it at the wall's surface");
            foreach (FlightEvent e in events)
                if (e.Kind == EventKind.ContactMade && e.Object == 0)
                    Assert.That(e.Point.Z, Is.LessThan(face + 0.05), "nothing reaches into the wall past its face");
        }

        [Test]
        public void ThroughItsDoorNothingTouchesTheDoorway()
        {
            // The premise: partition_door1 is clear along its centre line (x -5.44) from the floor to 2.79 m, and its
            // jambs stand on either side of it; the floor in Room09 behind it.
            const double x = DoorX, z = DoorFrom, door = DoorZ;
            RayHit floor = Cast(new Double3(x, 2.0, z), new Double3(0, -1, 0));
            Assert.That(Parts[floor.Shape], Is.EqualTo("floor"));
            foreach (double y in new[] { 0.9, 1.6, 2.3 })
            {
                RayHit through = Cast(new Double3(x, y, z), new Double3(0, 0, 1));
                bool clear = double.IsPositiveInfinity(through.Distance) || through.Point.Z > door + 1.0;
                Assert.That(clear, Is.True, $"clear through the doorway at {y} m: {Parts[through.Shape]} at z {through.Point.Z:F2}");
                foreach (double dx in new[] { -0.75, 0.75 })
                {
                    RayHit jamb = Cast(new Double3(x + dx, y, z), new Double3(0, 0, 1));
                    Assert.That(jamb.Point.Z, Is.EqualTo(door).Within(0.25), $"a jamb at x {x + dx}, {y} m");
                }
            }

            Doorway d = Through(SkidsDrone.Spec());
            ContactScenarios.PoleStrike r = d.Flight;
            List<FlightEvent> events = d.Events;
            Assert.That(r.Tunnels, Is.EqualTo(0), "no tunnel: " + string.Join(", ", r.TunnelThrough));
            // w3-farmland-ground 2.7: lodged in the next room's window frame a part holds up to 14 of its boxes at once; at 8 pairs a
            // shape (ContactModel.PairsPerShape until model 85) 4,205 to 8,369 steps lost some. Model 112's 24 lost 10,857 steps'
            // (w26-contact-step 1.14: an arm's edge among 26 boxes, TheWindowFramesBoxesFitTheBuffer).
            Assert.That(r.Lost, Is.EqualTo(0), "no contact pair lost");
            // Every touch of the ruin but the floor it took off from lies past the doorway: none at it, none before it
            // (a crash short of the door would touch there). Past it the flight meets the next room or leaves through
            // the front wall's broken window.
            int past = 0;
            foreach (FlightEvent e in events)
            {
                if (e.Kind != EventKind.ContactMade && e.Kind != EventKind.PropStrike || e.Object != 0 || Parts[e.Shape] == "floor") continue;
                Assert.That(e.Point.Z, Is.GreaterThan(door + 0.5), $"a touch at or before the doorway: {Parts[e.Shape]} at {e.Point.X:F2} {e.Point.Y:F2} {e.Point.Z:F2}");
                if (past++ == 0) TestContext.Out.WriteLine($"first touch past the doorway: {Parts[e.Shape]} at {e.Point.X:F2} {e.Point.Y:F2} {e.Point.Z:F2}");
            }
            TestContext.Out.WriteLine($"{past} touches of the ruin past the doorway");
        }

        // w26-contact-step 1.14: lodged in the window frame, a shape of the skids' drone has more of its boxes within its 0.1 m
        // margin than model 112's table held: an arm's edge (arm_fr_a, a capsule with no sphere on its part) 26, nearly all of
        // them clear of it. Its 24 pairs filled in the order found, and the last box or two found were dropped in each of
        // 10,857 steps. The table now holds two sweeps' contacts (ContactModel.PairsPerShape = 2 x Buffer) and drops none the
        // query gave; the query's buffer (64) is held to twice what this flight finds, the most of the suite's flights. The
        // pilot's drone flies the same doorway on its four legs, meets the same frame and ends in a crash on the ground.
        [Test]
        public void TheWindowFramesBoxesFitTheBuffer()
        {
            Doorway skids = Through(SkidsDrone.Spec()), legs = Through(RepositoryDrone.Spec());
            foreach ((string name, Doorway d) in new[] { ("the skids' fixture", skids), ("the pilot's drone", legs) })
            {
                TestContext.Out.WriteLine($"{name}: the most contacts a sweep found {d.MostContacts} of {ContactModel.Buffer}, the most pairs a shape held "
                    + $"{d.MostPairs} ({d.MostPairsShape}) of {ContactModel.PairsPerShape}; {d.LostContacts} contacts dropped, {d.Flight.Lost} ContactsLost events; "
                    + $"{d.Flight.Crashes} crashes, {d.Flight.Tunnels} tunnels, {d.Makes} contacts made");
                Assert.That(d.LostContacts, Is.EqualTo(0), name + ": no contact dropped");
                Assert.That(d.Flight.Lost, Is.EqualTo(0), name + ": no ContactsLost event");
                Assert.That(d.MostContacts, Is.LessThanOrEqualTo(ContactModel.Buffer / 2), name + ": a sweep fills at most half the query's buffer");
            }
            // The known-wrong is model 112's table: it held 24 of these.
            Assert.That(skids.MostPairs, Is.GreaterThan(24), "lodged in the window frame a shape holds more boxes than model 112's 24 pairs");
        }

        // w26-contact-step 1.14: the skids' flight makes 4,881 contacts where model 111's made 701, and the difference is not the
        // carry switching. The two laws fly the same bits into the window frame; at the first touch there with a capsule's
        // overlap past its sphere's (step 5,925) the carry by depth keeps the capsule's own pair, and the drone comes to lodge
        // 0.53 m along the frame from where model 111's did. What is made there is the lodged drone's rattle under the held
        // sticks: the front right motor's can between two faces of the frame (1,741 and 1,660 makes, each held 2 to 4 ms at 6 to
        // 29 N) and the bottle on one of them (1,142), 4,543 of the 4,881, each of a pair with no carry. Model 111's flight
        // lodged with a pack rattling on one face, 558 of its 701. A pair made past a carry (a capsule's own overlap past its
        // part's sphere) is made 59 times: the canister's body on two boxes for half a second, held 6 to 9 ms. The count is the
        // lodged pose's, so only the carry's share is held here; the rest is printed.
        [Test]
        public void LodgedInTheWindowFrameTheMakesAreNotTheCarrys()
        {
            Doorway d = Through(SkidsDrone.Spec());
            var by = new List<KeyValuePair<string, int>>(d.Made);
            by.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
            int top = 0;
            for (int i = 0; i < by.Count && i < 3; i++) top += by[i].Value;
            TestContext.Out.WriteLine($"{d.Makes} contacts made, {d.CarriedMakes} of them past a carry; the three busiest pairs {top}: "
                + string.Join("; ", by.GetRange(0, System.Math.Min(8, by.Count)).ConvertAll(kv => kv.Key + " " + kv.Value)));
            Assert.That(d.TouchedSteps, Is.GreaterThanOrEqualTo(10000), "ten seconds in contact");
            Assert.That(d.CarriedMakes, Is.LessThanOrEqualTo(d.TouchedSteps / 100), "the carry makes a pair in under one step of a hundred: it does not flicker");
        }

        // w26-contact-step 1.14: the steps after the first touch of the ruin, 14 s of them with up to 26 pairs a shape, allocate
        // nothing (the pilot's sticks outside the measure).
        [Test]
        public void LodgedInTheWindowFrameTheStepsAllocateNothing()
        {
            Doorway d = Through(SkidsDrone.Spec());
            TestContext.Out.WriteLine($"{d.TouchedSteps} steps after the first touch of the ruin: {d.Allocated} B");
            Assert.That(d.TouchedSteps, Is.GreaterThanOrEqualTo(10000), "ten seconds in contact");
            Assert.That(d.Allocated, Is.Zero, AllocProbe.Report());
        }
    }
}
