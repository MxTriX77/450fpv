using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // r1-measurements 1.07, the physics-log spec's "The log says where its time went" (format 73): the header's host state entry
    // (tag 37) and the close block (kind 5) with the host's state as the log closes and the step's phases; the summary prints
    // both; a host that reports nothing leaves the defaults and the same records; the block holds no personal data (LOG-05); a
    // format-72 log and a format-73 log cut before its close still read and replay.
    public sealed class HostBlockTests
    {
        const int Steps = 400;

        static FlightWorld OpenWorld(string id) => id == "floor" ? FlightWorld.Floor() : null;

        // A host that reports every reading it can: the Windows host's kind (1.10), with fixed values.
        sealed class ReportingHost : IHostState
        {
            public void Read(HostState s)
            {
                s.Power = PowerSource.Ac;
                s.PowerPlan = "Balanced";
                s.PowerMode = "best performance";
                s.CpuMhz = 3187;
                s.CpuMaxMhz = 4600;
                s.Priority = "Normal";
                s.MachineProcessors = 32;
                s.PlantThreads = 3;
                s.FlightThreadCpuUs = 380000;
                s.FlightThreadWallUs = 400000;
            }
        }

        // A host whose readings succeed as the flight starts and fail as its log closes (a power API that fails, 1.10's kind).
        sealed class FailingAtCloseHost : IHostState
        {
            int _reads;

            public void Read(HostState s)
            {
                if (_reads++ > 0) throw new InvalidOperationException("the power API failed");
                new ReportingHost().Read(s);
            }
        }

        // A host whose readings name the machine, the user and a path, and one text past the longest.
        sealed class LeakyHost : IHostState
        {
            public void Read(HostState s)
            {
                s.PowerPlan = Environment.MachineName + " plan";
                s.PowerMode = "mode of " + Environment.UserName;
                s.Priority = Path.Combine(Path.GetTempPath(), "priority");
                s.Pacing = new string('x', HostState.MaxText + 1);
                s.CpuMhz = 1000;
            }
        }

        // Steps of a powered flight on the floor, stepped one by one into a recorder; closed with the core's phase timer when
        // phases, and host's readings at the start and at the close.
        static byte[] Fly(IHostState host, bool phases, out LogHeader header)
        {
            DroneSpec spec = BootstrapDrone.Spec();
            var setup = new FlightSetup
            {
                Seed = 0x450F,
                World = FlightWorld.Floor(),
                Mass = spec.BuildMass(spec.Nominal),
                Propulsion = spec.BuildPropulsion(),
                Aero = spec.BuildAero(),
                Wind = WindSetup.Of(WindLevel.Windy),
                StartPosition = new Double3(0, 100, 0),
                StartVelocity = new Double3(3, 20, -1),
            };
            var core = new FlightCore(setup);
            if (!phases) core.Phases = null;
            header = LogHeader.For(setup, core, host);
            header.Build = "simtests";
            header.Isa = "test";
            header.WorldId = "floor";
            header.SetDrone(spec, spec.Nominal);
            var log = new MemoryStream();
            var recorder = new FlightRecorder(log, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            for (int k = 0; k < Steps; k++)
            {
                var stick = new StickSample { HostUs = 1000000 + k * FlightCore.StepUs, Arm = k >= 50, Throttle = k < 100 ? 0 : 0.6, Roll = k % 97 / 200.0 };
                core.Advance(stick);
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
            }
            recorder.Close(0, default, core.Phases, host);
            Assert.That(recorder.Fault, Is.Null);
            return log.ToArray();
        }

        // The offset of the first block of a kind after the header, or −1.
        static int BlockAt(byte[] log, long headerLength, ushort kind)
        {
            int at = (int)headerLength;
            while (at + LogFormat.BlockHeaderSize <= log.Length)
            {
                if (BinaryPrimitives.ReadUInt16LittleEndian(log.AsSpan(at)) == kind) return at;
                at += LogFormat.BlockHeaderSize + BinaryPrimitives.ReadUInt16LittleEndian(log.AsSpan(at + 2));
            }
            return -1;
        }

        // Every step, event and loose piece block's kind and bytes, in order.
        static List<byte[]> Records(byte[] log)
        {
            var blocks = new List<byte[]>();
            var reader = new FlightLogReader(new MemoryStream(log));
            while (reader.Next())
            {
                var b = new byte[reader.Payload.Length + 2];
                BinaryPrimitives.WriteUInt16LittleEndian(b, reader.Kind);
                reader.Payload.CopyTo(b.AsSpan(2));
                blocks.Add(b);
            }
            Assert.That(reader.Complete, reader.CutReason);
            return blocks;
        }

        static string Printed(FlightSummary s)
        {
            var text = new StringWriter();
            s.Print(text);
            return text.ToString();
        }

        // "A new flight explains itself": the header holds the host's readings with the core's own values, the close block the
        // host's readings as the log closed and every phase over every step, and the summary prints both. It replays.
        [Test]
        public void ANewFlightExplainsItself()
        {
            byte[] log = Fly(new ReportingHost(), true, out LogHeader written);
            FlightSummary s = FlightSummary.Read(new MemoryStream(log));
            Assert.That(s.Complete, s.CutReason);
            Assert.That(s.Header.FormatVersion, Is.EqualTo(74));

            HostState start = s.Header.Host;
            Assert.That(start, Is.Not.Null, "the host state entry");
            Assert.That((start.Power, start.PowerPlan, start.PowerMode, start.CpuMhz, start.CpuMaxMhz, start.Priority, start.MachineProcessors, start.PlantThreads),
                Is.EqualTo((PowerSource.Ac, "Balanced", "best performance", 3187, 4600, "Normal", 32, 3)));
            Assert.That((start.UsableProcessors, start.Pacing, start.WindWorkers, start.WakeThreads), Is.EqualTo((Environment.ProcessorCount, HostState.Spin, 0, 0)),
                "the core's own values: no line, so no wind worker; the floor has no wakes");

            Assert.That(s.Closing, Is.Not.Null, "the close block");
            HostState close = s.Closing.Host;
            Assert.That((close.Power, close.CpuMhz, close.FlightThreadCpuUs, close.FlightThreadWallUs, close.UsableProcessors, close.Pacing),
                Is.EqualTo((PowerSource.Ac, 3187, 380000L, 400000L, Environment.ProcessorCount, HostState.Spin)));
            Assert.That(s.Closing.Phases.Length, Is.EqualTo(PhaseTimes.Count));
            for (int p = 0; p < PhaseTimes.Count; p++)
            {
                PhaseRow row = s.Closing.Phases[p];
                Assert.That(row.Name, Is.EqualTo(((StepPhase)p).ToString()));
                Assert.That(row.Time.Steps, Is.EqualTo(Steps), row.Name);
                Assert.That(row.Time.MaxUs, Is.GreaterThanOrEqualTo(row.Time.P99Us).And.GreaterThanOrEqualTo(row.Time.MeanUs), row.Name);
            }
            Assert.That(s.Closing.Phases[(int)StepPhase.Propulsion].Time.MeanUs, Is.GreaterThan(0), "the controller and the motors take time every step");

            string text = Printed(s);
            TestContext.WriteLine(text);
            StringAssert.Contains("host at the start: power AC, plan Balanced, mode best performance, CPU 3187 of 4600 MHz, priority Normal; pacing spin; "
                + "threads beside the flight's: wind 0, wake grid 0, plants 3; logical processors: the process may use " + Environment.ProcessorCount
                + " of the machine's 32", text);
            StringAssert.Contains("the flight thread ran 0.380 s of CPU in 0.400 s alive (95.0 %)", text);
            StringAssert.Contains("phase times over " + Steps + " steps", text);
            foreach (StepPhase p in Enum.GetValues(typeof(StepPhase))) StringAssert.Contains(" " + p + " ", text);

            ReplayResult r = FlightReplay.Run(new MemoryStream(log), OpenWorld, BootstrapDrone.Spec().ContentHash);
            Assert.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), r.Message);
            Assert.That(r.Steps, Is.EqualTo(Steps));
        }

        // "A host that reports nothing": the block's defaults, the summary says so, and every record and event is the one of the
        // same flight under a host that reports, the phase timer on or off.
        [Test]
        public void AHostThatReportsNothingFliesTheSame()
        {
            byte[] silent = Fly(null, false, out _);
            FlightSummary s = FlightSummary.Read(new MemoryStream(silent));
            Assert.That(s.Complete, s.CutReason);
            foreach (HostState h in new[] { s.Header.Host, s.Closing.Host })
            {
                Assert.That(h.Reported, Is.False);
                Assert.That((h.Power, h.PowerPlan, h.PowerMode, h.CpuMhz, h.CpuMaxMhz, h.Priority, h.MachineProcessors, h.FlightThreadCpuUs, h.FlightThreadWallUs, h.PlantThreads),
                    Is.EqualTo((PowerSource.Unknown, HostState.Unknown, HostState.Unknown, -1, -1, HostState.Unknown, -1, -1L, -1L, -1)));
                Assert.That((h.Pacing, h.UsableProcessors), Is.EqualTo((HostState.Spin, Environment.ProcessorCount)), "the core's own values all the same");
            }
            Assert.That(s.Closing.Phases, Is.Empty, "the timer off: no rows");
            string text = Printed(s);
            StringAssert.Contains("host at the start: the host did not report (its readings unknown); pacing spin", text);
            StringAssert.Contains("host at the close: the host did not report", text);
            StringAssert.Contains("phase times: none in this log (the timer was off, or the host did not pass its times)", text);

            byte[] reported = Fly(new ReportingHost(), true, out _);
            List<byte[]> a = Records(silent), b = Records(reported);
            Assert.That(a.Count, Is.EqualTo(b.Count));
            for (int i = 0; i < a.Count; i++) Assert.That(a[i], Is.EqualTo(b[i]), "block " + i);
        }

        // A host that throws as the log closes costs the log nothing but its readings at the close: the close block holds the core's
        // own values, the end block follows, and the flight replays whole.
        [Test]
        public void AHostThatThrowsAtTheCloseKeepsTheEnd()
        {
            byte[] log = Fly(new FailingAtCloseHost(), true, out _);
            FlightSummary s = FlightSummary.Read(new MemoryStream(log));
            Assert.That(s.Complete, s.CutReason);
            Assert.That(s.Header.Host.Reported, Is.True, "the start's readings");
            Assert.That(s.Closing.Host.Reported, Is.False, "the close's: none");
            Assert.That((s.Closing.Host.Pacing, s.Closing.Host.WindWorkers), Is.EqualTo((HostState.Spin, 0)), "the core's own values");
            Assert.That(s.Closing.Phases.Length, Is.EqualTo(PhaseTimes.Count));
            ReplayResult r = FlightReplay.Run(new MemoryStream(log), OpenWorld, BootstrapDrone.Spec().ContentHash);
            Assert.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), r.Message);
        }

        // "No personal data": a host that hands the machine's name, the user's and a path, and an over-long text, has each withheld
        // in the header and in the close block; neither name appears anywhere in the log.
        [Test]
        public void TheHostBlockHoldsNoPersonalData()
        {
            byte[] log = Fly(new LeakyHost(), false, out _);
            FlightSummary s = FlightSummary.Read(new MemoryStream(log));
            Assert.That(s.Complete, s.CutReason);
            foreach (HostState h in new[] { s.Header.Host, s.Closing.Host })
            {
                Assert.That(h.PowerPlan, Is.EqualTo(HostState.Withheld), "the machine's name");
                if (Environment.UserName.Length >= 3) Assert.That(h.PowerMode, Is.EqualTo(HostState.Withheld), "the user's name");
                Assert.That(h.Priority, Is.EqualTo(HostState.Withheld), "a path");
                Assert.That(h.Pacing, Is.EqualTo(HostState.Withheld), "past the longest text");
                Assert.That(h.CpuMhz, Is.EqualTo(1000), "the numbers as read");
            }
            string bytes = new string(Array.ConvertAll(log, b => (char)b));
            foreach (string name in new[] { Environment.MachineName, Environment.UserName })
                if (name.Length >= 3)
                    Assert.That(bytes.IndexOf(name, StringComparison.OrdinalIgnoreCase), Is.EqualTo(-1), "a name in the log");
            Assert.That(HostState.Clean(null), Is.EqualTo(HostState.Unknown));
            Assert.That(HostState.Clean("Balanced"), Is.EqualTo("Balanced"));
        }

        // Every field of the host state through the log and back: a field added to HostState and not logged fails here.
        [Test]
        public void EveryHostFieldIsLogged()
        {
            var host = new HostState();
            FieldInfo[] fields = typeof(HostState).GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo f = fields[i];
                object v = f.FieldType == typeof(string) ? "text " + i : f.FieldType == typeof(int) ? 100 + i : f.FieldType == typeof(long) ? 1000L + i
                    : f.FieldType == typeof(PowerSource) ? (object)PowerSource.Battery : throw new InvalidOperationException("a HostState field of type " + f.FieldType);
                f.SetValue(host, v);
            }
            var header = new LogHeader { Host = host };
            LogHeader back = LogHeader.Read(new MemoryStream(header.Encode()));
            Assert.That(back.Unknown, Is.Empty);
            foreach (FieldInfo f in fields) Assert.That(f.GetValue(back.Host), Is.EqualTo(f.GetValue(host)), f.Name);

            LogClose close = LogFormat.DecodeClose(LogFormat.EncodeClose(host, null));
            foreach (FieldInfo f in fields) Assert.That(f.GetValue(close.Host), Is.EqualTo(f.GetValue(host)), "close block: " + f.Name);
            Assert.That(close.Phases, Is.Empty);
        }

        // "A format-72 flight still reads": the same flight as format 72 wrote it (no host state entry, no close block) reads whole
        // and replays bit for bit, and its summary says the host block and the phase times are not in it. And a format-73 log cut
        // before its close (a crash that never closed it) reads to its last record, says it has no close block, and replays.
        [Test]
        public void AFormat72LogAndAnUnclosedLogStillRead()
        {
            byte[] log = Fly(new ReportingHost(), true, out LogHeader header);
            long headerLength = header.Length;
            int close = BlockAt(log, headerLength, LogFormat.CloseBlock);
            int end = BlockAt(log, headerLength, LogFormat.EndBlock);
            Assert.That(close, Is.GreaterThan(0).And.LessThan(end), "the close block, before the end block");
            Assert.That(end + LogFormat.BlockHeaderSize + LogFormat.EndSize, Is.EqualTo(log.Length), "the end block, last");

            header.FormatVersion = LogFormat.Format72;
            header.Host = null;
            header.StepFields = LogFormat.Format73StepFields; // since format 74 each record its first 3536 bytes (w26-pid-wobble 1.2)
            byte[] head = header.Encode();
            var old = new MemoryStream();
            old.Write(head, 0, head.Length);
            FlightLogTests.WriteFormat73Blocks(old, log, (int)headerLength, close);
            old.Write(log, end, log.Length - end);
            byte[] format72 = old.ToArray();
            Assert.That(BitConverter.ToUInt32(format72, 8), Is.EqualTo((uint)LogFormat.Format72), "the prologue's version");

            FlightSummary s = FlightSummary.Read(new MemoryStream(format72));
            Assert.That(s.HeaderProblem, Is.Null);
            Assert.That(s.Complete, s.CutReason);
            Assert.That((s.Steps, s.End.Steps, s.Header.Host, s.Closing), Is.EqualTo(((long)Steps, (long)Steps, (HostState)null, (LogClose)null)));
            string text = Printed(s);
            StringAssert.Contains("format 72, model " + LogFormat.ModelVersion, text);
            StringAssert.Contains("host at the start: not in a format-72 log", text);
            StringAssert.Contains("host at the close and phase times: not in a format-72 log", text);
            ReplayResult r = FlightReplay.Run(new MemoryStream(format72), OpenWorld, BootstrapDrone.Spec().ContentHash);
            Assert.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), r.Message);
            Assert.That(r.Steps, Is.EqualTo(Steps));

            var unclosed = new byte[close];
            Array.Copy(log, unclosed, close);
            FlightSummary u = FlightSummary.Read(new MemoryStream(unclosed));
            Assert.That((u.Complete, u.Steps, u.Closing), Is.EqualTo((false, (long)Steps, (LogClose)null)));
            Assert.That(u.Header.Host.Power, Is.EqualTo(PowerSource.Ac), "the host at the start, from the header");
            StringAssert.Contains("host at the close and phase times: none, the log has no close block (it was never closed)", Printed(u));
            ReplayResult cut = FlightReplay.Run(new MemoryStream(unclosed), OpenWorld, BootstrapDrone.Spec().ContentHash);
            Assert.That(cut.Outcome, Is.EqualTo(ReplayOutcome.MatchCut), cut.Message);
        }
    }
}
