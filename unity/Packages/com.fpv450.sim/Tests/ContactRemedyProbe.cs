using System;
using System.Collections.Generic;
using System.Globalization;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;
using NUnit.Framework;
using static Fpv450.Sim.Tests.ContactStepScenarios;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// w26-contact-step 1.15's comparison of the two candidates (removed with the loser): each drop of the proof at 1 ms in model 118's
    /// one pass (M), in four passes (candidate a, A) and in one pass with the half-step damper (candidate b, B) against the 1/16 ms
    /// reference (R16), the reference against 1/64 ms (R64), the stiff leg under each, the undamped heave's amplitude per cycle under
    /// each, and the tip's series solve's residual at 1 ms and 1/16 ms. Explicit: printed, not judged.
    /// </summary>
    [Explicit("1.15's candidates' comparison, printed")]
    public sealed class ContactRemedyProbe
    {
        static void Print(string s) => TestContext.Progress.WriteLine(s);

        static string F(double x, string f = "0.000") => x.ToString(f, CultureInfo.InvariantCulture);

        static string Row(in Landing r) =>
            $"peak {F(r.PeakLoad, "0.00")} N, rebound {F(r.Rebound, "0.00000")} m/s, deepest {F(r.Deepest * 1e3)} mm, rest sink {F(r.RestSink * 1e3)} mm, "
            + $"slide {F(r.Slide * 1e3, "0.00")} mm, rest {F(r.Rest)} s, crashes {r.Crashes}, tunnels {r.Tunnels}, lost {r.Lost}";

        static double Share(double a, double b) => b == 0 ? (a == 0 ? 0 : double.PositiveInfinity) : (a - b) / Math.Abs(b);

        static string Gaps(in Landing a, in Landing b) =>
            $"peak {F(100 * Share(a.PeakLoad, b.PeakLoad), "+0.00;-0.00")} %, rebound {F(100 * Share(a.Rebound, b.Rebound), "+0.00;-0.00")} %, "
            + $"deepest {F((a.Deepest - b.Deepest) * 1e3, "+0.000;-0.000")} mm, rest sink {F((a.RestSink - b.RestSink) * 1e3, "+0.000;-0.000")} mm, "
            + $"slide {F((a.Slide - b.Slide) * 1e3, "+0.00;-0.00")} mm, rest {F((a.Rest - b.Rest) * 1e3, "+0;-0")} ms";

        [Test]
        public void EveryDrop()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            int passM = 0, passA = 0, passB = 0;
            for (int i = 0; i < Drops.Length; i++)
            {
                DropCase d = Drops[i];
                Landing r16 = Fly(spec, d, 16, passes: 1), r64 = Fly(spec, d, 64, passes: 1);
                Landing m = Fly(spec, d, 1, passes: 1), a = Fly(spec, d, 1), b = Fly(spec, d, 1, passes: 1, halfStep: true);
                Print($"{d}");
                Print($"  R16 {Row(r16)}");
                Print($"  R64 {Row(r64)}");
                Print($"  M   {Row(m)}");
                Print($"  A   {Row(a)}");
                Print($"  B   {Row(b)}");
                Print($"  R16 against R64: {Gaps(r16, r64)}; misses: {string.Join("; ", Misses(r16, r64))}");
                foreach (var (name, x) in new[] { ("M", m), ("A", a), ("B", b) })
                {
                    List<string> miss = Misses(x, r16);
                    if (x.Crashes + x.Tunnels + x.Lost > 0) miss.Add("crash, tunnel or lost events");
                    Print($"  {name} against R16: {Gaps(x, r16)}; {(miss.Count == 0 ? "PASS" : "FAIL: " + string.Join("; ", miss))}");
                    if (miss.Count == 0)
                    {
                        if (name == "M") passM++;
                        else if (name == "A") passA++;
                        else passB++;
                    }
                }
            }
            Print($"drops within every tolerance of R16: model 118 {passM}/11, candidate (a) {passA}/11, candidate (b) {passB}/11");
        }

        [Test]
        public void TheStiffLeg()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            DropCase d = Drops[4];
            Landing r16 = Fly(spec, d, 16, 64, passes: 1);
            Landing m = Fly(spec, d, 1, 64, passes: 1), a = Fly(spec, d, 1, 64), b = Fly(spec, d, 1, 64, passes: 1, halfStep: true);
            Print($"{d}, the legs 64 times stiffer");
            Print($"  R16 {Row(r16)}");
            foreach (var (name, x) in new[] { ("M", m), ("A", a), ("B", b) })
                Print($"  {name}   {Row(x)}; against R16: {Gaps(x, r16)}; peak {(Agrees(x.PeakLoad, r16.PeakLoad, 0.03, 0) ? "agrees" : "FAILS")}");
            foreach (double scale in new[] { 128.0, 256.0 })
            {
                Landing r = Fly(spec, d, 16, scale, passes: 1), x = Fly(spec, d, 1, scale);
                Print($"  the legs {scale:0} times stiffer: R16 {Row(r)}");
                Print($"  the legs {scale:0} times stiffer: A   {Row(x)}; against R16: {Gaps(x, r)}; peak {(Agrees(x.PeakLoad, r.PeakLoad, 0.03, 0) ? "agrees" : "FAILS")}");
            }
        }

        /// <summary>The heave on four tips on asphalt with every damper of the chain at 0 (the leg's along and across): from 0.35 mm
        /// into the floor at rest, two seconds; its amplitude (the centre of mass's swing, peak to trough, the extremes by a parabola
        /// through the samples at every millisecond) per cycle over the first and last five cycles.</summary>
        [Test]
        public void TheUndampedHeave()
        {
            foreach (var (name, passes, half) in new[] { ("M (model 118, one pass)", (int?)1, false), ("A (four passes)", (int?)null, false), ("B (half-step damper)", (int?)1, true) })
            {
                List<double> y = Heave(passes, half, 2.0);
                List<double> swings = Swings(y);
                int n = swings.Count;
                double first = 0, last = 0;
                for (int k = 0; k < 10; k++)
                {
                    first += swings[k];
                    last += swings[n - 10 + k];
                }
                double cycles = (n - 10) / 2.0, perCycle = Math.Pow(last / first, 1 / cycles);
                Print($"{name}: {n} half-cycles in 2 s, the first swing {F(swings[0] * 1e3, "0.00000")} mm, the last {F(swings[n - 1] * 1e3, "0.00000")} mm; "
                    + $"amplitude per cycle {F(perCycle, "0.000000")} over {F(cycles, "0.0")} cycles");
            }
        }

        static List<double> Heave(int? passes, bool half, double seconds)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            ContactSpec contacts = LegsAlike(spec.BuildContacts(spec.Nominal, materials, hash, SoilScenarios.Table()));
            contacts.LegDamping = 0;
            contacts.LegSideDampingRatio = 0;
            MassProperties body = spec.BuildMass(spec.Nominal).Properties;
            var model = new ContactModel(contacts, SoilScenarios.Floor("asphalt"), body.Mass, Moisture.Dry, random: new FlightRandom(0x450F)) { HalfStepDamper = half };
            var events = new StepEvents(StepEvents.ForContacts(contacts.Shapes.Length));
            var trace = new StepTrace();
            var s = new FlightState { Attitude = Quat.Identity };
            double low = double.PositiveInfinity;
            foreach (ContactShape sh in contacts.Shapes)
                if (sh.Role == ContactRole.Support) low = Math.Min(low, sh.A.Y - sh.Radius);
            s.Position = new Double3(0, -0.00035 - low, 0);
            model.Sense(s, ref s, events);
            events.Clear();
            var y = new List<double>();
            int steps = (int)(seconds / Dt + 0.5);
            for (int k = 0; k < steps; k++)
            {
                Double3 force = default, moment = default;
                FlightState was = s;
                model.Step(ref s, body, passes ?? model.Passes(s), ref force, ref moment, ref trace, events);
                s.Step++;
                model.Sense(was, ref s, events);
                events.Clear();
                y.Add((s.Position + s.Attitude.Rotate(body.CenterOfMass)).Y);
            }
            return y;
        }

        // Peak to trough between each pair of neighbouring extremes, each extreme the vertex of the parabola through it and its neighbours.
        static List<double> Swings(List<double> y)
        {
            var ext = new List<double>();
            for (int k = 1; k + 1 < y.Count; k++)
            {
                double a = y[k - 1], b = y[k], c = y[k + 1];
                if (b > a && b >= c || b < a && b <= c)
                {
                    double den = a - 2 * b + c;
                    ext.Add(den == 0 ? b : b - (a - c) * (a - c) / (8 * den));
                }
            }
            var swings = new List<double>();
            for (int k = 1; k < ext.Count; k++) swings.Add(Math.Abs(ext[k] - ext[k - 1]));
            return swings;
        }

        /// <summary>The tip's series solve (four safeguarded Newton steps from the last step's deflection): the largest residual
        /// |kN·x − b − F| over a drop, against the largest force, at 1 ms and at 1/16 ms, on each soil drop.</summary>
        [Test]
        public void TheTipsSolve()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            foreach (int i in new[] { 1, 2, 3, 5, 6, 7, 9 })
            {
                DropCase d = Drops[i];
                foreach (int n in new[] { 1, 16 })
                {
                    MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
                    ContactSpec contacts = LegsAlike(spec.BuildContacts(spec.Nominal, materials, hash, SoilScenarios.Table()));
                    MassProperties body = spec.BuildMass(spec.Nominal).Properties;
                    var model = new ContactModel(contacts, SoilScenarios.Floor(d.Surface), body.Mass, d.Moisture, random: new FlightRandom(0x450F), dt: Dt / n);
                    var events = new StepEvents(StepEvents.ForContacts(contacts.Shapes.Length));
                    var trace = new StepTrace();
                    double tilt = d.Tilt * Math.PI / 180, gap = 0.002;
                    var s = new FlightState { Attitude = new Quat(0, 0, Math.Sin(tilt / 2), Math.Cos(tilt / 2)) };
                    double low = double.PositiveInfinity;
                    foreach (ContactShape sh in contacts.Shapes)
                        if (sh.Role == ContactRole.Support) low = Math.Min(low, s.Attitude.Rotate(sh.A).Y - sh.Radius);
                    s.Position = new Double3(0, gap - low, 0);
                    s.Velocity = new Double3(0, -Math.Sqrt(d.Down * d.Down - 2 * 9.80665 * gap), d.Along);
                    model.Sense(s, ref s, events);
                    events.Clear();
                    double worst = 0, force = 0;
                    for (int k = 0; k < 2500 * n; k++)
                    {
                        Double3 f = default, m = default;
                        FlightState was = s;
                        model.Step(ref s, body, 1, ref f, ref m, ref trace, events);
                        if (k % n == n - 1) s.Step++;
                        model.Sense(was, ref s, events);
                        events.Clear();
                        for (int c = 0; c < 4; c++)
                        {
                            TipSoil t = model.TipOf(c);
                            if (!t.Engaged) continue;
                            worst = Math.Max(worst, Math.Abs(t.Residual));
                            force = Math.Max(force, Math.Abs(t.Force));
                        }
                    }
                    Print($"{d} at 1/{n} ms: the largest residual {worst:E2} N, the largest tip force {F(force, "0.00")} N");
                }
            }
        }
    }
}
