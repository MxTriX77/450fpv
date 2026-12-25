using System.Diagnostics;
using System.Runtime.InteropServices;
using Fpv450.App.Session;
using Fpv450.Sim.Flight;
using NUnit.Framework;

namespace Fpv450.Tests.Session
{
    // flight-threads, "Flight pacing is a host policy" (r2-flight-threads 2.01), the host's half: what the environment's
    // variable asks for, Park only where the host can wait, and the Windows wait itself: it refuses what it cannot wait and
    // gives the core up for what it can. How long its waits take on a machine is the tools' to measure, not a test's.
    public sealed class HostPacingTests
    {
        sealed class Stub : IHostWait
        {
            public long LeastUs => 123;
            public bool Wait(long us) => false;
        }

        [Test]
        public void TheVariableChoosesThePolicy()
        {
            var wait = new Stub();
            Assert.That(HostPacing.Default, Is.EqualTo("spin"), "Park becomes a default only by measurement (2.18)");
            foreach (string text in new[] { null, "", "  ", "spin", "SPIN", "batch", "park:", "park:fast", "park:-5" })
                Assert.That(HostPacing.Parse(text, wait), Is.SameAs(FlightPacing.Spin), "'" + text + "'");

            FlightPacing park = HostPacing.Parse(" Park ", wait);
            Assert.That((park.Parks, park.Wait, park.SpinUs, park.WorkerSpinUs, park.Name),
                Is.EqualTo((true, (IHostWait)wait, FlightPacing.DefaultSpinUs, 0L, "park, waits from 123 us, spin 50 us")));
            Assert.That(HostPacing.Parse("park:80", wait).Name, Is.EqualTo("park, waits from 123 us, spin 80 us"));

            // "No precise wait, no Park": a host with no wait flies Spin, whatever is asked.
            Assert.That(HostPacing.Parse("park", null), Is.SameAs(FlightPacing.Spin));
            Assert.That(HostPacing.Parse("park:80", null), Is.SameAs(FlightPacing.Spin));
        }

        [Test]
        public void TheWindowsWaitWaitsWholeInterrupts()
        {
            WindowsWait wait = WindowsWait.Instance;
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Assert.That(wait, Is.Null, "no wait off Windows: Park is Spin there");
                return;
            }
            Assert.That(wait, Is.Not.Null, "Windows 10 version 1803 and later has the high-resolution timer");
            Assert.That(wait.LeastUs, Is.EqualTo(WindowsWait.TickUs + WindowsWait.WakeUs));

            long t0 = Stopwatch.GetTimestamp();
            Assert.That(wait.Wait(wait.LeastUs - 1), Is.False, "under one interrupt: the caller spins");
            Assert.That(wait.Wait(0), Is.False);
            Assert.That(HostClock.TicksToUs(Stopwatch.GetTimestamp() - t0), Is.LessThan(100000), "a refusal does not wait");

            // A wait is never early by more than the interrupt's own grain and, on a machine at rest, about one interrupt
            // long; a loaded machine makes it late, so the bound above is only that it comes back.
            long least = long.MaxValue, most = 0;
            for (int i = 0; i < 50; i++)
            {
                t0 = Stopwatch.GetTimestamp();
                Assert.That(wait.Wait(1000), Is.True);
                long us = HostClock.TicksToUs(Stopwatch.GetTimestamp() - t0);
                if (us < least) least = us;
                if (us > most) most = us;
            }
            TestContext.WriteLine("50 waits asked 1000 us: " + least + " to " + most + " us");
            Assert.That(least, Is.GreaterThanOrEqualTo(100), "the timer is set 100 us out and never fires early");
            Assert.That(most, Is.LessThan(500000));
        }
    }
}
