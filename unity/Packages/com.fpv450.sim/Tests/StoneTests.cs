using System;
using System.Collections.Generic;
using System.IO;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w27-pilot-flight 1.9b: a soil's stones (docs/reviews/w27-strikes.md section 2). A free stone bends the blade no harder than its speed
    // imposes on the section it strikes, u·√(EI·ρA), and no farther inboard than its ½·m·u² pays for; it nicks the edge only until the edge gives
    // way; it sits where it is drawn along the blade; and a station nicked or worn through severs the blade. Every literal is printed by
    // tools/flightbench/handcalc/w27_strikes.py (its section 5), which w27_stone_beam.py checks against a beam. The known-wrong, model 133's stone
    // (ContactSpec.StoneLaw off), strikes a blade that does not give, at the carve's centroid.
    public sealed class StoneTests
    {
        const double R = 0.127, Rpm = Math.PI / 30, Milling = 5315, Hover = 7768;
        const int fl = 3;
        static readonly Double3 Up = new Double3(0, 1, 0);
        static readonly PropBlade Blade = RepositoryDrone.Spec().Blade;

        // Where the hand meets a stone: 1 mm outboard of a station's middle.
        static double At(int station) => Blade.Stations[station] * R + 0.001;

        static PropStrikes Strikes(bool law) => new FlightCore(StrikeScenarios.Setup(RepositoryDrone.Spec(), StrikeScenarios.Sky, Quat.Identity, null,
            world: SoilScenarios.Floor("dirt_track"), table: SoilScenarios.Table()).With(law)).Strikes;

        static PropStrikes.StoneHit Meet(PropStrikes strikes, int station, double rpm, double w, double f = 1) =>
            strikes.Meet(new BladeState(Blade.Stations.Length), f, At(station), rpm * Rpm * At(station), w);

        static double Tip(PropStrikes.StoneHit hit) => hit.Broke < 0 ? 0 : Blade.Stations[hit.Broke] * R * 1e3;

        // A field soil's stone, 3.5 mm and 0.06 g, never breaks the blade inboard of its apex: at a grind's 5,315 rpm it nicks the edge by
        // under a tenth of a millimetre and even the apex holds, at 0.98 of its mean strength; at the hover's speed a stone on the apex chips it
        // at 125.6 mm (tip 0: whole). The known-wrong chips the apex at both and nicks 1.4 to 15 times deeper.
        [TestCase(39, Milling, 0, 0.98, 0.030, 125.6, 0.440)]
        [TestCase(38, Milling, 0, 0.61, 0.080, 0, 0.215)]
        [TestCase(37, Milling, 0, 0.56, 0.084, 0, 0.152)]
        [TestCase(36, Milling, 0, 0.41, 0.079, 0, 0.126)]
        [TestCase(34, Milling, 0, 0.22, 0.067, 0, 0.093)]
        [TestCase(39, Hover, 125.6, 1.34, 0.091, 125.6, 0.949)]
        [TestCase(38, Hover, 0, 0.73, 0.203, 0, 0.464)]
        [TestCase(37, Hover, 0, 0.73, 0.200, 0, 0.328)]
        [TestCase(34, Hover, 0, 0.33, 0.151, 0, 0.199)]
        public void AFieldStoneNicksTheEdgeAndChipsOnlyTheApex(int station, double rpm, double tip, double share, double nick, double wrongTip, double wrongNick) =>
            Pinned(0.0035, station, rpm, tip, share, nick, wrongTip, wrongNick);

        // A track's stone, 11 mm and 1.85 g, is heavier than the blade it can move, so its speed alone decides: at a grind's 5,315 rpm the
        // blade holds at 0.83 to 0.75 of its mean strength from 121 to 101 mm and is nicked by a tenth of a millimetre at the most; at the
        // hover's speed it breaks the blade at the first station inboard of the hit, down to 101 mm, and still holds at 78 mm. The known-wrong
        // breaks every one of them, and its rigid blade's nick would be 3 to 60 times as deep.
        [TestCase(37, Milling, 0, 0.83, 0.050, 117.0, 1.596)]
        [TestCase(36, Milling, 0, 0.83, 0.064, 114.1, 1.326)]
        [TestCase(34, Milling, 0, 0.80, 0.086, 108.4, 0.968)]
        [TestCase(30, Milling, 0, 0.75, 0.097, 94.1, 0.595)]
        [TestCase(22, Milling, 0, 0.56, 0.068, 68.4, 0.252)]
        [TestCase(38, Hover, 122.7, 1.17, 0.077, 122.7, 4.881)]
        [TestCase(37, Hover, 117.0, 1.23, 0.154, 117.0, 3.446)]
        [TestCase(36, Hover, 114.1, 1.23, 0.194, 114.1, 2.863)]
        [TestCase(34, Hover, 108.4, 1.08, 0.252, 108.4, 2.090)]
        [TestCase(30, Hover, 94.1, 1.05, 0.271, 94.1, 1.284)]
        [TestCase(22, Hover, 0, 0.81, 0.180, 68.4, 0.543)]
        public void ATrackStoneNicksAGrindingBladeAndBreaksAFastOne(int station, double rpm, double tip, double share, double nick, double wrongTip, double wrongNick) =>
            Pinned(0.011, station, rpm, tip, share, nick, wrongTip, wrongNick);

        static void Pinned(double w, int station, double rpm, double tip, double share, double nick, double wrongTip, double wrongNick)
        {
            PropStrikes.StoneHit hit = Meet(Strikes(true), station, rpm, w), wrong = Meet(Strikes(false), station, rpm, w);
            TestContext.Out.WriteLine($"{w * 1e3} mm at {At(station) * 1e3:F1} mm, {rpm} rpm: tip {Tip(hit):F1} mm, {hit.Margin:F3} of the strength, nick {hit.Nick * 1e3:F4} mm; "
                + $"the known-wrong {Tip(wrong):F1} mm, {wrong.Margin:F3}, {wrong.Nick * 1e3:F4} mm");
            Clauses.All(c =>
            {
                c.That(Tip(hit), Is.EqualTo(tip).Within(0.0501), "the station it breaks at, mm (0: whole)");
                c.That(hit.Margin, Is.EqualTo(share).Within(0.005001), "the share of the strength");
                c.That(hit.Nick * 1e3, Is.EqualTo(nick).Within(0.000501), "the nick, mm");
                c.That(Tip(wrong), Is.EqualTo(wrongTip).Within(0.0501), "the known-wrong's break, mm");
                c.That(wrong.Nick * 1e3, Is.EqualTo(wrongNick).Within(0.000501), "the known-wrong's nick, mm");
                c.That(wrong.Nick, Is.GreaterThan(1.3 * hit.Nick), "a blade that does not give is cut deeper");
            });
        }

        // The least speed at which an 11 mm stone breaks a blade where it hits, m/s, by the blade's strength: under it the blade is whole, at it the
        // blade breaks within 10 mm of the hit. The known-wrong breaks it 0.5 m/s under it, and at half of it.
        [TestCase(38, 1.00, 69.0)]
        [TestCase(36, 1.00, 79.0)]
        [TestCase(30, 1.00, 78.5)]
        [TestCase(38, 0.88, 60.5)]
        [TestCase(36, 0.88, 69.5)]
        [TestCase(30, 0.88, 69.0)]
        [TestCase(36, 1.05, 83.0)]
        public void ATrackStoneBreaksTheBladeWhereItHitsPastItsSpeed(int station, double strength, double least)
        {
            PropStrikes law = Strikes(true), old = Strikes(false);
            PropStrikes.StoneHit On(PropStrikes s, double u) => s.Meet(new BladeState(Blade.Stations.Length), strength, At(station), u, 0.011);
            PropStrikes.StoneHit at = On(law, least), under = On(law, least - 0.5);
            TestContext.Out.WriteLine($"{At(station) * 1e3:F1} mm, strength {strength}: at {least} m/s {at.Margin:F4}, tip {Tip(at):F1} mm; 0.5 m/s under it {under.Margin:F4}");
            Clauses.All(c =>
            {
                c.That(under.Broke, Is.EqualTo(-1), "0.5 m/s under it the blade is whole");
                c.That(at.Broke, Is.GreaterThanOrEqualTo(0), "at it the blade breaks");
                c.That(At(station) * 1e3 - Tip(at), Is.LessThan(10), "where the stone hits, mm inboard");
                c.That(On(old, least - 0.5).Broke, Is.GreaterThanOrEqualTo(0), "the known-wrong breaks under it");
                c.That(On(old, least / 2).Broke, Is.GreaterThanOrEqualTo(0), "and at half of it");
            });
        }

        // To the hover's speed a stone breaks the blade where it hits, wherever that is and whatever the blade's strength: every millimetre from 14.6
        // to 126.6 mm, every 250 rpm, at 0.88, 1 and 1.12 of the strength, the farthest break is 9.6 mm inboard of the hit. The known-wrong's
        // is 63.5 mm. The slow bounce the review of 1.9a met, 21.6 m/s and 0.43 J, puts 0.28 to 0.32 of the strength on a mid-span section; the
        // known-wrong breaks it 11 to 15 mm inboard.
        [Test]
        public void AStubHitMidSpanBreaksWhereItIsHit()
        {
            PropStrikes law = Strikes(true), old = Strikes(false);
            double Farthest(PropStrikes s)
            {
                double far = 0;
                foreach (double f in new[] { 0.88, 1.0, 1.12 })
                    for (int mm = 14; mm < 127; mm++)
                        for (int rpm = 500; rpm <= Hover; rpm += 250)
                        {
                            double r = (mm + 0.6) / 1e3;
                            PropStrikes.StoneHit hit = s.Meet(new BladeState(Blade.Stations.Length), f, r, rpm * Rpm * r, 0.011);
                            if (hit.Broke >= 0) far = Math.Max(far, r * 1e3 - Tip(hit));
                        }
                return far;
            }
            double far = Farthest(law), wrong = Farthest(old);
            TestContext.Out.WriteLine($"the farthest break inboard of its hit {far:F2} mm; the known-wrong {wrong:F2} mm");
            Clauses.All(c =>
            {
                c.That(far, Is.EqualTo(9.6).Within(0.0501), "the farthest break inboard of its hit, mm");
                c.That(wrong, Is.EqualTo(63.5).Within(0.0501), "the known-wrong's, mm");
                foreach ((double r, double share, double tip) in new[] { (0.045, 0.32, 34.1), (0.055, 0.32, 39.8), (0.065, 0.28, 51.3) })
                {
                    PropStrikes.StoneHit slow = law.Meet(new BladeState(Blade.Stations.Length), 1, r, 21.6, 0.011), broke = old.Meet(new BladeState(Blade.Stations.Length), 1, r, 21.6, 0.011);
                    c.That(slow.Bounce, Is.True, "a slow stone bounces");
                    c.That(slow.Margin, Is.EqualTo(share).Within(0.005001), $"21.6 m/s at {r * 1e3} mm, of the strength");
                    c.That(Tip(broke), Is.EqualTo(tip).Within(0.0501), "the known-wrong's break, mm");
                }
            });
        }

        // What a stone's energy holds past its speed: an 11 mm stone at mid-span, fast, is bent toward the root by the taper until its ½·m·u² is spent. By its
        // speed alone it would break the blade at the root, 14.1 mm, at 1.02 of the strength; by both it holds at 0.95. The known-wrong breaks it.
        [TestCase(0.0726, 9250, 0.88)]
        [TestCase(0.0526, 11750, 1.0)]
        public void AStonesEnergyDoesNotReachTheRoot(double r, double rpm, double strength)
        {
            PropStrikes.StoneHit On(bool law) => Strikes(law).Meet(new BladeState(Blade.Stations.Length), strength, r, rpm * Rpm * r, 0.011);
            PropStrikes.StoneHit hit = On(true);
            TestContext.Out.WriteLine($"{r * 1e3} mm, {rpm} rpm: {hit.Margin:F4} of the strength, station {hit.Broke}");
            Assert.That(hit.Broke, Is.EqualTo(-1), "the blade holds");
            Assert.That(hit.Margin, Is.EqualTo(0.95).Within(0.005001), "the share of the strength");
            Assert.That(On(false).Broke, Is.GreaterThanOrEqualTo(0), "the known-wrong breaks it");
        }

        // A nicked or worn blade: at 0.9 of its chord all along, the moment its speed imposes falls with its strength, so it holds or breaks as the whole blade
        // does; it nicks less, its edge giving sooner; and the lighter blade lets the stone's energy reach further (0.99 of the strength at mid-span for 0.95).
        [TestCase(0.11799875, Milling, 1.0, 0, 0.83, 0.048)]
        [TestCase(0.11799875, Hover, 1.0, 114.1, 1.23, 0.147)]
        [TestCase(0.0726, 9250, 0.88, 0, 0.99, 0.251)]
        public void AWornBladeIsBentByWhatIsLeftOfIt(double r, double rpm, double strength, double tip, double share, double nick)
        {
            var worn = new BladeState(Blade.Stations.Length);
            for (int k = 0; k < worn.ChordShare.Length; k++) worn.ChordShare[k] = 0.9;
            PropStrikes.StoneHit hit = Strikes(true).Meet(worn, strength, r, rpm * Rpm * r, 0.011);
            TestContext.Out.WriteLine($"{r * 1e3} mm, {rpm} rpm: tip {Tip(hit):F1} mm, {hit.Margin:F4} of the strength, nick {hit.Nick * 1e3:F4} mm");
            Clauses.All(c =>
            {
                c.That(Tip(hit), Is.EqualTo(tip).Within(0.0501), "the station it breaks at, mm (0: whole)");
                c.That(hit.Margin, Is.EqualTo(share).Within(0.005001), "the share of the strength");
                c.That(hit.Nick * 1e3, Is.EqualTo(nick).Within(0.000501), "the nick, mm");
            });
        }

        // The bounds are the lesser each time: over every hit above, the stone's moment is at most u·√(EI·ρA) at the struck section carried by the
        // taper's Z, and the bending it leaves from the hit to the station it is judged at holds at most its ½·m·u². Written again here from the
        // sheet's sections. The known-wrong passes both by far.
        [Test]
        public void AStoneBendsNoHarderThanItsSpeedAndItsEnergy()
        {
            double Stiff(int i) => 0.7 * Blade.FlexuralModulus * Blade.Thickness[i] * Math.Pow(Blade.Chord[i], 3) / 12;
            double Line(int i) => Blade.Density * Blade.Fill[i] * Blade.Chord[i] * Blade.Thickness[i];
            double Wave(int i) => Math.Pow(Stiff(i), 0.375) * Math.Pow(Line(i), 0.125);
            (double speed, double energy) Most(PropStrikes s)
            {
                double speed = 0, energy = 0;
                foreach (double w in new[] { 0.0035, 0.011 })
                    for (int k = 8; k < 40; k++)
                        for (int rpm = 1000; rpm <= 12000; rpm += 500)
                        {
                            double u = rpm * Rpm * At(k), m = 2650 * Math.PI * w * w * w / 6;
                            PropStrikes.StoneHit hit = s.Meet(new BladeState(Blade.Stations.Length), 1, At(k), u, w);
                            // Where the moment is judged: the broken station, else no nearer than the least Z inboard makes it.
                            double z = 0;
                            for (int j = hit.Broke >= 0 ? hit.Broke : 0; j <= (hit.Broke >= 0 ? hit.Broke : k); j++) z = Math.Max(z, Wave(j) / Wave(k));
                            speed = Math.Max(speed, hit.Moment / (u * Math.Sqrt(Stiff(k) * Line(k)) * z));
                            if (hit.Broke < 0) continue;
                            // The least bending that carries that moment there from the hit: rising straight from nothing.
                            double span = At(k) - Blade.Stations[hit.Broke] * R, held = 0;
                            for (int j = hit.Broke + 1; j <= k; j++)
                            {
                                double part = hit.Moment * (At(k) - Blade.Stations[j] * R) / span;
                                if (part > 0) held += 0.5 * part * part / Stiff(j) * Blade.Span * R;
                            }
                            energy = Math.Max(energy, held / (0.5 * m * u * u));
                        }
                return (speed, energy);
            }
            (double speed, double energy) = Most(Strikes(true));
            (double fast, double rich) = Most(Strikes(false));
            TestContext.Out.WriteLine($"of its speed's moment {speed:F4}, of its energy {energy:F4}; the known-wrong {fast:F2} and {rich:F2}");
            Clauses.All(c =>
            {
                c.That(speed, Is.InRange(0.99, 1 + 1e-9), "the moment over its speed's, at the most (and some reach it)");
                c.That(energy, Is.LessThan(1), "the bending over its energy, at the most");
                c.That(fast, Is.GreaterThan(2), "the known-wrong's moment over its speed's");
                c.That(rich, Is.GreaterThan(1), "the known-wrong's bending over its energy");
            });
        }

        // A stone sits anywhere in the soil the blade sweeps: 10,000 draws of its own stream over a disc 20 mm deep fall in each 2 mm of the
        // blade's span by the segment's area there, within 4 σ. The known-wrong puts every one at 117 mm, the carve's centroid. A disc lying flat
        // in the soil, a thin skin and a soil shape inside the rim are drawn by their own areas.
        [Test]
        public void TheStonesPlaceFollowsTheSegmentsArea()
        {
            const int draws = 10000, bins = 10;
            const double near = 0.107;
            double Segment(double r, double x) => r <= x ? 0 : r * r * Math.Acos(x / r) - x * Math.Sqrt(r * r - x * x);
            SeedStream stream = new FlightRandom(7).Open("soil.stones");
            var counts = new int[bins];
            double lowest = 1, highest = 0;
            for (ulong i = 0; i < draws; i++)
            {
                double r = PropStrikes.Place((stream.BitsAt(i) >> 11) * (1.0 / 9007199254740992.0), near, R, near, double.PositiveInfinity, false);
                lowest = Math.Min(lowest, r);
                highest = Math.Max(highest, r);
                counts[Math.Min(bins - 1, (int)((r - near) / 0.002))]++;
            }
            Clauses.All(c =>
            {
                c.That(lowest, Is.GreaterThanOrEqualTo(near), "none short of the face, m");
                c.That(highest, Is.LessThanOrEqualTo(R), "none past the tip, m");
                for (int b = 0; b < bins; b++)
                {
                    double share = (Segment(near + 0.002 * (b + 1), near) - Segment(near + 0.002 * b, near)) / Segment(R, near), sigma = Math.Sqrt(draws * share * (1 - share));
                    TestContext.Out.WriteLine($"{107 + 2 * b}-{109 + 2 * b} mm: {counts[b]} against {draws * share:F0} ± {sigma:F0}");
                    c.That(counts[b], Is.EqualTo(draws * share).Within(4 * sigma), $"stones {107 + 2 * b} to {109 + 2 * b} mm out");
                    c.That(b == 5 ? draws : 0, Is.Not.EqualTo(draws * share).Within(4 * sigma), "the known-wrong's");
                }
                // The middle draw halves each area: a flat disc's annulus, a skin 107 to 117 mm deep, a shape from 60 to 100 mm.
                double flat = PropStrikes.Place(0.5, 0.0127, R, -R, double.PositiveInfinity, false);
                c.That(flat, Is.EqualTo(Math.Sqrt(0.5 * (0.0127 * 0.0127 + R * R))).Within(1e-8), "a flat disc's, m");
                double skin = PropStrikes.Place(0.5, near, R, near, 0.117, false);
                c.That(Segment(skin, near) - Segment(skin, 0.117), Is.EqualTo(0.5 * (Segment(R, near) - Segment(R, 0.117))).Within(1e-9), "a skin's, m²");
                c.That(PropStrikes.Place(0.5, 0.060, 0.100, 0.060, 0.100, true), Is.EqualTo(0.080).Within(1e-8), "a round shape's, m");
            });
        }

        // The stones a flight meets are the law's: the rolled disc sunk 20 mm into the dirt track and dry crust over 60 seeds. Each stone sits in the
        // soil, off the carve's centroid, and does what Meet says of a whole blade at its radius, speed and strength; one that bounces takes
        // 2·m·u², one that crushes m·u² and a break's fracture beside it.
        // At the hover's speed the edge crushes; a rotor near 300 rpm meets the track's stones at 3 to 4 m/s, and all but those on the thin tip bounce.
        [TestCase("dirt_track", 0.011, Hover)]
        [TestCase("dry_crust", 0.0035, Hover)]
        [TestCase("dirt_track", 0.011, 300)]
        public void AFlightsStonesAreTheLaws(string ground, double w, double rpm)
        {
            int stones = 0, followed = 0, placed = 0, broke = 0, bounced = 0;
            double worst = 0, m = 2650 * Math.PI * w * w * w / 6;
            Clauses.All(c =>
            {
                for (ulong seed = 1; seed <= 60; seed++)
                {
                    StrikeScenarios.Rig rig = Sink(ground, seed, true, rpm: rpm);
                    var met = new HashSet<int>();
                    List<PropStrikes.PassRecord> passes = rig.Core.Strikes.Record;
                    for (int i = 0; i < passes.Count; i++)
                    {
                        PropStrikes.PassRecord p = passes[i];
                        if (p.Mode == StrikeMode.Glance && !p.Stone) continue;
                        if (!met.Add(p.Corner * 3 + p.Blade) || !p.Stone) continue; // a struck blade is not whole
                        stones++;
                        double f = rig.Core.Strikes.Strength(p.Corner, p.Blade), tip = p.TipBefore * R;
                        PropStrikes.StoneHit hit = rig.Core.Strikes.Meet(new BladeState(Blade.Stations.Length), f, p.Radius, p.SpeedIn, w);
                        double work = (hit.Bounce ? 2 : 1) * m * p.SpeedIn * p.SpeedIn + (hit.Broke >= 0 ? Blade.FractureEnergy * f * Blade.Fill[hit.Broke] * Blade.Chord[hit.Broke] * Blade.Thickness[hit.Broke] : 0);
                        worst = Math.Max(worst, Math.Abs(p.Work / work - 1));
                        c.That(p.Margin, Is.EqualTo(hit.Margin).Within(1e-12), "its share of the strength");
                        if (!p.Jammed) c.That(p.Station, Is.EqualTo(hit.Broke), "the station it breaks");
                        if (hit.Broke >= 0) broke++;
                        if (hit.Bounce) bounced++;
                        // The carve that follows on the same blade names the face's chord, from which the stone's place was drawn.
                        if (i + 1 == passes.Count || passes[i + 1].Stone || passes[i + 1].Blade != p.Blade || passes[i + 1].Corner != p.Corner) continue;
                        double near = passes[i + 1].Radius;
                        followed++;
                        c.That(p.Radius, Is.InRange(near, tip), "in the soil the blade sweeps, m");
                        if (Math.Abs(p.Radius - 0.5 * (near + tip)) > 0.1 * (tip - near)) placed++;
                    }
                }
                TestContext.Out.WriteLine($"{ground}: {stones} first stones, {followed} with the carve after them, {placed} of those off its centroid, {broke} breaks, {bounced} bounces");
                c.That(stones, Is.GreaterThan(20), "stones met");
                if (rpm == Hover) c.That(bounced, Is.Zero, "each crushes the edge");
                else c.That(bounced, Is.GreaterThan(stones / 2), "most bounce off it");
                if (rpm == Hover)
                {
                    c.That(followed, Is.GreaterThan(10), "carves that follow a stone");
                    c.That(placed, Is.GreaterThan(followed / 2), "off the carve's centroid");
                }
                c.That(worst, Is.LessThan(1e-9), "the work they take");
            });
        }

        // A station nicked or worn through severs the blade at its inner edge, logged as a crush. A station inside the soil is thinned to a hair of
        // its chord: in dry crust without its stones the sand wears it through, on the track a stone that meets the edge beside it cuts it. The
        // known-wrong leaves a blade whole beyond a station that holds nothing.
        [TestCase("dry_crust", false)]
        [TestCase("dirt_track", true)]
        public void AStationNickedThroughSeversTheBlade(string ground, bool stones)
        {
            const int thin = 37;
            double edge = Blade.Stations[thin] - 0.5 * Blade.Span;
            foreach (bool law in new[] { true, false })
            {
                int cut = 0, left = 0, logged = 0;
                for (ulong seed = 1; seed <= 40 && cut + left < 3; seed++)
                {
                    StrikeScenarios.Rig rig = Sink(ground, seed, law, stones, thin, until: r => stones ? r.Core.Strikes.Record.Exists(p => p.Stone) : r.Core.Strikes.Passes >= 12);
                    for (int c = 0; c < 4; c++)
                        for (int b = 0; b < 3; b++)
                        {
                            BladeState blade = rig.Core.Propulsion.Rotor(c).Blade(b);
                            if (blade.ChordShare[thin] > 0) continue;
                            if (blade.TipRadius == 1) left++;
                            if (blade.TipRadius != edge) continue;
                            cut++;
                            if (rig.Log.Exists(e => e.Kind == EventKind.BladeDamaged && e.Index == (byte)(b | ((int)StrikeMode.Crush << 4)) && e.A == edge && e.C == edge && e.B > 0)) logged++;
                        }
                }
                TestContext.Out.WriteLine($"{ground}, the law {(law ? "on" : "off")}: {cut} blades severed at {edge * R * 1e3:F1} mm ({logged} logged), {left} left whole past a station of no chord");
                Assert.That(law ? cut : left, Is.GreaterThan(0), law ? "a station through severs the blade" : "the known-wrong leaves it on");
                Assert.That(law ? left : cut, Is.Zero);
                Assert.That(logged, Is.EqualTo(cut), "each logged as a crush, with the mass it lost");
            }
        }

        // The header's contacts entry carries the switch, last.
        [Test]
        public void TheHeaderCarriesTheStonesLaw()
        {
            FlightSetup setup = StrikeScenarios.Setup(RepositoryDrone.Spec(), StrikeScenarios.Sky, Quat.Identity, null);
            var core = new FlightCore(setup);
            foreach (bool on in new[] { true, false })
                Assert.That(LogHeader.Read(new MemoryStream(LogHeader.For(setup.With(on), core).Encode())).Contacts.StoneLaw, Is.EqualTo(on));
        }

        // The pilot's drone on its back on the dirt track, its rotors turning under the throttle: a flight that meets stones replays headless bit for bit, and its
        // steps allocate nothing (the second of two flights: the first warms the code up).
        [Test]
        public void AFlightWithStonesReplaysBitForBitAndAllocatesNothing()
        {
            const int steps = 3000;
            DroneSpec spec = RepositoryDrone.Spec();
            var stream = new MemoryStream();
            long bytes = 0;
            int stones = 0;
            for (int round = 0; round < 2; round++)
            {
                FlightSetup setup = HeatScenarios.UpsideSetup(spec, turning: 0.45);
                var core = new FlightCore(setup);
                stream = new MemoryStream();
                LogHeader header = LogHeader.For(setup, core);
                header.WorldId = "floor";
                header.SetDrone(spec, spec.Nominal);
                var recorder = new FlightRecorder(stream, header, FlightRecorder.DefaultCapacity, ownsStream: false);
                bytes = stones = 0;
                for (int k = 0; k < steps; k++)
                {
                    var stick = new StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = true, Throttle = 0.45 };
                    long before = AllocProbe.Before();
                    core.Advance(stick);
                    bytes += AllocProbe.After(before);
                    for (int i = 0; i < core.Events.Count; i++)
                        if (core.Events[i].Kind == EventKind.StoneStrike) stones++;
                    recorder.RecordStep(core.State, stick, core.Trace, core.Events);
                }
                recorder.Close();
                Assert.That(recorder.Fault, Is.Null);
            }
            ContactScenarios.RepositoryMaterials(out ulong materials);
            ReplayResult replay = FlightReplay.Run(new MemoryStream(stream.ToArray()), id => SoilScenarios.Floor("dirt_track"), spec.ContentHash, null, SoilScenarios.Table().Hash, materialsHash: materials);
            TestContext.Out.WriteLine($"{stones} stones, {bytes} B; replay: {replay.Message}");
            Clauses.All(c =>
            {
                c.That(stones, Is.GreaterThan(0), "stones are met");
                c.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
                c.That(replay.Steps, Is.EqualTo(steps), "every step");
                c.That(bytes, Is.Zero, "0 B a step" + AllocProbe.Report());
            });
        }

        // fl's disc rolled 30 degrees (StrikeReachTests' pose) and sunk 20 mm into a soil within two steps, then held; thin a station cut to 1e-6 of its chord first.
        static StrikeScenarios.Rig Sink(string ground, ulong seed, bool law, bool stones = true, int thin = -1, Func<StrikeScenarios.Rig, bool> until = null,
            double rpm = Hover)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double s = Math.Sin(15 * StrikeScenarios.DegToRad) * 0.7071067811865476, co = Math.Cos(15 * StrikeScenarios.DegToRad);
            Quat rolled = (StrikeScenarios.Heading(StrikeScenarios.LeadHeading) * new Quat(s, 0, s, co)).Normalized();
            SurfaceTable table = SoilScenarios.Table();
            if (!stones)
            {
                table = table.Clone();
                for (int i = 0; i < table.Surfaces.Length; i++) table.Surfaces[i].Dry.StoneFraction = 0;
            }
            Double3 at = StrikeScenarios.RimInto(spec, rolled, fl, default, Up, 0.02, 0), start = at + Up * 0.03;
            var rig = new StrikeScenarios.Rig(StrikeScenarios.Setup(spec, start, rolled, null, seed, true, SoilScenarios.Floor(ground), table).With(law), StrikeScenarios.HoverDuty(spec));
            if (thin >= 0)
                for (int c = 0; c < 4; c++)
                    for (int b = 0; b < 3; b++) rig.Core.Propulsion.Rotor(c).Blade(b).ChordShare[thin] = 1e-6;
            for (int c = 0; rpm != Hover && c < 4; c++) rig.Now.RotorSpeed[c] = rpm * Rpm;
            rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            for (int k = 1; k <= 60 && !(until?.Invoke(rig) ?? false); k++)
                rig.Step(start + (at - start) * Math.Min(1, k / 6.0), k <= 6 ? (at - start) * (1000 / 6.0) : default);
            return rig;
        }
    }

    static class StoneSetups
    {
        /// <summary>The setup with the stones' law on or off (ContactSpec.StoneLaw).</summary>
        public static FlightSetup With(this FlightSetup setup, bool law)
        {
            setup.Contacts.StoneLaw = law;
            return setup;
        }
    }
}
