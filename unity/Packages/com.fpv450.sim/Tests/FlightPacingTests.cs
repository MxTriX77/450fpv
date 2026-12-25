using System;
using System.IO;
using System.Threading;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // flight-threads, "Flight pacing is a host policy" (r2-flight-threads 2.01; PLT-04, INP-04): the flight thread under Spin
    // and under Park on a host in virtual time (its clock and its wait the test's, the wait whole clock interrupts as the
    // Windows host's is), so what is read is the policy's and not the machine's: the same records bit for bit, the thread
    // parked on the host's wait, each step's start lag reported, 0 B a step, the log's host block naming the policy, and
    // Park asked of a host with no wait flying under Spin. The machine's own figures are the tools' to measure.
    public sealed class FlightPacingTests
    {
        const long StartUs = 1000000;
        const int Steps = 3000;

        // The host on the flight thread alone, in virtual time: a clock read takes ReadUs, a wait what the wait took, and,
        // as the input thread would, each report (every 500 µs) is in the inbox once its time has come. The clock stops at
        // the flight's end, so a flight is the same steps whenever its thread is stopped. The wait is the Windows wait's
        // shape (WindowsWait): the whole interrupts that fit, at least one, WokenUs after the last; late(n) is wait n's
        // extra time.
        sealed class VirtualHost : IHostClock, IHostWait
        {
            public const long ReadUs = 2, TickUs = 500, WakeUs = 60, WokenUs = 35, ReportUs = 500;
            public StickInbox Inbox;
            public Func<long, long> Late = n => 0;
            public long Waits, Refused, ShortestUs = long.MaxValue, LongestUs;
            readonly long _endUs = StartUs + Steps * FlightCore.StepUs - 1;
            long _now = StartUs - 1500, _report = StartUs - 2000;
            int _reports;

            public long NowUs() => Pass(ReadUs);

            public long LeastUs => TickUs + WakeUs;

            public bool Wait(long us)
            {
                if (us < LeastUs)
                {
                    Refused++;
                    return false;
                }
                if (_now >= _endUs) return false; // the flight is over: its thread spins until it is stopped
                if (us < ShortestUs) ShortestUs = us;
                if (us > LongestUs) LongestUs = us;
                Pass((us - WakeUs) / TickUs * TickUs + WokenUs + Late(Waits++));
                return true;
            }

            long Pass(long us)
            {
                _now = Math.Min(_now + us, _endUs);
                for (; _report <= _now; _reports++, _report += ReportUs) Inbox.TryWrite(Report(_reports, _report));
                return _now;
            }
        }

        // A report stream armed from the 50th with the throttle low, every axis moving from the 60th (FlightLogTests' pattern).
        static StickSample Report(int i, long hostUs) => new StickSample
        {
            HostUs = hostUs,
            Roll = (i * 37 % 1001 - 500) / 500.0,
            Pitch = (i * 53 % 1001 - 500) / 500.0,
            Yaw = (i * 71 % 1001 - 500) / 500.0,
            Throttle = i < 60 ? 0 : i * 29 % 1001 / 1000.0,
            Arm = i >= 50,
        };

        // On the flight thread: the records' and events' hash, and the bytes the thread allocated from its second step on (a
        // window from one step's record to the next's: the wait, the pass and the step).
        sealed class Watch : IFlightRecorder
        {
            public IFlightRecorder Inner;
            public ulong Hash = 0xCBF29CE484222325UL;
            public long Allocated, Hitches;
            readonly byte[] _record = new byte[LogFormat.StepSize], _event = new byte[LogFormat.EventSize];
            long _before;

            public void RecordStep(in FlightState state, in StickSample stick, in StepTrace trace, StepEvents events)
            {
                if (state.Step == 1) GC.Collect(); // empties the thread's allocation chunk (FlightLogTests.FlySlow's note)
                else Allocated += AllocProbe.After(_before);
                LogFormat.EncodeStep(_record, state, stick, trace);
                Hash = GoldenFlights.Fnv(Hash, _record, 0, _record.Length);
                for (int i = 0; i < events.Count; i++)
                {
                    LogFormat.EncodeEvent(_event, state.Step, events[i]);
                    Hash = GoldenFlights.Fnv(Hash, _event, 0, _event.Length);
                }
                Inner.RecordStep(state, stick, trace, events);
                _before = AllocProbe.Before();
            }

            public void RecordHitch(in Hitch hitch)
            {
                Hitches++;
                Inner.RecordHitch(hitch);
            }
        }

        sealed class Flown
        {
            public byte[] Log;
            public ulong Hash;
            public long Allocated, Hitches;
            public StepTimeSummary Lags;
            public FlightPacing Pacing;
            public VirtualHost Host;
        }

        static FlightSetup Setup(DroneSpec spec) => new FlightSetup
        {
            Seed = 0x450F,
            World = FlightWorld.Floor(),
            Mass = spec.BuildMass(spec.Nominal),
            Propulsion = spec.BuildPropulsion(),
            Aero = spec.BuildAero(),
            Wind = WindSetup.Of(WindLevel.Windy),
            StartPosition = new Double3(0, 100, 0),
            StartVelocity = new Double3(3, 20, -1),
            StartBodyRate = new Double3(2, -1, 0.5),
            StartPackCharge = 0.8,
        };

        // The scripted flight's 3 s on the flight thread under the policy `pacing` makes of the virtual host's wait (the ring
        // holds the flight whole, so no wait depends on the flush worker).
        static Flown Fly(Func<IHostWait, FlightPacing> pacing, Func<long, long> late = null)
        {
            var host = new VirtualHost();
            if (late != null) host.Late = late;
            HostThreads before = HostThreads.Current;
            HostThreads.Current = before.With(pacing(host));
            try
            {
                DroneSpec spec = BootstrapDrone.Spec();
                FlightSetup setup = Setup(spec);
                var core = new FlightCore(setup);
                LogHeader header = LogHeader.For(setup, core);
                header.Build = "simtests";
                header.Isa = "test";
                header.WorldId = "floor";
                header.SetDrone(spec, spec.Nominal);
                var log = new MemoryStream();
                var recorder = new FlightRecorder(log, header, 1 << 24, ownsStream: false);
                var inbox = host.Inbox = new StickInbox();
                var watch = new Watch { Inner = recorder };
                var scheduler = new FlightScheduler(core, inbox, new PoseBuffer(), host, watch);
                scheduler.Start(StartUs);
                for (int ms = 0; core.State.Step < Steps && scheduler.Fault == null && ms < 120000; ms++) Thread.Sleep(1);
                scheduler.Stop();
                Assert.That(scheduler.Fault, Is.Null);
                Assert.That(core.State.Step, Is.EqualTo(Steps), "the clock stops at the flight's end");
                recorder.Close(inbox.Dropped, scheduler.Times.Summary());
                Assert.That(recorder.Fault, Is.Null);
                return new Flown
                {
                    Log = log.ToArray(), Hash = watch.Hash, Allocated = watch.Allocated, Hitches = watch.Hitches, Lags = scheduler.Lags.Summary(),
                    Pacing = scheduler.Pacing, Host = host,
                };
            }
            finally
            {
                HostThreads.Current = before;
            }
        }

        static FlightWorld OpenWorld(string id) => id == "floor" ? FlightWorld.Floor() : null;

        [Test]
        public void SpinIsTheDefault()
        {
            FlightPacing spin = HostThreads.Current.Pacing;
            Assert.That(spin, Is.SameAs(FlightPacing.Spin));
            Assert.That((spin.Parks, spin.Wait, spin.Name, spin.WorkerSpinUs), Is.EqualTo((false, (IHostWait)null, HostState.Spin, 3000L)),
                "the build before: no wait, and the wind's worker spins 3 ms for its next batch");
            Assert.That(HostThreads.Default.With(null).Pacing, Is.SameAs(FlightPacing.Spin), "no pacing is Spin");
        }

        // "Park changes no result", "The start lag is reported" and "The log names the policy": the same flight under Spin and
        // under Park, the wait on time.
        [Test]
        public void ParkChangesNoResult()
        {
            Flown spin = Fly(wait => FlightPacing.Spin);
            Flown park = Fly(wait => FlightPacing.Park(wait));
            TestContext.WriteLine($"spin 0x{spin.Hash:X16}: start lags {spin.Lags}; park 0x{park.Hash:X16}: {park.Host.Waits} waits of "
                + $"{park.Host.ShortestUs} to {park.Host.LongestUs} us asked, start lags {park.Lags}");
            Assert.That(park.Hash, Is.EqualTo(spin.Hash), "every record and event, bit for bit");
            Assert.That((spin.Hitches, park.Hitches), Is.EqualTo((0L, 0L)));

            // Spin never touches the wait. Park waits once a step: one interrupt of the millisecond, then it spins to the step.
            Assert.That((spin.Pacing, spin.Host.Waits, spin.Host.Refused), Is.EqualTo((FlightPacing.Spin, 0L, 0L)));
            Assert.That(park.Pacing.Parks, Is.True);
            Assert.That(park.Host.Waits, Is.InRange(Steps, Steps + 3), "a wait a step, and the lead before step 0");
            Assert.That(park.Host.Refused, Is.Zero, "never asked for less than the host's least");
            Assert.That(park.Host.ShortestUs, Is.GreaterThanOrEqualTo(park.Host.LeastUs));
            Assert.That(park.Host.LongestUs, Is.LessThanOrEqualTo(FlightCore.StepUs), "a step at most a wait, so a stop is seen within one");

            // Each step starts within a few clock reads of its host time under both.
            foreach (Flown f in new[] { spin, park })
            {
                Assert.That((f.Lags.Count, f.Lags.Overruns), Is.EqualTo(((long)Steps, 0L)));
                Assert.That(f.Lags.MaxUs, Is.InRange(1, 4 * VirtualHost.ReadUs), "a pass's reads of the clock");
                Assert.That(f.Allocated, Is.Zero, "0 B a step after the first, the waits between" + AllocProbe.Report());
            }

            // The log's host block names each policy, at the start and at the close, and both logs replay under Spin.
            foreach (Flown f in new[] { spin, park })
            {
                FlightSummary s = FlightSummary.Read(new MemoryStream(f.Log));
                Assert.That(s.Complete, s.CutReason);
                string name = f == spin ? "spin" : "park, waits from 560 us, spin 50 us";
                Assert.That((s.Header.Host.Pacing, s.Closing.Host.Pacing, f.Pacing.Name), Is.EqualTo((name, name, name)));
                var text = new StringWriter();
                s.Print(text);
                StringAssert.Contains("; pacing " + name + "; threads beside the flight's:", text.ToString());
                Assert.That(HostThreads.Current.Pacing, Is.SameAs(FlightPacing.Spin));
                ReplayResult r = FlightReplay.Run(new MemoryStream(f.Log), OpenWorld, BootstrapDrone.Spec().ContentHash);
                Assert.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), r.Message);
                Assert.That(r.Steps, Is.EqualTo(Steps));
            }
        }

        // A wait that comes back late moves when its step starts, which the lags report, and nothing else: every tenth wait
        // 700 µs late (a second interrupt and more), and three of them 2.3 ms late, each a catch-up pass of two steps.
        [Test]
        public void ALateWaitMovesAStepsStartAndNoResult()
        {
            Flown spin = Fly(wait => FlightPacing.Spin);
            Flown park = Fly(wait => FlightPacing.Park(wait), n => n % 1000 == 500 ? 2300 : n % 10 == 5 ? 700 : 0);
            TestContext.WriteLine($"park with late waits: {park.Host.Waits} waits, {park.Hitches} hitches, start lags {park.Lags}");
            Assert.That(park.Hash, Is.EqualTo(spin.Hash), "every record and event, bit for bit");
            Assert.That(park.Hitches, Is.EqualTo(3), "a wait past the next step's host time: one pass runs both");
            // A wait of one interrupt takes 535 µs of the 940 or so before the spin; 700 µs late it ends 250 µs past the step's
            // host time, and 2.3 ms late 1.85 ms past it, the step after that one starting 0.85 ms late in the same pass.
            Assert.That(park.Lags.Count, Is.EqualTo((long)Steps));
            Assert.That(park.Lags.P50Us, Is.InRange(1, 4 * VirtualHost.ReadUs));
            Assert.That(park.Lags.P99Us, Is.InRange(230, 300));
            Assert.That(park.Lags.MaxUs, Is.InRange(1800, 1900));
            Assert.That(park.Lags.Overruns, Is.EqualTo(3), "starts over 1 ms late");
            Assert.That(park.Allocated, Is.Zero, "0 B a step after the first" + AllocProbe.Report());
            ReplayResult r = FlightReplay.Run(new MemoryStream(park.Log), OpenWorld, BootstrapDrone.Spec().ContentHash);
            Assert.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), r.Message);
        }

        // "No precise wait, no Park": Park asked of a host that supplies no wait is Spin, in the thread and in the log.
        [Test]
        public void ParkWithoutAWaitIsSpin()
        {
            Assert.That(FlightPacing.Park(null), Is.SameAs(FlightPacing.Spin));
            Flown f = Fly(wait => FlightPacing.Park(null));
            Assert.That((f.Pacing, f.Host.Waits, f.Host.Refused), Is.EqualTo((FlightPacing.Spin, 0L, 0L)));
            FlightSummary s = FlightSummary.Read(new MemoryStream(f.Log));
            Assert.That((s.Header.Host.Pacing, s.Closing.Host.Pacing), Is.EqualTo((HostState.Spin, HostState.Spin)));
        }

        // A host whose wait is coarser than what a step leaves never waits inside a flight: its thread spins, as under Spin.
        [Test]
        public void AWaitTooCoarseForAStepIsNeverAsked()
        {
            Flown f = Fly(wait => FlightPacing.Park(wait, FlightCore.StepUs - VirtualHost.TickUs)); // 500 µs of spin: under 560 are left
            Assert.That(f.Pacing.Name, Is.EqualTo("park, waits from 560 us, spin 500 us"));
            Assert.That(f.Host.Refused, Is.Zero);
            Assert.That(f.Host.Waits, Is.LessThanOrEqualTo(3), "the lead before step 0 alone");
            Assert.That((f.Lags.Count, f.Lags.Overruns), Is.EqualTo(((long)Steps, 0L)));
        }

        // The log holds the policy's name as the core made it, on any machine: a machine or a user named like a word of it would
        // otherwise have it withheld (HostState.Clean), as a host's own text with that word still is; so is a path under it.
        [Test]
        public void TheLogHoldsThePolicysName()
        {
            string name = FlightPacing.Park(new VirtualHost(), 80).Name;
            Assert.That(name, Is.EqualTo("park, waits from 560 us, spin 80 us"));
            Assert.That(name.Length, Is.LessThanOrEqualTo(HostState.MaxText));
            Assert.That(HostState.Clean(name), Is.EqualTo(name));
            Assert.That(HostState.Clean(name, "WAITS", "park"), Is.EqualTo(name), "a machine named waits, a user named park");
            Assert.That(HostState.Clean(HostState.Spin, "spin", "spin"), Is.EqualTo(HostState.Spin));
            Assert.That(HostState.Clean("it waits", "WAITS", null), Is.EqualTo(HostState.Withheld), "that machine's name in a host's text");
            Assert.That(HostState.Clean("park, C:\\Users\\someone"), Is.EqualTo(HostState.Withheld));
            Assert.That(FlightPacing.Park(new VirtualHost(), -5).SpinUs, Is.Zero, "no spin under none");
        }
    }
}
