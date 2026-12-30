using System;
using System.Collections.Generic;
using System.Linq;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w27-pilot-flight 1.9a (model 133, D-185): a strike's load bends its blade only as far as its time allows, against the plastic's
    // strength at that rate (docs/reviews/w27-strikes.md sections 1.2 to 1.4). Every literal is printed by
    // tools/flightbench/handcalc/w27_strikes.py --beam (its sections 2 and 3). The known-wrong, model 132's strike (ContactSpec.StrikeReach
    // off), takes every load as steady to the root at the static strength.
    public sealed class StrikeReachTests
    {
        const double R = 0.127;
        const int fl = 3;
        static readonly Double3 Up = new Double3(0, 1, 0), South = new Double3(0, 0, -1);

        // The stations the hand's section 2 prints from the load at 0.90 R (station 35), about 6, 11, 20, 31, 51, 71 and 100 mm inboard of it.
        const int Struck = 35;
        static readonly int[] Inboard = { 33, 31, 28, 24, 17, 10, 0 };

        // 100 N at 0.90 R for 30 µs bends the stations 31, 51 and 100 mm inboard with 2.94, 4.25 and 3.57 N·m, where the steady law puts
        // 3.14, 5.14 and 10.00; for 1 ms every station takes the steady moment, edgewise and flatwise. 5 µs is under the section's 8.2 µs
        // shear crossing, over which the impulse then counts.
        [TestCase(5e-6, true, new[] { 0.43, 0.50, 0.62, 0.78, 1.10, 1.34, 1.08 })]
        [TestCase(30e-6, true, new[] { 0.57, 1.14, 2.00, 2.75, 3.87, 4.73, 3.81 })]
        [TestCase(100e-6, true, new[] { 0.57, 1.14, 2.00, 3.14, 5.14, 7.14, 6.96 })]
        [TestCase(100e-6, false, new[] { 0.57, 1.03, 1.24, 1.53, 2.15, 2.79, 3.75 })]
        [TestCase(1e-3, true, new[] { 0.57, 1.14, 2.00, 3.14, 5.14, 7.14, 10.00 })]
        [TestCase(1e-3, false, new[] { 0.57, 1.14, 2.00, 3.14, 5.14, 7.14, 10.00 })]
        [TestCase(double.PositiveInfinity, true, new[] { 0.57, 1.14, 2.00, 3.14, 5.14, 7.14, 10.00 })]
        public void AShortLoadBendsOnlyItsReach(double time, bool edgewise, double[] moments)
        {
            double[] steady = { 0.57, 1.14, 2.00, 3.14, 5.14, 7.14, 10.00 };
            PropStrikes law = Strikes(true), wrong = Strikes(false);
            double at = RepositoryDrone.Spec().Blade.Stations[Struck] * R;
            Clauses.All(c =>
            {
                for (int i = 0; i < Inboard.Length; i++)
                {
                    double m = 100 * law.Arm(at, Inboard[i], time, edgewise), old = 100 * wrong.Arm(at, Inboard[i], time, edgewise);
                    TestContext.Out.WriteLine($"station {Inboard[i]}: {m:F3} N·m, the known-wrong {old:F3}");
                    c.That(m, Is.EqualTo(moments[i]).Within(0.005001), $"100 N for {time * 1e6} µs at station {Inboard[i]}, N·m");
                    c.That(old, Is.EqualTo(steady[i]).Within(0.005001), $"the known-wrong's whole arm at station {Inboard[i]}, N·m");
                }
            });
        }

        // The strengths at a load's rate over the sheet's: 1.83 at 5 µs, 1.75 at 30 µs, 1.58 at 1 ms, 1 held; never over 2 nor under 1.
        [TestCase(5e-6, 1.83)]
        [TestCase(30e-6, 1.75)]
        [TestCase(300e-6, 1.64)]
        [TestCase(1e-3, 1.58)]
        [TestCase(10e-3, 1.47)]
        [TestCase(1.0, 1.25)]
        [TestCase(double.PositiveInfinity, 1.00)]
        [TestCase(1e-9, 2.00)]
        [TestCase(1e4, 1.00)]
        public void TheStrengthIsTheStrikesRates(double time, double factor)
        {
            Assert.That(Strikes(true).Rate(time), Is.EqualTo(factor).Within(0.005001), "the strengths over the sheet's");
            Assert.That(Strikes(false).Rate(time), Is.EqualTo(1.0), "the known-wrong's strength is the sheet's at any rate");
        }

        static PropStrikes Strikes(bool reach)
        {
            FlightSetup setup = StrikeScenarios.Setup(RepositoryDrone.Spec(), StrikeScenarios.Sky, Quat.Identity, null);
            setup.Contacts.StrikeReach = reach;
            return new FlightCore(setup).Strikes;
        }

        // ---- each strike kind's own time, through its own pass ----------------------------------------------------------------

        // Every kind of pass gives Breaks its load's own time, its crush the strength at that rate, and breaks by both: the time by the
        // note's section 1.4 from the pass's own speeds, then the first station inward past its strength and its share, by the hand's law
        // written again here (Judge). On the known-wrong the same passes are judged by the whole arm at the sheet's strength.
        [TestCase("crush")]
        [TestCase("slap")]
        [TestCase("rod")]
        [TestCase("carve")]
        [TestCase("stone")]
        [TestCase("twig")]
        public void EachStrikeActsForItsOwnTime(string kind)
        {
            foreach (bool reach in new[] { true, false })
            {
                int seen = 0, parted = 0, longer = 0, slivers = 0, capped = 0;
                foreach ((PropStrikes.PassRecord p, double strength) in Hits(kind, reach))
                {
                    seen++;
                    if (p.LoadTime > FlightCore.Dt) longer++;
                    if (kind == "stone" && p.LoadTime < Blade.Chord[Math.Min(Blade.Stations.Length - 1, (int)((p.Radius / R - (Blade.Stations[0] - 0.5 * Blade.Span)) / Blade.Span))] / Shear) slivers++;
                    Load l = Hand(kind, p, strength, reach);
                    if (l.Capped) capped++;
                    (int at, double share) = Judge(l, strength, p.TipBefore, reach);
                    (int other, double wrong) = Judge(l, strength, p.TipBefore, !reach);
                    if (at != other || Math.Abs(share - wrong) > 0.02 * share) parted++;
                    if (seen <= 4)
                        TestContext.Out.WriteLine($"{kind}, the reach {(reach ? "on" : "off")}: {l.Time * 1e6:F1} µs, {l.Edge:F1} N edgewise and {l.Flat:F1} N flatwise at {l.At * 1e3:F1} mm: "
                            + $"{(at < 0 ? "holds" : $"breaks at {Blade.Stations[at] * R * 1e3:F1} mm")}, {share:F3} of the strength; the other law {(other < 0 ? "holds" : $"breaks at {Blade.Stations[other] * R * 1e3:F1} mm")}, {wrong:F3}");
                    Clauses.All(c =>
                    {
                        c.That(p.LoadTime, Is.EqualTo(l.Time).Within(1e-9).Percent, kind + ": the load's time, s");
                        c.That(p.Margin, Is.EqualTo(share).Within(1e-9).Percent, kind + ": the share of the strength");
                        if (!p.Jammed && !(at < 0 && p.Growth > 4)) c.That(p.Mode == StrikeMode.Break ? p.Station : -1, Is.EqualTo(at), kind + ": the station that breaks"); // a fold snaps one that holds
                        if (l.Force > 0) c.That(p.PeakForce, Is.EqualTo(l.Force).Within(1e-9).Percent, kind + ": the crush at the rate's strength, N");
                        if (l.Work > 0 && p.Mode == StrikeMode.Crush && !p.Jammed) c.That(p.Work, Is.EqualTo(l.Work).Within(1e-9).Percent, kind + ": the work at the rate's strength, J");
                    });
                }
                TestContext.Out.WriteLine($"{kind}, the reach {(reach ? "on" : "off")}: {seen} first hits, the two laws part on {parted}");
                Assert.That(seen, Is.GreaterThan(0), kind + " is met");
                Assert.That(parted, Is.EqualTo(seen), "the other law fails every one");
                if (kind == "stone") Assert.That(slivers, Is.InRange(1, seen - 1), "some of its pushes are shorter than the section's shear crossing, and some are not");
                if (kind == "carve") Assert.That(longer, Is.InRange(1, seen - 1), "some of its arcs outlast the step, and some do not");
                if (kind == "slap") Assert.That(capped, Is.InRange(1, seen - 1), "some slaps crush the tip, and some do not");
            }
        }

        // A slap that bends the blade past its proportional limit sets it by the moment that bent it, at the strength of its rate: the work
        // past the slide's friction is the plastic hinge's, ½·(M + M_p)·(M − M_p)/k_p. Its arm is the whole one: at any speed to 14,000 rpm
        // a quarter of the flap's period reaches the root from any tip a break leaves (by the taper: the hand's section 4, ×1.24 of the
        // arm at the least). The known-wrong, the sheet's strength, sets a blade 1.56 times too soon.
        [Test]
        public void ASlapsSetIsAtItsRatesStrength()
        {
            PropStrikes law = Strikes(true);
            double w0 = 2 * Math.PI * 150, fast = 14000 * 2 * Math.PI / 60, quarter = Math.PI / (2 * Math.Sqrt(w0 * w0 + 0.193 * fast * fast));
            for (int s = 1; s < Blade.Stations.Length; s++)
                for (int k = 0; k < s; k++)
                    Assert.That(law.Arm(Blade.Stations[s] * R, k, quarter, false), Is.EqualTo((Blade.Stations[s] - Blade.Stations[k]) * R).Within(1e-12), $"from a tip at station {s} to station {k}, m");
            DroneSpec spec = RepositoryDrone.Spec();
            PropBlade b = spec.Blade;
            Double3 face = StrikeScenarios.Sky + new Double3(0, 0, 1), middle = face + new Double3(0, 0, 0.5), half = new Double3(0.5, 0.5, 0.5);
            Quat pitched = StrikeScenarios.Heading(0, 20 * StrikeScenarios.DegToRad);
            int sets = 0;
            for (int k = 1; k <= 12; k++)
            {
                StrikeScenarios.Rig rig = Drive(spec, true, StrikeScenarios.One(StrikeScenarios.Box("steel", middle, half)), face, South, pitched, 2e-5 * k, face.Y, hold: 20);
                var met = new HashSet<int>();
                foreach (PropStrikes.PassRecord p in rig.Core.Strikes.Record)
                {
                    if (!met.Add(p.Corner * 3 + p.Blade) || p.Mode != StrikeMode.Bend) continue;
                    double strength = rig.Core.Strikes.Strength(p.Corner, p.Blade), tip = p.TipBefore * R, m = 0, limit = 0, worst = 0, hinge = 0;
                    for (int j = 0; j < b.Stations.Length; j++)
                    {
                        if (!(b.Stations[j] * R < tip)) continue;
                        double mf = 0.7 * b.FlexuralStrength * b.Chord[j] * b.Thickness[j] * b.Thickness[j] / 6 * strength * Rate(p.LoadTime);
                        double at = p.PeakForce * (tip - b.Stations[j] * R);
                        if (at / mf <= worst) continue;
                        (worst, m, limit) = (at / mf, at, b.ProportionalLimit * mf);
                        hinge = 0.1 * 0.7 * b.FlexuralModulus * b.Chord[j] * Math.Pow(b.Thickness[j], 3) / 12 / (b.Span * R);
                    }
                    double plastic = 0.5 * (m + limit) * (m - limit) / hinge;
                    TestContext.Out.WriteLine($"{p.PeakForce:F2} N for {p.LoadTime * 1e6:F0} µs: {m:F4} N·m past {limit:F4}, {worst:F3} of the strength; the hinge's work {p.Work - p.Friction:E3} J, by hand {plastic:E3}");
                    Assert.That(p.Margin, Is.EqualTo(worst).Within(1e-9).Percent, "the share of the strength");
                    Assert.That(p.Work - p.Friction, Is.EqualTo(plastic).Within(1e-6).Percent, "the hinge's work, J");
                    sets++;
                }
            }
            Assert.That(sets, Is.GreaterThan(0), "a slap sets a blade");
        }

        // A held load is steady: a resting blade's (the skids drone dropped 0.1 m on it, as RestTests drops it) and a held blade's plough (a rotor
        // stopped in dry crust without its stones and dragged through it) bend, set and break the blade with the reach on exactly as with it off.
        [Test]
        public void AHeldLoadBendsTheWholeArmAtTheSheetsStrength()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            (RestScenarios.Result Result, PropStrikes.RestRecord Last) Rest(bool reach)
            {
                PropStrikes.RestRecord last = default;
                RestScenarios.Result r = RestScenarios.Block(SkidsDrone.Spec(), seconds: 1, drop: 0.1, edit: s => s.Contacts.StrikeReach = reach, stepped: core => last = core.Strikes.LastRest);
                return (r, last);
            }
            List<PropStrikes.PassRecord> Plough(bool reach)
            {
                Quat side = new Quat(0, 0, Math.Sqrt(0.5), Math.Sqrt(0.5));
                Double3 at = StrikeScenarios.RimInto(spec, side, fl, default, Up, 0.02, 0);
                FlightSetup setup = StrikeScenarios.Setup(spec, at, side, null, 1, true, SoilScenarios.Floor("dry_crust"), Stoneless());
                setup.Contacts.StrikeReach = reach;
                var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(spec));
                rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
                for (int c = 0; c < 4; c++) rig.Now.RotorSpeed[c] = 450; // its first pass stops it (a slower one's blades wade: EntryTests)
                var along = new Double3(0, 0, 1);
                for (int k = 1; k <= 60; k++) rig.Step(at + along * (0.001 * k), along);
                return rig.Core.Strikes.Record.FindAll(p => p.Corner == fl && p.Grind);
            }
            var (rest, last) = Rest(true);
            var (restOff, lastOff) = Rest(false);
            List<PropStrikes.PassRecord> held = Plough(true), heldOff = Plough(false);
            TestContext.Out.WriteLine("dropped on a blade: " + rest.Describe() + $"; its last load {last.Flat:F1} N flat, {last.Moment:F3} N·m, {last.Margin:F3} of the strength at station {last.Station}");
            TestContext.Out.WriteLine($"ploughed: {held.Count} steps, at most {held.Max(p => p.Margin):F3} of the strength, {held.Count(p => p.Mode == StrikeMode.Break)} breaks");
            Clauses.All(c =>
            {
                c.That(rest.Bent + rest.Broken, Is.GreaterThan(0), "the drop sets or breaks the blade");
                c.That(rest, Is.EqualTo(restOff), "the resting blade's flight");
                c.That(last, Is.EqualTo(lastOff), "its last load");
                c.That(held.Max(p => p.Margin), Is.GreaterThan(0.01), "the plough bends the held blade");
                c.That(held.ConvertAll(p => p.Margin), Is.EqualTo(heldOff.ConvertAll(p => p.Margin)), "by the same share");
                c.That(held.All(p => double.IsPositiveInfinity(p.LoadTime)), Is.True, "its time is held");
            });
        }

        // A stem's push lasts its diameter over the blade's speed (PropStems.Part). fl's disc sinks into the farm's tall weeds; the first
        // stem a blade cuts, its diameter, radius and edge work from the step's record, gives by hand its force and the share of the
        // strength it would put on that blade's station 4. Flown again with that station's chord share thinned so that share is 0.98, the
        // blade holds; at 1.02 it breaks there. The known-wrong breaks both.
        [Test]
        public void AStemActsForItsWayThroughTheBlade()
        {
            const int thin = 4;
            DroneSpec spec = RepositoryDrone.Spec();
            StemHit first = Weeds(spec, true, -1, thin, 1);
            double force = first.Cut / first.Diameter;
            var load = new Load { Edge = force, At = first.Radius, From = first.Radius, Time = first.Diameter / (first.Speed * first.Radius) };
            double share = StationShare(load, thin, first.Strength, true), steady = StationShare(load, thin, first.Strength, false);
            TestContext.Out.WriteLine($"step {first.Step}: a {first.Diameter * 1e3:F2} mm stem at {first.Radius * 1e3:F1} mm, {first.Cut * 1e3:F1} mJ, {force:F1} N for {load.Time * 1e6:F1} µs: "
                + $"{share:F5} of station {thin}'s strength, {steady:F5} steady");
            StemHit holds = Weeds(spec, true, first.Blade, thin, Math.Sqrt(share / 0.98), first.Step), breaks = Weeds(spec, true, first.Blade, thin, Math.Sqrt(share / 1.02), first.Step);
            StemHit wrong = Weeds(spec, false, first.Blade, thin, Math.Sqrt(share / 0.98), first.Step);
            Clauses.All(c =>
            {
                c.That((holds.Diameter, holds.Radius, holds.Cut), Is.EqualTo((first.Diameter, first.Radius, first.Cut)), "the same stem");
                c.That(holds.Tip, Is.EqualTo(1.0), "at 0.98 of its strength the blade holds");
                c.That(breaks.Tip, Is.EqualTo(spec.Blade.Stations[thin]), "at 1.02 it breaks there");
                c.That(wrong.Tip, Is.EqualTo(spec.Blade.Stations[thin]), "the known-wrong breaks it at 0.98");
            });
        }

        struct StemHit
        {
            public int Step, Blade;
            public double Diameter, Radius, Cut, Speed, Strength, Tip;
        }

        // fl's disc sunk at 1 m/s into the farm's densest tall weeds until step until (the first step that cuts one whole stem on a blade
        // when −1), blade's station thin at chord share chi: that blade's last stem and its tip after it.
        static StemHit Weeds(DroneSpec spec, bool reach, int blade, int thin, double chi, int until = 0)
        {
            double ground = StemScenarios.Ground(StemScenarios.Dense);
            Double3 start = new Double3(StemScenarios.Dense.X, ground + 1.6, StemScenarios.Dense.Z);
            FlightSetup setup = StrikeScenarios.Setup(spec, start, Quat.Identity, null, world: new FlightWorld(SlopeScenarios.Farmland()), table: SoilScenarios.Table());
            setup.Contacts.StrikeReach = reach;
            var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(spec));
            DamagedRotor rotor = rig.Core.Propulsion.Rotor(fl);
            if (blade >= 0) rotor.Blade(blade).ChordShare[thin] = chi;
            for (int k = 1; k <= (until > 0 ? until : 1500); k++)
            {
                double speed = 0;
                rig.Step(start - Up * (0.001 * k), Up * -1);
                speed = rig.SpeedBefore[fl];
                if (until > 0 && k < until) continue;
                for (int b = 0; b < 3; b++)
                {
                    BladeStrike s = rig.Now.BladeStrikes[BladeStrikes.Slot(fl, b)];
                    if (s.Kind != StrikeKind.Stem || until > 0 && b != blade) continue;
                    return new StemHit { Step = k, Blade = b, Diameter = s.Diameter, Radius = s.Radius, Cut = s.CutEnergy, Speed = speed, Strength = rig.Core.Strikes.Strength(fl, b), Tip = rotor.Blade(b).TipRadius };
                }
            }
            throw new InvalidOperationException("no stem was cut");
        }

        static double StationShare(Load l, int k, double strength, bool reach)
        {
            PropBlade b = Blade;
            double arm = l.At - b.Stations[k] * R, edge = 0.7 * b.FlexuralStrength * b.Thickness[k] * b.Chord[k] * b.Chord[k] / 6;
            return l.Edge * (reach ? Reach(l, k, true) : arm) / (edge * strength * (reach ? Rate(l.Time) : 1));
        }

        // The header's entry 52 carries the switch and the law's values.
        [Test]
        public void TheHeaderCarriesTheReach()
        {
            FlightSetup setup = StrikeScenarios.Setup(RepositoryDrone.Spec(), StrikeScenarios.Sky, Quat.Identity, null);
            var core = new FlightCore(setup);
            setup.Contacts.BladePoisson = 0.4;
            setup.Contacts.RateSlope = 0.1;
            setup.Contacts.RateCap = 1.5;
            foreach (bool on in new[] { true, false })
            {
                setup.Contacts.StrikeReach = on;
                ContactSpec read = LogHeader.Read(new System.IO.MemoryStream(LogHeader.For(setup, core).Encode())).Contacts;
                Assert.That((read.StrikeReach, read.BladePoisson, read.RateSlope, read.RateCap), Is.EqualTo((on, 0.4, 0.1, 1.5)));
            }
        }

        // A flight that breaks its blades on a masonry wall at 6 m/s replays headless bit for bit, and its steps allocate nothing (the second of
        // two flights: the first warms the code up).
        [Test]
        public void AFlightWithStrikesReplaysBitForBitAndAllocatesNothing()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightWorld Open() => new FlightWorld(new FloorWorld(0, "dry_crust", "masonry"));
            long bytes = 0;
            int broke = 0, struck = 0;
            var stream = new System.IO.MemoryStream();
            for (int round = 0; round < 2; round++)
            {
                FlightSetup setup = BreakScenarios.Setup(spec, 1);
                setup.World = Open();
                setup.RuntimeObjects = StrikeScenarios.One(new ShapeGeometry
                {
                    Kind = ShapeKind.Box, Center = new Double3(0, 2, 2.25), AxisX = new Double3(1, 0, 0), AxisY = Up, AxisZ = new Double3(0, 0, 1),
                    HalfExtents = new Double3(4, 2, 0.25), Material = 1,
                });
                setup.StartPosition = new Double3(0, 1.5, 0);
                setup.StartVelocity = new Double3(0, 0, 6);
                CrosswindScenario.InTheAir(setup);
                var core = new FlightCore(setup);
                stream = new System.IO.MemoryStream();
                LogHeader header = LogHeader.For(setup, core);
                header.WorldId = "wall";
                header.SetDrone(spec, spec.Nominal);
                var recorder = new FlightRecorder(stream, header, FlightRecorder.DefaultCapacity, ownsStream: false);
                bytes = broke = struck = 0;
                for (int k = 0; k < 1500; k++)
                {
                    StickSample stick = CrosswindScenario.ArmStick(core, k);
                    long before = AllocProbe.Before();
                    core.Advance(stick);
                    bytes += AllocProbe.After(before);
                    for (int i = 0; i < core.Events.Count; i++)
                    {
                        if (core.Events[i].Kind == EventKind.BladeStrike) struck++;
                        if (core.Events[i].Kind == EventKind.BladeDamaged && (StrikeMode)(core.Events[i].Index >> 4) == StrikeMode.Break) broke++;
                    }
                    recorder.RecordStep(core.State, stick, core.Trace, core.Events);
                }
                recorder.Close();
                Assert.That(recorder.Fault, Is.Null);
            }
            ContactScenarios.RepositoryMaterials(out ulong materials);
            ReplayResult replay = FlightReplay.Run(new System.IO.MemoryStream(stream.ToArray()), id => Open(), spec.ContentHash, null, SoilScenarios.Table().Hash, materialsHash: materials);
            TestContext.Out.WriteLine($"{struck} strikes, {broke} breaks, {bytes} B; replay: {replay.Message}");
            Clauses.All(c =>
            {
                c.That(broke, Is.GreaterThan(0), "blades break");
                c.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
                c.That(replay.Steps, Is.EqualTo(1500), "every step");
                c.That(bytes, Is.Zero, "0 B a step" + AllocProbe.Report());
            });
        }

        static readonly PropBlade Blade = RepositoryDrone.Spec().Blade;

        /// <summary>A pass's load by hand: its forces edgewise and flatwise (N), where it acts and from where inward the stations bend (m),
        /// its time (s) and, where the blade's own dynamics or crush sets it, that force (N), for a slap whether it is the tip's crush, and
        /// for a crush its work (J).</summary>
        struct Load
        {
            public double Edge, Flat, At, From, Time, Force, Work;
            public bool Capped;
        }

        // The first hit of each whole blade in a kind's scenario (seed after seed for the stones), with its blade's drawn strength.
        static List<(PropStrikes.PassRecord, double)> Hits(string kind, bool reach)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            var hits = new List<(PropStrikes.PassRecord, double)>();
            Double3 face = StrikeScenarios.Sky + new Double3(0, 0, 1), top = StrikeScenarios.Sky + new Double3(0, -0.5, 0);
            Double3 middle = face + new Double3(0, 0, 0.5), half = new Double3(0.5, 0.5, 0.5);
            Quat level = StrikeScenarios.Heading(StrikeScenarios.LeadHeading), pitched = StrikeScenarios.Heading(0, 20 * StrikeScenarios.DegToRad);
            for (ulong seed = 1; seed <= (kind == "stone" ? 60UL : kind == "carve" || kind == "slap" ? 2UL : 1UL); seed++)
            {
                List<PropStrikes.PassRecord> passes;
                StrikeScenarios.Rig rig;
                switch (kind)
                {
                    case "crush": rig = Drive(spec, reach, StrikeScenarios.One(StrikeScenarios.Box("steel", middle, half)), face, South, level, 0.001, face.Y); break;
                    case "slap": // pitched 20° and 1 mm in; then 0.6° and 0.2 mm in within two steps, inside its flap (WallTests), where the slap crushes the blunt tip (1.4 kN)
                        rig = Drive(spec, reach, StrikeScenarios.One(StrikeScenarios.Box("steel", middle, half)), face, South, seed == 1 ? pitched : StrikeScenarios.Heading(0, 0.6 * StrikeScenarios.DegToRad),
                            seed == 1 ? 0.001 : 0.0002, face.Y, speed: seed == 1 ? 0.3 : 9.9);
                        break;
                    case "twig": rig = Crown(spec, reach); break;
                    case "stone": // odd seeds 4 mm in; even ones 20 mm in within two steps, where a stone's push is shorter than the wider section's crossing
                        rig = Drive(spec, reach, null, default, Up, Rolled(), seed % 2 == 1 ? 0.004 : 0.02, 0, SoilScenarios.Floor("dry_crust"), SoilScenarios.Table(), seed, seed % 2 == 1 ? 0.3 : 5);
                        break;
                    case "carve": // 4 mm in, its arcs shorter than a step; then 15 mm in within two steps, longer
                        rig = Drive(spec, reach, null, default, Up, Rolled(), seed == 1 ? 0.004 : 0.015, 0, SoilScenarios.Floor("dry_crust"), Stoneless(), seed, seed == 1 ? 0.3 : 5);
                        break;
                    default: rig = Rod(spec, reach); break;
                }
                passes = rig.Core.Strikes.Record;
                var met = new HashSet<int>();
                foreach (PropStrikes.PassRecord p in passes)
                {
                    if (p.Mode == StrikeMode.Glance && !p.Stone) continue;
                    if (!met.Add(p.Corner * 3 + p.Blade)) continue; // a struck blade is not whole
                    if (p.Stone != (kind == "stone")) continue;
                    hits.Add((p, rig.Core.Strikes.Strength(p.Corner, p.Blade)));
                }
            }
            return hits;
        }

        // surfaces.json's table with its dry soils' stones taken out.
        static SurfaceTable Stoneless()
        {
            SurfaceTable table = SoilScenarios.Table().Clone();
            for (int i = 0; i < table.Surfaces.Length; i++) table.Surfaces[i].Dry.StoneFraction = 0;
            return table;
        }

        static Quat Rolled()
        {
            double s = Math.Sin(15 * StrikeScenarios.DegToRad) * 0.7071067811865476, c = Math.Cos(15 * StrikeScenarios.DegToRad);
            return (StrikeScenarios.Heading(StrikeScenarios.LeadHeading) * new Quat(s, 0, s, c)).Normalized();
        }

        // StrikeScenarios.Into with the reach on or off: fl's disc from 10 mm short of a face to depth past it, then held 100 steps.
        static StrikeScenarios.Rig Drive(DroneSpec spec, bool reach, RuntimeObject[] objects, Double3 p, Double3 n, Quat attitude, double depth, double y,
            FlightWorld world = null, SurfaceTable table = null, ulong seed = 0x450F, double speed = 0.3, int hold = 100)
        {
            Double3 at = StrikeScenarios.RimInto(spec, attitude, fl, p, n, depth, y), start = at + n * 0.01;
            FlightSetup setup = StrikeScenarios.Setup(spec, start, attitude, objects, seed, true, world, table);
            setup.Contacts.StrikeReach = reach;
            setup.Contacts.StoneLaw = false; // the reach alone: a stone's own bounds are 1.9b's (StoneTests)
            var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(spec));
            rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            int steps = (int)Math.Ceiling(0.01 / speed * 1000);
            for (int k = 1; k <= steps; k++) rig.Step(start + (at - start) * (k / (double)steps), (at - start) * (1000.0 / steps));
            rig.Hold(at, hold);
            return rig;
        }

        // StrikeScenarios.HeadOn's rod, 12 mm of steel 40 mm inside fr's rim, with the reach on or off.
        static StrikeScenarios.Rig Rod(DroneSpec spec, bool reach)
        {
            Double3 origin = StrikeScenarios.Sky, rod = origin + spec.Motors[1].Position + new Double3(R - 0.040 + 0.006, 0, 0), start = origin + new Double3(-0.05, 0, 0);
            FlightSetup setup = StrikeScenarios.Setup(spec, start, Quat.Identity, StrikeScenarios.One(StrikeScenarios.Rod("steel", rod, 0.006, 0.3)));
            setup.Contacts.StrikeReach = reach;
            var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(spec));
            rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            rig.Step(origin, default);
            rig.Hold(origin, 8);
            return rig;
        }

        // fl's disc climbing 1.6 m along its axis at 4 m/s inside a crown's twig shell.
        static StrikeScenarios.Rig Crown(DroneSpec spec, bool reach)
        {
            Double3 start = StrikeScenarios.Sky;
            FlightSetup setup = StrikeScenarios.Setup(spec, start, Quat.Identity, StrikeScenarios.One(StrikeScenarios.Box("twig", start, new Double3(3, 3, 3))), table: SoilScenarios.Table());
            setup.Contacts.StrikeReach = reach;
            var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(spec));
            rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            for (int k = 1; k <= 400; k++) rig.Step(start + Up * (0.004 * k), Up * 4);
            return rig;
        }

        // The note's section 1.4: each kind's load and time from the pass's geometry and speeds.
        static Load Hand(string kind, in PropStrikes.PassRecord p, double strength, bool reach)
        {
            PropBlade b = Blade;
            double tip = p.TipBefore * R, crush = b.CrushStrength * strength;
            double Phi(double t) => reach ? Rate(t) : 1;
            int At(double r) => Math.Min(b.Stations.Length - 1, (int)((r / R - (b.Stations[0] - 0.5 * b.Span)) / b.Span));
            double Area(int k) => b.Fill[k] * b.Chord[k] * b.Thickness[k];
            switch (kind)
            {
                case "crush":
                {
                    // α/ω; the face's force σ_c·φ·A at the meeting radius, its friction edgewise (the disc is level: nothing flatwise); both to
                    // the share √(4/G) of the pass where that push has folded the blade (WallTests, from the pass's own growth G).
                    // A bite the blade can take in its own length raises no more than shortens it so, bite/(Σ dx/EA).
                    double t = Math.Acos(p.Radius / tip) / p.SpeedBefore, f = crush * Phi(t) * Area(At(p.Radius)), share = p.Growth > 4 ? Math.Sqrt(4 / p.Growth) : 1, give = 0;
                    for (int k = 0; k < b.Stations.Length; k++)
                        give += Math.Max(0, Math.Min((b.Stations[k] + 0.5 * b.Span) * R, p.Radius) - (b.Stations[k] - 0.5 * b.Span) * R) / (b.FlexuralModulus * Area(k));
                    f = Math.Min(f, (tip - p.Radius) / give);
                    (t, f) = (t * share, f * share);
                    double mu = Array.Find(ContactScenarios.RepositoryMaterials(out _), m => m.Name == "steel").KineticFriction;
                    // Its work: that strength over the blade's volume past the face, and the friction on the section under crush as the face
                    // runs from the tip to the meeting radius (w27-pilot-flight 1.9c), A·r·Δφ a station.
                    double volume = 0, rub = 0;
                    for (int k = 0; k < b.Stations.Length; k++)
                    {
                        double lo = Math.Max((b.Stations[k] - 0.5 * b.Span) * R, p.Radius), hi = Math.Min((b.Stations[k] + 0.5 * b.Span) * R, tip);
                        if (!(hi > lo)) continue;
                        volume += Area(k) * (hi - lo);
                        rub += Area(k) * 0.5 * (lo + hi) * (Math.Acos(p.Radius / hi) - Math.Acos(p.Radius / lo));
                    }
                    return new Load { Edge = mu * f, At = p.Radius, From = p.Radius, Time = t, Force = f, Work = crush * Phi(t) * (volume + mu * rub) };
                }
                case "slap":
                {
                    // A quarter of the tip's flap period at its speed, √(ω₀² + (K_s − 1)·Ω²); the force the tip's modal impact at its flatwise
                    // speed, u·√(k_f·m_tip) = u·(I_b/R²)·√(…), at most the tip's crush over 1 mm of span at that time's strength.
                    double w0 = 2 * Math.PI * 150, flap = Math.Sqrt(w0 * w0 + 0.193 * p.SpeedBefore * p.SpeedBefore), t = Math.PI / (2 * flap);
                    double modal = p.SpeedIn / p.Tilt * b.BladeInertia(R) / (R * R) * flap, cap = crush * Phi(t) * b.Chord[At(tip)] * 0.001;
                    return new Load { Flat = Math.Min(modal, cap), At = tip, From = tip, Time = t, Force = Math.Min(modal, cap), Capped = cap < modal };
                }
                case "rod":
                {
                    // The chord's crossing at the blade's speed into it; the rod's width crushed through the thickness.
                    double rc = 0.5 * (p.Radius + p.Exit), t = b.Chord[At(rc)] / p.SpeedIn, f = crush * Phi(t) * b.Thickness[At(rc)] * (p.Exit - p.Radius);
                    return new Load { Edge = f, At = rc, From = p.Radius, Time = t, Force = f };
                }
                case "carve":
                    // Its whole arc over ω.
                    return new Load { Edge = p.PeakForce, At = 0.5 * (p.Radius + tip), From = p.Radius, Time = 2 * Math.Acos(p.Radius / tip) / p.SpeedBefore };
                case "stone":
                {
                    // m·u/F at the crush F = σ_c·φ·t·w (φ at the static crush's time, the section's shear time at least); a slow blade's stone
                    // bounces in half a period of the contact, π·√(m/(E·w)).
                    int k = At(p.Radius);
                    double w = p.Exit, m = 2650 * Math.PI * w * w * w / 6, slow = crush * b.Thickness[k] * w, bounce = p.SpeedIn * Math.Sqrt(b.FlexuralModulus * w * m);
                    double f = slow * Phi(Math.Max(m * p.SpeedIn / slow, b.Chord[k] / Shear));
                    return bounce < f
                        ? new Load { Edge = bounce, At = p.Radius, From = p.Radius, Time = Math.PI * Math.Sqrt(m / (b.FlexuralModulus * w)), Force = bounce }
                        : new Load { Edge = f, At = p.Radius, From = p.Radius, Time = m * p.SpeedIn / f, Force = f };
                }
                default: // a twig: its diameter over the blade's speed
                    return new Load { Edge = p.PeakForce, At = p.Radius, From = p.Radius, Time = p.Exit / p.SpeedIn };
            }
        }

        // The hand's constants (w27_strikes.py): the section's form 0.7, ν 0.35, 0.11 a decade over ISO 178's 1 % a minute, at most twice.
        static double Shear => Math.Sqrt(Blade.FlexuralModulus / 2.7 / Blade.Density);

        static double Rate(double time) => Math.Max(1, Math.Min(2, 1 + 0.11 * Math.Log10(Blade.FlexuralStrength / Blade.FlexuralModulus / time / (0.01 / 60))));

        // The hand's reach(), and the arm it leaves station k: min(x, ℓ), ℓ = √(2a/π)·τ/√max(τ, c/c_s) at the struck station, times Z_k/Z_s.
        static double Reach(Load l, int k, bool edge)
        {
            PropBlade b = Blade;
            int s = Math.Min(b.Stations.Length - 1, (int)((l.At / R - (b.Stations[0] - 0.5 * b.Span)) / b.Span));
            double Stiff(int i) => 0.7 * b.FlexuralModulus * (edge ? b.Thickness[i] * Math.Pow(b.Chord[i], 3) : b.Chord[i] * Math.Pow(b.Thickness[i], 3)) / 12;
            double Line(int i) => b.Density * b.Fill[i] * b.Chord[i] * b.Thickness[i];
            double Wave(int i) => Math.Pow(Stiff(i), 0.375) * Math.Pow(Line(i), 0.125);
            double a = Math.Sqrt(Stiff(s) / Line(s)), cross = (edge ? b.Chord[s] : b.Thickness[s]) / Shear;
            return Math.Min(l.At - b.Stations[k] * R, Math.Sqrt(2 * a / Math.PI) * l.Time / Math.Sqrt(Math.Max(l.Time, cross)) * Wave(k) / Wave(s));
        }

        // The hand's breaks(): the first station inward whose moment passes its strength, and its share; else −1 and the largest share.
        static (int, double) Judge(Load l, double strength, double tip, bool reach)
        {
            PropBlade b = Blade;
            double phi = reach ? Rate(l.Time) : 1, most = 0;
            double Arm(int k, bool edge) => reach ? Reach(l, k, edge) : l.At - b.Stations[k] * R;
            for (int k = b.Stations.Length - 1; k >= 0; k--)
            {
                if (!(b.Stations[k] * R < l.From) || !(b.Stations[k] < tip)) continue;
                double edge = 0.7 * b.FlexuralStrength * b.Thickness[k] * b.Chord[k] * b.Chord[k] / 6, flat = 0.7 * b.FlexuralStrength * b.Chord[k] * b.Thickness[k] * b.Thickness[k] / 6;
                double share = Math.Max(l.Edge * Arm(k, true) / edge, l.Flat * Arm(k, false) / flat) / (strength * phi);
                if (share > 1) return (k, share);
                most = Math.Max(most, share);
            }
            return (-1, most);
        }
    }
}
