using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using Fpv450.Input.Radio;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using NUnit.Framework;

namespace Fpv450.Tests.Radio
{
    // tx-input (p6-input-app 1.5, design 3, INP-04): "Latency is measured" on a synthetic EdgeTX stream at 2 ms
    // (Tx12Stream's timing, played at its arrival stamps as a live device hands reports over), through the injector,
    // the input thread, the inbox and the flight thread on the repository's drone, in virtual time (VirtualHost): the
    // machine's own latency is radioprobe --latency's to measure. Both figures over 120 stick steps, each change's parts
    // explained: the 1 ms step, the 250 Hz RC link's frame, the RC smoothing with the throttle boost against Betaflight's
    // formulas, the ESC's lag against drone.json's. Then the figures in the log's header and summary, the first figure
    // again from the log's records alone, and the log replayed bit for bit. All of it under Spin and under Park on the
    // virtual host's wait (r2-flight-threads 2.01): pacing moves when a step starts, which the start lags report, and
    // neither figure nor any record.
    public sealed class LatencyTests
    {
        const int Changes = 120;
        const long StartUs = 1000000; // the stream's µs of step 0: a second of reports before the flight

        static readonly CultureInfo C = CultureInfo.InvariantCulture;

        // A host stall past the lag cap (p7h-step-budget 2.1), halfway through the changes: the steps then stand at another
        // phase to the reports, so to the RC link's frames.
        const long StallUs = 35000;

        // The test flight on the virtual host under Spin or Park, the policy in force for it alone.
        static LatencyTest Fly(DroneSpec spec, long stallUs, bool park, MemoryStream log, out VirtualHost host)
        {
            RecordedRadio radio = Tx12Stream.Make(0, StartUs + LatencyTest.DurationUs(Changes) + 100000);
            host = new VirtualHost(radio, StartUs, LatencyTest.DurationUs(Changes), stallUs);
            HostThreads.Current = HostThreads.Default.With(park ? FlightPacing.Park(host) : FlightPacing.Spin);
            try
            {
                return LatencyTest.Run(host, spec, FcSettings.Default, host, StartUs, Changes, log, "inputtests");
            }
            finally
            {
                HostThreads.Current = null;
            }
        }

