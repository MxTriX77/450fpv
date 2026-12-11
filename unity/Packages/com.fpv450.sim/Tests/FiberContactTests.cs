using System;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tether;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    /// <summary>fiber-tether's 1.7 scenarios (p7d-tether design 6 and 12): the fiber's contacts (FiberContactScenarios).</summary>
    public class FiberContactTests
    {
        // w17-four-legs 1.3: model 105's drone on its skids (the fixture), the file this was written on, until the four legs' tubes are refined (photo W).
        static DroneSpec Spec => SkidsDrone.Spec();

        static void Print(string s) => TestContext.WriteLine(s);

        // "The bend is the elastica's": at 0.05, 0.2, 0.5 and 2 N, turning 15°, 45°, 90° and 180°, over a point edge and 2 mm and
        // 6 mm radii: the logged bend radius equals max(R_edge + c, √(EI/T)/(2·sin(θ/4))) within 1e-9 relative, and the stress
        // E·r/R_eff + T/A_g likewise, both at the logged turn and tension (the elastica over a point edge, the fortifications
        // reading §2.1).
        [Test]
        public void TheBendIsTheElasticas()
        {
            TetherTable t = TetherScenarios.Table();
            double ei = t.Number("fiber.bending_stiffness_n_m2"), c = t.Number("fiber.coating_thickness_m"), e = t.Number("fiber.youngs_modulus_pa");
            double r = t.Number("fiber.glass_diameter_m") / 2, ag = t.Number("fiber.glass_area_m2");
            double worstR = 0, worstS = 0, worstTurn = 0, worstTension = 0;
            int capped = 0, cases = 0;
            foreach (double edge in new[] { 0, 0.002, 0.006 })
                foreach (double tension in new[] { 0.05, 0.2, 0.5, 2 })
                    foreach (double degrees in new[] { 15.0, 45, 90, 180 })
                    {
                        FiberContactScenarios.Bend b = FiberContactScenarios.BendOver(tension, degrees, edge);
                        Assert.That(b.Logged, Is.True, "FiberContact logged");
                        double expected = Math.Max(edge + c, Math.Sqrt(ei / b.LoggedTension) / (2 * Math.Sin(b.LoggedTurn / 4)));
                        double stress = e * r / expected + b.LoggedTension / ag;
                        worstR = Math.Max(worstR, Math.Abs(b.LoggedRadius / expected - 1));
                        worstS = Math.Max(worstS, Math.Abs(b.Stress / stress - 1));
                        worstTurn = Math.Max(worstTurn, Math.Abs(b.LoggedTurn - b.Turn));
                        worstTension = Math.Max(worstTension, Math.Abs(b.LoggedTension / tension - 1));
                        if (expected == edge + c) capped++;
                        cases++;
                        if (degrees == 90 && tension == 0.2)
                            Print($"edge {edge * 1000:F0} mm, 0.2 N at 90°: R_eff {b.LoggedRadius * 1000:F4} mm, σ {b.Stress / 1e9:F4} GPa");
                    }
            Print($"{cases} cases ({capped} at the arris' cap R_edge + c): R_eff within {worstR:E2}, σ within {worstS:E2} of the law; "
                + $"the logged turn within {worstTurn:E2} rad and tension within {worstTension:E2} of the case's");
            Assert.That(worstR, Is.LessThanOrEqualTo(1e-9));
            Assert.That(worstS, Is.LessThanOrEqualTo(1e-9));
            Assert.That(capped, Is.GreaterThan(0), "both branches of the law are met");
            Assert.That(capped, Is.LessThan(cases));
            Assert.That(worstTurn, Is.LessThan(1e-3), "premise: the case's turn");
            Assert.That(worstTension, Is.LessThan(1e-2), "premise: the case's tension");
        }

        // "A segment far from everything is not queried": trailing from 50 m up at 20 m/s, each segment is queried at most once
        // per 25 steps and never after its certificate has run out; and a shape 0.4 m beside a segment is met in the step the
        // segment first reaches it.
        [Test]
        public void ASegmentFarFromEverythingIsNotQueried()
        {
            FiberContactScenarios.Certificate c = FiberContactScenarios.HighCruise(Spec);
            Print($"trailing at 20 m/s {c.Height:F1} m up (the line down to {c.Lowest:F2} m): {c.Queries} queries over {c.Steps} steps of {c.Segments} segments, "
                + $"{(double)c.Queries / c.Steps:F2} a step; the least gap between two queries of one segment {c.LeastGap} steps; expired and not queried {c.MissedExpiries}");
            Assert.That(c.Height, Is.GreaterThan(45), "premise: up high");
            Assert.That(c.LeastGap, Is.GreaterThanOrEqualTo(25));
            Assert.That(c.MissedExpiries, Is.EqualTo(0));
            Assert.That(c.Queries, Is.GreaterThan(0));

            FiberContactScenarios.Pole p = FiberContactScenarios.PoleBeside(Spec);
            Print($"the pole {p.PlacedAt:F3} m beside the hanging line's segment: reached at step {p.Reached}, its first FiberContact at step {p.Met}, pressing when reached {p.PressingWhenReached}; "
                + $"the deepest a segment went into it {p.Deepest * 1000:F3} mm; within the margin {p.NearSteps} steps, queried in {p.NearQueried}");
            Assert.That(p.PlacedAt, Is.EqualTo(0.4).Within(0.02), "premise: placed 0.4 m beside a segment");
            Assert.That(p.Reached, Is.GreaterThan(0), "premise: the line reaches the pole");
            Assert.That(p.Met, Is.GreaterThan(0).And.LessThanOrEqualTo(p.Reached), "met by the step the segment reaches it");
            Assert.That(p.Deepest, Is.LessThan(1e-3));
            Assert.That(p.NearQueried, Is.EqualTo(p.NearSteps), "a segment within the margin of a shape is examined every step (its query or its near list)");
        }

        // "The near lists change no bit" (w3-farmland-ground 2.1, L6): a line dragged through S04's straw and one held on the
        // yard's gate and house, each flown twice in lockstep, the second with the near lists off (every segment the certificate
        // does not clear takes the whole query, as before 2.1): every step's record and events are the same bits, while the near
        // lists' flight makes a fraction of the whole queries.
        [TestCase("straw", 10.0)]
        [TestCase("yard", 12.0)]
        public void TheNearListsChangeNoBit(string spot, double seconds)
        {
            FiberContactScenarios.NearDiff d = FiberContactScenarios.NearListsAgainstQueries(Spec, spot, seconds);
            Print($"{spot}: {d.Steps} steps in lockstep, the first differing {d.FirstDiffer}; node-steps held by a shape {d.Held}; whole queries "
                + $"{d.Queries} with the near lists ({d.Checks} one-shape checks) against {d.ReferenceQueries} without");
            Assert.That(d.Held, Is.GreaterThan(1000), "premise: the line rests on shapes");
            Assert.That(d.FirstDiffer, Is.EqualTo(-1), "every record and event the same bits");
            Assert.That(d.Steps, Is.EqualTo((long)(seconds * 1000)));
            Assert.That(d.Queries, Is.LessThan(d.ReferenceQueries / 2), "the lists spare most whole queries");
        }

        // "The certificate changes no bit" (w3-farmland-ground 2.2, model 82): the same two flights in lockstep, the second without
        // the clearance certificate (every segment answered every step). A certified segment's ends may move the margin less
        // KeepGap, so no shape comes within KeepGap of it unasked: every step's record and events are the same bits.
        [TestCase("straw", 10.0)]
        [TestCase("yard", 12.0)]
        public void TheCertificateChangesNoBit(string spot, double seconds)
        {
            FiberContactScenarios.NearDiff d = FiberContactScenarios.NearListsAgainstQueries(Spec, spot, seconds, certificates: true);
            Print($"{spot}: {d.Steps} steps in lockstep, the first differing {d.FirstDiffer}; whole queries {d.Queries} with the certificate "
                + $"against {d.ReferenceQueries} without");
            Assert.That(d.FirstDiffer, Is.EqualTo(-1), "every record and event the same bits");
            Assert.That(d.Steps, Is.EqualTo((long)(seconds * 1000)));
            Assert.That(d.Queries, Is.LessThan(d.ReferenceQueries), "the certificate spares queries");
        }

        // "The wedge of a fork": a line pulled down into the fork of two limbs until one node touches both: both contacts act in
        // the same step, the tension rises only as the drone pulls, nothing is non-finite, and the line holds (1.8 judges a break
        // by tension or bend from the stress printed here).
        [Test]
        public void TheWedgeOfAFork()
        {
            FiberContactScenarios.Wedge w = FiberContactScenarios.ForkWedge();
            Print($"a node on both limbs from step {w.FirstBoth} ({w.BothSteps} node-steps); the tension at the stop {w.AtStop:F4} N (the most while pulled {w.Most:F4}), "
                + $"the most held still after {w.MostAfterStop:F4} N; at the crotch R_eff down to {w.LeastRadius * 1000:F3} mm, σ up to {w.MostStress / 1e9:F3} GPa; "
                + $"wedges {w.Wedges}, safe steps {w.SafeSteps}");
            Assert.That(w.FirstBoth, Is.GreaterThan(0), "a node takes both limbs in one step");
            Assert.That(w.BothSteps, Is.GreaterThan(100));
            Assert.That(w.MostAfterStop, Is.LessThanOrEqualTo(w.AtStop * 1.001 + 1e-6), "the tension rises only as the drone pulls");
            Assert.That(w.Finite, Is.True);
            Assert.That(w.Wedges, Is.EqualTo(0));
        }

        // "A line round a skid tethers the drone": the line wrapped once round the rear skid and held fast on the ground behind,
        // the drone climbing: the skid's contact carries the line's load, the drone is pulled down and back at the skid and leans
        // toward it, and the line slips round the skid by the capstan (1.8's breaks by tension or bend are not in yet), logged.
        [Test]
        public void ALineRoundASkidTethersTheDrone()
        {
            FiberContactScenarios.Skid k = FiberContactScenarios.SkidWrap(Spec);
            Print($"climbing from the re-lay: toward the anchor {k.TowardAnchor:F4} N on the mean; the skid's reaction up to {k.MostReaction:F3} N over {k.Loaded} steps, its mean ({k.MeanReaction.X:F3}, {k.MeanReaction.Y:F3}, {k.MeanReaction.Z:F3}) N; "
                + $"the line up to {k.MostTension:F3} N, the bend's stress at the skid up to {k.MostStress / 1e9:F3} GPa; slipped round it {k.Slipped} at {k.SlipAt:F3} s; "
                + $"the drone leaning toward it up to {k.PitchToward:F4} (pitch, sin) and {k.RollToward:F4} (roll); paid out {k.PaidOut:F3} m after; wedges {k.Wedges}, crashed {k.Crashed}");
            Assert.That(k.Loaded, Is.GreaterThan(100), "the skid carries the line's load");
            Assert.That(k.MeanReaction.Y, Is.LessThan(0), "pulled down at the skid");
            Assert.That(k.TowardAnchor, Is.GreaterThan(0), "and toward the anchor behind (along the skid only by friction)");
            Assert.That(Math.Max(k.PitchToward, k.RollToward), Is.GreaterThan(0), "it leans toward the skid");
            Assert.That(k.Slipped, Is.True, "slipping round the skid is logged (FiberSlip)");
            Assert.That(k.Wedges, Is.EqualTo(0));
            Assert.That(k.Crashed, Is.False);
        }

        // "A line laid over battens lies over them" (p7d-tether design 24, R2: QA's 1.11h finding, segments of 1–20 m through a
        // ruin's walls and beams while the chain's room was spent): flown out at 2 m over 26 battens of alternate heights, the line
        // falls onto them; no segment of it, live or frozen, lies through one deeper than the chain's polygon reaches into an
        // arris (FiberContacts.ThroughDepth, the least piece). Model 105's chain (TetherFullChainRefuses) refuses their contact
        // nodes once its 32 are spent and lays its chords through them.
        // Since model 119 (w27-pilot-flight 1.5) the known-wrong flies the air it was found on, model 117's (WindSetup.Gaussian), and
        // design 24 is judged on that air beside it and on the cascade's: on the cascade's Calm model 105's chain still refuses
        // nodes but its deepest chord reads 4.20 mm, under ThroughDepth, so that flight no longer separates the two chains.
        [Test]
        public void ALineLaidOverBattensLiesOverThem()
        {
            Action<FlightSetup> old = s => s.Wind.Gaussian = true;
            FiberContactScenarios.Battens wrong = FiberContactScenarios.OverBattens(Spec, true, old);
            FiberContactScenarios.Battens beside = FiberContactScenarios.OverBattens(Spec, false, old);
            FiberContactScenarios.Battens b = FiberContactScenarios.OverBattens(Spec, false);
            FiberContactScenarios.Battens wrongNow = FiberContactScenarios.OverBattens(Spec, true);
            foreach (var (name, x) in new[] { ("model 105's chain on model 117's air", wrong), ("design 24 on model 117's air", beside), ("design 24", b),
                ("model 105's chain on the cascade's air", wrongNow) })
                Print($"{name}: deepest chord inside a batten {x.Deepest * 1000:F2} mm (step {x.DeepestStep}), frozen {x.DeepestFrozen * 1000:F2} mm; "
                    + $"contact nodes put {x.Put}, refused {x.Refused}; free nodes gave way {x.GaveWay}, to a lift {x.LiftsGaveWay}; "
                    + $"steps on the contacts' room {x.ContactRoomSteps}, most nodes {x.MostNodes}; trail {x.Trail}; wedges {x.Wedges}");
            Assert.That(wrong.Refused, Is.GreaterThan(0), "model 105's chain runs out of room over the battens");
            Assert.That(wrong.Deepest, Is.GreaterThan(2 * FiberContacts.ThroughDepth), "and lays a chord through one");
            foreach (FiberContactScenarios.Battens x in new[] { beside, b })
            {
                Assert.That(x.Deepest, Is.LessThanOrEqualTo(FiberContacts.ThroughDepth), "no chord through a batten");
                Assert.That(x.DeepestFrozen, Is.LessThanOrEqualTo(FiberContacts.ThroughDepth), "nor frozen into the trail");
                Assert.That(x.Wedges, Is.EqualTo(0));
            }
        }

        // "A line on a face reads that face's air" (p7d-tether design 24, R1; QA's 1.11h check 2): a line laid on a timber block's top
        // 6 m up, a steady 8 m/s across it. The face's own layer (Nikuradse's fully rough law matched to the free flow at
        // contact.face_layer_height_m, 0.5 m; k_s 5 mm) gives the line on its crests 8·ln 30/ln 3000 = 3.40 m/s (the labelled band
        // 3.0–3.7 for a layer of 0.25–1 m or k_s of 2–10 mm), White's drag 2.95 mN/m on it; model 105 (TetherFreeAirOnFaces)
        // reads the free 8 m/s, 13.5 mN/m.
        [Test]
        public void ALineOnAFaceReadsThatFacesWind()
        {
            FiberContactScenarios.OnFace wrong = FiberContactScenarios.FaceAirOnABox(Spec, true, false);
            FiberContactScenarios.OnFace f = FiberContactScenarios.FaceAirOnABox(Spec, false, false);
            double hand = 8 * Math.Log(30) / Math.Log(30 * 0.5 / 0.005);
            var drag = new FiberDrag(TetherScenarios.Table(), 2.5e-4);
            Print($"model 105's air: {wrong.Points} points on the top read {wrong.Along:F4} m/s along it, drag {drag.PerMetre(wrong.Along) * 1e3:F3} mN/m; "
                + $"design 24: {f.Points} points read {f.Along:F4} m/s, drag {drag.PerMetre(f.Along) * 1e3:F3} mN/m; the hand's {hand:F4} m/s");
            Assert.That(wrong.Points, Is.GreaterThan(0));
            Assert.That(f.Points, Is.GreaterThan(0));
            Assert.That(wrong.Along, Is.EqualTo(8).Within(0.01).Percent, "model 105 reads the free air over the terrain");
            Assert.That(f.Along, Is.EqualTo(hand).Within(0.01).Percent, "the face's own layer at the crests");
            Assert.That(f.Along, Is.InRange(3.0, 3.7), "the labelled band");
            Assert.That(drag.PerMetre(f.Along), Is.EqualTo(2.947e-3).Within(1).Percent, "White's drag at the hand's air");
            Assert.That(drag.PerMetre(wrong.Along), Is.EqualTo(1.349e-2).Within(1).Percent);
        }

        // The wash over a face (design 24, R1): the drone hovering 1.5 m over the block's top with its line lying on it. The wash
        // lands on the top (FaceFields), and the line at 1–2 m from the drone's axis lies in its wall jet, blowing outward; model
        // 105 reads the free wake there, which has no wall jet on a roof.
        [Test]
        public void TheWashLandsOnTheFaceUnderIt()
        {
            FiberContactScenarios.OnFace wrong = FiberContactScenarios.FaceAirOnABox(Spec, true, true);
            FiberContactScenarios.OnFace f = FiberContactScenarios.FaceAirOnABox(Spec, false, true);
            Print($"model 105's air: {wrong.Points} point-steps on the top at 1–2 m, outward {wrong.Outward:F3} m/s, wash landed on it {wrong.FaceFields} steps; "
                + $"design 24: {f.Points}, outward {f.Outward:F3} m/s, landed {f.FaceFields} steps");
            Assert.That(wrong.FaceFields, Is.EqualTo(0));
            Assert.That(f.FaceFields, Is.GreaterThan(1000), "the wash lands on the block's top");
            Assert.That(f.Points, Is.GreaterThan(0));
            Assert.That(f.Outward, Is.GreaterThan(0.5), "the wall jet over the top at the line's own height");
        }

        // "The line lies on what is under it": hovering 30 m from its anchor over the range's plane, S04's straw and E01's run,
        // after 60 s, the line from the touchdown back to the anchor lies on the ground, the straw's top or the trench's floor and
        // walls within 2 mm, its trail points never inside a rigid shape, and none of it floats.
        [TestCase("plane")]
        [TestCase("straw")]
        [TestCase("run")]
        public void TheLineLiesOnWhatIsUnderIt(string spot)
        {
            FiberContactScenarios.Lying l = FiberContactScenarios.LieOn(Spec, spot);
            Print($"{spot}: {l.Points} points (the trail and the chain to the touchdown), on the plane {l.OnPlane}, the straw {l.OnStraw}, soil {l.OnSoil}, "
                + $"other {l.OnOther}; worst above a surface {l.WorstAbove * 1000:F3} mm, deepest inside a shape {l.DeepestInside * 1000:F3} mm, floating {l.Floating}, "
                + $"spanning {l.Spanning}; "
                + $"paid out {l.PaidOut:F3} m; wedges {l.Wedges}");
            Assert.That(l.Points, Is.GreaterThan(1));
            // Since w3-farmland-ground 2.4 a span the line holds still between two points that lie freezes with them (the line
            // over the trench's lip to its floor): such a point is in the air on their chord, held there by the line, as the real
            // line is (Spanning, printed). Any other point off every surface floats.
            Assert.That(l.Floating, Is.EqualTo(0), "none of it floats");
            Assert.That(l.WorstAbove, Is.LessThanOrEqualTo(0.002));
            Assert.That(l.DeepestInside, Is.LessThan(1e-4), "never inside a rigid shape");
            // Over S04 the line hanging by the left rear leg and skid took 60 TetherWedges at model 59: steps the energy check solved
            // again on its majorizers (2486 in 60 s) kept the spool's paying model, whose constant pull on an exit segment paying
            // nothing is no majorizer. Since model 62 the safe pass takes that segment's elastic majorizer: none.
            Assert.That(l.Wedges, Is.EqualTo(0));
            if (spot == "straw")
            {
                // Since model 65 the known-wrong is judged on model 63's drone.json (the old coil, Model63Drone), where the line hangs
                // by the left rear leg and skid: on the canister it hangs otherwise and model 64 (59's chain) took no wedge either.
                FiberContactScenarios.Lying wrong = FiberContactScenarios.LieOn(Spec, spot, edit: s => s.TetherZeroForceHold = true);
                FiberContactScenarios.Lying oldRules = FiberContactScenarios.LieOn(Model63Drone.Spec(), spot);
                FiberContactScenarios.Lying oldWrong = FiberContactScenarios.LieOn(Model63Drone.Spec(), spot, edit: s => s.TetherZeroForceHold = true);
                Print($"straw with the known-wrong 0-force hold (model 64's chain): wedges {wrong.Wedges}; on the old coil {oldRules.Wedges}, "
                    + $"with the known-wrong {oldWrong.Wedges}");
                Assert.That(oldRules.Wedges, Is.EqualTo(0), "on the old coil, none");
                Assert.That(oldWrong.Wedges, Is.GreaterThan(0), "the known-wrong wedges on the old coil");
            }
            if (spot == "plane") Assert.That(l.OnPlane, Is.GreaterThan(0));
            if (spot == "straw") Assert.That(l.OnStraw, Is.GreaterThan(0));
            if (spot == "run") Assert.That(l.OnSoil, Is.GreaterThan(0));
        }

        // "Compliant shells are skipped": a line dragged through V01_L's crown meets its limb capsules and its records (its twigs
        // on this line: p7a's drawn crown twigs are still to land), never its twig shell pieces, and the log names each contact's
        // shape or record; synthetic twig elements are met by their element Id.
        [Test]
        public void CompliantShellsAreSkipped()
        {
            FiberContactScenarios.Shells s = FiberContactScenarios.Crown(Spec);
            Print($"V01_L's crown: FiberContact on limbs {s.Limbs}, on records {s.Records}, on twig shells {s.ShellEvents}; slot-steps on a shell {s.ShellSlots} "
                + $"over {s.Steps} steps; wedges {s.Wedges}");
            Assert.That(s.Limbs + s.Records, Is.GreaterThan(0), "premise: the line meets the crown");
            Assert.That(s.ShellEvents, Is.EqualTo(0));
            Assert.That(s.ShellSlots, Is.EqualTo(0));

            FiberContactScenarios.Elements e = FiberContactScenarios.TwigRow();
            Print($"synthetic twigs: {e.Events} FiberContact events naming {e.Distinct} elements, every one an element of the row {e.NamedRight}; "
                + $"held on a twig {e.HeldSteps} steps; wedges {e.Wedges}");
            Assert.That(e.Distinct, Is.GreaterThan(0));
            Assert.That(e.NamedRight, Is.True, "the log names each element's Id");
            Assert.That(e.Wedges, Is.EqualTo(0));
        }

        // The audit (p7d-tether 1.7): without the fiber's contacts (FlightSetup.TetherWithoutContacts) the tether golden is model
        // 50's pin, every record and event, and no other golden flies the line. On the line since model 55 it is model 51's pin too
        // (the hanging half's give on; 51 kept every pin of 50's, GoldenFlightTests.WithoutTheHangingGiveEachGoldenIsModel50s);
        // since model 57 (the props at rest, a 2944-byte record) over model 50's 2816 bytes; since model 60 without the skid's frame;
        // since model 64 on model 63's drone (the old coil, Model63Drone).
        [Test]
        public void WithoutTheFiberContactsEachGoldenIsModel50s()
        {
            DroneSpec spec = Model63Drone.Spec();
            Assert.That(GoldenFlights.FlyContact(spec, out FlightCore line, tether: true, fiberContacts: false, coulomb: false, layout: GoldenFlights.Model50Layout,
                edit: GoldenFlights.WithoutTheFrame, airmode: true), Is.EqualTo(GoldenFlights.Model50TetherHash),
                "tether, without the contacts");
            Assert.That(line.Tether.Contacts, Is.Null);
        }
    }
}
