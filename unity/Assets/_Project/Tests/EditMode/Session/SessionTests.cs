using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using Fpv450.App.Session;
using Fpv450.Input.Radio;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tether;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;
using NUnit.Framework;
using StartPoint = Fpv450.App.Session.StartPoint;

namespace Fpv450.Tests.Session
{
    // app-flow (p6-input-app 1.4a, design 6 and 7, APP-03…05): the flight session's logic with no scene, on the
    // repository's drone over the world-query stub's floor. A test radio of the TX12's layout reports every 2 ms on a
    // clock the test sets; the input thread's passes (RadioReader.Pump) and the session's frames (Tick) run once a ms, and
    // the session runs the steps due (Threaded false), so every flight is exact. The last test runs the flight thread
    // in real time.
    public sealed class SessionTests
    {
        static DroneSpec _spec;
        static MaterialRow[] _materials;
        static ulong _materialsHash;
        static SurfaceTable _surfaces;
        static TetherTable _tether;
        string _dir;

        [OneTimeSetUp]
        public void LoadDrone()
        {
            _spec = DroneSpec.Parse(File.ReadAllText(RepositoryFile("assets-src/drone/drone.json")));
            _materials = PhysicsMaterials.Parse(File.ReadAllText(RepositoryFile(PhysicsMaterials.RelativePath)), out _materialsHash);
            _surfaces = SurfaceTable.Parse(File.ReadAllText(RepositoryFile(SurfaceTable.RelativePath)));
            _tether = TetherTable.Parse(File.ReadAllText(RepositoryFile(TetherTable.RelativePath)));
        }

