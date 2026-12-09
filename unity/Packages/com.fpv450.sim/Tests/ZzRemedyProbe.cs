using System.Globalization;
using Fpv450.Sim.Flight;
using NUnit.Framework;
using static Fpv450.Sim.Tests.ContactStepScenarios;

namespace Fpv450.Sim.Tests
{
    public sealed class ZzRemedyProbe
    {
        static void Print(string s) => TestContext.Progress.WriteLine(s);
        static string D(in Landing r) => string.Format(CultureInfo.InvariantCulture,
            "peak {0:0.000} N, rebound {1:0.000000} m/s, deepest {2:0.000} mm, rest sink {3:0.000} mm, slide {4:0.00} mm, rest {5:0.000} s",
            r.PeakLoad, r.Rebound, r.Deepest * 1e3, r.RestSink * 1e3, r.Slide * 1e3, r.Rest);

        [TestCase(0)] [TestCase(4)] [TestCase(7)] [TestCase(8)] [TestCase(10)]
        public void Chains(int drop)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            DropCase d = Drops[drop];
            Print(d + " n1 s4:  " + D(Fly(spec, d, 1)));
            Print(d + " n4 s1:  " + D(Fly(spec, d, 4, subSteps: 1)));
            Print(d + " n16 s1: " + D(Fly(spec, d, 16, subSteps: 1)));
            Print(d + " n64 s1: " + D(Fly(spec, d, 64, subSteps: 1)));
        }
    }
}
