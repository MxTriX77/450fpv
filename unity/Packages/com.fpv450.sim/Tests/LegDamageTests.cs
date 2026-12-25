using System;
using System.Collections.Generic;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // p7g-legs 1.2: the legs' failure law (LegDamage) on the contact model's loads with the legs' side give, its strength
    // draws and its log. The touches are free bodies (LegScenarios: the throttle cut, the rigid-body landing of 1.1's onsets),
    // and the known-wrong of each is named. A damaged leg's consequences for the drone are 1.3's: here the state, the set,
    // the events and the leg's own give.
    public sealed class LegDamageTests
    {
        // w17-four-legs 1.3: model 105's drone on its skids (the fixture), the file this was written on, until the four legs' tubes are refined (photo W).
        const double G = 9.80665;

        static DroneSpec Spec => SkidsDrone.Spec();

        static MaterialRow[] Materials(out ulong hash) => ContactScenarios.RepositoryMaterials(out hash);

        static LegScenarios.Outcome Run(LegScenarios.Touch t)
        {
            MaterialRow[] m = Materials(out ulong h);
            return LegScenarios.Run(Spec, m, h, t);
        }

        static LegScenarios.Touch Down(double speed, ulong seed, double rollDeg = 0, double pitchDeg = 0) =>
            new LegScenarios.Touch { Velocity = new Double3(0, -speed, 0), Seed = seed, RollDeg = rollDeg, PitchDeg = pitchDeg };

        static string Describe(LegScenarios.Outcome o)
        {
            var parts = new List<string>();
            for (int c = 0; c < 4; c++)
                parts.Add($"{LegDamage.Names[c]} {o.Flags[c]} {LegScenarios.SetDegrees(o.Set[c]):F2}° (M {o.PeakMoment[c]:F2} N·m, P {o.PeakAxial[c]:F0} N)");
            return string.Join("; ", parts) + $"; tilt {o.MaxTilt:F1}°, {o.Events.Count} leg events, {o.Tunnels} tunnels";
        }

        // The legs' law of a flight drawn on a seed, for its capacities.
        static LegDamage Drawn(ulong seed)
        {
            MaterialRow[] m = Materials(out ulong h);
            return new LegDamage(Spec.BuildContacts(Spec.Nominal, m, h).Legs, new FlightRandom(seed));
        }

        // ---- A normal landing leaves every leg intact ---------------------------------------------------------------------

        [Test, Timeout(900000)] // 256 s in Unity on a loaded machine
        public void ANormalLandingLeavesEveryLegIntact()
        {
            // Level within 2° at 0.5 m/s down, the throttle cut, on the rigid floor and on the range's straw and bare soil,
            // seeds 1–40: every leg intact, and the flight is the elastic legs' bit for bit (the record and the events, the law's
            // own judged moment aside). The known-wrong: the strength floor at its weakest bounds with no side give, the rigid
            // stick anchor of model 37 (26 kN/m across the foot), cracks a leg on the 2° touch.
            var sites = new List<(string, ContactScenarios.Site?, double, double)>
            {
                ("floor level", null, 0, 0), ("floor rolled 2°", null, 2, 0), ("floor pitched 2°", null, 0, 2), ("floor rolled and pitched 2°", null, 2, 2),
                ("S04's straw", RangeScenarios.At(RangeScenarios.Straw, 0), 2, 0), ("S04's bare soil", RangeScenarios.At(RangeScenarios.Soil, 0), 2, 0),
            };
            foreach ((string name, ContactScenarios.Site? site, double roll, double pitch) in sites)
            {
                double worst = 0;
                for (ulong seed = 1; seed <= 40; seed++)
                {
                    LegScenarios.Touch t = Down(0.5, seed, roll, pitch);
                    t.Site = site;
                    t.Seconds = site == null ? 2 : 1.5;
                    LegScenarios.Outcome o = Run(t);
                    for (int c = 0; c < 4; c++) Assert.That(o.Flags[c], Is.EqualTo(LegFlags.None), $"{name}, seed {seed}: {Describe(o)}");
                    t.Elastic = true;
                    Assert.That(Run(t).Hash, Is.EqualTo(o.Hash), $"{name}, seed {seed}: the elastic legs' flight");
                    LegDamage d = Drawn(seed);
                    for (int c = 0; c < 4; c++) worst = Math.Max(worst, o.PeakMoment[c] / d.CrackMoment(c));
                }
                TestContext.Out.WriteLine($"{name}: every leg intact on seeds 1–40, the clamp's moment at most {worst:P0} of its leg's crack moment");
            }
        }

        // ---- A harsh landing bends a leg --------------------------------------------------------------------------------

        // The level touchdown speed at which a leg's bow first reaches its clamp's edge's first yield (the set's onset), by
        // energy on a quarter of the drone (undamped, so a lower bound; ζ 0.2 lowers the dynamic peak to about 0.82): the
        // spring's energy at the buckling load, P²/(2k), and the bow's shortening at that moment, P·Δ, Δ = 2.5816·w²/L with
        // the bow's w = M_c/(0.7151·P), less the weight's work over the compression.
        static double SetSpeed(LegDamage d, int leg, double mass)
        {
            LegDamageSpec s = d.Spec;
            double k = Spec.Legs.Stiffness, p = d.BucklingLoad;
            double mc = d.YieldMoment(leg, p); // the set starts at the section's yield (w9 2.6)
            double w = mc / (LegDamage.BowMoment * p), bow = LegDamage.BowShortening * w * w / s.FreeLength;
            double quarter = mass / 4, energy = p * p / (2 * k) + p * bow - quarter * G * (p / k + bow);
            return Math.Sqrt(2 * energy / quarter);
        }

        [Test]
        public void AHarshLandingBendsALeg()
        {
            MaterialRow[] m = Materials(out ulong h);
            double mass = Spec.BuildMass(Spec.Nominal).Properties.Mass;
            foreach (ulong seed in new ulong[] { 1, 2, 3 })
            {
                LegDamage d = Drawn(seed);
                int weakest = 0;
                double derived = double.PositiveInfinity;
                for (int c = 0; c < 4; c++)
                {
                    double v = SetSpeed(d, c, mass);
                    if (v < derived)
                    {
                        derived = v;
                        weakest = c;
                    }
                }
                // The sim's own onset: the lowest level touchdown speed (to 5 mm/s) that leaves a leg set (or lost past it). Since w9 2.6
                // a crack (the edge's local yield) comes before the set, so the crack alone does not count.
                static bool Bent(LegScenarios.Outcome x)
                {
                    for (int c = 0; c < 4; c++) if ((x.Flags[c] & (LegFlags.Set | LegFlags.Broken)) != 0) return true;
                    return false;
                }
                double lo = derived * 0.6, hi = derived / 0.6;
                Assert.That(Bent(Run(Down(hi, seed))), "a leg sets at " + hi.ToString("F2") + " m/s");
                while (hi - lo > 0.005)
                {
                    double mid = (lo + hi) / 2;
                    if (Bent(Run(Down(mid, seed)))) hi = mid;
                    else lo = mid;
                }
                TestContext.Out.WriteLine($"seed {seed}: leg_{LegDamage.Names[weakest]} the weakest, its set onset {derived:F3} m/s undamped (derived), "
                    + $"{derived / 0.82:F3} m/s at ζ 0.2's 0.82; the sim's onset {hi:F3} m/s");
                Assert.That(hi / (derived / 0.82), Is.EqualTo(1).Within(0.1), "the sim's onset is the derivation's, damped");
                // The set's window: from the onset a set grows to a degree or two, and past about 1.06 times it a leg parts.
                foreach (double over in new[] { 1.0, 1.08, 1.15 })
                    TestContext.Out.WriteLine($"  at {over:F2}×, {hi * over:F3} m/s: {Describe(Run(Down(hi * over, seed)))}");
                // At the onset itself (w9 2.6): on the section's yield a set's window is narrow, the kink (1.11 × the yield) about
                // 4 % of speed over it in a level landing, where the bow's moment rises with the root of its shortening and the bowed
                // leg kinks and is lost (Broken: the bow's fold is not modelled). Model 90's set ran from the edge's crack to 2.98 N·m.
                double speed = hi;
                LegScenarios.Outcome o = Run(Down(speed, seed)), elastic = Run(new LegScenarios.Touch { Velocity = new Double3(0, -speed, 0), Seed = seed, Elastic = true });
                TestContext.Out.WriteLine($"  at the onset, {speed:F3} m/s: {Describe(o)}");
                int set = 0;
                for (int c = 0; c < 4; c++)
                {
                    if ((o.Flags[c] & LegFlags.Set) == 0 || (o.Flags[c] & LegFlags.Broken) != 0) continue;
                    set++;
                    Assert.That(LegScenarios.SetDegrees(o.Set[c]), Is.GreaterThan(0), "its set angle is logged");
                    Assert.That(o.Events.Exists(e => e.Value.Kind == EventKind.LegSet && e.Value.Part == d.Spec.Parts[c]), "its LegSet event names it");
                }
                Assert.That(set, Is.GreaterThan(0), "a leg keeps a set after the drone rests");
                Assert.That(o.Core.State.Velocity.Length(), Is.LessThan(0.05), "the drone rests");
                for (int c = 0; c < 4; c++) Assert.That(elastic.Flags[c], Is.EqualTo(LegFlags.None), "the known-wrong elastic leg keeps none");
            }
        }

        // ---- Not parallel enough to the ground --------------------------------------------------------------------------

        [Test]
        public void NotParallelEnoughToTheGround()
        {
            // At 1.1 m/s down: level, then rolled right side down 10°, 20° and 30°, seeds 1–40. The rolled touch loads the first
            // skid's legs alone: the body turns about its centre of mass on their struts, and they bend across under it and bow.
            // The known-wrong splits the legs' load evenly over the four, along them. At the pilot's normal 0.5 m/s the shares are
            // a step (level and 10° intact on every seed, 20° and 30° damaged on all, most legs broken); at 1.1 m/s the
            // strengths' spread shows at 10° (33 of 40 seeds, none broken), and level stays intact.
            // Model 41 (p7g-legs 1.3): past its 47 N sway load a leg's side give is gone and the axial load on its deflection
            // bends it at the clamp (P·δ), so the second skid's legs, landing loaded while the body still rolls about their stuck
            // feet, crack too (80 of 80 at every roll: about 240 N on 8 mm); the first-touching legs' share still rises with the
            // roll (41, 66, 80 of 80; broken 0, 28, 80), and level stays intact.
            // Model 49 (p7g-legs 1.4): on the lever a heavily loaded leaning leg's clamp moment is the link's statics, small, not P·δ
            // on an unbounded give, so at 1.1 m/s 10° and 20° leave every leg intact (0, 0, 0, 100 % of seeds, level to 30°: the
            // step is back) and the strengths' spread shows at 1.5 m/s, where level is still intact; the touch is flown there.
            const double speed = 1.5;
            double[] rolls = { 0, 10, 20, 30 }, shares = new double[4];
            int[] firsts = new int[4], broken = new int[4];
            int levelEven = -1;
            for (int r = 0; r < 4; r++)
            {
                double roll = rolls[r];
                int damaged = 0, first = 0, other = 0, even = 0, parted = 0;
                for (ulong seed = 1; seed <= 40; seed++)
                {
                    LegScenarios.Outcome o = Run(Down(speed, seed, roll));
                    if (o.Damaged() > 0) damaged++;
                    first += o.Damaged(0, 2);
                    other += o.Damaged(2, 4);
                    for (int c = 0; c < 2; c++)
                        if ((o.Flags[c] & LegFlags.Broken) != 0) parted++;
                    // The even split: a quarter of the contacts' force along each leg, which buckles it past its load.
                    LegDamage d = Drawn(seed);
                    for (int c = 0; c < 4; c++)
                        if (o.EvenAxial > d.BucklingLoad) even++;
                }
                shares[r] = damaged / 40.0;
                firsts[r] = first;
                broken[r] = parted;
                TestContext.Out.WriteLine($"{roll}°: {shares[r]:P0} of seeds damaged; {first} of the 80 first-touching legs damaged, {parted} of them broken; "
                    + $"{other} of the 80 others damaged; the even split {even} legs");
                if (roll == 0)
                {
                    levelEven = even;
                    Assert.That(damaged, Is.EqualTo(0), "level, every leg intact");
                    continue;
                }
                Assert.That(even, Is.LessThanOrEqualTo(levelEven), $"{roll}°: the known-wrong even split damages no more legs rolled than level");
                Assert.That(shares[r], Is.GreaterThanOrEqualTo(shares[r - 1]), $"{roll}°: a share at least the last roll's");
                Assert.That(firsts[r] + broken[r], Is.GreaterThanOrEqualTo(firsts[r - 1] + broken[r - 1]), $"{roll}°: the first-touching legs' damage rises");
            }
            Assert.That(shares[1], Is.GreaterThan(shares[0]), "rolled 10° damages more than level");
        }

        // ---- On the soil (the physics integration 2, model 46) ----------------------------------------------------------

        [Test]
        public void OnTheSoilTheLegsGiveAndAreJudged()
        {
            // The floor's belt_bare as surfaces.json's soil (the contact golden's ground), the throttle cut, seeds 1–10. A normal
            // landing (level and rolled 2° at 0.5 m/s down) leaves every leg intact, its half-skids in the soil, the law judging
            // their load (a moment above 0) and the side give across the foot the tube's in series with the groove's anchor (a few
            // hundred N/m, not the anchor's 26 kN/m). Not parallel enough (rolled 30° at 1.1 m/s, the first skid's legs struts on
            // the soil) damages the first-touching legs as on the rigid floor; the known-wrong elastic legs keep none.
            SurfaceTable table = SoilScenarios.Table();
            foreach (double roll in new[] { 0.0, 2.0 })
            {
                double worst = 0, give = 0;
                for (ulong seed = 1; seed <= 10; seed++)
                {
                    LegScenarios.Touch t = Down(0.5, seed, roll);
                    t.Table = table;
                    LegScenarios.Outcome o = Run(t);
                    for (int c = 0; c < 4; c++) Assert.That(o.Flags[c], Is.EqualTo(LegFlags.None), $"rolled {roll}°, seed {seed}: {Describe(o)}");
                    int engaged = 0;
                    for (int c = 0; c < 4; c++)
                    {
                        if (o.Core.Contacts.SoilOf(c).Engaged) engaged++;
                        give = Math.Max(give, o.Core.Trace.LegSideGive[c]);
                    }
                    Assert.That(engaged, Is.EqualTo(4), $"rolled {roll}°, seed {seed}: every half-skid rests in the soil");
                    LegDamage d = Drawn(seed);
                    double peak = 0;
                    for (int c = 0; c < 4; c++)
                    {
                        peak = Math.Max(peak, o.PeakMoment[c]);
                        worst = Math.Max(worst, o.PeakMoment[c] / d.CrackMoment(c));
                    }
                    Assert.That(peak, Is.GreaterThan(0), $"rolled {roll}°, seed {seed}: the law judges the soil's load");
                }
                TestContext.Out.WriteLine($"on the soil, rolled {roll}° at 0.5 m/s: every leg intact on seeds 1–10, the clamp's moment at most {worst:P0} of "
                    + $"its leg's crack moment, the side give at rest at most {give:F0} N/m");
                Assert.That(give, Is.GreaterThan(0).And.LessThan(300), "the side give in series with the groove's anchor");
            }
            int first = 0, firstFloor = 0, elastic = 0;
            for (ulong seed = 1; seed <= 10; seed++)
            {
                LegScenarios.Touch t = Down(1.1, seed, 30);
                firstFloor += Run(t).Damaged(0, 2);
                t.Table = table;
                LegScenarios.Outcome o = Run(t);
                first += o.Damaged(0, 2);
                t.Elastic = true;
                elastic += Run(t).Damaged();
            }
            TestContext.Out.WriteLine($"rolled 30° at 1.1 m/s, seeds 1–10: {first} of the 20 first-touching legs damaged on the soil, {firstFloor} on the rigid "
                + $"floor; the elastic legs {elastic}");
            Assert.That(first, Is.GreaterThan(0), "not parallel enough damages the first-touching legs on the soil too");
            Assert.That(elastic, Is.EqualTo(0), "the known-wrong elastic legs keep none");
        }

        // ---- A hard strike breaks a leg ----------------------------------------------------------------------------------

        // The energy that parts a leg by a force across its foot (s = 0): the elastic work to the parting moment, F²/(2k_l), and
        // the plastic offset's δ_p from the edge's first yield to it, ∫ F dδ_p, by the law's own closed forms.
        static double PartingEnergy(LegDamage d, int leg, double kl)
        {
            LegDamageSpec s = d.Spec;
            double lever = d.Lever(leg), mc = d.YieldMoment(leg), f = s.ShapeFactor, kc = mc / (s.Modulus * s.SecondMoment);
            double top = d.PartingMoment(leg) / mc, scale = kc * lever * lever, energy = 0, last = 0;
            const int n = 4000;
            for (int i = 1; i <= n; i++)
            {
                double mm = 1 + (top - 1) * i / n, dp = LegDamage.OffsetRatio(mm, f) * scale;
                energy += (mm - (top - 1) / (2.0 * n)) * mc / lever * (dp - last);
                last = dp;
            }
            double force = top * mc / lever;
            return force * force / (2 * kl) + energy;
        }

        [Test]
        public void AHardStrikeBreaksALeg()
        {
            // The right rear foot meets a kerb's rigid steel edge sideways (the drone flying +x just over the floor): the leg
            // breaks at its clamp's edge, its weakest section (the edge factor's), and the event names the leg, the load and the
            // object hit. The speed: the parting energy over the drone's effective mass at the foot across it. The stub and the
            // parted piece as a loose body are 1.3's. The known-wrong: the elastic leg never breaks.
            MaterialRow[] m = Materials(out ulong h);
            MassProperties body = Spec.BuildMass(Spec.Nominal).Properties;
            ContactSpec contacts = Spec.BuildContacts(Spec.Nominal, m, h);
            const ulong seed = 7;
            LegDamage d = Drawn(seed);
            const int leg = 0; // rear right
            Double3 foot = d.Spec.Foot[leg], r = foot - body.CenterOfMass;
            double kl = contacts.LegSideStiffness * (contacts.FrictionStiffnessRatio * contacts.LegStiffness) / (contacts.LegSideStiffness + contacts.FrictionStiffnessRatio * contacts.LegStiffness);
            double effective = 1 / (1 / body.Mass + r.Z * r.Z / body.Inertia.YY + r.Y * r.Y / body.Inertia.ZZ);
            double energy = PartingEnergy(d, leg, kl), derived = Math.Sqrt(2 * energy / effective);
            TestContext.Out.WriteLine($"leg_rr: parts at {d.PartingMoment(leg):F2} N·m ({d.PartingMoment(leg) / d.Lever(leg):F1} N across the foot), "
                + $"{energy:F3} J; the drone's {effective:F3} kg across its foot: {derived:F3} m/s (derived)");
            FlightWorld world = FlightWorld.Floor();
            double speed = 2 * derived;
            var t = new LegScenarios.Touch
            {
                Velocity = new Double3(speed, 0, 0), Seed = seed, Seconds = 1,
                Start = new Double3(0, -foot.Y + 0.005 + 0.002, 0), // the skids 2 mm over the floor
            };
            // 20 mm tall: the skid and its supports meet it, the leg's tube (from 27 mm up) passes over.
            t.Objects = new[] { LegScenarios.Box(world, "kerb", new Double3(foot.X + 0.005 + 0.004 + 0.05, 0.01, foot.Z), new Double3(0.05, 0.01, 0.015)) };
            LegScenarios.Outcome o = Run(t);
            TestContext.Out.WriteLine($"into the kerb at {speed:F2} m/s: {Describe(o)}");
            foreach (var e in o.Events) TestContext.Out.WriteLine($"  step {e.Key}: {e.Value.Kind} ({(LegMode)e.Value.Index}) part {Spec.Parts[e.Value.Part].Name}, {e.Value.A:F3} past {e.Value.B:F3}, object {e.Value.Object}");
            Assert.That((o.Flags[leg] & LegFlags.Broken) != 0, "leg_rr breaks");
            KeyValuePair<long, FlightEvent> broke = o.Events.Find(e => e.Value.Kind == EventKind.LegBroken);
            Assert.That(broke.Value.Part, Is.EqualTo(d.Spec.Parts[leg]), "the event names the leg");
            Assert.That(broke.Value.A, Is.GreaterThanOrEqualTo(broke.Value.B), "its load passed its capacity");
            Assert.That(o.Core.World.Query.ObjectName(broke.Value.Object), Is.EqualTo("kerb"), "and the object hit");
            t.Elastic = true;
            LegScenarios.Outcome elastic = Run(t);
            Assert.That(elastic.Damaged(), Is.EqualTo(0), "the known-wrong elastic leg never breaks");
        }

        // ---- A leg comes off -------------------------------------------------------------------------------------------

        [Test]
        public void ALegComesOff()
        {
            // The right rear skid's overhang hooks under a rigid steel bar as the drone rises: the pull along the leg passes its
            // clamp's friction, 2μP with P = T/(K·d), the tube slides out past the grip's length, and the event names the leg and
            // the cause. The speed: the elastic energy to the slip and the slip's work over the grip, over the drone's effective
            // mass along the leg at the hook. Whether its skid hangs on the other leg or drops with it is 1.3's, with the T-joints'
            // capacities in place here. A twist alone on the jaws passes the bending first (μPD over the skid's lever needs more
            // across the end than the edge's first yield takes). The known-wrong: the elastic leg stays on.
            MaterialRow[] m = Materials(out ulong h);
            MassProperties body = Spec.BuildMass(Spec.Nominal).Properties;
            const ulong seed = 11;
            LegDamage d = Drawn(seed);
            const int leg = 0;
            Double3 foot = d.Spec.Foot[leg];
            var hook = new Double3(foot.X, foot.Y + 0.01, foot.Z - 0.06); // on the overhang, between the joint and the end
            Double3 r = hook - body.CenterOfMass;
            double effective = 1 / (1 / body.Mass + r.Z * r.Z / body.Inertia.XX + r.X * r.X / body.Inertia.ZZ);
            double k = Spec.Legs.Stiffness, slip = d.ClampSlip(leg), energy = slip * slip / (2 * k) + slip * d.Spec.GripLength;
            double derived = Math.Sqrt(2 * energy / effective);
            TestContext.Out.WriteLine($"leg_rr: its clamp holds {slip:F0} N of pull (2μP) and {d.ClampTwist(leg):F2} N·m of twist (μPD, {d.ClampTwist(leg) / 0.1175:F1} N "
                + $"across the skid's end, where the edge's first yield takes {d.CrackMoment(leg) / d.Lever(leg):F1} N); off after {energy:F2} J: {derived:F2} m/s up at "
                + $"{effective:F2} kg (derived)");
            FlightWorld world = FlightWorld.Floor();
            double speed = 1.5 * derived;
            var t = new LegScenarios.Touch { Velocity = new Double3(0, speed, 0), Seed = seed, Seconds = 0.5, Start = new Double3(0, 1, 0) };
            // The bar's underside 2 mm over the skid's top at the hook, across the right skid only.
            double skidTop = 1 + foot.Y + 0.01 + 0.005;
            t.Objects = new[] { LegScenarios.Box(world, "bar", new Double3(foot.X, skidTop + 0.002 + 0.01, hook.Z), new Double3(0.03, 0.01, 0.01)) };
            LegScenarios.Outcome o = Run(t);
            TestContext.Out.WriteLine($"up into the bar at {speed:F2} m/s: {Describe(o)}");
            foreach (var e in o.Events) TestContext.Out.WriteLine($"  step {e.Key}: {e.Value.Kind} ({(LegMode)e.Value.Index}) part {Spec.Parts[e.Value.Part].Name}, {e.Value.A:F1} past {e.Value.B:F1}");
            Assert.That((o.Flags[leg] & LegFlags.Detached) != 0, "leg_rr comes off");
            KeyValuePair<long, FlightEvent> off = o.Events.Find(e => e.Value.Kind == EventKind.LegDetached);
            Assert.That(off.Value.Part, Is.EqualTo(d.Spec.Parts[leg]), "the event names the leg");
            Assert.That((LegMode)off.Value.Index, Is.EqualTo(LegMode.ClampSlip), "and the cause");
            Assert.That(off.Value.A, Is.GreaterThan(off.Value.B), "its pull passed the jaws");
            t.Elastic = true;
            Assert.That(Run(t).Damaged(), Is.EqualTo(0), "the known-wrong elastic leg stays on");
            Assert.That(d.ClampTwist(leg) / 0.1175, Is.GreaterThan(d.CrackMoment(leg) / d.Lever(leg)), "a twist alone bends the leg first");
        }

        // ---- The strength draws cover their bounds -------------------------------------------------------------------------

        [Test]
        public void TheStrengthDrawsCoverTheirBounds()
        {
            // 80 000 flights' draws: each of the 8 strengths of each leg reaches within 0.5 % of its span of both its bounds, and
            // stays inside them; each flight's header lists its 32 draws with their bounds. The known-wrong: a draw over the
            // bounds' middle half misses both by 25 % of the span.
            MaterialRow[] m = Materials(out ulong h);
            LegDamageSpec spec = Spec.BuildContacts(Spec.Nominal, m, h).Legs;
            var lo = new Dictionary<string, double>();
            var hi = new Dictionary<string, double>();
            var bounds = new Dictionary<string, (double, double)>();
            for (ulong seed = 1; seed <= 80000; seed++)
            {
                var random = new FlightRandom(seed);
                new LegDamage(spec, random);
                foreach (ParameterDraw draw in random.Draws)
                {
                    string key = draw.Stream + "/" + draw.Parameter;
                    bounds[key] = (draw.Lo, draw.Hi);
                    lo[key] = lo.TryGetValue(key, out double a) ? Math.Min(a, draw.Value) : draw.Value;
                    hi[key] = hi.TryGetValue(key, out double b) ? Math.Max(b, draw.Value) : draw.Value;
                    Assert.That(draw.Value, Is.InRange(draw.Lo, draw.Hi), key);
                }
            }
            Assert.That(bounds.Count, Is.EqualTo(32), "8 strengths of 4 legs");
            foreach (KeyValuePair<string, (double Lo, double Hi)> b in bounds)
            {
                double span = b.Value.Hi - b.Value.Lo;
                Assert.That(span, Is.GreaterThan(0), b.Key);
                Assert.That((lo[b.Key] - b.Value.Lo) / span, Is.LessThan(0.005), b.Key + " reaches its low bound");
                Assert.That((b.Value.Hi - hi[b.Key]) / span, Is.LessThan(0.005), b.Key + " reaches its high bound");
                double narrowLo = b.Value.Lo + span / 4, narrowHi = b.Value.Hi - span / 4;
                Assert.That((narrowLo - b.Value.Lo) / span, Is.Not.LessThan(0.005), "the middle half misses the low bound");
                Assert.That((b.Value.Hi - narrowHi) / span, Is.Not.LessThan(0.005), "and the high");
            }
            // Each bound is the file's published or assumed one.
            Assert.That(bounds["leg.strength.rr/tube.yield_stress_pa"], Is.EqualTo((spec.YieldStress.Min, spec.YieldStress.Max)));
            Assert.That(bounds["leg.strength.fl/clamp.edge_stress_factor"], Is.EqualTo((spec.EdgeFactor.Min, spec.EdgeFactor.Max)));

            // A flight's header lists them, and they survive the log.
            FlightSetup setup = LegScenarios.Setup(Spec, m, h, Down(0.5, 0x450F));
            var core = new FlightCore(setup);
            LogHeader header = LogHeader.For(setup, core);
            LogHeader read = LogHeader.Read(new System.IO.MemoryStream(header.Encode()));
            int legs = 0;
            foreach (ParameterDraw draw in read.Draws)
            {
                if (!draw.Stream.StartsWith("leg.strength.", StringComparison.Ordinal)) continue;
                legs++;
                Assert.That(bounds[draw.Stream + "/" + draw.Parameter], Is.EqualTo((draw.Lo, draw.Hi)), "logged with its bounds");
            }
            Assert.That(legs, Is.EqualTo(32), "the header lists each flight's 32 leg draws");
            Assert.That(read.Contacts.Legs, Is.Not.Null, "and the law's data");
            Assert.That(read.Contacts.LegSideStiffness, Is.EqualTo(setup.Contacts.LegSideStiffness));
        }

        // The goldens' audit against model 37 (an explicit printer for the pins' notes): each flown on drone.json and on model
        // 37's leg law, compared record by record over model 37's 1904 bytes.
        [Test, Explicit]
        public void AuditTheGoldens()
        {
            foreach (string which in new[] { "powered", "rain", "contact", "range", "tumble" })
            {
                var now = new List<byte[]>();
                var was = new List<byte[]>();
                FlightCore a = null, b = null;
                ulong ha = 0, hb = 0;
                for (int pass = 0; pass < 2; pass++)
                {
                    DroneSpec spec = pass == 0 ? DroneSpec.Parse(SkidsDrone.Text()) : GoldenFlights.WithModel37Legs(DroneSpec.Parse(SkidsDrone.Text()));
                    List<byte[]> into = pass == 0 ? now : was;
                    Action<byte[]> keep = r => into.Add((byte[])r.Clone());
                    FlightCore core;
                    ulong hash = which == "powered" ? GoldenFlights.FlyPowered(spec, out core, onRecord: keep)
                        : which == "rain" ? GoldenFlights.FlyPowered(spec, out core, wind: Fpv450.Sim.Wind.WindSetup.Of(Fpv450.Sim.Wind.WindLevel.Calm), rain: Fpv450.Sim.Wind.RainLevel.SevereThunderstorm, onRecord: keep)
                        : which == "contact" ? GoldenFlights.FlyContact(spec, out core, onRecord: keep)
                        : which == "range" ? GoldenFlights.FlyRange(spec, out core, onRecord: keep)
                        : GoldenFlights.FlyTumble(spec, out core, out _);
                    if (which == "tumble")
                    {
                        // FlyTumble has no onRecord: hash over 1904 bytes only.
                        hash = GoldenFlights.FlyTumble(spec, out core, out _, layout: GoldenFlights.Model37Layout);
                    }
                    if (pass == 0) { a = core; ha = hash; } else { b = core; hb = hash; }
                }
                long first = -1;
                double far = 0, turn = 0;
                for (int k = 0; k < now.Count && k < was.Count; k++)
                {
                    bool same = true;
                    for (int i = 0; i < GoldenFlights.Model37Layout; i++) if (now[k][i] != was[k][i]) { same = false; break; }
                    if (!same && first < 0) first = k + 1;
                    LogFormat.DecodeStep(now[k], out FlightState sa, out _, out _);
                    LogFormat.DecodeStep(was[k], out FlightState sb, out _, out _);
                    far = Math.Max(far, (sa.Position - sb.Position).Length());
                    double dot = Math.Abs(sa.Attitude.X * sb.Attitude.X + sa.Attitude.Y * sb.Attitude.Y + sa.Attitude.Z * sb.Attitude.Z + sa.Attitude.W * sb.Attitude.W);
                    turn = Math.Max(turn, 2 * Math.Acos(Math.Min(1, dot)) * 180 / Math.PI);
                }
                string legs = "";
                for (int c = 0; c < 4; c++) legs += " " + (LegFlags)(byte)(a.Trace.LegState >> (8 * c));
                TestContext.Out.WriteLine($"{which}: model 39 0x{ha:X16}; on model 37's legs 0x{hb:X16}; first differing step {first}; at most {far * 1e3:F1} mm and {turn:F2}° apart; "
                    + $"ends {(a.State.Position - b.State.Position).Length() * 1e3:F1} mm apart, at {a.State.Position.Y:F4} m against {b.State.Position.Y:F4}; "
                    + $"impacts {a.Contacts?.ImpactCount} against {b.Contacts?.ImpactCount}, crashed {a.State.Crashed}; legs{legs}; touching {a.Trace.ContactsTouching} against {b.Trace.ContactsTouching}");
            }
        }

        [Test]
        public void TheLawAllocatesNothingInAStep()
        {
            // Through a level landing at 2.2 m/s that bows, cracks, sets and breaks legs (seed 1), each step allocates 0 B.
            MaterialRow[] m = Materials(out ulong h);
            var core = new FlightCore(LegScenarios.Setup(Spec, m, h, Down(2.2, 1)));
            core.Advance(StickSample.Neutral);
            long before = AllocProbe.Before();
            for (int k = 0; k < 2000; k++) core.Advance(StickSample.Neutral);
            long allocated = AllocProbe.After(before);
            int broken = 0;
            for (int c = 0; c < 4; c++)
                if ((core.Contacts.Legs.Flags(c) & LegFlags.Broken) != 0) broken++;
            Assert.That(broken, Is.GreaterThan(0), "the landing breaks a leg");
            Assert.That(core.Loose.Count, Is.GreaterThan(0), "and its pieces fly loose (p7g-legs 1.3: the structure's change, the pieces' steps)");
            Assert.That(allocated, Is.Zero, "2000 steps through the law's every branch" + AllocProbe.Report());
        }

        // ---- The law's closed forms ------------------------------------------------------------------------------------------

        [Test]
        public void TheBowsConstantsAreTheFixedPinnedModes()
        {
            // β the root of tan β = β; the mode w = C[sin kx − β cos kx − kx + β]: its peak, the clamp's moment over P·w_max, and
            // its shortening over w_max²/L, by quadrature (System.Math, a test's).
            double beta = 4.493409457909064;
            Assert.That(Math.Tan(beta) - beta, Is.EqualTo(0).Within(1e-9));
            Assert.That(beta * beta, Is.EqualTo(LegDamageSpec.FixedPinned).Within(1e-12));
            double peak = 0, sum = 0;
            const int n = 200000;
            for (int i = 0; i <= n; i++)
            {
                double th = beta * i / n;
                peak = Math.Max(peak, Math.Sin(th) - beta * Math.Cos(th) - th + beta);
                if (i == n) break;
                double mid = beta * (i + 0.5) / n, slope = Math.Cos(mid) + beta * Math.Sin(mid) - 1;
                sum += slope * slope * beta / n;
            }
            Assert.That(beta / peak, Is.EqualTo(LegDamage.BowMoment).Within(1e-9), "the clamp's moment over P·w_max");
            Assert.That(beta * sum / 2 / (peak * peak), Is.EqualTo(LegDamage.BowShortening).Within(1e-6), "the shortening over w²/L");
        }

        [Test]
        public void TheSetsClosedFormsIntegrateTheSpreadZone()
        {
            // θ_p and δ_p against the plastic curvature κ_p = κ_c·(g(m) − m) summed along the cantilever whose moment falls from m
            // at the clamp to 0 at the foot (System.Math's quadrature), at the tube's shape factor.
            double f = new LegDamageSpec { OuterDiameter = 0.01, InnerDiameter = 0.008 }.ShapeFactor;
            Assert.That(f, Is.EqualTo(1.403).Within(0.001), "the 10/8 mm tube's shape factor");
            foreach (double m in new[] { 1.05, 1.2, 1.35, 1.4 })
            {
                double theta = 0, delta = 0;
                const int n = 200000;
                double reach = 1 - 1 / m; // the zone's length over L
                for (int i = 0; i < n; i++)
                {
                    double x = reach * (i + 0.5) / n, local = m * (1 - x), kp = Math.Sqrt((f - 1) / (f - local)) - local;
                    theta += kp * reach / n;
                    delta += kp * (1 - x) * reach / n;
                }
                Assert.That(LegDamage.RotationRatio(m, f), Is.EqualTo(theta).Within(1e-4 * theta + 1e-9), $"θ_p at m {m}");
                Assert.That(LegDamage.OffsetRatio(m, f), Is.EqualTo(delta).Within(1e-4 * delta + 1e-9), $"δ_p at m {m}");
            }
            Assert.That(LegDamage.RotationRatio(1, f), Is.EqualTo(0), "none at the edge's first yield");
            // w26-contact-step 1.16: past the rectangle's own shape factor 1.5 (an axial load's f(1 + s)) the law is the power
            // κ/κ_c = ((f − 1)/(f − m))^(f − 1); its forms against the same quadrature, through f = 2 (where the power's integral is a
            // logarithm) and past it, and at 1.5 the two laws are one.
            foreach (double fp in new[] { 1.6, 1.8, 2.0, 2.0000001, 2.4 })
                foreach (double m in new[] { 1.05, 1.2, 1.35, 1.5 })
                {
                    double theta = 0, delta = 0;
                    const int n = 200000;
                    double reach = 1 - 1 / m;
                    for (int i = 0; i < n; i++)
                    {
                        double x = reach * (i + 0.5) / n, local = m * (1 - x), kp = Math.Pow((fp - 1) / (fp - local), fp - 1) - local;
                        theta += kp * reach / n;
                        delta += kp * (1 - x) * reach / n;
                    }
                    Assert.That(theta, Is.GreaterThan(0), $"the power's set is the push's way, f {fp}, m {m}");
                    Assert.That(LegDamage.RotationRatio(m, fp), Is.EqualTo(theta).Within(1e-4 * theta + 1e-9), $"θ_p at f {fp}, m {m}");
                    Assert.That(LegDamage.OffsetRatio(m, fp), Is.EqualTo(delta).Within(1e-4 * delta + 1e-9), $"δ_p at f {fp}, m {m}");
                }
            Assert.That(LegDamage.RotationRatio(1.3, 1.5), Is.EqualTo(LegDamage.RotationRatio(1.3, 1.5 + 1e-12)).Within(1e-9), "one law at 1.5");
        }

        [Test]
        public void UnderAnAxialLoadASetLegBendsTheWayItIsPushed()
        {
            // The four legs' 6/4 mm tube (drone.json) under 1000 N along it, pushed across along +x at its foot, the moment raised
            // 1 mN·m a step to 1.2 times its yield under that load (short of its parting), its socket held so the tube's law alone
            // judges it. A plastic curvature is never below the elastic one: the set turns the foot the way the load pushes it.
            // The set's closed forms take the shape factor f·(1 + s) under the axial share s; the
            // rectangle's κ/κ_c = √((f − 1)/(f − m)) meets the elastic branch with slope 2(f − 1), above 1 past f = 1.5 (33 N
            // along this tube), where RotationRatio goes negative (−0.005 at m 1.2 under 1000 N).
            MaterialRow[] materials = Materials(out ulong h);
            DroneSpec four = RepositoryDrone.Spec();
            ContactSpec contacts = four.BuildContacts(four.Nominal, materials, h);
            LegDamageSpec legs = contacts.Legs;
            legs.Interlayer = default;
            var d = new LegDamage(legs, new FlightRandom(1));
            const int leg = 0;
            const double axial = 1000;
            double lever = d.Lever(leg), to = 1.2 * d.YieldMoment(leg, axial);
            var events = new StepEvents();
            FlightEvent cause = FlightEvent.Of(EventKind.None);
            for (int i = 1; i * 0.001 <= to; i++)
            {
                events.Clear();
                var loads = new LegLoads { LawAxial = axial, LawLateral = new Double3(i * 0.001 / lever, 0, 0), AxialStiffness = contacts.LegStiffness };
                d.Step(leg, loads, out LegRelief _, events, cause, 0);
            }
            TestContext.Out.WriteLine($"to {to:F3} N·m under {axial} N: {d.Flags(leg)}, set {d.Set(leg).X * 180 / Math.PI:F4}° along +x");
            Assert.That(d.Flags(leg) & (LegFlags.Set | LegFlags.Broken | LegFlags.Detached), Is.EqualTo(LegFlags.Set), "the tube yielded and is on");
            Assert.That(d.Set(leg).X, Is.GreaterThan(0), "its set turns the foot along +x, the way the load pushes it");
        }

        // ---- w26-contact-step 1.16 (D-164): the legs bend, break or come off by the drawn parts' own sections ----------------

        // drone.json's four legs' law, every strength at its file value (the bounds pinned there), on a seed.
        static LegDamage Nominal(Func<LegDamageSpec, LegDamageSpec> edit = null)
        {
            MaterialRow[] materials = Materials(out ulong h);
            DroneSpec four = RepositoryDrone.Spec();
            LegDamageSpec l = four.BuildContacts(four.Nominal, materials, h).Legs.Clone();
            LegBound Pin(LegBound b) => new LegBound { Value = b.Value, Min = b.Value, Max = b.Value };
            l.YieldStress = Pin(l.YieldStress);
            l.Elongation = Pin(l.Elongation);
            l.EdgeFactor = Pin(l.EdgeFactor);
            l.ClampTorque = Pin(l.ClampTorque);
            l.NutFactor = Pin(l.NutFactor);
            l.Friction = Pin(l.Friction);
            l.Interlayer = Pin(l.Interlayer);
            l.Play = Pin(l.Play);
            return new LegDamage(edit != null ? edit(l) : l, new FlightRandom(1));
        }

        [Test]
        public void TheSocketHoldsByItsDrawnBoxInTheMomentsWay()
        {
            // The hand calculation (D-164): the drawn socket clamp_<c>, a 14 × 16.5 × 14 mm PETG box turned along its arm as drone.py
            // draws it, less the tube's 6 mm bore, cracks across its layers at 18 MPa [14, 22] (published) at its root: 8.07 N·m
            // [6.28, 9.86] loaded face-on, 5.71 [4.44, 6.97] on its diagonal; the root, the box's top, is (L + h)/L = 1.077 of the
            // clamp's edge's lever. The legs stand on the diagonal arms, so body x and z are the box's diagonals. The known-wrong,
            // model 114's 14 mm ring, held 4.685 every way.
            MaterialRow[] materials = Materials(out ulong h);
            DroneSpec four = RepositoryDrone.Spec();
            LegDamageSpec spec = four.BuildContacts(four.Nominal, materials, h).Legs;
            for (int c = 0; c < 4; c++)
            {
                DronePart clamp = four.Parts[four.PartIndex("clamp_" + LegDamage.Names[c])], arm = four.Parts[four.PartIndex("arm_" + LegDamage.Names[c])];
                Assert.That(spec.SocketSize[c], Is.EqualTo(clamp.Size), "the law reads the drawn part's box");
                double plan = Math.Sqrt(arm.Axis.X * arm.Axis.X + arm.Axis.Z * arm.Axis.Z);
                Assert.That(spec.SocketAxis[c].X, Is.EqualTo(arm.Axis.X / plan).Within(1e-15), "turned along its arm");
                Assert.That(spec.SocketAxis[c].Z, Is.EqualTo(arm.Axis.Z / plan).Within(1e-15), "turned along its arm");
            }
            double ring = spec.Interlayer.Value * Math.PI * (Math.Pow(0.014, 4) - Math.Pow(spec.OuterDiameter, 4)) / (32 * 0.014);
            foreach ((double at, double face, double diagonal) in new[] { (spec.Interlayer.Value, 8.07, 5.71), (spec.Interlayer.Min, 6.28, 4.44), (spec.Interlayer.Max, 9.86, 6.97) })
            {
                LegDamage d = Nominal(l =>
                {
                    l.Interlayer = new LegBound { Value = at, Min = at, Max = at };
                    return l;
                });
                for (int c = 0; c < 4; c++)
                {
                    Double3 along = spec.SocketAxis[c], across = new Double3(-along.Z, 0, along.X);
                    TestContext.Out.WriteLine($"{LegDamage.Names[c]} at {at / 1e6:F0} MPa: face-on {d.SocketMoment(c, along):F3} (across {d.SocketMoment(c, across):F3}), "
                        + $"on the diagonal {d.SocketMoment(c, new Double3(1, 0, 0)):F3} (body z {d.SocketMoment(c, new Double3(0, 0, -1)):F3}) N·m; root {d.RootFactor(c):F4}");
                    Assert.That(d.SocketMoment(c, along), Is.EqualTo(face).Within(0.01 * face), "face-on, along its arm");
                    Assert.That(d.SocketMoment(c, across * 3), Is.EqualTo(face).Within(0.01 * face), "face-on, across its arm (any length)");
                    Assert.That(d.SocketMoment(c, new Double3(1, 0, 0)), Is.EqualTo(diagonal).Within(0.01 * diagonal), "on its diagonal: body x");
                    Assert.That(d.SocketMoment(c, new Double3(0, 0, -1)), Is.EqualTo(diagonal).Within(0.01 * diagonal), "on its diagonal: body z");
                    Assert.That(d.RootFactor(c), Is.EqualTo((d.Lever(c) + 0.0165) / d.Lever(c)).Within(1e-12), "the root's lever");
                    Assert.That(d.RootFactor(c), Is.EqualTo(1.077).Within(0.001));
                }
                Assert.That(Math.Abs(ring / spec.Interlayer.Value * at - diagonal), Is.GreaterThan(0.01 * diagonal), "the known-wrong ring misses the diagonal");
            }
        }

        // The 6 × 1 mm tube's own moment at curvature κ under an axial load n (compression +), elastic–perfectly plastic fibres
        // integrated across its height by the annulus's chord width, the axial strain found by bisection (a test's quadrature).
        static double TubeMoment(double outer, double inner, double e, double sy, double n, double kappa)
        {
            const int strips = 2000;
            double r = outer / 2, ri = inner / 2, lo = -0.03, hi = 0.03, moment = 0;
            for (int it = 0; it <= 50; it++)
            {
                double e0 = lo + (hi - lo) / 2, force = 0;
                moment = 0;
                for (int i = 0; i < strips; i++)
                {
                    double y = -r + 2 * r * (i + 0.5) / strips;
                    double w = 2 * Math.Sqrt(r * r - y * y) - (Math.Abs(y) < ri ? 2 * Math.Sqrt(ri * ri - y * y) : 0);
                    double s = Math.Max(-sy, Math.Min(sy, e * (e0 + kappa * y))), da = w * 2 * r / strips;
                    force += s * da;
                    moment += s * da * y;
                }
                if (it == 50) break;
                if (force < n) lo = e0;
                else hi = e0;
            }
            return moment;
        }

        // The tube's own curve under n from its first yield, (μ, φ) = (M/M_c(n), κ/κ_c(n)) nodes until μ passes to.
        static List<(double Mu, double Phi)> TubeCurve(double outer, double inner, double e, double sy, double n, double to)
        {
            double i = Math.PI * (Math.Pow(outer, 4) - Math.Pow(inner, 4)) / 64, area = Math.PI * (outer * outer - inner * inner) / 4;
            double mc = (sy - n / area) * i / (outer / 2), kc = mc / (e * i);
            var nodes = new List<(double, double)> { (1, 1) };
            for (double phi = 1.005; nodes[nodes.Count - 1].Item1 < to; phi *= 1.005)
                nodes.Add((TubeMoment(outer, inner, e, sy, n, phi * kc) / mc, phi));
            return nodes;
        }

        // The set per κ_c·L of the cantilever whose clamp carries m·M_c(n), by the tube's own curve: (1/m)·∫₁^m (φ(μ) − μ) dμ.
        static double TubeRotation(List<(double Mu, double Phi)> curve, double m)
        {
            double sum = 0;
            for (int j = 0; j + 1 < curve.Count; j++)
            {
                (double mu, double phi) = curve[j];
                (double muNext, double phiNext) = curve[j + 1];
                if (muNext >= m)
                {
                    double phiAt = phi + (m - mu) / (muNext - mu) * (phiNext - phi);
                    return (sum + 0.5 * ((phi - mu) + (phiAt - m)) * (m - mu)) / m;
                }
                sum += 0.5 * ((phi - mu) + (phiNext - muNext)) * (muNext - mu);
            }
            throw new ArgumentOutOfRangeException(nameof(m));
        }

        [Test]
        public void UnderALoadAlongTheLegTheSetFollowsTheTubesOwnCurve()
        {
            // The set's sign and size under 0, 500 and 1500 N along the 6 × 1 mm tube (the buckling load 1543 N): the law (the rectangle
            // up to its shape factor 1.5, past it the power ((f − 1)/(f − m))^(f − 1) at f(1 + s)) against the tube's own integrated
            // moment–curvature, the cantilever's set per κ_c·L at m·M_c(P) for m 1.3–1.48. Measured by the hand calculation: the law
            // sets 1.4–2.1 times the tube's own unloaded, 2.8–3.4 at 500 N, 2.0–2.4 at 1500 N, never less. Through the step, a push
            // to 1.4·M_c(P) sets the foot the way it is pushed by RotationRatio·κ_c·L. The known-wrong, model 114's rectangle at
            // f(1 + s), sets against the push at 500 and 1500 N; and the other remedy, the unloaded f with the load in M_c alone,
            // sets 7–9 times the tube's own at 1.48 under load and parts the tube at 1.4887·M_c(P), where the tube holds 1.68 (500 N)
            // and 2.27 (1500 N).
            LegDamage d = Nominal(l =>
            {
                l.Interlayer = default;
                return l;
            });
            LegDamageSpec spec = d.Spec;
            const int leg = 0;
            double sy = d.YieldMoment(leg) * (spec.OuterDiameter / 2) / spec.SecondMoment, f0 = spec.ShapeFactor;
            foreach (double axial in new[] { 0.0, 500, 1500 })
            {
                double s = 1 - d.YieldMoment(leg, axial) / d.YieldMoment(leg), f = f0 * (1 + s);
                List<(double, double)> curve = TubeCurve(spec.OuterDiameter, spec.InnerDiameter, spec.Modulus, sy, axial, 1.48);
                foreach (double m in new[] { 1.3, 1.4, 1.45, 1.48 })
                {
                    double law = LegDamage.RotationRatio(m, f), own = TubeRotation(curve, m);
                    double rectangle = (2 * (f - 1) - 2 * Math.Sqrt((f - 1) * (f - m)) - (m * m - 1) / 2) / m;
                    TestContext.Out.WriteLine($"P {axial,4:F0} N (f {f:F4}), m {m:F2}: the law {law:F5}, the tube's own {own:F5} ({law / own:F2}x); model 114's {rectangle:+0.00000;-0.00000}");
                    Assert.That(law, Is.GreaterThan(0), $"P {axial}, m {m}: the set is the push's way");
                    Assert.That(law, Is.InRange(own, 3.5 * own), $"P {axial}, m {m}: within the hand calculation's band of the tube's own");
                    if (axial > 1000) Assert.That(rectangle, Is.LessThan(0), "the known-wrong sets against the push");
                    if (axial > 0 && m == 1.48) Assert.That(LegDamage.RotationRatio(m, f0), Is.GreaterThan(5 * own), "the other remedy overstates it");
                }
                if (axial > 0)
                    Assert.That((2 * (f - 1) - 2 * Math.Sqrt((f - 1) * (f - 1.2)) - (1.2 * 1.2 - 1) / 2) / 1.2, Is.LessThan(0), "the known-wrong sets against the push at m 1.2");
                // Through the step: the moment raised 1 mN·m a step to 1.4·M_c(P), nothing relieved, the socket held.
                LegDamage step = Nominal(l =>
                {
                    l.Interlayer = default;
                    return l;
                });
                double lever = step.Lever(leg), to = 1.4 * step.YieldMoment(leg, axial), last = 0;
                var events = new StepEvents();
                FlightEvent cause = FlightEvent.Of(EventKind.None);
                for (int i = 1; i * 0.001 <= to; i++)
                {
                    events.Clear();
                    last = i * 0.001;
                    var loads = new LegLoads { LawAxial = axial, LawLateral = new Double3(last / lever, 0, 0), AxialStiffness = 17600 };
                    step.Step(leg, loads, out LegRelief _, events, cause, 0);
                }
                double mc = step.YieldMoment(leg, axial), expected = LegDamage.RotationRatio(last / mc, f) * mc / (spec.Modulus * spec.SecondMoment) * lever;
                TestContext.Out.WriteLine($"  pushed to {last:F3} N·m under {axial} N: {step.Flags(leg)}, set {step.Set(leg).X * 180 / Math.PI:F4}° along +x (the closed form's {expected * 180 / Math.PI:F4}°)");
                Assert.That(step.Flags(leg) & (LegFlags.Set | LegFlags.Broken | LegFlags.Detached), Is.EqualTo(LegFlags.Set), "set and on");
                Assert.That(step.Set(leg).X, Is.GreaterThan(0), "the way it is pushed");
                Assert.That(step.Set(leg).Z, Is.EqualTo(0));
                Assert.That(step.Set(leg).X, Is.EqualTo(expected).Within(1e-6 * expected), "by the closed form");
            }
        }

        // Pushes one leg's foot across by a spring of stiffness k along way, its rest moved a little each step so the force grows
        // by about 1 mN·m of moment at the clamp a step, and the law's relief taken back off it, until stop says or 400 000 steps.
        static void Push(LegDamage d, int leg, Double3 way, double k, double axial, StepEvents events, Func<LegDamage, bool> stop)
        {
            double lever = d.Lever(leg), du = 0.001 / (lever * k), u = 0;
            Double3 relieved = default;
            FlightEvent cause = FlightEvent.Of(EventKind.None);
            for (int i = 0; i < 400000 && !stop(d); i++)
            {
                u += du;
                var loads = new LegLoads
                {
                    LawAxial = axial, LawLateral = way * (k * u) - relieved, LawTouching = true, LateralStiffness = k, AxialStiffness = 17600,
                };
                d.Step(leg, loads, out LegRelief relief, events, cause, 0);
                relieved = relieved + relief.Lateral;
                if ((d.Flags(leg) & (LegFlags.Broken | LegFlags.Detached)) != 0) break;
            }
        }

        [Test]
        public void ATubeBentPast35DegreesStaysOnWhileItsSocketHolds()
        {
            // Pushed face-on (along its arm), where the drawn socket holds 7.49 N·m at the clamp's edge against the tube's parting
            // 6.99, the 6 × 1 mm 6061 tube yields, sets past the spread zone's 3.55° (where model 114 parted it: its tear granted no
            // hinge) and stays on, bent: its hinge folds to TearRotation, 0.16 rad, and only then it parts, at about 3.55° + 9.2°
            // ("stays bent; it does not crack", drone.json). Pushed on its diagonal (body x), where the socket holds 5.30, the tube
            // yields first (4.70) and the socket cracks with the leg set: the leg comes off. Every strength at its file value.
            const int leg = 0;
            const double k = 1069; // the tube's 3EI/L³ at its foot (N/m, derived)
            LegDamage face = Nominal();
            double partAt = LegDamage.RotationRatio(face.PartingMoment(leg) / face.YieldMoment(leg), face.Spec.ShapeFactor)
                * face.YieldMoment(leg) / (face.Spec.Modulus * face.Spec.SecondMoment) * face.Lever(leg);
            var events = new StepEvents(256);
            Push(face, leg, face.Spec.SocketAxis[leg], k, 0, events, d => LegScenarios.SetDegrees(d.Set(leg)) > 5);
            double bent = LegScenarios.SetDegrees(face.Set(leg));
            TestContext.Out.WriteLine($"face-on: {face.Flags(leg)}, set {bent:F2}° (the spread zone's at the parting {partAt * 180 / Math.PI:F2}°); the socket holds "
                + $"{face.SocketMoment(leg, face.Spec.SocketAxis[leg]) / face.RootFactor(leg):F3} N·m at the edge, the tube parts at {face.PartingMoment(leg):F3}");
            Assert.That(partAt * 180 / Math.PI, Is.EqualTo(3.55).Within(0.01), "premise: model 114 parted it at 3.55°");
            Assert.That(face.Flags(leg) & (LegFlags.Set | LegFlags.Broken | LegFlags.Detached), Is.EqualTo(LegFlags.Set), "bent past 3.5° and on");
            Assert.That(bent, Is.GreaterThan(5));
            Push(face, leg, face.Spec.SocketAxis[leg], k, 0, events, d => false);
            double parted = LegScenarios.SetDegrees(face.Set(leg));
            TestContext.Out.WriteLine($"  pushed on: {face.Flags(leg)} at {parted:F2}° (3.55° + TearRotation {face.TearRotation(leg) * 180 / Math.PI:F2}°)");
            Assert.That(face.Flags(leg) & (LegFlags.Broken | LegFlags.Detached), Is.EqualTo(LegFlags.Broken), "it parts, the socket on");
            Assert.That(parted, Is.EqualTo((partAt + face.TearRotation(leg)) * 180 / Math.PI).Within(0.1), "at its hinge's tear");

            LegDamage diagonal = Nominal();
            events.Clear();
            Push(diagonal, leg, new Double3(1, 0, 0), k, 0, events, d => false);
            FlightEvent off = default;
            for (int i = 0; i < events.Count; i++)
                if (events[i].Kind == EventKind.LegDetached) off = events[i];
            TestContext.Out.WriteLine($"on the diagonal: {diagonal.Flags(leg)}, set {LegScenarios.SetDegrees(diagonal.Set(leg)):F3}°; {(LegMode)off.Index} at {off.A:F3} past {off.B:F3} N·m at its root");
            Assert.That(diagonal.Flags(leg) & (LegFlags.Set | LegFlags.Broken | LegFlags.Detached), Is.EqualTo(LegFlags.Set | LegFlags.Detached), "set, then off");
            Assert.That((LegMode)off.Index, Is.EqualTo(LegMode.SocketFracture), "its socket cracked");
            Assert.That(off.B, Is.EqualTo(5.705).Within(0.01), "at its diagonal's strength");
            Assert.That(off.A, Is.GreaterThanOrEqualTo(off.B), "the root's moment passed it");
            Assert.That(diagonal.Set(leg).X, Is.GreaterThan(0), "the leg left set the way it was pushed");
        }

        [Test]
        public void TheFourLegsLawAllocatesNothingInAStep()
        {
            // Through the four legs' new branches, each step 0 B: a set under 500 N along the leg (the power's closed forms), the
            // hinge's fold to its tear, and the socket's crack on the diagonal.
            const double k = 1069;
            LegDamage face = Nominal(), diagonal = Nominal();
            var events = new StepEvents(256);
            Func<LegDamage, bool> never = d => false;
            Push(face, 1, face.Spec.SocketAxis[1], k, 500, events, d => d.Moment(1) > 0.5); // warm: every call site once
            events.Clear();
            long before = AllocProbe.Before();
            Push(face, 1, face.Spec.SocketAxis[1], k, 500, events, never);
            Push(diagonal, 2, new Double3(1, 0, 0), k, 0, events, never);
            long allocated = AllocProbe.After(before);
            Assert.That(face.Flags(1) & LegFlags.Broken, Is.EqualTo(LegFlags.Broken), "the face-on leg set, folded and parted");
            Assert.That(diagonal.Flags(2) & LegFlags.Detached, Is.EqualTo(LegFlags.Detached), "the diagonal one's socket cracked");
            Assert.That(allocated, Is.Zero, "every step of both" + AllocProbe.Report());
        }
    }
}