        [SetUp]
        public void MakeFolder()
        {
            _dir = Path.Combine(Path.GetTempPath(), "fpv450-session-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void RemoveFolder()
        {
            try
            {
                Directory.Delete(_dir, true);
            }
            catch (IOException)
            {
            }
        }

        // ---- The test range's starts (1.4b) -------------------------------------------------------------------------------

        [Test]
        public void TheTestRangeListsItsStartsAndFliesOnItsMap()
        {
            string root = RepositoryRoot();
            Assert.That(Path.GetFullPath(FlightWorlds.PlacementsPath(root)), Is.EqualTo(Path.GetFullPath(RepositoryFile("maps/test-range/placements.json"))));
            FlightWorldChoice world = FlightWorlds.TestRange(root);
            Assert.That(world.Id, Is.EqualTo("test-range"), "MapWorld's map id, which the log records so replay reopens it");
            Assert.That(world.Open().Query, Is.InstanceOf<MapWorld>());
            Assert.That(world.Open().ContentHash, Is.EqualTo(MapWorld.Load(root, "test-range").ContentHash));
            // D-077: the app flies from the houses' start only; the map's field start stays the benches'.
            Assert.That(Array.ConvertAll(MapWorld.Load(root, "test-range").StartPoints, p => p.Id), Is.EqualTo(new[] { "track", "field" }));
            Assert.That(world.StartPoints.Length, Is.EqualTo(1));
            StartPoint track = world.StartPoints[0];
            Assert.That((track.Name, track.X, track.Z, track.Stand), Is.EqualTo((FlightWorlds.HousesStart, -178.0, -40.0, false)));
            Assert.That(track.Yaw, Is.EqualTo(Math.PI / 2).Within(1e-15), "heading 90°: east");

            foreach (bool legs in new[] { true, false })
            {
                StartPoint at = track;
                SessionInputs inputs = Inputs();
                world.ApplyTo(inputs);
                inputs.Choices = new FlightChoices { StartPoint = "field", Legs = legs }; // an older setup's start: the houses'
                FlightSetup setup = SessionSetup.Build(inputs, 1, out Loadout loadout, out StartPoint start);
                Assert.That(start.Name, Is.EqualTo(at.Name));
                Assert.That(setup.StartPosition.X, Is.EqualTo(at.X).Within(1e-12));
                Assert.That(setup.StartPosition.Z, Is.EqualTo(at.Z).Within(1e-12));
                RuntimeObject[] objects = setup.RuntimeObjects ?? new RuntimeObject[0];
                if (legs)
                {
                    Assert.That(objects, Is.Empty, at.Name + ": legs on, no stand");
                    continue;
                }
                Assert.That(objects.Length, Is.EqualTo(1));
                Assert.That(objects[0].Name, Is.EqualTo(LaunchStand.Name));
                double x = 0, z = 0;
                for (int c = 0; c < 4; c++)
                {
                    x += objects[0].Shapes[c].Center.X / 4;
                    z += objects[0].Shapes[c].Center.Z / 4;
                }
                Assert.That(x, Is.EqualTo(at.X).Within(1e-9), "the stand's posts about the start");
                Assert.That(z, Is.EqualTo(at.Z).Within(1e-9));
            }
        }

        // ---- Setup to FlightSetup ---------------------------------------------------------------------------------------

        // The airframe's effects: the app's flight sets every FlightSetup field the powered golden flies
        // (GoldenFlights.PoweredSetup), value for value, built alike from drone.json. The fields left out are the flight's own
        // choices (the start among them: the golden begins flying 300 m up, w27-pilot-flight 1.10, a pilot's flight at rest; and
        // the air: its season and the field's elevation are the setup's rows, D-175; null, the specs' own
        // air, in both until the session sets it, w26-air-and-battery 1.6), and the line, which the golden does not fly
        // (TheFlightCarriesTheGroundTheCutsAndTheLine), and the stems' table for their wash with distance (StemAir,
        // w9-village-physics 2.13), a bench's option that neither flies (D-111: StemWash off, compared below). A field
        // FlightSetup gains is compared too, so an effect the golden flies and the app does not fails here.
        // The build's placement (D-066) is a pilot's flight's, as the replay's pilot flies it (ScriptedFlight); the golden
        // keeps the file's exact build, so the app's is compared with drone.json's own. The board's accelerometer (angle-mode 2.2)
        // likewise: the golden flies acro without one.
        [Test]
        public void TheFlightFliesTheGoldensEffects()
        {
            var choices = new HashSet<string> { "Seed", "Settings", "World", "Mass", "Wind", "Rain", "Contacts", "RuntimeObjects",
                "StartPosition", "StartAttitude", "StartVelocity", "StartBodyRate", "StartPackCharge", "StartFlying", "StartThrottle", "StartTerms",
                "Tether", "TetherLayout", "TetherCoilPart", "TetherSpoolMass", "TetherTwoWay", "StemAir", "Air" };
            foreach (bool legs in new[] { true, false })
            {
                Rig rig = Make(i => i.Choices = new FlightChoices { Legs = legs, Wind = WindLevel.Calm });
                rig.Session.Start();
                FlightSetup app = rig.Session.Setup, golden = GoldenFlights.PoweredSetup(_spec);
                if (golden.Placement == null) golden.Placement = _spec.BuildPlacement();
                if (golden.Accel == null) golden.Accel = _spec.BuildAccel();
                var effects = new List<string>();
                foreach (FieldInfo f in typeof(FlightSetup).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (choices.Contains(f.Name)) continue;
                    effects.Add(f.Name);
                    Assert.That(f.GetValue(golden), Is.Not.Null, f.Name + ": the golden flies it");
                    Assert.AreEqual(Dump(f.GetValue(golden)), Dump(f.GetValue(app)), f.Name + " (legs " + legs + "): as the golden flies it");
                }
                if (legs) TestContext.WriteLine("the golden's effects, each flown by the app as the golden flies it: " + string.Join(", ", effects));
                rig.Session.Dispose();
            }
        }

        // The rotor interference table (about 1.3 s) is built by Prepare, off the frame behind the loading screen: the
        // flight's propulsion then flies that very table, so its FlightCore builds none.
        [Test]
        public void TheFlightFliesThePreparedInterferenceTable()
        {
            RotorInterferenceTable prepared = SessionSetup.Prepare(_spec);
            Assert.That(prepared, Is.Not.Null);
            Rig rig = Make(i => i.Choices = new FlightChoices { Wind = WindLevel.Calm });
            rig.Session.Start();
            object propulsion = typeof(FlightCore).GetField("_propulsion", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(rig.Session.Core);
            object flown = propulsion.GetType().GetField("_interferenceTable", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(propulsion);
            Assert.That(flown, Is.SameAs(prepared), "the flight's table is the prepared one");
            rig.Session.Dispose();
        }

        // Every value an object holds, its fields' in order, doubles bit for bit.
        static string Dump(object v, int depth = 0)
        {
            if (v == null) return "null";
            Type t = v.GetType();
            if (v is double d) return BitConverter.DoubleToInt64Bits(d).ToString("X16");
            if (v is float s) return BitConverter.SingleToInt32Bits(s).ToString("X8");
            if (t.IsPrimitive || t.IsEnum || v is string) return v.ToString();
            if (depth > 8) return t.Name;
            var b = new System.Text.StringBuilder(t.Name).Append('{');
            if (v is Array a)
                foreach (object e in a) b.Append(Dump(e, depth + 1)).Append(',');
            else
                foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                    b.Append(f.Name).Append('=').Append(Dump(f.GetValue(v), depth + 1)).Append(',');
            return b.Append('}').ToString();
        }

        [Test]
        public void TheSetupBecomesTheFlight()
        {
            foreach (bool legs in new[] { true, false })
            {
                Rig rig = Make(i => i.Choices = new FlightChoices { Payload = 1.5, Legs = legs, Wind = WindLevel.Windy, TimeOfDay = 21.5, Rain = Rain.SevereThunderstorm });
                rig.Session.Start();
                FlightSetup s = rig.Session.Setup;
                Loadout l = rig.Session.Loadout;
                Assert.That((l.Payload, l.Legs, l.CoilPaidOut), Is.EqualTo((1.5, legs, 0.0)), "the loadout");
                Assert.That(s.Wind.Level, Is.EqualTo(WindLevel.Windy));
                Assert.That(s.Mass.Properties.Mass, Is.EqualTo(_spec.BuildMass(l).Properties.Mass));
                Assert.That(s.Settings.roll_srate, Is.EqualTo(FcSettings.Default.roll_srate));
                Assert.That(rig.Session.Choices.TimeOfDay, Is.EqualTo(21.5), "the scene's time of day");
                Assert.That(rig.Session.Choices.Rain, Is.EqualTo(Rain.SevereThunderstorm), "the scene's rain");
                if (legs)
                {
                    Assert.That(s.RuntimeObjects, Is.Empty);
                    Assert.That(s.StartPosition.Y, Is.EqualTo(SessionSetup.Standing(s.Contacts)), "standing on the skids");
                }
                else
                {
                    Assert.That(s.RuntimeObjects.Length, Is.EqualTo(1));
                    Assert.That(s.RuntimeObjects[0].Name, Is.EqualTo(LaunchStand.Name));
                    Assert.That(s.StartPosition, Is.EqualTo(LaunchStand.RestingOrigin(_spec, s.Contacts, default)), "resting on the stand's posts");
                }

                // Disarmed for 1.5 s: it rests where it was put, on its skids or on the stand.
                rig.Run(1500);
                FlightCore core = rig.Session.Core;
                double sink = s.StartPosition.Y - core.State.Position.Y;
                TestContext.WriteLine("legs " + (legs ? "on" : "off") + ": start y " + s.StartPosition.Y.ToString("0.0000") + " m, after 1.5 s "
                    + core.State.Position.Y.ToString("0.0000") + " m, " + core.Trace.ContactsTouching + " touching pairs");
                Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying));
                Assert.That(core.State.Crashed, Is.False);
                Assert.That(core.Trace.ContactsTouching, Is.GreaterThan(0));
                Assert.That(sink, Is.InRange(0, 0.01), "settled within 10 mm");

                rig.Session.EndFlight();
                Assert.That(rig.Session.End.Kind, Is.EqualTo(FlightEndKind.Pilot));
                PostFlight p = rig.Session.ReadSummary();
                LogHeader h = p.Log.Header;
                Assert.That(p.Log.Complete, p.Log.CutReason);
                Assert.That((h.Loadout.Payload, h.Loadout.Legs), Is.EqualTo((1.5, legs)));
                Assert.That(h.Wind.Level, Is.EqualTo(WindLevel.Windy));
                Assert.That(h.RuntimeObjects.Length, Is.EqualTo(legs ? 0 : 1));
                Assert.That(h.StartHostUs, Is.EqualTo(rig.Session.StartUs), "header.StartHostUs is the flight's step 0");
                Assert.That((h.Input, h.InputDevice), Is.EqualTo((InputSource.Radio, TestRadio.DeviceName)));
                Assert.That(h.InputIntervals.Count, Is.GreaterThan(0), "the report intervals before the flight");
                Assert.That(p.End.Kind, Is.EqualTo(FlightEndKind.Pilot));
            }
        }

        [Test]
        public void TheChoicesAreChecked()
        {
            // The setup's cargo, 0.8–3.0 kg in 0.1 kg steps (D-149): every step the slider and the buttons give passes.
            for (int k = 8; k <= 30; k++) Assert.That(new FlightChoices { Payload = k * FlightChoices.PayloadStep }.Check(), Is.Null, k + " steps");
            Assert.That(new FlightChoices { Payload = 0 }.Check(), Is.Not.Null);
            Assert.That(new FlightChoices { Payload = 0.7 }.Check(), Is.Not.Null);
            Assert.That(new FlightChoices { Payload = 3.1 }.Check(), Is.Not.Null);
            Assert.That(new FlightChoices { Payload = 1.15 }.Check(), Is.Not.Null);
            Assert.That(new FlightChoices { TimeOfDay = 24 }.Check(), Is.Not.Null);
            Assert.That(new FlightChoices { Wind = WindLevel.Still }.Check(), Is.Not.Null);
            Rig rig = Make(i => i.Choices = new FlightChoices { Payload = 3.5 });
            Assert.Throws<ArgumentException>(() => rig.Session.Start());
        }

        // ---- The ground, the cuts and the line (physics integration 2) --------------------------------------------------

        // The app's flight on the test range as FlightSessionHost builds it: surfaces.json's ground on its contacts, the soil
        // under the start and the cover kinds at the rain's moisture set (D-021: Sunny dry, Rain wet, Severe rain
        // saturated, the cover wet in both rains); the map's cuts in its wind (WindSetup.ForMap); and tether.json's line,
        // laid from the table's launch behind the start (no layout), one-way, drone.json's coil full, legs on and legs off.
        // The log's header carries the three back with the app's build, world, drone and ISA, and the log replays bit for
        // bit with the repository's two files, as tools/replay replays a pilot's flight with its defaults.
        [Test]
        public void TheFlightCarriesTheGroundTheCutsAndTheLine()
        {
            FlightWorldChoice range = FlightWorlds.TestRange(RepositoryRoot());
            CutSpec[] cuts = WindSetup.ForMap((MapWorld)range.Open().Query, WindLevel.Windy).Cuts;
            Assert.That(cuts, Is.Not.Null.And.Not.Empty, "the test range has its cuts");
            foreach ((bool legs, Rain rain, Moisture moisture) in new[] { (true, Rain.Sunny, Moisture.Dry), (false, Rain.Rain, Moisture.Wet), (true, Rain.SevereThunderstorm, Moisture.Saturated) })
            {
                string where = "legs " + (legs ? "on" : "off") + ", " + rain;
                Rig rig = Make(i =>
                {
                    range.ApplyTo(i);
                    i.Surfaces = _surfaces;
                    i.Tether = _tether;
                    i.Choices = new FlightChoices { Legs = legs, Wind = WindLevel.Windy, Rain = rain };
                });
                rig.Session.Start();
                FlightSetup s = rig.Session.Setup;
                FlightCore core = rig.Session.Core;

                // The ground: the table on the contacts, the soil under the start and the cover at the rain's set.
                Assert.That(s.Contacts.Surfaces, Is.Not.Null, where + ": surfaces.json on the contacts");
                Assert.That(s.Contacts.Surfaces.Hash, Is.EqualTo(_surfaces.Hash));
                Assert.That(SurfaceTable.MoistureOf(s.Rain), Is.EqualTo(moisture), where + ": the rain's moisture");
                var under = new GroundSample[1];
                s.World.SampleGround(new[] { new XZ(s.StartPosition.X, s.StartPosition.Z) }, under);
                string surface = s.World.Query.SurfaceName(under[0].Surface);
                SurfaceRow row = Array.Find(_surfaces.Surfaces, r => r.Name == surface);
                Assert.That(row.Name, Is.EqualTo(surface), where + ": the start's surface '" + surface + "' is in the table");
                var soil = (SoilSet[])typeof(ContactModel).GetField("_soil", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(core.Contacts);
                Assert.AreEqual(Dump(row.Set(moisture)), Dump(soil[under[0].Surface]), where + ": " + surface + " at its " + moisture + " set");
                if (moisture != Moisture.Dry) Assert.AreNotEqual(Dump(row.Dry), Dump(soil[under[0].Surface]), where + ": not the dry set");
                for (int k = 0; k < _surfaces.Cover.Length; k++)
                    Assert.AreEqual(Dump(_surfaces.Cover[k].Set(moisture)), Dump(core.Contacts.Cover((CoverKind)k)), where + ": cover " + (CoverKind)k);
                TestContext.WriteLine(where + ": the start on " + surface + " at its " + moisture + " set, the cover " + (moisture == Moisture.Dry ? "dry" : "wet"));

                // The cuts, and the line from its launch.
                Assert.AreEqual(Dump(cuts), Dump(s.Wind.Cuts), where + ": the map's cuts in the wind");
                Assert.That(s.Tether, Is.SameAs(_tether), where + ": tether.json's line");
                Assert.That((s.TetherCoilPart, s.TetherSpoolMass, s.TetherTwoWay, s.TetherLayout), Is.EqualTo((_spec.Coil.Part, _spec.Coil.SpoolMass, false, (Double3[])null)),
                    where + ": drone.json's coil, one-way, laid from the table's launch");
                Assert.That(rig.Session.Loadout.CoilPaidOut, Is.EqualTo(0.0), "the coil full at take-off");
                Assert.That(core.Tether, Is.Not.Null, where + ": the flight flies the line");
                Assert.That(core.Tether.TwoWay, Is.False);

                // At rest 300 ms: the line through its nodes, its trail laid behind the start.
                rig.Run(300);
                PoseFrame pose = rig.Session.Poses.Read().Current;
                TestContext.WriteLine(where + ": at rest, the line " + pose.FiberNodeCount + " nodes, the trail " + pose.FiberTrailCount + " points, "
                    + pose.FiberPaidOut.ToString("0.000") + " m paid out");
                Assert.That(pose.FiberNodeCount, Is.GreaterThanOrEqualTo(2), where + ": the span's nodes are published");
                Assert.That(core.State.Crashed, Is.False);

                rig.Session.EndFlight();
                PostFlight p = rig.Session.ReadSummary();
                LogHeader h = p.Log.Header;
                Assert.That(p.Log.Complete, p.Log.CutReason);
                Assert.That(h.Unknown, Is.Empty, "every header entry read back");
                Assert.That((h.Build, h.WorldId, h.DroneHash, h.Isa), Is.EqualTo(("inputtests", range.Id, _spec.ContentHash, HostIsa.Flags)), "the app's own entries");
                Assert.That(h.Contacts.Surfaces, Is.Not.Null, where + ": the header carries surfaces.json");
                Assert.AreEqual(Dump(s.Contacts.Surfaces), Dump(h.Contacts.Surfaces), where + ": the whole table and its hash");
                Assert.That(h.Rain, Is.EqualTo(s.Rain));
                Assert.AreEqual(Dump(s.Wind.Cuts), Dump(h.Wind.Cuts), where + ": the cuts");
                Assert.That(h.Tether, Is.Not.Null, where + ": the header carries tether.json");
                Assert.That(h.Tether.ContentHash, Is.EqualTo(_tether.ContentHash));
                Assert.AreEqual(Dump(_tether.Rows), Dump(h.Tether.Rows), where + ": every row");
                Assert.That((h.TetherCoilPart, h.TetherSpoolMass, h.TetherTwoWay, h.TetherLayout), Is.EqualTo((s.TetherCoilPart, s.TetherSpoolMass, false, (Double3[])null)));

                // tools/replay's defaults: the repository's surfaces.json, tether.json and physics_materials.json, by their hashes.
                ulong surfacesFile = SurfaceTable.Parse(File.ReadAllText(RepositoryFile(SurfaceTable.RelativePath))).Hash;
                ulong tetherFile = TetherTable.Parse(File.ReadAllText(RepositoryFile(TetherTable.RelativePath))).ContentHash;
                ReplayResult replay;
                using (var f = new FileStream(rig.Session.LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    replay = FlightReplay.Run(f, id => id == range.Id ? range.Open() : null, _spec.ContentHash, surfacesHash: surfacesFile, tetherHash: tetherFile,
                        materialsHash: _materialsHash);
                TestContext.WriteLine(where + ": " + replay.Message);
                Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), where + ": " + replay.Message);
                rig.Session.Dispose();
            }
        }

        // ---- The physics line in the player (w15-player-physics 1.1) ---------------------------------------------------

        // "The legs as the pilot's hands made them": legs on, the session's setup draws each leg's stiffness from the flight's
        // seed (LegDamageSpec.DrawStiffness, as the replay's pilot flies them), the log's header records the spread and the
        // four draws, each leg flies its own, and two seeds draw differently; legs off, nothing is drawn.
        [Test]
        public void EachFlightDrawsItsLegsFromItsSeed()
        {
            var drawn = new List<double[]>();
            foreach (ulong seed in new ulong[] { 0x1E65, 0x1E66 })
            {
                Rig rig = Make(i =>
                {
                    i.NewSeed = () => seed;
                    i.Choices = new FlightChoices { Legs = true, Wind = WindLevel.Calm };
                });
                rig.Session.Start();
                FlightCore core = rig.Session.Core;
                Assert.That((rig.Session.Setup.Contacts.Legs.StiffnessSigma, rig.Session.Setup.Contacts.Legs.StiffnessBound),
                    Is.EqualTo((LegDamageSpec.DrawnSigma, LegDamageSpec.DrawnBound)), "the build drawn");
                rig.Run(200);
                rig.Session.EndFlight();
                LogHeader h = rig.Session.ReadSummary().Log.Header;
                Assert.That((h.Seed, h.Contacts.Legs.StiffnessSigma, h.Contacts.Legs.StiffnessBound), Is.EqualTo((seed, LegDamageSpec.DrawnSigma, LegDamageSpec.DrawnBound)),
                    "the header records the spread");
                var draws = new List<double>();
                foreach (ParameterDraw d in h.Draws)
                {
                    if (d.Stream != "leg.stiffness") continue;
                    Assert.That(d.Parameter, Is.EqualTo("leg.stiffness." + LegDamage.Names[draws.Count]));
                    Assert.That((d.Lo, d.Hi), Is.EqualTo((-LegDamageSpec.DrawnBound, LegDamageSpec.DrawnBound)), d.Parameter);
                    Assert.That(core.Contacts.Legs.Modulus(draws.Count), Is.EqualTo(1 + d.Value), d.Parameter + ": the leg flies its draw");
                    draws.Add(d.Value);
                }
                TestContext.WriteLine("seed 0x" + seed.ToString("X") + ": the legs' stiffness " + string.Join(", ", draws.ConvertAll(v => (1 + v).ToString("0.0000"))));
                Assert.That(draws.Count, Is.EqualTo(4), "four draws a flight, in the header");
                drawn.Add(draws.ToArray());
                rig.Session.Dispose();
            }
            Assert.That(drawn[0], Is.Not.EqualTo(drawn[1]), "each seed its own legs");

            Rig off = Make(i => i.Choices = new FlightChoices { Legs = false, Wind = WindLevel.Calm });
            off.Session.Start();
            Assert.That(off.Session.Setup.Contacts.Legs, Is.Null, "legs off: no legs to draw");
            off.Run(200);
            off.Session.EndFlight();
            LogHeader none = off.Session.ReadSummary().Log.Header;
            Assert.That(Array.Exists(none.Draws, d => d.Stream == "leg.stiffness"), Is.False, "legs off: no leg drawn");
            off.Session.Dispose();
        }

        // "A landing in straw" and "A flight that cuts nothing": a session's flight on the farmland as the player flies it (its
        // ground, its line, legs on, 1 kg, Calm) from a hover with the hubs 1.9 m over the densest tall straw (StemScenarios.Dense,
        // its tops at 1.77 m), let down under the hover's throttle; on the ground the throttle is cut, and the flight is ended
        // 2 s later: the last episode ends a few ms past the 1.5 s this waited, since a prop there grinds in its groove (w27-pilot-flight
        // 1.6d, model 131; 8 ms sooner without it, inside them), and none begins after it for 3 s. The props cut stems: the log holds each rotor's episodes (StemEpisode, a start and an end each), and the
        // summary has a line for each rotor that cut, its stems and work the episodes' ends' own. The flight replays bit for
        // bit. A flight on the floor meets no stem, and its summary has no such line.
        [Test]
        public void ALandingInStrawNamesTheCutStems()
        {
            FlightWorldChoice farmland = FlightWorlds.Farmland(RepositoryRoot());
            Rig rig = Make(i =>
            {
                farmland.ApplyTo(i);
                i.Surfaces = _surfaces;
                i.Tether = _tether;
                i.Choices = new FlightChoices { Legs = true, Payload = 1.0, Wind = WindLevel.Calm };
                i.Adjust = s =>
                {
                    var under = new GroundSample[1];
                    s.World.SampleGround(new[] { StemScenarios.Dense }, under);
                    s.StartPosition = new Double3(StemScenarios.Dense.X, under[0].Height + 1.9 - StemScenarios.HubOverOrigin, StemScenarios.Dense.Z);
                };
            });
            rig.Session.Start();
            rig.ArmCycle();
            FlightCore core = rig.Session.Core;
            rig.Radio.Throttle = StrawThrottle; // under the hover: down into the straw
            int ms = 0;
            for (; ms < 5000 && core.Trace.ContactsTouching == 0; ms += 10) rig.Run(10);
            Assert.That(core.Trace.ContactsTouching, Is.GreaterThan(0), "down on the ground");
            rig.Radio.Throttle = 0;
            rig.Run(2000);
            TestContext.WriteLine("on the ground " + ms + " ms after the arming, at " + core.State.Position.ToString());
            rig.Session.EndFlight();

            PostFlight p = rig.Session.ReadSummary();
            TestContext.WriteLine(string.Join("\n", p.Lines()));
            Assert.That(p.Log.Complete, p.Log.CutReason);
            var starts = new int[4];
            var ends = new double[4];
            int endCount = 0;
            foreach (LoggedEvent e in p.Log.Events)
            {
                if (e.Event.Kind != EventKind.StemEpisode) continue;
                if ((e.Event.Index & 0x80) == 0) starts[e.Event.Index]++;
                else
                {
                    ends[e.Event.Index & 0x7F] += e.Event.B;
                    endCount++;
                }
            }
            Assert.That(endCount, Is.GreaterThan(0), "the log holds the stems' episodes");
            Assert.That(endCount, Is.EqualTo(starts[0] + starts[1] + starts[2] + starts[3]), "each episode ended once the props stopped");
            Assert.That(p.Stems, Is.Not.Empty, "the summary names the cut");
            int last = -1;
            foreach (CutStems s in p.Stems)
            {
                Assert.That(s.Corner, Is.GreaterThan(last), "in Corners order");
                last = s.Corner;
                Assert.That((s.First.Event.Kind, s.First.Event.Index), Is.EqualTo((EventKind.StemEpisode, (byte)s.Corner)), "from its first episode's start");
                Assert.That(s.Episodes, Is.EqualTo(starts[s.Corner]));
                Assert.That(s.Count, Is.EqualTo(ends[s.Corner]), "its stems, the episodes' ends' own");
                Assert.That((s.Count >= 1, s.Energy > 0), Is.EqualTo((true, true)), "a whole stem at least, and its work");
                string line = p.Describe(s);
                Assert.That(p.Lines(), Has.Member(line));
                StringAssert.StartsWith("stems at ", line);
                StringAssert.Contains(": rotor " + new[] { "rear right", "front right", "rear left", "front left" }[s.Corner] + " cut ", line);
            }
            for (int c = 0; c < 4; c++)
                Assert.That(p.Stems.Exists(s => s.Corner == c), Is.EqualTo(starts[c] > 0), "a line for rotor " + c + " only if it cut");

            ulong surfacesFile = SurfaceTable.Parse(File.ReadAllText(RepositoryFile(SurfaceTable.RelativePath))).Hash;
            ulong tetherFile = TetherTable.Parse(File.ReadAllText(RepositoryFile(TetherTable.RelativePath))).ContentHash;
            ReplayResult replay;
            using (var f = new FileStream(rig.Session.LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                replay = FlightReplay.Run(f, id => id == farmland.Id ? farmland.Open() : null, _spec.ContentHash, surfacesHash: surfacesFile, tetherHash: tetherFile,
                    materialsHash: _materialsHash);
            TestContext.WriteLine("replay: " + replay.Message);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
            rig.Session.Dispose();

            // A flight that cuts nothing: up off the floor, no stem there.
            Rig floor = Make(i => i.Choices = new FlightChoices { Legs = true, Wind = WindLevel.Calm });
            floor.Session.Start();
            floor.ArmCycle();
            floor.Radio.Throttle = 0.62;
            floor.Run(800);
            floor.Session.EndFlight();
            PostFlight none = floor.Session.ReadSummary();
            Assert.That(none.Log.Count(EventKind.StemEpisode), Is.Zero);
            Assert.That(none.Stems, Is.Empty);
            Assert.That(none.Lines().Exists(l => l.StartsWith("stems", StringComparison.Ordinal)), Is.False, "no stems' line");
            floor.Session.Dispose();
        }

        /// <summary>The straw landing's throttle stick (under the hover at 1 kg). Since model 121 (w27-pilot-flight 1.3d, the class's
        /// three-blade plant) 0.38, model 119's 0.45 times 0.85, the new hover's share of the old (42.1 against 49.6 % of mixer at
        /// 1.7 kg): at 0.45 the new plant climbs.</summary>
        const double StrawThrottle = 0.38;

        // "The same flight in Unity and headless": a session's flight on the test range as the player flies it (its ground, its
        // line, legs on, 1 kg, Windy) on a fixed seed and scripted sticks: lifted, pitched forward, levelled, let down. Its records
        // (every step, event and loose-piece block: the header names the host, its runtime and build) hash to the value pinned
        // here on .NET (tools/inputtests) and on Unity's Mono (EditMode) alike, the log carries the line's model, and it replays
        // bit for bit (FlightReplay, the replay tools/replay runs).
        [Test]
        public void AFlightIsTheSameInUnityAndHeadless()
        {
            FlightWorldChoice range = FlightWorlds.TestRange(RepositoryRoot());
            Rig rig = Make(i =>
            {
                range.ApplyTo(i);
                i.Surfaces = _surfaces;
                i.Tether = _tether;
                i.Choices = new FlightChoices { Legs = true, Payload = 1.0, Wind = WindLevel.Windy };
                i.NewSeed = () => 0x450F;
            });
            rig.Session.Start();
            rig.ArmCycle();
            for (int ms = 0; ms < 3000; ms += 10)
            {
                rig.Radio.Throttle = ms < 600 ? 0.62 : ms < 1400 ? 0.53 : ms < 2200 ? 0.5 : 0.42;
                rig.Radio.Pitch = ms >= 600 && ms < 1000 ? 0.25 : ms >= 1400 && ms < 1800 ? -0.25 : 0;
                rig.Run(10);
            }
            rig.Session.EndFlight();
            Assert.That(rig.Session.ReadSummary().Log.Complete, "the log closed");
            ulong records = RecordsHash(rig.Session.LogPath, out LogHeader h, out long steps);
            TestContext.WriteLine("the session's flight: " + steps + " steps, model " + h.ModelVersion + ", records 0x" + records.ToString("X16") + " (" + h.Runtime + ")");
            Assert.That(h.ModelVersion, Is.EqualTo(LogFormat.ModelVersion), "the line's model");
            Assert.That(records, Is.EqualTo(SessionFlightRecords), "the records as .NET and Mono both fly them");

            ulong surfacesFile = SurfaceTable.Parse(File.ReadAllText(RepositoryFile(SurfaceTable.RelativePath))).Hash;
            ulong tetherFile = TetherTable.Parse(File.ReadAllText(RepositoryFile(TetherTable.RelativePath))).ContentHash;
            ReplayResult replay;
            using (var f = new FileStream(rig.Session.LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                replay = FlightReplay.Run(f, id => id == range.Id ? range.Open() : null, _spec.ContentHash, surfacesHash: surfacesFile, tetherHash: tetherFile,
                    materialsHash: _materialsHash);
            TestContext.WriteLine("replay: " + replay.Message);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
            rig.Session.Dispose();
        }

        // QA's own case of "The same flight in Unity and headless" (w15-player-physics 2.1): another seed, other sticks and the
        // farmland (its ground, its stems, its line, legs on, 1 kg, Windy): lifted, pitched forward and back, let down and cut.
        // It replays bit for bit in-process, and a copy of the log is kept in the temp folder's fpv450-qa/ (by runtime) for
        // tools/replay to re-fly on .NET; the records' hash is printed so Mono's and .NET's own flights can be compared.
        [Test]
        public void AnotherSeedsFlightOverTheFarmlandReplaysHeadless()
        {
            const ulong seed = 0xC0A7_9E11;
            FlightWorldChoice farmland = FlightWorlds.Farmland(RepositoryRoot());
            Rig rig = Make(i =>
            {
                farmland.ApplyTo(i);
                i.Surfaces = _surfaces;
                i.Tether = _tether;
                i.Choices = new FlightChoices { Legs = true, Payload = 1.0, Wind = WindLevel.Windy };
                i.NewSeed = () => seed;
            });
            rig.Session.Start();
            rig.ArmCycle();
            for (int ms = 0; ms < 6000 && rig.Session.State == SessionState.Flying; ms += 10)
            {
                rig.Radio.Throttle = ms < 900 ? 0.64 : ms < 2600 ? 0.55 : ms < 4600 ? 0.47 : ms < 5200 ? 0.40 : 0;
                rig.Radio.Pitch = ms >= 900 && ms < 1500 ? 0.3 : ms >= 2600 && ms < 3300 ? -0.3 : 0;
                rig.Run(10);
            }
            rig.Session.EndFlight();
            PostFlight p = rig.Session.ReadSummary();
            TestContext.WriteLine(string.Join("\n", p.Lines()));
            Assert.That(p.Log.Complete, "the log closed");
            ulong records = RecordsHash(rig.Session.LogPath, out LogHeader h, out long steps);
            TestContext.WriteLine("QA's session flight: " + steps + " steps, model " + h.ModelVersion + ", records 0x" + records.ToString("X16") + " (" + h.Runtime + ")");
            Assert.That(h.ModelVersion, Is.EqualTo(LogFormat.ModelVersion), "the line's model");
            string kept = Path.Combine(Path.GetTempPath(), "fpv450-qa",
                "w15-session-" + seed.ToString("x") + "-" + (Type.GetType("Mono.Runtime") != null ? "mono" : "net") + ".flightlog");
            Directory.CreateDirectory(Path.GetDirectoryName(kept));
            using (var from = new FileStream(rig.Session.LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var to = new FileStream(kept, FileMode.Create, FileAccess.Write))
                from.CopyTo(to);
            TestContext.WriteLine("kept " + kept);

            ulong surfacesFile = SurfaceTable.Parse(File.ReadAllText(RepositoryFile(SurfaceTable.RelativePath))).Hash;
            ulong tetherFile = TetherTable.Parse(File.ReadAllText(RepositoryFile(TetherTable.RelativePath))).ContentHash;
            ReplayResult replay;
            using (var f = new FileStream(rig.Session.LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                replay = FlightReplay.Run(f, id => id == farmland.Id ? farmland.Open() : null, _spec.ContentHash, surfacesHash: surfacesFile, tetherHash: tetherFile,
                    materialsHash: _materialsHash);
            TestContext.WriteLine("replay: " + replay.Message);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
            rig.Session.Dispose();
        }

        /// <summary>AFlightIsTheSameInUnityAndHeadless's records at model 123 (0x2BCFA28885EDA4CE at model 99, 0x4A8373461E63BFCE
        /// at model 111; model 112's contact fixes move its legs' contact force from step 2, standing): re-pin it only with the
        /// physics or the session's setup changed, audited as a golden is. Model 113 (w26-pid-wobble 1.2, the board's gyro; was
        /// model 112's 0x9207E332603A8790), audited on a temporary switch (not kept): with FlightSetup.Gyro null and each step block
        /// hashed over its first 3536 bytes the flight is model 112's pin, so the sensor is the whole move. The pose and the ESC
        /// commands leave 112's from step 12, the first command; 0.14 mm and 0.010° at 0.5 s, 4.1 mm and 0.018° at 2 s, at most
        /// 10.2 mm and 0.027° at the end (3.04 s), 6.3939 m up against 6.3933, armed, no contact; it replays bit for bit. Model 120
        /// (w26-contact-step 1.2, the sockets' friction; was model 113's 0x56C8D4ABBC036FDB, unmoved through 118; model 119's gusts
        /// fly it as 0x322C14E24B176F88, leaving 118's from step 302, and were not pinned here), audited on a temporary drone.json
        /// (not kept) at the line's values (no friction_kinetic, the jaws' 0.30 in 0.20-0.40, the ratio 0.5): the flight is
        /// 0x322C14E24B176F88, 119's, so the friction is the whole move on top of the gusts. Standing on its legs the drone is 5.6 µm
        /// and 0.0013° from 119's at step 0; it is 5 mm up at step 166 (167), at most 0.17° off 119's (step 400, the liftoff) and
        /// 29.4 mm off at the end, 6.3841 m up against 6.3833.
        /// Model 121 (w27-pilot-flight 1.3d, D-174, the class's plant on three blades, on 120; was
        /// 0xA16A8699774FCA23): 0x351FB77DF19902FA, parting from step 1 (on 119's line, before the friction, the same flight read
        /// 0xE18573FB37565154, its events at the same steps). The session's 0.62 stick (the ESCs at 0.60-0.63) is 1.72 of the weight
        /// over the lift-off's window against 1.39 on model 119's plant (3.3 m/s up at 0.6 s against 1.8), so design 26's lift-off cut
        /// (the pilot's account: a very sharp lift-off cuts the line) reads a chance of 0.568 against 0.134, past its draw of 0.336:
        /// the fiber parts at the hole's edge at 0.701 s. The link's failsafe follows (0.8, 1.1 and 2.2 s, its throttle from 1.5 s),
        /// it disarms at 2.2 s and lands from 4.6 m at 9.1-9.5 m/s, the canister's crash at 2.660 s; it replays bit for bit.
        /// Model 122 (w27-pilot-flight 1.8, the standing line's coating) keeps the plant's records.
        /// Model 123 (w26-contact-step 1.15, a step that touches takes its contacts in four passes, merged on the abrasion's 122; was
        /// 0x351FB77DF19902FA): 0xED6561BADFBE170A, audited on a temporary switch (not kept): with FlightSetup.ContactsInOnePass on
        /// by default the records are 0x351FB77DF19902FA, the line's own flight, so the passes are the whole move (on the plant's 121
        /// the same, and that one-pass log replayed bit for bit: 3041 steps, 62 events); in passes the log replays headless bit for
        /// bit (3041 steps, 63 events, 78 loose-piece records).
        /// Model 124 (w26-air-and-battery 1.2, the packs are their cells with a temperature, format 75's 3656-byte record, on the
        /// contact passes' 123; was 0xED6561BADFBE170A): 0x0C09C0253AE89196 (the headless twin, tools/inputtests), audited on a
        /// temporary switch (not kept): with drone.json's packs stripped of their cell blocks and each step record hashed over its
        /// first 3608 bytes (model 123's record) the records are 0xED6561BADFBE170A, the line's own flight, so the cells are the whole
        /// move; that log replayed bit for bit (3041 steps, 63 events, 78 loose-piece records). On the cells the log replays headless
        /// bit for bit (3041 steps, 63 events, 72 loose-piece records).
        /// Model 126 (w27-pilot-flight 1.3d's second part, the blade sheet on three blades, format 76's 3912-byte record, on the
        /// battery's 124; was 0x0C09C0253AE89196): 0x43F4C16E1CC12721 (the headless twin), audited on a temporary switch (not kept):
        /// with model 124's two-blade sheet (GoldenFlights.WithTheTwoBladeSheet) and each step record hashed over its first 3656 bytes
        /// (model 124's record) the records are 0x0C09C0253AE89196, the line's own flight, so the sheet is the whole move; both logs
        /// replay headless bit for bit.
        /// Model 127 (w27-pilot-flight 1.6a, the ESC's firmware, D-183, format 77's 3920-byte record, on the sheet's 126; was
        /// 0x43F4C16E1CC12721): 0x8956751D17936F20 (the headless twin, tools/inputtests; Mono's own run is owed), audited on a temporary switch (not kept):
        /// on model 126's ESC (GoldenFlights.WithModel124sEsc) with each step record hashed over its first 3912 bytes the records are
        /// 0x43F4C16E1CC12721, 126's own flight, so the start is the whole move. The stick is up at the arm, but the motors take
        /// their start first (0.1 s off, then 2 % of duty) and spin up under the firmware's limit, so the drone leaves the straw later
        /// and softer: the lift-off cut that parted the line at the hole's edge at 0.6 s no longer comes, the line holds, and the
        /// flight ends armed 8.2 m up where 124's fell on its failsafe.
        /// Model 129 (w27-pilot-flight 1.9e, the ESC's own clock, D-186, format 78's 3936-byte record, on the resting blade's 128, which
        /// keeps 127's records; was 0x8956751D17936F20): 0x924725F3F29AF95A (the headless twin, tools/inputtests, and Unity's Mono), audited
        /// on a temporary switch (not kept): with EscFirmware.PeriodRegister off and each step record hashed over its first 3920 bytes the
        /// records are 0x8956751D17936F20, 127's own flight, so the clock is the whole move: the limit by speed, read from the register once
        /// a revolution, spins the motors up later, and the flight ends armed 7.8 m up where 127's ends 8.2 m up.
        /// Model 131 (w27-pilot-flight 1.6d, the groove a turning rotor carves in soil, format 79's 4000-byte record, on 1.10's 130, which
        /// keeps 129's records from rest; was 0x924725F3F29AF95A): 0xDECD3E5CBDF8C05A (the headless twin, and Unity's Mono), audited
        /// on a temporary edit (not kept): with each step record hashed over its first 3936 bytes the records are 0x924725F3F29AF95A,
        /// the line's own flight, and the record's 64 new bytes are all zero (no turning disc meets a soil), so they are the whole
        /// move.
        /// Model 138 (w27-pilot-flight 1.9h-1, the blade sheet as the prop is measured, on the shaft's 137, which keeps 131's records; was
        /// 0xDECD3E5CBDF8C05A): 0x6E135FE91FDE2F35 (the headless twin, tools/inputtests; Mono's own run is owed), audited on a temporary edit
        /// (not kept): with model 126's blade in drone.json and the flapping on its helix the records are 0xDECD3E5CBDF8C05A, the line's own
        /// flight, so the sheet is the whole move; both logs replay headless bit for bit.
        /// Model 140 (w27-pilot-flight 1.10f, the ESC's start from before Bluejay 0.21, D-195, no record change, on the entry rule's 139, which keeps
        /// 138's records; was
        /// 0x6E135FE91FDE2F35): 0x60BC9DDE85660295 (the headless twin, tools/inputtests; Mono's own run is owed), audited on a temporary edit
        /// (not kept): with drone.json's esc_disarm set back to bluejay the records are 0x6E135FE91FDE2F35, the line's own flight, so the
        /// start is the whole move; both logs replay headless bit for bit. The stick is up at the arm and the motors are at their idle
        /// 0.3 s after it where the line's took 0.76 s, so the drone leaves the straw sooner.
        /// Model 143 (angle-mode, D-196, the accelerometer, the attitude estimate and ANGLE, format 80's 4344-byte record, on the face's latch's
        /// 142, which keeps 140's records; was 0x60BC9DDE85660295): 0xA2993906BD5F3CE0 (the headless twin, tools/inputtests; Mono's own run
        /// is owed, the orchestrator measures it in Unity), audited on a temporary edit (not kept): the app's flight carries its
        /// accelerometer and its switch is off, and with each step record hashed over its first 4000 bytes the records are
        /// 0x60BC9DDE85660295, line 142's own flight (flown again at ed281d7c), so the record's 344 new bytes are the whole move; both logs
        /// replay headless bit for bit.
        /// Model 144 (w27-pilot-flight 1.14, a leg piece leaves with the energy its leg held, no record change, on ANGLE's 143; was
        /// 0xA2993906BD5F3CE0): 0xA68D4E9C53AB2684 (the headless twin, tools/inputtests; Mono's own run is owed), audited on two temporary edits
        /// (not kept): with ContactSpec.PieceRelease off the records are 0xA2993906BD5F3CE0, the line's own flight, and with the loose
        /// pieces' side records left out of the hash it is 0xDFBCAE3D1495DA5B on and off alike, so the 60 side records of the leg the
        /// flight drops are the whole move, and the drone's steps and events are the line's.</summary>
        const ulong SessionFlightRecords = 0xA68D4E9C53AB2684;

        // FNV-1a 64 over every record block of a log after its header, its kind and its bytes, but the recorder's waits for a full
        // ring (HitchCause.LogFull): these flights run faster than real time, so a loaded machine that holds the flush worker up while
        // 1,100 steps fly (the ring's 4 MiB) logs one, with the ms it took. They are the machine's, not the flight's (FlightReplay
        // leaves them out too).
        static ulong RecordsHash(string path, out LogHeader header, out long steps)
        {
            ulong h = 0xCBF29CE484222325UL;
            steps = 0;
            using (FlightLogReader reader = FlightLogReader.Open(path))
            {
                header = reader.Header;
                while (reader.Next())
                {
                    if (reader.Kind == LogFormat.StepBlock) steps++;
                    if (reader.Kind == LogFormat.EventBlock)
                    {
                        reader.ReadEvent(out LoggedEvent e);
                        if (e.Event.Kind == EventKind.Hitch && e.Event.Index == (byte)HitchCause.LogFull) continue;
                    }
                    h = unchecked((h ^ (byte)reader.Kind) * 0x100000001B3UL);
                    h = unchecked((h ^ (byte)(reader.Kind >> 8)) * 0x100000001B3UL);
                    foreach (byte b in reader.Payload) h = unchecked((h ^ b) * 0x100000001B3UL);
                }
            }
            return h;
        }

        // The records' hash is the flight's, not the machine's: 100 steps logged to a disk that takes 20 ms a write, on a ring of
        // four steps, so the flight waits for room, hash as the same steps logged without a wait.
        [Test]
        public void TheRecordsHashLeavesOutTheWaitsForTheDisk()
        {
            FlightSetup setup = SessionSetup.Build(Inputs(), 0x450F, out _, out _);
            var core = new FlightCore(setup);
            LogHeader header = LogHeader.For(setup, core);
            string quick = Path.Combine(_dir, "quick.flightlog"), slow = Path.Combine(_dir, "slow.flightlog");
            var quickLog = FlightRecorder.Create(quick, header);
            var slowLog = new FlightRecorder(new SlowFile(slow), header, FlightRecorder.MinCapacity);
            StickSample stick = StickSample.Neutral;
            for (int k = 0; k < 100; k++)
            {
                core.Advance(stick);
                quickLog.RecordStep(core.State, stick, core.Trace, core.Events);
                slowLog.RecordStep(core.State, stick, core.Trace, core.Events);
            }
            quickLog.Close();
            slowLog.Close();
            core.Wind.Dispose();
            TestContext.WriteLine("waits for room: " + quickLog.Counts.LogWaits + " and " + slowLog.Counts.LogWaits);
            Assert.That((quickLog.Counts.LogWaits, slowLog.Counts.LogWaits > 0), Is.EqualTo((0L, true)), "only the slow disk's log waited");
            Assert.That(RecordsHash(slow, out _, out long steps), Is.EqualTo(RecordsHash(quick, out _, out _)), "the same records");
            Assert.That(steps, Is.EqualTo(100));
        }

        // A log file on a disk that takes 20 ms a write.
        sealed class SlowFile : FileStream
        {
            public SlowFile(string path) : base(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)
            {
            }

            public override void Write(byte[] array, int offset, int count)
            {
                Thread.Sleep(20);
                base.Write(array, offset, count);
            }
        }

        // ---- Arm and disarm ---------------------------------------------------------------------------------------------

        [Test]
        public void ArmAndDisarmByTheControllersRules()
        {
            Rig rig = Make();
            TestRadio radio = rig.Radio;
            radio.Arm = true; // left on from before the flight
            rig.Session.Start();
            FlightCore core = rig.Session.Core;
            rig.Run(300);
            Assert.That(core.State.Armed, Is.False, "a switch left on does not arm: it must be seen off first");

            radio.Arm = false;
            rig.Run(50);
            radio.Throttle = 0.5;
            radio.Arm = true;
            rig.Run(100);
            Assert.That(core.State.Armed, Is.False, "on with the throttle up: refused");
            radio.Throttle = 0;
            rig.Run(100);
            Assert.That(core.State.Armed, Is.False, "the refusal holds until the switch is off");
            radio.Arm = false;
            rig.Run(50);
            radio.Arm = true;
            rig.Run(100);
            Assert.That(core.State.Armed, Is.True, "off, then on with the throttle down: armed");

            radio.Throttle = 0.3;
            rig.Run(500);
            radio.Throttle = 0;
            rig.Run(200);
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying));
            radio.Arm = false;
            long offAt = rig.Clock.Now;
            rig.Run(100);
            Assert.That(core.State.Armed, Is.False, "off disarms");

            // D-062: a disarm ends nothing. The drone stays under physics, and the switch re-arms it.
            rig.Run(400);
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying), "disarmed, still flying");
            radio.Arm = true;
            rig.Run(100);
            Assert.That(core.State.Armed, Is.True, "on again with the throttle down: re-armed");
            radio.Throttle = 0.3;
            rig.Run(300);
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying));
            long steps = core.State.Step;
            rig.Session.EndFlight(); // the pause's End flight
            Assert.That(rig.Session.End.Kind, Is.EqualTo(FlightEndKind.Pilot));

            // The log keeps the arm, the disarm and the re-arm: each step's state.
            PostFlight p = rig.Session.ReadSummary();
            var changes = new List<(long, bool)>();
            bool armed = false;
            using (FlightLogReader r = FlightLogReader.Open(rig.Session.LogPath))
                while (r.Next())
                {
                    if (r.Kind != LogFormat.StepBlock) continue;
                    r.ReadStep(out LoggedStep step);
                    if (step.State.Armed == armed) continue;
                    armed = step.State.Armed;
                    changes.Add((step.State.Step, armed));
                }
            long offStep = changes.Count > 1 ? changes[1].Item1 : 0;
            long offHostUs = rig.Session.StartUs + (offStep - 1) * FlightCore.StepUs;
            TestContext.WriteLine("switch off at host " + offAt + " us; disarmed at step " + offStep + " (host " + offHostUs + " us, the RC frame's); arm changes " +
                                  string.Join(", ", changes) + "; " + string.Join(" | ", p.Lines()));
            Assert.That(changes.ConvertAll(c => c.Item2), Is.EqualTo(new[] { true, false, true }), "armed, disarmed, re-armed, in the log");
            Assert.That(offHostUs - offAt, Is.InRange(0, 5 * FlightCore.StepUs), "the disarm at the next RC frame");
            Assert.That((p.End.Kind, p.Log.Last.State.Step), Is.EqualTo((FlightEndKind.Pilot, steps)), "the summary's end is the pilot's, at the last step");
            Assert.That(p.Cause(), Is.EqualTo("ended by the pilot"));
        }

        // ---- The failsafe -----------------------------------------------------------------------------------------------

        // D-063: the failsafe ends nothing. The controller disarms (the OSD's DISARMED), the drone stays under physics,
        // and the summary lists the failsafe once the pilot ends the flight.
        [Test]
        public void TheFailsafeDisarmsAndTheFlightGoesOn()
        {
            Rig rig = Make();
            rig.Session.Start();
            rig.ArmCycle();
            rig.Radio.Throttle = 0.3;
            rig.Run(200);
            FlightCore core = rig.Session.Core;
            rig.Radio.Lost = true;
            long lostAt = rig.Clock.Now + FlightCore.StepUs; // the next pass sees it
            for (int ms = 0; ms < 20 && core.State.Armed; ms++) rig.Run(1);
            Assert.That(core.State.Armed, Is.False, "the failsafe disarms");
            // The failsafe sample is in force from the first step at or after the loss; the controller reads the sticks,
            // its arm switch among them, at its 250 Hz RC frame, so it disarms at the next frame: within 4 steps.
            long off = core.State.Step;
            long offHostUs = rig.Session.StartUs + (off - 1) * FlightCore.StepUs;
            Assert.That(offHostUs - lostAt, Is.InRange(0, FlightSession.RcFrameSteps * FlightCore.StepUs - 1), "disarmed at the RC frame after the loss");
            rig.Run(500);
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying), "the failsafe ends nothing");
            Assert.That((core.State.Step, core.State.Armed), Is.EqualTo((off + 500, false)), "disarmed, and stepping on under physics");

            rig.Session.EndFlight(); // the pause's End flight
            Assert.That(rig.Session.End.Kind, Is.EqualTo(FlightEndKind.Pilot));
            PostFlight p = rig.Session.ReadSummary();
            TestContext.WriteLine("lost at host " + lostAt + " us; disarmed at the step at host " + offHostUs + " us; " + string.Join(" | ", p.Lines()));
            Assert.That((p.End.Kind, p.End.Step), Is.EqualTo((FlightEndKind.Pilot, off + 500)));
            Assert.That(p.Log.Failsafes.Count, Is.EqualTo(1));
            Assert.That(p.Log.Failsafes[0].Stick.HostUs, Is.EqualTo(lostAt));
            Assert.That(Disarms(rig.Session.LogPath), Is.EqualTo(new[] { off }), "the log's one disarm");
            Assert.That(p.Incidents.ConvertAll(i => (i.Kind, i.Step)), Is.EqualTo(new[] { (FlightIncidentKind.Failsafe, p.Log.Failsafes[0].State.Step) }));
            Assert.That(p.Cause(), Is.EqualTo("ended by the pilot"));
            Assert.That(p.Lines().FindAll(l => l.StartsWith("failsafe at ")).Count, Is.EqualTo(1), "the summary lists the failsafe");
        }

        [Test]
        public void AfterAFailsafeTheSwitchMustCycle()
        {
            Rig rig = Make();
            rig.Session.Start();
            rig.Run(100);
            rig.Radio.Lost = true;
            rig.Run(10);
            Assert.That(rig.Reader.Connected, Is.False);
            var back = new TestRadio(rig.Clock) { Arm = true }; // plugged back in with the switch on
            rig.Plugged = back;
            rig.Run(300);
            FlightCore core = rig.Session.Core;
            Assert.That(rig.Reader.Connected, Is.True);
            Assert.That(core.State.Armed, Is.False, "the switch on through the loss does not arm");
            Assert.That(rig.Reader.ArmHeld, Is.True);
            back.Arm = false;
            rig.Run(50);
            Assert.That(rig.Reader.ArmHeld, Is.False);
            back.Arm = true;
            rig.Run(50);
            Assert.That(core.State.Armed, Is.True, "cycled: armed");
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying), "a failsafe before arming ends nothing");
        }

