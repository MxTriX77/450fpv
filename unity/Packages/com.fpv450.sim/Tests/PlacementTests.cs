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
    // The build's placement (BuildTolerance, D-066, PHY-24): the bottle, the packs, the coil and the leads where the pilot's
    // hands set them each flight, drawn from "build.placement", bounded and logged, never on the pose, so the centre of
    // mass sits a few millimetres off the exact build's; and what that does on the coil (D-067, the orchestrator's landing
    // analysis: the exact build, centred side to side, tips only from the touchdown's own tilt).
    public sealed class PlacementTests
    {
        static DroneSpec Spec => RepositoryDrone.Spec();

        // The centre of mass across (x) and along (z) the exact build's, m, for one seed's draws at a loadout.
        static Double3 Offset(BuildTolerance t, ulong seed, Loadout loadout, out IReadOnlyList<ParameterDraw> draws)
        {
            var random = new FlightRandom(seed);
            MassModel exact = Spec.BuildMass(loadout), moved = exact.Clone();
            t.Apply(moved, t.DrawFor(random));
            draws = random.Draws;
            Assert.That(moved.Properties.Mass, Is.EqualTo(exact.Properties.Mass).Within(1e-12), "placement moves, never adds");
            return moved.Properties.CenterOfMass - exact.Properties.CenterOfMass;
        }

        // The largest offset across the bounds allow, m: Σ m·δ over the mass (each bound at its end, the packs' out-moves on
        // opposite sides, the leads at their share).
        static double MostAcross(BuildTolerance t, MassModel m) =>
            (m.Part(t.BottlePart).Mass * t.BottleAcross + m.Part(t.CoilPart).Mass * t.CoilAcross
             + m.Part(t.PackParts[0]).Mass * t.PackOut + t.WiringMass * t.WiringAcross) / m.Properties.Mass;

        [Test]
        public void ThePlacementIsDrawnBoundedAndLogged()
        {
            BuildTolerance t = Spec.BuildPlacement();
            foreach (var (name, payload) in new[] { ("no bottle", 0.0), ("the nominal 1 kg", 1.0), ("2 kg", 2.0) })
            {
                var loadout = new Loadout { Payload = payload, Legs = true };
                MassModel m = Spec.BuildMass(loadout);
                Assert.That(m.Properties.CenterOfMass.X, Is.EqualTo(0).Within(1e-12), "the exact build is centred side to side");
                double most = MostAcross(t, m), sum = 0, largest = 0;
                const int seeds = 2000;
                for (ulong seed = 1; seed <= seeds; seed++)
                {
                    Double3 o = Offset(t, seed, loadout, out IReadOnlyList<ParameterDraw> draws);
                    Assert.That(Math.Abs(o.X), Is.LessThanOrEqualTo(most + 1e-12), "inside the bounds");
                    sum += o.X * o.X;
                    largest = Math.Max(largest, Math.Abs(o.X));
                    if (seed > 1) continue;
                    Assert.That(draws.Count, Is.EqualTo(2 + 2 * t.PackParts.Length + 3), "the bottle's two, each pack's two, the coil's two, the leads'");
                    foreach (ParameterDraw d in draws)
                    {
                        Assert.That(d.Stream, Is.EqualTo("build.placement"));
                        Assert.That(d.Parameter, Does.StartWith("build."));
                        Assert.That(d.Value, Is.InRange(d.Lo, d.Hi), d.Parameter);
                    }
                }
                TestContext.Out.WriteLine($"{name}, {m.Properties.Mass:F3} kg: the centre of mass across the exact build's, over {seeds} seeds: "
                    + $"RMS {1000 * Math.Sqrt(sum / seeds):F2} mm, largest {1000 * largest:F2} mm, the bounds' {1000 * most:F2} mm (derived)");
                Assert.That(largest, Is.GreaterThan(0.5 * most), "the draws reach towards the bounds");
            }
        }

        // A flight with the placement on draws it at its start (before every other stream), carries it in the header and
        // replays bit for bit; the pose is never touched (the flight starts where the setup says, level).
        [Test]
        public void AFlightCarriesItsPlacementAndReplaysBitForBit()
        {
            DroneSpec spec = Spec;
            Loadout loadout = spec.Nominal;
            var setup = new FlightSetup
            {
                Seed = 7, World = FlightWorld.Floor(), Mass = spec.BuildMass(loadout), Propulsion = spec.BuildPropulsion(), Aero = spec.BuildAero(),
                Placement = spec.BuildPlacement(), StartPosition = new Double3(0, 50, 0), StartAttitude = Quat.Identity, StartPackCharge = 0.9,
            };
            var core = new FlightCore(CrosswindScenario.PromptStartOnTheUnprotectedEsc(setup)); // in the air
            Assert.That(core.Random.Opened[0], Is.EqualTo("build.placement"));
            Assert.That(core.State.Position.Y, Is.EqualTo(50), "the pose is the setup's");
            Assert.That(core.Body.CenterOfMass.X, Is.Not.EqualTo(0), "the flight's own centre of mass");
            LogHeader h = LogHeader.For(setup, core);
            h.Build = "simtests";
            h.Isa = "test";
            h.WorldId = "floor";
            h.SetDrone(spec, loadout);
            var log = new MemoryStream();
            var recorder = new FlightRecorder(log, h, FlightRecorder.DefaultCapacity, ownsStream: false);
            for (int k = 0; k < 3000; k++)
            {
                var stick = new StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = k >= 8, Throttle = k < 16 ? 0 : 0.5 };
                core.Advance(stick);
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
            }
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            log.Position = 0;
            LogHeader read = LogHeader.Read(new MemoryStream(log.ToArray()));
            Assert.That(read.Placement, Is.Not.Null);
            Assert.That(read.Placement.BottleAcross, Is.EqualTo(setup.Placement.BottleAcross));
            Assert.That(read.Placement.PackParts, Is.EqualTo(setup.Placement.PackParts));
            ReplayResult replay = FlightReplay.Run(log, id => id == "floor" ? FlightWorld.Floor() : null, spec.ContentHash);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
        }

        // On the coil, legs off, disarmed on the floor (D-067): the time from release until a pack meets the floor, s, or NaN
        // within the window. Started level, or at a roll. Since model 64 on the canister, pitched nose-down at rest, the front
        // motor meets the floor before a pack (LandingStability.FirstRestDeg): any part but the coil's own.
        static double TipTime(FlightSetup setup, double seconds, out double rollDeg)
        {
            var core = new FlightCore(setup);
            rollDeg = 0;
            for (int k = 0; k < seconds * 1000; k++)
            {
                core.Advance(new StickSample { HostUs = core.State.Step * FlightCore.StepUs });
                Double3 right = core.State.Attitude.Rotate(new Double3(1, 0, 0));
                rollDeg = Math.Asin(Math.Max(-1, Math.Min(1, right.Y))) * 57.29577951308232;
                for (int i = 0; i < core.Events.Count; i++)
                {
                    FlightEvent e = core.Events[i];
                    if (e.Kind == EventKind.ContactMade && e.Part != Spec.Coil.Part && e.Part != Spec.Coil.Housing) return (k + 1) * FlightCore.Dt;
                }
            }
            return double.NaN;
        }

        static FlightSetup OnTheCoil(ulong seed, bool placement, double startRollDeg)
        {
            DroneSpec spec = Spec;
            MaterialRow[] m = ContactScenarios.RepositoryMaterials(out ulong hash);
            Loadout loadout = spec.Nominal;
            loadout.Legs = false;
            ContactSpec contacts = spec.BuildContacts(loadout, m, hash);
            // Since model 64 the canister lies level with the drone pitched nose-down by its tilt (LandingStability.Coil's
            // rest): set down there, then rolled about the canister's axis.
            double pitch = LandingStability.Coil(spec, contacts, spec.BuildMass(loadout).Properties).CoilRestPitchDeg / 2 / 57.29577951308232;
            double half = startRollDeg / 2 / 57.29577951308232;
            Quat q = (new Quat(0, 0, Math.Sin(half), Math.Cos(half)) * new Quat(Math.Sin(pitch), 0, 0, Math.Cos(pitch))).Normalized();
            double low = 0;
            foreach (ContactShape s in contacts.Shapes)
                if (s.Role == ContactRole.Body) low = Math.Min(low, Math.Min(q.Rotate(s.A).Y, q.Rotate(s.B).Y) - s.Radius);
            return new FlightSetup
            {
                Seed = seed, World = FlightWorld.Floor(), Mass = spec.BuildMass(loadout), Propulsion = spec.BuildPropulsion(), Aero = spec.BuildAero(),
                Contacts = contacts, StartPosition = new Double3(0, -low, 0), StartPackCharge = 0.9,
                StartAttitude = q, Placement = placement ? spec.BuildPlacement() : null,
            };
        }

        [Test]
        public void OffCentreTheCoilTipsAtOnce()
        {
            double exactLevel = TipTime(OnTheCoil(1, false, 0), 3, out double levelRoll);
            double exactTilted = TipTime(OnTheCoil(1, false, 0.1), 3, out _);
            TestContext.Out.WriteLine($"the exact build on its coil, legs off, disarmed: level {(double.IsNaN(exactLevel) ? "never in 3 s" : exactLevel.ToString("F3") + " s")} "
                + $"(rolled {levelRoll:F3}°), from 0.1° of roll {exactTilted:F3} s to a part on the floor");
            var times = new List<double>();
            for (ulong seed = 1; seed <= 20; seed++)
            {
                FlightSetup s = OnTheCoil(seed, true, 0);
                double t = TipTime(s, 3, out _);
                Double3 o = new FlightCore(s).Body.CenterOfMass - Spec.BuildMass(new Loadout { Payload = Spec.Nominal.Payload, Legs = false, CoilPaidOut = Spec.Nominal.CoilPaidOut }).Properties.CenterOfMass;
                TestContext.Out.WriteLine($"seed {seed}: the centre of mass {1000 * o.X:+0.00;-0.00} mm across, a part on the floor at {t:F3} s");
                times.Add(t);
            }
            times.Sort();
            TestContext.Out.WriteLine($"placed: tipped on {times.FindAll(x => !double.IsNaN(x)).Count} of 20 within 3 s, {times[0]:F3}–{times[times.Count - 1]:F3} s, median {(times[9] + times[10]) / 2:F3} s");
            Assert.That(double.IsNaN(exactLevel), Is.True, "the exact build, centred, balances on its coil from level");
            Assert.That(times.TrueForAll(x => !double.IsNaN(x)), Is.True, "every placed build tips off its coil with nothing to start it");
            Assert.That((times[9] + times[10]) / 2, Is.LessThan(exactTilted), "most tip sooner than the exact build from 0.1° (a few tenths of a millimetre is less than that tilt)");
        }

        // w24-flight-fixes 1.3 (D-086, D-148): the balance goes any way. The nominal centre of mass sits on the rotors' centre
        // (w24 1.2, DroneSpecTests.TheNominalCentreOfMassIsOnTheRotorsCentre), and the flight's placement (build.placement, every
        // bound symmetric about the exact build) puts it ahead of that centre or behind, right of it or left, as often: over
        // 10,000 seeds at each payload, ahead 50 ± 2 % and right 50 ± 2 % (the binomial's σ is 0.5 %). The known-wrong is model
        // 110's hang (the coil 38.5 mm and its canister 23 mm ahead): centred on its forward offset, the draws leave nearly every
        // flight nose-heavy (99.65 % of the draws ahead in w24's analysis), outside the band at every payload.
        [Test]
        public void TheBalanceGoesAnyWay()
        {
            const int seeds = 10000;
            DroneSpec spec = Spec;
            string text = RepositoryDrone.Text();
            foreach ((string now, string then) in new[]
                     {
                         ("\"position_m\": {\"value\": [0, -0.103119, 0]", "\"position_m\": {\"value\": [0, -0.104859, 0.038455]"),
                         ("\"position_m\": {\"value\": [0, -0.1044, -0.0104348]", "\"position_m\": {\"value\": [0, -0.109, 0.023]"),
                     })
            {
                int at = text.IndexOf(now, StringComparison.Ordinal);
                Assert.That(at, Is.GreaterThanOrEqualTo(0), now);
                text = text.Substring(0, at) + then + text.Substring(at + now.Length);
            }
            DroneSpec model110 = DroneSpec.Parse(text.Replace("[0, 0.1218693434, 0.9925461516]", "[0, 0.2588190451, 0.9659258263]"));
            foreach (double payload in new[] { 0.0, 0.8, 1.0, 1.7, 2.0, 3.0 })
            {
                (double ahead, double right) = Balance(spec, payload, seeds);
                (double wrongAhead, double wrongRight) = Balance(model110, payload, seeds);
                TestContext.Progress.WriteLine($"{payload:F1} kg over {seeds} seeds: ahead of the rotors' centre {100 * ahead:F2} %, right of it {100 * right:F2} % "
                    + $"(model 110's hang: {100 * wrongAhead:F2} % and {100 * wrongRight:F2} %)");
                Assert.That(ahead, Is.EqualTo(0.5).Within(0.02), $"ahead at {payload} kg");
                Assert.That(right, Is.EqualTo(0.5).Within(0.02), $"right at {payload} kg");
                Assert.That(Math.Abs(wrongAhead - 0.5), Is.GreaterThan(0.02), $"the known-wrong, model 110's hang, fails the band at {payload} kg");
            }
        }

        // The share of seeds whose placed centre of mass lies ahead of the rotors' centre (the four hubs' mean) and right of it,
        // at a payload, legs on, the spool as the nominal.
        static (double ahead, double right) Balance(DroneSpec spec, double payload, int seeds)
        {
            Double3 centre = default;
            foreach (DroneMotor m in spec.Motors) centre += m.Position * 0.25;
            Loadout loadout = spec.Nominal;
            loadout.Payload = payload;
            loadout.Legs = true;
            BuildTolerance t = spec.BuildPlacement();
            MassModel exact = spec.BuildMass(loadout);
            int ahead = 0, right = 0;
            for (ulong seed = 1; seed <= (ulong)seeds; seed++)
            {
                MassModel moved = exact.Clone();
                t.Apply(moved, t.DrawFor(new FlightRandom(seed)));
                Double3 o = moved.Properties.CenterOfMass - centre;
                if (o.Z > 0) ahead++;
                if (o.X > 0) right++;
            }
            return ((double)ahead / seeds, (double)right / seeds);
        }
    }
}
