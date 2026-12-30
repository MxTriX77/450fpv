using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // r0-safety-net 2.3 (its design's decision 8): the log record's bytes, pinned. The goldens hash the encoded step records and
    // events, but only the fields a golden moves: a field that stays zero in all of them can be swapped with another, or dropped,
    // in the encoder and the decoder alike, and no golden sees it. Here a filler sets every field of the state, the stick and the
    // trace (the step record), of one event of each kind, of the end block and of the close block to a distinct bit pattern, by
    // reflection. Each block is encoded as the recorder frames it (its kind and length, then the payload), pinned as its length
    // and FNV-1a digest, and decoded back to the values it was given. So a field moved, swapped, dropped or narrowed fails here
    // by its block; a field the record does not give back, or one the test gives no value (a field Roster does not list yet, or
    // of a type with no pattern), fails by its name.
    // The pins are LogFormat.Version's: a format step re-records them once, by pasting the block the failure prints over
    // PinnedFormat, Roster and Pins, the difference being the new fields by name and the blocks they are in. A model step moves
    // none of them.
    // Written ahead of the restart base and recorded again there: three model changes are still landing, though the record's
    // format is expected not to move.
    public sealed class LogRecordPinTests
    {
        [Test]
        public void TheRecordsBytesArePinned()
        {
            var walk = new Walk();
            List<string> problems = walk.Problems;
            var blocks = new List<Block>();

            // The step record: the state, the stick and the trace.
            var fill = new Filler(walk);
            var state = (FlightState)fill.New(typeof(FlightState), "FlightState");
            var stick = (StickSample)fill.New(typeof(StickSample), "StickSample");
            var trace = (StepTrace)fill.New(typeof(StepTrace), "StepTrace");
            byte[] step = Framed(LogFormat.StepBlock, LogFormat.StepSize);
            LogFormat.EncodeStep(Payload(step), state, stick, trace);
            LogFormat.DecodeStep(Payload(step), out FlightState s, out StickSample k, out StepTrace t);
            Compare(state, s, typeof(FlightState), "FlightState", problems);
            Compare(stick, k, typeof(StickSample), "StickSample", problems);
            Compare(trace, t, typeof(StepTrace), "StepTrace", problems);
            blocks.Add(new Block("step", step));

            // One event of each kind, each filled afresh: its bytes are its kind's number and the event's layout.
            foreach (EventKind kind in Enum.GetValues(typeof(EventKind)))
            {
                if (kind == EventKind.None) continue;
                fill = new Filler(walk);
                long at = (long)fill.Value(typeof(long), "the event's step");
                var e = (FlightEvent)fill.New(typeof(FlightEvent), "FlightEvent");
                e.Kind = kind;
                byte[] ev = Framed(LogFormat.EventBlock, LogFormat.EventSize);
                LogFormat.EncodeEvent(Payload(ev), at, e);
                LogFormat.DecodeEvent(Payload(ev), out long atRead, out FlightEvent eRead);
                if (atRead != at) problems.Add("the " + kind + " event's step: given " + at + ", read back " + atRead);
                Compare(e, eRead, typeof(FlightEvent), "FlightEvent(" + kind + ")", problems);
                blocks.Add(new Block("event " + kind, ev));
            }

            // The end block.
            fill = new Filler(walk);
            var end = (LogEnd)fill.New(typeof(LogEnd), "LogEnd");
            byte[] endBytes = Framed(LogFormat.EndBlock, LogFormat.EndSize);
            LogFormat.EncodeEnd(Payload(endBytes), end);
            LogFormat.DecodeEnd(Payload(endBytes), out LogEnd endRead);
            Compare(end, endRead, typeof(LogEnd), "LogEnd", problems);
            blocks.Add(new Block("end", endBytes));

            // The close block: the host's state, and every phase's row.
            fill = new Filler(walk);
            var host = (HostState)fill.New(typeof(HostState), "HostState");
            PhaseTimes phases = Timed();
            byte[] payload = LogFormat.EncodeClose(host, phases);
            byte[] close = Framed(LogFormat.CloseBlock, payload.Length);
            payload.CopyTo(close, LogFormat.BlockHeaderSize);
            LogClose closeRead = LogFormat.DecodeClose(Payload(close));
            Compare(host, closeRead.Host, typeof(HostState), "HostState", problems);
            if (closeRead.Phases.Length != PhaseTimes.Count)
                problems.Add("the close block's phases: given " + PhaseTimes.Count + " rows, read back " + closeRead.Phases.Length);
            else
                for (int p = 0; p < PhaseTimes.Count; p++)
                {
                    string name = ((StepPhase)p).ToString();
                    PhaseTime want = phases.Summary((StepPhase)p);
                    if (closeRead.Phases[p].Name != name) problems.Add("the close block's row " + p + ": given " + name + ", read back " + closeRead.Phases[p].Name);
                    Compare(want, closeRead.Phases[p].Time, typeof(PhaseTime), "LogClose.Phases(" + name + ")", problems);
                    var times = new HashSet<double> { want.MeanUs, want.P50Us, want.P99Us, want.MaxUs };
                    if (times.Count != 4 || times.Contains(0)) problems.Add("LogClose.Phases(" + name + "): its four times are not distinct and non-zero (Timed)");
                }
            blocks.Add(new Block("close", close));

            // A struct or a field Roster lists that the blocks no longer hold.
            foreach (KeyValuePair<string, List<string>> line in Known)
            {
                Type type = walk.Seen.Find(x => x.Name == line.Key);
                if (type == null) problems.Add("Roster lists " + line.Key + ", which no block holds now");
                else
                    foreach (string name in line.Value)
                        if (Array.Find(Fields(type), f => f.Name == name) == null) problems.Add("Roster lists " + line.Key + "." + name + ", which is gone");
            }

            // The close block's phase times are the timer's ticks in µs on the host's clock (PhaseTimes.Summary), so its pin is
            // the 10 MHz clock's: Windows' on .NET, and Mono's (100 ns ticks). On another clock it is not compared, and the test says so.
            bool clockPinned = Stopwatch.Frequency == PinnedClockHz;

            var moved = new StringBuilder();
            if (LogFormat.Version != PinnedFormat)
                moved.Append("\n  the pins are format ").Append(PinnedFormat).Append("'s; the log is format ").Append(LogFormat.Version);
            foreach (Block b in blocks)
            {
                if (b.Name == "close" && !clockPinned) continue;
                ulong digest = GoldenFlights.Fnv(FnvBasis, b.Bytes, 0, b.Bytes.Length);
                Pin pin = Array.Find(Pins, x => x.Name == b.Name);
                if (pin == null) moved.Append("\n  ").Append(b.Name).Append(": new, ").Append(b.Bytes.Length).Append(" bytes");
                else if (pin.Bytes != b.Bytes.Length || pin.Digest != digest)
                    moved.Append("\n  ").Append(b.Name).Append(": ").Append(pin.Bytes).Append(" bytes, FNV 0x").Append(pin.Digest.ToString("X16"))
                        .Append(" → ").Append(b.Bytes.Length).Append(" bytes, FNV 0x").Append(digest.ToString("X16"));
            }
            foreach (Pin pin in Pins)
                if (!blocks.Exists(b => b.Name == pin.Name)) moved.Append("\n  ").Append(pin.Name).Append(": gone");

            if (problems.Count > 0 || moved.Length > 0)
            {
                var m = new StringBuilder();
                if (problems.Count > 0)
                    m.Append("fields given no value, or not read back as given:\n  ").Append(string.Join("\n  ", problems)).Append('\n');
                if (moved.Length > 0)
                    m.Append("the record's bytes moved (format ").Append(LogFormat.Version).Append(", model ").Append(LogFormat.ModelVersion).Append("):")
                        .Append(moved).Append('\n');
                m.Append("A deliberate move (a format step) is re-recorded by pasting this block over LogRecordPinTests.PinnedFormat, Roster and Pins; "
                    + "a field not read back as given is the encoder's or the decoder's to fix, and no paste hides it:\n").Append(PinBlock(walk.Seen, blocks, clockPinned));
                Assert.Fail(m.ToString());
            }
            if (!clockPinned)
                Assert.Ignore("every block but the close block matched its pin; the close block's was not compared: the host's clock runs at "
                    + Stopwatch.Frequency + " Hz, and its pin is " + PinnedClockHz + " Hz's");
        }

        // ---- the filler ----

        // Fields the step record does not hold, by path, and where they are logged instead: the filler gives them no value and the
        // round trip skips them.
        static readonly Dictionary<string, string> NotInTheRecord = new Dictionary<string, string>
        {
            { "StepTrace.Loose", "the side record's (LogFormat.LooseBlock), never the step record's" },
        };

        // Fields the record holds narrower than their type, by path, and the width it holds, bytes: their patterns fit it.
        static readonly Dictionary<string, int> Narrow = new Dictionary<string, int>
        {
            { "StepTrace.ContactsTouching", 2 },
            { "StepTrace.Tether.Nodes", 2 },
        };

        // The structs a walk met, in the order it met them, and what it found wrong, by field.
        sealed class Walk
        {
            public readonly List<string> Problems = new List<string>();
            public readonly List<Type> Seen = new List<Type>();
        }

        // Every field of a block's structs that Roster lists, depth first in declaration order (by metadata token, the same on .NET
        // and on Mono), a distinct pattern each: an integer of w bytes the n-th of its width times an odd constant, modulo 2^(8w),
        // distinct and non-zero for every n below 2^(8w); a double the same over its 52 mantissa bits, with a sign and an exponent
        // from the product's top bits, held normal (2^-511 to 2^512: never a NaN, an infinity or a subnormal); a bool true; a text
        // "#n". A struct is filled field by field. A field Roster does not list, or of a type with no pattern, gets no value and is
        // named.
        sealed class Filler
        {
            readonly Walk _walk;
            ulong _u8, _u16, _u32, _u64, _f64, _text;

            public Filler(Walk walk) => _walk = walk;

            public object New(Type type, string path)
            {
                object box = Activator.CreateInstance(type);
                if (!_walk.Seen.Contains(type)) _walk.Seen.Add(type);
                Known.TryGetValue(type.Name, out List<string> known);
                foreach (FieldInfo f in Fields(type))
                {
                    string at = path + "." + f.Name;
                    if (known == null || !known.Contains(f.Name))
                    {
                        _walk.Problems.Add(at + ": a field the test gives no value (Roster does not list it)");
                        continue;
                    }
                    if (NotInTheRecord.ContainsKey(at)) continue;
                    object v = Value(f.FieldType, at);
                    if (v != null) f.SetValue(box, v);
                }
                return box;
            }

            public object Value(Type type, string path)
            {
                if (type == typeof(double)) return Double();
                if (type == typeof(bool)) return true;
                if (type == typeof(string)) return "#" + (++_text).ToString(CultureInfo.InvariantCulture);
                int width = Narrow.TryGetValue(path, out int narrow) ? narrow : WidthOf(type);
                if (width > 0) return Integer(type, Bits(width));
                if (type.IsValueType && !type.IsPrimitive) return New(type, path);
                _walk.Problems.Add(path + ": a field of type " + type.Name + " the filler has no pattern for");
                return null;
            }

            double Double()
            {
                ulong m = ++_f64 * 0x9E3779B97F4A7C15UL;
                ulong exponent = 0x200 + ((m >> 52) & 0x3FF);
                return BitConverter.Int64BitsToDouble(unchecked((long)((m & 0x800FFFFFFFFFFFFFUL) | exponent << 52)));
            }

            ulong Bits(int width)
            {
                switch (width)
                {
                    case 1: return (byte)(++_u8 * 0x9DUL);
                    case 2: return (ushort)(++_u16 * 0x9E37UL);
                    case 4: return (uint)(++_u32 * 0x9E3779B9UL);
                    default: return ++_u64 * 0x9E3779B97F4A7C15UL;
                }
            }

            static int WidthOf(Type type)
            {
                if (type.IsEnum) type = Enum.GetUnderlyingType(type);
                if (type == typeof(long) || type == typeof(ulong)) return 8;
                if (type == typeof(int) || type == typeof(uint)) return 4;
                if (type == typeof(ushort)) return 2;
                if (type == typeof(byte)) return 1;
                return 0;
            }

            static object Integer(Type type, ulong bits)
            {
                if (type.IsEnum) return Enum.ToObject(type, bits);
                if (type == typeof(long)) return unchecked((long)bits);
                if (type == typeof(ulong)) return bits;
                if (type == typeof(int)) return unchecked((int)bits);
                if (type == typeof(uint)) return (uint)bits;
                if (type == typeof(ushort)) return (ushort)bits;
                return (byte)bits;
            }
        }

        static FieldInfo[] Fields(Type type)
        {
            FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Array.Sort(fields, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
            return fields;
        }

        static bool IsLeaf(Type type) => type.IsPrimitive || type.IsEnum || type == typeof(string);

        // What was given against what was read back, field by field (a double by its bits).
        static void Compare(object given, object read, Type type, string path, List<string> problems)
        {
            foreach (FieldInfo f in Fields(type))
            {
                string at = path + "." + f.Name;
                if (NotInTheRecord.ContainsKey(at)) continue;
                object a = f.GetValue(given), b = f.GetValue(read);
                if (IsLeaf(f.FieldType))
                {
                    bool same = a is double x && b is double y ? BitConverter.DoubleToInt64Bits(x) == BitConverter.DoubleToInt64Bits(y) : Equals(a, b);
                    if (!same) problems.Add(at + ": given " + Show(a) + ", read back " + Show(b));
                }
                else if (f.FieldType.IsValueType) Compare(a, b, f.FieldType, at, problems);
                // any other field had no value, and is named already
            }
        }

        static string Show(object v) =>
            v is double d ? "0x" + BitConverter.DoubleToInt64Bits(d).ToString("X16") : v is string ? "\"" + v + "\"" : Convert.ToString(v, CultureInfo.InvariantCulture);

        // The step's phase timer with its counters set by reflection: 1000 steps; each phase's sum, its max, and two bins of half
        // the steps each (bin 1 + p and bin 100 + p), so that each row's mean, p50, p99 and max differ from each other.
        static PhaseTimes Timed()
        {
            var phases = new PhaseTimes();
            const long steps = 1000;
            Field("_steps").SetValue(phases, steps);
            var total = (long[])Field("_total").GetValue(phases);
            var max = (long[])Field("_max").GetValue(phases);
            var bins = (long[])Field("_bins").GetValue(phases);
            for (int p = 0; p < PhaseTimes.Count; p++)
            {
                total[p] = 1000003 + 7919 * p;
                max[p] = 2000003 + 104729 * p;
                bins[p * PhaseTimes.Bins + 1 + p] = steps / 2;
                bins[p * PhaseTimes.Bins + 100 + p] = steps - steps / 2;
            }
            return phases;
        }

        static FieldInfo Field(string name) =>
            typeof(PhaseTimes).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("PhaseTimes has no field " + name + ": Timed's reach into the phase timer is stale");

        // ---- the bytes ----

        static byte[] Framed(ushort kind, int length)
        {
            var b = new byte[LogFormat.BlockHeaderSize + length];
            LogFormat.EncodeBlockHeader(b, kind, length);
            return b;
        }

        static Span<byte> Payload(byte[] block) => block.AsSpan(LogFormat.BlockHeaderSize);

        sealed class Block
        {
            public readonly string Name;
            public readonly byte[] Bytes;

            public Block(string name, byte[] bytes)
            {
                Name = name;
                Bytes = bytes;
            }
        }

        sealed class Pin
        {
            public readonly string Name;
            public readonly int Bytes;
            public readonly ulong Digest;

            public Pin(string name, int bytes, ulong digest)
            {
                Name = name;
                Bytes = bytes;
                Digest = digest;
            }
        }

        // The roster and the pins as this build encodes the blocks, in the source's layout.
        static string PinBlock(List<Type> seen, List<Block> blocks, bool clockPinned)
        {
            var b = new StringBuilder();
            b.Append("        static readonly int PinnedFormat = ").Append(LogFormat.Version).Append(";\n\n        static readonly string[] Roster =\n        {\n");
            foreach (Type type in seen)
            {
                var names = new StringBuilder();
                foreach (FieldInfo f in Fields(type))
                {
                    if (names.Length > 0 && names.Length + f.Name.Length > 110)
                    {
                        b.Append("            \"").Append(type.Name).Append(':').Append(names).Append("\",\n");
                        names.Clear();
                    }
                    names.Append(' ').Append(f.Name);
                }
                b.Append("            \"").Append(type.Name).Append(':').Append(names).Append("\",\n");
            }
            b.Append("        };\n\n        static readonly Pin[] Pins =\n        {\n");
            foreach (Block x in blocks)
            {
                if (x.Name == "close" && !clockPinned) continue;
                b.Append(string.Format(CultureInfo.InvariantCulture, "            new Pin(\"{0}\", {1}, 0x{2:X16}UL),\n", x.Name, x.Bytes.Length,
                    GoldenFlights.Fnv(FnvBasis, x.Bytes, 0, x.Bytes.Length)));
            }
            return b.Append("        };\n").ToString();
        }

        const ulong FnvBasis = 0xCBF29CE484222325UL;

        const long PinnedClockHz = 10000000;

        // The roster by struct (a line a struct, or several, which Parse joins): its field names, in declaration order.
        static Dictionary<string, List<string>> Parse(string[] lines)
        {
            var known = new Dictionary<string, List<string>>();
            foreach (string line in lines)
            {
                int colon = line.IndexOf(':');
                string type = line.Substring(0, colon);
                if (!known.TryGetValue(type, out List<string> names)) known[type] = names = new List<string>();
                names.AddRange(line.Substring(colon + 1).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            }
            return known;
        }

        // ---- the pins: LogFormat.Version 80, ModelVersion 143 ----
        // Format 76 (w27-pilot-flight 1.3d's second part, model 126), audited: the step record gains each rotor's third blade, its strike
        // slot (48 bytes) and its rest load and deflection (BladeLoad2, BladeBend2; 256 bytes in all, 3660 to 3916), named in the roster
        // (BladeStrikes' S8 to S11: a rotor's three slots lie together in the state, corner × 3 + blade, and the record writes blades 0
        // and 1 where format 26 put them); no other block moved.
        // Format 77 (w27-pilot-flight 1.6a, model 127), audited: the step record gains each ESC's mode (EscMode, 8 bytes with the pad,
        // 3916 to 3924), named in the roster, and the new event EscLost its row; no other block moved.
        // Format 78 (w27-pilot-flight 1.9e, model 129), audited: the step record gains each ESC's period register and the time since its last
        // zero cross (EscPeriod, EscWait, 16 bytes, 3924 to 3940), named in the roster; no other block moved.
        // Format 79 (w27-pilot-flight 1.6d, model 131), audited: the step record gains each rotor's groove, its floor's depth and its soil's
        // strength (GrooveDepth, GrooveStrength, 64 bytes, 3940 to 4004), named in the roster; no other block moved.
        // Format 80 (angle-mode, model 143), audited: the step record gains the accelerometer, the attitude estimate and ANGLE's filters
        // (FcState's AccelRaw to AngleYaw, 344 bytes, 4004 to 4348) and the ANGLE switch in its flags, named in the roster, and the new
        // events AngleOn and AngleOff their rows; no other block moved.
        // Format 75 (w26-air-and-battery 1.2, model 124), audited: the step record gains each pack's two pair voltages and its temperature
        // (PackPairFast0/1, PackPairSlow0/1, PackTemperature0/1, 48 bytes, 3612 to 3660), named in the roster; no other block moved.
        // Written on the line at d94e5e0e, ahead of the restart base, and recorded again there (the file's head says why). Roster is
        // the fields the filler gives a value: a field added to a block's structs is named until it is listed here, so a format step's
        // re-record shows its new fields by name. The close block's pin is the 10 MHz clock's. PinnedFormat is no const: compared with
        // LogFormat.Version, a const's branch is dropped code.
        static readonly int PinnedFormat = 80;

        static readonly string[] Roster =
        {
            "FlightState: Step Position Velocity Attitude BodyRate Armed RotorSpeed EscCommand PackCharge0 PackCharge1 Fc EscLimited",
            "FlightState: Crashed RotorAngle RingInflow RingThrust RingLatched WashInflow WakeInflow InterferenceShare ModeShape",
            "FlightState: ModeRate BladeStrikes ArmBend ArmBendRate ArmTwist ArmTwistRate ArmBroken PackPairFast0 PackPairFast1",
            "FlightState: PackPairSlow0 PackPairSlow1 PackTemperature0 PackTemperature1",
            "Double3: X Y Z",
            "Quat: X Y Z W",
            "Corners: RearRight FrontRight RearLeft FrontLeft",
            "FcState: RcCommand RcThrottle RcDataThrottle RawSetpoint FfDeltaPrev FfSpeedPrev FfAccelPrev FfRaw Setpoint1 Setpoint2",
            "FcState: Setpoint Throttle1 Throttle2 Throttle Ff1 Ff2 Ff ITerm GyroPrev RelaxLpf DMinRange1 DMinRange DMinLpf1 DMinLpf",
            "FcState: YawP BoostLpf AntiGravity1 AntiGravity ThrottlePrev TpaFactor MotorMixRange Flags GyroFiltered DtermGyro",
            "FcState: DynNotch1 DynNotch2 DynNotch3 DynNotch4 DynNotch5 DynLpfThrottle DynLpfLoops SagVolts Cells AccelRaw Accel1",
            "FcState: Accel GyroImu Estimate EstimateRoll EstimatePitch EstimateAt EstimateUntil EstimatePhase LevelFf1 LevelFf2",
            "FcState: LevelFf LevelRate1 LevelRate2 LevelRate AngleTarget AngleYaw",
            "Axes3: Roll Pitch Yaw",
            "ModeSet: M0 M1 M2 M3 M4 M5 M6 M7 M8 M9",
            "BladeStrikes: S0 S1 S2 S3 S4 S5 S6 S7 S8 S9 S10 S11",
            "BladeStrike: Kind Count Material Energy Impulse Diameter CutEnergy Radius",
            "StickSample: HostUs Roll Pitch Yaw Throttle Arm Angle Failsafe",
            "StepTrace: RotorCommand PackVolts0 PackVolts1 PackAmps0 PackAmps1 NetForce NetMoment AeroForce AeroMoment ContactForce",
            "StepTrace: ContactMoment LegLoad LegCompression ContactsTouching Wind RotorWind RainForce FilmMass CameraAir",
            "StepTrace: GroundDistance CeilingDistance InterferenceInflow Tether LegState LegSet LegStiffnessFactor LegMoment",
            "StepTrace: CornerState LegSideGive LegLean LegJaw SkidFold BladeLoad0 BladeLoad1 BladeLoad2 BladeBend0 BladeBend1",
            "StepTrace: BladeBend2 BellScrape BellRub BellKtChange ShaftBendP ShaftBendQ BearingDrag BallPassOuter WindingTemperature",
            "StepTrace: StatorTemperature HeatKtChange DirtMass DirtDrag MotorState ArmLoad GyroPeak PTerm DTerm FTerm EscMode",
            "StepTrace: EscPeriod EscWait GrooveDepth GrooveStrength Loose",
            "Corners3: RearRight FrontRight RearLeft FrontLeft",
            "TetherTrace: PaidOut PayoutSpeed PayoutTension ExitTension LipAngle Irregularity Force Moment Nodes Trail Flags Corrections",
            "FlightEvent: Kind Part Index Object Shape Material Surface Point A B C",
            "LogEnd: Steps Events Hitches LogWaits SticksDropped EventsLost Times",
            "StepTimeSummary: Count Overruns P50Us P99Us P999Us MaxUs",
            "HostState: Power PowerPlan PowerMode CpuMhz CpuMaxMhz Priority MachineProcessors UsableProcessors FlightThreadCpuUs",
            "HostState: FlightThreadWallUs Pacing WindWorkers WakeThreads PlantThreads",
        };

        static readonly Dictionary<string, List<string>> Known = Parse(Roster); // after Roster: static fields start in the source's order

        static readonly Pin[] Pins =
        {
            new Pin("step", 4348, 0xFFEDB9E7E67322C8UL),
            new Pin("event ContactMade", 76, 0x2D4157115A48DC53UL),
            new Pin("event ContactBroken", 76, 0x681A801261927208UL),
            new Pin("event PropStrike", 76, 0xC6D6F7203DE83871UL),
            new Pin("event MixerSaturation", 76, 0xE26F5445FA268C1EUL),
            new Pin("event Crash", 76, 0x9E1B687A42B83057UL),
            new Pin("event Tunnel", 76, 0x9C73FC87DABC3D7CUL),
            new Pin("event Hitch", 76, 0xC9C6AC6ED28FF035UL),
            new Pin("event EventsLost", 76, 0xBF7903F030AE9462UL),
            new Pin("event CurrentLimit", 76, 0x802A55F16A8B447BUL),
            new Pin("event Impact", 76, 0xA7DA3536628A40B0UL),
            new Pin("event ContactsLost", 76, 0x4D0ADFD23324C119UL),
            new Pin("event VortexRingEntered", 76, 0x0A1837B8C35F3B26UL),
            new Pin("event VortexRingLeft", 76, 0x7B984DD938DC737FUL),
            new Pin("event Payout", 76, 0x37D37EAC74EF54C4UL),
            new Pin("event TetherWedge", 76, 0xD2D1593B0E0BE7DDUL),
            new Pin("event WorldBug", 76, 0xBC40C73EB987B46AUL),
            new Pin("event BladeStrike", 76, 0x4E14AACE4F9CCA23UL),
            new Pin("event BladeDamaged", 76, 0x03355B56D4AD4A18UL),
            new Pin("event RotorJammed", 76, 0x5509289E467F7841UL),
            new Pin("event StoneStrike", 76, 0xCDBF4F8F29F2AB6EUL),
            new Pin("event MotorDamaged", 76, 0xADE7381700E173A7UL),
            new Pin("event MotorBound", 76, 0xFE48041F201D0D4CUL),
            new Pin("event LegSet", 76, 0xCF322B81F6C4B505UL),
            new Pin("event LegCracked", 76, 0x0DDB9E6316A975F2UL),
            new Pin("event LegBroken", 76, 0xA57396E81E86B7CBUL),
            new Pin("event LegDetached", 76, 0x7CBD4375C3B0BB40UL),
            new Pin("event SkidLoose", 76, 0x112E46A7726B8469UL),
            new Pin("event PieceDropped", 76, 0xF7F79A096AAD9E36UL),
            new Pin("event FiberContact", 76, 0x1DCFD27E530F2F54UL),
            new Pin("event FiberSlip", 76, 0x9F9E2958FC84BB2DUL),
            new Pin("event TetherBreak", 76, 0xFA5D8AD6FD352B3AUL),
            new Pin("event LinkDip", 76, 0xC422D61C638EA833UL),
            new Pin("event FiberSection", 76, 0x3789E6C4C5DEB3E8UL),
            new Pin("event Failsafe", 76, 0x1CD422D8CBEE96D1UL),
            new Pin("event BladeLost", 76, 0x827623F1C9165CFEUL),
            new Pin("event PropLost", 76, 0x30D554ECB3487F37UL),
            new Pin("event ArmBroken", 76, 0x786F51B931619DDCUL),
            new Pin("event StemEpisode", 76, 0x03ABEBC1DCC87215UL),
            new Pin("event PlantPush", 76, 0x2785783D570E0442UL),
            new Pin("event TipFreed", 76, 0x1676A11CF49C6C5BUL),
            new Pin("event TipPloughed", 76, 0x3A728102F801EF90UL),
            new Pin("event Liftoff", 76, 0x75E883D23A58B379UL),
            new Pin("event SetDown", 76, 0xAA73B846F5754B86UL),
            new Pin("event EscLost", 76, 0x47F7FF81769F8CDFUL),
            new Pin("event AngleOn", 76, 0x968DB811826918A4UL),
            new Pin("event AngleOff", 76, 0x19BC31999E1AAE3DUL),
            new Pin("end", 100, 0x487922D88B4C422EUL),
            new Pin("close", 953, 0x2DBFECE102DBF33AUL),
        };
    }
}
