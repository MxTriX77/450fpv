using System.IO;
using Fpv450.App;
using Fpv450.App.Session;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;
using NUnit.Framework;
using UnityEngine;
using Part = Fpv450.App.LegPlacement.Part;

namespace Fpv450.Tests.App
{
    // p7g-legs 1.5: the legs as the app draws them (LegPlacement, LegView), against the contact model's own shapes and the
    // loose pieces' builds, on the repository's drone over the floor: four separate legs (w17-four-legs), each a tube in its
    // printed socket ending in its own tip, no T-joint or skid.
    public sealed class LegPlacementTests
    {
        const int rr = 0, fr = 1, rl = 2, fl = 3; // Corners order
        const double Tolerance = 1e-12; // m and rad: the drawing's sin and cos against DetMath's

        static DroneSpec _spec;
        static MaterialRow[] _materials;
        static ulong _hash;

        [OneTimeSetUp]
        public void LoadDrone()
        {
            _spec = DroneSpec.Parse(File.ReadAllText(AppData.File(AppData.DroneFile)));
            _materials = PhysicsMaterials.Parse(File.ReadAllText(AppData.File(PhysicsMaterials.RelativePath)), out _hash);
        }

        // A flight's core on the floor, its setup changed by adjust; disarmed, the throttle cut.
        static FlightCore Core(ulong seed, System.Action<FlightSetup> adjust = null)
        {
            var inputs = new SessionInputs { Drone = _spec, Materials = _materials, MaterialsHash = _hash, Choices = new FlightChoices { Legs = true }, Adjust = adjust };
            return new FlightCore(SessionSetup.Build(inputs, seed, out _, out _));
        }

        static PoseFrame Pose(FlightCore core)
        {
            core.GetPose(out PoseFrame pose);
            return pose;
        }

        static void Near(Double3 a, Double3 b, string what) => Assert.That((a - b).Length(), Is.LessThan(Tolerance), what + ": " + a + " against " + b);

        // Each shape of corner c's leg, its tube and its tip, as the contact model has placed it, against the drawing's move of its
        // build by the leg's Leg part; its tube on.
        static void ShapesAsDrawn(FlightCore core, in PoseFrame pose, int c)
        {
            ContactModel m = core.Contacts;
            LegDamageSpec legs = m.Spec.Legs;
            Assert.That(LegPlacement.Corner(pose, c), Is.EqualTo(CornerState.None), "corner " + c + "'s tube on");
            LegPlacement.Place place = LegPlacement.Of(pose, legs, Part.Leg, c);
            Assert.That((place.Drawn, place.Slot), Is.EqualTo((true, -1)), "corner " + c + "'s leg drawn on the drone");
            int tube = 0, tip = 0;
            for (int i = 0; i < m.ShapeCount; i++)
            {
                ContactShape b = m.Base(i);
                if (b.Part != legs.Parts[c] || m.ShapeOff(i)) continue;
                Near(place.Body.Apply(b.A), m.Shape(i).A, b.Name + "'s A");
                Near(place.Body.Apply(b.B), m.Shape(i).B, b.Name + "'s B");
                if (b.Role == ContactRole.Support) tip++;
                else tube++;
            }
            Assert.That((tube > 0, tip), Is.EqualTo((true, 1)), "corner " + c + "'s tube and its tip checked");
        }

        [Test]
        public void ASetLegIsDrawnWhereItsShapesAre()
        {
            // The front right leg bent across and along and twisted in its clamp (FlightCore's test hook), in the air: its tube
            // and its tip turn about its clamp's edge as the contact model turns its shapes, by LegDamage.SetRotation.
            FlightCore core = Core(5, s => s.StartPosition = s.StartPosition + new Double3(0, 1, 0));
            var set = new Double3(0.04, -0.03, -0.06);
            core.PresetLeg(fr, set);
            core.Advance(StickSample.Neutral);
            PoseFrame pose = Pose(core);
            LegDamage law = core.Contacts.Legs;
            Near(LegPlacement.SetRotation(pose.LegSet[fr]), law.SetRotation(fr), "the set's rotation is LegDamage.SetRotation");
            Assert.That(pose.LegSet[fr], Is.EqualTo(law.Set(fr)), "the pose carries the set");
            ShapesAsDrawn(core, pose, fr);
            Assert.That(LegPlacement.Of(pose, core.Contacts.Spec.Legs, Part.Stub, fr).Body.Apply(new Double3(1, 2, 3)), Is.EqualTo(new Double3(1, 2, 3)),
                "the stub stays straight in the clamp");
            for (int c = rr; c <= fl; c++)
                if (c != fr)
                    Assert.That(LegPlacement.Of(pose, core.Contacts.Spec.Legs, Part.Leg, c).Body.Apply(new Double3(1, 2, 3)), Is.EqualTo(new Double3(1, 2, 3)),
                        "an unbent leg exactly as built");
        }

