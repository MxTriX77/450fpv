using System;
using System.Collections.Generic;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w27-prop-damage (the pilot's P47 and P48, docs/reviews/w27-prop-damage.md): what grinding, a broken blade and a strike must do
    // at the pilot's setup (GrindScenarios, BreakScenarios), each against the physics it rests on. All four are red on model 116
    // (tools/simtests/known-red.txt, with the numbers) until the unit that builds its law; the known-wrong is named in its comment.
    public sealed class PropDamageTests
    {
        static DroneSpec Spec => RepositoryDrone.Spec();

        // P47, the grind (w27-pilot-flight 1.6d, docs/reviews/w27-grinding.md design G2): a rotor that enters the ground turning mills the
        // soil its motion brings in. fl's disc is fed into dry crust at 25 mm/s on the stick's 0.4 (GrindScenarios.TipIn), for 2 s and
        // to 50 mm. The hand there (w27_grinding.py section 4b, J·dω/dt from the free rotor, its soil taken pass by pass): 5,090 rpm and
        // 44.4 A, against 7,140 rpm and 21.2 A free, for 270.8 J of carve (268.1 J taken evenly). The passes' work is the soil's law on
        // each pass's own bite, q·V + ρ·ω²·∫r²dV of the soil between the last pass's depth and its own (the hand's bite, GrooveSoil.Bite:
        // each bit of soil at the radius it is cut at), at the sim's own speeds and the groove's drawn strength. The soil
        // flies without its stones, which are another law and end the grind first (AGrindOutlivesTheSoilsStones). The known-wrong, model 130's carve (ContactSpec.Groove off),
        // cuts the whole segment every pass and stops the rotor. From rest a drone on its side does not grind: the blades
        // that bear on the soil (1.6c) hold its low rotors, and the ESC's start cannot turn them. (The ESC's limit by speed cuts 0.405 of duty only under 2,030 rpm and does not reach this grind.)
        [Test]
        public void ARotorThatEntersTheGroundTurningGrindsBeforeItStalls()
        {
            const int fl = GrindScenarios.TipCorner;
            const double feed = 0.025, seconds = 2;
            DroneSpec spec = Spec;
            double work = 0, law = 0, strength = 0, depth = 0;
            SoilSet soil = Array.Find(SoilScenarios.Table().Surfaces, x => x.Name == "dry_crust").Dry;
            GrindScenarios.Run r = GrindScenarios.TipIn(spec, "dry_crust", GrindScenarios.Command(0.4), feed, 1, seconds, stones: false, stepped: (core, s, t) =>
            {
                PropStrikes strikes = core.Strikes;
                strikes.Record ??= new List<PropStrikes.PassRecord>();
                foreach (PropStrikes.PassRecord p in strikes.Record)
                {
                    if (p.Corner != fl) continue;
                    work += p.Grind ? 0 : p.Work;
                    strength = p.Strength;
                    // The bite from the last pass's depth to this one's, at its speed.
                    double z = p.TipBefore * spec.Props.Diameter / 2 - p.Radius;
                    (double bite, double moment) = GrooveSoil.Bite(spec, depth, z);
                    law += soil.Cohesion * PropStrikes.BearingFactor * strength * bite + soil.BulkDensity * p.SpeedBefore * p.SpeedBefore * moment;
                    depth = z;
                }
                strikes.Record.Clear();
            });
            GrindScenarios.Run wrong = GrindScenarios.TipIn(spec, "dry_crust", GrindScenarios.Command(0.4), feed, 1, seconds, stones: false, edit: x => x.Contacts.Groove = false);
            GrindScenarios.Corner At(GrindScenarios.Run run, double t) => run.Samples.Find(x => x.Time >= t - 1e-9).Corners[fl];
            GrindScenarios.Corner end = At(r, seconds), half = At(r, seconds / 2);
            double still = double.NaN;
            foreach (GrindScenarios.Sample x in wrong.Samples)
                if (double.IsNaN(still) && x.Corners[fl].Rpm < 100) still = x.Time;
            TestContext.Out.WriteLine(r.Summary());
            TestContext.Out.WriteLine($"fl after {seconds} s: {end.Rpm:F0} rpm, {end.Amps:F1} A, {end.Groove:F1} mm deep, fed at {(end.Groove - half.Groove) / (seconds / 2):F2} mm/s by its groove; the passes "
                + $"{work:F1} J, their bites by the soil's law {law:F1} J at a strength of {strength:F3}; the known-wrong stops at {still:F2} s, {wrong.Jams[fl]} jams");
            Clauses.All(c =>
            {
                c.That(end.Rpm, Is.EqualTo(5090).Within(10).Percent, "it still turns, at the hand's speed, rpm");
                c.That(end.Amps, Is.EqualTo(44.4).Within(10).Percent, "and draws the hand's current, A");
                c.That((end.Groove - half.Groove) / (seconds / 2), Is.EqualTo(feed * 1e3).Within(2).Percent, "for the feed its groove logs, mm/s");
                c.That(r.Jams[fl], Is.EqualTo(0), "no pass stops it");
                c.That(double.IsNaN(r.PackedAt[fl]) || r.PackedAt[fl] > 0.1, Is.True, "its gap does not pack in the first 0.1 s");
                c.That(work, Is.EqualTo(law).Within(5).Percent, "its passes' work is their bites' at its own speeds, J");
                c.That(work, Is.EqualTo(270.8).Within(10).Percent, "and the hand's at the hand's, J");
                c.That(still, Is.LessThan(seconds), "without the groove it stops, s");
            });
        }

        // P47 on real ground: the spec's own grind (pilot-flight-w27, "A turning rotor mills its groove"), the hover's duty fed at 0.1 m/s to
        // 20 mm, on the table's soils as they are, 1 % of 3.5 mm stones in both, over 8 seeds. The hand as fl passes 20 mm, stones aside:
        // 4,476 rpm and 62.1 A in dry crust, 4,919 rpm and 57.1 A in sod (its soil taken pass by pass). A stone weighs 0.06 g and sits anywhere along the blade
        // in the soil (1.9b): it nicks the edge where it strikes and breaks nothing, at any speed the rotor turns (w27_strikes.py section 5;
        // model 126's pointed apex went at 72 m/s). So every blade keeps its length. Green since 1.9a (ContactSpec.StrikeReach).
        // The known-wrong, model 132's strike, takes the load as steady along the whole blade: the first stones snap blades off, 6 to 10 mm inboard of
        // where they hit, so at 119.9 mm at the most.
        [TestCase("dry_crust", 4476, 62.1)]
        [TestCase("meadow_sod", 4919, 57.1)]
        public void AGrindOutlivesTheSoilsStones(string ground, double rpm, double amps)
        {
            const int fl = GrindScenarios.TipCorner, seeds = 8;
            const double feed = 0.1, seconds = 0.2;
            DroneSpec spec = Spec;
            var ends = new List<GrindScenarios.Corner>();
            double shortest = double.PositiveInfinity;
            for (ulong seed = 1; seed <= seeds; seed++)
            {
                GrindScenarios.Run r = GrindScenarios.TipIn(spec, ground, GrindScenarios.HoverDuty, feed, seed, seconds);
                GrindScenarios.Corner end = r.Samples[r.Samples.Count - 1].Corners[fl];
                TestContext.Out.WriteLine($"seed {seed}: first break {r.FirstBreak[fl] * 1e3:F0} ms, {r.Breaks[fl]} breaks; 20 mm deep blades {end.Tip0:F1} / {end.Tip1:F1} / {end.Tip2:F1} mm, "
                    + $"{end.Rpm:F0} rpm, {end.Amps:F1} A");
                ends.Add(end);
                shortest = Math.Min(shortest, Math.Min(end.Tip0, Math.Min(end.Tip1, end.Tip2)));
            }
            GrindScenarios.Run steady = GrindScenarios.TipIn(spec, ground, GrindScenarios.HoverDuty, feed, 1, seconds, edit: x => x.Contacts.StrikeReach = false);
            GrindScenarios.Corner snapped = steady.Samples[steady.Samples.Count - 1].Corners[fl];
            double wrong = Math.Min(snapped.Tip0, Math.Min(snapped.Tip1, snapped.Tip2));
            TestContext.Out.WriteLine($"the known-wrong, seed 1: first break {steady.FirstBreak[fl] * 1e3:F0} ms, the shortest blade {wrong:F1} mm");
            Clauses.All(c =>
            {
                c.That(shortest, Is.EqualTo(127.0).Within(0.0501), "the shortest blade 20 mm deep is whole, mm");
                c.That(wrong, Is.LessThan(119.9 + 0.0501), "the known-wrong's, mm");
                foreach (GrindScenarios.Corner end in ends)
                {
                    c.That(end.Rpm, Is.EqualTo(rpm).Within(10).Percent, "it turns at the hand's speed, rpm");
                    c.That(end.Amps, Is.EqualTo(amps).Within(10).Percent, "and draws the hand's current, A");
                }
            });
        }

        // P47, the overheat. An ESC never holds a stalled motor at its command: Bluejay 0.19.2 (D-195, w27-pilot-flight 1.10f) starts it
        // at no more than 25 of 255 of duty, drives it at its command only for the two commutations after each startup, and gives it up
        // after four failed starts (EscFirmware; EscProtectionTests has the law). So on its side on dry crust the rotors the ground holds
        // draw the start's 25.7 A while they are tried (the hand's, w27_grinding.py section 1: 25/255 of the bus over 0.096 ohm), however
        // hard the stick asks, and more only in a kick: 26.6 ms after a startup of 1.54 s, so under 2 % of the 10 ms samples, and a mean
        // under 29.7 A whatever the command ((1.54 s × 25.7 A + 26.6 ms × 262 A, the bus over the winding) / 1.567 s). Bluejay 0.21's
        // start (models 127 to 139, D-183) holds it to 5 of 255, 5.1 A at most. The known-wrong, model 124's unprotected stall
        // (PropulsionSpec.Esc null), draws d·V/R into the same motors: 100 A on average at stick 0.4, which shorts a coil in 4-5 s.
        [Test]
        public void AStalledMotorDrawsTheLowRpmLimit()
        {
            (int held, double mean, double most, int kicked) r = Held(null), late = Held(GoldenFlights.WithBluejay021), wrong = Held(s => s.Propulsion.Esc = null);
            TestContext.Out.WriteLine($"{r.held} samples (10 ms) of a rotor held at rest under drive: {r.mean:F1} A mean, {r.most:F1} A at most, {r.kicked} over the start's 25.7 A; "
                + $"on Bluejay 0.21's start: {late.held} samples, {late.mean:F1} A mean, {late.most:F1} A at most; "
                + $"the known-wrong: {wrong.held} samples, {wrong.mean:F1} A mean, {wrong.most:F1} A at most, {wrong.kicked} over 25.7 A");
            Clauses.All(c =>
            {
                c.That(r.held, Is.AtLeast(50), "a rotor is held (half a second of samples)");
                c.That(r.mean, Is.InRange(5.2, 29.7), "its current is the start's 25.7 A and its kicks', over Bluejay 0.21's 5.1 A");
                c.That(r.kicked, Is.AtMost(0.02 * r.held), "it draws more than the start's only in a kick, 26.6 ms of each try's 1.57 s");
                c.That(late.most, Is.AtMost(5.2), "on Bluejay 0.21's start its current is that start's, 5.1 A");
                c.That(wrong.mean, Is.GreaterThan(50), "the known-wrong's is the stall's");
                c.That(wrong.kicked, Is.GreaterThan(0.9 * wrong.held), "at its command for as long as it is held");
            });
        }

        // The 10 ms samples of a rotor held at rest under drive, by its bell or its blades, and their current: 2 s at stick 0.4. Held for two samples
        // before: one the ground stops in its run keeps its run's current until its ESC's timeout loses it, 16.3 ms at the most (w27_strikes.py section 5;
        // 21 A here from 1,350 rpm, and 14.5 and 9.2 A in the two samples after 471).
        static (int held, double mean, double most, int kicked) Held(Action<FlightSetup> edit)
        {
            GrindScenarios.Run r = GrindScenarios.Grind(Spec, "dry_crust", 0.4, 1, 2, edit: edit);
            double amps = 0, most = 0;
            int held = 0, kicked = 0;
            for (int i = 2; i < r.Samples.Count; i++)
            {
                if (r.Samples[i].Time < 0) continue;
                for (int c = 0; c < 4; c++)
                {
                    GrindScenarios.Corner k = r.Samples[i].Corners[c];
                    if (!(k.Amps > 0) || k.Rpm > 0 || r.Samples[i - 1].Corners[c].Rpm > 0 || r.Samples[i - 2].Corners[c].Rpm > 0) continue;
                    amps += k.Amps;
                    most = Math.Max(most, k.Amps);
                    if (k.Amps > 25.7) kicked++;
                    held++;
                }
            }
            return (held, held > 0 ? amps / held : 0, most, kicked);
        }

        // P48, a broken blade. The lost blade's pull m·r·ω² acts at the hub 16 mm over the upper bearing, the bearings 12 mm apart
        // (drone.json's internals): by design 9's statics the upper one carries (1 + l/s)·F, the lower l/s·F, and past the 685ZZ's C0r
        // of 276 N MotorShaft brinells them within the first turns (w27-pilot-flight 1.7, design B, model 118): δ = 1e-4·D_w·(R/C0r)².
        // By hand on three blades (w27-pilot-flight 1.3d; tools/flightbench/handcalc/blade_sheet3.py section 4): 6.67 g at 55.0 mm,
        // 0.3667 g·m, at the 1.7 kg hover's 7456 rpm 224 N (the two-blade sheet's 6.42 g at 51 mm at model 119's 9100 rpm: 300 N),
        // so 522 and 298 N, 0.57 and 0.19 µm at the cut; the controller spins it up, at most to full throttle's 1321 rad/s, where the
        // pull is 640 N, 1493 and 853 N on the bearings, 4.65 and 1.52 µm. The pull's band keeps its ±17 %. The known-wrong, model 116's and
        // 117's bearings (ContactSpec.BearingPull off), which read strikes and contacts but not the rotor's own unbalance, logs no
        // motor damage in 60 s of a root break.
        [Test]
        public void ARootBreakLoadsTheBearings()
        {
            BreakScenarios.Result r = BreakScenarios.Fly(Spec, 0, 0, false, 1, 1);
            BreakScenarios.Result wrong = BreakScenarios.Fly(Spec, 0, 0, false, 1, 1, edit: s => s.Contacts.BearingPull = false);
            TestContext.Out.WriteLine(r.Describe());
            TestContext.Out.WriteLine("the known-wrong: " + wrong.Describe());
            Clauses.All(c =>
            {
                c.That(r.Pull, Is.InRange(187.0, 261.0), "the lost blade pulls m·r·ω² at the hub");
                c.That(r.MotorEvents, Is.AtLeast(1), "the bearings past their static rating are brinelled");
                c.That(r.DentUpper, Is.InRange(0.57e-6, 4.65e-6), "the upper bearing's dent, from the cut's to full throttle's");
                c.That(r.DentLower, Is.InRange(0.19e-6, 1.52e-6), "the lower bearing's dent, from the cut's to full throttle's");
                c.That(wrong.MotorEvents, Is.EqualTo(0), "the known-wrong's bearings feel no pull");
            });
        }

        // P48, design B's fatigue in flight: the root break's bearings spend their drawn lives by Miner's rule, each step's
        // revolutions ω·dt/2π over L10·a1, L10 = (C_r/P)³·10⁶ (ISO 281) at its radial load P: the upper's (1 + l/s)·ω²·|U| and the
        // lower's (l/s)·ω²·|U| by design 9's statics, recomputed here step by step from the rotor's speed and its lost material,
        // within 1e-9 of the sum. The known-wrong, model 117's bearings (ContactSpec.BearingPull off), spends nothing.
        [Test]
        public void ARootBreaksBearingsSpendTheirLivesByMinersRule()
        {
            MotorInternals m = Spec.Internals[0];
            double l = m.HubHeight - m.UpperBearingHeight, s = m.UpperBearingHeight - m.LowerBearingHeight, cr = m.BearingDynamicRating;
            double upper = 0, lower = 0;
            BreakScenarios.Result r = BreakScenarios.Fly(Spec, 0, 0, false, 1, 1, (core, t) =>
            {
                MotorShaft shafts = core.Contacts.Shafts;
                DamagedRotor rotor = core.Propulsion.Rotor(0);
                double w = core.State.RotorSpeed[0], pull = Math.Sqrt(rotor.UnbalanceP * rotor.UnbalanceP + rotor.UnbalanceQ * rotor.UnbalanceQ) * w * w;
                double turns = w * FlightCore.Dt / (2 * Math.PI);
                upper += turns * Math.Pow((1 + l / s) * pull / cr, 3) / (MotorShaft.RatedRevolutions * shafts.LifeUpper(0));
                lower += turns * Math.Pow(l / s * pull / cr, 3) / (MotorShaft.RatedRevolutions * shafts.LifeLower(0));
            });
            BreakScenarios.Result wrong = BreakScenarios.Fly(Spec, 0, 0, false, 1, 1, edit: x => x.Contacts.BearingPull = false);
            TestContext.Out.WriteLine($"spent in 1 s: upper {r.SpentUpper:E4} (Miner's {upper:E4}) of {r.LifeUpper:F3} L10, lower {r.SpentLower:E4} "
                + $"(Miner's {lower:E4}) of {r.LifeLower:F3} L10; the known-wrong {wrong.SpentUpper} / {wrong.SpentLower}");
            Clauses.All(c =>
            {
                c.That(upper, Is.GreaterThan(0), "the upper bearing turns under the pull");
                c.That(r.SpentUpper, Is.EqualTo(upper).Within(upper * 1e-9), "the upper's life spent, Miner's sum");
                c.That(r.SpentLower, Is.EqualTo(lower).Within(lower * 1e-9), "the lower's");
                c.That(wrong.SpentUpper + wrong.SpentLower, Is.EqualTo(0), "the known-wrong's bearings never tire");
            });
        }

        // P48, design B's fatigue scatter: a bearing's life over L10 is ISO 281:2007's three-parameter Weibull (slope 1.5, minimum
        // 0.05·L10), so it gives the standard's a1 table (published: reliabilities 90, 95, 96, 97, 98, 99, 99.9 and 99.95 % give 1,
        // 0.64, 0.55, 0.47, 0.37, 0.25, 0.093 and 0.077) to its printed digits. A flight draws one life a bearing from its own stream,
        // motor.bearing_life, each within the bounds it records (0.05 and the life at the 0.999 tail), and every other draw of the
        // flight is the same with or without them. The known-wrong, a two-parameter Weibull without the minimum life, gives 0.209 at
        // 99 % against the table's 0.25: it fails.
        [Test]
        public void TheBearingsLivesAreISO281sWeibull()
        {
            var spec = new ContactSpec();
            var table = new[] { (0.90, 1.0, 0.005), (0.95, 0.64, 0.005), (0.96, 0.55, 0.005), (0.97, 0.47, 0.005), (0.98, 0.37, 0.005), (0.99, 0.25, 0.005),
                (0.999, 0.093, 0.0005), (0.9995, 0.077, 0.0005) };
            var with = new FlightCore(BreakScenarios.Setup(Spec, 3));
            FlightSetup off = BreakScenarios.Setup(Spec, 3);
            off.Contacts.BearingPull = false;
            var without = new FlightCore(off);
            var drawn = new List<ParameterDraw>();
            var others = new List<ParameterDraw>();
            foreach (ParameterDraw d in with.Random.Draws)
                (d.Stream == "motor.bearing_life" ? drawn : others).Add(d);
            double most = FlightRandom.LifeAt(spec.BearingLifeTail, spec.BearingLifeSlope, spec.BearingLifeMinimum);
            foreach (ParameterDraw d in drawn) TestContext.Out.WriteLine($"{d.Parameter} = {d.Value:F4} in [{d.Lo}, {d.Hi:F4}], draw {d.Index}");
            Clauses.All(c =>
            {
                foreach ((double reliability, double a1, double digits) in table)
                    c.That(FlightRandom.LifeAt(1 - reliability, spec.BearingLifeSlope, spec.BearingLifeMinimum), Is.EqualTo(a1).Within(digits),
                        $"a1 at {reliability:P2} reliability");
                c.That(FlightRandom.LifeAt(0.01, spec.BearingLifeSlope, 0), Is.Not.EqualTo(0.25).Within(0.005), "the known-wrong fails the table");
                c.That(drawn.Count, Is.EqualTo(8), "a life a bearing, two a motor");
                for (int k = 0; k < drawn.Count; k++)
                {
                    ParameterDraw d = drawn[k];
                    c.That(d.Parameter, Is.EqualTo("motor.bearing_life." + new[] { "rr", "fr", "rl", "fl" }[k / 2] + (k % 2 == 0 ? ".upper" : ".lower")), "its name");
                    c.That((d.Lo, d.Hi, d.Index), Is.EqualTo((spec.BearingLifeMinimum, most, (ulong)k)), d.Parameter + "'s bounds and index");
                    c.That(d.Value, Is.InRange(d.Lo, d.Hi), d.Parameter);
                }
                c.That(others.Count, Is.EqualTo(without.Random.Draws.Count), "the flight's other draws");
                for (int k = 0; k < others.Count && k < without.Random.Draws.Count; k++)
                    c.That((others[k].Parameter, others[k].Value), Is.EqualTo((without.Random.Draws[k].Parameter, without.Random.Draws[k].Value)), "draw " + k);
            });
        }

        // P48 and (c), a strike. A blade cannot flap over a face it meets nearly edge-on: to clear a face p past its tip it must
        // deflect p/sin β out of the disc, and at sin β 0.06–0.08 (a level drone into a wall) that is 98 mm on the first pass and
        // over a metre later, more than the 127 mm blade's span. The face crushes or breaks it back to the meeting radius r_m.
        // The known-wrong, model 116's bend branch (k_f·p·cot β under the crush), breaks one station a pass (2.9 mm) by the slap's
        // capped peak: at 10 m/s into masonry the leading tips end at 120–125.6 mm while the face met them at 12.7–119.6 mm.
        [Test]
        public void AWallCutsTheLeadingBladesBackToItsFace()
        {
            List<PropStrikes.PassRecord> passes = null;
            BreakScenarios.StrikeResult r = BreakScenarios.Strike(Spec, BreakScenarios.Target.Wall, 10, 1, 0.5, (core, since) =>
            {
                if (passes == null && core.Strikes != null) core.Strikes.Record = passes = new List<PropStrikes.PassRecord>();
            });
            TestContext.Out.WriteLine(r.Describe());
            double station = Spec.Blade.Span * 0.127; // one station of the blade law, 2.86 mm
            int edgeOn = 0, past = 0;
            foreach (PropStrikes.PassRecord p in passes)
            {
                if (p.Mode == StrikeMode.Carve || p.Mode == StrikeMode.Glance || p.Jammed || !(p.Tilt < 0.2) || !(p.Radius < p.TipBefore * 0.127)) continue;
                edgeOn++;
                if (p.TipAfter * 0.127 > p.Radius + station) past++;
                if (edgeOn <= 8) TestContext.Out.WriteLine(StrikeScenarios.Line(p));
            }
            TestContext.Out.WriteLine($"{edgeOn} edge-on passes, {past} left past the face they met");
            Clauses.All(c =>
            {
                c.That(edgeOn, Is.AtLeast(3), "the leading blades meet the wall edge-on");
                c.That(past, Is.EqualTo(0), "no blade is left past the face it met by more than a station");
            });
        }
    }
}
