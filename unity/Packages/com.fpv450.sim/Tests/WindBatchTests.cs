using System;
using Fpv450.Sim.Control;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tether;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // The step's wind on the field's batch worker (WindBatch, p7d-tether 1.13: the hubs', the drag's and the record's points
    // at the step's start and the line's nodes): a flight with it and one with every point evaluated on the flight thread
    // give the same records and events, bit for bit, and the worker does take points.
    public sealed class WindBatchTests
    {
        // The test range's houses' start (D-077), legs on, the map's own Severe wind and the line: 4 s off the skids and up.
        [Test]
        public void TheLinesWindOnTheWorkerIsTheSameBitsAsOnTheFlightThread()
        {
            ulong worker = Fly(true, out long byWorker, out long byCaller, out int nodes);
            ulong serial = Fly(false, out _, out _, out _);
            TestContext.Progress.WriteLine($"0x{worker:X16} with the worker ({byWorker} points on it, {byCaller} on the flight thread, "
                + $"{nodes} nodes at the end), 0x{serial:X16} without");
            Assert.That(worker, Is.EqualTo(serial));
            Assert.That(byWorker + byCaller, Is.GreaterThan(4000 * 3), "the step's wind went through the batch");
        }

        // flight-threads, "Park changes no result" (r2-flight-threads 2.01): under Park the worker sleeps on its event between
        // batches, so every step's Post wakes it and the flight thread takes what the worker has not woken for. The same flight,
        // the same bits; the worker still takes points.
        [Test]
        public void TheLinesWindIsTheSameBitsWithTheWorkerParked()
        {
            ulong spun = Fly(true, out long spunByWorker, out long spunByCaller, out _);
            ulong parked, serial;
            long byWorker, byCaller;
            HostThreads.Current = Parked();
            try
            {
                Assert.That(HostThreads.Current.Pacing.WorkerSpinUs, Is.Zero, "no spin for the next batch");
                parked = Fly(true, out byWorker, out byCaller, out _);
                serial = Fly(false, out _, out _, out _);
            }
            finally
            {
                HostThreads.Current = null;
            }
            TestContext.Progress.WriteLine($"0x{parked:X16} with the worker parked between batches ({byWorker} points on it, {byCaller} on the flight thread), "
                + $"0x{spun:X16} with it spinning ({spunByWorker} and {spunByCaller}), 0x{serial:X16} without");
            Assert.That((parked, serial), Is.EqualTo((spun, spun)));
            Assert.That(byWorker + byCaller, Is.EqualTo(spunByWorker + spunByCaller), "the same points through the batch");
            Assert.That(byWorker, Is.GreaterThan(0), "a woken worker takes points");
        }

        // flight-threads, "The same bits under every policy" (r2-flight-threads 2.02): the policies for 2, 4, 8 and 16 logical
        // processors, the first two with no batch worker: the flight thread evaluates every point itself.
        [Test]
        public void TheLinesWindIsTheSameBitsUnderEveryThreadPolicy()
        {
            var hashes = new ulong[4];
            var counts = new int[] { 2, 4, 8, 16 };
            var points = new long[4];
            try
            {
                for (int i = 0; i < counts.Length; i++)
                {
                    HostThreads.Current = HostThreads.For(counts[i]);
                    hashes[i] = Fly(true, out long byWorker, out long byCaller, out _);
                    points[i] = byWorker + byCaller;
                    TestContext.Progress.WriteLine($"0x{hashes[i]:X16} for {counts[i]} processors: {byWorker} points on the worker, {byCaller} on the flight thread");
                    if (HostThreads.Current.BatchWorkers == 0) Assert.That(byWorker, Is.Zero, "no worker");
                    else Assert.That(byWorker, Is.GreaterThan(0), "the worker takes points");
                }
            }
            finally
            {
                HostThreads.Current = null;
            }
            Assert.That(hashes, Is.All.EqualTo(hashes[3]));
            Assert.That(points, Is.All.EqualTo(points[3]), "the same points through the batch");
        }

        // One worker, parked: for 16 processors whatever the machine.
        static HostThreads Parked() => HostThreads.For(16).With(FlightPacing.Park(new NoWait()));

        // A host's wait for the policy's sake: it never waits, and counts what it was asked.
        internal sealed class NoWait : IHostWait
        {
            public long Asked;
            public long LeastUs => 1;

            public bool Wait(long us)
            {
                Asked++;
                return false;
            }
        }

        // The range's track start, legs on, in the map's own Severe wind (its wakes too), with the line.
        internal static FlightSetup Setup(out Double3 at)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            ContactSpec contacts = spec.BuildContacts(spec.Nominal, materials, hash);
            at = RangeScenarios.Start("track").Position + new Double3(0, ContactScenarios.Standing(contacts), 0);
            FlightSetup setup = ContactScenarios.Setup(spec, materials, hash, true, at);
            setup.World = new FlightWorld(RangeScenarios.World);
            setup.Wind = WindSetup.ForMap(RangeScenarios.World, WindLevel.Severe);
            setup.Asymmetry = spec.BuildAsymmetry();
            setup.Tether = TetherScenarios.Table();
            setup.TetherCoilPart = spec.Coil.Part;
            setup.TetherSpoolMass = spec.Coil.SpoolMass;
            return setup;
        }

        static ulong Fly(bool batch, out long byWorker, out long byCaller, out int nodes)
        {
            FlightSetup setup = Setup(out Double3 at);
            var core = new FlightCore(setup);
            WindBatch kept = core.WindBatch;
            Assert.That(kept, Is.Not.Null, "a field with a profile gives a flight with the line its batch");
            Assert.That(core.Tether.WindBatch, Is.SameAs(kept));
            if (!batch) core.WindBatch = null;
            var pilot = new SimPilot(core.Controller, at);
            var record = new byte[LogFormat.StepSize];
            var e = new byte[LogFormat.EventSize];
            ulong h = 0xCBF29CE484222325UL;
            for (int k = 0; k < 4000; k++)
            {
                StickSample stick;
                if (k < 16) stick = new StickSample { HostUs = k * FlightCore.StepUs, Arm = k >= 8 };
                else
                {
                    pilot.Target = at + new Double3(0, Math.Min(3, k * 0.001), 0);
                    stick = pilot.Sticks(core, k * FlightCore.StepUs);
                }
                core.Advance(stick);
                LogFormat.EncodeStep(record, core.State, stick, core.Trace);
                h = GoldenFlights.Fnv(h, record, 0, record.Length);
                for (int i = 0; i < core.Events.Count; i++)
                {
                    LogFormat.EncodeEvent(e, core.State.Step, core.Events[i]);
                    h = GoldenFlights.Fnv(h, e, 0, e.Length);
                }
            }
            byWorker = kept.ByWorker;
            byCaller = kept.ByCaller;
            nodes = core.Tether.Chain.Count;
            core.Wind.Dispose();
            return h;
        }
    }
}