        [Test]
        public void AMissingLegIsGoneWithItsStub()
        {
            // The rear left leg off (the test hook) and the front left one bent, in the air: rear left's tube left its socket
            // whole, so its stub and its leg are not drawn and every shape of it is off; nothing hangs from another leg (no skid);
            // front left is drawn where the contact model has its shapes.
            FlightCore core = Core(5, s => s.StartPosition = s.StartPosition + new Double3(0, 1, 0));
            LegDamageSpec legs = core.Contacts.Spec.Legs;
            Assert.That(legs.Sibling, Is.All.EqualTo(-1), "four separate legs: no skid between two");
            core.PresetLeg(fl, new Double3(-0.05, 0.02, 0.03));
            core.RemoveLeg(rl);
            core.Advance(StickSample.Neutral);
            PoseFrame pose = Pose(core);
            Assert.That(LegPlacement.Corner(pose, rl), Is.EqualTo(CornerState.TubeGone));
            Assert.That(LegPlacement.Of(pose, legs, Part.Leg, rl).Drawn, Is.False, "its tube gone");
            Assert.That(LegPlacement.Of(pose, legs, Part.Stub, rl).Drawn, Is.False, "with its stub: it slid out of the socket");
            ContactModel m = core.Contacts;
            int off = 0;
            for (int i = 0; i < m.ShapeCount; i++)
                if (m.Base(i).Part == legs.Parts[rl])
                {
                    Assert.That(m.ShapeOff(i), m.Base(i).Name + " gone with it");
                    off++;
                }
            Assert.That(off, Is.GreaterThan(1), "its tube and its tip");
            ShapesAsDrawn(core, pose, fl);
        }

        // The summary's flight (SessionTests.TheSummaryNamesTheDamage): dropped at 1.0 m/s and carried at 1.5 m/s towards its
        // front left onto a steel kerb 8 mm tall under the rear left foot, seed 8 (on the skids: seed 3 until model 50, seed 14
        // until model 99, seed 38 level at 1.4 m/s until model 105; on the four legs towards the front right, seed 7, until the
        // sockets' law of model 116, on which that drop frees no rear left leg on any of seeds 1–20). Here rear left slides out of
        // its socket on the kerb and flies whole, front left cracks and keeps 6.35° of set, rear right cracks and stays on, and
        // front right comes off on the ground. The margin, at model 130: it holds dropped at 0.90–1.10 m/s, carried at 1.40–1.60
        // m/s, on a kerb 7–10 mm tall, from 1–7 mm over it, and on seeds 3, 9 and 15 of 1–20 as well (front left's set above 5.8°
        // but for 0.01–0.05° at 1.05 m/s and over, and at 1.45 m/s and under, and 0.45° on seed 15); on a 6 mm kerb, or from
        // 12 mm over it, rear left stays on.
        static FlightCore Kerb(int steps)
        {
            const double kerb = 0.008, drop = 1.0, across = 1.5;
            FlightCore core = Core(8, s =>
            {
                Double3 foot = s.Contacts.Legs.Foot[rl], to = s.Contacts.Legs.Foot[fl] - foot;
                to = new Double3(to.X, 0, to.Z) * (1 / System.Math.Sqrt(to.X * to.X + to.Z * to.Z));
                s.StartPosition = s.StartPosition + new Double3(0, kerb + 0.002, 0);
                s.StartVelocity = new Double3(0, -drop, 0) + to * across;
                s.RuntimeObjects = new[]
                {
                    new RuntimeObject("kerb", new[]
                    {
                        new ShapeGeometry
                        {
                            Kind = ShapeKind.Box, Center = new Double3(s.StartPosition.X + foot.X, kerb / 2, s.StartPosition.Z + foot.Z),
                            AxisX = new Double3(1, 0, 0), AxisY = new Double3(0, 1, 0), AxisZ = new Double3(0, 0, 1),
                            HalfExtents = new Double3(0.05, kerb / 2, 0.015), Material = s.World.Query.MaterialId("steel"),
                        },
                    }),
                };
            });
            for (int k = 0; k < steps; k++) core.Advance(StickSample.Neutral);
            return core;
        }

