using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // flight-threads, "One place decides the sim's threads" (r2-flight-threads 2.02; PLT-04): the policy's counts and priorities
    // for this laptop and for smaller machines, its hook called once a thread, the policy a flight is built under kept by its
    // threads and its log, and nothing else in the sim core counting processors or naming a priority. That no count changes a
    // result is WindBatchTests' and WakeGridTests' to show, and the goldens' under FPV450_THREADS.
    public sealed class HostThreadsTests
    {
        static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

        // "This laptop keeps its threads": what each thread was made with before the policy, on 16 logical processors.
        [Test]
        public void TheDevLaptopKeepsItsThreads()
        {
            HostThreads t = HostThreads.For(16);
            Assert.That((t.Processors, t.BatchWorkers, t.WakeHelpers, HostThreads.PlantHelpers, t.RegionCaches), Is.EqualTo((16, 1, 3, 3, 32)));
            Assert.That((t.Pacing, t.Pacing.WorkerSpinUs), Is.EqualTo((FlightPacing.Spin, 3000L)));
            Assert.That((t.PriorityOf(SimThread.Flight), t.PriorityOf(SimThread.Batch)), Is.EqualTo((ThreadPriority.Highest, ThreadPriority.Highest)));
            Assert.That((t.PriorityOf(SimThread.WakeGrid), t.PriorityOf(SimThread.WakeGridHelper)), Is.EqualTo((ThreadPriority.BelowNormal, ThreadPriority.BelowNormal)));
            Assert.That((t.PriorityOf(SimThread.PlantMean), t.PriorityOf(SimThread.PlantWash)), Is.EqualTo((ThreadPriority.BelowNormal, ThreadPriority.Normal)));
        }

        // The counts by logical processors (design 6's table), and the default this machine's own.
        [TestCase(1, 0, 0, 8)]
        [TestCase(2, 0, 0, 8)]
        [TestCase(3, 0, 0, 8)]
        [TestCase(4, 0, 1, 8)]
        [TestCase(5, 0, 1, 10)]
        [TestCase(6, 1, 2, 12)]
        [TestCase(8, 1, 2, 16)]
        [TestCase(11, 1, 2, 22)]
        [TestCase(12, 1, 3, 24)]
        [TestCase(32, 1, 3, 64)]
        public void ASmallerMachineStartsFewerThreads(int processors, int batchWorkers, int wakeHelpers, int regionCaches)
        {
            HostThreads t = HostThreads.For(processors);
            Assert.That((t.Processors, t.BatchWorkers, t.WakeHelpers, t.RegionCaches), Is.EqualTo((processors, batchWorkers, wakeHelpers, regionCaches)));
        }

        [Test]
        public void TheDefaultIsThisMachines()
        {
            HostThreads machine = HostThreads.For(Environment.ProcessorCount), t = HostThreads.Default;
            Assert.That((t.Processors, t.BatchWorkers, t.WakeHelpers, t.Pacing), Is.EqualTo((machine.Processors, machine.BatchWorkers, machine.WakeHelpers, FlightPacing.Spin)));
            Assert.That(HostThreads.Current, Is.SameAs(HostThreads.Default));
            try
            {
                HostThreads.Current = HostThreads.For(2);
                Assert.That(HostThreads.Current.Processors, Is.EqualTo(2));
            }
            finally
            {
                HostThreads.Current = null;
            }
            Assert.That(HostThreads.Current, Is.SameAs(HostThreads.Default), "no policy is the default");
            Assert.Throws<ArgumentOutOfRangeException>(() => new HostThreads(16, HostThreads.MaxBatchWorkers + 1, 3), "more workers than the batch can run");
        }

        // A map sizes its region caches from the policy in force as it loads.
        [Test]
        public void AMapMakesThePolicysRegionCaches()
        {
            try
            {
                foreach (int processors in new[] { 4, 12 })
                {
                    HostThreads.Current = HostThreads.For(processors);
                    MapWorld map = MapWorld.Load(RangeScenarios.Root, "test-range");
                    var caches = (Array)typeof(MapWorld).GetField("_regions", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(map);
                    Assert.That(caches.Length, Is.EqualTo(HostThreads.Current.RegionCaches), processors + " processors");
                }
            }
            finally
            {
                HostThreads.Current = null;
            }
        }

        // The hook's calls: the role, and the thread that made each.
        sealed class Hook
        {
            readonly List<(SimThread Role, string Name, ThreadPriority Priority, long Step)> _calls = new List<(SimThread, string, ThreadPriority, long)>();
            public FlightCore Core;

            public void Started(SimThread role)
            {
                lock (_calls) _calls.Add((role, Thread.CurrentThread.Name, Thread.CurrentThread.Priority, Core != null ? Core.State.Step : 0));
            }

            public (SimThread Role, string Name, ThreadPriority Priority, long Step)[] Calls
            {
                get
                {
                    lock (_calls) return _calls.ToArray();
                }
            }
        }

        // The host's clock in virtual time, read by the flight thread alone: 10 µs a read, so a step's wait is there to be seen
        // however late the machine runs the thread.
        sealed class ReadClock : IHostClock
        {
            long _now;
            public long NowUs() => _now += 10;
        }

        // Flies the core on a flight thread of its own to step `to` or past it: a flight's start or its resume, its next step due
        // a step on. The pacing it flew.
        static FlightPacing FlyTo(FlightCore core, long to, IFlightRecorder log)
        {
            var scheduler = new FlightScheduler(core, new StickInbox(), new PoseBuffer(), new ReadClock(), log);
            scheduler.Start((1 - core.State.Step) * FlightCore.StepUs);
            for (int ms = 0; core.State.Step < to && scheduler.Fault == null && ms < 20000; ms++) Thread.Sleep(1);
            scheduler.Stop();
            Assert.That(scheduler.Fault, Is.Null);
            Assert.That(core.State.Step, Is.GreaterThanOrEqualTo(to), "the flight thread stepped");
            return scheduler.Pacing;
        }

        // "The hook is called once per thread": a flight with the line, over a map with wakes, on the laptop's counts. Each thread
        // calls it itself, before its first work, and has its role's priority by then.
        [Test]
        public void TheHookIsCalledOnceAThread()
        {
            var hook = new Hook();
            HostThreads.Current = new HostThreads(16, 1, 3, null, hook.Started);
            try
            {
                FlightCore core = hook.Core = new FlightCore(WindBatchTests.Setup(out _));
                FlyTo(core, 5, null);
                Assert.That(SpinWait.SpinUntil(() => hook.Calls.Length >= 6, Limit), Is.True, "six threads: " + string.Join(", ", hook.Calls));
                core.Wind.Dispose(); // its threads have ended: no call is still to come
                (SimThread Role, string Name, ThreadPriority Priority, long Step)[] calls = hook.Calls;
                Array.Sort(calls, (a, b) => a.Role.CompareTo(b.Role));
                TestContext.WriteLine(string.Join(", ", calls));
                Assert.That(Array.ConvertAll(calls, c => (c.Role, c.Name)), Is.EqualTo(new[]
                {
                    (SimThread.Flight, "fpv450 flight"),
                    (SimThread.Batch, "fpv450 wind batch"),
                    (SimThread.WakeGrid, "wake grid"),
                    (SimThread.WakeGridHelper, "wake grid helper"),
                    (SimThread.WakeGridHelper, "wake grid helper"),
                    (SimThread.WakeGridHelper, "wake grid helper"),
                }));
                foreach (var c in calls) Assert.That(c.Priority, Is.EqualTo(HostThreads.Default.PriorityOf(c.Role)), c.Name);
                Assert.That(calls[0].Step, Is.Zero, "the flight thread's call comes before its first step");
            }
            finally
            {
                HostThreads.Current = null;
            }
        }

        // A flight carries the policy it was built under (2.01's review): one set after that reaches neither its threads, a resumed
        // flight's too, nor its log's host block, at the start and at the close. So the log names what the threads flew.
        [Test]
        public void APolicySetAfterTheFlightIsBuiltReachesNeitherItsThreadsNorItsLog()
        {
            Hook flown = new Hook(), later = new Hook();
            var wait = new WindBatchTests.NoWait();
            var built = new HostThreads(4, 1, 1, FlightPacing.Park(wait, 80), flown.Started);
            HostThreads.Current = built;
            try
            {
                FlightSetup setup = WindBatchTests.Setup(out _);
                var core = new FlightCore(setup);
                HostThreads.Current = new HostThreads(16, 0, 3, null, later.Started);

                LogHeader header = LogHeader.For(setup, core);
                var log = new MemoryStream();
                var recorder = new FlightRecorder(log, header, FlightRecorder.DefaultCapacity, ownsStream: false);
                Assert.That(FlyTo(core, 5, recorder), Is.SameAs(built.Pacing));
                long asked = wait.Asked;
                Assert.That(asked, Is.GreaterThan(0), "the flight thread parks");
                Assert.That(FlyTo(core, core.State.Step + 5, recorder), Is.SameAs(built.Pacing), "resumed");
                Assert.That(wait.Asked, Is.GreaterThan(asked), "the resumed flight's thread parks");
                recorder.Close(0);
                Assert.That(recorder.Fault, Is.Null);

                Assert.That(core.Wind.Threads, Is.SameAs(built));
                Assert.That((core.WindBatch.Workers, core.Wind.Wakes.Helpers), Is.EqualTo((1, 1)));
                Assert.That(SpinWait.SpinUntil(() => flown.Calls.Length >= 5, Limit), Is.True, "two flight threads, the batch's, the wake grid's two");
                core.Wind.Dispose();
                Assert.That(flown.Calls.Length, Is.EqualTo(5));
                Assert.That(later.Calls, Is.Empty, "the later policy's hook");

                FlightSummary s = FlightSummary.Read(new MemoryStream(log.ToArray()));
                Assert.That(s.Complete, s.CutReason);
                foreach (HostState h in new[] { s.Header.Host, s.Closing.Host })
                    Assert.That((h.Pacing, h.UsableProcessors, h.WindWorkers, h.WakeThreads), Is.EqualTo(("park, waits from 1 us, spin 80 us", 4, 1, 2)));
            }
            finally
            {
                HostThreads.Current = null;
            }
        }

        // "The core does not count cores": nothing in the runtime but the policy reads the processor count, once, or names a
        // thread's priority.
        [Test]
        public void OnlyThePolicyCountsProcessorsAndNamesPriorities()
        {
            string runtime = StepPurityTests.RuntimeDirectory();
            string[] paths = Directory.GetFiles(runtime, "*.cs", SearchOption.AllDirectories);
            Assert.That(paths.Length, Is.GreaterThan(50), "the scan sees the runtime");
            var found = new List<string>();
            int counted = 0;
            foreach (string path in paths)
            {
                string relative = path.Substring(runtime.Length + 1).Replace('\\', '/');
                string code = StepPurityTests.StripCommentsAndLiterals(File.ReadAllText(path));
                int counts = Regex.Matches(code, @"\b\w*ProcessorCount\b").Count, priorities = Regex.Matches(code, @"\bThreadPriority\s*\.").Count;
                if (relative == "Flight/HostThreads.cs") counted = counts;
                else if (counts + priorities > 0) found.Add($"{relative}: {counts} processor counts, {priorities} priorities");
            }
            Assert.That(found, Is.Empty, string.Join("\n", found));
            Assert.That(counted, Is.EqualTo(1), "the policy's default reads it once");
        }
    }
}