        // QA's probes E3a and E3b (interim review, finding 1): armed at throttle 0.3, paused, the cable pulled during the
        // pause; E3b plugs it back in with the switch on 200 ms later, before Resume. Both are the failsafe: in force for
        // the first RC frame after Resume, logged once with the loss's stamp, the drone disarmed and still flying (D-063),
        // and the summary lists it. E3f (finding 8): E3b, paused again 1, 2 or 3 ms after Resume, before that RC frame
        // has run, and resumed 50 ms later.
        [TestCase(false, 0, TestName = "E3a: a radio lost during a pause is the failsafe")]
        [TestCase(true, 0, TestName = "E3b: a radio lost during a pause and plugged back in before Resume is the failsafe")]
        [TestCase(true, 1, TestName = "E3f: E3b paused again 1 ms after Resume is the failsafe")]
        [TestCase(true, 2, TestName = "E3f: E3b paused again 2 ms after Resume is the failsafe")]
        [TestCase(true, 3, TestName = "E3f: E3b paused again 3 ms after Resume is the failsafe")]
        public void ARadioLostDuringAPauseIsTheFailsafe(bool pluggedBackIn, int pausedAgainAfterMs)
        {
            Rig rig = Make(i =>
            {
                ulong seed = 0x0A31;
                i.NewSeed = () => seed++;
                i.Choices = new FlightChoices { Payload = 1.0, Legs = true };
            });
            rig.Session.Start();
            rig.ArmCycle();
            rig.Radio.Throttle = 0.3;
            rig.Run(300);
            rig.Session.Pause();
            long k = rig.Session.Core.State.Step;
            rig.Run(100);
            rig.Radio.Lost = true;
            long lostAt = rig.Clock.Now + FlightCore.StepUs; // the next pass sees it
            rig.Run(100);
            if (pluggedBackIn)
            {
                var back = new TestRadio(rig.Clock) { Arm = true, Throttle = 0.3 };
                rig.Radio = back;
                rig.Plugged = back;
                rig.Run(200);
                Assert.That(rig.Reader.Connected, Is.True, "back before Resume");
            }
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Paused));
            rig.Session.Resume();
            if (pausedAgainAfterMs > 0)
            {
                rig.Run(pausedAgainAfterMs);
                Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying), "the RC frame has not run yet");
                rig.Session.Pause();
                rig.Run(50);
                rig.Session.Resume();
            }
            rig.Run(100);

            Assert.That((rig.Session.State, rig.Session.Core.State.Armed), Is.EqualTo((SessionState.Flying, false)), "disarmed, still flying");
            rig.Session.EndFlight();
            List<long> off = Disarms(rig.Session.LogPath);
            Assert.That(off.Count, Is.EqualTo(1), "one disarm");
            Assert.That(off[0] - k, Is.InRange(1, FlightSession.RcFrameSteps), "disarmed at the first RC frame after Resume");

            PostFlight p = rig.Session.ReadSummary();
            TestContext.WriteLine((pausedAgainAfterMs > 0 ? "E3f " + pausedAgainAfterMs + " ms" : pluggedBackIn ? "E3b" : "E3a") + ": paused after step " + k + ", lost at host " + lostAt + " us; disarmed at step " + off[0] + "; " + string.Join(" | ", p.Lines()));
            Assert.That(p.End.Kind, Is.EqualTo(FlightEndKind.Pilot));
            Assert.That(p.Log.Failsafes.Count, Is.EqualTo(1));
            Assert.That((p.Log.Failsafes[0].State.Step, p.Log.Failsafes[0].Stick.HostUs), Is.EqualTo((k + 1, lostAt)), "logged at the first step after Resume, with the loss's stamp");
            Assert.That(p.Log.Events.FindAll(e => e.Event.Kind == EventKind.Hitch && e.Event.Index == (byte)HitchCause.Pause).Count,
                Is.EqualTo(pausedAgainAfterMs > 0 ? 2 : 1), "each pause logged");
            Assert.That(p.Cause(), Is.EqualTo("ended by the pilot"));
            Assert.That(p.Lines().FindAll(l => l.StartsWith("failsafe at ")).Count, Is.EqualTo(1), "the summary lists the failsafe");

            ReplayResult replay;
            using (FileStream f = File.OpenRead(rig.Session.LogPath))
                replay = FlightReplay.Run(f, id => id == "floor" ? FlightWorld.Floor() : null, _spec.ContentHash, materialsHash: _materialsHash);
            TestContext.WriteLine("replay: " + replay.Outcome + ", " + replay.Steps + " steps " + replay.Message);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
        }

        // QA's probe Q2 (review, finding 14): armed at throttle 0.3, paused, the cable pulled, then Restart or End flight,
        // after the paused frames drained the loss or in the frame it came. Neither throws, and the loss is the failsafe:
        // the first RC frame after the pause runs before the end with the loss in force, so the log has it with its stamp
        // and the drone's disarm, and the summary lists it. Restart without the radio leaves the session Ended; the next
        // flight starts once the radio is back, with the switch to cycle again.
        [TestCase(true, true, TestName = "Q2: Restart after a radio lost during a pause logs the failsafe and waits for the radio")]
        [TestCase(false, true, TestName = "Q2: End flight after a radio lost during a pause logs the failsafe")]
        [TestCase(false, false, TestName = "Q2: End flight in the frame the radio is lost during a pause logs the failsafe")]
        public void EndingAPauseThatLostTheRadioIsTheFailsafe(bool restart, bool drained)
        {
            Rig rig = Make(i => i.Choices = new FlightChoices { Payload = 1.0, Legs = true });
            rig.Session.Start();
            rig.ArmCycle();
            rig.Radio.Throttle = 0.3;
            rig.Run(300);
            rig.Session.Pause();
            long k = rig.Session.Core.State.Step;
            rig.Run(100);
            rig.Radio.Lost = true;
            long lostAt;
            if (drained)
            {
                lostAt = rig.Clock.Now + FlightCore.StepUs; // the next pass sees it
                rig.Run(100);
            }
            else
            {
                rig.Clock.Now += FlightCore.StepUs; // the input thread's pass, and no frame since
                lostAt = rig.Clock.Now;
                rig.Plugged = null;
                rig.Reader.Pump(0);
            }
            Assert.That(rig.Reader.Connected, Is.False, "the cable is out");
            ulong seed = rig.Session.Seed;
            string log = rig.Session.LogPath;
            Double3 first = rig.Session.Setup.StartPosition;
            if (restart) Assert.That(rig.Session.Restart(), Is.False, "no radio: the new flight waits for it");
            else rig.Session.EndFlight();

            Assert.That((rig.Session.State, rig.Session.Flights), Is.EqualTo((SessionState.Ended, 1)));
            Assert.That(rig.Session.End.Kind, Is.EqualTo(FlightEndKind.Pilot));
            List<long> off = Disarms(log);
            Assert.That(off.Count, Is.EqualTo(1), "one disarm");
            Assert.That(off[0] - k, Is.InRange(1, FlightSession.RcFrameSteps), "disarmed at the first RC frame after the pause");
            PostFlight p = rig.Session.ReadSummary();
            TestContext.WriteLine("Q2 " + (restart ? "Restart" : "End flight") + (drained ? "" : " in the loss's frame") + ": paused after step " + k + ", lost at host " + lostAt
                                  + " us; disarmed at step " + off[0] + ", end at step " + rig.Session.End.Step + "; " + string.Join(" | ", p.Lines()));
            Assert.That((p.End.Kind, p.End.Step), Is.EqualTo((FlightEndKind.Pilot, rig.Session.End.Step)));
            Assert.That(p.Log.Failsafes.Count, Is.EqualTo(1));
            Assert.That((p.Log.Failsafes[0].State.Step, p.Log.Failsafes[0].Stick.HostUs), Is.EqualTo((k + 1, lostAt)), "logged at the first step after the pause, with the loss's stamp");
            List<LoggedEvent> after = p.Log.Events.FindAll(e => e.Event.Kind == EventKind.Hitch && e.Step > k);
            Assert.That(after.ConvertAll(e => ((HitchCause)e.Event.Index, e.Step)), Is.EqualTo(new[] { (HitchCause.Pause, k + 1) }), "the pause logged, and no late pass");
            Assert.That(p.Lines().FindAll(l => l.StartsWith("failsafe at ")).Count, Is.EqualTo(1), "the summary lists the failsafe");
            ReplayResult replay;
            using (FileStream f = File.OpenRead(log))
                replay = FlightReplay.Run(f, id => id == "floor" ? FlightWorld.Floor() : null, _spec.ContentHash, materialsHash: _materialsHash);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
            if (!restart) return;

            var back = new TestRadio(rig.Clock) { Arm = true, Throttle = 0.3 };
            rig.Radio = back;
            rig.Plugged = back;
            for (int i = 0; i < 100 && !rig.Reader.Connected; i++) rig.Run(1);
            Assert.That(rig.Reader.Connected, Is.True, "back");
            rig.Session.Start(); // the host's, once the radio is in
            Assert.That((rig.Session.State, rig.Session.Flights), Is.EqualTo((SessionState.Flying, 2)));
            Assert.That(rig.Session.Seed, Is.Not.EqualTo(seed), "a new seed");
            Assert.That(rig.Session.LogPath, Is.Not.EqualTo(log), "a new log");
            Assert.That(rig.Session.Setup.StartPosition, Is.EqualTo(first), "from the start point");
            rig.Run(50);
            Assert.That(rig.Session.Core.State.Armed, Is.False, "the new flight needs the switch cycled");
        }

        // ---- Pause and restart ------------------------------------------------------------------------------------------

        [Test]
        public void PauseStopsTheStepsAndRestartIsANewFlight()
        {
            Rig rig = Make();
            rig.Session.Start();
            rig.ArmCycle();
            rig.Radio.Throttle = 0.3;
            rig.Run(300);
            FlightCore core = rig.Session.Core;
            long k = core.State.Step;
            rig.Session.Pause();
            rig.Run(2000);
            Assert.That(core.State.Step, Is.EqualTo(k), "no step while paused");
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Paused));
            rig.Session.Resume();
            rig.Run(300);
            Assert.That(core.State.Step, Is.EqualTo(k + 300), "stepping again, one a ms");
            Assert.That(rig.Session.PausedUs, Is.EqualTo(2000000));
            Double3 first = rig.Session.Setup.StartPosition;
            ulong seed = rig.Session.Seed;
            string log = rig.Session.LogPath;

            Assert.That(rig.Session.Restart(), Is.True, "the radio is in: the new flight starts at once");
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying));
            Assert.That(rig.Session.Flights, Is.EqualTo(2));
            Assert.That(rig.Session.Seed, Is.Not.EqualTo(seed), "a new seed");
            Assert.That(rig.Session.LogPath, Is.Not.EqualTo(log), "a new log");
            Assert.That(rig.Session.Setup.StartPosition, Is.EqualTo(first), "from the start point");
            Assert.That(rig.Session.Core.State.Step, Is.EqualTo(0));
            rig.Run(50);
            Assert.That(rig.Session.Core.State.Armed, Is.False, "the new flight needs the switch cycled too");

            // The first flight's log: complete, the pause in it, and every step's stick no later than its moved host time.
            FlightSummary s = FlightSummary.Read(log);
            Assert.That(s.Complete, s.CutReason);
            Assert.That(s.End.SticksDropped, Is.EqualTo(0), "the paused frames drained the radio's reports");
            LoggedEvent pause = s.Events.Find(e => e.Event.Kind == EventKind.Hitch && e.Event.Index == (byte)HitchCause.Pause);
            Assert.That(pause.Event.Kind, Is.EqualTo(EventKind.Hitch), "the pause is logged");
            Assert.That((pause.Step, pause.Event.B), Is.EqualTo((k + 1, 2000000.0)));
            TestContext.WriteLine("t = " + (pause.Step * FlightCore.Dt).ToString("0.000") + " s: " + s.Describe(pause.Event));
            using (FlightLogReader r = FlightLogReader.Open(log))
                while (r.Next())
                {
                    if (r.Kind != LogFormat.StepBlock) continue;
                    r.ReadStep(out LoggedStep step);
                    long index = step.State.Step - 1;
                    long hostUs = s.Header.StartHostUs + index * FlightCore.StepUs + (index >= k ? 2000000 : 0);
                    if (index < 30) continue; // before the radio's first report the stick is the neutral one
                    Assert.That(step.Stick.HostUs, Is.InRange(hostUs - 3 * FlightCore.StepUs, hostUs), "step " + index + "'s stick");
                }
            Assert.That(PostFlight.Read(log).End.Kind, Is.EqualTo(FlightEndKind.Pilot));
        }

        // p7h-step-budget 1.1, "A flight reports its step times", in the player: each flight's steps are timed across its pause,
        // and Restart's new flight starts afresh. Ended tells the host (its Player.log line) once a flight has ended, with that
        // flight's numbers, which its log's end record carries, and the log replays bit for bit. The test clock stands still
        // while a step runs, so each step takes 0 µs here; FlightLogTests.AFlightReportsItsStepTimes checks the times.
        [Test]
        public void EachFlightReportsItsStepTimes()
        {
            Rig rig = Make();
            var ended = new List<(int flight, long steps, StepTimeSummary times, string log)>();
            rig.Session.Ended = () => ended.Add((rig.Session.Flights, rig.Session.Core.State.Step, rig.Session.StepTimes.Summary(), rig.Session.LogPath));
            rig.Session.Start();
            rig.ArmCycle();
            rig.Radio.Throttle = 0.3;
            rig.Run(300);
            rig.Session.Pause();
            rig.Run(100);
            rig.Session.Resume();
            rig.Run(200);
            Assert.That(ended, Is.Empty, "no flight has ended yet");
            Assert.That(rig.Session.Restart(), Is.True);
            Assert.That(ended.Count, Is.EqualTo(1), "the first flight ended before the second began");
            rig.Run(50);
            rig.Session.EndFlight();

            Assert.That(ended.Count, Is.EqualTo(2), "one call a flight");
            Assert.That(ended[0].steps, Is.GreaterThan(500));
            for (int n = 0; n < ended.Count; n++)
            {
                (int flight, long steps, StepTimeSummary times, string log) = ended[n];
                TestContext.WriteLine("flight " + flight + " step times: " + times);
                Assert.That(flight, Is.EqualTo(n + 1));
                Assert.That(times.Count, Is.EqualTo(steps), "flight " + flight + ": each of its steps timed once, across the pause");
                FlightSummary s = FlightSummary.Read(log);
                Assert.That(s.Complete, s.CutReason);
                Assert.That(s.End.Times, Is.EqualTo(times), "flight " + flight + ": the end record carries the line's numbers");
                ReplayResult replay;
                using (FileStream f = File.OpenRead(log))
                    replay = FlightReplay.Run(f, id => id == "floor" ? FlightWorld.Floor() : null, _spec.ContentHash, materialsHash: _materialsHash);
                Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
            }
        }

        // D-078: R restarts a flight in the air, not paused, at once: the same setup and the same start point (the second
        // of two), a new seed and log, step 0 at rest where the first began; the first ended by the pilot.
        [Test]
        public void RestartInTheAirIsTheSameSetupFromTheSameStart()
        {
            var second = new StartPoint { Name = "second", X = 3, Z = -2, Yaw = 1 };
            Rig rig = Make(i =>
            {
                i.StartPoints = new[] { StartPoint.Origin, second };
                i.Choices = new FlightChoices { Payload = 1.3, Legs = false, TimeOfDay = 6.5, Wind = WindLevel.Windy, Rain = Rain.Rain, StartPoint = "second" };
            });
            rig.Session.Start();
            rig.ArmToIdle();
            rig.Radio.Throttle = 0.75;
            rig.Run(500);
            FlightSetup first = rig.Session.Setup;
            ulong seed = rig.Session.Seed;
            string log = rig.Session.LogPath;
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying));
            Assert.That(rig.Session.Core.State.Position.Y - first.StartPosition.Y, Is.GreaterThan(0.05), "in the air");

            Assert.That(rig.Session.Restart(), Is.True, "the radio is in: the new flight starts at once");
            Assert.That((rig.Session.State, rig.Session.Flights), Is.EqualTo((SessionState.Flying, 2)));
            Assert.That(rig.Session.Seed, Is.Not.EqualTo(seed), "a new seed");
            Assert.That(rig.Session.LogPath, Is.Not.EqualTo(log), "a new log");
            Assert.That(rig.Session.StartPoint.Name, Is.EqualTo("second"), "the same start point");
            FlightChoices c = rig.Session.Choices;
            Assert.That((c.Payload, c.Legs, c.TimeOfDay, c.Wind, c.Rain, c.StartPoint), Is.EqualTo((1.3, false, 6.5, WindLevel.Windy, Rain.Rain, "second")), "the same setup");
            Assert.That((rig.Session.Loadout.Payload, rig.Session.Loadout.Legs), Is.EqualTo((1.3, false)));
            Assert.That(rig.Session.Setup.StartPosition, Is.EqualTo(first.StartPosition), "at rest where the first began");
            Assert.That(rig.Session.Setup.StartAttitude, Is.EqualTo(first.StartAttitude));
            Assert.That(rig.Session.Setup.RuntimeObjects.Length, Is.EqualTo(1), "on its launch stand again: the legs are off");
            Assert.That(rig.Session.Core.State.Step, Is.EqualTo(0));
            Assert.That(PostFlight.Read(log).End.Kind, Is.EqualTo(FlightEndKind.Pilot), "the first flight ended by the pilot");
        }

        // R (D-078) and the pause's Restart are a new flight: its line is laid again from the start, the coil full and the
        // trail the launch's, as the drone stands again at its start; the first flight's line had paid out as it flew.
        [Test]
        public void RestartLaysTheLineAgain()
        {
            Rig rig = Make(i =>
            {
                i.Surfaces = _surfaces;
                i.Tether = _tether;
                i.Choices = new FlightChoices { Legs = true, Wind = WindLevel.Calm };
            });
            rig.Session.Start();
            FiberLine first = rig.Session.Core.Tether;
            int laid = first.TrailCount;
            double coil = first.CoilLineAtStart;
            rig.ArmCycle();
            rig.Radio.Throttle = 0.75;
            rig.Radio.Pitch = 0.3;
            rig.Run(1500);
            double paid = first.PaidOut;
            PoseFrame flown = rig.Session.Poses.Read().Current;
            TestContext.WriteLine("the first flight: " + paid.ToString("0.00") + " m paid out, the trail " + first.TrailCount + " points (" + laid + " laid), "
                + flown.FiberNodeCount + " nodes, at " + flown.Position.Y.ToString("0.0") + " m");
            Assert.That(paid, Is.GreaterThan(1), "the first flight paid line out");
            Assert.That(flown.FiberPaidOut, Is.EqualTo(paid), "the pose publishes it");

            Assert.That(rig.Session.Restart(), Is.True);
            FiberLine second = rig.Session.Core.Tether;
            Assert.That(second, Is.Not.SameAs(first), "a new line");
            Assert.That((second.PaidOut, second.TrailCount, second.CoilLineAtStart), Is.EqualTo((0.0, laid, coil)), "laid again from the start, the coil full");
            PoseFrame start = rig.Session.Poses.Read().Current;
            Assert.That((start.Step, start.FiberPaidOut, start.FiberTrailCount), Is.EqualTo((0L, 0.0, laid)), "the new flight's first pose");
            rig.Session.Dispose();
        }

        // ---- R in every state (D-087) -----------------------------------------------------------------------------------

        // A flight whose fiber breaks in the air: the coil holds 1.45 m of line (its empty spool's mass set 0.1 g under the
        // coil part's, a test's coil), so the climb at 0.7, then 0.45 from 1 s, pulls the line taut from the launch and it
        // parts in its free span about 1.15 s up. Betaflight's failsafe then declares the signal lost 0.1 s on, flies
        // stage 1 from 0.4 s and DROP disarms at 1.5 s; the drone falls onto the floor and crashes.
        Rig Breaking() => Make(i =>
        {
            i.Surfaces = _surfaces;
            i.Tether = _tether;
            i.Choices = new FlightChoices { Legs = true, Wind = WindLevel.Calm };
            i.Adjust = s => s.TetherSpoolMass = s.Mass.Part(s.TetherCoilPart).Mass - 1e-4;
        });

        // The breaking flight's sticks from the arm, a ms at a time, until done holds (or 6 s); the events seen on the way.
        static List<FlightEvent> FlyUntil(Rig rig, Func<FlightCore, List<FlightEvent>, bool> done)
        {
            var seen = new List<FlightEvent>();
            FlightCore core = rig.Session.Core;
            for (int ms = 0; ms < 6000 && !done(core, seen); ms++)
            {
                // Since model 121 (the three-blade plant) model 119's 0.7 / 0.45 times 0.85, the new hover's share of the old: at 0.7
                // its lift-off is so sharp that design 26's lift-off cut parts the line at the hole's edge before the span runs out.
                rig.Radio.Throttle = ms < 1000 ? 0.6 : 0.38;
                rig.Run(1);
                for (int e = 0; e < core.Events.Count; e++)
                    if (core.Events[e].Kind == EventKind.TetherBreak || core.Events[e].Kind == EventKind.Failsafe || core.Events[e].Kind == EventKind.Crash)
                        seen.Add(core.Events[e]);
            }
            Assert.That(done(core, seen), "the state was reached");
            return seen;
        }

        static bool Stage(List<FlightEvent> seen, FailsafeStage stage) => seen.Exists(e => e.Kind == EventKind.Failsafe && e.Index == (byte)stage);

        // D-087, the pilot: "sometimes R doesn't restart the race RIGHT AWAY". R (the session's Restart, which FlightScene's R
        // calls in every state) ends the flight by the pilot and starts the next at once, in the same call, whatever state the
        // last was in: flying, paused, its fiber just broken, at each failsafe stage, disarmed by the drop, crashed, or ended
        // with its summary up. The new flight is a new FlightCore at step 0: the line whole and laid again, the link intact, the
        // failsafe cleared, its props whole and its legs intact, disarmed, from the same setup and start; the last flight's
        // log is complete and ended by the pilot.
        [TestCase("flying, the line whole")]
        [TestCase("paused, the line whole")]
        [TestCase("the fiber just broken")]
        [TestCase("the signal lost")]
        [TestCase("failsafe stage 1")]
        [TestCase("paused at failsafe stage 1")]
        [TestCase("disarmed by the drop")]
        [TestCase("crashed after the drop")]
        [TestCase("ended, the summary up")]
        public void RRestartsAtOnceInEveryState(string state)
        {
            Rig rig = Breaking();
            rig.Session.Start();
            rig.ArmToIdle();
            FlightSetup first = rig.Session.Setup;
            FlightCore old = rig.Session.Core;
            string log = rig.Session.LogPath;
            long armedAt = old.State.Step;
            List<FlightEvent> seen;
            switch (state)
            {
                case "flying, the line whole":
                case "paused, the line whole":
                    seen = FlyUntil(rig, (c, _) => c.State.Step >= armedAt + 500);
                    Assert.That(old.State.Position.Y - first.StartPosition.Y, Is.GreaterThan(0.1), "in the air");
                    break;
                case "the fiber just broken":
                    seen = FlyUntil(rig, (c, s) => c.Tether.Broken && c.State.Step >= c.Tether.BrokenAt + 20);
                    break;
                case "the signal lost": seen = FlyUntil(rig, (c, s) => Stage(s, FailsafeStage.SignalLost)); break;
                case "failsafe stage 1":
                case "paused at failsafe stage 1":
                    seen = FlyUntil(rig, (c, s) => Stage(s, FailsafeStage.Stage1));
                    break;
                case "disarmed by the drop":
                    seen = FlyUntil(rig, (c, s) => Stage(s, FailsafeStage.Disarmed) && !c.State.Armed); // the controller reads it at its RC frame
                    Assert.That((old.State.Armed, old.State.Crashed), Is.EqualTo((false, false)), "disarmed, falling");
                    break;
                default:
                    seen = FlyUntil(rig, (c, s) => s.Exists(e => e.Kind == EventKind.Crash) && Stage(s, FailsafeStage.Disarmed));
                    rig.Run(200);
                    break;
            }
            if (state.StartsWith("paused")) rig.Session.Pause();
            if (state.StartsWith("ended")) rig.Session.EndFlight();
            bool broke = old.Tether.Broken;
            Assert.That(broke, Is.EqualTo(!state.EndsWith("the line whole")), "the line as the state has it");
            Assert.That(rig.Session.State, Is.EqualTo(state.StartsWith("paused") ? SessionState.Paused : state.StartsWith("ended") ? SessionState.Ended : SessionState.Flying));
            TestContext.WriteLine(state + ": R at step " + old.State.Step + ", " + (old.State.Position.Y - first.StartPosition.Y).ToString("0.00") + " m up, armed " + old.State.Armed
                + "; " + string.Join(", ", seen.ConvertAll(e => e.Kind + (e.Kind == EventKind.Failsafe ? " " + (FailsafeStage)e.Index : ""))));

            Assert.That(rig.Session.Restart(), Is.True, "R: the next flight starts at once");
            FlightCore core = rig.Session.Core;
            Assert.That((rig.Session.State, rig.Session.Flights, core.State.Step), Is.EqualTo((SessionState.Flying, 2, 0L)), "a new flight at its step 0, in the same call");
            Assert.That(core, Is.Not.SameAs(old), "a new FlightCore");
            ref readonly PosePair pair = ref rig.Session.Poses.Read();
            Assert.That((pair.Current.Step, pair.StartUs), Is.EqualTo((0L, rig.Session.StartUs)), "its first pose is published");
            Assert.That(pair.Signals.LinkState, Is.EqualTo(LinkState.Intact), "the link intact");
            Assert.That(core.Failsafe, Is.Not.Null, "the line's failsafe");
            Assert.That(core.Failsafe.Active, Is.False, "the failsafe cleared");
            Assert.That((core.Tether.Broken, core.Tether.PaidOut), Is.EqualTo((false, 0.0)), "the line whole, laid again from the start");
            Assert.That(Whole(core), "whole props");
            for (int c = 0; c < 4; c++)
                Assert.That((core.Contacts.Legs.Flags(c), core.Contacts.Corner(c)), Is.EqualTo((LegFlags.None, CornerState.None)), "leg " + c + " intact");
            Assert.That((core.State.Armed, core.State.Crashed), Is.EqualTo((false, false)), "disarmed, no crash");
            FlightChoices c0 = rig.Session.Choices;
            Assert.That((c0.Legs, c0.Wind, rig.Session.StartPoint.Name), Is.EqualTo((true, WindLevel.Calm, StartPoint.Origin.Name)), "the same setup and start");
            Assert.That((rig.Session.Setup.StartPosition, rig.Session.Setup.StartAttitude), Is.EqualTo((first.StartPosition, first.StartAttitude)), "at rest where the last began");

            PostFlight last = PostFlight.Read(log);
            Assert.That((last.Log.Complete, last.End.Kind), Is.EqualTo((true, FlightEndKind.Pilot)), "the last flight ended by the pilot");
            Assert.That(last.Incidents.Exists(i => i.Kind == FlightIncidentKind.FiberBreak), Is.EqualTo(broke), "its summary has the break it met");

            rig.Run(100);
            ref readonly PosePair later = ref rig.Session.Poses.Read();
            Assert.That((rig.Session.State, core.Failsafe.Active, core.Tether.Broken, later.Signals.LinkState), Is.EqualTo((SessionState.Flying, false, false, LinkState.Intact)),
                "the new flight flies on its whole line");
            Assert.That(later.Current.Step, Is.GreaterThan(50));
            rig.Session.Dispose();
        }

        // D-087: the flight thread may run behind real time (a loaded host, the step's cost in the house: 1.3–4.7 ms a step in
        // the model-79 player). The lag cap (p7h-step-budget 2.1) leaves a pass at most 20 ms owed, so at most 21 steps due,
        // but each may take ms. R must not wait for that pass: the scheduler stops between steps. Here the host is 10 s ahead
        // of the flight's step 0, so the scheduler drops all but 20 ms and its pass has 21 steps due, and each read of the
        // clock takes 5 ms, so each step (three reads) takes about 15 ms and the pass about 0.3 s. R comes once the pass has
        // begun and the restart returns with the last flight cut at a step before the pass's end, its log complete to it.
        [Test]
        public void RDoesNotWaitForTheFlightThreadsCatchUp()
        {
            var clock = new ManualClock { Now = 1000000 };
            SessionInputs inputs = Inputs();
            inputs.Clock = clock;
            inputs.Threaded = true;
            inputs.KeyboardAllowed = true;
            inputs.Surfaces = _surfaces;
            inputs.Tether = _tether;
            using (var session = new FlightSession(inputs))
            {
                session.Start();
                FlightCore old = session.Core;
                string log = session.LogPath;
                long due = FlightScheduler.MaxOwedUs / FlightCore.StepUs + 1; // step 0, 20 ms late after the drop, and the 20 after it
                clock.ReadMs = 5;
                clock.Now = session.StartUs + 10000000;
                var wait = System.Diagnostics.Stopwatch.StartNew();
                while (session.Poses.LatestStep < 1 && wait.ElapsedMilliseconds < 10000) Thread.Sleep(1); // the thread's pass has begun
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Assert.That(session.Restart(), Is.True);
                watch.Stop();
                long ran = old.State.Step;
                FlightSummary s = FlightSummary.Read(log);
                LoggedEvent pass = s.Events.Find(e => e.Event.Kind == EventKind.Hitch && e.Event.Index == (byte)HitchCause.Late);
                TestContext.WriteLine("R after the capped catch-up's first step: the last flight stopped at step " + ran + " of " + pass.Event.A + " due, the restart took "
                    + watch.ElapsedMilliseconds + " ms; its log " + s.Steps + " steps, complete " + s.Complete);
                Assert.That(pass.Event.A, Is.EqualTo(due), "the pass the cap left");
                Assert.That(ran, Is.InRange(1, due - 1), "the catch-up was cut at a step, not run to its end");
                Assert.That((s.Complete, s.Steps), Is.EqualTo((true, ran)), "the log complete to that step");
                Assert.That((session.State, session.Flights, session.Core.State.Step), Is.EqualTo((SessionState.Flying, 2, 0L)));
            }
        }

        // w24-flight-fixes 1.7, the spec's "A tap restarts from the summary": the flight's profile's restart switch is read
        // by the input thread on every report, through the summary too. With the summary up, a 100 ms tap on channel 6 is one
        // flip, which the next frame (one each 16 ms, taking the count through RestartRule as FlightScene does) turns into one
        // new flight, and no more; a profile without a restart switch never restarts from the radio.
        [TestCase(true)]
        [TestCase(false)]
        public void ATapRestartsFromTheSummary(bool bound)
        {
            Rig rig = Make(i => i.Calibration = Tx12Profile(bound));
            var rule = new RestartRule();
            int frame = 0, restarts = 0;
            void Pass(int ms)
            {
                for (int i = 0; i < ms; i++)
                {
                    rig.Clock.Now += FlightCore.StepUs;
                    rig.Reader.Pump(0);
                    rig.Session.Tick();
                    if (rig.Clock.Now % 16000 != 0) continue;
                    frame++;
                    if (rule.Flipped(rig.Reader.RestartFlips, false) && rule.Take(frame))
                    {
                        rig.Session.Restart();
                        restarts++;
                    }
                }
            }

            rig.Session.Start();
            Assert.That(rig.Reader.RestartSwitch?.Control ?? ArmControl.None, Is.EqualTo(bound ? ArmControl.Axis : ArmControl.None), "the profile's switch");
            Pass(300);
            rig.Session.EndFlight();
            Pass(300);
            Assert.That((rig.Session.State, restarts), Is.EqualTo((SessionState.Ended, 0)), "the summary up");
            long flips = rig.Reader.RestartFlips;
            rig.Radio.Restart = true;
            Pass(100);
            rig.Radio.Restart = false;
            Pass(500);
            TestContext.WriteLine((bound ? "bound" : "unbound") + ": " + (rig.Reader.RestartFlips - flips) + " flips, " + restarts + " restarts, flight " + rig.Session.Flights);
            Assert.That((rig.Reader.RestartFlips - flips, restarts, rig.Session.Flights, rig.Session.State),
                Is.EqualTo(bound ? (1L, 1, 2, SessionState.Flying) : (0L, 0, 1, SessionState.Ended)));
            rig.Session.Dispose();
        }

        // w24-flight-fixes 1.7: a start that throws (the w23 fiber launch's; here the setup's Adjust) leaves the last flight as
        // it was: Ended by the pilot, with its seed, log and summary. Starting told each start's seed before its flight was
        // built, the failed one's too, so the host logs it. The next Restart starts a flight.
        [Test]
        public void AStartThatThrowsLeavesTheLastFlightAndTellsItsSeed()
        {
            int builds = 0;
            Rig rig = Make(i => i.Adjust = s =>
            {
                if (++builds == 2) throw new InvalidOperationException("material coordinates must rise");
            });
            var seeds = new List<ulong>();
            rig.Session.Starting = seeds.Add;
            rig.Session.Start();
            rig.Run(100);
            ulong seed = rig.Session.Seed;
            string log = rig.Session.LogPath;

            var e = Assert.Throws<InvalidOperationException>(() => rig.Session.Restart());
            Assert.That(e.Message, Is.EqualTo("material coordinates must rise"));
            Assert.That(seeds.Count, Is.EqualTo(2), "each start's seed, the failed one's too");
            Assert.That(seeds[0], Is.EqualTo(seed));
            Assert.That(seeds[1], Is.Not.EqualTo(seed), "the failed start's own seed");
            Assert.That((rig.Session.State, rig.Session.Flights, rig.Session.Seed, rig.Session.LogPath, rig.Session.End.Kind),
                Is.EqualTo((SessionState.Ended, 1, seed, log, FlightEndKind.Pilot)), "the last flight, ended by the pilot, as it was");
            Assert.That(rig.Reader.Inbox, Is.Null, "no flight reads the radio");
            PostFlight summary = rig.Session.ReadSummary();
            Assert.That((summary.Log.Complete, summary.End.Kind), Is.EqualTo((true, FlightEndKind.Pilot)), "its summary reads");

            Assert.That(rig.Session.Restart(), Is.True, "the next Restart starts");
            Assert.That(seeds.Count, Is.EqualTo(3));
            Assert.That((rig.Session.State, rig.Session.Flights, rig.Session.Seed), Is.EqualTo((SessionState.Flying, 2, seeds[2])));
            rig.Run(50);
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying));
            rig.Session.Dispose();
        }

        // w25-async-start: the app builds each flight off the scene's thread (BeginStart, FinishStart), and that is the same
        // flight bit for bit: AFlightIsTheSameInUnityAndHeadless's Windy flight over the test range, its wake grid built anew
        // each time (the kept grid forgotten), has the same records built on a worker as built by Start on this thread.
        [Test]
        public void AFlightBuiltOffTheFrameIsTheSameFlight()
        {
            FlightWorldChoice range = FlightWorlds.TestRange(RepositoryRoot());
            int scene = Environment.CurrentManagedThreadId;
            ulong Flown(bool offTheFrame, out int builtOn)
            {
                int on = -1;
                WakeGridCache.Clear();
                Rig rig = Make(i =>
                {
                    range.ApplyTo(i);
                    i.Surfaces = _surfaces;
                    i.Tether = _tether;
                    i.Choices = new FlightChoices { Legs = true, Payload = 1.0, Wind = WindLevel.Windy };
                    i.NewSeed = () => 0x450F;
                    i.Adjust = s => on = Environment.CurrentManagedThreadId;
                });
                if (offTheFrame)
                {
                    rig.Session.BeginStart();
                    Assert.That((rig.Session.State, rig.Session.Flights, rig.Session.Core), Is.EqualTo((SessionState.Starting, 0, (FlightCore)null)), "Starting, no flight yet");
                    Handover(rig.Session);
                }
                else rig.Session.Start();
                Assert.That((rig.Session.State, rig.Session.Flights, rig.Session.Core.State.Step), Is.EqualTo((SessionState.Flying, 1, 0L)));
                rig.ArmCycle();
                for (int ms = 0; ms < 3000; ms += 10)
                {
                    rig.Radio.Throttle = ms < 600 ? 0.62 : ms < 1400 ? 0.53 : ms < 2200 ? 0.5 : 0.42;
                    rig.Radio.Pitch = ms >= 600 && ms < 1000 ? 0.25 : ms >= 1400 && ms < 1800 ? -0.25 : 0;
                    rig.Run(10);
                }
                rig.Session.EndFlight();
                ulong records = RecordsHash(rig.Session.LogPath, out _, out long steps);
                TestContext.WriteLine((offTheFrame ? "built off the frame" : "built by Start") + ": " + steps + " steps, records 0x" + records.ToString("X16"));
                rig.Session.Dispose();
                builtOn = on;
                return records;
            }

            ulong start = Flown(false, out int startOn);
            ulong offFrame = Flown(true, out int workerOn);
            Assert.That(startOn, Is.EqualTo(scene), "Start builds on its caller's thread");
            Assert.That(workerOn, Is.Not.EqualTo(scene), "BeginStart builds on a worker");
            Assert.That(offFrame, Is.EqualTo(start), "the same flight, bit for bit");
        }

        // w25-async-start: R while the next flight builds builds no second one (BeginRestart and BeginStart do nothing, Start
        // and Restart throw), the last flight ended by the pilot as R came and its values kept until the hand-over; the next
        // flies once, on the radio. A session disposed while Starting flies nothing, whatever its build does after.
        [Test]
        public void ASecondRWhileStartingBuildsNoSecondFlight()
        {
            using (var gate = new ManualResetEventSlim(false))
            {
                int builds = 0, builtOn = -1;
                Rig rig = Make(i => i.Adjust = s =>
                {
                    if (Interlocked.Increment(ref builds) == 1) return; // Start's, on this thread
                    builtOn = Environment.CurrentManagedThreadId;
                    gate.Wait();
                });
                var seeds = new List<ulong>();
                rig.Session.Starting = seeds.Add;
                rig.Session.Start();
                rig.ArmCycle();
                rig.Run(100);
                ulong seed = rig.Session.Seed;
                string log = rig.Session.LogPath;
                FlightCore old = rig.Session.Core;

                Assert.That(rig.Session.BeginRestart(), Is.True, "R: the next flight begins");
                Assert.That((rig.Session.State, rig.Session.Flights, rig.Session.Seed, rig.Session.LogPath, rig.Session.Core),
                    Is.EqualTo((SessionState.Starting, 1, seed, log, old)), "Starting, the last flight's values kept");
                Assert.That(rig.Session.End.Kind, Is.EqualTo(FlightEndKind.Pilot), "the last flight ended by the pilot");
                Assert.That(PostFlight.Read(log).Log.Complete, "its log closed");
                Assert.That(rig.Reader.Inbox, Is.Null, "no flight reads the radio while the next builds");

                Assert.That(rig.Session.BeginRestart(), Is.True, "a second R: the start under way is the next flight");
                rig.Session.BeginStart();
                Assert.Throws<InvalidOperationException>(() => rig.Session.Restart());
                Assert.Throws<InvalidOperationException>(() => rig.Session.Start());
                rig.Run(50); // the frames tick on
                Assert.That(rig.Session.FinishStart(), Is.False, "still building");
                Assert.That((Volatile.Read(ref builds), seeds.Count, rig.Session.State), Is.EqualTo((2, 2, SessionState.Starting)), "one build, one seed told");

                gate.Set();
                Handover(rig.Session);
                Assert.That(builtOn, Is.Not.EqualTo(Environment.CurrentManagedThreadId), "built on a worker");
                Assert.That((rig.Session.State, rig.Session.Flights, rig.Session.Seed, rig.Session.Core.State.Step), Is.EqualTo((SessionState.Flying, 2, seeds[1], 0L)));
                Assert.That(rig.Session.LogPath, Is.Not.EqualTo(log), "a new log");
                Assert.That(rig.Reader.Inbox, Is.Not.Null, "the new flight reads the radio");
                rig.Run(50);
                Assert.That((rig.Session.State, Volatile.Read(ref builds), seeds.Count), Is.EqualTo((SessionState.Flying, 2, 2)), "it flies, once");

                gate.Reset();
                Assert.That(rig.Session.BeginRestart(), Is.True);
                rig.Session.Dispose();
                Assert.That((rig.Session.State, rig.Session.FinishStart(), rig.Reader.Inbox), Is.EqualTo((SessionState.Ended, false, (StickInbox)null)), "disposed while Starting");
                gate.Set();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (Volatile.Read(ref builds) < 3 && watch.ElapsedMilliseconds < 10000) Thread.Sleep(1);
                Thread.Sleep(50);
                Assert.That((rig.Session.State, rig.Session.FinishStart(), rig.Session.Flights), Is.EqualTo((SessionState.Ended, false, 2)), "its build flies nothing");
            }
        }

        // w25-async-start: a start that throws on its worker leaves the last flight as Start's does (the test above): the
        // hand-over throws its exception, the session Ended with the last flight's seed, log and summary; the next R starts.
        [Test]
        public void AStartThatThrowsOffTheFrameLeavesTheLastFlight()
        {
            int builds = 0;
            Rig rig = Make(i => i.Adjust = s =>
            {
                if (Interlocked.Increment(ref builds) == 2) throw new InvalidOperationException("material coordinates must rise");
            });
            rig.Session.Start();
            rig.Run(100);
            ulong seed = rig.Session.Seed;
            string log = rig.Session.LogPath;

            Assert.That(rig.Session.BeginRestart(), Is.True);
            var e = Assert.Throws<InvalidOperationException>(() => Handover(rig.Session));
            Assert.That(e.Message, Is.EqualTo("material coordinates must rise"));
            Assert.That((rig.Session.State, rig.Session.Flights, rig.Session.Seed, rig.Session.LogPath, rig.Session.End.Kind),
                Is.EqualTo((SessionState.Ended, 1, seed, log, FlightEndKind.Pilot)), "the last flight, ended by the pilot, as it was");
            Assert.That(rig.Reader.Inbox, Is.Null, "no flight reads the radio");
            Assert.That(rig.Session.ReadSummary().Log.Complete, "its summary reads");

            Assert.That(rig.Session.BeginRestart(), Is.True, "the next R starts");
            Handover(rig.Session);
            Assert.That((rig.Session.State, rig.Session.Flights), Is.EqualTo((SessionState.Flying, 2)));
            rig.Run(50);
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying));
            rig.Session.Dispose();
        }

        // The scene's frames while the next flight builds: FinishStart each, until it hands the flight over.
        static void Handover(FlightSession session)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (!session.FinishStart())
            {
                if (watch.ElapsedMilliseconds > 60000) Assert.Fail("the build did not end in 60 s");
                Thread.Sleep(1);
            }
        }

        // The test radio's layout as a calibration: AETR on channels 1–4, the arm on channel 5, and the restart switch on
        // channel 6 (on near its top) or none.
        static CalibrationProfile Tx12Profile(bool restart)
        {
            var p = new CalibrationProfile { Name = "TX12", Device = TestRadio.DeviceName };
            StickCalibration[] sticks = { p.Roll, p.Pitch, p.Throttle, p.Yaw };
            for (int i = 0; i < sticks.Length; i++)
            {
                sticks[i].Axis = i;
                sticks[i].Min = 0;
                sticks[i].Centre = 1024;
                sticks[i].Max = 2047;
            }
            p.Arm = new ArmCalibration { Control = ArmControl.Axis, Index = 4, Threshold = 1023, OnHigh = true };
            if (restart) p.Restart = new ArmCalibration { Control = ArmControl.Axis, Index = 5, Threshold = 1535, OnHigh = true };
            return p;
        }

        // p7h-step-budget 2.1: a flight 100 ms behind drops 80 ms of it (the 20 ms cap, FlightScheduler.MaxOwedUs), then
        // pauses 200 ms. The pause moves the later steps by the pause alone, from the scheduler's moved time base: the log's
        // Pause hitch and PausedUs are 200 ms, the drop's 80 ms is its own hitch, and the log replays bit for bit.
        [Test]
        public void APauseAfterADropMovesTheStepsByThePauseAlone()
        {
            Rig rig = Make();
            rig.Session.Start();
            rig.Run(100);
            rig.Clock.Now += 100000; // the next pass comes 100 ms after the step it owes was due
            rig.Run(50);
            rig.Session.Pause();
            rig.Run(200);
            rig.Session.Resume();
            rig.Run(50);
            rig.Session.EndFlight();

            PostFlight p = rig.Session.ReadSummary();
            List<LoggedEvent> hitches = p.Log.Events.FindAll(e => e.Event.Kind == EventKind.Hitch
                && (e.Event.Index == (byte)HitchCause.Drop || e.Event.Index == (byte)HitchCause.Pause));
            Assert.That(hitches.ConvertAll(e => ((HitchCause)e.Event.Index, e.Event.A, e.Event.B)),
                Is.EqualTo(new[] { (HitchCause.Drop, 100000.0, 80000.0), (HitchCause.Pause, 0.0, 200000.0) }), "the drop, then the pause alone");
            Assert.That(rig.Session.PausedUs, Is.EqualTo(200000));
            ReplayResult replay;
            using (FileStream f = File.OpenRead(rig.Session.LogPath))
                replay = FlightReplay.Run(f, id => id == "floor" ? FlightWorld.Floor() : null, _spec.ContentHash, materialsHash: _materialsHash);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
        }

        // D-087: the summary lists the fiber's break, its mechanism, where and the tension, and each stage of Betaflight's
        // failsafe on the lost link with its time after the last good frame, worded as the other lines and in step order:
        // here pulled apart in the free span, the signal lost 0.1 s on, stage 1 at 0.4 s, DROP and its disarm at 1.5 s
        // (failsafe_delay 15), then the crash on the floor. No radio was lost, so no "the radio was lost". AUTO-LAND's stage 2
        // names its throttle. The log replays bit for bit.
        [Test]
        public void TheSummaryNamesTheFibersBreakAndTheFailsafesStages()
        {
            Rig rig = Breaking();
            rig.Session.Start();
            rig.ArmToIdle();
            long idle = rig.Session.Core.State.Step;
            FlyUntil(rig, (c, s) => c.State.Step >= idle + 4000);
            rig.Session.EndFlight();
            PostFlight p = rig.Session.ReadSummary();
            TestContext.WriteLine(string.Join("\n", p.Lines()));
            LoggedEvent cut = p.Log.Events.Find(e => e.Event.Kind == EventKind.TetherBreak);
            Assert.That(p.Log.Count(EventKind.TetherBreak), Is.EqualTo(1), "the line breaks once");
            Assert.That(((TetherMechanism)(cut.Event.Index & 0x0F), (FiberMember)(cut.Event.Index >> 4)), Is.EqualTo((TetherMechanism.Tension, FiberMember.Span)));
            Assert.That(p.BreakPlace, Is.EqualTo("in the free span"));
            List<LoggedEvent> stages = p.Log.Events.FindAll(e => e.Event.Kind == EventKind.Failsafe);
            Assert.That(stages.ConvertAll(e => (FailsafeStage)e.Event.Index), Is.EqualTo(new[] { FailsafeStage.SignalLost, FailsafeStage.Stage1, FailsafeStage.Stage2, FailsafeStage.Disarmed }));
            FcSettings fc = FcSettings.Default;
            long[] after = { (long)Math.Round(Failsafe.RxLossSeconds * 1000), (long)Math.Round((Failsafe.RxLossSeconds + Failsafe.HoldSeconds) * 1000),
                (long)Math.Round(fc.failsafe_delay * 100), (long)Math.Round(fc.failsafe_delay * 100) };
            for (int i = 0; i < 4; i++) Assert.That(stages[i].Step - cut.Step, Is.EqualTo(after[i]).Within(1), (FailsafeStage)stages[i].Event.Index + "'s time");

            List<FlightIncident> fiber = p.Incidents.FindAll(i => i.Kind == FlightIncidentKind.FiberBreak || i.Kind == FlightIncidentKind.FailsafeStage);
            Assert.That(fiber.ConvertAll(i => (i.Kind, i.Step)), Is.EqualTo(new[]
            {
                (FlightIncidentKind.FiberBreak, cut.Step), (FlightIncidentKind.FailsafeStage, stages[0].Step), (FlightIncidentKind.FailsafeStage, stages[1].Step),
                (FlightIncidentKind.FailsafeStage, stages[2].Step), (FlightIncidentKind.FailsafeStage, stages[3].Step),
            }), "the break, then the stages in order");
            Assert.That(p.Incidents.Exists(i => i.Kind == FlightIncidentKind.Failsafe), Is.False, "the radio was never lost");
            Assert.That(p.Incidents.FindIndex(i => i.Kind == FlightIncidentKind.Crash), Is.GreaterThan(p.Incidents.FindIndex(i => i.Kind == FlightIncidentKind.FailsafeStage)), "the crash after the drop");

            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string At(long step)
            {
                double t = step * FlightCore.Dt;
                int whole = (int)t;
                return " at " + whole / 60 + ":" + (whole % 60).ToString("00", inv) + "." + (int)((t - whole) * 10);
            }
            string[] expected =
            {
                "fiber broke" + At(cut.Step) + ": pulled apart in the free span, at " + cut.Event.B.ToString("0.0", inv) + " N",
                "failsafe, signal lost" + At(stages[0].Step) + ": " + stages[0].Event.A.ToString("0.00", inv) + " s after the last good frame",
                "failsafe stage 1" + At(stages[1].Step) + ": " + stages[1].Event.A.ToString("0.00", inv) + " s after the last good frame, the sticks centred and the throttle off",
                "failsafe stage 2" + At(stages[2].Step) + ": " + stages[2].Event.A.ToString("0.00", inv) + " s after the last good frame, DROP",
                "failsafe disarm" + At(stages[3].Step) + ": " + stages[3].Event.A.ToString("0.00", inv) + " s after the last good frame",
            };
            Assert.That(fiber.ConvertAll(i => p.Describe(i)), Is.EqualTo(expected));
            List<string> lines = p.Lines();
            int first = lines.IndexOf(expected[0]);
            Assert.That(first, Is.GreaterThan(0), "the summary lists the break");
            Assert.That(lines.GetRange(first, 5), Is.EqualTo(expected), "and the stages after it");
            Assert.That(stages[3].Event.A, Is.EqualTo(1.5).Within(0.0015), "DROP disarms 1.5 s after the last good frame");

            var land = FlightEvent.Of(EventKind.Failsafe);
            land.Index = (byte)FailsafeStage.Stage2;
            land.A = 1.5;
            land.B = (byte)FailsafeProcedure.AUTO_LAND;
            land.C = 0.35;
            Assert.That(p.Describe(new FlightIncident { Kind = FlightIncidentKind.FailsafeStage, Step = 2300, Event = new LoggedEvent { Step = 2300, Event = land } }),
                Is.EqualTo("failsafe stage 2 at 0:02.3: 1.50 s after the last good frame, AUTO-LAND, the throttle at 35 %"));

            ReplayResult replay;
            using (FileStream f = File.OpenRead(rig.Session.LogPath))
                replay = FlightReplay.Run(f, id => id == "floor" ? FlightWorld.Floor() : null, _spec.ContentHash, surfacesHash: _surfaces.Hash, tetherHash: _tether.ContentHash,
                    materialsHash: _materialsHash);
            TestContext.WriteLine("replay: " + replay.Outcome + ", " + replay.Steps + " steps " + replay.Message);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
        }

        // D-078, D-080: each step publishes the stick sample it flew with its signals, for the OSD's sticks and throttle:
        // the test radio's report through the raw map, stamped no later than the step.
        [Test]
        public void EachStepPublishesTheSticksItFlew()
        {
            Rig rig = Make();
            rig.Session.Start();
            Assert.That(rig.Session.Poses.Read().Signals.Sticks, Is.EqualTo(StickSample.Neutral), "neutral before the first step");
            rig.ArmCycle();
            rig.Radio.Throttle = 0.4;
            rig.Radio.Pitch = 0.5;
            rig.Run(20);
            FeedSignals signals = rig.Session.Poses.Read().Signals;
            StickSample s = signals.Sticks;
            const double Count = 1.0 / 2047;
            Assert.That(s.Throttle, Is.EqualTo(0.4).Within(Count));
            Assert.That(s.Pitch, Is.EqualTo(0.5).Within(Count));
            Assert.That(Math.Abs(s.Roll) <= Count && Math.Abs(s.Yaw) <= Count && s.Arm && !s.Failsafe, "roll and yaw centred, the switch on");
            Assert.That(s.HostUs, Is.InRange(rig.Clock.Now - 3 * FlightCore.StepUs, rig.Clock.Now), "step " + signals.Step + "'s sample");
        }

        // ---- What the flight meets: each logged, none an end (D-063) ---------------------------------------------------

        // app-flow "A crash into the car", without the scene: a steel box named R01_A over the drone, full throttle. The
        // crash ends nothing: with the throttle down the drone falls from the box and lies on the floor, under physics,
        // until the pilot's End flight, and the summary lists the crash.
        [Test]
        public void ACrashIntoR01ANamesThePartTheObjectAndTheMaterial()
        {
            Rig rig = Make(i => i.Adjust = s =>
            {
                ShapeGeometry box = Box(new Double3(0, 1.6, 0), new Double3(2, 0.2, 2), s.World.Query.MaterialId("steel"));
                var objects = new List<RuntimeObject>(s.RuntimeObjects) { new RuntimeObject("R01_A", new[] { box }) };
                s.RuntimeObjects = objects.ToArray();
            });
            rig.Session.Start();
            rig.ArmCycle();
            FlightCore core = rig.Session.Core;
            rig.Radio.Throttle = 1;
            for (int ms = 0; ms < 3000 && !core.State.Crashed; ms++) rig.Run(1);
            Assert.That(core.State.Crashed, "crashed into the box");
            long crashed = core.State.Step;
            double crashY = core.State.Position.Y;
            rig.Radio.Throttle = 0;
            // With the airframe's effects it lands hopping (the idling motors' mix against the floor), so the floor is the
            // steps it touches below the box, not one instant's contact.
            int floor = 0;
            for (int ms = 0; ms < 1500; ms++)
            {
                rig.Run(1);
                if (core.Trace.ContactsTouching > 0 && crashY - core.State.Position.Y > 0.5) floor++;
            }
            double rest = rig.Session.Setup.StartPosition.Y;
            // Since model 46 the fall's touch breaks legs (p7g-legs): then it lies lower than it stands, on what is left.
            bool lost = false;
            for (int c = 0; c < LegDamage.Legs; c++) lost |= (core.Contacts.Legs.Flags(c) & (LegFlags.Broken | LegFlags.Detached)) != 0;
            TestContext.WriteLine("crashed at step " + crashed + ", " + crashY.ToString("0.000") + " m; 1.5 s later " + core.State.Position.Y.ToString("0.000") + " m (standing "
                                  + rest.ToString("0.000") + " m), " + core.State.Velocity.Length().ToString("0.000") + " m/s, on the floor " + floor + " of the 1500 steps; legs "
                                  + string.Join(", ", Array.ConvertAll(new[] { 0, 1, 2, 3 }, c => core.Contacts.Legs.Flags(c).ToString())));
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying), "the crash ends nothing");
            Assert.That(core.State.Step, Is.EqualTo(crashed + 1500), "stepping on under physics");
            Assert.That(floor > 0 && (lost ? core.State.Position.Y < rest : Math.Abs(core.State.Position.Y - rest) < 0.02),
                "fell from the box onto the floor, and lies there (lower than it stands when the fall broke a leg)");
            rig.Session.EndFlight(); // the pause's End flight
            Assert.That(rig.Session.End.Kind, Is.EqualTo(FlightEndKind.Pilot));

            PostFlight p = rig.Session.ReadSummary();
            TestContext.WriteLine(string.Join("\n", p.Lines()));
            Assert.That((p.End.Kind, p.End.Step), Is.EqualTo((FlightEndKind.Pilot, rig.Session.End.Step)));
            Assert.That(p.HasCrash);
            Assert.That(p.CrashObject, Is.EqualTo("R01_A"));
            Assert.That(p.CrashMaterial, Is.EqualTo("steel"));
            Assert.That(Array.Exists(_spec.Parts, part => part.Name == p.CrashPart), "the part is drone.json's: " + p.CrashPart);
            Assert.That((p.Incidents[0].Kind, p.Incidents[0].Step, p.Crash.Step), Is.EqualTo((FlightIncidentKind.Crash, crashed, crashed)), "the crash, first");
            string line = p.Describe(p.Incidents[0]);
            Assert.That(p.Lines(), Has.Member(line));
            StringAssert.StartsWith("crash at ", line);
            StringAssert.Contains("hit R01_A (steel)", line);

            // The summary against the log and the flight: time, distance (the published poses' path), battery, seed.
            Assert.That(core.State.Step, Is.EqualTo(rig.Session.End.Step), "one step a tick, so the core stopped at the end");
            Assert.That(p.Seconds, Is.EqualTo(rig.Session.End.Seconds));
            Assert.That(p.Distance, Is.EqualTo(rig.Distance).Within(1e-9), "the distance");
            Assert.That(p.Distance, Is.GreaterThan(1));
            Assert.That(p.BatteryUsed, Is.EqualTo((2 - core.State.PackCharge0 - core.State.PackCharge1) / 2).Within(1e-15));
            Assert.That(p.Seed, Is.EqualTo(rig.Session.Seed));
            Assert.That(p.Lines(), Has.Member("log " + rig.Session.LogPath));
        }

        // w3-farmland-ground 2.6: a crash creates no energy. The crash into R01_A above and its 1.5 s on the floor, audited step
        // by step: over every contact step, the body's kinetic and potential energy and the rotors' kinetic energy never rise
        // above what they were at the contact's start (the step before it, when nothing touched and no contact held an
        // elastic energy) by more than the packs gave the motors since (the bus's V·I at each step's last sub-step, the
        // motors' input at most). Elastic energy a contact stored comes back within its own contact, so it never shows; the
        // air, the friction and the dampers only take. Before 2.6 (model 82) prop_fl's blade came back to rest 85 mm inside the
        // floor at crash + 814 ms (its turning passes glance through a ground the strikes do not know) and its spring gave the
        // body 494 J in one step: 443 J over this bound. The margin: a contact's first step meets a penetration its spring did
        // not see, ½·k·(v·dt)², 0.45 J for a blade's 1e5 N/m at 3 m/s (derived).
        [Test]
        public void ACrashCreatesNoEnergy()
        {
            Rig rig = Make(i => i.Adjust = s =>
            {
                ShapeGeometry box = Box(new Double3(0, 1.6, 0), new Double3(2, 0.2, 2), s.World.Query.MaterialId("steel"));
                var objects = new List<RuntimeObject>(s.RuntimeObjects) { new RuntimeObject("R01_A", new[] { box }) };
                s.RuntimeObjects = objects.ToArray();
            });
            rig.Session.Start();
            rig.ArmCycle();
            FlightCore core = rig.Session.Core;
            var audit = new EnergyAudit(core);
            rig.Radio.Throttle = 1;
            for (int ms = 0; ms < 3000 && !core.State.Crashed; ms++) audit.Run(rig);
            Assert.That(core.State.Crashed, "crashed into the box");
            rig.Radio.Throttle = 0;
            for (int ms = 0; ms < 1500; ms++) audit.Run(rig);
            TestContext.WriteLine(audit.Describe());
            Assert.That(audit.Contacts, Is.GreaterThan(100), "the crash and the floor are contact steps");
            Assert.That(audit.Worst, Is.LessThanOrEqualTo(EnergyAudit.Margin), audit.Describe());
        }

        // The audit: each step's energy (J) against its contact's start and the packs' work since.
        sealed class EnergyAudit
        {
            public const double Margin = 1; // J
            readonly FlightCore _core;
            double _start = double.NaN, _input; // NaN until a step with nothing touching
            public double Worst = double.NegativeInfinity;
            public long WorstStep, WorstFrom;
            long _from;
            public int Contacts;
            public double WorstRise, WorstInput;

            public EnergyAudit(FlightCore core) => _core = core;

            public void Run(Rig rig)
            {
                long step = _core.State.Step;
                rig.Run(1);
                Assert.That(_core.State.Step, Is.EqualTo(step + 1), "one step a ms");
                ref readonly StepTrace t = ref _core.Trace;
                double e = Energy(_core);
                if (t.ContactsTouching == 0)
                {
                    _start = e;
                    _input = 0;
                    _from = _core.State.Step;
                    return;
                }
                if (double.IsNaN(_start)) return;
                Contacts++;
                _input += t.PackVolts0 * (t.PackAmps0 + t.PackAmps1) * FlightCore.Dt;
                double excess = e - _start - _input;
                if (excess <= Worst) return;
                Worst = excess;
                WorstStep = _core.State.Step;
                WorstFrom = _from;
                WorstRise = e - _start;
                WorstInput = _input;
            }

            public string Describe() =>
                "worst at step " + WorstStep + ": " + WorstRise.ToString("0.000") + " J over the contact from step " + WorstFrom + ", the packs gave "
                + WorstInput.ToString("0.000") + " J: " + Worst.ToString("0.000") + " J more (margin " + Margin + " J), over " + Contacts + " contact steps";

            // The body's translation (its CoM's), rotation and height, and the rotors' spin.
            static double Energy(FlightCore core)
            {
                FlightState s = core.State;
                ref readonly MassProperties b = ref core.Body;
                Double3 c = b.CenterOfMass, v = s.Velocity + s.Attitude.Rotate(Double3.Cross(s.BodyRate, c));
                double e = 0.5 * b.Mass * Double3.Dot(v, v) + 0.5 * Double3.Dot(s.BodyRate, b.Inertia * s.BodyRate)
                           - b.Mass * Double3.Dot(FlightCore.Gravity, s.Position + s.Attitude.Rotate(c));
                for (int i = 0; i < 4; i++) e += 0.5 * core.Propulsion.Inertia(i) * s.RotorSpeed[i] * s.RotorSpeed[i];
                return e;
            }
        }

        // D-079, p7f-damage 1.3 in the player: the app's flight carries props.blade's tables (the rotors flown as blade
        // elements, the header's drone internals at tag 26), the merged physics_materials.json with what a blade meets, the
        // strikes and each blade's factory pitch (the asymmetry's "prop.blade_pitch"). A steel wall's face stands 5 mm inside
        // the front-left disc's rim of the drone on its legs, turned 45° so that fl leads and no other disc reaches it; the
        // wall starts 30 mm over the disc, so the props spin up free. Armed, the drone climbs along the face: at the wall's
        // foot the blades' passes cut their tips back inside it, and each pushes the drone off. That ends nothing, and no crash:
        // the summary lists each blade's damage, worded by FlightSummary.Describe. (Pressed 1 mm into the face from rest, the
        // idle's spin-up grinds and jams the rotor instead. Since model 136 a blade folds on its first touch and clears the face, three
        // pushes of hundredths of a newton second, and the corner's lost thrust leans the drone some 10 mm towards the wall in the 400 ms:
        // to model 135 the blades were crushed back turn after turn, each pass at the face's whole force, and the push won by 12 to 31 mm.)
        // The log replays bit for bit with the repository's files
        // (tools/replay's defaults), and R's restart flies whole props on its own draws.
        [Test]
        public void AWallGrazeDamagesABladeAndTheSummaryListsIt()
        {
            const double depth = 0.005;
            const int fl = 3; // PropStrikes' corners: rr, fr, rl, fl
            double radius = _spec.Props.Diameter / 2, face = 0;
            Rig rig = Make(i => i.Adjust = s =>
            {
                s.StartAttitude = StrikeScenarios.Heading(StrikeScenarios.LeadHeading);
                Double3 hub = s.StartAttitude.Rotate(_spec.Motors[fl].Position);
                face = s.StartPosition.Z + hub.Z + radius - depth;
                for (int c = 0; c < 4; c++)
                    if (c != fl)
                        Assert.That(s.StartPosition.Z + s.StartAttitude.Rotate(_spec.Motors[c].Position).Z + radius, Is.LessThan(face - 0.05), "only fl reaches the wall");
                double low = s.StartPosition.Y + hub.Y + 0.03, high = 2.0;
                ShapeGeometry wall = Box(new Double3(s.StartPosition.X + hub.X, (low + high) / 2, face + 0.1), new Double3(0.5, (high - low) / 2, 0.1),
                    s.World.Query.MaterialId("steel"));
                s.RuntimeObjects = new List<RuntimeObject>(s.RuntimeObjects) { new RuntimeObject("wall", new[] { wall }) }.ToArray();
            });
            rig.Session.Start();
            FlightSetup setup = rig.Session.Setup;
            FlightCore core = rig.Session.Core;
            Assert.That(setup.Propulsion.Rotor, Is.Not.Null, "props.blade's tables: the rotors fly as blade elements");
            Assert.That(setup.Asymmetry, Is.Not.Null, "the asymmetry, whose draws give each blade's factory pitch");
            Assert.That((setup.Contacts.MaterialsHash, setup.Contacts.BladeStrikes), Is.EqualTo((_materialsHash, true)), "the merged table, the strikes on");
            Assert.That(core.Strikes, Is.Not.Null, "the strikes fly");
            double[] pitch = Pitches(core);
            Assert.That(Array.TrueForAll(pitch, x => Math.Abs(x) <= setup.Asymmetry.BladePitchBound) && Array.Exists(pitch, x => x != 0), "each blade's factory pitch drawn");
            Assert.That(Whole(core), "whole props at the start");

            core.Strikes.Record = new List<PropStrikes.PassRecord>();
            rig.ArmToIdle();
            rig.Radio.Throttle = 0.62; // lift off and climb along the wall
            rig.Run(400);
            double shortest = 1;
            string tips = "";
            for (int b = 0; b < core.Propulsion.Rotor(fl).Blades; b++)
            {
                double tip = core.Propulsion.Rotor(fl).Blade(b).TipRadius;
                shortest = Math.Min(shortest, tip);
                tips += (tip * radius * 1000).ToString("0.000") + " ";
            }
            TestContext.WriteLine("fl's blades " + tips + "mm; at "
                + core.State.Position.ToString() + ", " + core.State.Velocity.Length().ToString("0.000") + " m/s, fl at " + core.State.RotorSpeed[fl].ToString("0") + " rad/s");
            Assert.That(shortest, Is.LessThan(1), "a blade of fl cut back");
            for (int c = 0; c < 3; c++)
                for (int b = 0; b < core.Propulsion.Rotor(c).Blades; b++)
                    Assert.That(core.Propulsion.Rotor(c).Blade(b).Whole, "rotor " + c + " untouched");
            double push = 0;
            foreach (PropStrikes.PassRecord pass in core.Strikes.Record) push += pass.Impulse.Z;
            TestContext.WriteLine(core.Strikes.Record.Count + " passes, " + push.ToString("0.0000") + " N·s along the wall's normal, " + ((core.State.Position.Z - setup.StartPosition.Z) * 1000).ToString("0.0") + " mm towards it");
            Assert.That(push, Is.LessThan(0), "pushed off the wall");
            Assert.That(core.State.Crashed, Is.False, "a graze is no crash");
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying), "the damage ends nothing");
            rig.Session.EndFlight();

            PostFlight p = rig.Session.ReadSummary();
            LogHeader h = p.Log.Header;
            TestContext.WriteLine(string.Join("\n", p.Lines()));
            Assert.That(p.Log.Complete, p.Log.CutReason);
            Assert.That(h.Blade != null && h.Internals != null && h.Propulsion.Rotor != null, "the header carries the blade tables and the motors' internals");
            Assert.That((h.Contacts.MaterialsHash, h.Contacts.BladeStrikes), Is.EqualTo((_materialsHash, true)));
            Assert.That(Array.TrueForAll(h.Contacts.Materials, m => m.Hardness > 0 && m.Density > 0), "every row with what a blade meets");
            Assert.That(p.HasCrash, Is.False);
            Assert.That(p.Log.Count(EventKind.BladeDamaged), Is.GreaterThan(0));
            int prop = _spec.PartIndex("prop_fl");
            Assert.That(p.Damage.Count, Is.GreaterThan(0), "the summary has the damage");
            foreach (PropDamage d in p.Damage)
            {
                Assert.That(((int)d.Last.Event.Part, d.Slot == PropDamage.JamSlot), Is.EqualTo((prop, false)), "fl's blades, no jam");
                Assert.That(d.Last.Event.A, Is.EqualTo(core.Propulsion.Rotor(fl).Blade(d.Slot).TipRadius), "the last event leaves the blade's tip");
                string line = p.Describe(d);
                Assert.That(p.Lines(), Has.Member(line));
                StringAssert.StartsWith("damage at ", line);
                StringAssert.Contains(p.Log.Describe(d.Last.Event), line, "worded by FlightSummary.Describe");
                StringAssert.Contains("'wall' shape 0 (material steel)", line);
            }

            ReplayResult replay;
            using (FileStream f = File.OpenRead(rig.Session.LogPath))
                replay = FlightReplay.Run(f, id => id == "floor" ? FlightWorld.Floor() : null, _spec.ContentHash, materialsHash: _materialsHash);
            TestContext.WriteLine("replay: " + replay.Outcome + ", " + replay.Steps + " steps " + replay.Message);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);

            Assert.That(rig.Session.Restart(), Is.True);
            FlightCore again = rig.Session.Core;
            Assert.That(again, Is.Not.SameAs(core));
            Assert.That(Whole(again), "R's restart: whole props");
            Assert.That(Pitches(again), Is.Not.EqualTo(pitch), "on the new flight's own factory pitch draws");
            rig.Session.Dispose();
        }

        // p7g-legs 1.5, "The summary names the damage": the drone dropped at 1.0 m/s and carried at 1.5 m/s towards its front
        // right, disarmed, from 10 mm over its stand, with a steel kerb 8 mm tall under the rear-left foot (seed 7's leg
        // strengths, stiffness and build). A level drop at 1.4 m/s on seed 38 (seeds 3 and 14 before it) bent the front right on
        // the ground and broke the rear left on the kerb before the legs were drawn as they are. On the four aluminium legs in printed clamps (D-117,
        // D-119, D-120) with model 111's build (D-148), no level drop at 1.4 m/s over seeds 1–40 leaves a leg bent and still on
        // with the rear left lost on the kerb, and carried towards the front right every drop parts the front right (seeds
        // 1–40). Seed 7: the rear left slides out of its clamp on the kerb, the front left lands on the ground, cracks its clamp
        // and keeps a set, and the two right legs part on the ground. That ends nothing; the summary lists every damaged leg
        // with its state, the landing or the object, and the speed, worded from the log. R's restart (the drone standing, as a
        // flight starts) has four intact legs on its own draws.
        // Since model 116 (w26-contact-step 1.16: each socket holds by its drawn box, 8.07 N·m face-on and 5.71 on its diagonal
        // at 18 MPa, where model 113's ring held 4.69 every way) the drop is carried towards the front left, along the body's
        // axis, the boxes' diagonal, on seed 15. Towards the front right the sockets are face-on and the rear left stays on the
        // kerb on every seed of 1–60 (seed 7: all four cracked, none off). Towards the front left the rear left comes off on the
        // kerb with a leg left bent and on on 10 of seeds 1–20; on seed 15 the front left cracks its clamp and keeps 8.3° of
        // set, the rear right cracks and keeps 0.2°, and the front right comes off on the ground. (Towards the rear right on
        // seed 7 the front left's set is 2.4e-7 rad, a bend the summary prints as 0.0°.)
        // Since model 120 (w26-contact-step 1.2: the sockets hold by friction) the drop falls on seed 8. Carried towards the front
        // left, the rear left comes off on the kerb on 11 of seeds 1–20 on model 119 and on 120, with a leg left bent and on on 10
        // and 9 of them; the whole case holds on seeds 8, 9 and 15 on 119 and on 3, 8 and 9 on 120. On seed 15 the rear left now
        // cracks and keeps 0.1° on the kerb, all four on. On seed 8 the front left cracks its clamp and keeps 6.7° of set (6.8° on
        // 119), the rear right cracks and keeps 0.0°, and the front right comes off on the ground.
        // Since w27-pilot-flight 1.13 the kerb is 120 mm deep along the carry, 30 before. The foot (3 mm) slid off the 30 mm one's edge 12 ms after it
        // touched, and the latched plane went on pressing it, 7 mm, until it was 14 mm beside the kerb: on 12 of seeds 1–20 it was that press
        // which pulled the leg out. Let go at the edge it only cracks. On a kerb the foot stays on the legs meet the same loads as before, on the
        // plane's latch and on the face's alike, and the case holds on seeds 3, 8, 9, 15 and 22 of 1–30.
        [Test]
        public void TheSummaryNamesTheDamage()
        {
            const int rr = 0, fr = 1, rl = 2, fl = 3; // Corners order
            const double kerb = 0.008, drop = 1.0, across = 1.5;
            ulong seed = 8;
            bool first = true;
            Rig rig = Make(i =>
            {
                i.NewSeed = () => seed++;
                i.Adjust = s =>
                {
                    if (!first) return; // the restart stands as a flight does
                    first = false;
                    Double3 foot = s.Contacts.Legs.Foot[rl], to = s.Contacts.Legs.Foot[fl] - foot;
                    to = new Double3(to.X, 0, to.Z) * (1 / Math.Sqrt(to.X * to.X + to.Z * to.Z));
                    s.StartPosition = s.StartPosition + new Double3(0, kerb + 0.002, 0);
                    s.StartVelocity = new Double3(0, -drop, 0) + to * across;
                    ShapeGeometry box = Box(new Double3(s.StartPosition.X + foot.X, kerb / 2, s.StartPosition.Z + foot.Z), new Double3(0.05, kerb / 2, 0.06),
                        s.World.Query.MaterialId("steel"));
                    s.RuntimeObjects = new List<RuntimeObject>(s.RuntimeObjects) { new RuntimeObject("kerb", new[] { box }) }.ToArray();
                };
            });
            rig.Session.Start();
            rig.Run(1500);
            FlightCore core = rig.Session.Core;
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying), "the damage ends nothing");
            rig.Session.EndFlight();

            PostFlight p = rig.Session.ReadSummary();
            TestContext.WriteLine(string.Join("\n", p.Lines()));
            Assert.That(p.Log.Complete, p.Log.CutReason);
            Assert.That(p.Legs.ConvertAll(l => l.Corner), Is.EqualTo(new[] { rr, fr, rl, fl }), "every damaged leg once, in Corners order");
            foreach (DamagedLeg l in p.Legs)
            {
                Assert.That(l.State, Is.EqualTo((LegFlags)(byte)(core.Trace.LegState >> (8 * l.Corner))), "as the flight left it");
                Assert.That(p.Lines(), Has.Member(p.Describe(l)));
            }
            DamagedLeg bent = p.Legs.Find(l => l.Corner == fl), lost = p.Legs.Find(l => l.Corner == rl);
            Assert.That(bent.State, Is.EqualTo(LegFlags.Set | LegFlags.Cracked), "front left bent and cracked, still on");
            Assert.That(bent.Set, Is.EqualTo(core.Trace.LegSet[fl]));
            Assert.That((bent.Cause.Event.Kind, (int)bent.Cause.Event.Part, bent.Cause.Event.Object), Is.EqualTo((EventKind.LegCracked, _spec.PartIndex("leg_fl"), (int)WorldIds.Ground)),
                "its worst state's event, on a landing");
            Assert.That(lost.State & LegFlags.Detached, Is.EqualTo(LegFlags.Detached), "rear left off");
            Assert.That((lost.Cause.Event.Kind, (int)lost.Cause.Event.Part, lost.Object, lost.Material), Is.EqualTo((EventKind.LegDetached, _spec.PartIndex("leg_rl"), "kerb", "steel")),
                "its worst state's event, on the kerb");
            Assert.That((bent.Cause.Event.C > 0, lost.Cause.Event.C > 0), Is.EqualTo((true, true)), "the speeds they touched at");
            string bentLine = p.Describe(bent), lostLine = p.Describe(lost);
            StringAssert.StartsWith("leg front left bent ", bentLine);
            StringAssert.Contains(", cracked at ", bentLine);
            Assert.That(bent.Object, Is.EqualTo("the ground"));
            StringAssert.EndsWith(": landed on the ground" + (bent.Material.Length > 0 ? " (" + bent.Material + ")" : "") + " at "
                + bent.Cause.Event.C.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m/s", bentLine);
            StringAssert.StartsWith("leg rear left off at ", lostLine);
            StringAssert.EndsWith(": hit kerb (steel) at " + lost.Cause.Event.C.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m/s", lostLine);

            // R's restart: a new flight, its legs intact on their own draws, standing.
            Assert.That(rig.Session.Restart(), Is.True);
            FlightCore again = rig.Session.Core;
            Assert.That(again, Is.Not.SameAs(core));
            Assert.That(rig.Session.Seed, Is.EqualTo(9UL), "the next flight's own seed");
            rig.Run(500);
            ref readonly PosePair pair = ref rig.Session.Poses.Read();
            for (int c = rr; c <= fl; c++)
            {
                Assert.That((again.Contacts.Legs.Flags(c), again.Contacts.Corner(c)), Is.EqualTo((LegFlags.None, CornerState.None)), "R's restart: leg " + c + " intact");
                Assert.That(pair.Current.LegSet[c], Is.EqualTo(default(Double3)), "and drawn unbent");
            }
            Assert.That((pair.Current.LegState, pair.Current.CornerState), Is.EqualTo((0u, 0u)), "the pose the app draws: four intact legs");
            for (int i = 0; i < LoosePoses.Slots; i++) Assert.That(pair.Current.Loose[i].Parts, Is.EqualTo(0), "no piece dropped");
            rig.Session.Dispose();
        }

        static double[] Pitches(FlightCore core)
        {
            int blades = core.Propulsion.Rotor(0).Blades;
            var pitch = new double[4 * blades];
            for (int c = 0; c < 4; c++)
                for (int b = 0; b < blades; b++)
                    pitch[c * blades + b] = core.Propulsion.Rotor(c).Blade(b).FactoryPitch;
            return pitch;
        }

        static bool Whole(FlightCore core)
        {
            for (int c = 0; c < 4; c++)
                for (int b = 0; b < core.Propulsion.Rotor(c).Blades; b++)
                    if (!core.Propulsion.Rotor(c).Blade(b).Whole || core.Propulsion.Rotor(c).Blade(b).TipRadius != 1) return false;
            return true;
        }

        // app-flow "A crash into the car" on the test range (QA's finding 3): from the track start, turned to 103° to face
        // R01_A's middle (17.5 m ahead and 4 m to the right), lifted, pitched forward and flown at about 0.6 m into its
        // end, where the steel bumper is (at the flight model 19 the old 108° and lower throttle skimmed past it into a
        // fence; with the airframe's effects on, the level 0.52 flew over the bumper into the body's sheet metal, and 0.51
        // met the bumper at 101°, 103° and 105°; from model 64 0.51 meets the body's sheet metal at 103° and 105°, and 0.52
        // meets the bumper with the canister at 103°, 105° and 107°, 8.5–9.0 m/s, while 0.50 and 0.48 fly past or low; from
        // model 76, the rotors' edgewise flow, 0.52 meets the body's sheet metal, and at model 79 0.53 meets the bumper with the
        // canister at 103°, 105° and 107°, 9.0–9.6 m/s, while 0.52 meets the sheet metal and 0.54 the glass or flies past; at
        // model 99 with the legs drawn (w15-player-physics 1.1) 0.525 meets the bumper with the payload at 103°, 105° and 107°,
        // 7.0–10.4 m/s, while 0.52 and mostly 0.53 meet the sheet metal; at model 111, the build on the rotors' centre (D-148),
        // 0.50 meets the bumper with the payload at 103°, 105° and 107°, 8.4–9.2 m/s, while 0.505 meets the sheet metal, 0.51
        // the glass or flies past and 0.52 clears the car). Since model 127 (w27-pilot-flight 1.6a: the ESC's own start, 0.75 s from
        // the arm to the idle) those sticks, timed from the arm, lost their lift: its 0.35 s fell inside the start, the drone never
        // rose (0.05 m at most), slid 17 m on its legs and met the body's sheet metal with its payload; on the ESC that starts at once
        // (a temporary switch) the same sticks still met the bumper with the canister, 0.31 m up. So the script now waits for the idle
        // as a pilot does (ArmToIdle) and, after the lift, holds its height by the throttle as a pilot's eye does, so the next plant
        // does not move it (w27-pilot-flight 1.12, docs/reviews/w27-low-voltage-liftoff.md section 3): turned to 106.5°, the middle
        // of the 103.5–109° that meet the bumper on model 129; held 0.22 m over the start, of the 0.12–0.32 m that meet it; about a
        // level throttle of 0.42, of the 0.36–0.46 that meet it (the payload at 9.3 m/s, 3.5 s from the idle). Model 121's sticks
        // met it only within about 0.005 of 0.42 (0.415 skims the ground into the sheet metal, 0.425 flies into the glass). The
        // summary names the placed car by MapWorld.ObjectName, through the log's world id and hash; without the world, or with
        // another, it is "object N".
        [Test]
        public void ACrashIntoTheRangesCarNamesIt()
        {
            FlightWorldChoice range = FlightWorlds.TestRange(RepositoryRoot());
            Rig rig = Make(i =>
            {
                range.ApplyTo(i);
                i.Choices = new FlightChoices { StartPoint = "track", Legs = true, Payload = 1.0 };
                i.Adjust = s =>
                {
                    DetMath.SinCos(106.5 * Math.PI / 360, out double sin, out double cos);
                    s.StartAttitude = new Quat(0, sin, 0, cos);
                };
            });
            rig.Session.Start();
            rig.ArmToIdle();
            FlightCore core = rig.Session.Core;
            double start = core.State.Position.Y;
            for (int ms = 0; ms < 6000 && !core.State.Crashed; ms += 10)
            {
                // Lift, then low and level: about the level throttle (model 121's 0.42 with 1 kg), the stick holds 0.22 m over the
                // start by the drone's own height and climb, 0.5 of stick a metre and 0.17 a m/s (assumed: a hold of about 0.7 Hz,
                // damped 0.7, what a pilot's eye and thumb do low over a track).
                double height = core.State.Position.Y - start, climb = core.State.Velocity.Y;
                rig.Radio.Throttle = ms < 350 ? 0.53 : Math.Min(0.7, Math.Max(0.2, 0.42 + 0.5 * (0.22 - height) - 0.17 * climb));
                rig.Radio.Pitch = ms >= 350 && ms < 1000 ? 0.35 : 0; // forward, then held there (acro)
                rig.Run(10);
            }
            Assert.That(core.State.Crashed, "crashed");
            rig.Radio.Throttle = 0;
            rig.Radio.Pitch = 0;
            rig.Run(1000); // D-063: the drone stays under physics after the crash, until the pilot ends the flight
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying), "the crash ends nothing");
            rig.Session.EndFlight();

            PostFlight p = rig.Session.ReadSummary();
            TestContext.WriteLine(string.Join(" | ", p.Lines()));
            Assert.That(p.Log.Header.WorldId, Is.EqualTo("test-range"));
            Assert.That(p.HasCrash);
            Assert.That(p.CrashObject, Is.EqualTo("R01_A"));
            Assert.That(p.CrashMaterial, Is.EqualTo("steel"), "the bumper");
            Assert.That(Array.Exists(_spec.Parts, part => part.Name == p.CrashPart), "the part is drone.json's: " + p.CrashPart);
            Assert.That(p.Incidents[0].Kind, Is.EqualTo(FlightIncidentKind.Crash));
            StringAssert.Contains("hit R01_A (steel)", p.Describe(p.Incidents[0]));

            string unnamed = "object " + p.Crash.Event.Object;
            Assert.That(PostFlight.Read(rig.Session.LogPath).CrashObject, Is.EqualTo(unnamed), "no world to open");
            Assert.That(PostFlight.Read(rig.Session.LogPath, id => FlightWorld.Floor().Query).CrashObject, Is.EqualTo(unnamed), "another world's hash");

            // The log replays on the map it names.
            ReplayResult replay;
            using (FileStream f = File.OpenRead(rig.Session.LogPath))
                replay = FlightReplay.Run(f, id => id == range.Id ? range.Open() : null, _spec.ContentHash, materialsHash: _materialsHash);
            TestContext.WriteLine("replay: " + replay.Outcome + ", " + replay.Steps + " steps " + replay.Message);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
        }

        [Test]
        public void UpsideDownOnTheGroundIsListedAndTheFlightGoesOn()
        {
            Rig rig = Make(i => i.Adjust = s =>
            {
                double top = 0; // the highest contact point of the upright body, m
                foreach (ContactShape c in s.Contacts.Shapes)
                {
                    double up = c.Role == ContactRole.Disc ? c.HalfThickness : c.Radius;
                    top = Math.Max(top, Math.Max(c.A.Y, c.B.Y) + up);
                }
                s.StartAttitude = new Quat(0, 0, 1, 0); // rolled 180°
                s.StartPosition = new Double3(0, top + 0.002, 0);
            });
            rig.Session.Start();
            rig.Run(3000);
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying), "upside down ends nothing");
            rig.Session.EndFlight();
            PostFlight p = rig.Session.ReadSummary();
            TestContext.WriteLine(string.Join(" | ", p.Lines()));
            Assert.That((p.End.Kind, p.End.Step), Is.EqualTo((FlightEndKind.Pilot, rig.Session.End.Step)));
            Assert.That(p.Incidents.ConvertAll(i => i.Kind), Is.EqualTo(new[] { FlightIncidentKind.UpsideDown }), "one rest, listed once");
            Assert.That(p.Incidents[0].Step, Is.InRange(PostFlight.UpsideDownSteps, PostFlight.UpsideDownSteps + 100), "held 1 s from its first touch");
            Assert.That(p.Lines(), Has.Member(p.Describe(p.Incidents[0])));
        }

        // D-063: the cut-off ends nothing, and the OSD keeps reading the pack: past empty its voltage falls on (the pack
        // collapses, Propulsion.OpenCircuitVolts) while the drone stays under physics, until the pilot ends the flight.
        [Test]
        public void TheBatteryCutOffIsListedAndThePackSagsOn()
        {
            Rig rig = Make(i => i.Adjust = s => s.StartPackCharge = 0.0005);
            rig.Session.Start();
            rig.ArmToIdle();
            rig.Radio.Throttle = 0.35;
            FlightCore core = rig.Session.Core;
            // 20 s at most (10 before w27-pilot-flight 1.6a: about 12 now). At this pack's 15 V, 2.5 V a cell, the ESC's limit under 351 rpm,
            // 9 of 255 of duty, balances three of the motors at 348 rpm, so they never pass its next step and draw little.
            for (int ms = 0; ms < 20000 && Math.Min(core.State.PackCharge0, core.State.PackCharge1) > PostFlight.BatteryCutoffCharge; ms++) rig.Run(1);
            Assert.That(Math.Min(core.State.PackCharge0, core.State.PackCharge1), Is.LessThanOrEqualTo(PostFlight.BatteryCutoffCharge), "the cut-off");
            long cutoff = core.State.Step;
            rig.Run(40);
            double atCutoff = rig.Session.Poses.Read().Signals.PackVolts;
            rig.Run(1000);
            double after = rig.Session.Poses.Read().Signals.PackVolts;
            TestContext.WriteLine("cut-off at step " + cutoff + ": the pack " + atCutoff.ToString("0.00") + " V, 1 s later " + after.ToString("0.00") + " V");
            Assert.That(rig.Session.State, Is.EqualTo(SessionState.Flying), "the cut-off ends nothing");
            Assert.That(after, Is.LessThan(atCutoff), "the pack sags on, and the OSD reads it");
            rig.Session.EndFlight();
            PostFlight p = rig.Session.ReadSummary();
            TestContext.WriteLine(string.Join(" | ", p.Lines()));
            Assert.That(p.End.Kind, Is.EqualTo(FlightEndKind.Pilot));
            Assert.That(p.Incidents.ConvertAll(i => (i.Kind, i.Step)), Has.Member((FlightIncidentKind.BatteryCutoff, cutoff)));
            Assert.That(p.Lines().FindAll(l => l.StartsWith("battery cut-off at ")).Count, Is.EqualTo(1), "the summary lists it");
        }

        // The steps at which the log's drone went from armed to disarmed.
        static List<long> Disarms(string log)
        {
            var steps = new List<long>();
            bool armed = false;
            using (FlightLogReader r = FlightLogReader.Open(log))
                while (r.Next())
                {
                    if (r.Kind != LogFormat.StepBlock) continue;
                    r.ReadStep(out LoggedStep s);
                    if (armed && !s.State.Armed) steps.Add(s.State.Step);
                    armed = s.State.Armed;
                }
            return steps;
        }

        // ---- Persistence ------------------------------------------------------------------------------------------------

        // app-flow "Settings survive a restart": the roll rate and the payload changed, the app quit and started again.
        [Test]
        public void TheRollRateAndThePayloadSurviveARestart()
        {
            string profile = Path.Combine(_dir, "profile");
            FcSettings edited = FcSettings.Default;
            edited.roll_srate = 30;
            FcSettingsStore.Save(profile, edited);
            SetupStore.Save(profile, new FlightChoices { Payload = 1.7, Legs = false, TimeOfDay = 5.25, Wind = WindLevel.Severe, Rain = Rain.Rain, StartPoint = "origin" });

            var problems = new List<string>();
            SessionInputs loaded = SessionInputs.FromProfile(profile, _spec, _materials, _materialsHash, problems);
            Assert.That(problems, Is.Empty);
            Assert.That(loaded.Settings.roll_srate, Is.EqualTo(30));
            FlightChoices c = loaded.Choices;
            Assert.That((c.Payload, c.Legs, c.TimeOfDay, c.Wind, c.Rain, c.StartPoint), Is.EqualTo((1.7, false, 5.25, WindLevel.Severe, Rain.Rain, "origin")));

            Rig rig = Make(i =>
            {
                i.Choices = loaded.Choices;
                i.Settings = loaded.Settings;
                i.Calibration = loaded.Calibration;
            });
            rig.Session.Start();
            rig.Run(50);
            rig.Session.EndFlight();
            LogHeader h = rig.Session.ReadSummary().Log.Header;
            h.ReadSettings(out FcSettings logged, new List<string>());
            Assert.That(logged.roll_srate, Is.EqualTo(30), "the flight flew the saved roll rate");
            Assert.That((h.Loadout.Payload, h.Loadout.Legs), Is.EqualTo((1.7, false)), "and the saved setup");

            File.WriteAllText(SetupStore.PathIn(profile), "{ not json");
            problems.Clear();
            loaded = SessionInputs.FromProfile(profile, _spec, _materials, _materialsHash, problems);
            Assert.That(problems.Count, Is.EqualTo(1), "a broken setup.json is named");
            Assert.That(loaded.Choices.Payload, Is.EqualTo(new FlightChoices().Payload), "and the default setup used");
            Assert.That(loaded.Settings.roll_srate, Is.EqualTo(30));
        }

        // w27 (docs/reviews/w27-liftoff-yaw.md): the pilot's own fc-settings.json, the text the Calibrate screen saved (format 3,
        // its eleven rows: roll and pitch 5 / 22 / 45, yaw 8 / 24 / 20, thr_mid 12, thr_expo 12), is read from the profile with no
        // problem and is what the flight flies: the session's setup hands it to the flight core unchanged, the rest the player
        // default's (since D-173 the 4UMA's yaw PIDs, 120 / 80); Betaflight's numbers come out of it (220 and 240 °/s at full
        // stick; the OSD's 42 %, rcData 1449 µs, a throttle command of 1387.6 µs on 12 / 12's table 1369 → 1462).
        [Test]
        public void ThePilotsSettingsFileIsTheOneFlown()
        {
            const string file = "{\n  \"format\": \"fpv450 fc settings 3\",\n  \"settings\": {\n"
                + "    \"roll_rc_rate\": 5,\n    \"roll_srate\": 22,\n    \"roll_expo\": 45,\n"
                + "    \"pitch_rc_rate\": 5,\n    \"pitch_srate\": 22,\n    \"pitch_expo\": 45,\n"
                + "    \"yaw_rc_rate\": 8,\n    \"yaw_srate\": 24,\n    \"yaw_expo\": 20,\n"
                + "    \"thr_mid\": 12,\n    \"thr_expo\": 12\n  }\n}\n";
            double[] expected = { 5, 22, 45, 5, 22, 45, 8, 24, 20, 12, 12 };
            string profile = Path.Combine(_dir, "profile");
            Directory.CreateDirectory(profile);
            File.WriteAllText(FcSettingsStore.PathIn(profile), file);
            var problems = new List<string>();
            SessionInputs inputs = SessionInputs.FromProfile(profile, _spec, _materials, _materialsHash, problems);
            var core = new FlightCore(SessionSetup.Build(inputs, 0x450F, out _, out _));
            FcSettings flown = core.Settings, rest = FcSettingsStore.PlayerDefault;
            Clauses.All(clause =>
            {
                clause.That(problems, Is.Empty, "the file reads with no problem");
                clause.That(FcSettingRow.Rates.Length, Is.EqualTo(expected.Length), "the Rates page's rows");
                for (int k = 0; k < FcSettingRow.Rates.Length; k++)
                {
                    FcSettingRow row = FcSettingRow.Rates[k];
                    clause.That(row.Get(flown), Is.EqualTo(expected[k]), row.Name + " flown as the file holds it");
                    row.Set(ref rest, expected[k]);
                }
                clause.That(flown, Is.EqualTo(rest), "the rest the player default's");
                clause.That((flown.p_yaw, flown.i_yaw), Is.EqualTo((120.0, 80.0)), "the 4UMA's yaw (D-173)");
                clause.That(core.Controller.SetpointOf(0, 1), Is.EqualTo(220).Within(1e-9), "roll at full stick, °/s");
                clause.That(core.Controller.SetpointOf(2, 1), Is.EqualTo(240).Within(1e-9), "yaw at full stick, °/s");
                clause.That(core.Controller.ThrottleCommandOf(0.449), Is.EqualTo(1387.6).Within(1e-9), "the OSD's 42 % on 12 / 12");
            });
        }

        // ---- The keyboard -----------------------------------------------------------------------------------------------

        [Test]
        public void TheKeyboardFliesOnlyWithoutARadio()
        {
            Rig rig = Make(i => i.KeyboardAllowed = true, radio: false);
            rig.Session.Start();
            Assert.That(rig.Session.Input, Is.EqualTo(InputSource.Keyboard));
            rig.Run(30);
            rig.Run(1, KeyboardKeys.ArmToggle);
            rig.Run(100);
            FlightCore core = rig.Session.Core;
            Assert.That(core.State.Armed, Is.True, "Enter arms");
            rig.Run(500, KeyboardKeys.ThrottleUp);
            rig.Run(1, KeyboardKeys.ArmToggle);
            rig.Run(20);
            Assert.That((core.State.Armed, rig.Session.State), Is.EqualTo((false, SessionState.Flying)), "Enter disarms, and the flight goes on (D-062)");
            rig.Session.EndFlight();
            PostFlight p = rig.Session.ReadSummary();
            Assert.That(p.Log.Header.Input, Is.EqualTo(InputSource.Keyboard));
            Assert.That(p.Lines(), Has.Member("keyboard: never tune from this flight"));

            Rig radio = Make(i => i.KeyboardAllowed = true);
            radio.Session.Start();
            Assert.That(radio.Session.Input, Is.EqualTo(InputSource.Radio), "a radio is connected: the keyboard does not fly");
            for (int n = 0; n < 20; n++)
            {
                radio.Run(1, KeyboardKeys.ArmToggle);
                radio.Run(20);
            }
            Assert.That(radio.Session.Core.State.Armed, Is.False);

            Rig none = Make(radio: false);
            Assert.Throws<InvalidOperationException>(() => none.Session.Start(), "no radio, and no keyboard in the pilot's build");
        }

        // The log header carries the host's ISA flags as tools/replay's Host.Isa writes them (LOG-04), so a replay of the
        // app's log on the same machine notes no ISA difference.
        [Test]
        public void TheLogHeaderCarriesTheHostsIsa()
        {
            Rig rig = Make(i => i.KeyboardAllowed = true, radio: false);
            rig.Session.Start();
            rig.Run(30);
            rig.Run(1, KeyboardKeys.ArmToggle);
            rig.Run(50);
            rig.Run(1, KeyboardKeys.ArmToggle);
            rig.Run(20);
            rig.Session.EndFlight();
            Assert.That(rig.Session.End.Kind, Is.EqualTo(FlightEndKind.Pilot));
            string isa = rig.Session.ReadSummary().Log.Header.Isa;
            TestContext.WriteLine("isa " + isa);
            Assert.That(isa, Is.EqualTo(HostIsa.Flags));
            Assert.That(isa, Does.StartWith("x64 sse2"), "the players are Windows x64");
#if NET5_0_OR_GREATER
            Assert.That(isa, Is.EqualTo(ReplayIsa()), "tools/replay's own detection, from .NET's intrinsics");
#endif
        }