        [Test]
        public void ALostLegFliesWholeAndIsDrawnWhereItFlies()
        {
            FlightCore core = Kerb(1500);
            PoseFrame pose = Pose(core);
            LegDamageSpec legs = core.Contacts.Spec.Legs;
            Assert.That(LegPlacement.Corner(pose, rl), Is.EqualTo(CornerState.TubeGone), "rear left slid out of its socket");
            Assert.That(pose.LegSet[fl], Is.EqualTo(core.Contacts.Legs.Set(fl)).And.Not.EqualTo(default(Double3)), "the pose carries front left's set");
            ShapesAsDrawn(core, pose, fl); // the bent front left, still on

            LegPlacement.Place leg = LegPlacement.Of(pose, legs, Part.Leg, rl), stub = LegPlacement.Of(pose, legs, Part.Stub, rl);
            Assert.That((leg.Drawn, leg.Slot >= 0), Is.EqualTo((true, true)), "its tube flies in a piece");
            Assert.That((stub.Drawn, stub.Slot), Is.EqualTo((true, leg.Slot)), "with its stub: the whole tube");
            int slot = leg.Slot;
            Assert.That(core.Loose.PartsOf(slot), Is.EqualTo(1 << rl), "the piece: the whole tube");
            Assert.That(pose.Loose[slot].Position, Is.EqualTo(core.Loose.State(slot).Position));

            // The piece's centre of mass in its frame is the tube's as built, turned by the leg's set as it left: the drawing's
            // move of it.
            MassModel built = _spec.BuildMass(new Loadout { Payload = 1.0, Legs = true });
            Double3 centre = built.Part(legs.Parts[rl]).Position;
            Assert.That((leg.Body.Apply(centre) - core.Loose.Body(slot).CenterOfMass).Length(), Is.LessThan(1e-9), "drawn as it flies");

            // In the drone's frame the piece is where the pose puts it in the world.
            Rigid inBody = LegPlacement.Piece(pose, pose.Loose[slot]).After(leg.Body);
            Double3 world = pose.Position + pose.Attitude.Rotate(inBody.Apply(centre));
            Near(world, pose.Loose[slot].Position + pose.Loose[slot].Attitude.Rotate(core.Loose.Body(slot).CenterOfMass), "the piece's centre in the world");
        }

