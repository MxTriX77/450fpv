using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// w24-flight-fixes 1.1 (D-148): the start is a rest state. A legs-on start on one surface's floor in Sunny, Rain or the Severe
    /// thunderstorm, with 0, 1, 1.7, 2, 2.5 or 3 kg of bottle (D-149: the cargo to 3 kg) and the seed's draws (leg.setdown), still air,
    /// unarmed: the set-down never throws and always sets the drone down; a pose it uses leaves less than 0.5 N along the legs and 0.02 N·m
    /// across them at the first step (no shape below the ground beyond its rest compression); a start it refuses settles by its own physics before
    /// t = 0. Two unarmed seconds: no leg, tip, impact, crash or tunnel event, and the body moves less than 0.5 mm and 0.1° (on its
    /// four tips too: their legs' play is taken up at the start). Known-wrong: model 110's four-tip pose, judged by the same law,
    /// does not balance storm starts. The fiber's launch never throws.
    /// </summary>
    public class StartRestTests
    {
        static void Print(string s) => TestContext.Progress.WriteLine(s);

        static readonly RainLevel[] Rains = { RainLevel.Sunny, RainLevel.Rain, RainLevel.SevereThunderstorm };
        static readonly double[] Payloads = { 0, 1, 1.7, 2, 2.5, 3 };
        const int Seeds = 200;
        const double RadToDeg = 57.29577951308232, StillDrop = 0.5e-3, StillSway = 0.5e-3, StillTurn = 0.1;

        // The kinds no start at rest makes: a leg's or a tip's, an impact, a crash, a tunnel.
        static bool Bad(EventKind k) =>
            k == EventKind.Crash || k == EventKind.Tunnel || k == EventKind.Impact || k >= EventKind.LegSet && k <= EventKind.PieceDropped
            || k == EventKind.TipFreed || k == EventKind.TipPloughed;

        static FlightSetup Setup(DroneSpec spec, string surface, RainLevel rain, double payload, ulong seed)
        {
            FlightSetup setup = SoilScenarios.Setup(spec, SoilScenarios.Floor(surface), new Double3(0, SoilScenarios.Standing(spec), 0), rain, seed);
            TipScenarios.Load(spec, setup, payload);
            return setup;
        }

        struct Start
        {
            public SetDownOutcome Outcome;
            public double Force, Lateral, Moment, Yaw;      // the first step's contacts with the weight: along the legs and across (N), moment across and about them (N·m)
            public double TipsForce, TipsMoment, TipsOther; // the four tips' own pose by the frame's law (model 110's)
            public double Other;                            // the other shapes' load in a frame's set-down, N
            public double Tilt;                             // the body's up from the vertical at the start, deg
            public double Drop, Sway, Turn;                 // unarmed, the most the body origin moved down or up (m), across (m), turned (deg)
            public string Bad;                              // the first bad event, or null
            public string Error;                            // a start that threw
        }

        // One start flown `seconds` unarmed.
        static Start Fly(DroneSpec spec, string surface, RainLevel rain, double payload, ulong seed, double seconds)
        {
            var r = new Start();
            try
            {
                var core = new FlightCore(Setup(spec, surface, rain, payload, seed));
                ContactModel contacts = core.Contacts;
                r.Outcome = contacts.StartOutcome;
                r.TipsForce = contacts.TipsAloneForce;
                r.TipsMoment = contacts.TipsAloneMoment;
                r.TipsOther = contacts.TipsAloneOther;
                r.Other = r.Outcome == SetDownOutcome.Frame ? contacts.SetDownEvent.C : 0;
                Double3 p0 = core.State.Position;
                Quat q0 = core.State.Attitude;
                r.Tilt = Math.Acos(Math.Min(1, q0.Rotate(new Double3(0, 1, 0)).Y)) * RadToDeg;
                int steps = Math.Max(1, (int)(seconds / FlightCore.Dt + 0.5));
                for (int k = 0; k < steps; k++)
                {
                    core.Advance(new StickSample { HostUs = core.State.Step * FlightCore.StepUs });
                    if (k == 0)
                    {
                        Double3 net = q0.InverseRotate(core.Trace.ContactForce + FlightCore.Gravity * core.Body.Mass);
                        r.Force = Math.Abs(net.Y);
                        r.Lateral = Math.Sqrt(net.X * net.X + net.Z * net.Z);
                        Double3 m = core.Trace.ContactMoment; // body axes
                        r.Moment = Math.Sqrt(m.X * m.X + m.Z * m.Z);
                        r.Yaw = Math.Abs(m.Y);
                    }
                    for (int i = 0; i < core.Events.Count && r.Bad == null; i++)
                        if (Bad(core.Events[i].Kind)) r.Bad = core.Events[i].Kind + " at step " + core.State.Step;
                    Double3 d = core.State.Position - p0;
                    r.Drop = Math.Max(r.Drop, Math.Abs(d.Y));
                    r.Sway = Math.Max(r.Sway, Math.Sqrt(d.X * d.X + d.Z * d.Z));
                    r.Turn = Math.Max(r.Turn, 2 * Math.Acos(Math.Min(1, Math.Abs(Quat.Dot(q0, core.State.Attitude)))) * RadToDeg);
                }
            }
            catch (Exception e)
            {
                r.Error = e.GetType().Name + ": " + e.Message;
            }
            return r;
        }

        // The population: every surface × rain × payload × seed, flown `seconds` (one step: the start alone), on the cores but two.
        static Start[] Population(DroneSpec spec, string[] surfaces, RainLevel[] rains, double[] payloads, int seeds, double seconds)
        {
            int cells = surfaces.Length * rains.Length * payloads.Length;
            var results = new Start[cells * seeds];
            Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, i =>
            {
                int cell = i / seeds, seed = i % seeds + 1;
                int p = cell % payloads.Length, w = cell / payloads.Length % rains.Length, s = cell / payloads.Length / rains.Length;
                results[i] = Fly(spec, surfaces[s], rains[w], payloads[p], (ulong)seed, seconds);
            });
            return results;
        }

        static string[] Surfaces()
        {
            SurfaceTable table = SoilScenarios.Table();
            var names = new string[table.Surfaces.Length];
            for (int i = 0; i < names.Length; i++) names[i] = table.Surfaces[i].Name;
            return names;
        }

        // The population's report and its checks, by rain: the outcomes; for the poses the set-down used, the first step's worst force
        // along the legs and moment across them (the set-down's balance) and its force across them and yaw (the legs' own law's); the
        // frames' largest other load; the steepest start; model 110's four-tip pose failing (the known-wrong). Moving, by outcome:
        // the most the body went down or up, across and turned; no bad event anywhere, and the body within StillDrop, StillSway and
        // StillTurn.
        static List<string> Check(Start[] all, string[] surfaces, RainLevel[] rains, double[] payloads, int seeds, bool moving)
        {
            int perRain = payloads.Length * seeds;
            var errors = new List<string>();
            int tipsWrongInStorm = 0;
            for (int w = 0; w < rains.Length; w++)
            {
                var outcomes = new int[4];
                double force = 0, lateral = 0, moment = 0, yaw = 0, other = 0, tilt = 0;
                var drop = new double[4];
                var sway = new double[4];
                var turn = new double[4];
                int tipsWrong = 0;
                for (int s = 0; s < surfaces.Length; s++)
                    for (int k = 0; k < perRain; k++)
                    {
                        Start r = all[(s * rains.Length + w) * perRain + k];
                        string where = surfaces[s] + ", " + rains[w] + ", " + payloads[k / seeds] + " kg, seed " + (k % seeds + 1);
                        if (r.Error != null)
                        {
                            errors.Add(where + ": threw " + r.Error);
                            continue;
                        }
                        int o = (int)r.Outcome;
                        outcomes[o]++;
                        bool used = r.Outcome == SetDownOutcome.Tips || r.Outcome == SetDownOutcome.Frame;
                        if (used)
                        {
                            force = Math.Max(force, r.Force);
                            lateral = Math.Max(lateral, r.Lateral);
                            moment = Math.Max(moment, r.Moment);
                            yaw = Math.Max(yaw, r.Yaw);
                        }
                        other = Math.Max(other, r.Other);
                        tilt = Math.Max(tilt, r.Tilt);
                        drop[o] = Math.Max(drop[o], r.Drop);
                        sway[o] = Math.Max(sway[o], r.Sway);
                        turn[o] = Math.Max(turn[o], r.Turn);
                        bool wrong = !(r.TipsForce < ContactModel.SetDownForce) || !(r.TipsMoment < ContactModel.SetDownMoment) || !(r.TipsOther <= 0);
                        if (wrong) tipsWrong++;
                        if (wrong && rains[w] == RainLevel.SevereThunderstorm) tipsWrongInStorm++;
                        if (r.Outcome == SetDownOutcome.None) errors.Add(where + ": not set down");
                        if (used && (!(r.Force < ContactModel.SetDownForce) || !(r.Moment < ContactModel.SetDownMoment)))
                            errors.Add(where + ": " + r.Outcome + ", the first step leaves " + r.Force.ToString("G4") + " N along the legs, " + r.Moment.ToString("G4") + " N.m across them");
                        if (!moving) continue;
                        if (r.Bad == null && r.Drop < StillDrop && r.Sway < StillSway && r.Turn < StillTurn) continue;
                        errors.Add(where + ": " + r.Outcome + ", moved " + (r.Drop * 1e3).ToString("G4") + " mm down or up, " + (r.Sway * 1e3).ToString("G4")
                            + " mm across, " + r.Turn.ToString("G4") + " deg" + (r.Bad != null ? ", " + r.Bad : ""));
                    }
                Print($"{rains[w]}: {outcomes[1]} on the four tips, {outcomes[2]} on the frame, {outcomes[3]} refused and settled, {outcomes[0]} not set down; "
                    + $"first step worst {force:G4} N along the legs, {moment:G4} N.m across them, {lateral:G4} N and {yaw:G4} N.m yaw for their own law; "
                    + $"frames' other load up to {other:G4} N; tilt up to {tilt:G3} deg; the four tips' own pose fails {tipsWrong}");
                if (moving)
                    for (int o = 1; o < 4; o++)
                        if (outcomes[o] > 0)
                            Print($"  unarmed, {(SetDownOutcome)o}: up to {drop[o] * 1e3:G4} mm down or up, {sway[o] * 1e3:G4} mm across, {turn[o]:G4} deg");
            }
            for (int i = 0; i < errors.Count && i < 40; i++) Print("  " + errors[i]);
            if (Array.IndexOf(rains, RainLevel.SevereThunderstorm) >= 0)
                Assert.That(tipsWrongInStorm, Is.GreaterThan(0), "known-wrong: model 110's four-tip pose fails storm starts");
            return errors;
        }

        // ---- The population ---------------------------------------------------------------------------------------------------

        [Test, Timeout(3600000)] // 1,298 s in Unity on a loaded machine
        public void EveryStartBalancesOnWhatItStandsOn()
        {
            // 200 seeds × 13 surfaces × Sunny/Rain/Severe thunderstorm × 0, 1, 1.7, 2, 2.5, 3 kg: the start itself (its first step).
            DroneSpec spec = RepositoryDrone.Spec();
            string[] surfaces = Surfaces();
            Assert.That(surfaces.Length, Is.EqualTo(13), "surfaces.json's thirteen");
            List<string> errors = Check(Population(spec, surfaces, Rains, Payloads, Seeds, 0), surfaces, Rains, Payloads, Seeds, false);
            Assert.That(errors, Is.Empty, errors.Count + " starts are not at rest");
        }

        [Test]
        public void TwoUnarmedSecondsMoveNothing()
        {
            // Every surface, rain and payload over four seeds, two unarmed seconds each.
            DroneSpec spec = RepositoryDrone.Spec();
            string[] surfaces = Surfaces();
            List<string> errors = Check(Population(spec, surfaces, Rains, Payloads, 4, 2), surfaces, Rains, Payloads, 4, true);
            Assert.That(errors, Is.Empty, errors.Count + " starts are not at rest");
        }

        [Test, Explicit("the whole population over two unarmed seconds: minutes on all cores")]
        public void TheWholePopulationRestsTwoSeconds()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            string[] surfaces = Surfaces();
            List<string> errors = Check(Population(spec, surfaces, Rains, Payloads, Seeds, 2), surfaces, Rains, Payloads, Seeds, true);
            Assert.That(errors, Is.Empty, errors.Count + " starts are not at rest");
        }

        [Test]
        public void ADryStartRestsOnItsFourTips()
        {
            // A start whose four tips balance clear of every other shape rests on them: the four tips' outcome, no event, and two
            // unarmed seconds move it less than 0.5 mm and 0.1° (model 110's pose swayed on the legs' play).
            DroneSpec spec = RepositoryDrone.Spec();
            foreach (ulong seed in new ulong[] { 1, 0x450F })
            {
                Start r = Fly(spec, "meadow_sod", RainLevel.Sunny, 1, seed, 2);
                Print($"seed {seed}: unarmed {r.Drop * 1e3:G3} mm down or up, {r.Sway * 1e3:G3} mm across, {r.Turn:G3} deg, {r.Bad ?? "no bad event"}");
                Assert.That(r.Bad, Is.Null);
                Assert.That(r.Drop, Is.LessThan(StillDrop));
                Assert.That(r.Sway, Is.LessThan(StillSway));
                Assert.That(r.Turn, Is.LessThan(StillTurn));
                var core = new FlightCore(Setup(spec, "meadow_sod", RainLevel.Sunny, 1, seed));
                Print($"seed {seed}: {core.Contacts.StartOutcome}, the four tips' pose {core.Contacts.TipsAloneForce:G4} N, {core.Contacts.TipsAloneMoment:G4} N.m, "
                    + $"other {core.Contacts.TipsAloneOther * 1e3:G4} mm, event {core.Contacts.SetDownEvent.Index}");
                Assert.That(core.Contacts.StartOutcome, Is.EqualTo(SetDownOutcome.Tips));
                Assert.That(core.Contacts.TipsAloneOther, Is.LessThan(-0.01), "the canister clears dry sod by centimetres");
                core.Advance(new StickSample { HostUs = 0 });
                for (int i = 0; i < core.Events.Count; i++) Assert.That(core.Events[i].Kind, Is.Not.EqualTo(EventKind.SetDown));
            }
        }

        [Test]
        public void AStormStartRestsOnItsCanister()
        {
            // Saturated tilled soil: the tips sink past the canister's clearance, so the frame sets it down on its canister too and logs
            // it once; its feet hold no friction, so two unarmed seconds move it less than 0.5 mm and 0.1°. (Saturated sod did until
            // w24-flight-fixes 1.2 hung the canister as photo W shows it, 70 mm over the tips: there the tips no longer reach it.)
            DroneSpec spec = RepositoryDrone.Spec();
            Start r = Fly(spec, "tilled", RainLevel.SevereThunderstorm, 2, 0x450F, 2);
            var core = new FlightCore(Setup(spec, "tilled", RainLevel.SevereThunderstorm, 2, 0x450F));
            FlightEvent e = core.Contacts.SetDownEvent;
            Print($"outcome {core.Contacts.StartOutcome}, the four tips' pose {core.Contacts.TipsAloneForce:G4} N, {core.Contacts.TipsAloneMoment:G4} N.m, "
                + $"other {core.Contacts.TipsAloneOther * 1e3:G4} mm; event index {e.Index}, {e.Shape} shapes bear {e.C:G4} N, left {e.A:G4} N, {e.B:G4} N.m; "
                + $"tilt {r.Tilt:G3} deg; unarmed {r.Drop * 1e3:G3} mm down or up, {r.Sway * 1e3:G3} mm across, {r.Turn:G3} deg, {r.Bad ?? "no bad event"}");
            Assert.That(core.Contacts.StartOutcome, Is.EqualTo(SetDownOutcome.Frame));
            Assert.That(e.Kind, Is.EqualTo(EventKind.SetDown));
            Assert.That(e.Index & 0x0F, Is.EqualTo((int)SetDownOutcome.Frame));
            Assert.That(e.Shape, Is.GreaterThan(0), "another shape bears");
            Assert.That(e.C, Is.GreaterThan(0));
            Assert.That(r.Bad, Is.Null);
            Assert.That(r.Drop, Is.LessThan(StillDrop));
            Assert.That(r.Sway, Is.LessThan(StillSway));
            Assert.That(r.Turn, Is.LessThan(StillTurn));
            core.Advance(new StickSample { HostUs = 0 });
            int logged = 0;
            for (int i = 0; i < core.Events.Count; i++)
                if (core.Events[i].Kind == EventKind.SetDown) logged++;
            Assert.That(logged, Is.EqualTo(1), "logged in the first step");
            core.Advance(new StickSample { HostUs = core.State.Step * FlightCore.StepUs });
            for (int i = 0; i < core.Events.Count; i++) Assert.That(core.Events[i].Kind, Is.Not.EqualTo(EventKind.SetDown), "once");
        }

        [Test]
        public void ARefusedStartOnTipsHeldByTheirGripComesToRest()
        {
            // Saturated crater spoil and 3 kg: the frame refuses the pose, and the drone settles on its canister with its tips 61 and
            // 97 mm deep, their faces lifted off and only the shafts' grip holding them. Until w25 that grip was a spring alone: the
            // drone rocked on its canister at 3.4 Hz for good (never at rest in the settle's 5 s, still 2.5°/s after 6 s more, 0.22° in
            // two unarmed seconds); the soil's damping over the gripped shaft stills it before the flight.
            DroneSpec spec = RepositoryDrone.Spec();
            Start r = Fly(spec, "crater_spoil", RainLevel.SevereThunderstorm, 3, 46, 2);
            var core = new FlightCore(Setup(spec, "crater_spoil", RainLevel.SevereThunderstorm, 3, 46));
            Assert.That(core.Contacts.StartOutcome, Is.EqualTo(SetDownOutcome.Refused));
            core.Advance(new StickSample { HostUs = 0 });
            double settled = double.NaN;
            for (int i = 0; i < core.Events.Count; i++)
                if (core.Events[i].Kind == EventKind.SetDown) settled = core.Events[i].C;
            Print($"settled after {settled:G4} s; tilt {r.Tilt:G3} deg; unarmed {r.Drop * 1e3:G3} mm down or up, {r.Sway * 1e3:G3} mm across, {r.Turn:G3} deg, "
                + (r.Bad ?? "no bad event"));
            Assert.That(settled, Is.GreaterThan(0).And.LessThan(FlightCore.SettleSteps * FlightCore.Dt), "at rest within the settle");
            Assert.That(r.Bad, Is.Null);
            Assert.That(r.Drop, Is.LessThan(StillDrop));
            Assert.That(r.Sway, Is.LessThan(StillSway));
            Assert.That(r.Turn, Is.LessThan(StillTurn));
        }

        // ---- The fiber's launch -----------------------------------------------------------------------------------------------

        static void AddLine(DroneSpec spec, FlightSetup setup)
        {
            setup.Tether = GoldenFlights.TetherFor(spec, TetherScenarios.Table());
            setup.TetherCoilPart = spec.Coil.Part;
            setup.TetherSpoolMass = spec.Coil.SpoolMass;
        }

        [Test]
        public void TheFibersLaunchNeverThrows()
        {
            // What R does, many times: the storm's saturated sod with the line, 2 kg, a seed each; then starts far from any ground
            // pose (model 110's runaway set-downs left the drone 7.4·10¹³ m up or on its back, and the launch threw).
            DroneSpec spec = RepositoryDrone.Spec();
            var errors = new List<string>();
            var outcomes = new int[4];
            for (ulong seed = 1; seed <= 60; seed++)
            {
                FlightSetup setup = Setup(spec, "meadow_sod", RainLevel.SevereThunderstorm, 2, seed);
                AddLine(spec, setup);
                try
                {
                    var core = new FlightCore(setup);
                    if (core.Contacts.StartOutcome == SetDownOutcome.None) errors.Add("seed " + seed + ": not set down");
                    outcomes[(int)core.Contacts.StartOutcome]++;
                }
                catch (Exception e)
                {
                    errors.Add("seed " + seed + ": " + e.GetType().Name + ": " + e.Message);
                }
            }
            Print($"saturated sod, 2 kg, the line, 60 seeds: {outcomes[1]} on the four tips, {outcomes[2]} on the frame, {outcomes[3]} refused and settled");
            double stand = SoilScenarios.Standing(spec);
            var wild = new (string Name, Double3 At, Quat Turn)[]
            {
                ("7.4e13 m up", new Double3(0, 7.4e13, 0), Quat.Identity),
                ("1e9 m up", new Double3(0, 1e9, 0), Quat.Identity),
                ("on its back", new Double3(0, stand + 0.2, 0), new Quat(1, 0, 0, 0)),
                ("75 deg nose down", new Double3(0, stand + 0.3, 0), new Quat(0.6087614290087207, 0, 0, 0.7933533402912352)),
                ("far out", new Double3(4e5, stand, -4e5), Quat.Identity),
            };
            foreach (var w in wild)
            {
                FlightSetup setup = Setup(spec, "meadow_sod", RainLevel.SevereThunderstorm, 2, 7);
                AddLine(spec, setup);
                setup.StartPosition = w.At;
                setup.StartAttitude = w.Turn;
                try
                {
                    var core = new FlightCore(setup);
                    Print($"{w.Name}: set-down {core.Contacts.StartOutcome}, the line {core.Tether.Chain.Count} nodes");
                }
                catch (Exception e)
                {
                    errors.Add(w.Name + ": " + e.GetType().Name + ": " + e.Message);
                }
            }
            for (int i = 0; i < errors.Count; i++) Print("  " + errors[i]);
            Assert.That(errors, Is.Empty);
        }
    }
}
