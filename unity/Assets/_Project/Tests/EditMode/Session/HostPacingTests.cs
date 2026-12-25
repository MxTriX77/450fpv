using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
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

        // One place decides the sim's threads (2.02): the host's policy is this machine's unless the variable names another's
        // processors, and Use puts it in force with the pacing asked for.
        [Test]
        public void TheThreadsVariableChoosesTheCounts()
        {
            foreach (string text in new[] { null, "", "  ", "0", "-4", "four", "4.5" })
                Assert.That(HostPacing.ParseThreads(text), Is.SameAs(HostThreads.Default), "'" + text + "'");
            HostThreads four = HostPacing.ParseThreads(" 4 ");
            Assert.That((four.Processors, four.BatchWorkers, four.WakeHelpers, four.Pacing), Is.EqualTo((4, 0, 1, FlightPacing.Spin)));

            string threads = Environment.GetEnvironmentVariable(HostPacing.ThreadsVariable), pacing = Environment.GetEnvironmentVariable(HostPacing.Variable);
            try
            {
                Environment.SetEnvironmentVariable(HostPacing.ThreadsVariable, "8");
                Environment.SetEnvironmentVariable(HostPacing.Variable, null);
                HostThreads used = HostPacing.Use();
                Assert.That(HostThreads.Current, Is.SameAs(used));
                Assert.That((used.Processors, used.BatchWorkers, used.WakeHelpers), Is.EqualTo((8, 1, 2)));
                Assert.That(HostPacing.Chosen, Is.True);
                Assert.That(HostPacing.Describe(used), Is.EqualTo("pacing: spin; threads for 8 logical processors: batch workers 1, wake grid helpers 2"));
            }
            finally
            {
                Environment.SetEnvironmentVariable(HostPacing.ThreadsVariable, threads);
                Environment.SetEnvironmentVariable(HostPacing.Variable, pacing);
                HostThreads.Current = null;
            }
        }

        // The process has one timer (2.01's review): while a thread waits on it another is refused at once, and spins, and the
        // first's wait runs its length. Unguarded, the second's would move the first's due time to its own.
        [Test]
        public void ASecondThreadIsRefusedTheWindowsWait()
        {
            WindowsWait wait = WindowsWait.Instance;
            if (wait == null) return; // off Windows: Park is Spin there
            const long LongUs = 50000;
            bool stop = false;
            long shortest = long.MaxValue, waits = 0;
            var first = new Thread(() =>
            {
                while (!Volatile.Read(ref stop))
                {
                    long t0 = Stopwatch.GetTimestamp();
                    if (!wait.Wait(LongUs)) continue; // the test's own thread has the timer
                    shortest = Math.Min(shortest, HostClock.TicksToUs(Stopwatch.GetTimestamp() - t0));
                    Interlocked.Increment(ref waits);
                }
            }) { IsBackground = true };
            first.Start();
            long refused = 0, until = HostClock.Instance.NowUs() + 20000000;
            while ((refused == 0 || Interlocked.Read(ref waits) < 5) && HostClock.Instance.NowUs() < until)
            {
                if (!wait.Wait(wait.LeastUs)) refused++;
                Thread.Yield();
            }
            Volatile.Write(ref stop, true);
            Assert.That(first.Join(20000), Is.True);
            TestContext.WriteLine(waits + " waits of " + LongUs + " us, the shortest " + shortest + " us; the second thread refused " + refused + " times");
            Assert.That(refused, Is.GreaterThan(0), "refused while the first waits");
            Assert.That(waits, Is.GreaterThanOrEqualTo(5));
            Assert.That(shortest, Is.GreaterThanOrEqualTo(LongUs - 2 * WindowsWait.TickUs), "no wait was cut short");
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