        [Test]
        public void TheViewMovesTheModelsLegParts()
        {
            // A model with D01's names for the parts (no meshes needed): bound by name, each part moved and shown or hidden by the
            // pose; a part that is not a leg's is left alone; the next flight's model binds afresh, its legs intact.
            FlightCore core = Kerb(1500);
            PoseFrame pose = Pose(core);
            LegDamageSpec legs = core.Contacts.Spec.Legs;
            var model = new GameObject("D01_legs_on");
            try
            {
                Transform Child(string name)
                {
                    var t = new GameObject(name).transform;
                    t.SetParent(model.transform, false);
                    return t;
                }
                Transform bentLeg = Child("D01_legs_on_LOD0_leg_fl"), bentStub = Child("D01_legs_on_LOD1_stub_fl"), lostLeg = Child("D01_legs_on_LOD0_leg_rl"),
                    lostStub = Child("D01_legs_on_LOD2_stub_rl"), body = Child("D01_legs_on_LOD0"), pack = Child("D01_legs_on_LOD0_coil_pack");
                var view = new LegView();
                view.Bind(model, legs);
                Assert.That(view.Count, Is.EqualTo(4), "the four leg parts, not the body or the coil's pack");
                view.Draw(pose);

                Rigid set = LegPlacement.Set(pose, legs, fl);
                Assert.That((bentLeg.localPosition - V(set.T)).magnitude, Is.LessThan(1e-6f), "the bent leg moved by its set");
                Assert.That(Quaternion.Angle(bentLeg.localRotation, Q(set.Q)), Is.LessThan(1e-3f));
                Assert.That(bentLeg.localRotation, Is.Not.EqualTo(Quaternion.identity), "turned");
                Assert.That(bentStub.gameObject.activeSelf && bentStub.localPosition == Vector3.zero && bentStub.localRotation == Quaternion.identity,
                    "its stub straight in the socket, where it was built");
                LegPlacement.Place lost = LegPlacement.Of(pose, legs, Part.Leg, rl);
                Rigid flies = LegPlacement.Piece(pose, pose.Loose[lost.Slot]).After(lost.Body);
                Assert.That(lostLeg.gameObject.activeSelf && (lostLeg.localPosition - V(flies.T)).magnitude < 1e-5f, "the lost leg's piece where it flies");
                Assert.That(lostStub.gameObject.activeSelf && (lostStub.localPosition - V(flies.T)).magnitude < 1e-5f, "its stub with it");
                Assert.That((body.localPosition, body.localRotation, pack.localPosition), Is.EqualTo((Vector3.zero, Quaternion.identity, Vector3.zero)), "the rest untouched");

                // R: a new flight's pose, its legs intact; the view bound to it draws every part as built.
                FlightCore again = Core(4);
                again.Advance(StickSample.Neutral);
                foreach (Transform t in new[] { bentLeg, bentStub, lostLeg, lostStub })
                {
                    t.localPosition = Vector3.zero;
                    t.localRotation = Quaternion.identity;
                    t.gameObject.SetActive(true);
                }
                view.Bind(model, again.Contacts.Spec.Legs);
                view.Draw(Pose(again));
                foreach (Transform t in new[] { bentLeg, bentStub, lostLeg, lostStub })
                    Assert.That((t.gameObject.activeSelf, t.localPosition, t.localRotation), Is.EqualTo((true, Vector3.zero, Quaternion.identity)), t.name + " intact");
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }

        [Test]
        public void TheViewBindsD01sPartsAtEveryLod()
        {
            // The flight's legs-on D01 as FlightScene draws it (an instance under the body): its root in the body's frame, every
            // LOD's leg parts bound (on four legs a stub and a leg a corner: 32), and each LOD's parts drawn alike: rear left's
            // tube and stub gone, front left's and front right's legs turned by their sets about their straight stubs, rear right
            // as built.
            DroneModels models = DroneModels.Load();
            Assert.That(models != null && models.legsOn != null, "ProjectSetup.Apply's D01 prefabs");
            FlightCore core = Core(5, s => s.StartPosition = s.StartPosition + new Double3(0, 1, 0));
            LegDamageSpec legs = core.Contacts.Spec.Legs;
            core.PresetLeg(fl, new Double3(-0.05, 0.02, 0.03));
            core.PresetLeg(fr, new Double3(0.04, -0.03, -0.06));
            core.RemoveLeg(rl);
            core.Advance(StickSample.Neutral);
            PoseFrame pose = Pose(core);
            GameObject model = Object.Instantiate(models.legsOn);
            try
            {
                Assert.That((model.transform.localPosition, model.transform.localRotation, model.transform.localScale), Is.EqualTo((Vector3.zero, Quaternion.identity, Vector3.one)),
                    "the model's root is the body's frame");
                var view = new LegView();
                view.Bind(model, legs);
                Assert.That(view.Count, Is.EqualTo(4 * 4 * 2), "every LOD's leg parts");
                view.Draw(pose);
                Transform Part(int q, string kind, int c) => model.transform.Find($"{models.legsOn.name}_LOD{q}_{kind}_{LegDamage.Names[c]}");
                void At(Transform t, Rigid move, string what)
                {
                    Assert.That(t.gameObject.activeSelf, what + " drawn");
                    Assert.That((t.localPosition - V(move.T)).magnitude, Is.LessThan(1e-6f), what + " moved");
                    Assert.That(Quaternion.Angle(t.localRotation, Q(move.Q)), Is.LessThan(1e-3f), what + " turned");
                }
                for (int q = 0; q < 4; q++)
                {
                    string lod = "LOD" + q + " ";
                    Assert.That(Part(q, "leg", rl).gameObject.activeSelf || Part(q, "stub", rl).gameObject.activeSelf, Is.False, lod + "rear left's tube and stub gone");
                    foreach (int c in new[] { fl, fr })
                    {
                        At(Part(q, "leg", c), LegPlacement.Set(pose, legs, c), lod + LegDamage.Names[c] + "'s leg");
                        At(Part(q, "stub", c), Rigid.Identity, lod + LegDamage.Names[c] + "'s stub, straight");
                    }
                    foreach (string kind in new[] { "stub", "leg" })
                        At(Part(q, kind, rr), Rigid.Identity, lod + "rear right's " + kind + ", as built");
                }
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }

        static Vector3 V(Double3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
        static Quaternion Q(Quat q) => new Quaternion((float)q.X, (float)q.Y, (float)q.Z, (float)q.W);
    }
}
