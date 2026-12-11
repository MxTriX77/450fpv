using System;
using System.Collections.Generic;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w27-prop-damage (the pilot's P47 and P48, docs/reviews/w27-prop-damage.md): what grinding, a broken blade and a strike must do
    // at the pilot's setup (GrindScenarios, BreakScenarios), each against the physics it rests on. All four are red on model 116
    // (tools/simtests/known-red.txt, with the numbers); the known-wrong each fails is the model as it stands, named in its comment.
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

        // P47, the overheat. BLHeli_S never holds a stalled motor at full duty (the BLHeli_S source, SiLabs/BLHeli_S.asm, published,
        // docs/reviews/w27-prop-damage.md E1): below about 5000 rpm set_pwm_limit_low_rpm caps the duty at 9·(255 div Comm_Period4x_H),
        // never under Pwm_Limit_Beg 25/255 (FlightCore.BlheliSLowRpmFloor); with no zero crossings it leaves run mode, retries the
        // start at that limit, and after the 4th stall stops the motor. A held motor so draws about 0.098·25 V/0.11 Ω ≈ 22 A while it
        // tries, then nothing, however hard the stick asks. The known-wrong, model 116's unprotected stall (drone.json: "acts only in
        // the spin-up from idle and is left out"), draws d·V/R: 70–132 A at stick 0.4, which shorts a coil in 3–11 s and fails the
        // motor in 8–20 s.
        [Test]
        public void AStalledMotorDrawsTheLowRpmLimit()
        {
            GrindScenarios.Run r = GrindScenarios.Grind(Spec, "dry_crust", 0.4, 1, 2);
            double amps = 0;
            int held = 0;
            foreach (GrindScenarios.Sample s in r.Samples)
            {
                if (s.Time < 0) continue;
                foreach (GrindScenarios.Corner k in s.Corners)
                {
                    if (!(k.Rpm < 300 && k.Command > 0.2)) continue;
                    amps += k.Amps;
                    held++;
                }
            }
            double mean = held > 0 ? amps / held : 0;
            TestContext.Out.WriteLine($"{held} samples (10 ms) of a rotor held under 300 rpm at a command over 0.2: {mean:F1} A mean");
            Clauses.All(c =>
            {
                c.That(held, Is.AtLeast(50), "a rotor is held (half a second of samples)");
                c.That(mean, Is.AtMost(25.0), "its current is the low-rpm floor's, about 22 A");
            });
        }

        // P48, a broken blade. The lost blade's pull m·r·ω² (6.42 g at 51 mm at 9100 rpm: about 300 N, 290–323 N measured) acts at
        // the hub 16 mm over the upper bearing, the bearings 12 mm apart (drone.json's internals): by design 9's statics the upper
        // one carries (1 + l/s)·F ≈ 700 N, the lower l/s·F ≈ 400 N, both past the 685ZZ's C0r of 276 N, so MotorShaft brinells
        // them within the first turns. The known-wrong, model 116's bearings, which read strikes and contacts but not the rotor's
        // own unbalance, logs no motor damage in 60 s of a root break.
        [Test]
        public void ARootBreakLoadsTheBearings()
        {
            BreakScenarios.Result r = BreakScenarios.Fly(Spec, 0, 0, false, 1, 1);
            TestContext.Out.WriteLine(r.Describe());
            Clauses.All(c =>
            {
                c.That(r.Pull, Is.InRange(250.0, 350.0), "the lost blade pulls m·r·ω² at the hub");
                c.That(r.MotorEvents, Is.AtLeast(1), "the bearings past their static rating are brinelled");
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
