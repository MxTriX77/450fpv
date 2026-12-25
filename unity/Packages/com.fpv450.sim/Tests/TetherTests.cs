using System;
using System.Linq;
using System.Threading.Tasks;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tether;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // fiber-tether (p7d-tether 1.6): the spool, the span and the trail, each scenario of the task flown by TetherScenarios on
    // the stub's floor; the figures print for the as-built note.
    public sealed class TetherTests
    {
        // w17-four-legs 1.3: model 105's drone on its skids (the fixture), the file this was written on, until the four legs' tubes are refined (photo W).
        static DroneSpec Spec => SkidsDrone.Spec();

        static void Print(string line) => TestContext.Progress.WriteLine(line);

        // "Line pays out as the drone flies away": monotonic, never shorter than the straight line from the anchor, and at steady
        // speed the logged exit tension is the pack's law over the lip (the moving belt's capstan, CableSpool) within 2 %.
        [TestCase(5.0)]
        [TestCase(10.0)]
        [TestCase(20.0)]
        public void LinePaysOutAsTheDroneFliesAway(double speed)
        {
            TetherScenarios.PayOut r = TetherScenarios.FlyAway(Spec, speed);
            Print($"{speed} m/s: paid {r.Paid:F2} m, fell {r.Fell} steps, least margin over the anchor's distance {r.Margin:F4} m; last 5 s: "
                + $"payout {r.Speed:F3} m/s at {r.Ground:F3} m/s over the ground, exit tension {r.Exit:F5} N against the law's {r.Law:F5} N at that speed "
                + $"({(r.Exit / r.Law - 1) * 100:F2} %); G₀ {r.PeelEnergy:F4} J/m; {r.Clips} clips, {r.SafeSteps} safe steps, {r.Wedges} wedges");
            Assert.That(r.Fell, Is.EqualTo(0), "the paid-out length never falls");
            Assert.That(r.Margin, Is.GreaterThan(-1e-3), "the line from the anchor is never shorter than the straight line to the exit (its stretch aside)");
            Assert.That(r.Paid, Is.GreaterThan(speed * 18), "it paid out the flight");
            Assert.That(r.Exit / r.Law, Is.EqualTo(1).Within(0.02), "the exit tension is the law at steady speed");
            Assert.That(r.Wedges, Is.EqualTo(0));
        }

        // "Line never comes back": out 100 m and straight back, then a hover; the paid-out length never falls, the exit's tension
        // drops to the slack span's own load, and the slack shows in the span's line over its chord and, once it rests, in the trail.
        [Test]
        public void LineNeverComesBack()
        {
            TetherScenarios.OutBack r = TetherScenarios.OutThenBack(Spec, false);
            Print($"one-way: most {r.Most:F2} m, at the turn {r.AtTurn:F2}, least after it {r.LeastAfterTurn:F2}, at the end {r.AtEnd:F2}, fell {r.Fell} steps; "
                + $"hold {r.Hold:F4} N, exit tension 0.5–2.5 s after the turn {r.SlackLeast:F5}–{r.SlackTension:F5} N; line over chord 3 s after {r.Slack:F3}; "
                + $"trail {r.TrailAtTurn} → {r.TrailAtEnd}");
            Assert.That(r.Fell, Is.EqualTo(0), "never falls");
            Assert.That(r.LeastAfterTurn, Is.GreaterThanOrEqualTo(r.AtTurn), "never below the turn's");
            Assert.That(r.SlackLeast, Is.LessThan(0.1 * r.Hold), "the exit falls to the slack span's own load");
            Assert.That(r.Slack, Is.GreaterThan(1.05), "the slack lies in the span");
            Assert.That(r.TrailAtEnd, Is.GreaterThan(r.TrailAtTurn), "and in the trail");
            Assert.That(r.Wedges, Is.EqualTo(0));
        }

        // "A known-wrong two-way spool": the same flight with a spool that takes line back at the static hold; its paid-out length
        // falls on the return, so "Line never comes back" fails for it (the sharp reverse's "may", 1.11, fails with it). Since
        // model 60 the fall is from its most to its end: the line pays out past the turn's length as the drone slows (to 107.9 m
        // on model 59, 109.5 on 60, from 95.9), and the spool takes it back to 91.2 m on 59, to 100.0 on 60, where the slack's
        // first points have frozen on the ground (the frame's stance at the takeoff moves where it lands).
        [Test]
        public void AKnownWrongTwoWaySpoolFails()
        {
            TetherScenarios.OutBack r = TetherScenarios.OutThenBack(Spec, true);
            Print($"two-way: most {r.Most:F2} m, at the turn {r.AtTurn:F2}, least after it {r.LeastAfterTurn:F2}, at the end {r.AtEnd:F2}, fell {r.Fell} steps, {r.TakenBack:F3} m taken back "
                + $"({r.TakenAfterTurn:F3} after the turn); exit tension 0.5–2.5 s after the turn {r.SlackLeast:F5}–{r.SlackTension:F5} N against a hold of {r.Hold:F4}; "
                + $"after the turn, paying nothing out, the exit at {r.AtHoldLeast:F6} of its hold at least ({r.SafeNotPaying} such steps solved safe); line over chord {r.Slack:F3}");
            Assert.That(r.Fell, Is.GreaterThan(0), "the line comes back");
            // Models 60–103 judged how much it took back: from its most to its end, then from model 65 in all (5.2 m on 65; 1.029 m
            // on 1.11e's chain, design 23's known-wrong). Since design 23 (p7d-tether 1.11g) by the reel's own law instead: it takes
            // line in whenever the line's pull at the exit falls under its hold e^(μθ)·P(0), so on every step after the turn that
            // pays nothing out the exit carries that step's hold, and what it takes back is all the slack that reaches the exit,
            // whatever the flight makes of it; on the same flight the one-way spool leaves its exit slack on 1769 steps (0 of its
            // hold) and takes nothing back. How much is the flight's: 0.785 m (15 mm in the climb, 313 on the return, 457 in the
            // hover). Design 23 solves 45 unconverged steps again, the first on the return at 18.645 s while paying out (5.01 mm at
            // 0.157 N against a hold of 0.0135 N, where the kept solve paid 4.12 mm), and the slack's path parts there: the hover
            // pays out 21.13 m against 19.56 and takes back 457 mm against 646, its hold from 5 s in 7.25 mN against 8.96 (the
            // pack's section at the lip) over 6.9 mN of line hanging from the exit's 10.2 m. A reel within 0.3–2 mN of the hang
            // trades line both ways on the hover's small loads; "more than 1 m" was a number of the old flight. The logged exit
            // tension is the hold to 1.2e-5 here (a sub-millimetre exit segment's rest is the difference of two 150 m materials,
            // ulp 2.8e-14 m, against a stretch of H/EA ≈ 7e-6 of it); allowed 1e-3, a rest down to 4 µm. A step solved again on the
            // majorizing models (design 23) solves a segment paying nothing as the elastic one it is, which takes nothing in, so the
            // law is judged on the others: since design 24 (the contact nodes' room) the hover's path parts, and 69 of its 83 safe
            // steps paying nothing, at 24.05–24.2 s, leave the exit's 173 mm segment slack (the node behind it on the drone's parts);
            // on every other the exit is at its hold (0.999991 of it at least), 1.409 m taken back.
            Assert.That(r.TakenAfterTurn, Is.GreaterThan(0), "the reel takes line back on the return");
            Assert.That(r.AtHoldLeast, Is.EqualTo(1).Within(1e-3), "by its law: paying nothing out, the exit carries the reel's hold (it takes in the slack that reaches it)");
            bool target = r.Fell == 0 && r.LeastAfterTurn >= r.AtTurn;
            Assert.That(target, Is.False, "the known-wrong model fails \"Line never comes back\"");
        }

        // "A falling line settles at its terminal speed": 10 m released 50 m up in still air falls at 1.4 m/s within 5 % (White's
        // fit at Re 24) and lands after 35 s within 5 %.
        [Test]
        public void AFallingLineSettlesAtItsTerminalSpeed()
        {
            TetherScenarios.Fall r = TetherScenarios.Falling();
            Print($"falls at {r.Speed:F4} m/s (the law's terminal {r.Terminal:F4}), lands at {r.Landed:F2} s");
            Assert.That(r.Speed, Is.EqualTo(1.4).Within(5).Percent);
            Assert.That(r.Speed, Is.EqualTo(r.Terminal).Within(0.5).Percent, "the chain's drag is the law's");
            Assert.That(r.Landed, Is.EqualTo(35).Within(5).Percent);
        }

        // "A pulled trail lifts": a trail held by a snag 50 m behind lifts in order as the drone climbs and flies on, the chain
        // within its 32 nodes, and line pays out only once the span from the exit to the snag is pulled taut at the payout tension
        // (since 1.6b the pull's payout: the rear pair's fountain under the drone sitting on the floor may draw a little first,
        // its drag on the piece rising to the exit at the hold, printed).
        [Test]
        public void APulledTrailLifts()
        {
            TetherScenarios.PulledTrail r = TetherScenarios.PullTrail(Spec);
            Print($"frozen {r.Frozen} points, down to {r.Fewest}, rose while lifting {r.RoseWhileLifting}; most nodes {r.MostNodes}; first payout with "
                + $"{r.TrailAtPayout} trail points, exit tension {r.TensionOverHold:F3} of the hold, line over chord from the snag {r.LineOverChord:F4}; paid {r.Paid:F2} m, "
                + $"{r.PaidBeforePull * 1000:F3} mm of it before the pull");
            Assert.That(r.Frozen, Is.GreaterThan(3), "the laid line froze into the trail");
            Assert.That(r.Fewest, Is.EqualTo(1), "every point lifted back to the snag");
            // The trail lifts last frozen first by construction (FiberLine.FreezeAndLift). Since w3-farmland-ground 2.4 a point the
            // pull lifts but then leaves at rest for trail.freeze_seconds (a zigzag's corner lifted by the pull across it, held by
            // its friction until the slack before it is taken up) rests again and refreezes, so the count may rise while lifting
            // (printed); before, a lifted node rested only below 5 mm/s, which its stick spring's ringing rarely let it reach.
            Assert.That(r.MostNodes, Is.LessThanOrEqualTo(32));
            // Since model 64 the canister's nozzle points aft and down, along the pull to the trail, so the lip's capstan is smaller
            // and the payout begins as the last point before the snag lifts (2 points left; on the old coil's level exit, 1). Since model
            // 70 judged past 1 mm (TetherScenarios.PayoutThreshold): the heated motors' climb draws a fraction of a millimetre at the
            // hold with 10 points still frozen (traced, heat on and off: off, the pull's payout at 1 point; on, at 2).
            Assert.That(r.TrailAtPayout, Is.LessThanOrEqualTo(2), "line pays out only once the trail has lifted to the snag, or the last point before it");
            Assert.That(r.TensionOverHold, Is.GreaterThanOrEqualTo(0.99), "and the exit is pulled to the payout tension");
            Assert.That(r.Paid, Is.GreaterThan(1));
            Assert.That(r.PaidBeforePull, Is.LessThan(1e-3), "the rotors' air at the sit draws less than a millimetre");
            Assert.That(r.Wedges, Is.EqualTo(0));
        }

        // "Rain makes it heavier and draggier": the line's mass per metre and diameter follow the table's films, and it settles
        // faster and trails lower in rain than dry.
        [Test]
        public void RainMakesItHeavierAndDraggier()
        {
            TetherTable t = TetherScenarios.Table();
            double d = t.Number("fiber.coating_diameter_m"), mu = t.Number("fiber.mass_per_m_kg"), rho = t.Number("fiber.water_density_kg_m3");
            TetherScenarios.Wet dry = TetherScenarios.Cruise(Spec, RainLevel.Sunny);
            TetherScenarios.Wet rain = TetherScenarios.Cruise(Spec, RainLevel.Rain);
            TetherScenarios.Wet severe = TetherScenarios.Cruise(Spec, RainLevel.SevereThunderstorm);
            foreach ((string name, TetherScenarios.Wet w, double film) in new[]
            {
                ("dry", dry, 0.0), ("rain", rain, t.Number("fiber.wet_film_rain_m")), ("severe", severe, t.Number("fiber.wet_film_severe_m")),
            })
            {
                double dw = d + 2 * film, mw = mu + rho * Math.PI * (dw * dw - d * d) / 4;
                Print($"{name}: {w.MassPerMetre * 1e6:F2} g/km ({mw * 1e6:F2}), Ø {w.Diameter * 1e3:F3} mm ({dw * 1e3:F3}), the airborne line's mean height "
                    + $"{w.MeanHeight:F3} m, its nodes sinking at {w.Sink:F3} m/s, the law's terminal speed {w.Terminal:F3} m/s; {w.Wedges} wedges");
                Assert.That(w.MassPerMetre, Is.EqualTo(mw).Within(1e-12), name);
                Assert.That(w.Diameter, Is.EqualTo(dw).Within(1e-15), name);
                Assert.That(w.Wedges, Is.EqualTo(0), name);
            }
            Assert.That(rain.MeanHeight, Is.LessThan(dry.MeanHeight), "rain trails lower");
            Assert.That(severe.MeanHeight, Is.LessThan(rain.MeanHeight), "severe rain lower still");
            Assert.That(rain.Terminal, Is.GreaterThan(dry.Terminal), "the wet line settles faster");
            Assert.That(severe.Terminal, Is.GreaterThan(rain.Terminal));
            Assert.That(rain.Sink, Is.GreaterThan(dry.Sink), "and its airborne nodes sink faster");
        }

        // "A line under a punch is lifted and drawn": legs-on with the line laid under the rear, full throttle against hover thrust;
        // the line beside the skids is lifted and moves faster at full throttle, each node's air is the field's law at its position
        // and its drag the law's on that air within 1 %; a node crossing a turning disc is counted (1.8 cuts the line there).
        // Since 1.6b (D-075) the line reaches a disc by the modelled flow: the rear pair's wall jets meet under the line and rise
        // as a fountain, which carries it up between the rear discs to their inboard rims, faster at full throttle than at hover;
        // design 4's field without it (FlightSetup.TetherDesign4Air) is the known-wrong, the line held 0.24–0.29 m off the rims.
        // Since model 48 (the fountain on p7g-legs' PVC-U legs) the approach is judged over the flight's draws: the line lies on the
        // rear pair's stagnation line, where their sinks balance, so how fast it is drawn to a rim turns on what tips it off that
        // line (the spool's peel and irregularity draws), and on one seed the two can come either way (0x7D16: 2.44 m/s at full
        // against 2.63 at hover, the discs climbing away at 1.4 m/s counted; on model 26's legs 2.40 against 2.20). Over seeds 1–30
        // full throttle draws it faster on the mean and on most seeds; design 4's field never does, so it fails. Since model 64 the
        // line is laid under the body's rear explicitly (the launch lays it along the nozzle, 0.3 m behind), and the canister over
        // it keeps it off the rims (below).
        [Test]
        public void ALineUnderAPunchIsLiftedAndDrawn()
        {
            TetherScenarios.Punch full = TetherScenarios.Liftoff(Spec, true);
            TetherScenarios.Punch hover = TetherScenarios.Liftoff(Spec, false);
            TetherScenarios.Punch wrongFull = TetherScenarios.Liftoff(Spec, true, design4: true);
            TetherScenarios.Punch wrongHover = TetherScenarios.Liftoff(Spec, false, design4: true);
            foreach ((string name, TetherScenarios.Punch p) in new[] { ("full", full), ("hover", hover), ("design 4 full", wrongFull), ("design 4 hover", wrongHover) })
                Print($"{name}: the line lying beside the skids rose {p.Lift * 1000:F2} mm off the floor, the wall jet's lift up to {p.LiftOverWeight:F2} times "
                    + $"its weight, moved at up to {p.Speed:F3} m/s, came within {p.Rim * 1000:F1} mm of a rim at up to {p.PeakApproach:F3} m/s; "
                    + $"the whole line within {p.LineRim * 1000:F1} mm of a rim; a segment crossed a turning disc {p.Crossed} times; "
                    + $"air within {p.AirError:E2}, drag within {p.DragError:E2} of the law over {p.Checked} node-steps");
            Assert.That(full.LiftOverWeight, Is.GreaterThan(1), "the wall jet lifts the line lying in it off the floor");
            Assert.That(full.Lift, Is.GreaterThan(hover.Lift), "it rises higher");
            Assert.That(full.Speed, Is.GreaterThan(hover.Speed), "and moves faster");
            Approach(false, out double fullMean, out double hoverMean, out int faster, out double[] lift);
            Approach(true, out double wrongFullMean, out double wrongHoverMean, out int wrongFaster, out double[] wrongLift);
            Print($"over seeds 1–30 the fastest approach to a rim at full throttle {fullMean:F3} m/s on the mean, at hover {hoverMean:F3}, full faster on {faster} of 30; "
                + $"design 4's field {wrongFullMean:F3} against {wrongHoverMean:F3}, full faster on {wrongFaster}");
            Assert.That(fullMean, Is.GreaterThan(hoverMean), "toward the nearest disc's edge faster than at hover, over the flight's draws");
            Assert.That(faster, Is.GreaterThan(15), "on most seeds");
            // Since model 64 (D01's canister over the line laid under the body's rear, 61's body over the fountain): the fountain
            // under the canister stagnates, so it lifts the line beside the skids (10.4 × its weight at full throttle, 3.0 at hover)
            // but no longer draws it nearer a rim than it lay (290.6 mm at full, 240.8 at hover; on the old coil 0.24–0.29 m nearer
            // than design 4's field). Design 4's field, the known-wrong, now draws it at full throttle too (the climbing exit pulls
            // the piece rising to it), but at hover it lifts nothing (−0.01 mm), where the fountain lifts it 167 mm.
            // Since model 74 (the line leaving 27.5° down from a tip 14 mm lower, D-086) the line rises to the exit more steeply and
            // the piece beside the skids lies in the canister's lee at hover: the fountain lifts it nothing there either (0.00 mm),
            // and at full throttle 431 mm against design 4's 223 mm, drawing it to 196 mm of a rim at 2.26 m/s where design 4's
            // field leaves it at 297 mm unmoved. So the known-wrong is judged at full throttle, the rims at 0.15 m, and the approach
            // at full; and the fountain's law (ExpectedAir writes it without the body's blocking, model 61) is checked on the punch
            // with the fountain through the body, where the blocked flight's nodes in the lee differ from it by design.
            // Since model 113 (the board's gyro, w26-pid-wobble 1.2) the known-wrong is judged on the lift over seeds 1–30, each seed's
            // fountain against design 4's field on the same draws, whose drone climbs and tilts alike (335 mm in the 0.3 s, 1.62° at
            // most): the fountain lifts the line beside the skids 134 mm higher on the mean (126–171 mm). The approach no longer parts
            // them: it is the fastest 10 ms fall of a distance that never falls below where the line lay (297.1 mm on every flight),
            // its seeds spread by 0.30 m/s, and its single-seed clause (faster than design 4's field at full throttle; 1.459 against
            // 1.608 m/s on 0x7D16) failed on fresh seeds 31–330 on 43 % on the board's gyro, 11 % on model 112's reading and 49 % on
            // the ideal gyro. The lift's clause failed on none of 100,000 fresh 30-seed sets on any of the three (D-053): the fountain
            // lifts the line 136–138 mm higher on their mean, and only one fresh seed of the 900 (the ideal gyro's, 34 mm) parts the
            // two by 50 mm or less (ThePunchsLiftOnFreshSeeds). A field without the fountain parts from design 4's by nothing: it fails.
            double higherMean = 0;
            int higher = 0;
            for (int i = 0; i < 30; i++)
            {
                higherMean += (lift[i] - wrongLift[i]) / 30;
                if (lift[i] - wrongLift[i] > 0.05) higher++;
            }
            Print($"over seeds 1–30 at full throttle the fountain lifts the line beside the skids {higherMean * 1000:F1} mm higher than design 4's field "
                + $"on the mean, by more than 50 mm on {higher} of 30");
            Clauses.All(clause =>
            {
                clause.That(higherMean, Is.GreaterThan(0.05), "design 4's field lifts the line far less at full throttle, over the flight's draws: the known-wrong fails");
                clause.That(higher, Is.GreaterThan(15), "on most seeds");
            });
            foreach ((TetherScenarios.Punch p, TetherScenarios.Punch wrong) in new[] { (full, wrongFull), (hover, wrongHover) })
            {
                Assert.That(wrong.Rim, Is.GreaterThan(0.2), "design 4's field alone holds the line beside the skids off the rims: the known-wrong");
                Assert.That(p.Rim, Is.GreaterThan(0.15), "the canister over it: the line beside the skids is not drawn into a disc");
                Assert.That(p.Crossed, Is.EqualTo(0), "no segment crosses a turning disc");
                Assert.That(p.LineRim, Is.LessThan(wrong.LineRim), "and carries the line rising to the exit nearer the rear discs' inboard rims");
            }
            TetherScenarios.Punch lawFull = TetherScenarios.Liftoff(Spec, true, throughBody: true), lawHover = TetherScenarios.Liftoff(Spec, false, throughBody: true);
            Print($"the fountain through the body: air within {lawFull.AirError:E2} at full, {lawHover.AirError:E2} at hover; with the body's blocking "
                + $"{full.AirError:E2} and {hover.AirError:E2} (its lee)");
            foreach (TetherScenarios.Punch p in new[] { lawFull, lawHover, wrongFull, wrongHover })
                Assert.That(p.AirError, Is.LessThan(0.01), "each node's air is the field's law at it");
            foreach (TetherScenarios.Punch p in new[] { full, hover, wrongFull, wrongHover, lawFull, lawHover })
                Assert.That(p.DragError, Is.LessThan(0.01), "its drag the law's");
        }

        // The punch's fastest approach to a rim over seeds 1–30 (the spool's draws), at full throttle and at hover thrust, and each
        // seed's lift at full throttle.
        static void Approach(bool design4, out double fullMean, out double hoverMean, out int faster, out double[] lift)
        {
            fullMean = hoverMean = 0;
            faster = 0;
            lift = new double[30];
            for (ulong seed = 1; seed <= 30; seed++)
            {
                TetherScenarios.Punch full = TetherScenarios.Liftoff(Spec, true, design4, seed);
                double f = full.PeakApproach, h = TetherScenarios.Liftoff(Spec, false, design4, seed).PeakApproach;
                fullMean += f / 30;
                hoverMean += h / 30;
                if (f > h) faster++;
                lift[seed - 1] = full.Lift;
            }
        }

        // The lift's seed set (D-053: a false failure under 1 % on a fresh set) on the board's gyro, model 112's reading and the
        // ideal gyro: fresh seeds 31–330 each flown at full throttle with the fountain and with design 4's field, the clause judged
        // on 30-seed sets drawn from them (a fixed resampling), and the approach's old single-seed clause counted beside it.
        [Test, Explicit("the punch's lift over fresh seeds on three gyro readings, printed and judged: minutes")]
        public void ThePunchsLiftOnFreshSeeds()
        {
            const int n = 300, sets = 100000;
            var readings = new (string, Action<FlightSetup>)[]
                { ("the board's gyro", s => { }), ("model 112's reading", s => s.Gyro = null), ("the ideal gyro", s => s.Gyro.Chain = false) };
            foreach ((string name, Action<FlightSetup> gyro) in readings)
            {
                var d = new double[n];
                var slower = new bool[n];
                Parallel.For(0, n, i =>
                {
                    TetherScenarios.Punch f = TetherScenarios.Liftoff(Spec, true, false, (ulong)(31 + i), edit: gyro);
                    TetherScenarios.Punch w = TetherScenarios.Liftoff(Spec, true, true, (ulong)(31 + i), edit: gyro);
                    d[i] = f.Lift - w.Lift;
                    slower[i] = !(f.PeakApproach > w.PeakApproach);
                });
                double mean = d.Average(), sd = Math.Sqrt(d.Sum(x => (x - mean) * (x - mean)) / (n - 1));
                var draw = new Random(1);
                int failed = 0;
                for (int t = 0; t < sets; t++)
                {
                    double setMean = 0;
                    int most = 0;
                    for (int j = 0; j < 30; j++)
                    {
                        double x = d[draw.Next(n)];
                        setMean += x / 30;
                        if (x > 0.05) most++;
                    }
                    if (!(setMean > 0.05 && most > 15)) failed++;
                }
                Print($"{name}, seeds 31–{30 + n}: the fountain lifts the line {mean * 1000:F1} mm higher than design 4's field on the mean (sd {sd * 1000:F1}, "
                    + $"least {d.Min() * 1000:F1}), by 50 mm or less on {d.Count(x => x <= 0.05)}; the clause failed on {failed} of {sets} 30-seed sets; "
                    + $"the approach's single-seed clause failed on {slower.Count(x => x)} of {n}");
                Assert.That((double)failed / sets, Is.LessThan(0.01), name);
            }
        }

        // "The exit's pull and its moment": the force on the drone is the logged exit tension (less the leaving line's momentum
        // flux) along the first segment and its moment that force at the exit, within 1e-9 relative; once the coil runs out the
        // line holds the drone: the exit's tension rises and the drone is pulled back.
        [Test]
        public void TheExitsPullAndItsMoment()
        {
            TetherScenarios.Pull r = TetherScenarios.ExitPull(Spec);
            Print($"over {r.Steps} steps: force within {r.ForceError:E2}, moment within {r.MomentError:E2} (the parts' reactions up to {r.PartReaction:F4} N); hovering taut, the exit at most {r.HoverTension:F4} N; "
                + $"the coil empty at {r.EmptyAt:F2} s, then the exit up to {r.HeldTension:F3} N, the drone {r.OnPast:F2} m on past it ({r.FreeOnPast:F2} m with line left), "
                + $"its nose up to {r.Pitch:F3} (sin) toward the hold, the pull's moment about body x {r.PitchMoment:F4} N·m at the most tension");
            Assert.That(r.ForceError, Is.LessThan(1e-9));
            Assert.That(r.MomentError, Is.LessThan(1e-9));
            Assert.That(r.Steps, Is.GreaterThan(10000));
            Assert.That(r.EmptyAt, Is.Not.NaN, "the coil ran out");
            Assert.That(r.HeldTension, Is.GreaterThan(10 * r.HoverTension), "held, the exit's tension rises");
            Assert.That(r.OnPast, Is.LessThan(0.5 * r.FreeOnPast), "and the drone is pulled back");
        }

        // "The drone gets lighter": 2 km paid out: the mass falls by 0.138 kg within 1 g, the centre of mass is the mass build's at
        // that coil within 1e-9 m, and no rebuild changes the angular momentum of the drone and the line that left.
        [Test]
        public void TheDroneGetsLighter()
        {
            TetherScenarios.Lighter r = TetherScenarios.TwoKilometres(Spec);
            Print($"paid {r.Paid:F2} m in {r.Rebuilds} rebuilds: the mass fell {r.MassFall * 1000:F4} g, the CoM {r.ComError:E2} m from the build's, "
                + $"the angular momentum within {r.MomentumError:E2}; {r.Wedges} wedges");
            Assert.That(r.Paid, Is.GreaterThanOrEqualTo(2000));
            Assert.That(r.Rebuilds, Is.EqualTo(200));
            Assert.That(r.MassFall, Is.EqualTo(0.138).Within(0.001));
            Assert.That(r.ComError, Is.LessThan(1e-9));
            Assert.That(r.MomentumError, Is.LessThan(1e-12));
            Assert.That(r.Wedges, Is.EqualTo(0));
        }

        // "The drone gets lighter", AirframeModes' coil: the modes re-solved for a lighter coil without allocating, the frame's
        // deflections carried across (the same mass gives the same coordinates back), the coil's mounts' modes a little stiffer.
        [Test]
        public void TheModesFollowTheCoil()
        {
            MassModel mass = Spec.BuildMass(Spec.Nominal);
            var hubs = new Double3[4];
            PropulsionSpec p = Spec.BuildPropulsion();
            for (int i = 0; i < 4; i++) hubs[i] = p.Motors[i].Position;
            var modes = new AirframeModes(Spec.BuildModes(), mass, hubs);
            ModeSet q = default, rate = default;
            for (int m = 0; m < modes.Count; m++)
            {
                q[m] = 1e-4 * (m + 1);
                rate[m] = -2e-3 * (m + 1);
            }
            ModeSet q0 = q, rate0 = rate;
            var before = new double[modes.Count];
            for (int m = 0; m < modes.Count; m++) before[m] = modes.Frequency(m);
            modes.Rebuild(mass, ref q, ref rate);
            for (int m = 0; m < modes.Count; m++)
            {
                Assert.That(q[m], Is.EqualTo(q0[m]).Within(1e-12 * DetMath.Abs(q0[m])), "the same mass maps each mode onto itself");
                Assert.That(rate[m], Is.EqualTo(rate0[m]).Within(1e-12 * DetMath.Abs(rate0[m])));
            }
            int coil = Spec.Coil.Part;
            double lighter = mass.Part(coil).Mass - 6.9e-4;
            long allocated = AllocProbe.Before();
            mass.SetPartMass(coil, lighter);
            modes.Rebuild(mass, ref q, ref rate);
            allocated = AllocProbe.After(allocated);
            Assert.That(allocated, Is.Zero, "the rebuild allocates nothing" + AllocProbe.Report());
            double highest = 0;
            for (int m = 0; m < modes.Count; m++) highest = DetMath.Max(highest, (modes.Frequency(m) - before[m]) / before[m]);
            Print($"the coil 0.69 g lighter: the modes' frequencies rise by up to {highest:E2} of themselves");
            Assert.That(highest, Is.GreaterThan(0), "a lighter coil on the same mount rings higher");
            Assert.That(highest, Is.LessThan(1e-3));
        }

        // DRN-05: the pose the renderer reads carries the line: its active nodes, the trail's published count and the payout, and
        // an interpolated pose takes the latest step's nodes (a split or merge between two steps changes which material each is).
        [Test]
        public void ThePoseCarriesTheLine()
        {
            FlightSetup setup = TetherScenarios.Setup(Spec);
            FlightCore core = TetherScenarios.Fly(setup, 8, TetherScenarios.OutAndBack(setup.StartPosition.Y, 5, 3, 6, double.PositiveInfinity, 0), null);
            core.GetPose(out PoseFrame a);
            CableChain line = core.Tether.Chain;
            Assert.That(a.FiberNodeCount, Is.EqualTo(line.Count));
            for (int i = 0; i < line.Count; i++) Assert.That(a.FiberNodes[i], Is.EqualTo(line[i].Position), "node " + i);
            Assert.That(a.FiberTrailCount, Is.EqualTo(core.Tether.TrailCount));
            Assert.That(a.FiberPaidOut, Is.EqualTo(core.Tether.PaidOut));
            Assert.That((a.FiberNodes[0] - core.Tether.Trail[core.Tether.TrailCount - 1]).Length(), Is.LessThan(1e-4),
                "node 0 sits on the trail's last point (on its anchor spring)");
            core.Advance(new StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = true, Throttle = 0.5 });
            core.GetPose(out PoseFrame b);
            PoseFrame.Lerp(a, b, 0.25, out PoseFrame mid);
            Assert.That(mid.FiberNodeCount, Is.EqualTo(b.FiberNodeCount));
            Assert.That(mid.FiberNodes[b.FiberNodeCount - 1], Is.EqualTo(b.FiberNodes[b.FiberNodeCount - 1]));
            core.GetPose(out PoseFrame none);
            FlightSetup bare = TetherScenarios.Setup(Spec);
            bare.Tether = null;
            new FlightCore(bare).GetPose(out none);
            Assert.That(none.FiberNodeCount, Is.EqualTo(0), "no line, no nodes");
        }

        // p7d-tether design 27 (design 1's gap; w27-tether-abrasion §1): the launch lays the line clear of every rigid world shape. A
        // concrete block 0.76 × 0.76 × 1.52 m lies half-buried across the straight lay from behind the start, as the barrier at the
        // hunter-09 spawn does: the station's bearing turns until the line it lays to the drone clears the block, so no segment of
        // the line overlaps it. Model 120's launch (the known-wrong) lays it straight through the block, 0.38 m inside.
        [Test]
        public void TheLaunchLaysTheLineClearOfTheWorldsShapes()
        {
            FiberLine Launched(bool before)
            {
                FlightSetup setup = TetherScenarios.Setup(Spec);
                setup.World = new FlightWorld(new FloorWorld(0, "belt_bare", "steel", "concrete")); // the stub's floor, its stand's steel
                setup.RuntimeObjects = new[]
                {
                    new RuntimeObject("barrier", new[]
                    {
                        new ShapeGeometry
                        {
                            Kind = ShapeKind.Box, Center = new Double3(0, 0, -1.65), AxisX = new Double3(1, 0, 0), AxisY = new Double3(0, 1, 0),
                            AxisZ = new Double3(0, 0, 1), HalfExtents = new Double3(0.38, 0.38, 0.76), Material = setup.World.Query.MaterialId("concrete"),
                        },
                    }),
                };
                setup.TetherBeforeDesign27 = before;
                return new FlightCore(setup).Tether;
            }
            // The deepest overlap of any segment of the line with a world shape, m (0: none).
            double Deepest(FiberLine f)
            {
                var found = new StaticContact[64];
                double deepest = 0;
                CableChain ch = f.Chain;
                for (int j = 0; j + 1 < ch.Count; j++)
                {
                    var cap = new Capsule(ch[j].Position, ch[j + 1].Position, f.Diameter / 2);
                    int n = f.World.StaticContacts(cap, cap, 0, found, QueryFilter.NoWires | QueryFilter.NoGround);
                    for (int i = 0; i < n && i < found.Length; i++)
                        if (found[i].Object != WorldIds.Ground && found[i].Distance < deepest) deepest = found[i].Distance;
                }
                return deepest;
            }
            FiberLine now = Launched(false), old = Launched(true);
            Print($"the station turned {now.LaunchTurn * 180 / Math.PI:F0}°, the deepest overlap {Deepest(now) * 1e3:F1} mm; "
                + $"model 120's launch: turned {old.LaunchTurn * 180 / Math.PI:F0}°, the deepest overlap {Deepest(old) * 1e3:F1} mm");
            Clauses.All(c =>
            {
                c.That(double.IsNaN(now.LaunchTurn) || now.LaunchTurn == 0, Is.False, "the station's bearing turned to a clear lay");
                c.That(Deepest(now), Is.GreaterThanOrEqualTo(0), "no segment of the line overlaps the block");
                c.That(old.LaunchTurn, Is.EqualTo(0), "model 120's station stands behind the start");
                c.That(Deepest(old), Is.LessThan(-0.3), "model 120's launch lays the line through the block");
            });
        }

        // "What holds a lying line" (p7d-tether design 20, by hand): its weight, White's drag across it and the wall's lift, the
        // threshold speed per surface's μs, the speed the wall lifts it at, and the margin at 2 m from the drone hovering with its
        // rotors 1.5 m up, each as the design's hand calculation has it.
        [Test]
        public void ALyingLinesHoldIsTheHandCalculation()
        {
            FlightSetup setup = TetherScenarios.Setup(Spec);
            var core = new FlightCore(setup);
            FiberLine f = core.Tether;
            double w = f.MassPerMetre * -FlightCore.Gravity.Y;
            // By hand: 6.9e-5 kg/m × 9.80665; ½·1.225·2.5e-4·(1 + 10·Re^(−2/3))·u², Re = u·2.5e-4/1.461e-5.
            Assert.That(w, Is.EqualTo(6.7666e-4).Within(1e-8), "the weight, N/m");
            Assert.That(f.Drag.PerMetre(1), Is.EqualTo(3.837e-4).Within(0.1).Percent, "the drag across at 1 m/s (Re 17.1, C_d 2.51)");
            Assert.That(f.Drag.PerMetre(2), Is.EqualTo(1.194e-3).Within(0.1).Percent, "at 2 m/s (Re 34.2, C_d 1.95)");
            // The threshold: D(u*) = μs·(w − ½ρu*²·d·C_L).
            foreach ((double mu, double hand) in new[] { (0.3, 0.6325), (0.5, 0.8383), (0.8, 1.0556) })
            {
                double lo = 0.01, hi = 5;
                for (int i = 0; i < 100; i++)
                {
                    double u = 0.5 * (lo + hi);
                    if (f.Drag.PerMetre(u) > f.Hold(u, 0, mu)) hi = u;
                    else lo = u;
                }
                Print($"μs {mu}: a lying line slides from {lo:F4} m/s (by hand {hand})");
                Assert.That(lo, Is.EqualTo(hand).Within(1e-3), "the threshold for μs " + mu);
            }
            // The wall lifts it off from √(w/(½ρ·d·C_L)) = 2.2159 m/s; half a diameter up it feels no lift.
            Assert.That(f.Hold(2.21, 0, 0.5), Is.GreaterThan(0));
            Assert.That(f.Hold(2.22, 0, 0.5), Is.EqualTo(0), "lifted: nothing holds it");
            Assert.That(f.Hold(3, f.Diameter / 2, 0.5), Is.EqualTo(0.5 * w).Within(1e-15), "half a diameter up, its weight alone");
            // The margin at 2 m from the drone hovering, its rotors 1.5 m up (design 20's worked cell): v_i 9.67, U_g 10.71 m/s,
            // r_i 0.677 m, u_m(2 m) 3.25 m/s, Verhoff's f(5.9e-4) 0.512: 1.66 m/s at the line's height, D/H 5.9 on μs 0.5.
            double mass = setup.Mass.Properties.Mass, thrust = mass * -FlightCore.Gravity.Y / 4;
            var hubs = new Double3[4];
            Double3 centre = default;
            for (int i = 0; i < 4; i++) centre = centre + core.Propulsion.Hub(i) * 0.25;
            for (int i = 0; i < 4; i++) hubs[i] = core.Propulsion.Hub(i) - centre + new Double3(0, 1.5, 0);
            var air = new RotorAir(setup.Tether, setup.Propulsion.Props.Diameter / 2);
            air.Begin(hubs, new Double3(0, 1, 0), new[] { thrust, thrust, thrust, thrust }, new Double3[4], new double[4]);
            Double3 a = air.At(new Double3(0, f.Diameter / 2, -2), 0, out _);
            double speed = DetMath.Sqrt(a.X * a.X + a.Z * a.Z), margin = f.Drag.PerMetre(speed) / f.Hold(speed, 0, 0.5);
            Print($"{mass:F3} kg: v_i {air.Induced(0):F3} m/s, U_g {air.FarGroundSpeed:F3} m/s, r_i {air.FarStart:F4} m; at 2 m {speed:F4} m/s, "
                + $"D {f.Drag.PerMetre(speed):E4} N/m against H {f.Hold(speed, 0, 0.5):E4}: {margin:F2} times what holds it");
            Assert.That(air.Induced(0), Is.EqualTo(9.67).Within(0.01));
            Assert.That(air.FarGroundSpeed, Is.EqualTo(10.71).Within(0.01));
            Assert.That(air.FarStart, Is.EqualTo(0.677).Within(0.002));
            Assert.That(speed, Is.EqualTo(1.664).Within(0.005));
            Assert.That(margin, Is.EqualTo(5.9).Within(0.1));
        }

        // "A frozen line in the wash moves where its margin says" (design 20): a low pass back beside line laid before. Every
        // frozen point the rotors' air would move comes back into the chain within the window's round and the line there moves;
        // the line laid beyond the wash stays frozen where it lay, bit for bit; the trail gives back no point deeper than the
        // deepest one the margin moves (judged on the known-wrong, where such a point stays frozen). The known-wrong airless trail
        // leaves a point behind its end frozen over its margin for seconds. Both 0 B in the steps; the flight replays bit for bit.
        [Test]
        public void AFrozenLineInTheWashMovesWhereItsMarginSays()
        {
            TetherScenarios.WashedTrail r = TetherScenarios.WashTrail(Spec, false);
            TetherScenarios.WashedTrail wrong = TetherScenarios.WashTrail(Spec, true);
            foreach ((string name, TetherScenarios.WashedTrail x) in new[] { ("design 20", r), ("the airless trail", wrong) })
                Print($"{name}: {x.Frozen} points frozen at the turn, down to {x.Fewest}; the deepest frozen point over its margin {x.DeepestOver} "
                    + $"({x.DepthOver} behind the trail's end), the most D/max(H, D_f) {x.MostMargin:F2}, the longest over it {x.LongestOver:F3} s; "
                    + $"the laid line moved {x.Moved:F3} m ({x.Lifted:F3} m of it lifted); the window's thaws {x.Thaws} ({x.Thawed} points); {x.Allocated} B, {x.Wedges} wedges");
            Assert.That(r.Frozen, Is.GreaterThanOrEqualTo(5), "the outbound line froze into the trail");
            Assert.That(wrong.DeepestOver, Is.GreaterThan(0), "the wash reaches line laid before");
            Assert.That(wrong.DepthOver, Is.GreaterThanOrEqualTo(1), "behind the trail's end, where nothing tests it");
            Assert.That(wrong.LongestOver, Is.GreaterThan(1), "the known-wrong leaves it frozen over its margin");
            Assert.That(wrong.Moved, Is.LessThan(1e-3), "and the line laid there does not move");
            Assert.That(r.LongestOver, Is.LessThanOrEqualTo(0.05), "a frozen point the wash would move comes back within the window's round");
            Assert.That(r.Thaws, Is.GreaterThanOrEqualTo(1), "found behind the trail's end by the window");
            Assert.That(r.Moved, Is.GreaterThan(0.1), "and the line there moves");
            Assert.That(r.Fewest, Is.EqualTo(wrong.DeepestOver), "the trail gives back down to the deepest point the margin moves, and no deeper");
            Assert.That(r.KeptExact, Is.True, "the line laid beyond the wash stays where it froze");
            Assert.That(r.Allocated, Is.Zero, "0 B in the steps" + AllocProbe.Report());
            Assert.That(wrong.Allocated, Is.Zero);
            Assert.That(r.Wedges, Is.EqualTo(0));
            ContactScenarios.RepositoryMaterials(out ulong materials);
            ReplayResult replay = FlightReplay.Run(new System.IO.MemoryStream(r.Log), id => id == "floor" ? FlightWorld.Floor() : null, Spec.ContentHash,
                tetherHash: TetherScenarios.Table().ContentHash, materialsHash: materials);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
            Assert.That(replay.Steps, Is.EqualTo(27000));
        }

        // The line's step allocates nothing, and a flight with it replays bit for bit from its log (the header's table, layout and
        // coil; the record's fiber block).
        [Test]
        public void AFlightWithTheLineAllocatesNothingAndReplays()
        {
            FlightSetup setup = TetherScenarios.Setup(Spec, WindLevel.Windy);
            setup.Modes = Spec.BuildModes(); // the coil's rebuilds re-solve the airframe's modes in the step
            var core = new FlightCore(setup);
            LogHeader h = LogHeader.For(setup, core);
            h.Build = "simtests";
            h.Isa = "test";
            h.WorldId = "floor";
            h.SetDrone(Spec, Spec.Nominal);
            var log = new System.IO.MemoryStream();
            var recorder = new FlightRecorder(log, h, FlightRecorder.DefaultCapacity, ownsStream: false);
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            TetherScenarios.Plan plan = TetherScenarios.OutAndBack(setup.StartPosition.Y, 8, 4, 12, 9, 12);
            long allocated = 0;
            for (int k = 0; k < 12000; k++)
            {
                StickSample stick;
                if (k < 20) stick = new StickSample { HostUs = k * FlightCore.StepUs, Arm = k >= 10 };
                else
                {
                    plan(k * FlightCore.Dt, core, pilot);
                    stick = pilot.Sticks(core, k * FlightCore.StepUs);
                }
                long before = AllocProbe.Before();
                core.Advance(stick);
                if (k >= 2000) allocated += AllocProbe.After(before);
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
            }
            recorder.Close();
            Print($"paid {core.Tether.PaidOut:F2} m, {core.Tether.Chain.Count} nodes, trail {core.Tether.TrailCount}, the modes rebuilt with the coil; "
                + $"{allocated} B allocated in the steps");
            Assert.That(core.Tether.PaidOut, Is.GreaterThan(20), "rebuilds happened");
            Assert.That(allocated, Is.Zero, "0 B in steady state" + AllocProbe.Report());
            ContactScenarios.RepositoryMaterials(out ulong materials); // the replay holds the flight's physics_materials.json (p7f-damage 1.1a)
            ReplayResult r = FlightReplay.Run(new System.IO.MemoryStream(log.ToArray()), id => id == "floor" ? FlightWorld.Floor() : null, Spec.ContentHash,
                tetherHash: TetherScenarios.Table().ContentHash, materialsHash: materials);
            Assert.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), r.Message);
            Assert.That(r.Steps, Is.EqualTo(12000));
        }
    }
}
