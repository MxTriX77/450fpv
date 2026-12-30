using System;
using System.Collections.Generic;
using System.Linq;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // The entry rule's guards that no other test held (w27-pilot-flight 1.9d, PropStrikes.Stands, Aside and Jams; QA's third review of it, built with 1.9i): what a
    // passage has paid spares the rest of it, what it has not paid is owed, and a stop is one jam a stay.
    public sealed class EntryGuardTests
    {
        const int fl = 3, Blades = 3;

        // fl's rotor let down to a bite past a face (m) for one step at a speed (rad/s), the drone's hub still, the rotor loose of its load: its passes.
        static List<PropStrikes.PassRecord> Step(EntryTests.Lowered low, double bite, double omega)
        {
            low.Rig.Now.RotorSpeed[fl] = omega;
            low.Rig.Core.Propulsion.SetShaftLoad(fl, 0, 0, 0, 0);
            low.Step(0.001 + bite, 0, omega);
            return low.Rig.Core.Strikes.Record.FindAll(r => r.Corner == fl);
        }

        // Blade 1 an angle (rad) short of straight down.
        static EntryTests.Lowered Short(string surface, double angle, double omega, Action<ContactSpec> edit = null) =>
            new EntryTests.Lowered(surface, Math.PI - angle - 2 * Math.PI / Blades, omega, edit);

        // A rotor asphalt stops, driven on at 40 rad/s step after step: 6 mm past its tip the face asks it for a rub of some 1.95 J, thirty times what the rotor has. Each blow pays
        // what the rotor had, 0.063 J, and the next is asked for that much less: set down on the face anew it has still paid (Aside), and the blade
        // is worn by what is left of the rub, not by the whole of it again.
        [Test]
        public void ARotorDrivenOnOwesTheRestOfItsRub()
        {
            var low = Short("asphalt", 0.12, 40);
            var rubs = new List<PropStrikes.PassRecord>();
            for (int k = 0; k < 16; k++) rubs.AddRange(Step(low, 0.006, 40).Where(r => r.Jammed && r.Mode == StrikeMode.Wear));
            foreach (PropStrikes.PassRecord r in rubs) TestContext.Out.WriteLine($"asked for {r.Friction:F4} J of rub and {r.Wear * 1e9:F4} mm³ of wear, paid {r.Used:F4} J");
            Assert.That(rubs.Count, Is.GreaterThan(4), "the premise: it is stopped again and again");
            Clauses.All(c =>
            {
                for (int k = 2; k < rubs.Count; k++)
                {
                    c.That(rubs[k - 1].Friction - rubs[k].Friction, Is.EqualTo(rubs[k - 1].Used).Within(2).Percent, $"blow {k}: asked for less by what the last one paid, J");
                    c.That(rubs[k].Wear / rubs[k].Friction, Is.EqualTo(rubs[1].Wear / rubs[1].Friction).Within(0.1).Percent, $"blow {k}: the wear of the rub it is asked for, m³/J");
                }
            });
        }

        // A blade that has crossed the bottom has paid for it: on timber at 150 rad/s one crosses 1.5 mm deep, then the hub drops to 9 mm with the blade just behind the bottom. It takes
        // its pass there for what that depth asks, less the crossing's carve.
        [Test]
        public void ACrossingIsPaidForBehindTheBottom()
        {
            EntryTests.Lowered low = Short("timber", 0.075, 150), fresh = Short("timber", 0.075, 150);
            PropStrikes.PassRecord crossing = Step(low, 0.0015, 150).Single(), behind = Step(low, 0.009, 150).Single();
            Assert.That(Step(fresh, -0.006, 150), Is.Empty, "the premise: clear of the wood");
            PropStrikes.PassRecord whole = Step(fresh, 0.009, 150).Single();
            TestContext.Out.WriteLine($"crossing {crossing.Work:F4} J, then behind the bottom {behind.Work:F4}; one that had not crossed {whole.Work:F4}");
            Assert.That((crossing.Jammed, crossing.Work > 0.2), Is.EqualTo((false, true)), "the premise: it crosses, and pays for it");
            Assert.That(behind.Work, Is.EqualTo(whole.Work - crossing.Work).Within(1).Percent, "the rest of it, J");
        }

        // A crossing its own standing pass met as deep is spared: on timber at 300 rad/s a blade is met 4.5 mm in on its way down, and pays; the hub lifts, and it crosses the bottom
        // 2.5 mm deep. Nothing more is asked of it.
        [Test]
        public void ACrossingItsStandingPassMetAsDeepIsSpared()
        {
            EntryTests.Lowered low = Short("timber", 0.45, 300);
            PropStrikes.PassRecord standing = Step(low, 0.006, 300).Single();
            double met = low.In(1).Tip;
            List<PropStrikes.PassRecord> crossing = Step(low, 0.0025, 300);
            TestContext.Out.WriteLine($"met {met * 1e3:F2} mm in for {standing.Work:F3} J, then {crossing.Count} passes as it crosses 2.5 mm deep");
            Assert.That((standing.Jammed, met > 0.004), Is.EqualTo((false, true)), "the premise: a standing pass that pays");
            Assert.That(crossing, Is.Empty);
        }

        // But only for what has been paid: a blade its load pressed 4.4 mm into timber, at rest, has met it as deep and paid nothing. Turned loose,
        // the hub lifted, it crosses the bottom 2 mm deep, and is asked for that.
        [Test]
        public void ACrossingNothingHasPaidForIsAskedFor()
        {
            var low = Short("timber", 0.10, 0);
            for (int k = 1; k <= 50; k++) low.Step(0.001 + 0.0001 * k, 0.1, 0);
            double pressed = low.In(1).Tip;
            Assert.That((low.Resting, pressed > 0.004), Is.EqualTo((true, true)), "the premise: pressed in, at rest");
            Assert.That(Step(low, 0.005, 12), Is.Empty, "the premise: loose, it has met the face");
            List<PropStrikes.PassRecord> all = Step(low, 0.002, 100);
            TestContext.Out.WriteLine($"pressed {pressed * 1e3:F2} mm in; then {string.Join("; ", all.Select(r => StrikeScenarios.Line(r)))}");
            Assert.That(all.Count, Is.EqualTo(1), "the crossing's pass");
            Assert.That(all[0].Work, Is.GreaterThan(0.1), "J");
        }

        // One jam a stay on a face too (1.9i; in soil since 1.9d, EntryTests.ADrivenRotorTheSoilHoldsIsJammedOnce): the rotor driven on against asphalt is stopped blow by blow and
        // logged once, until it has been out and run a blade's interval. The blows, their events and the rotor's speeds are the known-wrong's, which logged each.
        [Test]
        public void ADrivenRotorAFaceStopsIsJammedOnce()
        {
            (int Blows, int Jams, double Paid) Drive(bool on)
            {
                var low = Short("asphalt", 0.12, 40, c => c.FreeShaft = on);
                int blows = 0;
                double paid = 0;
                foreach (double bite in new[] { 0.006, -0.010, 0.006 })
                    for (int k = 0; k < (bite > 0 ? 16 : 60); k++)
                        foreach (PropStrikes.PassRecord r in Step(low, bite, 40).Where(r => r.Jammed))
                        {
                            blows++;
                            paid += r.Used;
                        }
                return (blows, low.Rig.Log.Count(e => e.Kind == EventKind.RotorJammed && e.Index == fl), paid);
            }
            (int Blows, int Jams, double Paid) once = Drive(true), each = Drive(false);
            TestContext.Out.WriteLine($"{once.Blows} blows of {once.Paid:F3} J logged as {once.Jams} jams; the known-wrong {each.Blows} of {each.Paid:F3} as {each.Jams}");
            Assert.That(once.Blows, Is.GreaterThan(6), "the premise: blow by blow");
            Assert.That(once.Jams, Is.EqualTo(2), "one a stay");
            Assert.That((each.Blows, each.Paid), Is.EqualTo((once.Blows, once.Paid)), "a log matter only");
            Assert.That(each.Jams, Is.EqualTo(each.Blows), "the known-wrong's, each its own");
        }

        // Run it has only by turning on over the rest speed for a blade's interval, 2.09 rad. What a rotor turned before a rest does not count after it: stopped in dry crust, lifted out,
        // turned 1.8 rad, at rest, turned 0.2 rad and let down again, it is in its first jam still. Counted through (the entry rule as it was built), it was jammed anew.
        [Test]
        public void WhatARotorTurnedBeforeARestIsNoRun()
        {
            var low = new EntryTests.Lowered("dry_crust", 0.4, 60);
            void Down()
            {
                low.Rig.Now.RotorSpeed[fl] = 60;
                low.Rig.Core.Propulsion.SetShaftLoad(fl, 0, 0, 0, 0);
                for (int k = 1; k <= 60 && low.Omega > low.Rig.Core.Contacts.Spec.BladeRestSpeed; k++) low.Step(0.001 * k, 1, 60);
                Assert.That(low.Omega, Is.LessThanOrEqualTo(low.Rig.Core.Contacts.Spec.BladeRestSpeed), "the premise: the soil stops it");
            }
            Down();
            for (int k = 0; k < 30; k++) Step(low, -0.020, 60);
            for (int k = 0; k < 5; k++) Step(low, -0.020, 0);
            Assert.That(low.Resting, Is.True, "the premise: it rests");
            for (int k = 0; k < 3; k++) Step(low, -0.020, 60);
            Down();
            Assert.That(low.Rig.Log.Count(e => e.Kind == EventKind.RotorJammed && e.Index == fl), Is.EqualTo(1));
        }

        // Nor has a held rotor run, however long its motor spins it up against the wood: 230 steps at 10 rad/s, 2.3 rad's worth, of a 1.46 J carve in timber that they do not finish.
        // Lifted off for a step and stopped again where it stood, it is in its first jam.
        [Test]
        public void AHeldRotorHasNotRun()
        {
            EntryTests.Lowered low = Short("timber", 0.12, 40);
            Assert.That(Step(low, 0.004, 40).Single().Jammed, Is.True, "the premise: stopped");
            for (int k = 0; k < 230; k++) Assert.That(Step(low, 0.004, 10).Any(r => r.Grind && r.Jammed), Is.True, $"the premise: held, step {k}");
            Step(low, -0.020, 10);
            Assert.That(Step(low, 0.004, 40).Any(r => r.Jammed && !r.Grind), Is.True, "the premise: stopped again");
            Assert.That(low.Rig.Log.Count(e => e.Kind == EventKind.RotorJammed && e.Index == fl), Is.EqualTo(1));
        }

        // QA's third review: APassageOverAFaceIsPaidOnce holds the hub still, so a passage takes one standing pass at the most and nothing after its crossing. Here the
        // hub sinks on while the rotor is held at its speed: a blade may be met several times before the bottom, and again behind it. All of a passage
        // together may ask no more than one pass of the line, hub still, at the deepest the rim came in it: its rub on asphalt with its wear, its
        // carve on timber. A slow rotor's rub stops it there, so the speeds are those that carry a ride through.
        [TestCase("asphalt")]
        [TestCase("timber")]
        public void ARideMetTwiceRubsOnce(string surface)
        {
            int several = 0, standing = 0, over = 0;
            double worst = 0, worstWear = 0;
            string at = "", atWear = "";
            for (double omega = 335; omega <= 410; omega += 15)
            {
                var ask = new double[27];
                var wear = new double[27];
                for (int i = 1; i < ask.Length; i++)
                {
                    ask[i] = ask[i - 1];
                    wear[i] = wear[i - 1];
                    for (int n = 0; n < 3; n++)
                    {
                        var low = new EntryTests.Lowered(surface, 2 * Math.PI / Blades * n / 3, omega, c => c.BladeEntry = false);
                        for (int k = 1; k <= 40 && low.Passes == 0; k++)
                        {
                            low.Rig.Now.RotorSpeed[fl] = omega;
                            low.Step(0.001 + 0.0005 * i, 0, 1e9);
                            foreach (PropStrikes.PassRecord r in low.Rig.Core.Strikes.Record.Where(r => r.Corner == fl && !r.Grind))
                            {
                                ask[i] = Math.Max(ask[i], surface == "timber" ? r.Work : r.Friction);
                                wear[i] = Math.Max(wear[i], r.Wear);
                            }
                        }
                    }
                }
                foreach (double sink in new[] { 0.2, 0.5, 1.0, 1.5, 2 })
                    for (int n = 0; n < 24; n++)
                    {
                        var low = new EntryTests.Lowered(surface, 2 * Math.PI / Blades * n / 24, omega);
                        var asked = new double[Blades];
                        var worn = new double[Blades];
                        var text = new string[Blades];
                        var passes = new int[Blades];
                        bool stopped = false;
                        for (int k = 1; !stopped && k <= 80 && sink * k * 0.001 < 0.013; k++)
                        {
                            low.Rig.Now.RotorSpeed[fl] = omega;
                            double down = sink * k * 0.001;
                            low.Step(down, sink, 1e9);
                            foreach (PropStrikes.PassRecord r in low.Rig.Core.Strikes.Record.Where(r => r.Corner == fl && !r.Grind))
                            {
                                if (r.Jammed) { stopped = true; break; }
                                asked[r.Blade] += surface == "timber" ? r.Work : r.Friction;
                                worn[r.Blade] += r.Wear;
                                text[r.Blade] += $" [{r.Mode} {r.SpeedBefore:F0}->{r.SpeedAfter:F0}, {(r.TipBefore * 127 - r.Radius * 1e3):F2} mm along it in, rub {r.Friction:F3}, work {r.Work:F3} J, tip {r.TipBefore * 127:F1}->{r.TipAfter * 127:F1}]";
                                passes[r.Blade]++;
                                if (passes[r.Blade] < 2) continue;
                                several++;
                                if (passes[r.Blade] > 2) standing++;
                                int cell = Math.Min(ask.Length - 1, (int)Math.Ceiling((down - 0.001) / 0.0005));
                                double ratio = asked[r.Blade] / ask[cell], ratioWear = worn[r.Blade] / wear[cell];
                                if (ratio > 1.02) over++;
                                if (ratio > worst) { worst = ratio; at = $"{omega} rad/s, {sink} m/s, phase {n}, blade {r.Blade}, {(down - 0.001) * 1e3:F2} mm in, of {ask[cell]:F3} J:{text[r.Blade]}"; }
                                if (ratioWear > worstWear) { worstWear = ratioWear; atWear = $"{omega} rad/s, {sink} m/s, phase {n}, blade {r.Blade}"; }
                            }
                            for (int b = 0; b < Blades; b++)
                            {
                                if (low.In(b).Tip > 0) continue;
                                asked[b] = worn[b] = 0;
                                text[b] = "";
                                passes[b] = 0;
                            }
                        }
                    }
            }
            TestContext.Out.WriteLine($"RIDE {surface}: {several} passes that met a passage again, {standing} of them a third or later, {over} past the line's one by 2 %; the most {worst:F3} ({at}); of its wear {worstWear:F3} ({atWear})");
            Assert.That(several, Is.GreaterThan(4), "the premise: passages met more than once");
            Assert.That(worst, Is.LessThan(1.05), "a passage's passes together, of one whole pass at the deepest, the line's read every half millimetre");
            Assert.That(worstWear, Is.LessThan(1.05), "and their wear");
        }
    }
}