#if NET5_0_OR_GREATER
        // tools/replay's Host.DetectIsa, verbatim (Unity's Mono has no System.Runtime.Intrinsics).
        static string ReplayIsa()
        {
            var flags = new List<string> { System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant() };
            if (System.Runtime.Intrinsics.X86.Sse2.IsSupported) flags.Add("sse2");
            if (System.Runtime.Intrinsics.X86.Sse41.IsSupported) flags.Add("sse4.1");
            if (System.Runtime.Intrinsics.X86.Avx.IsSupported) flags.Add("avx");
            if (System.Runtime.Intrinsics.X86.Avx2.IsSupported) flags.Add("avx2");
            if (System.Runtime.Intrinsics.X86.Fma.IsSupported) flags.Add("fma");
            if (System.Runtime.Intrinsics.X86.Avx512F.IsSupported) flags.Add("avx512f");
            if (System.Runtime.Intrinsics.Arm.AdvSimd.IsSupported) flags.Add("advsimd");
            return string.Join(" ", flags);
        }
#endif

        // ---- The flight thread ------------------------------------------------------------------------------------------

        [Test]
        public void TheFlightThreadRunsInRealTimeAndPauses()
        {
            var inputs = Inputs();
            inputs.Clock = HostClock.Instance;
            inputs.Threaded = true;
            inputs.KeyboardAllowed = true;
            using (var session = new FlightSession(inputs))
            {
                session.Start();
                long t0 = HostClock.Instance.NowUs();
                Frames(session, 600000);
                session.Pause();
                long steps = session.Core.State.Step;
                Thread.Sleep(200);
                session.Tick();
                Assert.That(session.Core.State.Step, Is.EqualTo(steps), "no step while paused");
                session.Resume();
                Frames(session, 300000);
                session.EndFlight();
                long endedUs = HostClock.Instance.NowUs();
                FlightSummary s = FlightSummary.Read(session.LogPath);
                // A stall past the lag cap on a loaded host drops its excess (p7h-step-budget 2.1): the log carries each drop.
                long dropped = 0;
                foreach (LoggedEvent e in s.Events)
                    if (e.Event.Kind == EventKind.Hitch && e.Event.Index == (byte)HitchCause.Drop) dropped += (long)e.Event.B;
                long flown = endedUs - session.StartUs - session.PausedUs - dropped;
                TestContext.WriteLine("on the flight thread: " + s.Steps + " steps in " + (flown / 1000) + " ms flown, a pause of " + (session.PausedUs / 1000)
                    + " ms, " + session.Hitches + " hitches; started " + ((session.StartUs - t0) / 1000.0).ToString("0.0") + " ms after Start returned");
                Assert.That(s.Complete, s.CutReason);
                Assert.That(s.Steps, Is.InRange(flown / 1000 - 30, flown / 1000 + 1), "about a step a ms");
                // No wall-time ceiling: a loaded host oversleeps (410 ms seen for the 200), and Resume moves a late schedule
                // further. The log decides: one Pause hitch, carrying exactly the shift the session applied.
                Assert.That(session.PausedUs, Is.GreaterThanOrEqualTo(190000), "the 200 ms sleep, less the timer's granularity");
                var pauses = s.Events.FindAll(e => e.Event.Kind == EventKind.Hitch && e.Event.Index == (byte)HitchCause.Pause);
                Assert.That(pauses.Count, Is.EqualTo(1), "the pause logged");
                Assert.That(pauses[0].Event.B, Is.EqualTo(session.PausedUs), "the log carries the pause the steps were moved by");
            }
        }

        // The host's readings off the scene's thread (host-readings-off-thread): the power mode's OS call waits 0.2–0.4 s, and
        // the plan's waits behind it; read at the header and at the close, they froze the picture at each start and end, two
        // freezes per R (EndFlight 250–290 ms at model 112). The session's watch reads them on its own thread. R's restart
        // (BeginRestart: the last flight's end) and the new flight's hand-over (FinishStart: Fly, its header) take the scene's
        // thread well under that, the first flight having warmed the code up, and the header and the close block still carry
        // the plan and the mode in force.
        [Test]
        public void HostReadingsLeaveTheScenesThreadAndKeepThePowerMode()
        {
            var inputs = Inputs();
            inputs.Clock = HostClock.Instance;
            inputs.Threaded = true;
            inputs.KeyboardAllowed = true;
            using (var session = new FlightSession(inputs))
            {
                bool windows = Environment.OSVersion.Platform == PlatformID.Win32NT;
                long until = HostClock.Instance.NowUs() + 10000000;
                while (windows && session.PowerMode == HostState.Unknown && HostClock.Instance.NowUs() < until) Thread.Sleep(10);
                string mode = session.PowerMode;
                if (windows) Assert.That(mode, Is.Not.EqualTo(HostState.Unknown), "the watch's first reading");

                session.Start();
                Frames(session, 300000);
                long t0 = HostClock.Instance.NowUs();
                Assert.That(session.BeginRestart(), "R");
                long endUs = HostClock.Instance.NowUs() - t0;
                long flyUs = -1;
                while (flyUs < 0)
                {
                    long t = HostClock.Instance.NowUs();
                    if (session.FinishStart()) flyUs = HostClock.Instance.NowUs() - t;
                    else Thread.Sleep(1);
                }
                Frames(session, 300000);
                session.EndFlight();
                TestContext.WriteLine("on the scene's thread: R's end " + (endUs / 1000.0).ToString("0.0") + " ms, the new flight's hand-over "
                    + (flyUs / 1000.0).ToString("0.0") + " ms; power mode " + mode);
                Assert.That(endUs, Is.LessThan(SceneThreadBoundUs), "R's end of the last flight (EndFlight)");
                Assert.That(flyUs, Is.LessThan(SceneThreadBoundUs), "the new flight's hand-over (Fly)");

                FlightSummary s = FlightSummary.Read(session.LogPath);
                Assert.That(s.Complete, s.CutReason);
                Assert.That((s.Header.Host.PowerMode, s.Closing.Host.PowerMode), Is.EqualTo((mode, mode)), "the mode in force at the start and at the close");
                Assert.That(s.Closing.Host.PowerPlan, Is.EqualTo(s.Header.Host.PowerPlan));
                if (windows) Assert.That(s.Header.Host.PowerPlan, Is.Not.EqualTo(HostState.Unknown), "the plan read with it");
            }
        }

        // Measured on a loaded host (.NET): R's end 10–25 ms, the hand-over 3–6 ms. Four times the worst, and under half the
        // power mode's one call (0.22–0.39 s), which a reading back on the scene's thread would add.
        const long SceneThreadBoundUs = 100000;

        // The power watch reads at the OS's change notices, never on a timer (host-readings-off-thread, the review: re-read every
        // 5 s, the plan and mode cost the OS's power service 4 % of a core all through a flight). Once its first reads are in,
        // a session at rest and a flight take none; each notice takes one. The notices come through the callbacks' own entry
        // points, the power mode left as it is: the OS's own would need the pilot's mode switched.
        [Test]
        public void ThePowerWatchReadsOnlyAtTheOsNotices()
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) Assert.Ignore("the power plan and mode are read on Windows only");
            var inputs = Inputs();
            inputs.Clock = HostClock.Instance;
            inputs.Threaded = true;
            inputs.KeyboardAllowed = true;
            using (var session = new FlightSession(inputs))
            {
                int reads = SettledReads(session);
                string mode = session.PowerMode;
                Assert.That(HostReadings.PowerWatch.Notified, "the OS took both registrations");

                Frames(session, 2000000);
                session.Start();
                Frames(session, 3000000);
                session.EndFlight();
                TestContext.WriteLine("reads: " + reads + " as the session settled, " + HostReadings.PowerWatch.Reads + " after 2 s at rest and a 3 s flight");
                Assert.That(HostReadings.PowerWatch.Reads, Is.EqualTo(reads), "no read while nothing changes");

                HostReadings.PowerWatch.ModeChanged(1, IntPtr.Zero);
                Assert.That(ReadsAfter(reads), Is.EqualTo(reads + 1), "one read at the mode's notice");
                Assert.That(HostReadings.PowerWatch.PlanChanged(IntPtr.Zero, 0x8013, IntPtr.Zero), Is.EqualTo(0u), "ERROR_SUCCESS to the OS");
                Assert.That(ReadsAfter(reads + 1), Is.EqualTo(reads + 2), "one read at the plan's notice (PBT_POWERSETTINGCHANGE)");
                Assert.That(session.PowerMode, Is.EqualTo(mode), "the mode as it was");
            }
        }

        // The watch's reads once its first are in and none has come for a second (each registration sends a notice as it is
        // made, and one during a read takes one more).
        static int SettledReads(FlightSession session)
        {
            long until = HostClock.Instance.NowUs() + 10000000;
            while (session.PowerMode == HostState.Unknown && HostClock.Instance.NowUs() < until) Thread.Sleep(10);
            Assert.That(session.PowerMode, Is.Not.EqualTo(HostState.Unknown), "the watch's first read");
            int reads = HostReadings.PowerWatch.Reads;
            long quietSince = HostClock.Instance.NowUs();
            while (HostClock.Instance.NowUs() - quietSince < 1000000)
            {
                Assert.That(HostClock.Instance.NowUs(), Is.LessThan(until), "the first reads settle");
                Thread.Sleep(10);
                if (HostReadings.PowerWatch.Reads == reads) continue;
                reads = HostReadings.PowerWatch.Reads;
                quietSince = HostClock.Instance.NowUs();
            }
            return reads;
        }

        // The watch's reads once one more than these has come (within 5 s), and half a second on, so a second would show.
        static int ReadsAfter(int reads)
        {
            long until = HostClock.Instance.NowUs() + 5000000;
            while (HostReadings.PowerWatch.Reads == reads && HostClock.Instance.NowUs() < until) Thread.Sleep(10);
            Thread.Sleep(500);
            return HostReadings.PowerWatch.Reads;
        }

        static void Frames(FlightSession session, long us)
        {
            long until = HostClock.Instance.NowUs() + us;
            while (HostClock.Instance.NowUs() < until)
            {
                session.Tick();
                Thread.Sleep(4);
            }
        }

        // ---- The rig ----------------------------------------------------------------------------------------------------

        SessionInputs Inputs() => new SessionInputs
        {
            Drone = _spec,
            Materials = _materials,
            MaterialsHash = _materialsHash,
            LogFolder = Path.Combine(_dir, "flights"),
            Build = "inputtests",
        };

        Rig Make(Action<SessionInputs> edit = null, bool radio = true)
        {
            var rig = new Rig { Clock = new ManualClock { Now = 1000000 } };
            if (radio) rig.Plugged = rig.Radio = new TestRadio(rig.Clock);
            rig.Reader = new RadioReader(() => rig.Plugged);
            SessionInputs inputs = Inputs();
            inputs.Reader = rig.Reader;
            inputs.Clock = rig.Clock;
            inputs.Threaded = false;
            ulong seed = 0x5E55;
            inputs.NewSeed = () => ++seed;
            edit?.Invoke(inputs);
            rig.Session = new FlightSession(inputs);
            rig.Run(10); // the radio opens and reports
            return rig;
        }

        sealed class Rig
        {
            public ManualClock Clock;
            public TestRadio Radio;
            public IRadioDevice Plugged;
            public RadioReader Reader;
            public FlightSession Session;
            public double Distance;
            long _lastStep = -1;
            Double3 _last;

            /// <summary>ms of the input thread's passes and the session's frames, a pass and a frame each ms; stops at the end.</summary>
            public void Run(int ms, KeyboardKeys keys = KeyboardKeys.None)
            {
                for (int i = 0; i < ms; i++)
                {
                    Clock.Now += FlightCore.StepUs;
                    if (Radio != null && Radio.Lost && Plugged == Radio) Plugged = null; // the cable stays out
                    Reader.Pump(0);
                    Session.Tick(keys);
                    if (Session.State == SessionState.Flying || Session.State == SessionState.Ended) Track();
                    if (Session.State == SessionState.Ended) return;
                }
            }

            /// <summary>The switch off, then on with the throttle down.</summary>
            public void ArmCycle()
            {
                Radio.Throttle = 0;
                Radio.Arm = false;
                Run(30);
                Radio.Arm = true;
                Run(30);
                Assert.That(Session.Core.State.Armed, "armed");
            }

            /// <summary>The arm, then the wait a pilot gives the motors to reach their idle before the first throttle (IdleWait).</summary>
            public void ArmToIdle()
            {
                ArmCycle();
                Run(IdleWait);
            }

            /// <summary>ms from the arm to the first throttle of a script that needs the drone to lift at once: the flown ESC's own time from
            /// the arm to the idle on drone.json's motors (EscProtectionTests.ArmToIdle: 0.30 s since w27-pilot-flight 1.10f, on Bluejay
            /// 0.19.2's start; 0.75 s from 1.6a to it, its power off for 0.1 s and its start at 2 % of duty; about 0.2 s before) and 0.1 s
            /// of margin, for the motors' own spread.</summary>
            static readonly int IdleWait = (int)Math.Ceiling(1000 * (EscProtectionTests.ArmToIdle() + 0.1));

            // The published poses' path, step by step.
            void Track()
            {
                ref readonly PosePair pair = ref Session.Poses.Read();
                if (pair.Current.Step == _lastStep) return;
                if (_lastStep >= 0 && pair.Current.Step == _lastStep + 1) Distance += (pair.Current.Position - _last).Length();
                _lastStep = pair.Current.Step;
                _last = pair.Current.Position;
            }
        }

        sealed class ManualClock : IHostClock
        {
            public long Now;
            public int ReadMs; // each read takes this long in wall time, so a flight thread's steps do (they read it three times)

            public long NowUs()
            {
                if (ReadMs > 0) Thread.Sleep(ReadMs);
                return Now;
            }
        }

        // The TX12's layout (8 axes 0–2047, AETR and the arm on ch5, RawStickMap's), reporting every 2 ms on the clock.
        sealed class TestRadio : IRadioDevice
        {
            public const string DeviceName = "RadioMaster TX12 (test)";

            static readonly RadioAxis[] Tx12 =
            {
                new RadioAxis(1, 0x30, 0, 2047), new RadioAxis(1, 0x31, 0, 2047), new RadioAxis(1, 0x32, 0, 2047), new RadioAxis(1, 0x33, 0, 2047),
                new RadioAxis(1, 0x34, 0, 2047), new RadioAxis(1, 0x35, 0, 2047), new RadioAxis(1, 0x36, 0, 2047), new RadioAxis(1, 0x36, 0, 2047),
            };

            readonly ManualClock _clock;
            long _next = long.MinValue;
            public double Throttle; // 0–1
            public double Pitch; // −1–1; roll and yaw centred
            public bool Arm, Lost;
            public bool Restart; // channel 6 at its top, else at its middle as before

            public TestRadio(ManualClock clock) => _clock = clock;

            public string Name => DeviceName;
            public InputSource Source => InputSource.Radio;
            public RadioAxis[] Axes => Tx12;
            public int ButtonCount => 24;

            public RadioRead Read(RadioReport report, int timeoutMs)
            {
                report.HostUs = _clock.Now;
                if (Lost) return RadioRead.Lost;
                if (_clock.Now < _next) return RadioRead.Timeout;
                _next = _clock.Now + 2000;
                report.Axes[0] = report.Axes[3] = 1024;
                report.Axes[1] = (int)Math.Round(1023.5 + Pitch * 1023.5);
                report.Axes[2] = (int)Math.Round(Throttle * 2047);
                report.Axes[4] = Arm ? 2047 : 0;
                for (int i = 5; i < 8; i++) report.Axes[i] = 1024;
                if (Restart) report.Axes[5] = 2047;
                report.Buttons = 0;
                return RadioRead.Report;
            }

            public void Dispose()
            {
            }
        }

        static ShapeGeometry Box(Double3 centre, Double3 half, ushort material) => new ShapeGeometry
        {
            Kind = ShapeKind.Box, Center = centre, AxisX = new Double3(1, 0, 0), AxisY = new Double3(0, 1, 0), AxisZ = new Double3(0, 0, 1),
            HalfExtents = half, Material = material,
        };

        static string RepositoryRoot() =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(RepositoryFile("maps/test-range/placements.json")), "..", ".."));

        // A repository file, found up from this file's own path (the .NET tools compile it in place) or from Unity's
        // project folder (unity/, the editor's working directory).
        static string RepositoryFile(string relative, [CallerFilePath] string here = "")
        {
            var dirs = new List<string> { Directory.GetCurrentDirectory() };
            if (!string.IsNullOrEmpty(here)) dirs.Insert(0, Path.GetDirectoryName(Path.GetFullPath(here)));
            foreach (string start in dirs)
                for (DirectoryInfo d = new DirectoryInfo(start); d != null; d = d.Parent)
                    if (File.Exists(Path.Combine(d.FullName, relative)))
                        return Path.Combine(d.FullName, relative);
            Assert.Fail(relative + " was not found up from " + here);
            return null;
        }
    }
}