        [TestCase(0L, false)]
        [TestCase(StallUs, false)]
        [TestCase(0L, true)]
        [TestCase(StallUs, true)]
        public void LatencyIsMeasuredOnASyntheticTx12(long stallUs, bool park)
        {
            DroneSpec spec = DroneSpec.Parse(File.ReadAllText(RepositoryFile("assets-src/drone/drone.json")));
            var log = new MemoryStream();
            LatencyTest t = Fly(spec, stallUs, park, log, out VirtualHost host);

            // The pacing: Spin never touches the host's wait; Park waits on it once a step. Either way every step's start
            // lag is reported, within a step of its host time but for the stall's.
            string pacing = park ? "park, waits from 300 us, spin 50 us" : "spin";
            TestContext.WriteLine("under " + t.Pacing + ": " + host.Waits + " waits; each step's start behind its host time " + t.StartLags);
            Assert.That(t.Pacing, Is.EqualTo(pacing));
            if (park) Assert.That(host.Waits, Is.InRange(t.Steps * 9 / 10, t.Steps + 120), "a wait a step, and those of the 50 ms before step 0");
            else Assert.That(host.Waits, Is.Zero);
            Assert.That(t.StartLags.Count, Is.EqualTo(t.Steps));
            Assert.That(t.StartLags.P99Us, Is.LessThan(FlightCore.StepUs), "a step starts within its millisecond");

            TestContext.WriteLine("'" + t.DeviceName + "': " + t.Steps + " steps, " + t.Hitches + " hitches, " + t.Dropped + " dropped; "
                + t.Intervals.Count + " report intervals before the flight, mean " + ((double)t.Intervals.SumUs / t.Intervals.Count / 1000).ToString("0.000", C) + " ms");
            TestContext.WriteLine(Changes + " changes, " + t.Timed + " timed, " + t.Limited + " at an ESC's current limit");
            TestContext.WriteLine("  to the first step: " + Spread(t.Figures.FirstStep));
            TestContext.WriteLine("  to the motor command (the ESCs' duty halfway): " + Spread(t.Figures.Motor));
            TestContext.WriteLine("  of which the RC frame's wait " + Spread(t.FrameWait) + ", the smoothing to the DShot command halfway "
                + Spread(t.Smoothing) + ", the ESC " + Spread(t.Esc));

            Assert.That(t.Timed, Is.EqualTo(Changes), "every change timed");
            Assert.That(t.Figures.Steps, Is.EqualTo(Changes));
            Assert.That((t.Limited, t.Dropped), Is.EqualTo((0, 0L)), "no ESC at its current limit, no report dropped");

            // Each change's parts. The first: by the timing contract, a report waits for the next 1 ms step. The frame: the
            // RC link takes the stick in force every 4th step, and 2 ms reports land on two of its four phases, on another
            // two once a drop has moved the steps.
            ExpectedChain(spec, out long smoothing, out long esc, out double cutoffHz);
            TestContext.WriteLine("  Betaflight's chain at " + cutoffHz + " Hz with the boost, then the ESC: the smoothing " + Ms(smoothing) + " ms, the ESC "
                + Ms(esc) + " ms");
            var waits = new HashSet<long>();
            int stalled = 0;
            for (int i = 0; i < t.Timed; i++)
            {
                Assert.That(t.MotorUs[i], Is.EqualTo(t.FirstStepUs[i] + t.FrameWaitUs[i] + t.SmoothingUs[i] + t.EscUs[i]));
                if (t.DroppedInUs[i] > 0)
                {
                    // A host stall past the lag cap while the change was timed (p7h-step-budget 2.1): the time dropped is
                    // latency the pilot would feel, in the parts it fell in, and nothing more.
                    stalled++;
                    TestContext.WriteLine("  change " + i + ": " + Ms(t.DroppedInUs[i]) + " ms dropped by the lag cap while it was timed; to the first step "
                        + Ms(t.FirstStepUs[i]) + ", to the motor command " + Ms(t.MotorUs[i]) + " ms");
                    Assert.That(t.FirstStepUs[i], Is.InRange(0, FlightCore.StepUs - 1 + t.DroppedInUs[i]), "change " + i + ": arrival to the first step, with the drop");
                    Assert.That(t.MotorUs[i], Is.LessThanOrEqualTo(4 * FlightCore.StepUs - 1 + smoothing + esc + 20 + t.DroppedInUs[i]), "change " + i + ": the motor command, with the drop");
                    Assert.That(waits.Count, Is.EqualTo(2), "2 ms reports on a 4 ms frame: two phases, up to the drop");
                    waits.Clear();
                    continue;
                }
                Assert.That(t.FirstStepUs[i], Is.InRange(0, FlightCore.StepUs - 1), "change " + i + ": arrival to the first step");
                waits.Add(t.FrameWaitUs[i]);
                Assert.That(t.FrameWaitUs[i] % FlightCore.StepUs, Is.EqualTo(0));
                Assert.That(t.FrameWaitUs[i], Is.InRange(0, 3 * FlightCore.StepUs), "change " + i + ": the frame's wait");
                Assert.That(t.SmoothingUs[i], Is.EqualTo(smoothing).Within(10), "change " + i + ": the RC smoothing against Betaflight's formulas");
                Assert.That(t.EscUs[i], Is.EqualTo(esc).Within(10), "change " + i + ": the ESC against its lag");
            }
            TestContext.WriteLine("  " + stalled + " changes met a drop; the frame waits seen after it: " + string.Join(", ", Sorted(waits)) + " us");
            Assert.That(waits.Count, Is.EqualTo(2), "2 ms reports on a 4 ms frame: two phases");
            Assert.That(stalled, Is.EqualTo(stallUs > 0 ? 1 : 0), "changes that met a drop");

            // The log: the figures in its header and its summary.
            byte[] bytes = log.ToArray();
            FlightSummary summary = FlightSummary.Read(new MemoryStream(bytes));
            Assert.That(summary.Complete, summary.CutReason);
            LogHeader h = summary.Header;
            Assert.That(h.StartHostUs, Is.EqualTo(StartUs));
            Assert.That(h.InputLatency, Is.Not.Null);
            Assert.That(h.InputLatency.Steps, Is.EqualTo(t.Figures.Steps));
            Assert.That(h.InputLatency.FirstStep, Is.EqualTo(t.Figures.FirstStep));
            Assert.That(h.InputLatency.Motor, Is.EqualTo(t.Figures.Motor));
            Assert.That(h.InputIntervals.Count, Is.InRange(450, 500), "the reports of the second before the header");
            Assert.That((double)h.InputIntervals.SumUs / h.InputIntervals.Count, Is.EqualTo(2000).Within(5));
            var text = new StringWriter();
            summary.Print(text, 0);
            TestContext.WriteLine(text.ToString());
            Assert.That((h.Host.Pacing, summary.Closing.Host.Pacing), Is.EqualTo((pacing, pacing)), "the log's host block names the policy");
            StringAssert.Contains("; pacing " + pacing + "; threads beside the flight's:", text.ToString());
            StringAssert.Contains("latency test: " + Changes + " stick steps, from each step report's arrival: to the first step that uses it p50 "
                + Ms(t.Figures.FirstStep.P50Us) + ", p99 " + Ms(t.Figures.FirstStep.P99Us), text.ToString());
            StringAssert.Contains("to the motor command (the ESCs' duty halfway through the change) p50 " + Ms(t.Figures.Motor.P50Us) + ", p99 "
                + Ms(t.Figures.Motor.P99Us), text.ToString());

            // The first figure from the records alone: each throttle change's step, its stick's stamp, the header's
            // step-0 time and the drops stamped up to that step (p7h-step-budget 2.1, a host stall past the 20 ms cap).
            // The first change (0 to Low) is the pattern's start and the last ends the last hold.
            List<LoggedEvent> drops = summary.Events.FindAll(e => e.Event.Kind == EventKind.Hitch && e.Event.Index == (byte)HitchCause.Drop);
            var ages = new List<long>();
            double throttle = 0;
            long droppedUs = 0;
            int d = 0;
            using (var r = new FlightLogReader(new MemoryStream(bytes)))
                while (r.Next())
                    if (r.Kind == LogFormat.StepBlock)
                    {
                        r.ReadStep(out LoggedStep s);
                        for (; d < drops.Count && drops[d].Step <= s.State.Step; d++) droppedUs += (long)drops[d].Event.B;
                        if (s.Stick.Throttle != throttle) ages.Add(h.StartHostUs + (s.State.Step - 1) * FlightCore.StepUs + droppedUs - s.Stick.HostUs);
                        throttle = s.Stick.Throttle;
                    }
            Assert.That(ages.Count, Is.EqualTo(Changes + 2));
            Assert.That(ages.GetRange(1, Changes), Is.EqualTo(t.FirstStepUs), "the first figure from the log's records and StartHostUs");

            ReplayResult replay = FlightReplay.Run(new MemoryStream(bytes), id => id == "floor" ? FlightWorld.Floor() : null, spec.ContentHash);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
        }

