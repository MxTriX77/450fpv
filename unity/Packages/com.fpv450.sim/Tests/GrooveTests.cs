using System;
using System.Collections.Generic;
using System.Linq;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // The groove a turning rotor carves in soil (w27-pilot-flight 1.6d, docs/reviews/w27-grinding.md design G2): the drone on a test
    // stand (StrikeScenarios.Rig) tipped 90° onto its left side, fl's disc upright over dry crust, moved by a script with its rotor
    // held at the 1.7 kg hover's 7,768 rpm, so each pass's soil and work are read alone. The literals are the hand's
    // (tools/flightbench/handcalc/w27_grinding.py, section 4b, on the three-blade sheet): a millimetre of sink, a millimetre of slide
    // and the whole segment 20 mm deep; the works are q = c·N_c (102.8 kPa) and ρ (1,450 kg/m³) on its own sums (groove_sums, segment).
    // Every test here flies the soil without its stones: they are another law (Stone), and at the table's 1 % they snap a blade
    // before the groove can be read. The known-wrong, model 128's carve (ContactSpec.Groove off), takes the whole segment every pass.
    public sealed class GrooveTests
    {
        const int fl = 3;
        const double Hover = 7768 * 2 * Math.PI / 60;

        // Per millimetre at 20 mm: the soil, cm³, its crush and its fling, J; then the whole segment's.
        const double Sink = 0.462, SinkCrush = 0.0475, SinkFling = 5.61, Slide = 0.0581, SlideFling = 0.739;
        const double Whole = 5.71, WholeCrush = 0.588, WholeFling = 78.0;

        static readonly Double3 Up = new Double3(0, 1, 0), Down = new Double3(0, -1, 0), AlongTheFace = new Double3(0, 0, 1), AlongTheAxis = new Double3(1, 0, 0);
        static readonly Quat OnItsSide = new Quat(0, 0, Math.Sqrt(0.5), Math.Sqrt(0.5)); // body up along world −x: the disc upright

        static SurfaceTable Table(bool stones)
        {
            SurfaceTable table = SoilScenarios.Table().Clone();
            for (int i = 0; i < table.Surfaces.Length && !stones; i++) table.Surfaces[i].Dry.StoneFraction = 0;
            return table;
        }

        sealed class Stand
        {
            public readonly StrikeScenarios.Rig Rig;
            readonly DroneSpec _spec = RepositoryDrone.Spec();
            Double3 _at;

            /// <summary>fl's rim depth (m) past the face; the soil's strength the table's own unless drawn, its stones out unless
            /// stones, its ESCs the pilot's unless unprotected (model 124's).</summary>
            public Stand(double depth, bool groove = true, bool drawn = false, ulong seed = 1, bool stones = false, bool unprotected = false)
            {
                SurfaceTable table = Table(stones);
                _at = StrikeScenarios.RimInto(_spec, OnItsSide, fl, default, Up, depth, 0);
                FlightSetup setup = StrikeScenarios.Setup(_spec, _at, OnItsSide, null, seed, true, SoilScenarios.Floor("dry_crust"), table);
                setup.Contacts.Groove = groove;
                if (!drawn) setup.Contacts.SoilCohesionSigma = 0;
                if (unprotected) GoldenFlights.WithModel124sEsc(setup);
                Rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(_spec));
                Rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            }

            /// <summary>fl's blades' material left, mm³.</summary>
            public double BladeVolume()
            {
                double sum = 0;
                for (int b = 0; b < _spec.Props.Blades; b++)
                    sum += GrindScenarios.BladeMass(_spec.Blade, Rig.Core.Propulsion.Rotor(fl).Blade(b), _spec.Props.Diameter / 2);
                return sum / _spec.Blade.Density * 1e9;
            }

            /// <summary>fl's passes as the body moves by d (m) at 0.1 m/s.</summary>
            public List<PropStrikes.PassRecord> Move(Double3 d)
            {
                int steps = (int)Math.Round(d.Length() / 1e-4);
                var passes = new List<PropStrikes.PassRecord>();
                for (int k = 0; k < steps; k++) passes.AddRange(Step(d * (1.0 / steps), d * (1000.0 / steps)));
                return passes;
            }

            /// <summary>The body put d (m) away at once, then held.</summary>
            public List<PropStrikes.PassRecord> Put(Double3 d, int steps)
            {
                _at = _at + d;
                return Hold(steps);
            }

            public List<PropStrikes.PassRecord> Hold(int steps)
            {
                var passes = new List<PropStrikes.PassRecord>();
                for (int k = 0; k < steps; k++) passes.AddRange(Step(default, default));
                return passes;
            }

            /// <summary>The drone turned about fl's hub by angle (rad) about a world axis at 1 rad/s.</summary>
            public List<PropStrikes.PassRecord> Turn(Double3 axis, double angle)
            {
                var passes = new List<PropStrikes.PassRecord>();
                int steps = (int)Math.Round(Math.Abs(angle) * 1000);
                double s = Math.Sin(angle / steps / 2), c = Math.Cos(angle / steps / 2);
                for (int k = 0; k < steps; k++)
                {
                    Quat was = Rig.Attitude, now = (new Quat(axis.X * s, axis.Y * s, axis.Z * s, c) * was).Normalized();
                    Double3 hub = _spec.Motors[fl].Position;
                    Rig.Attitude = now;
                    passes.AddRange(Step(was.Rotate(hub) - now.Rotate(hub), default));
                }
                return passes;
            }

            List<PropStrikes.PassRecord> Step(Double3 d, Double3 v)
            {
                _at = _at + d;
                Rig.Now.RotorSpeed[fl] = Hover;
                Rig.Core.Strikes.Record.Clear();
                Rig.Step(_at, v);
                return Rig.Core.Strikes.Record.FindAll(r => r.Corner == fl && !r.Grind);
            }
        }

        static double Soil(List<PropStrikes.PassRecord> passes) => passes.Sum(r => r.Volume) * 1e6;

        static (double Soil, double Crush, double Fling) Sum(List<PropStrikes.PassRecord> passes)
        {
            (double soil, double crush, double fling) = (0, 0, 0);
            foreach (PropStrikes.PassRecord r in passes)
            {
                soil += r.Volume * 1e6;
                crush += r.Work - r.Fling;
                fling += r.Fling;
            }
            TestContext.Out.WriteLine($"{passes.Count} passes: {soil:F4} cm³, {crush:F4} J of crush, {fling:F3} J of fling");
            return (soil, crush, fling);
        }

        // The rotor's own slot: once it has cut to its depth, more passes there, and a trip out of it and back, meet no soil. The
        // known-wrong cuts the whole segment again every pass and stops the rotor each time.
        [Test]
        public void ASecondPassInPlaceTakesNoWork()
        {
            var stand = new Stand(-0.001);
            stand.Move(Down * 0.021);
            stand.Hold(10); // the last of the sink
            int held = stand.Hold(200).Count, back = 0;
            back += stand.Move(Up * 0.01).Count;
            back += stand.Move(Down * 0.01).Count;
            back += stand.Hold(10).Count;
            var wrong = new Stand(0.02, groove: false);
            List<PropStrikes.PassRecord> every = wrong.Hold(200).FindAll(r => r.Fling > 0);
            TestContext.Out.WriteLine($"in its slot {held} passes with work in 0.2 s, out 10 mm and back {back}; the known-wrong {every.Count}, "
                + $"{every.Average(r => r.Work):F1} J each");
            Clauses.All(c =>
            {
                c.That(held, Is.EqualTo(0), "0.2 s in its own slot");
                c.That(back, Is.EqualTo(0), "out of it and back");
                c.That(every.Count, Is.GreaterThan(20), "the known-wrong carves on");
                c.That(every.TrueForAll(r => r.Jammed), Is.True, "and stops the rotor every pass");
                c.That(every.Average(r => r.Fling), Is.EqualTo(WholeFling).Within(5).Percent, "with the whole segment's fling, J");
            });
        }

        // A disc sinking from 15 to 25 mm pays per millimetre what the hand gives at 20 mm (its mean over them is within 0.4 % of it), and
        // its blades wear by that work: Archard's k·s/H_b = 3e-3 × 0.20 / 165 MPa = 3.64e-3 mm³ a joule, 0.0206 mm³ a millimetre.
        [Test]
        public void ASinkingDiscPaysForTheSoilItBringsIn()
        {
            var stand = new Stand(-0.001);
            stand.Move(Down * 0.016);
            double before = stand.BladeVolume();
            (double soil, double crush, double fling) = Sum(stand.Move(Down * 0.01));
            double worn = before - stand.BladeVolume();
            TestContext.Out.WriteLine($"{worn:F4} mm³ off the blades");
            Clauses.All(c =>
            {
                c.That(worn / 10, Is.EqualTo(0.0206).Within(5).Percent, "the blades' wear, mm³ a millimetre");
                c.That(soil / 10, Is.EqualTo(Sink).Within(5).Percent, "cm³ a millimetre");
                c.That(crush / 10, Is.EqualTo(SinkCrush).Within(5).Percent, "its crush, J a millimetre");
                c.That(fling / 10, Is.EqualTo(SinkFling).Within(5).Percent, "its fling, J a millimetre");
            });
        }

        // Sliding along the face at one depth cuts the kerf's depth alone; the way back is cut already, and past the start it cuts again.
        [Test]
        public void ASlidingDiscPaysItsKerf()
        {
            var stand = new Stand(-0.001);
            stand.Move(Down * 0.021);
            stand.Hold(10);
            (double soil, double crush, double fling) = Sum(stand.Move(AlongTheFace * 0.02));
            stand.Hold(10);
            int back = stand.Move(AlongTheFace * -0.02).Count;
            stand.Hold(10);
            double past = Soil(stand.Move(AlongTheFace * -0.02));
            Clauses.All(c =>
            {
                c.That(past / 20, Is.EqualTo(Slide).Within(5).Percent, "cm³ a millimetre past the start, the other way");
                c.That(soil / 20, Is.EqualTo(Slide).Within(5).Percent, "cm³ a millimetre");
                c.That(fling / 20, Is.EqualTo(SlideFling).Within(5).Percent, "its fling, J a millimetre");
                c.That(back, Is.EqualTo(0), "the way back");
            });
        }

        // A disc put 20 mm deep in uncut soil, out of its slot along its axis, or 0.3 m along the face, meets the whole segment.
        [Test]
        public void OutOfItsSlotAPassPaysTheWholeSegment()
        {
            var stand = new Stand(0.02);
            var firsts = new List<PropStrikes.PassRecord>();
            foreach (Double3 d in new[] { default(Double3), AlongTheAxis * 0.015, AlongTheFace * 0.3 })
            {
                PropStrikes.PassRecord first = stand.Put(d, 12)[0];
                TestContext.Out.WriteLine($"put ({d.X}, {d.Y}, {d.Z}) m away: " + StrikeScenarios.Line(first) + $", {first.Volume * 1e6:F3} cm³");
                firsts.Add(first);
            }
            Clauses.All(c =>
            {
                foreach (PropStrikes.PassRecord r in firsts)
                {
                    c.That(r.Volume * 1e6, Is.EqualTo(Whole).Within(5).Percent, "cm³, and so " + WholeCrush + " J of crush");
                    c.That(r.Fling, Is.EqualTo(WholeFling).Within(5).Percent, "its fling, J");
                    c.That(r.Jammed, Is.True, "the rotor's 26.5 J stop in it");
                }
            });
        }

        // A disc that turns out of its slot, about its hub at 1 rad/s and 20 mm deep, pays for the soil its flat is swept into, a little
        // every pass: over 0.1 rad, rolled over the face (about the face's direction) 0.1·∫y dA = 0.1·(2/3)·(R² − r_m²)^1.5 = 21.3 cm³,
        // and turned about the meeting direction 0.1·∫|x| dA = 0.1·(R²(R − r_m) − (R³ − r_m³)/3) = 4.8 cm³ (derived). Design G2 as
        // written reads the hub's travel alone and opens a new groove past h_c/R (1.4° here) of tilt: 34 cm³ in lumps of a whole segment
        // that stopped this rotor 6 times, for either turn.
        [Test]
        public void ATurningDiscPaysAsItLeavesItsSlot()
        {
            double Roll(Double3 axis)
            {
                var stand = new Stand(-0.001);
                stand.Move(Down * 0.021);
                stand.Hold(10);
                List<PropStrikes.PassRecord> passes = stand.Turn(axis, 0.1);
                Assert.That(passes.Exists(r => r.Jammed), Is.False, "no pass stops the rotor");
                return Sum(passes).Soil;
            }
            double rolled = Roll(AlongTheFace), turned = Roll(Up);
            Clauses.All(c =>
            {
                c.That(rolled, Is.EqualTo(21.3).Within(5).Percent, "rolled over the face, cm³");
                c.That(turned, Is.EqualTo(4.81).Within(5).Percent, "turned about the meeting direction, cm³");
            });
        }

        // A disc rocked in its slot, about its hub at 1 rad/s and 20 mm deep, pays for the wedges its first cycle cuts and then meets no
        // soil: every point it passes it has passed before (by geometry 0). What is left is where the last pass of a swing falls, up to
        // a step or so of the turn short of its end: 0.0015 rad of the roll's 213 cm³ a radian, 0.3 cm³. A frame that forgot the
        // slot's walls as it moved on charged every swing again, 7 cm³ at ±0.02 rad and 20 cm³ at ±0.05.
        [Test]
        public void ADiscRockedInItsSlotCutsItOnce()
        {
            Clauses.All(c =>
            {
                foreach ((string name, Double3 axis) in new[] { ("rolled over the face", AlongTheFace), ("turned about the meeting direction", Up) })
                    foreach (double swing in new[] { 0.02, 0.05 })
                    {
                        var stand = new Stand(-0.001);
                        stand.Move(Down * 0.021);
                        stand.Hold(10);
                        double first = 0, later = 0;
                        for (int cycle = 0; cycle < 4; cycle++)
                            foreach (double a in new[] { swing, -2 * swing, swing })
                            {
                                double soil = Soil(stand.Turn(axis, a));
                                if (cycle == 0) first += soil;
                                else later = Math.Max(later, soil);
                            }
                        TestContext.Out.WriteLine($"{name} ±{swing} rad: {first:F2} cm³ in the first cycle, at most {later:F3} a swing in the next three");
                        c.That(later, Is.LessThan(0.3), $"{name} ±{swing} rad, cm³ a swing once cut");
                    }
            });
        }

        // What is cut stays cut through a tilt: 50 mm along the face, a tilt past the frame's limit and back, and the way back is free.
        [Test]
        public void ATiltKeepsTheSlideItCut()
        {
            var stand = new Stand(-0.001);
            stand.Move(Down * 0.021);
            stand.Hold(10);
            double out50 = Soil(stand.Move(AlongTheFace * 0.05));
            stand.Hold(10);
            double tilt = Soil(stand.Turn(Up, 0.02)) + Soil(stand.Turn(Up, -0.02)), back = Soil(stand.Move(AlongTheFace * -0.05));
            TestContext.Out.WriteLine($"50 mm out {out50:F3} cm³, the tilt and back {tilt:F3}, 50 mm back {back:F4}");
            Assert.That(back, Is.LessThan(0.02 * out50), "the way back, cm³");
        }

        // The frame follows a disc that has rolled over: rolled 45° in its slot, then moved 1 mm along its own axis, away from what the roll
        // cut, it pays its flat's area past the chord, d·A (derived). A frame that stayed upright would read cos 45° of it.
        [Test]
        public void ARolledDiscPaysItsFlatAlongItsOwnAxis()
        {
            const double roll = -Math.PI / 4, d = 0.001;
            var stand = new Stand(-0.001);
            stand.Move(Down * 0.061);
            stand.Hold(10);
            stand.Turn(AlongTheFace, roll);
            stand.Hold(20);
            List<PropStrikes.PassRecord> passes = stand.Move(stand.Rig.Attitude.Rotate(Up) * d);
            passes.AddRange(stand.Hold(10));
            double area = passes.Average(r => 0.127 * 0.127 * Math.Acos(r.Radius / 0.127) - r.Radius * Math.Sqrt(0.127 * 0.127 - r.Radius * r.Radius));
            TestContext.Out.WriteLine($"{Soil(passes):F3} cm³ over {d * 1e3} mm of a flat of {area * 1e4:F2} cm²: {area * d * 1e6:F3} by hand");
            Assert.That(Soil(passes), Is.EqualTo(area * d * 1e6).Within(5).Percent, "cm³");
        }

        // The sink is read at the blade's tip: one blade cut back to 0.92 R cuts nothing in the slot the two whole ones keep deeper, and
        // they still cut the whole kerf between them, 0.462 cm³ a millimetre at 20 mm.
        [Test]
        public void AShortenedBladeCutsNothingInTheOthersSlot()
        {
            var stand = new Stand(-0.001);
            stand.Rig.Core.Propulsion.Rotor(fl).Blade(1).Trim(0.92);
            stand.Move(Down * 0.016);
            List<PropStrikes.PassRecord> passes = stand.Move(Down * 0.01);
            double soil = Sum(passes).Soil, shorter = Soil(passes.FindAll(r => r.Blade == 1));
            Clauses.All(c =>
            {
                c.That(shorter, Is.LessThan(1e-9), "the shortened blade's soil, cm³");
                c.That(soil / 10, Is.EqualTo(Sink).Within(5).Percent, "the rotor's, cm³ a millimetre");
            });
        }

        // The stones a pass is expected to meet are the soil's own share of what it carves, not of the whole segment: λ = f_s·(h + w)·
        // (A + w·path/2)/(πw³/6) (p7f-damage 1.3) times the carved share V/(h·A), h the centroid's frontal height and A the segment.
        // Read up to the first stone each seed meets, whose damage changes the blade.
        [Test]
        public void ItsPassesMeetTheStonesOfTheSoilTheyCarve()
        {
            PropBlade b = RepositoryDrone.Spec().Blade;
            SoilSet soil = Array.Find(SoilScenarios.Table().Surfaces, x => x.Name == "dry_crust").Dry;
            const double R = 0.127;
            double worst = 0, w = soil.StoneDiameter, share = 1;
            int read = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var stand = new Stand(-0.001, seed: seed, stones: true);
                foreach (PropStrikes.PassRecord r in stand.Move(Down * 0.021))
                {
                    if (r.Stone) break;
                    double a = Math.Acos(r.Radius / R), area = R * R * (a - Math.Sin(a) * Math.Cos(a)), rc = 0.5 * (r.Radius + R);
                    if (!(area > 0)) continue;
                    int k = (int)((rc / R - (b.Stations[0] - 0.5 * b.Span)) / b.Span);
                    double h = b.Chord[k] * Math.Sin(b.SectionAngle[k]) + b.Thickness[k] * Math.Cos(b.SectionAngle[k]);
                    double odds = soil.StoneFraction * (h + w) * (area + 0.5 * w * rc * 2 * a) / (Math.PI * w * w * w / 6) * r.Volume / (h * area);
                    worst = Math.Max(worst, Math.Abs(r.Stones / odds - 1));
                    share = Math.Min(share, r.Volume / (h * area));
                    read++;
                }
            }
            TestContext.Out.WriteLine($"{read} passes before each seed's first stone, the odds within {worst * 100:F2} %; a pass carves down to {share * 100:F0} % of the segment");
            Clauses.All(c =>
            {
                c.That(read, Is.GreaterThan(60), "passes read");
                c.That(share, Is.LessThan(0.2), "some deep enough that the segment is five times what they carve");
                c.That(worst, Is.LessThan(0.02), "off the soil's own odds");
            });
        }

        // A milling rotor's step allocates nothing: the contacts' sense, the strikes and their trace over sinks, slides, tilts and new grooves,
        // counted after a first round of them.
        [Test]
        public void MillingAllocatesNothing()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            Double3 at = StrikeScenarios.RimInto(spec, OnItsSide, fl, default, Up, 0, 0);
            var core = new FlightCore(StrikeScenarios.Setup(spec, at, OnItsSide, null, 1, true, SoilScenarios.Floor("dry_crust"), Table(false)));
            var events = new StepEvents(StepEvents.ForContacts(core.Contacts.ShapeCount));
            FlightState now = core.State;
            StepTrace trace = default;
            long bytes = 0, passes = 0;
            int grooves = 0;
            double strength = 0;
            for (int k = 0; k < 3000; k++)
            {
                // Down 20 mm in 0.2 s, along the face at 0.3 m/s rocking ±0.015 rad, out at 1.2 s; the second round 2 m on.
                double t = k % 1500 / 1000.0, half = 0.0075 * Math.Sin(20 * t);
                FlightState was = now;
                now.RotorSpeed[fl] = Hover;
                now.RotorAngle[fl] = (was.RotorAngle[fl] + Hover * FlightCore.Dt) % (2 * Math.PI);
                now.BladeStrikes = default;
                now.Position = at + Down * (t > 1.2 ? 0 : 0.02 * Math.Min(1, 5 * t)) + AlongTheFace * (0.3 * t + 2 * (k / 1500));
                now.Attitude = (new Quat(0, Math.Sin(half), 0, Math.Cos(half)) * OnItsSide).Normalized();
                now.Velocity = now.BodyRate = default;
                now.Step++;
                events.Clear();
                long before = AllocProbe.Before();
                Mill(core, was, ref now, events, ref trace);
                long grew = AllocProbe.After(before);
                if (k == 1499) passes = core.Strikes.Passes;
                if (k >= 1500) bytes += grew;
                if (k >= 1500 && trace.GrooveStrength[fl] != strength) grooves++;
                strength = trace.GrooveStrength[fl];
            }
            passes = core.Strikes.Passes - passes;
            TestContext.Out.WriteLine($"in the second round {passes} passes, {grooves} grooves opened, {bytes} B");
            Assert.That(passes, Is.GreaterThan(200), "it mills");
            Assert.That(grooves, Is.GreaterThan(0), "and opens a groove");
            Assert.That(bytes, Is.Zero, "0 B a step" + AllocProbe.Report());
        }

        // A flight that cuts grooves replays headless bit for bit, and its steps allocate nothing: the pilot's upturned drone on the dirt
        // track (HeatScenarios.UpsideSetup), the stick up at 2 s.
        [Test]
        public void AGroovedFlightReplaysBitForBitAndAllocatesNothing()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = HeatScenarios.UpsideSetup(spec);
            var core = new FlightCore(setup);
            var stream = new System.IO.MemoryStream();
            LogHeader header = LogHeader.For(setup, core);
            header.WorldId = "track";
            header.SetDrone(spec, spec.Nominal);
            var recorder = new FlightRecorder(stream, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            long bytes = 0;
            int grooved = 0;
            double deepest = 0;
            for (int k = 0; k < 5000; k++)
            {
                var stick = new Control.StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = k >= 8, Throttle = k < 2000 ? 0 : 0.6 };
                long before = AllocProbe.Before();
                core.Advance(stick);
                if (k >= 2100) bytes += AllocProbe.After(before);
                double depth = 0;
                for (int c = 0; c < 4; c++) depth = Math.Max(depth, core.Trace.GrooveDepth[c]);
                if (depth > 0) grooved++;
                deepest = Math.Max(deepest, depth);
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
            }
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            ContactScenarios.RepositoryMaterials(out ulong materials);
            ReplayResult replay = FlightReplay.Run(new System.IO.MemoryStream(stream.ToArray()), id => SoilScenarios.Floor("dirt_track"), spec.ContentHash, null,
                SoilScenarios.Table().Hash, materialsHash: materials);
            TestContext.Out.WriteLine($"a groove in {grooved} steps, {deepest * 1e3:F1} mm at the deepest; {core.Strikes.Passes} passes; {bytes} B; replay: {replay.Message}");
            Clauses.All(c =>
            {
                c.That(grooved, Is.GreaterThan(100), "steps with a groove");
                c.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
                c.That(replay.Steps, Is.EqualTo(5000), "every step");
                c.That(bytes, Is.Zero, "0 B a step" + AllocProbe.Report());
            });
        }

        static void Mill(FlightCore core, in FlightState was, ref FlightState now, StepEvents events, ref StepTrace trace)
        {
            core.Contacts.Sense(was, ref now, events);
            core.Strikes.Apply(was.RotorAngle, ref now, core.Body, events);
            core.Strikes.Trace(ref trace);
        }

        // A pass past the rotor's energy cuts its share of the soil and holds the blade; the crush left is paid by the next steps, and
        // then the rest is cut too: the next pass meets nothing. On model 124's ESC, which drives a held rotor at full current: the
        // pilot's gives it a start's 0.040 N·m (w27_grinding.py section 1), which cannot pay it, so there a jammed rotor stays held.
        [Test]
        public void AJammedPassLeavesTheRestToBePaid()
        {
            var stand = new Stand(0.02, unprotected: true);
            StrikeScenarios.Rig rig = stand.Rig;
            Double3 at = rig.Core.State.Position;
            for (int c = 0; c < 4; c++) rig.Now.RotorSpeed[c] = Hover / 16; // slow: the crush alone is more than it holds
            var passes = new List<PropStrikes.PassRecord>();
            for (int k = 0; k < 400; k++)
            {
                rig.Core.Strikes.Record.Clear();
                rig.Step(at, default);
                passes.AddRange(rig.Core.Strikes.Record.FindAll(r => r.Corner == fl));
            }
            PropStrikes.PassRecord jam = passes[0];
            double paid = passes.FindAll(r => r.Grind).Sum(r => r.Used), left = (jam.Work - jam.Fling) * (1 - jam.Used / jam.Work);
            TestContext.Out.WriteLine(StrikeScenarios.Line(jam) + $"; then {passes.Count - 1} steps pay {paid:F4} J of the {left:F4} J left; fl at {rig.Now.RotorSpeed[fl]:F0} rad/s after 0.4 s");
            Clauses.All(c =>
            {
                c.That(jam.Jammed, Is.True, "the first pass stops the rotor");
                c.That(passes.Skip(1).All(r => r.Grind), Is.True, "no later pass meets soil");
                c.That(paid, Is.EqualTo(left).Within(1).Percent, "the crush left is paid, J");
                c.That(rig.Now.RotorSpeed[fl], Is.GreaterThan(Hover / 2), "and the rotor spins up in its slot, rad/s");
            });
        }

        // The soil's strength where a groove opens (w27-grinding section 7): the table's cohesion × (1 + δ), nearly normal within ±30 %,
        // drawn once a groove from its own stream, the same for the same seed; it scales the crush and not the fling, and the step's
        // record carries it with the floor's depth.
        [Test]
        public void ItsSoilsStrengthIsDrawnOnceAGroove()
        {
            (List<double> Strengths, StepTrace Trace) Draw(ulong seed, int grooves)
            {
                var stand = new Stand(-0.001, drawn: true, seed: seed);
                var strengths = new List<double>();
                for (int g = 0; g < grooves; g++)
                {
                    stand.Put(AlongTheFace * 0.3, 0);
                    List<PropStrikes.PassRecord> passes = stand.Move(Down * 0.003);
                    foreach (PropStrikes.PassRecord r in passes)
                    {
                        Assert.That(r.Strength, Is.EqualTo(passes[0].Strength), "one draw a groove");
                        Assert.That(r.Work - r.Fling, Is.EqualTo(20000 * PropStrikes.BearingFactor * r.Strength * r.Volume).Within(1e-6).Percent, "the crush at it");
                    }
                    strengths.Add(passes[0].Strength);
                    if (g < grooves - 1) stand.Put(Up * 0.003, 0);
                }
                StepTrace trace = default;
                stand.Rig.Core.Strikes.Trace(ref trace);
                return (strengths, trace);
            }
            (List<double> one, StepTrace last) = Draw(1, 150);
            List<double> again = Draw(1, 10).Strengths, other = Draw(2, 10).Strengths;
            double mean = one.Average(), spread = Math.Sqrt(one.Average(x => (x - mean) * (x - mean)));
            TestContext.Out.WriteLine($"{one.Count} grooves: {one.Min():F3} to {one.Max():F3}, mean {mean:F3}, σ {spread:F3}; the last {last.GrooveDepth[fl] * 1e3:F2} mm deep at {last.GrooveStrength[fl]:F3}");
            Clauses.All(c =>
            {
                c.That(one.Min(), Is.AtLeast(0.7), "never under −30 %");
                c.That(one.Max(), Is.AtMost(1.3), "never over +30 %");
                c.That(mean, Is.EqualTo(1).Within(0.05), "about the table's (4 standard errors)");
                c.That(spread, Is.EqualTo(0.15).Within(0.035), "σ 15 % (4 standard errors)");
                c.That(again, Is.EqualTo(one.GetRange(0, 10)), "the same seed draws the same soil");
                c.That(other, Is.Not.EqualTo(again), "another seed another");
                c.That(last.GrooveStrength[fl], Is.EqualTo(one[149]), "the trace's strength");
                c.That(last.GrooveDepth[fl], Is.EqualTo(0.002).Within(0.0004), "the trace's depth, m (its last pass a few tenths of a millimetre short of the rim)");
            });
        }

        // The header's groove entry carries the switch and the spread; the record its two fields (FlightLogTests' coverage).
        [Test]
        public void TheHeaderCarriesTheGroove()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = StrikeScenarios.Setup(spec, StrikeScenarios.Sky, Quat.Identity, null, table: SoilScenarios.Table());
            var core = new FlightCore(setup);
            Assert.That(core.Random.Opened, Does.Contain("soil.cohesion"), "its stream");
            setup.Contacts.SoilCohesionSigma = 0.1;
            setup.Contacts.SoilCohesionBound = 0.2;
            foreach (bool on in new[] { true, false })
            {
                setup.Contacts.Groove = on;
                ContactSpec read = LogHeader.Read(new System.IO.MemoryStream(LogHeader.For(setup, core).Encode())).Contacts;
                Assert.That((read.Groove, read.SoilCohesionSigma, read.SoilCohesionBound), Is.EqualTo((on, 0.1, 0.2)));
            }
        }

        // The operating points (w27-grinding 2.3): fl's disc fed into dry crust at the hover's duty (GrindScenarios.TipIn), against the hand's
        // rotor on its way down (w27_grinding.py section 4b: J·dω/dt from the free rotor, its soil taken pass by pass, each pass's fling
        // paid at the speed it enters with, p7f-damage design 6). Held 20 mm deep it would turn 5,140 rpm on 54.7 A at 0.1 m/s and 2,860 on
        // 80.4 at 0.3; its inertia keeps it over that. The 10 % is a motor's drawn spread, not the law's error: seed 1's front left winds 106-
        // 108 mΩ against the table's 96, and 16 seeds lie −8.1 to +3.0 % off the hand in rpm and −2.3 to +7.4 % in current. A metre a second
        // no speed holds: the hand stops the rotor 34 mm deep with the soil taken evenly, by pass from 20 mm on by the first pass's phase,
        // here a pass's 2.6 mm bite sooner at most. The ESC's limit by speed cuts the hover's duty only under 2,240 rpm.
        [TestCase(0.1, 5376, 52.0)]
        [TestCase(0.3, 3759, 70.1)]
        [TestCase(1.0, 0, 0)]
        public void AMillingRotorTurnsAtTheHandsSpeed(double feed, double rpm, double amps)
        {
            Dig dig = Fed(feed, true, 0, 20);
            if (rpm > 0)
            {
                Assert.That(dig.Rpm[1], Is.EqualTo(rpm).Within(10).Percent, "rpm");
                Assert.That(dig.Amps[1], Is.EqualTo(amps).Within(10).Percent, "A");
            }
            else Assert.That(dig.Stopped, Is.InRange(20 - 2.6, 34), "the depth it stops at, mm: the hand's");
        }

        // A prop that digs in bogs down (prop-motor-damage's "Props that touch the ground bog down", as flown since the groove:
        // StrikeTests.PropsThatTouchTheGroundBogDown keeps the older carve's). At the hover's duty, fed at 0.1 m/s, fl turns 7,760 rpm on
        // 25.2 A free; by the hand (section 4b, its soil taken evenly) it is down to 6,557 rpm on 38.7 A 10 mm deep, 0.1 s in, 5,417 on
        // 51.6 at 20 mm, 0.2 s in, and 4,415 on 62.9 at 40 mm, 0.4 s in: 57 % of its speed on two and a half times its current, still turning. The known-wrong,
        // the older carve, has stopped it before 20 mm.
        [Test]
        public void APropThatDigsInBogsDown()
        {
            double[] rpm = { 7760, 6557, 5417, 4415 }, amps = { 25.2, 38.7, 51.6, 62.9 };
            Dig dig = Fed(0.1, true, 0, 10, 20, 40), wrong = Fed(0.1, false, 0, 10, 20, 40);
            Clauses.All(c =>
            {
                for (int k = 0; k < rpm.Length; k++)
                {
                    c.That(dig.Rpm[k], Is.EqualTo(rpm[k]).Within(10).Percent, $"rpm at the hand's point {k}");
                    c.That(dig.Amps[k], Is.EqualTo(amps[k]).Within(10).Percent, $"A at the hand's point {k}");
                    if (k == 0) continue;
                    c.That(dig.Rpm[k], Is.LessThan(dig.Rpm[k - 1]), "the deeper the slower");
                    c.That(dig.Amps[k], Is.GreaterThan(dig.Amps[k - 1]), "and the more current");
                }
                c.That(double.IsNaN(dig.Stopped), Is.True, "it still turns");
                c.That(wrong.Stopped, Is.LessThan(20), "the older carve stops it, mm deep");
            });
        }

        sealed class Dig
        {
            public double[] Rpm, Amps; // at each depth asked, over 13 steps about it (a turn or more, so a pass's dip averages out)
            public double Stopped = double.NaN; // the depth fl first stops at, mm
        }

        static Dig Fed(double feed, bool groove, params double[] depths)
        {
            var dig = new Dig { Rpm = new double[depths.Length], Amps = new double[depths.Length] };
            var n = new int[depths.Length];
            double end = depths[depths.Length - 1] / 1e3 / feed + 0.01;
            GrindScenarios.Run run = GrindScenarios.TipIn(RepositoryDrone.Spec(), "dry_crust", GrindScenarios.HoverDuty, feed, 1, Math.Max(end, 0.1), stones: false,
                edit: x => x.Contacts.Groove = groove, stepped: (core, s, t) =>
                {
                    if (t > 0 && s.RotorSpeed[fl] < 10 && double.IsNaN(dig.Stopped)) dig.Stopped = t * feed * 1e3;
                    for (int k = 0; k < depths.Length; k++)
                    {
                        // The free rotor over the 13 steps before the ground.
                        if (Math.Abs(t - (depths[k] > 0 ? depths[k] / 1e3 / feed : -0.007)) > 0.0065) continue;
                        dig.Rpm[k] += s.RotorSpeed[fl] * 30 / Math.PI;
                        dig.Amps[k] += Math.Sqrt(core.Propulsion.CurrentSquared(fl) / FlightCore.Dt);
                        n[k]++;
                    }
                });
            for (int k = 0; k < depths.Length; k++)
            {
                dig.Rpm[k] /= n[k];
                dig.Amps[k] /= n[k];
                TestContext.Out.WriteLine($"{feed} m/s{(groove ? "" : ", the older carve")}, {depths[k]} mm deep: {dig.Rpm[k]:F0} rpm, {dig.Amps[k]:F1} A");
            }
            TestContext.Out.WriteLine($"  {(double.IsNaN(dig.Stopped) ? "still turning" : $"stopped {dig.Stopped:F1} mm deep")}, {run.Jams[fl]} jams");
            return dig;
        }
    }
}
