using System;
using System.Collections.Generic;
using System.Globalization;
using Fpv450.Sim.Flight;
using NUnit.Framework;
using static Fpv450.Sim.Tests.ContactStepScenarios;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// w26-contact-step 1.1 (design §4.2's proof, D-153): the contact chain alone (ContactModel and the rigid body under gravity, the legs
    /// alike, ContactStepScenarios.Fly) gives the same landing at 1 ms as at 1/16 ms within the spec's tolerances on its eleven drops, and
    /// the legs 64 times stiffer (the known-wrong) do not.
    /// </summary>
    public sealed class ContactStepTests
    {
        static void Print(string s) => TestContext.Progress.WriteLine(s);

        static string Describe(in Landing r) => string.Format(CultureInfo.InvariantCulture,
            "touch {0:0.000} m/s, peak {1:0.00} N, rebound {2:0.00000} m/s, deepest {3:0.000} mm, rest sink {4:0.000} mm, slide {5:0.00} mm, rest {6:0.000} s, crashes {7}, tunnels {8}",
            r.TouchSpeed, r.PeakLoad, r.Rebound, r.Deepest * 1e3, r.RestSink * 1e3, r.Slide * 1e3, r.Rest, r.Crashes, r.Tunnels);

        [TestCase(0, TestName = "AFinerStepChangesNothingAPilotCouldFeel(asphalt, 0.5 m/s)")]
        [TestCase(1, TestName = "AFinerStepChangesNothingAPilotCouldFeel(dry crust, 0.5 m/s)")]
        [TestCase(2, TestName = "AFinerStepChangesNothingAPilotCouldFeel(dry meadow sod, 0.5 m/s)")]
        [TestCase(3, TestName = "AFinerStepChangesNothingAPilotCouldFeel(saturated meadow sod, 0.5 m/s)")]
        [TestCase(4, TestName = "AFinerStepChangesNothingAPilotCouldFeel(asphalt, 1.0 m/s)")]
        [TestCase(5, TestName = "AFinerStepChangesNothingAPilotCouldFeel(dry crust, 1.0 m/s)")]
        [TestCase(6, TestName = "AFinerStepChangesNothingAPilotCouldFeel(dry meadow sod, 1.0 m/s)")]
        [TestCase(7, TestName = "AFinerStepChangesNothingAPilotCouldFeel(saturated meadow sod, 1.0 m/s)")]
        [TestCase(8, TestName = "AFinerStepChangesNothingAPilotCouldFeel(asphalt, 0.5 m/s with 0.3 m/s along)")]
        [TestCase(9, TestName = "AFinerStepChangesNothingAPilotCouldFeel(dry meadow sod, 0.5 m/s with 0.3 m/s along)")]
        [TestCase(10, TestName = "AFinerStepChangesNothingAPilotCouldFeel(asphalt, 0.5 m/s tilted 10°)")]
        public void AFinerStepChangesNothingAPilotCouldFeel(int drop)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            DropCase d = Drops[drop];
            Landing a = Fly(spec, d, 1), b = Fly(spec, d, 16);
            Print(d + " at 1 ms:    " + Describe(a));
            Print(d + " at 1/16 ms: " + Describe(b));
            Assert.That(b.TouchSpeed, Is.EqualTo(d.Down).Within(0.01), "the reference's touch");
            Assert.That(a.Crashes + a.Tunnels + b.Crashes + b.Tunnels, Is.Zero, "a crash or a tunnel");
            Assert.That(a.Lost + b.Lost, Is.Zero, "events the buffer refused");
            List<string> misses = Misses(a, b);
            Assert.That(misses, Is.Empty, string.Join("\n", misses));
        }

        [Test]
        public void TheProofCanFail()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double most = 0;
            foreach (DropCase d in Drops)
            {
                if (!d.Level) continue;
                Landing a = Fly(spec, d, 1, 64), b = Fly(spec, d, 16, 64);
                double share = Math.Abs(a.Rebound - b.Rebound) / Math.Abs(b.Rebound);
                most = Math.Max(most, share);
                Print(d + ", the legs 64 times stiffer: rebound " + a.Rebound.ToString("0.0000", CultureInfo.InvariantCulture) + " against "
                    + b.Rebound.ToString("0.0000", CultureInfo.InvariantCulture) + " m/s (" + (share * 100).ToString("0.0", CultureInfo.InvariantCulture) + " %)");
            }
            Assert.That(most, Is.GreaterThan(0.10), "no level drop's rebound tells 1 ms from 1/16 ms with the legs 64 times stiffer");
        }
    }
}