        // flight-threads, "Park changes no result": the same test flight under Spin and under Park, some of Park's waits late.
        // Both figures of every change and every step record are the same, and the Park log replays under Spin.
        [Test]
        public void ParkMovesNoFigureAndNoRecord()
        {
            DroneSpec spec = DroneSpec.Parse(File.ReadAllText(RepositoryFile("assets-src/drone/drone.json")));
            MemoryStream spinLog = new MemoryStream(), parkLog = new MemoryStream();
            LatencyTest spin = Fly(spec, 0, false, spinLog, out _);
            LatencyTest park = Fly(spec, 0, true, parkLog, out VirtualHost host);
            TestContext.WriteLine("spin: start lags " + spin.StartLags + "; park: " + host.Waits + " waits, " + park.Hitches + " hitches, start lags " + park.StartLags);
            Assert.That(park.Timed, Is.EqualTo(Changes));
            Assert.That(park.FirstStepUs, Is.EqualTo(spin.FirstStepUs), "arrival to the first step");
            Assert.That(park.MotorUs, Is.EqualTo(spin.MotorUs), "arrival to the motor command");
            Assert.That(park.Figures.FirstStep, Is.EqualTo(spin.Figures.FirstStep));
            Assert.That(park.Figures.Motor, Is.EqualTo(spin.Figures.Motor));
            Assert.That(park.StartLags.MaxUs, Is.GreaterThan(spin.StartLags.MaxUs), "a late wait starts its step late, and the lags say so");

            List<byte[]> a = Steps(spinLog.ToArray()), b = Steps(parkLog.ToArray());
            Assert.That(b.Count, Is.EqualTo(a.Count));
            for (int i = 0; i < a.Count; i++)
                for (int j = 0; j < a[i].Length; j++)
                    if (a[i][j] != b[i][j])
                        Assert.Fail("step record " + i + " differs at byte " + j);

            Assert.That(HostThreads.Current.Pacing, Is.SameAs(FlightPacing.Spin));
            ReplayResult replay = FlightReplay.Run(new MemoryStream(parkLog.ToArray()), id => id == "floor" ? FlightWorld.Floor() : null, spec.ContentHash);
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
        }

