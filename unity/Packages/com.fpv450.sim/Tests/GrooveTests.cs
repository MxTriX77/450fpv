using System;
using System.Collections.Generic;
using System.Linq;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // The groove a turning rotor carves in soil (w27-pilot-flight 1.6d, docs/reviews/w27-grinding.md design G2): the drone on a test
    // stand (StrikeScenarios.Rig) tipped 90° onto its left side, fl's disc upright over dry crust, moved by a script with its rotor
    // held at the 1.7 kg hover's 7,768 rpm, so each pass's soil and work are read alone. The literals are the hand's
    // (tools/flightbench/handcalc/w27_grinding.py, section 4b, on the three-blade sheet): a millimetre of sink and of slide 20 mm deep,
    // each bit of soil flung from the radius it is cut at (groove_sums), a first pass in uncut soil (cut) and the older carve's whole
    // segment (segment); the works are q = c·N_c (102.8 kPa) and ρ (1,450 kg/m³) on them. What the rotor remembers of its cut
    // (GrooveMemory) is held to a voxel soil in GrooveMemoryTests; here the law's passes are, on the rig.
    // Every test here flies the soil without its stones: they are another law (Stone), and at the table's 1 % they snap a blade
    // before the groove can be read. The known-wrong, model 130's carve (ContactSpec.Groove off), takes the whole segment every pass.
    public sealed class GrooveTests
    {
        const int fl = 3;
        const double Hover = 7768 * 2 * Math.PI / 60;

        // Per millimetre at 20 mm: the soil, cm³, its crush and its fling, J; then a first pass's in uncut soil, and the older carve's
        // every pass (the centroid station's height over the whole segment).
        const double Sink = 0.578, SinkCrush = 0.0595, SinkFling = 8.56, Slide = 0.0776, SlideFling = 1.160;
        const double First = 6.70, FirstCrush = 0.689, FirstFling = 89.8, WholeFling = 101.2;
        const double Inside = 0.0604; // of a millimetre of sink at 20 mm, the soil cut on the circles inside 0.92 R, cm³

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
            GrooveSoil _soil;
            double[] _height;
            double _root, _span, _tip;

            /// <summary>The voxels' soil and its ∫r²dV since the last Read, m³ and m⁵ (Refer).</summary>
            public double RefV, RefM;

            /// <summary>fl's rim depth (m) past the face; the soil's strength the table's own unless drawn, its stones out unless
            /// stones, its ESCs the pilot's unless unprotected (model 124's). skin: the face is a soil box's this thick (m), 5 m up.</summary>
            public Stand(double depth, bool groove = true, bool drawn = false, ulong seed = 1, bool stones = false, bool unprotected = false, double skin = 0)
            {
                SurfaceTable table = Table(stones);
                FlightWorld world = SoilScenarios.Floor("dry_crust");
                Double3 face = Up * (skin > 0 ? 5 : 0);
                RuntimeObject[] box = null;
                if (skin > 0)
                {
                    var ground = new GroundSample[1];
                    world.SampleGround(new[] { new XZ(0, 0) }, ground);
                    box = StrikeScenarios.One(new ShapeGeometry
                    {
                        Kind = ShapeKind.Box, Center = face - Up * (skin / 2), AxisX = new Double3(1, 0, 0), AxisY = Up, AxisZ = new Double3(0, 0, 1),
                        HalfExtents = new Double3(1, skin / 2, 1), Surface = ground[0].Surface,
                    });
                }
                _at = StrikeScenarios.RimInto(_spec, OnItsSide, fl, face, Up, depth, 0);
                FlightSetup setup = StrikeScenarios.Setup(_spec, _at, OnItsSide, box, seed, true, world, table);
                setup.Contacts.Groove = groove;
                if (!drawn) setup.Contacts.SoilCohesionSigma = 0;
                if (unprotected) GoldenFlights.WithModel124sEsc(setup);
                Rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(_spec));
                Rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            }

            /// <summary>From here on every step's pose is cut out of a voxel soil too (GrooveSoil), its box this far about fl's hub along
            /// the axis and the face and this deep, m.</summary>
            public void Refer(double axial, double depth, double along)
            {
                Double3 hub = _at + Rig.Attitude.Rotate(_spec.Motors[fl].Position);
                (_height, _root, _span, _tip) = GrooveSoil.Blade(_spec);
                _soil = new GrooveSoil(new Double3(hub.X - axial, -depth, hub.Z - along), new Double3(hub.X + axial, 0, hub.Z + along));
            }

            /// <summary>The passes' soil (cm³) and work (J) against the voxels' soil and the soil's law on it, q·V + ρ·ω²·∫r²dV at the held
            /// speed, since the last Read.</summary>
            public (double Soil, double Work, double RefSoil, double RefWork) Read(List<PropStrikes.PassRecord> passes, string what)
            {
                Assert.That(_soil.Clipped, Is.False, "the voxels' box held every pose");
                var x = (passes.Sum(r => r.Volume) * 1e6, passes.Sum(r => r.Work), RefV * 1e6, 20000 * PropStrikes.BearingFactor * RefV + 1450 * Hover * Hover * RefM);
                TestContext.Out.WriteLine($"{what,-28} {passes.Count,4} passes {x.Item1,8:F3} cm³ {x.Item2,9:F2} J | the voxels {x.Item3,8:F3} cm³ {x.Item4,9:F2} J");
                RefV = RefM = 0;
                return x;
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

            /// <summary>The drone turned about fl's hub by angle (rad) about a world axis at 1 rad/s, the hub moved by slip (m) over it.</summary>
            public List<PropStrikes.PassRecord> Turn(Double3 axis, double angle, Double3 slip = default)
            {
                var passes = new List<PropStrikes.PassRecord>();
                int steps = (int)Math.Round(Math.Abs(angle) * 1000);
                double s = Math.Sin(angle / steps / 2), c = Math.Cos(angle / steps / 2);
                for (int k = 0; k < steps; k++)
                {
                    Quat was = Rig.Attitude, now = (new Quat(axis.X * s, axis.Y * s, axis.Z * s, c) * was).Normalized();
                    Double3 hub = _spec.Motors[fl].Position;
                    Rig.Attitude = now;
                    passes.AddRange(Step(was.Rotate(hub) - now.Rotate(hub) + slip * (1.0 / steps), slip * (1000.0 / steps)));
                }
                return passes;
            }

            List<PropStrikes.PassRecord> Step(Double3 d, Double3 v)
            {
                _at = _at + d;
                Rig.Now.RotorSpeed[fl] = Hover;
                Rig.Core.Strikes.Record.Clear();
                Rig.Step(_at, v);
                if (_soil != null)
                {
                    (double volume, double moment) = _soil.Cut(_at + Rig.Attitude.Rotate(_spec.Motors[fl].Position), Rig.Attitude.Rotate(Up), _height, _root, _span, _tip);
                    RefV += volume;
                    RefM += moment;
                }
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
        // its blades wear by that work: Archard's k·s/H_b = 3e-3 × 0.20 / 165 MPa = 3.64e-3 mm³ a joule, 0.0313 mm³ a millimetre.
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
                c.That(worn / 10, Is.EqualTo(0.0313).Within(5).Percent, "the blades' wear, mm³ a millimetre");
                c.That(soil / 10, Is.EqualTo(Sink).Within(5).Percent, "cm³ a millimetre");
                c.That(crush / 10, Is.EqualTo(SinkCrush).Within(5).Percent, "its crush, J a millimetre");
                c.That(fling / 10, Is.EqualTo(SinkFling).Within(5).Percent, "its fling, J a millimetre");
            });
        }

        // Sliding along the face at one depth cuts the kerf's depth alone; the way back is cut already (but for where a pass falls between
        // two of the way out's), and past the start it cuts again.
        [Test]
        public void ASlidingDiscPaysItsKerf()
        {
            var stand = new Stand(-0.001);
            stand.Move(Down * 0.021);
            stand.Hold(10);
            (double soil, double crush, double fling) = Sum(stand.Move(AlongTheFace * 0.02));
            stand.Hold(10);
            double back = Soil(stand.Move(AlongTheFace * -0.02));
            stand.Hold(10);
            double past = Soil(stand.Move(AlongTheFace * -0.02));
            Clauses.All(c =>
            {
                c.That(past / 20, Is.EqualTo(Slide).Within(5).Percent, "cm³ a millimetre past the start, the other way");
                c.That(soil / 20, Is.EqualTo(Slide).Within(5).Percent, "cm³ a millimetre");
                c.That(fling / 20, Is.EqualTo(SlideFling).Within(5).Percent, "its fling, J a millimetre");
                c.That(back, Is.LessThan(0.01 * soil), "the way back, cm³ (a pass between two of the way out's, a few mm³)");
            });
        }

        // A disc put 20 mm deep in uncut soil, out of its slot along its axis, or 0.3 m along the face, meets its blade's whole solid there.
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
                    c.That(r.Volume * 1e6, Is.EqualTo(First).Within(5).Percent, "cm³, and so " + FirstCrush + " J of crush");
                    c.That(r.Fling, Is.EqualTo(FirstFling).Within(5).Percent, "its fling, J");
                    c.That(r.Jammed, Is.True, "the rotor's 26.5 J stop in it");
                }
            });
        }

        // A thin skin of soil ends at its far side: a disc put 20 mm past the near face of a 10 mm skin carves its blade's solid between the
        // skin's two faces, the whole one 20 mm deep less the one 10 mm deep past the far side (GrooveSoil.Solid, the hand's cut), and
        // its fling is that soil's. A pass that took the soil to go on past the far side would carve the whole 6.70 cm³.
        [Test]
        public void AThinSkinsSoilEndsAtItsFarSide()
        {
            PropStrikes.PassRecord first = new Stand(0.02, skin: 0.01).Hold(12)[0];
            (double whole, _, double wholeMoment) = GrooveSoil.Solid(RepositoryDrone.Spec(), 0.02);
            (double past, _, double pastMoment) = GrooveSoil.Solid(RepositoryDrone.Spec(), 0.01);
            double soil = (whole - past) * 1e6, fling = 1450 * first.SpeedBefore * first.SpeedBefore * (wholeMoment - pastMoment);
            TestContext.Out.WriteLine(StrikeScenarios.Line(first) + $", out of the skin at {first.Exit * 1e3:F1} mm; {first.Volume * 1e6:F3} cm³, by hand {soil:F3} of {whole * 1e6:F3}, its fling {fling:F1} J");
            Clauses.All(c =>
            {
                c.That(first.Exit, Is.EqualTo(0.127 - 0.01).Within(0.001), "the blade leaves the skin inside its tip, m");
                c.That(first.Volume * 1e6, Is.EqualTo(soil).Within(5).Percent, "the soil between the skin's faces, cm³");
                c.That(first.Fling, Is.EqualTo(fling).Within(5).Percent, "its fling, J");
            });
        }

        // A disc that turns out of its slot, about its hub at 1 rad/s and 20 mm deep, pays for the soil its flat is swept into, a little
        // every pass: over 0.1 rad, rolled over the face (about the face's direction) tan 0.1·∫y dA = tan 0.1·(2/3)·(R² − r_m²)^1.5 = 21.4 cm³,
        // and turned about the meeting direction tan 0.1·∫|x| dA = tan 0.1·(R²(R − r_m) − (R³ − r_m³)/3) = 4.83 cm³ (derived). Design G2 as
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
                c.That(rolled, Is.EqualTo(21.4).Within(5).Percent, "rolled over the face, cm³");
                c.That(turned, Is.EqualTo(4.83).Within(5).Percent, "turned about the meeting direction, cm³");
            });
        }

        // A disc rocked in its slot, about its hub at 1 rad/s and 20 mm deep, pays for the wedges its first cycle cuts and then meets no
        // soil: every point it passes it has passed before (by geometry 0). What is left is where the last pass of a swing falls, up to
        // a step or so of the turn short of its end: 0.0015 rad of the roll's 213 cm³ a radian, 0.3 cm³. A memory that forgot the
        // slot's walls as the disc moved on charged every swing again, 7 cm³ at ±0.02 rad and 20 cm³ at ±0.05.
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

        // The record's depth is the floor's, the deepest the rotor has cut past the face: sunk to 20 mm and raised 10 mm in its slot, a
        // slide of 50 mm there cuts at 10 mm and the floor stays 20 mm down.
        [Test]
        public void TheFloorsDepthIsTheDeepestItCut()
        {
            var stand = new Stand(-0.001);
            stand.Move(Down * 0.021);
            stand.Hold(10);
            stand.Move(Up * 0.01);
            double soil = Soil(stand.Move(AlongTheFace * 0.05));
            StepTrace trace = default;
            stand.Rig.Core.Strikes.Trace(ref trace);
            TestContext.Out.WriteLine($"a slide 10 mm up in a 20 mm slot cuts {soil:F3} cm³; the floor {trace.GrooveDepth[fl] * 1e3:F2} mm down");
            Assert.That(soil, Is.GreaterThan(0.1), "the slide cuts, cm³");
            Assert.That(trace.GrooveDepth[fl], Is.EqualTo(0.02).Within(0.0005), "the floor's depth, m");
        }

        // What is cut stays cut through a tilt: 50 mm along the face, a tilt of 0.02 rad and back, and the way back is free.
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

        // A disc that has rolled over pays its flat's area along its own axis: rolled 45° in its slot, 60 mm deep, then moved 1 mm along its
        // axis away from what the roll cut, it pays d·A (derived). A is the leading face's that is in the soil: the disc leans, so station
        // k's face, h_k/2 ahead of the disc's plane, leaves the ground sooner, at x_k = (H + h_k/2·sin 45°)/cos 45° from the hub's height H.
        // The plane's own area past its chord is 10 % more, and a memory that paid the move's part along the frame its slot opened in
        // would read cos 45° of it.
        [Test]
        public void ARolledDiscPaysItsFlatAlongItsOwnAxis()
        {
            const double roll = Math.PI / 4, d = 0.001;
            var stand = new Stand(-0.001);
            stand.Move(Down * 0.061);
            stand.Hold(10);
            stand.Turn(AlongTheFace, -roll);
            stand.Hold(20);
            List<PropStrikes.PassRecord> passes = stand.Move(stand.Rig.Attitude.Rotate(Up) * d);
            passes.AddRange(stand.Hold(10));
            (double[] h, double root, double span, double tip) = GrooveSoil.Blade(RepositoryDrone.Spec());
            double height = tip - 0.06 + d / 2 * Math.Sin(roll), area = 0, plane = 0; // the hub's over the move, on average
            double Past(double r, double x) => r <= x ? 0 : r * r * Math.Acos(x / r) - x * Math.Sqrt(r * r - x * x);
            for (int k = 0; k < h.Length; k++)
            {
                double inner = root + k * span, outer = Math.Min(inner + span, tip), x = (height + h[k] / 2 * Math.Sin(roll)) / Math.Cos(roll), at = height / Math.Cos(roll);
                area += Past(outer, x) - Past(inner, x);
                plane += Past(outer, at) - Past(inner, at);
            }
            TestContext.Out.WriteLine($"{Soil(passes):F3} cm³ over {d * 1e3} mm of a flat of {area * 1e4:F2} cm² in the soil ({plane * 1e4:F2} past the plane's chord): {area * d * 1e6:F3} by hand");
            Assert.That(Soil(passes), Is.EqualTo(area * d * 1e6).Within(5).Percent, "cm³");
        }

        // A blade cuts only inside its own reach: one cut back to 0.92 R takes none of the soil the two whole ones' tips cut beyond it, and
        // of the slot's widening inside its reach a third, its turn among the three. By the hand, of a millimetre's 0.578 cm³ at 20 mm
        // 0.0604 lie on the circles inside 0.92 R, so the shortened blade cuts 0.0201 of it and the rotor still the whole kerf. A blade
        // read at the rotor's radius would cut a third of the whole kerf, 0.193.
        [Test]
        public void AShortenedBladeCutsOnlyInsideItsReach()
        {
            var stand = new Stand(-0.001);
            stand.Rig.Core.Propulsion.Rotor(fl).Blade(1).Trim(0.92);
            stand.Move(Down * 0.016);
            List<PropStrikes.PassRecord> passes = stand.Move(Down * 0.01);
            double soil = Sum(passes).Soil, shorter = Soil(passes.FindAll(r => r.Blade == 1));
            TestContext.Out.WriteLine($"the shortened blade {shorter / 10:F4} cm³ a millimetre of the rotor's {soil / 10:F4}");
            Clauses.All(c =>
            {
                c.That(shorter / 10, Is.EqualTo(Inside / 3).Within(10).Percent, "the shortened blade's soil, cm³ a millimetre");
                c.That(soil / 10, Is.EqualTo(Sink).Within(5).Percent, "the rotor's, cm³ a millimetre");
            });
        }

        // The law on the rig against a voxel soil (GrooveSoil, cut by the blade's solid at every step's pose): the passes' soil is the
        // voxels', and their work the soil's law on it, q·V + ρ·ω²·∫r²dV, each bit of soil at the radius it is cut at. The motions are
        // the ones a memory of one slot at one depth got wrong: rocking ±0.05 rad while it sinks from 5 to 25 mm (it paid 17-28 % of the
        // soil), rolled until the rim is out of the soil and back (it paid the wedge again every cycle), and slid back 4 mm beside its
        // slot (it paid nothing). Within 3 % and the lattice's lump (GrooveMemoryTests, the hand's section 4b), the lump's work at the
        // rim's 15.6 J a cm³.
        [Test]
        public void ItsPassesPayTheVoxelsSoilAndItsWork()
        {
            static double Lump(double depth, double run) => GrooveMemoryTests.Lump(depth, run);
            static void Held(Clauses c, (double Soil, double Work, double RefSoil, double RefWork) x, double lump, string what)
            {
                c.That(x.Soil, Is.EqualTo(x.RefSoil).Within(0.03 * x.RefSoil + lump), what + ": the passes' soil, cm³");
                c.That(x.Work, Is.EqualTo(x.RefWork).Within(0.03 * x.RefWork + 15.6 * lump), what + ": their work, J");
            }
            static void Free(Clauses c, (double Soil, double Work, double RefSoil, double RefWork) x, string what)
            {
                c.That(x.RefSoil, Is.LessThan(0.01), what + ": the voxels, cm³");
                c.That(x.Soil, Is.LessThan(0.3), what + ": the passes, cm³ (where a swing's last pass falls)");
            }
            Clauses.All(c =>
            {
                var stand = new Stand(-0.001);
                stand.Refer(0.03, 0.04, 0.2);
                List<PropStrikes.PassRecord> passes = stand.Move(Down * 0.006);
                passes.AddRange(stand.Hold(10));
                Held(c, stand.Read(passes, "sunk to 5 mm"), Lump(0.005, 0.002), "sunk to 5 mm");
                passes = stand.Turn(AlongTheFace, 0.05, Down * 0.001);
                for (int k = 0; k < 10; k++) passes.AddRange(stand.Turn(AlongTheFace, k % 2 == 0 ? -0.1 : 0.1, Down * 0.002));
                passes.AddRange(stand.Hold(10));
                c.That(passes.Exists(r => r.Jammed), Is.False, "no pass stops the rotor");
                Held(c, stand.Read(passes, "rocking while it sinks"), Lump(0.026, 0.127 * Math.Tan(0.1)), "rocking ±0.05 rad while it sinks to 26 mm");
                passes = stand.Turn(AlongTheFace, -0.1);
                passes.AddRange(stand.Hold(10));
                Held(c, stand.Read(passes, "then rocked in place"), Lump(0.026, 0.127 * Math.Tan(0.1)), "then rocked in place");
                passes = stand.Turn(AlongTheFace, 0.1);
                passes.AddRange(stand.Hold(10));
                Free(c, stand.Read(passes, "and back"), "and back");

                stand = new Stand(-0.001);
                stand.Refer(0.11, 0.03, 0.2);
                stand.Move(Down * 0.021);
                stand.Read(stand.Hold(10), "sunk to 20 mm");
                passes = stand.Turn(AlongTheFace, 0.65);
                passes.AddRange(stand.Hold(10));
                Held(c, stand.Read(passes, "rolled 0.65 rad, out"), Lump(0.02, 0.127 * Math.Tan(0.1)), "rolled out of the soil");
                for (int cycle = 0; cycle < 2; cycle++)
                {
                    passes = stand.Turn(AlongTheFace, cycle == 0 ? -0.65 : 0.65);
                    passes.AddRange(stand.Hold(10));
                    Free(c, stand.Read(passes, cycle == 0 ? "and back" : "and out again"), cycle == 0 ? "rolled back into its slot" : "rolled out again");
                }

                stand = new Stand(-0.001);
                stand.Refer(0.03, 0.03, 0.2);
                stand.Move(Down * 0.021);
                stand.Read(stand.Hold(10), "sunk to 20 mm");
                passes = stand.Move(AlongTheFace * 0.05);
                passes.AddRange(stand.Hold(10));
                Held(c, stand.Read(passes, "slid 50 mm"), Lump(0.02, 0.002), "slid 50 mm");
                passes = stand.Move(AlongTheAxis * 0.004);
                passes.AddRange(stand.Hold(10));
                Held(c, stand.Read(passes, "4 mm along its axis"), Lump(0.02, 0.004), "4 mm along its axis");
                passes = stand.Move(AlongTheFace * -0.05);
                passes.AddRange(stand.Hold(10));
                Held(c, stand.Read(passes, "back beside its slot"), Lump(0.02, 0.004), "back beside its slot");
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
            int read = 0, after = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var stand = new Stand(-0.001, seed: seed, stones: true);
                List<PropStrikes.PassRecord> passes = stand.Move(Down * 0.021);
                // The pass that met a stone carves its soil after it, while its rotor still turns: the stone takes none of it.
                for (int k = 0; k + 1 < passes.Count; k++)
                    if (passes[k].Stone && passes[k].SpeedAfter > 0 && passes[k + 1].Blade == passes[k].Blade && passes[k + 1].Volume > 0) after++;
                foreach (PropStrikes.PassRecord r in passes)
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
                c.That(after, Is.GreaterThan(3), "passes that met a stone and then carved their soil");
                c.That(share, Is.LessThan(0.2), "some deep enough that the segment is five times what they carve");
                c.That(worst, Is.LessThan(0.02), "off the soil's own odds");
            });
        }

        // A milling rotor's step allocates nothing: the contacts' sense, the strikes and their trace over sinks, slides, tilts and new grooves,
        // counted after a first round of them. Out of its slot the rim slides exactly on the face, where a pass's arc is a microradian and its
        // impulse, 0.2 to 0.5 mN·s, would be meganewtons over it: the blade and the hub take it over the section's shear crossing at the least
        // (w27-pilot-flight 1.9a), so such a sliver chips a blade's point at the most and breaks no shaft.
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
            int grooves = 0, lost = 0;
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
                for (int i = 0; i < events.Count; i++)
                    if (events[i].Kind == EventKind.PropLost) lost++;
                if (k == 1499) passes = core.Strikes.Passes;
                if (k >= 1500) bytes += grew;
                if (k >= 1500 && trace.GrooveStrength[fl] != strength) grooves++;
                strength = trace.GrooveStrength[fl];
            }
            passes = core.Strikes.Passes - passes;
            TestContext.Out.WriteLine($"in the second round {passes} passes, {grooves} grooves opened, {bytes} B");
            Assert.That(lost, Is.Zero, "no sliver of a pass breaks a shaft");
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
        // pilot's gives it a start's 0.040 N·m (w27_grinding.py section 1), which cannot pay it, so there a jammed rotor stays held. The
        // pass is a fast rotor's (over 4,000 rpm): a slower one's blades wade and owe nothing (EntryTests).
        [Test]
        public void AJammedPassLeavesTheRestToBePaid()
        {
            var stand = new Stand(0.02, unprotected: true);
            StrikeScenarios.Rig rig = stand.Rig;
            Double3 at = rig.Core.State.Position;
            for (int c = 0; c < 4; c++) rig.Now.RotorSpeed[c] = 0.55 * Hover; // 4,270 rpm: 7.8 J, and the pass asks 18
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
                c.That(passes.Skip(1).Where(r => !r.Grind).Sum(r => r.Volume), Is.Zero, "no later pass meets soil, m³");
                c.That(paid, Is.EqualTo(left).Within(1).Percent, "the crush left is paid, J");
                c.That(rig.Now.RotorSpeed[fl], Is.GreaterThan(Hover / 2), "and the rotor spins up in its slot, rad/s");
            });
        }

        // The same pass on the pilot's ESC: its start's 0.258 N·m (25 of 255 of the bus, Bluejay 0.19.2's since w27-pilot-flight 1.10f;
        // `w27_grinding.py`, section 1) cannot pay the crush left (0.4 N·m over the blade's arc), so the rotor stays held: in the 0.3 s it
        // is driven the start pays 0.15 J of the 0.49 J left, under its moment's share of the crush's (0.258 / 0.4), and the rest of the
        // soil stays uncut. Lifted clear and set back turning, its first pass pays that soil: the blade's whole solid there less the share
        // the jam's energy paid, 9.0 J of the pass's 31.4 J here, and less the share of the crush left the start paid. (Bluejay 0.21's
        // start drove 0.040 N·m and paid 0.04 J.) A jam that cut all it reached for would meet nothing, one that cut nothing the whole
        // 6.70 cm³.
        [Test]
        public void OnThePilotsEscAJammedPassStaysOwed()
        {
            var stand = new Stand(0.02);
            StrikeScenarios.Rig rig = stand.Rig;
            Double3 at = rig.Core.State.Position;
            for (int c = 0; c < 4; c++) rig.Now.RotorSpeed[c] = 0.55 * Hover;
            var passes = new List<PropStrikes.PassRecord>();
            for (int k = 0; k < 400; k++)
            {
                rig.Core.Strikes.Record.Clear();
                rig.Step(at, default);
                passes.AddRange(rig.Core.Strikes.Record.FindAll(r => r.Corner == fl));
            }
            PropStrikes.PassRecord jam = passes[0];
            double paid = passes.FindAll(r => r.Grind).Sum(r => r.Used), left = (jam.Work - jam.Fling) * (1 - jam.Used / jam.Work), held = rig.Now.RotorSpeed[fl];
            stand.Put(Up * 0.03, 5);
            PropStrikes.PassRecord back = stand.Put(Down * 0.03, 12)[0];
            TestContext.Out.WriteLine(StrikeScenarios.Line(jam) + $"; its {jam.Volume * 1e6:F3} cm³ reached for; then the start pays {paid:F4} J of the {left:F4} J left in 0.4 s, fl at {held:F1} rad/s; "
                + $"lifted and set back turning, the first pass meets {back.Volume * 1e6:F3} cm³");
            Clauses.All(c =>
            {
                c.That(jam.Jammed, Is.True, "the first pass stops the rotor");
                c.That(jam.Volume * 1e6, Is.EqualTo(First).Within(5).Percent, "reaching for the blade's whole solid, cm³");
                c.That(paid, Is.LessThan(0.258 / 0.4 * left), "the start cannot pay the crush left: under its moment's share of the crush's, J");
                c.That(held, Is.LessThan(1), "the rotor stays held, rad/s");
                c.That(back.Volume, Is.EqualTo((1 - jam.Used / jam.Work) * (1 - paid / left) * jam.Volume).Within(3).Percent,
                    "set back turning it pays the soil the jam left: the share neither its energy nor the start's paid, m³");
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
        // rotor on its way down (w27_grinding.py section 4b: J·dω/dt from the free rotor, its soil taken pass by pass, each pass paying its
        // own bite's crush and fling, the fling at the speed it enters with, p7f-damage design 6). The motors are the table's, no spread drawn
        // (seed 1's front left would wind 106-108 mΩ against its 96, and turn up to 13 % slower than the hand's on the measured blade's load).
        // Under 4,000 rpm each blade pays along its way (w27-pilot-flight 1.9d, PropStrikes.Wade), in the hand line by line. The ESC runs on
        // its own clock in both: its limit by speed, read from its register once an electrical revolution, cuts the hover's duty only under 2,240 rpm.
        [TestCase(0.1, 4476, 62.1)]
        [TestCase(0.3, 2864, 80.3)]
        public void AMillingRotorTurnsAtTheHandsSpeed(double feed, double rpm, double amps)
        {
            Dig dig = Fed(feed, true, 0, 20);
            Assert.That(dig.Rpm[1], Is.EqualTo(rpm).Within(10).Percent, "rpm");
            Assert.That(dig.Amps[1], Is.EqualTo(amps).Within(10).Percent, "A");
        }

        // A metre a second no speed holds: over 200 phases of its first pass the hand's rotor stops at 14.2 to 52.6 mm (5 to 95 %), half by 41.7. One stop
        // anywhere in that band says nothing (without the entry rule every feed's lies in it, by w27-pilot-flight 1.9d's review), so it is the
        // middle one of 21 feeds that is held to the hand's: 40.8. Taken pass by pass to the end, each pass's whole fling at the speed it enters with (the
        // rule off), it is 17.0.
        [Test]
        public void ARotorFedAMetreASecondStopsWhereTheHandsDoes()
        {
            double Middle(bool enters)
            {
                double[] stops = Enumerable.Range(0, 21).Select(k => Fed(0.90 + 0.01 * k, true, x => x.BladeEntry = enters, 0, 20).Stopped).OrderBy(mm => mm).ToArray();
                TestContext.Out.WriteLine($"{(enters ? "" : "without the entry rule ")}stopped at {string.Join(", ", stops.Select(mm => mm.ToString("F1")))} mm");
                return stops[10];
            }
            Assert.That(Middle(true), Is.EqualTo(41.7).Within(10).Percent, "the middle feed's stop, mm");
            Assert.That(Middle(false), Is.LessThan(25), "the known-wrong's");
        }

        // A prop that digs in bogs down (prop-motor-damage's "Props that touch the ground bog down", as flown since the groove:
        // StrikeTests.PropsThatTouchTheGroundBogDown keeps the older carve's). At the hover's duty, fed at 0.1 m/s, fl turns 7,760 rpm on
        // 25.2 A free; by the hand (section 4b, its soil taken as built) it is down to 5,840 rpm on 46.8 A 10 mm deep, 0.1 s in, 4,476 on
        // 62.1 at 20 mm, 0.2 s in, and 3,314 on 75.3 at 40 mm, 0.4 s in: 43 % of its speed on three times its current, still turning. The known-wrong,
        // the older carve, has stopped it before 20 mm.
        [Test]
        public void APropThatDigsInBogsDown()
        {
            double[] rpm = { 7760, 5840, 4476, 3314 }, amps = { 25.2, 46.8, 62.1, 75.3 };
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

        static Dig Fed(double feed, bool groove, params double[] depths) => Fed(feed, groove, null, depths);

        static Dig Fed(double feed, bool groove, Action<ContactSpec> more, params double[] depths)
        {
            var dig = new Dig { Rpm = new double[depths.Length], Amps = new double[depths.Length] };
            var n = new int[depths.Length];
            double end = depths[depths.Length - 1] / 1e3 / feed + 0.01;
            GrindScenarios.Run run = GrindScenarios.TipIn(RepositoryDrone.Spec(), "dry_crust", GrindScenarios.HoverDuty, feed, 1, Math.Max(end, 0.1), stones: false,
                edit: x =>
                {
                    (x.Contacts.Groove, x.Asymmetry) = (groove, null);
                    more?.Invoke(x.Contacts);
                }, stepped: (core, s, t) =>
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
