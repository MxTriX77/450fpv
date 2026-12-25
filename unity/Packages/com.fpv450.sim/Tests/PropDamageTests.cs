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

        // P47, the grind. A blade resting on soil bears its share of the side-lying drone at the soil's bearing pressure c·N_c (dry
        // crust 20 kPa × 5.14 = 103 kPa: about 13 N on a 2–6 mm edge sinks it a few centimetres, published Prandtl), so on the
        // throttle the blade meets only that depth and carves it at the motor's drive: the rotor turns and grinds. The known-wrong,
        // model 116's resting blade that bears nothing in soil, lets the disc settle 106 mm deep, and its first pass needs 92–124 J
        // against the rotor's 1.3–2.4 J: it jams at 0.03 s and its gap packs with dirt at once, so it stays at 0 rpm to the end (dry
        // crust, sod and weeds at sticks 0.2 and 0.4, every seed). The turns are counted from the rotor's speed, not from strike
        // events: a jammed blade logs one every step it presses the soil (over 10 000 in 30 s on sod at 0 rpm).
        [Test]
        public void APropInTheGroundGrindsBeforeItStalls()
        {
            GrindScenarios.Run r = GrindScenarios.Grind(Spec, "dry_crust", 0.4, 1, 2);
            TestContext.Out.WriteLine(r.Summary());
            double most = 0, packed = double.PositiveInfinity;
            for (int c = 0; c < 4; c++)
            {
                if ((r.Grinding & (1 << c)) == 0) continue;
                double turns = 0;
                foreach (GrindScenarios.Sample s in r.Samples)
                    if (s.Time > 0) turns += s.Corners[c].Rpm / 60 * 0.01;
                TestContext.Out.WriteLine($"{GrindScenarios.Ids[c]}: {turns:F1} turns in 2 s");
                most = Math.Max(most, turns);
                if (!double.IsNaN(r.PackedAt[c])) packed = Math.Min(packed, r.PackedAt[c]);
            }
            Clauses.All(c =>
            {
                c.That(r.Grinding, Is.Not.EqualTo(0), "a prop is in the ground");
                c.That(most, Is.AtLeast(20.0), "the grinding rotor turns: at least 20 turns in 2 s");
                c.That(packed, Is.GreaterThan(0.1), "its gap does not pack with dirt in the first 0.1 s");
            });
        }

        // P47, the overheat. An ESC never holds a stalled motor at full duty: Bluejay 0.21 (D-183) starts it at no more than 5 of 255 of
        // duty and gives it up after three failed starts (EscFirmware, w27-pilot-flight 1.6a; EscProtectionTests has the law). So on its
        // side on dry crust the rotors whose bells the ground holds draw the start's 5.1 A at most while they are tried (the hand's,
        // w27_grinding.py section 1: 5/255 of the bus over 0.096 ohm), however hard the stick asks. The known-wrong, model 124's
        // unprotected stall (PropulsionSpec.Esc null), draws d·V/R into the same motors: 89 A and 87 A on average at stick 0.4, which
        // shorts a coil in 4-5 s.
        [Test]
        public void AStalledMotorDrawsTheLowRpmLimit()
        {
            (int held, double mean, double most) r = Held(null), wrong = Held(s => s.Propulsion.Esc = null);
            TestContext.Out.WriteLine($"{r.held} samples (10 ms) of a rotor held at rest under drive: {r.mean:F1} A mean, {r.most:F1} A at most; "
                + $"the known-wrong: {wrong.held} samples, {wrong.mean:F1} A mean, {wrong.most:F1} A at most");
            Clauses.All(c =>
            {
                c.That(r.held, Is.AtLeast(50), "a rotor is held (half a second of samples)");
                c.That(r.most, Is.AtMost(5.2), "its current is the start's, 5.1 A");
                c.That(wrong.mean, Is.GreaterThan(50), "the known-wrong's is the stall's");
            });
        }

        // The 10 ms samples of a rotor held at rest under drive, by its bell or its blades, and their current: 2 s at stick 0.4.
        static (int held, double mean, double most) Held(Action<FlightSetup> edit)
        {
            GrindScenarios.Run r = GrindScenarios.Grind(Spec, "dry_crust", 0.4, 1, 2, edit: edit);
            double amps = 0, most = 0;
            int held = 0;
            foreach (GrindScenarios.Sample s in r.Samples)
            {
                if (s.Time < 0) continue;
                foreach (GrindScenarios.Corner k in s.Corners)
                {
                    if (!(k.Amps > 0) || k.Rpm > 0) continue;
                    amps += k.Amps;
                    most = Math.Max(most, k.Amps);
                    held++;
                }
            }
            return (held, held > 0 ? amps / held : 0, most);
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