        // A log's step records, each as its bytes.
        static List<byte[]> Steps(byte[] log)
        {
            var steps = new List<byte[]>();
            using (var r = new FlightLogReader(new MemoryStream(log)))
                while (r.Next())
                    if (r.Kind == LogFormat.StepBlock)
                    {
                        r.ReadStep(out LoggedStep s);
                        var record = new byte[LogFormat.StepSize];
                        LogFormat.EncodeStep(record, s.State, s.Stick, s.Trace);
                        steps.Add(record);
                    }
            return steps;
        }

        // LatencyTest.Run's clock and radio in virtual time, so what the test reads is the timing contract's whatever the
        // machine does. Time moves only as Run's threads read the clock: the caller's reads bring it to 50 ms before the flight,
        // where Run builds the flight; from there the flight thread's do, each taking ReadUs. A read returns once the input
        // thread has delivered every report due by then, so a step never runs before a report that arrived ahead of it.
        // stallUs: one read of the flight thread's, halfway through the changes, takes that much more (a host stall).
        // Its wait (Park's, IHostWait) moves the time as a read does: 20 µs under what was asked, from LeastUs up, and every
        // 50th one 300 µs late.
        sealed class VirtualHost : IHostClock, IRadioDevice, IHostWait
        {
            const long ReadUs = 100; // the scheduler reads the clock 4 times a step, so it keeps up with its 1 ms

            readonly object _gate = new object();
            readonly Thread _caller = Thread.CurrentThread;
            readonly VirtualClock _clock = new VirtualClock();
            readonly RecordedRadio _radio;
            readonly long _buildUs, _stallAtUs, _endUs;
            long _stallUs;
            int _next;        // the recording's next report
            bool _delivering; // the input thread has a report and has not come back for the next

            public VirtualHost(RecordedRadio radio, long startUs, long durationUs, long stallUs)
            {
                _radio = radio;
                _radio.Clock = _clock;
                _buildUs = startUs - 50000;
                _stallAtUs = startUs + durationUs / 2;
                _stallUs = stallUs;
                _endUs = startUs + durationUs + 5000 + stallUs; // Run's end, and the steps a drop moves past it
            }

            bool Due => _next < _radio.Count && _radio.TimeOf(_next) <= _clock.Now;

            /// <summary>The waits the flight thread took.</summary>
            public long Waits;

            public long LeastUs => 300;

            public bool Wait(long us)
            {
                if (us < LeastUs) return false;
                lock (_gate)
                {
                    if (_clock.Now >= _endUs) return false; // Run's end: the thread spins until it is stopped
                    Pass(us - 20 + (++Waits % 50 == 0 ? 300 : 0));
                    return true;
                }
            }

            public long NowUs() => Pass(ReadUs);

            // The clock us later for the flight thread (the caller's reads take it to the flight's build), once every report
            // due by then is delivered.
            long Pass(long us)
            {
                lock (_gate)
                {
                    if (Thread.CurrentThread == _caller)
                    {
                        if (_clock.Now < _buildUs) _clock.Now = Math.Min(_clock.Now + 10000, _buildUs);
                    }
                    else
                    {
                        _clock.Now = Math.Min(_clock.Now + us, _endUs);
                        if (_clock.Now >= _stallAtUs)
                        {
                            _clock.Now += _stallUs;
                            _stallUs = 0;
                        }
                    }
                    long now = _clock.Now;
                    if (Due) Monitor.PulseAll(_gate);
                    while (_delivering || Due)
                        if (!Monitor.Wait(_gate, 60000)) throw new TimeoutException("the input thread took no report for 60 s");
                    return now;
                }
            }

            public string Name => _radio.Name;
            public InputSource Source => _radio.Source;
            public RadioAxis[] Axes => _radio.Axes;
            public int ButtonCount => _radio.ButtonCount;

            public RadioRead Read(RadioReport report, int timeoutMs)
            {
                lock (_gate)
                {
                    _delivering = false;
                    Monitor.PulseAll(_gate);
                    while (!Due)
                        if (!Monitor.Wait(_gate, timeoutMs)) return RadioRead.Timeout;
                    _delivering = true;
                    _next++;
                    return _radio.Read(report, 0);
                }
            }

            public void Dispose()
            {
            }
        }

        // A unit step of the throttle channel at an RC frame through Betaflight 4.5's chain, written out from its formulas
        // (common/filter.c pt1FilterGain and pt3FilterGain's order correction; rc.c's auto cutoff for the throttle;
        // mixer.c's throttle boost) at the 4 kHz loop, then drone.json's ESC filter at the loop's 250 µs, sampled as the
        // log samples them (each step's last loop) and crossed halfway as LatencyTest does: from the frame to the DShot
        // command halfway, and from there to the ESC's duty halfway.
        static void ExpectedChain(DroneSpec spec, out long smoothingUs, out long escUs, out double cutoffHz)
        {
            FcSettings s = FcSettings.Default;
            cutoffHz = Math.Max(15, (int)(250 * (1.5 / (1 + s.rc_smoothing_auto_factor_throttle / 10))));
            Assert.That(new FlightController(s, new bool[4]).ThrottleCutoffHz, Is.EqualTo(cutoffHz), "the model's throttle cutoff");
            double dt = 1.0 / 4000, tau = spec.BuildPropulsion().Motors[0].EscTau;
            double k3 = Gain(cutoffHz / Math.Sqrt(Math.Pow(2, 1.0 / 3) - 1), dt), kb = Gain(s.throttle_boost_cutoff, dt), boost = s.throttle_boost * 0.1;
            double a = 0, b = 0, x = 0, lpf = 0, e = 0;
            var command = new List<double> { 0 };
            var duty = new List<double> { 0 };
            for (int loop = 0; loop < 200; loop++)
            {
                a += k3 * (1 - a);
                b += k3 * (a - b);
                x += k3 * (b - x);
                lpf += kb * (x - lpf);
                double u = x + boost * (x - lpf);
                e += (u - e) * dt / (tau + dt);
                if (loop % 4 == 3)
                {
                    command.Add(u);
                    duty.Add(e);
                }
            }
            long commandUs = Half(command, 750 - 1000), dutyUs = Half(duty, 0);
            smoothingUs = commandUs;
            escUs = dutyUs - commandUs;
        }

        static double Gain(double hz, double dt)
        {
            double w = 2 * Math.PI * hz * dt;
            return w / (w + 1);
        }

        // Sample m stands at m ms + atUs from the frame; the first crossing of 0.5, linear between samples.
        static long Half(List<double> v, long atUs)
        {
            for (int m = 1; m < v.Count; m++)
                if (v[m] >= 0.5)
                    return (m - 1) * 1000 + atUs + (long)Math.Round((0.5 - v[m - 1]) / (v[m] - v[m - 1]) * 1000);
            Assert.Fail("never halfway");
            return 0;
        }

        static string Spread(in LatencySpread s) =>
            "p50 " + Ms(s.P50Us) + ", p99 " + Ms(s.P99Us) + " ms (min " + Ms(s.MinUs) + ", max " + Ms(s.MaxUs) + ", mean " + (s.MeanUs / 1000).ToString("0.000", C) + ")";

        static string Ms(long us) => (us / 1000.0).ToString("0.000", C);

        static List<long> Sorted(HashSet<long> set)
        {
            var list = new List<long>(set);
            list.Sort();
            return list;
        }

        // A repository file, found up from this file's own path (the .NET tools compile it in place) or from Unity's
        // project folder (unity/, the editor's working directory).
        static string RepositoryFile(string relative, [CallerFilePath] string here = "")
        {
            var dirs = new List<string> { Directory.GetCurrentDirectory() };
            if (!string.IsNullOrEmpty(here)) dirs.Insert(0, Path.GetDirectoryName(Path.GetFullPath(here)));
            foreach (string start in dirs)
                for (DirectoryInfo d = new DirectoryInfo(start); d != null; d = d.Parent)
                    if (File.Exists(Path.Combine(d.FullName, relative)))
                        return Path.Combine(d.FullName, relative);
            Assert.Fail(relative + " was not found up from " + here);
            return null;
        }
    }
}
