using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;

namespace Fpv450.Sim.Log
{
    /// <summary>A step record, decoded.</summary>
    public struct LoggedStep
    {
        public FlightState State;
        public StickSample Stick;
        public StepTrace Trace;
    }

    /// <summary>An event record, decoded, with the step that made it.</summary>
    public struct LoggedEvent
    {
        public long Step;
        public FlightEvent Event;
    }

    /// <summary>
    /// Reads a flight log block by block (design 10, LOG-02). A log cut anywhere (the game killed, the disk full) reads
    /// to its last whole block: Next then returns false with CutAt at the first byte it could not use and CutReason
    /// saying why. A log closed properly ends with its close block (format 73: Closing) and its end block (Complete, End). A
    /// block kind this build does not know is skipped by its length. The header must be whole and of this format version, of
    /// format 79 (LogFormat.Format79, its step record without the accelerometer and ANGLE, Model131StepSize bytes), of
    /// format 78 (LogFormat.Format78, its step record without the grooves as well, Model129StepSize bytes), of
    /// format 77 (LogFormat.Format77, its step record without the ESCs' clocks as well, Model127StepSize bytes), of
    /// format 76 (LogFormat.Format76, its step record without the ESCs' modes as well, Model126StepSize bytes), of
    /// format 75 (LogFormat.Format75, its step record without the third blade as well, Model124StepSize bytes), of
    /// format 74 (LogFormat.Format74, its step record without the packs' pairs and temperatures as well, Model123StepSize bytes), of
    /// format 73 (LogFormat.Format73, its step record without the loop's terms as well, Model112StepSize bytes), of format 72
    /// (LogFormat.Format72, without the host state and the close block as well) or of format 69 (LogFormat.Format69, its end
    /// block without the step times as well), or the constructor throws FlightLogException.
    /// </summary>
    public sealed class FlightLogReader : IDisposable
    {
        readonly Stream _stream;
        readonly bool _ownsStream;
        readonly byte[] _head = new byte[LogFormat.BlockHeaderSize];
        readonly byte[] _payload = new byte[ushort.MaxValue];
        int _length;
        long _next;

        /// <summary>Opens a log file, also one still being written.</summary>
        public static FlightLogReader Open(string path) =>
            new FlightLogReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16), true);

        /// <summary>Reads the header from stream, which starts at the log's first byte.</summary>
        public FlightLogReader(Stream stream, bool ownsStream = false)
        {
            _stream = stream ?? throw new ArgumentNullException(nameof(stream));
            _ownsStream = ownsStream;
            try
            {
                Header = LogHeader.Read(stream);
                if (Header.LayoutsDiffer(out string which))
                    throw new FlightLogException("the log's " + which + " record layout is not the one of format " + LogFormat.Version);
            }
            catch
            {
                if (ownsStream) stream.Dispose();
                throw;
            }
            _next = Header.Length;
        }

        public LogHeader Header { get; }

        /// <summary>The kind of the block Next just read (LogFormat.StepBlock or EventBlock).</summary>
        public ushort Kind { get; private set; }

        /// <summary>The byte offset where the block Next just read starts.</summary>
        public long Position { get; private set; }

        /// <summary>The payload of the block Next just read.</summary>
        public ReadOnlySpan<byte> Payload => new ReadOnlySpan<byte>(_payload, 0, _length);

        /// <summary>The end block was read: the log was closed properly. End holds its counts.</summary>
        public bool Complete { get; private set; }

        public LogEnd End { get; private set; }

        /// <summary>The close block (format 73), once read: the host's state as the log closed and the step's phases. Null before
        /// it, in a log cut before its close (a crash that never closed it), and in a format-72 or 69 log, which have none.</summary>
        public LogClose Closing { get; private set; }

        /// <summary>−1, or where a log without its end block stops being readable (its length if it ends between blocks).</summary>
        public long CutAt { get; private set; } = -1;

        public string CutReason { get; private set; }

        /// <summary>Blocks of a kind this build does not know, skipped.</summary>
        public long UnknownBlocks { get; private set; }

        /// <summary>The next step or event block; false at the end block or where the log is cut.</summary>
        public bool Next()
        {
            while (true)
            {
                if (Complete || CutAt >= 0) return false;
                long start = _next;
                int got = LogHeader.ReadFully(_stream, _head, LogFormat.BlockHeaderSize);
                if (got == 0) return Cut(start, "the log ends after a whole block, without its end block");
                if (got < LogFormat.BlockHeaderSize) return Cut(start, "the log is cut inside a block's header");
                ushort kind = BinaryPrimitives.ReadUInt16LittleEndian(_head);
                int length = BinaryPrimitives.ReadUInt16LittleEndian(_head.AsSpan(2));
                int expected = kind == LogFormat.StepBlock ? (Header.FormatVersion == LogFormat.Version ? LogFormat.StepSize
                        : Header.FormatVersion == LogFormat.Format79 ? LogFormat.Model131StepSize
                        : Header.FormatVersion == LogFormat.Format78 ? LogFormat.Model129StepSize
                        : Header.FormatVersion == LogFormat.Format77 ? LogFormat.Model127StepSize
                        : Header.FormatVersion == LogFormat.Format76 ? LogFormat.Model126StepSize
                        : Header.FormatVersion == LogFormat.Format75 ? LogFormat.Model124StepSize
                        : Header.FormatVersion == LogFormat.Format74 ? LogFormat.Model123StepSize : LogFormat.Model112StepSize)
                    : kind == LogFormat.EventBlock ? LogFormat.EventSize
                    : kind == LogFormat.EndBlock ? (Header.FormatVersion == LogFormat.Format69 ? LogFormat.Format69EndSize : LogFormat.EndSize)
                    : kind == LogFormat.LooseBlock ? Contact.LoosePieces.RecordSize : -1;
                if (kind == 0) return Cut(start, "a block of kind 0: the rest of the file is not log data");
                if (expected >= 0 && length != expected)
                    return Cut(start, "a " + KindName(kind) + " block of " + length + " bytes, not " + expected);
                got = LogHeader.ReadFully(_stream, _payload, length);
                if (got < length)
                    return Cut(start, "the log is cut inside a " + KindName(kind) + " block, " + got + " of its " + length + " bytes there");
                _next = start + LogFormat.BlockHeaderSize + length;
                _length = length;
                Position = start;
                Kind = kind;
                if (kind == LogFormat.EndBlock)
                {
                    LogFormat.DecodeEnd(Payload, out LogEnd end);
                    End = end;
                    Complete = true;
                    return false;
                }
                // Format 73's close block (and every later format's), taken here like the end block; an older log's kind 5 is not this one, and is skipped.
                if (kind == LogFormat.CloseBlock && (Header.FormatVersion == LogFormat.Version || Header.FormatVersion == LogFormat.Format79 || Header.FormatVersion == LogFormat.Format78 || Header.FormatVersion == LogFormat.Format77 || Header.FormatVersion == LogFormat.Format76 || Header.FormatVersion == LogFormat.Format75 || Header.FormatVersion == LogFormat.Format74
                    || Header.FormatVersion == LogFormat.Format73))
                {
                    try
                    {
                        Closing = LogFormat.DecodeClose(Payload);
                    }
                    catch (EndOfStreamException)
                    {
                        return Cut(start, "a close block of " + length + " bytes that runs past its end");
                    }
                    continue;
                }
                if (expected < 0)
                {
                    UnknownBlocks++;
                    continue;
                }
                return true;
            }
        }

        public void ReadStep(out LoggedStep step)
        {
            if (Kind != LogFormat.StepBlock) throw new InvalidOperationException("the current block is not a step record");
            LogFormat.DecodeStep(Payload, out step.State, out step.Stick, out step.Trace);
        }

        public void ReadEvent(out LoggedEvent e)
        {
            if (Kind != LogFormat.EventBlock) throw new InvalidOperationException("the current block is not an event");
            LogFormat.DecodeEvent(Payload, out e.Step, out e.Event);
        }

        public void Dispose()
        {
            if (_ownsStream) _stream.Dispose();
        }

        bool Cut(long at, string reason)
        {
            CutAt = at;
            CutReason = reason;
            return false;
        }

        static string KindName(ushort kind) =>
            kind == LogFormat.StepBlock ? "step" : kind == LogFormat.EventBlock ? "event" : kind == LogFormat.EndBlock ? "end"
            : kind == LogFormat.LooseBlock ? "loose piece" : kind == LogFormat.CloseBlock ? "close" : "kind " + kind;
    }

    /// <summary>
    /// A flight's summary from its log (design 10, LOG-02): the API the app's post-flight summary calls
    /// (p6-input-app) and what QA reads first. Read never fails on a cut log: it holds the flight up to the last whole
    /// record and says where the log was cut. Only a log whose header is unreadable has no flight (Header null,
    /// HeaderProblem says why).
    /// </summary>
    public sealed class FlightSummary
    {
        /// <summary>A label for Print: the file's name.</summary>
        public string Source = "";

        public LogHeader Header;
        public string HeaderProblem;

        /// <summary>Whole step records read.</summary>
        public long Steps;

        public bool HasSteps;
        public LoggedStep First, Last;

        /// <summary>The first step the drone is crashed in (HasCrash): the crash report's state.</summary>
        public bool HasCrash;
        public LoggedStep AtCrash;

        /// <summary>Steps missing between records; 0 in a sound log.</summary>
        public long Gaps;

        /// <summary>Every event in log order: the timeline.</summary>
        public readonly List<LoggedEvent> Events = new List<LoggedEvent>();

        /// <summary>
        /// The first step of each failsafe (INP-05): its stick's HostUs is when the input layer lost the radio, and the
        /// step is the one it disarmed.
        /// </summary>
        public readonly List<LoggedStep> Failsafes = new List<LoggedStep>();

        /// <summary>The log ended with its end block; End holds its counts.</summary>
        public bool Complete;
        public LogEnd End;

        /// <summary>The close block (format 73): the host's state as the log closed and the step's phases; null without one.</summary>
        public LogClose Closing;

        /// <summary>−1 for a complete log; else the byte where it stops being readable, and why.</summary>
        public long CutAt = -1;
        public string CutReason;

        /// <summary>The flight's time to the last whole record, s.</summary>
        public double Seconds => HasSteps ? Last.State.Step * FlightCore.Dt : 0;

        public int Count(EventKind kind)
        {
            int n = 0;
            foreach (LoggedEvent e in Events)
                if (e.Event.Kind == kind)
                    n++;
            return n;
        }

        public static FlightSummary Read(string path)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
            {
                FlightSummary s = Read(file);
                s.Source = Path.GetFileName(path);
                return s;
            }
        }

        public static FlightSummary Read(Stream stream)
        {
            var s = new FlightSummary();
            FlightLogReader reader;
            try
            {
                reader = new FlightLogReader(stream);
            }
            catch (FlightLogException e)
            {
                s.HeaderProblem = e.Message;
                return s;
            }
            s.Header = reader.Header;
            while (reader.Next())
            {
                if (reader.Kind == LogFormat.StepBlock)
                {
                    reader.ReadStep(out LoggedStep step);
                    if (step.Stick.Failsafe && !(s.HasSteps && s.Last.Stick.Failsafe))
                        s.Failsafes.Add(step);
                    if (!s.HasSteps)
                        s.First = step;
                    else if (step.State.Step != s.Last.State.Step + 1)
                        s.Gaps += step.State.Step - s.Last.State.Step - 1;
                    s.Last = step;
                    s.HasSteps = true;
                    s.Steps++;
                    if (step.State.Crashed && !s.HasCrash)
                    {
                        s.AtCrash = step;
                        s.HasCrash = true;
                    }
                }
                else if (reader.Kind == LogFormat.EventBlock)
                {
                    reader.ReadEvent(out LoggedEvent e);
                    s.Events.Add(e);
                }
            }
            s.Complete = reader.Complete;
            s.End = reader.End;
            s.Closing = reader.Closing;
            s.CutAt = reader.CutAt;
            s.CutReason = reader.CutReason;
            return s;
        }

        /// <summary>The summary as text, with units on every value; at most maxEvents lines of the timeline.</summary>
        public void Print(TextWriter w, int maxEvents = 200)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            w.WriteLine("flight log " + Source);
            if (Header == null)
            {
                w.WriteLine("  unreadable: " + HeaderProblem);
                return;
            }
            LogHeader h = Header;
            w.WriteLine("  format " + h.FormatVersion + ", model " + h.ModelVersion + ", seed 0x" + h.Seed.ToString("X16", c));
            w.WriteLine("  build " + h.Build + "; runtime " + h.Runtime + "; isa " + h.Isa);
            w.WriteLine("  world '" + h.WorldId + "': content 0x" + h.WorldHash.ToString("X16", c) + ", query version " + h.QueryVersion
                + "; surfaces " + Names(h.Surfaces) + "; materials " + Names(h.Materials));
            if (h.DroneHash != 0)
                w.WriteLine("  drone '" + h.DroneName + "': drone.json 0x" + h.DroneHash.ToString("X16", c) + "; payload " + h.Loadout.Payload.ToString("0.000", c)
                    + " kg, legs " + (h.Loadout.Legs ? "on" : "off") + ", coil " + h.Loadout.CoilPaidOut.ToString("0.0", c) + " m paid out");
            else
                w.WriteLine("  drone: a bench body, not from drone.json");
            if (h.Blade != null)
                w.WriteLine("  prop blade: " + h.Blade.Stations.Length + " stations from " + G(h.Blade.Stations[0]) + " R, " + (h.Blade.Conditioned ? "conditioned" : "dry")
                    + ", density " + G(h.Blade.Density) + " kg/m3, flexural strength " + G(h.Blade.FlexuralStrength) + " Pa, crush " + G(h.Blade.CrushStrength)
                    + " Pa, hardness " + G(h.Blade.Hardness) + " Pa");
            if (h.Internals != null)
                w.WriteLine("  motor internals: " + h.Internals.Length + " motors, gap " + G(h.Internals[0].Gap) + " m, shaft " + G(h.Internals[0].ShaftDiameter)
                    + " m, bearings C0r " + G(h.Internals[0].BearingStaticRating) + " N");
            Sym3 i = h.Body.Inertia;
            w.WriteLine("  body: " + h.Parts.Length + " parts, " + h.Body.Mass.ToString("0.000", c) + " kg, CoM " + V(h.Body.CenterOfMass, "0.0000")
                + " m, inertia xx " + G(i.XX) + " yy " + G(i.YY) + " zz " + G(i.ZZ) + " xy " + G(i.XY) + " xz " + G(i.XZ) + " yz " + G(i.YZ) + " kg.m2");
            w.WriteLine("  settings: " + h.Settings.Length + " FcSettings fields by CLI name");
            w.WriteLine("  gyro: " + (h.Gyro == null ? "model 112's ramp to the state's rate (no gyro entry)"
                : !h.Gyro.Chain ? "the ideal gyro, the board's rate at its 8 kHz instants with no chain (a known-wrong)"
                : "the board's ICM-42688-P at 8 kHz: anti-alias " + G(h.Gyro.AntiAliasHz) + " Hz, output " + G(h.Gyro.OutputHz) + " Hz, noise "
                  + G(h.Gyro.NoiseDensity) + " deg/s/rtHz (stream imu.noise), " + G(h.Gyro.CodesPerDps) + " codes per deg/s")
                + "; range " + (h.GyroRange > 0 ? G(h.GyroRange) + " deg/s" : "none"));
            w.WriteLine("  accelerometer: " + (h.Accel == null ? "none, so no attitude estimate and no ANGLE"
                : "at " + V(h.Accel.Position, "0.000") + " m, " + G(h.Accel.CodesPerG) + " codes per g, "
                  + (h.Accel.LevelError == null ? "no level error" : "its level error drawn (stream imu.level)")
                  + (h.Accel.Estimated ? "" : "; KNOWN-WRONG: ANGLE levels to the true attitude")));
            w.WriteLine("  wind: " + WindLine(h));
            w.WriteLine("  rain: " + RainLevels.Name(h.Rain).ToLowerInvariant() + (h.RainParameters.Length > 0 ? " (" + h.RainParameters.Length + " preset values)" : "")
                + (h.StormParameters.Length > 0 ? ", the storm's wind (" + h.StormParameters.Length + " preset values)"
                    : h.Rain == RainLevel.SevereThunderstorm ? ", the rain alone (no storm's wind)" : "")
                + "; camera lens at " + h.CameraPosition.X.ToString("R", CultureInfo.InvariantCulture) + ", "
                + h.CameraPosition.Y.ToString("R", CultureInfo.InvariantCulture) + ", " + h.CameraPosition.Z.ToString("R", CultureInfo.InvariantCulture) + " m");
            w.WriteLine("  air: " + AirLine(h));
            w.WriteLine("  packs' cells: " + CellLine(h));
            if (h.Aero != null)
                w.WriteLine("  aero: air " + G(h.Aero.AirDensity) + " kg/m3, body silhouette side/top/front " + V(h.Aero.BodyArea, "0.0000")
                    + " m2 at " + V(h.Aero.BodyCenterOfPressure, "0.000") + " m, C_d " + G(h.Aero.DragCoefficient) + ", coil "
                    + (h.Aero.CoilPart >= 0 ? PartName((ushort)h.Aero.CoilPart) : "none") + ", hull "
                    + (!h.Aero.HullOn ? (h.Aero.HullFrontalArea > 0 ? "off (its data logged)" : "none")
                        : h.Aero.HullPotential ? "the potential couple (a known-wrong)"
                        : h.Aero.HullFrontalArea > 0 ? G(h.Aero.HullFrontalArea) + " m2 of " + V(h.Aero.HullSize, "0.000") + " m, " + h.Aero.HullRatios.Length + " measured curves"
                        : "none"));
            else
                w.WriteLine("  aero: none (a bench body)");
            if (h.Contacts != null)
                w.WriteLine("  contacts: " + h.Contacts.Shapes.Length + " shapes, margin " + G(h.Contacts.Margin) + " m, legs " + G(h.Contacts.LegStiffness)
                    + " N/m and " + G(h.Contacts.LegDamping) + " N.s/m, a crash past " + G(h.Contacts.CrashAccel) + " m/s2; blade strikes "
                    + (h.Contacts.BladeStrikes ? "on" : "off") + "; physics_materials.json 0x" + h.Contacts.MaterialsHash.ToString("X16", c) + " (" + h.Contacts.Materials.Length + " rows)"
                    + (h.Contacts.Surfaces != null
                        ? "; surfaces.json 0x" + h.Contacts.Surfaces.Hash.ToString("X16", c) + " (" + h.Contacts.Surfaces.Surfaces.Length + " surfaces, "
                          + h.Contacts.Surfaces.Cover.Length + " cover kinds)"
                        : ""));
            else
                w.WriteLine("  contacts: none");
            if (h.Asymmetry != null)
                w.WriteLine("  motor asymmetry: Kv sigma " + G(h.Asymmetry.KvSigma) + " within " + G(h.Asymmetry.KvBound) + ", ESC lag within "
                    + G(h.Asymmetry.EscLagBound) + " s, props at balance grade " + G(h.Asymmetry.BalanceGrade) + " m/s ("
                    + G(h.Asymmetry.PropMass) + " kg at " + G(h.Asymmetry.ServiceRpm) + " rpm)");
            else
                w.WriteLine("  motor asymmetry: off (identical rotors)");
            if (h.VortexRing != null)
                w.WriteLine("  vortex rings: in at eta " + G(h.VortexRing.EntryRate) + ", out below " + G(h.VortexRing.ExitRate) + " or past "
                    + G(h.VortexRing.EndRate) + ", swept away at mu " + G(h.VortexRing.EscapeInPlane) + "; inflow " + G(h.VortexRing.EntryInflow)
                    + " to " + G(h.VortexRing.PeakInflow) + " v_h at its peak eta " + G(h.VortexRing.PeakRate) + ", lag " + G(h.VortexRing.InflowLag)
                    + " R/v_h; thrust sigma " + G(h.VortexRing.FluctuationSigma) + " within " + G(h.VortexRing.FluctuationBound) + " at f R/v_h "
                    + G(h.VortexRing.FluctuationFrequency) + "; air " + G(h.VortexRing.AirDensity) + " kg/m3"
                    + (h.VortexRing.FixedInducedVelocity > 0 ? "; KNOWN-WRONG: scaled by a fixed " + G(h.VortexRing.FixedInducedVelocity) + " m/s" : ""));
            else
                w.WriteLine("  vortex rings: off");
            if (h.GroundEffect != null)
                w.WriteLine("  ground effect: Cheeseman-Bennett below, Hsiao-Chirarattananon alpha0 " + G(h.GroundEffect.CeilingAlpha)
                    + " above, rays " + G(h.GroundEffect.Reach) + " R, held at " + G(h.GroundEffect.LowestHeight) + " R; wash sigma "
                    + G(h.GroundEffect.RecirculationSigma) + " of thrust at " + G(h.GroundEffect.RecirculationReference) + " R within "
                    + G(h.GroundEffect.RecirculationBound) + " below " + G(h.GroundEffect.RecirculationOnset) + " R, loop "
                    + G(h.GroundEffect.RecirculationLoop) + " (z + R)/v_h; air " + G(h.GroundEffect.AirDensity) + " kg/m3"
                    + (h.GroundEffect.RecirculationSigma > 0 ? "" : "; KNOWN-WRONG: no recirculation"));
            else
                w.WriteLine("  ground effect: off");
            if (h.RotorWake != null)
                w.WriteLine("  rotor wake: thrust sigma " + G(h.RotorWake.ThrustSigma) + " in hover, corner f R/v_h " + G(h.RotorWake.CornerFrequency)
                    + ", within " + G(h.RotorWake.Bound) + " sigma; air " + G(h.RotorWake.AirDensity) + " kg/m3");
            else
                w.WriteLine("  rotor wake: off (KNOWN-WRONG for a pilot's flight: a perfectly steady rotor)");
            if (h.Modes != null)
                w.WriteLine("  modes: arms " + G(h.Modes.ArmWidth * 1000) + " x " + G(h.Modes.ArmThickness * 1000) + " mm plate of " + G(h.Modes.ArmModulus / 1e9)
                    + " GPa over " + G(h.Modes.ArmLength) + " m, " + G(h.Modes.ArmStiffness) + " N/m, damping " + G(h.Modes.ArmDamping) + "; mounts "
                    + G(h.Modes.MountStiffness) + " N/m, damping " + G(h.Modes.MountDamping) + "; camera at (" + G(h.Modes.Camera.X) + ", "
                    + G(h.Modes.Camera.Y) + ", " + G(h.Modes.Camera.Z) + ") m; payload part " + h.Modes.PayloadPart + ", coil part " + h.Modes.CoilPart);
            else
                w.WriteLine("  modes: off (a rigid airframe)");
            if (h.Flapping != null)
                w.WriteLine("  flapping: blade-element, lift slope " + G(h.Flapping.LiftSlope) + "/rad, zero lift " + G(h.Flapping.ZeroLiftAngle)
                    + " rad, bending " + G(h.Flapping.BendingFrequency) + " Hz, Southwell " + G(h.Flapping.Southwell) + ", skew gain "
                    + G(h.Flapping.SkewGain) + ", " + h.Flapping.Blades + " blades of " + G(h.Flapping.BladeInertia) + " kg m2 on R "
                    + G(h.Flapping.Radius) + " m, " + h.Flapping.Stations.Length + " stations on the " + (h.Flapping.SheetAngles ? "sheet's angles" : "pitch's helix") + "; air " + G(h.Flapping.AirDensity) + " kg/m3; edgewise thrust "
                    + (h.Flapping.EdgewiseThrust ? "on" : "off") + ", profile drag " + G(h.Flapping.ProfileDrag));
            else
                w.WriteLine("  flapping: off");
            if (h.Interference != null)
                w.WriteLine("  rotor interference: Coleman's skewed vortex cylinder on R " + G(h.Interference.Radius) + " m, " + h.Interference.Stations.Length
                    + " stations; table " + h.Interference.SkewNodes + " skews by " + G(h.Interference.SkewStep) + " in tan(chi/2), offsets by "
                    + G(h.Interference.OffsetStep) + " in sin(phi/2); formed from " + G(h.Interference.TransportOnset) + " to " + G(h.Interference.TransportWhole)
                    + " v_h of transport; fluctuation sigma " + G(h.Interference.FluctuationSigma) + " within "
                    + G(h.Interference.FluctuationBound) + ", eddies " + G(h.Interference.FluctuationScale) + " R; air " + G(h.Interference.AirDensity) + " kg/m3"
                    + (h.Interference.FluctuationSigma > 0 ? "" : "; KNOWN-WRONG: no fluctuation"));
            else
                w.WriteLine("  rotor interference: off");
            for (int n = 0; n < h.RuntimeObjects.Length; n++)
                w.WriteLine("  runtime object " + (n < h.RuntimeIds.Length ? h.RuntimeIds[n] : -1) + " '" + h.RuntimeObjects[n].Name + "': "
                    + h.RuntimeObjects[n].Shapes.Length + " shapes");
            w.WriteLine("  randomness: " + h.Streams.Length + " streams" + (h.Streams.Length > 0 ? " (" + string.Join(", ", h.Streams) + ")" : "")
                + ", " + h.Draws.Length + " per-flight draws");
            foreach (ParameterDraw d in h.Draws)
                w.WriteLine("    " + d.Stream + " / " + d.Parameter + " = " + G(d.Value) + " in [" + G(d.Lo) + ", " + G(d.Hi) + "] (draw " + d.Index + ")");
            const double Pi = 3.141592653589793;
            w.WriteLine("  lens: " + (h.Lens == null ? "bare glass (no entry: flown before the glass was drawn)"
                : (h.Lens.Coated ? "coated, wear " + G(h.Lens.CoatingWear) : "bare glass") + ", water advancing at "
                    + G(h.Lens.AdvancingAngle * 180 / Pi) + " deg and receding at " + G(h.Lens.RecedingAngle * 180 / Pi) + " deg"));
            if (h.Lens != null)
                foreach (ParameterDraw d in h.Lens.Draws)
                    w.WriteLine("    " + d.Stream + " / " + d.Parameter + " = " + G(d.Value) + " in [" + G(d.Lo) + ", " + G(d.Hi) + "] (draw " + d.Index + ")");
            w.WriteLine("  start: position " + V(h.StartPosition, "0.000") + " m, velocity " + V(h.StartVelocity, "0.000") + " m/s, body rate "
                + V(h.StartBodyRate, "0.000") + " rad/s");
            w.WriteLine("  input: " + InputLine(h));
            if (h.InputLatency != null) w.WriteLine("  latency test: " + LatencyLine(h.InputLatency));
            w.WriteLine("  host at the start: " + (h.Host != null ? HostLine(h.Host, false) : "not in a format-" + h.FormatVersion + " log"));
            foreach (string u in h.Unknown) w.WriteLine("  not known to this reader: " + u);

            string length = Steps + " step records, " + Seconds.ToString("0.000", c) + " s";
            if (Complete)
            {
                w.WriteLine("flight: " + length + "; complete (end block: " + End.Steps + " steps, " + End.Events + " events, " + End.Hitches
                    + " hitches, " + End.LogWaits + " log waits, " + End.SticksDropped + " stick reports dropped, " + End.EventsLost + " events lost)");
                w.WriteLine("  step times: " + (h.FormatVersion == LogFormat.Format69 ? "not in a format-" + LogFormat.Format69 + " log" : End.Times.ToString()));
            }
            else
                w.WriteLine("flight: " + length + "; CUT at byte " + CutAt + ": " + CutReason + "; read to the last whole record"
                    + (HasSteps ? ", step " + Last.State.Step : ""));
            if (h.Host == null)
                w.WriteLine("  host at the close and phase times: not in a format-" + h.FormatVersion + " log");
            else if (Closing == null)
                w.WriteLine("  host at the close and phase times: none, the log has no close block (it was never closed)");
            else
            {
                w.WriteLine("  host at the close: " + HostLine(Closing.Host, true));
                PhaseLines(w, Closing.Phases);
            }
            if (Gaps > 0) w.WriteLine("  " + Gaps + " steps are missing between records");

            if (HasSteps)
            {
                ref readonly FlightState s = ref Last.State;
                ref readonly StickSample k = ref Last.Stick;
                ref readonly StepTrace t = ref Last.Trace;
                w.WriteLine("last state, step " + s.Step + " (t = " + Seconds.ToString("0.000", c) + " s):");
                w.WriteLine("  position " + V(s.Position, "0.000") + " m, velocity " + V(s.Velocity, "0.000") + " m/s, armed " + (s.Armed ? "yes" : "no"));
                w.WriteLine("  attitude (" + G(s.Attitude.X) + ", " + G(s.Attitude.Y) + ", " + G(s.Attitude.Z) + ", " + G(s.Attitude.W)
                    + "), body rate " + V(s.BodyRate, "0.0000") + " rad/s");
                w.WriteLine("  rotor speed " + C4(s.RotorSpeed) + " rad/s, command " + C4(t.RotorCommand) + ", esc " + C4(s.EscCommand));
                PackLines(w, h, Last);
                w.WriteLine("  net force " + V(t.NetForce, "0.000") + " N, net moment " + V(t.NetMoment, "0.0000") + " N.m; the air's "
                    + V(t.AeroForce, "0.000") + " N, " + V(t.AeroMoment, "0.0000") + " N.m; wind " + V(t.Wind, "0.000") + " m/s, at the hubs " + V(t.RotorWind[0], "0.000") + ", "
                    + V(t.RotorWind[1], "0.000") + ", " + V(t.RotorWind[2], "0.000") + ", " + V(t.RotorWind[3], "0.000") + " m/s"
                    + (s.EscLimited != 0 ? "; ESCs at their current limit: " + Limited(s.EscLimited) : ""));
                w.WriteLine("  contacts: " + t.ContactsTouching + " touching, force " + V(t.ContactForce, "0.000") + " N, moment " + V(t.ContactMoment, "0.0000")
                    + " N.m; legs " + C4(t.LegLoad) + " N, compressed " + C4(t.LegCompression) + " m" + (s.Crashed ? "; CRASHED" : ""));
                w.WriteLine("  stick roll " + G(k.Roll) + ", pitch " + G(k.Pitch) + ", yaw " + G(k.Yaw) + ", throttle " + G(k.Throttle) + ", arm "
                    + (k.Arm ? "on" : "off") + " (host " + k.HostUs + " us)");
            }

            if (HasSteps && h.Accel != null) w.WriteLine(ModeLine());

            if (HasCrash)
            {
                // The crash report (LOG-03): the packs as the drone crashed, their sag split into its causes.
                w.WriteLine("at the crash, step " + AtCrash.State.Step + " (t = " + (AtCrash.State.Step * FlightCore.Dt).ToString("0.000", c) + " s):");
                PackLines(w, h, AtCrash);
            }

            foreach (LoggedStep f in Failsafes)
                w.WriteLine("FAILSAFE: the radio was lost at host " + f.Stick.HostUs + " us; step " + f.State.Step + " (t = "
                    + (f.State.Step * FlightCore.Dt).ToString("0.000", c) + " s) disarmed");

            w.WriteLine("events: " + Events.Count + ByKind());
            for (int n = 0; n < Events.Count && n < maxEvents; n++)
            {
                LoggedEvent e = Events[n];
                w.WriteLine("  t = " + (e.Step * FlightCore.Dt).ToString("0.000", c) + " s, step " + e.Step + ": " + Describe(e.Event));
            }
            if (Events.Count > maxEvents) w.WriteLine("  ... " + (Events.Count - maxEvents) + " more");
        }

        // The controller's mode at the crash, or at the last step; when ANGLE went on and off; and how far the estimate stood off the true
        // attitude at the last of those (angle-mode 1.3, LOG-03).
        string ModeLine()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            FcFlags flags = (HasCrash ? AtCrash : Last).State.Fc.Flags;
            var line = new StringBuilder("mode at the " + (HasCrash ? "crash" : "last step") + ": "
                + ((flags & FcFlags.Angle) == 0 ? "acro" : (flags & FcFlags.AngleForced) != 0 ? "ANGLE, held by the failsafe" : "ANGLE"));
            LoggedEvent last = default;
            foreach (LoggedEvent e in Events)
            {
                if (e.Event.Kind != EventKind.AngleOn && e.Event.Kind != EventKind.AngleOff) continue;
                line.Append(last.Step == 0 ? "; ANGLE " : ", ").Append(e.Event.Kind == EventKind.AngleOn ? "on at " : "off at ")
                    .Append((e.Step * FlightCore.Dt).ToString("0.000", c)).Append(" s");
                last = e;
            }
            if (last.Step != 0)
                line.Append("; at the last switch the estimate stood ").Append((last.Event.A - last.Event.Point.X).ToString("0.0", c)).Append(" deg of roll and ")
                    .Append((last.Event.B - last.Event.Point.Y).ToString("0.0", c)).Append(" of pitch off the true attitude");
            return line.ToString();
        }

        /// <summary>One event in words, with its units.</summary>
        public string Describe(in FlightEvent e)
        {
            switch (e.Kind)
            {
                case EventKind.ContactMade:
                    return ShapeName(e) + " touches " + Where(e) + " at " + V(e.Point, "0.000") + " m, " + G(e.A) + " m/s";
                case EventKind.ContactBroken:
                    return ShapeName(e) + " leaves " + Where(e) + " after " + G(e.A) + " s, impulse " + G(e.B) + " N.s, peak " + G(e.C) + " N";
                case EventKind.PropStrike:
                    return "prop " + CornerName(e.Index) + " struck by " + Where(e) + " at " + V(e.Point, "0.000") + " m, " + G(e.A) + " m/s";
                case EventKind.MixerSaturation:
                    return "mixer saturated: " + (e.Index <= 3 ? ((MixerAxis)e.Index).ToString().ToLowerInvariant() : "axis " + e.Index)
                        + " lost " + G(e.A * 100) + " % of its demand";
                case EventKind.Crash:
                    return "CRASH (" + (e.Index == 1 ? "acceleration" : e.Index == 2 ? "prop strike" : "cause " + e.Index) + "): " + PartName(e.Part) + " on "
                        + Where(e) + " at " + V(e.Point, "0.000") + " m, " + G(e.A) + " m/s; so far " + G(e.B) + " N.s, peak " + G(e.C) + " m/s2";
                case EventKind.Tunnel:
                    return "TUNNEL, a physics bug: " + ShapeName(e) + " through " + Where(e) + " at " + V(e.Point, "0.000") + " m, " + G(e.A) + " m deep at "
                        + G(e.B) + " m/s";
                case EventKind.Impact:
                    return "impact: " + PartName(e.Part) + " on " + Where(e) + " at " + G(e.C) + " m/s: peak " + G(e.A) + " m/s2 (" + G(e.A / 9.80665)
                        + " g), impulse " + G(e.B) + " N.s over its window";
                case EventKind.ContactsLost:
                    return G(e.A) + " contacts lost by " + ShapeName(e) + ": its table or the query buffer was full (a bug)";
                case EventKind.Hitch:
                    return e.Index == (byte)HitchCause.LogFull
                        ? "hitch: the log's ring was full and the flight thread waited " + G(e.A) + " x 1 ms"
                        : e.Index == (byte)HitchCause.Pause
                        ? "PAUSED for " + G(e.B) + " us: no step ran, and the later steps run that much later"
                        : e.Index == (byte)HitchCause.Drop
                        ? "hitch: the scheduler was " + G(e.A) + " us behind, past its " + G(FlightScheduler.MaxOwedUs) + " us cap: it dropped " + G(e.B)
                          + " us, and the later steps run that much later"
                        : "hitch: the scheduler ran " + G(e.A) + " steps to catch up, the first " + G(e.B) + " us late";
                case EventKind.EventsLost:
                    return G(e.A) + " events lost: the step's event buffer was full (a producer bug)";
                case EventKind.CurrentLimit:
                    return e.A > 0
                        ? "ESC " + CornerName(e.Index) + " holds its motor at its " + G(e.B) + " A current limit, taking " + G(e.A * 100) + " % of its duty"
                        : "ESC " + CornerName(e.Index) + " lets go of its " + G(e.B) + " A current limit";
                case EventKind.EscLost:
                {
                    string esc = "ESC " + CornerName((byte)(e.Index & 0x0F)), drew = ", drawing " + G(e.B) + " A of a command of " + G(e.C * 100) + " %";
                    return (EscLoss)(e.Index >> 4) == EscLoss.Stopped ? esc + " STOPPED until a disarm, after " + G(e.A) + " failed starts"
                        : esc + ((EscLoss)(e.Index >> 4) == EscLoss.Run ? " lost its running rotor" : "'s start failed: its rotor does not turn") + drew
                          + "; failed starts in a row " + G(e.A);
                }
                case EventKind.VortexRingEntered:
                case EventKind.VortexRingLeft:
                    return "rotor " + CornerName(e.Index) + (e.Kind == EventKind.VortexRingEntered ? " enters" : " leaves") + " its vortex ring at eta "
                        + G(e.A) + ", mu " + G(e.B) + " (v_h " + G(e.C) + " m/s" + (e.C > 0 ? ")" : ": the rotor stopped)");
                case EventKind.BladeStrike:
                    return PartName(e.Part) + " blade " + (e.Index & 15) + " " + ((StrikeMode)(e.Index >> 4)).ToString().ToLowerInvariant() + " on "
                        + Where(e) + " at r " + G(e.B * 1000) + " mm: " + G(e.A) + " J, " + G(e.C) + " m/s into the face";
                case EventKind.BladeDamaged:
                    return PartName(e.Part) + " blade " + (e.Index & 15) + " damaged (" + ((StrikeMode)(e.Index >> 4)).ToString().ToLowerInvariant() + ") by "
                        + Where(e) + ": tip at " + G(e.A) + " R, from " + G(e.C) + " R, " + G(e.B * 1000) + " g lost";
                case EventKind.StoneStrike:
                    return PartName(e.Part) + " blade " + (e.Index & 15) + " met a " + G(e.B * 1000) + " mm stone in " + Where(e) + " at "
                        + G(e.C) + " m/s: " + ((StrikeMode)(e.Index >> 4) == StrikeMode.Glance ? "pushed aside" : ((StrikeMode)(e.Index >> 4)).ToString().ToLowerInvariant())
                        + ", " + G(e.A) + " J";
                case EventKind.RotorJammed:
                    return "rotor " + CornerName(e.Index) + " JAMMED on " + Where(e) + ": the pass needed " + G(e.A) + " J of its " + G(e.B) + " J, "
                        + G(e.C * 100) + " % done";
                case EventKind.LegSet:
                    return "LEG SET: " + PartName(e.Part) + " yields (" + LegModeName(e.Index) + ") at " + G(e.A) + " N.m past " + G(e.B) + " N.m, loaded by "
                        + Where(e) + " at " + V(e.Point, "0.000") + " m, touched at " + G(e.C) + " m/s";
                case EventKind.LegCracked:
                    return "LEG CRACKED: " + PartName(e.Part) + " at its clamp's edge (" + LegModeName(e.Index) + "), " + G(e.A) + " N.m past " + G(e.B)
                        + " N.m, loaded by " + Where(e) + ", touched at " + G(e.C) + " m/s";
                case EventKind.LegBroken:
                    return "LEG BROKEN: " + PartName(e.Part) + " parted at its clamp's edge (" + LegModeName(e.Index) + "), " + G(e.A) + " N.m past "
                        + G(e.B) + " N.m, loaded by " + Where(e) + " at " + V(e.Point, "0.000") + " m, touched at " + G(e.C) + " m/s";
                case EventKind.LegDetached:
                    return "LEG OFF: " + PartName(e.Part) + " slid out of its clamp (" + LegModeName(e.Index) + "), pulled " + G(e.A) + " N past "
                        + G(e.B) + " N, by " + Where(e) + ", touched at " + G(e.C) + " m/s";
                case EventKind.SkidLoose:
                    return "SKID LOOSE: " + PartName(e.Part) + " let its skid go (" + LegModeName(e.Index) + "), " + G(e.A) + " past " + G(e.B)
                        + ", loaded by " + Where(e) + ", touched at " + G(e.C) + " m/s";
                case EventKind.PieceDropped:
                    return "PIECE DROPPED: " + PartName(e.Part) + "'s piece (parts 0x" + ((int)e.C).ToString("X4", CultureInfo.InvariantCulture) + ") flies loose in slot "
                        + e.Index + ", " + G(e.A * 1000) + " g at " + G(e.B) + " m/s from " + V(e.Point, "0.000") + " m";
                case EventKind.ArmBroken:
                    return "ARM BROKEN: arm " + CornerName(e.Index) + " broke at its clamp under its rotor's turning load, " + G(e.A) + " of its strength (bend "
                        + G(e.B * 1e-6) + " MPa, twist " + G(e.C * 1e-6) + " MPa); its prop is lost";
                case EventKind.StemEpisode:
                    return ((e.Index & 0x80) == 0 ? "STEMS: rotor " : "STEMS DONE: rotor ") + CornerName((byte)(e.Index & 0x7F))
                        + ((e.Index & 0x80) == 0 ? " began cutting " : " stopped cutting ")
                        + (e.Material > 0 && e.Material <= SurfaceTable.CoverKinds.Length ? SurfaceTable.CoverKinds[e.Material - 1] : "stems") + ", "
                        + G(e.B) + " stems for " + G(e.A) + " J so far, " + G(e.C * 1000) + " mm across, hub at " + V(e.Point, "0.000") + " m";
                case EventKind.PlantPush:
                    return ((e.Index & 0x40) == 0 ? "STEMS ON " : "LEAVES ON ") + ((e.Index & 0x3F) < 4 ? "leg " + CornerName((byte)(e.Index & 0x3F)) : "the body")
                        + ((e.Index & 0x40) == 0
                            ? ": " + (e.Material > 0 && e.Material <= SurfaceTable.CoverKinds.Length ? SurfaceTable.CoverKinds[e.Material - 1] : "stems") + ", "
                              + e.Shape + " pushes over the field"
                            : " in " + Where(e))
                        + ", mean force " + V(new Double3(e.A, e.B, e.C), "0.000") + " N (" + G(new Double3(e.A, e.B, e.C).Length()) + " N) at "
                        + V(e.Point, "0.000") + " m";
                case EventKind.TipFreed:
                    return "TIP FREED: leg " + CornerName((byte)(e.Index & 0x0F)) + "'s tip let go of " + Where(e) + " (its hold by "
                        + ((e.Index >> 4) == 2 ? "the wet face's suction" : (e.Index >> 4) == 3 ? "the wet shaft's adhesion" : "the shaft's grip") + "), "
                        + G(e.A) + " N at its peak " + G(e.B * 1000) + " mm in, leaving at " + G(e.C) + " m/s from " + V(e.Point, "0.000") + " m";
                case EventKind.Liftoff:
                    return (e.Index & 0x80) != 0
                        ? "LIFTOFF " + e.Shape + ": the legs left at " + V(e.Point, "0.000") + " m, thrust " + G(e.B) + " of the weight, " + G(e.C)
                          + " m of line out; its draw " + G(e.A) + " (fiber.liftoff)"
                        : "LIFTOFF " + e.Shape + ((e.Index & 0x04) != 0 ? " CUT THE LINE" : (e.Index & 0x08) != 0 ? " ended at rest" : " ended") + ": chance "
                          + G(e.A) + " (empirical, the pilot's account), thrust " + G(e.B) + " of the weight over its window, " + G(e.C) + " m/s tail first at most"
                          + ((e.Index & 0x01) != 0 ? ", the safe launch (nose down)" : "") + ((e.Index & 0x02) != 0 ? ", the nose up or a roll past the bound" : "")
                          + ", at " + V(e.Point, "0.000") + " m";
                case EventKind.TipPloughed:
                    return "TIP PLOUGHED: leg " + CornerName(e.Index) + "'s tip " + G(e.B * 1000) + " mm in " + Where(e) + " pushed across with " + G(e.A)
                        + " N past the soil's " + G(e.C) + " N before its shaft, at " + V(e.Point, "0.000") + " m";
                case EventKind.SetDown:
                    return (e.Index & 0x0F) == 3
                        ? "START SETTLED: the frame's set-down was not used (" + SetDownWhyName((byte)(e.Index >> 4)) + ", leaving " + G(e.A) + " N and "
                          + G(e.B) + " N.m); the drone settled by its own physics before t = 0, "
                          + (e.C >= 0 ? "at rest after " + G(e.C) + " s" : "not at rest") + ", at " + V(e.Point, "0.000") + " m"
                        : "START ON THE FRAME: the four tips' own pose was not used (" + SetDownWhyName((byte)(e.Index >> 4)) + "); set down on everything "
                          + "that reaches " + Where(e) + ", " + e.Shape + " shapes besides the tips bearing " + G(e.C) + " N, most " + PartName(e.Part)
                          + ", leaving " + G(e.A) + " N and " + G(e.B) + " N.m, at " + V(e.Point, "0.000") + " m";
                case EventKind.AngleOn:
                case EventKind.AngleOff:
                    return "ANGLE " + (e.Kind == EventKind.AngleOn ? "ON" : "OFF") + (e.Index == 1 ? " by the failsafe's landing" : " by its switch")
                        + ": estimated roll " + G(e.A) + ", pitch " + G(e.B) + " deg; truly " + G(e.Point.X) + ", " + G(e.Point.Y) + " deg";
                default:
                    return "event kind " + (int)e.Kind + ": part " + e.Part + ", index " + e.Index + ", " + Where(e) + ", a " + G(e.A) + ", b "
                        + G(e.B) + ", c " + G(e.C);
            }
        }

        static string InputLine(LogHeader h)
        {
            if (h.Input == InputSource.None) return "none recorded (a bench or a test)";
            if (h.Input == InputSource.Keyboard) return "KEYBOARD, development only: never tune from this flight";
            string line = (h.Input == InputSource.Radio ? "radio" : "joystick") + " '" + h.InputDevice + "'";
            ReportIntervals r = h.InputIntervals;
            if (r == null || r.Count == 0) return line + "; report interval not measured";
            CultureInfo c = CultureInfo.InvariantCulture;
            return line + "; report interval over " + (r.SumUs / 1e6).ToString("0.0", c) + " s before the flight: " + r.Count + " intervals, mean "
                + ((double)r.SumUs / r.Count / 1000).ToString("0.000", c) + " ms, min " + Ms(r.MinUs) + ", p50 " + Ms(r.PercentileUs(50)) + ", p99 "
                + Ms(r.PercentileUs(99)) + ", max " + Ms(r.MaxUs) + " ms";
        }

        static string Ms(long us) => (us / 1000.0).ToString("0.000", CultureInfo.InvariantCulture);

        static string LatencyLine(InputLatency l) =>
            l.Steps + " stick steps, from each step report's arrival: to the first step that uses it " + Spread(l.FirstStep)
            + "; to the motor command (the ESCs' duty halfway through the change) " + Spread(l.Motor);

        static string Spread(in LatencySpread s) =>
            "p50 " + Ms(s.P50Us) + ", p99 " + Ms(s.P99Us) + " ms (min " + Ms(s.MinUs) + ", max " + Ms(s.MaxUs) + ", mean "
            + (s.MeanUs / 1000).ToString("0.000", CultureInfo.InvariantCulture) + ")";

        // The host block (r1-measurements 1.07): the host's readings, or that it reported none, then the core's own values; at the
        // close, the flight thread's CPU time against its time alive.
        static string HostLine(HostState s, bool close)
        {
            string core = "pacing " + s.Pacing + "; threads beside the flight's: wind " + Count(s.WindWorkers) + ", wake grid " + Count(s.WakeThreads)
                + ", plants " + Count(s.PlantThreads) + "; logical processors: the process may use " + Count(s.UsableProcessors)
                + (s.MachineProcessors >= 0 ? " of the machine's " + Count(s.MachineProcessors) : "");
            if (!s.Reported) return "the host did not report (its readings unknown); " + core;
            string line = "power " + (s.Power == PowerSource.Ac ? "AC" : s.Power == PowerSource.Battery ? "battery, not evidence (PLT-07)" : "unknown")
                + ", plan " + s.PowerPlan + ", mode " + s.PowerMode + ", CPU " + Count(s.CpuMhz) + " of " + Count(s.CpuMaxMhz) + " MHz, priority "
                + s.Priority + "; " + core;
            if (!close) return line;
            if (s.FlightThreadCpuUs < 0 || s.FlightThreadWallUs <= 0) return line + "; the flight thread's time unknown";
            CultureInfo c = CultureInfo.InvariantCulture;
            return line + "; the flight thread ran " + (s.FlightThreadCpuUs / 1e6).ToString("0.000", c) + " s of CPU in "
                + (s.FlightThreadWallUs / 1e6).ToString("0.000", c) + " s alive (" + (100.0 * s.FlightThreadCpuUs / s.FlightThreadWallUs).ToString("0.0", c) + " %)";
        }

        static string Count(long n) => n >= 0 ? n.ToString(CultureInfo.InvariantCulture) : "unknown";

        // The step's phases as the close block holds them: Advance's own, each with its parts under it (PhaseTimes.End's sums),
        // and the share of each of the step's mean (the sum of Advance's own); a phase this build does not name, last.
        static void PhaseLines(TextWriter w, PhaseRow[] rows)
        {
            if (rows.Length == 0)
            {
                w.WriteLine("  phase times: none in this log (the timer was off, or the host did not pass its times)");
                return;
            }
            double step = 0;
            foreach (PhaseRow r in rows)
                if (Phase(r, out StepPhase p) && (int)p < PhaseTimes.Rows)
                    step += r.Time.MeanUs;
            w.WriteLine("  phase times over " + rows[0].Time.Steps + " steps, us a step (the share is of the step's mean, "
                + step.ToString("0.0", CultureInfo.InvariantCulture) + " us):");
            w.WriteLine("    phase            |    mean |     p50 |     p99 |      max | share");
            foreach (PhaseRow r in rows)
            {
                if (!Phase(r, out StepPhase p) || (int)p >= PhaseTimes.Rows) continue;
                WritePhase(w, r, "", step);
                foreach (PhaseRow part in rows)
                    if (Phase(part, out StepPhase q) && (int)q >= PhaseTimes.Rows
                        && (q <= StepPhase.LineTrail ? StepPhase.Line : StepPhase.Strikes) == p)
                        WritePhase(w, part, "  ", step);
            }
            foreach (PhaseRow r in rows)
                if (!Phase(r, out _))
                    WritePhase(w, r, "", step);
        }

        static bool Phase(in PhaseRow r, out StepPhase p) => Enum.TryParse(r.Name, out p) && p.ToString() == r.Name;

        static void WritePhase(TextWriter w, in PhaseRow r, string indent, double step)
        {
            PhaseTime t = r.Time;
            w.WriteLine(string.Format(CultureInfo.InvariantCulture, "    {0,-16} | {1,7:F1} | {2,7:F1} | {3,7:F1} | {4,8:F1} | {5,5:F1} %",
                indent + r.Name, t.MeanUs, t.P50Us, t.P99Us, t.MaxUs, step > 0 ? 100 * t.MeanUs / step : 0));
        }

        string ByKind()
        {
            var kinds = new List<EventKind>();
            foreach (LoggedEvent e in Events)
                if (!kinds.Contains(e.Event.Kind))
                    kinds.Add(e.Event.Kind);
            if (kinds.Count == 0) return "";
            var parts = new List<string>();
            foreach (EventKind k in kinds) parts.Add(k + " " + Count(k));
            return " (" + string.Join(", ", parts) + ")";
        }

        string PartName(ushort part) =>
            part == FlightEvent.NoPart ? "the drone" : part < Header.Parts.Length ? "part '" + Header.Parts[part].Name + "'" : "part #" + part;

        string ShapeName(in FlightEvent e) =>
            Header.Contacts != null && e.Index < Header.Contacts.Shapes.Length ? "'" + Header.Contacts.Shapes[e.Index].Name + "' of " + PartName(e.Part) : PartName(e.Part);

        string Where(in FlightEvent e)
        {
            string name = Header.RuntimeObjectName(e.Object);
            string what = e.Object == WorldIds.Ground ? "the ground" : name != null ? "'" + name + "' shape " + e.Shape : "object " + e.Object + " shape " + e.Shape;
            if (e.Surface != 0) what += " (surface " + Header.SurfaceName(e.Surface) + ")";
            else if (e.Material != 0) what += " (material " + Header.MaterialName(e.Material) + ")";
            return what;
        }

        // The wind in words: its model, level, start second and draws.
        static string WindLine(LogHeader h)
        {
            string text = h.WindModel + ", " + h.Wind.Level.ToString().ToLowerInvariant();
            if (h.Wind.Level == WindLevel.Steady)
            {
                text += " " + G(h.Wind.SteadySpeed) + " m/s from " + G(h.Wind.SteadyFromDeg) + " deg";
                if (h.Wind.SteadyOnsetSeconds != 0) text += ", stepping in at " + G(h.Wind.SteadyOnsetSeconds) + " s";
            }
            if (h.Wind.StartSecond != 0) text += ", from second " + h.Wind.StartSecond + " of its history";
            foreach (ParameterDraw d in h.Draws)
                if (d.Stream == "wind.direction") text += "; from " + G(d.Value) + " deg";
                else if (d.Stream == "wind.strength") text += ", mean " + G(d.Value) + " m/s in [" + G(d.Lo) + ", " + G(d.Hi) + "]";
            foreach (NamedValue v in h.WindParameters) text += ", " + v.Name + " " + G(v.Value);
            WakeLayout b = h.Wind.Wakes;
            if (b != null)
                text += "; wakes (p7c-wind 1.5, wake grid version " + b.Version + "): " + b.Volumes.Length + " wind volumes on "
                    + b.NX + " × " + b.NZ + " cells of 2 m from " + G(b.OriginX) + ", " + G(b.OriginZ) + " m";
            GustFront f = h.Wind.Front;
            if (f != null)
                text += "; a gust front (p7c-wind 1.4's scenario" + (f.Uniform ? ", the known-wrong uniform field" : "") + "): from " + G(f.Start.X) + ", "
                    + G(f.Start.Z) + " m along " + G(f.Normal.X) + ", " + G(f.Normal.Z) + " at " + G(f.Speed) + " m/s, " + V(f.Delta, "0.000")
                    + " m/s behind it over " + G(f.Width) + " m";
            if (h.Wind.Canopies != null)
                foreach (CanopyStrip c in h.Wind.Canopies)
                    text += "; a wooded strip's canopy (p7c-wind 1.5): " + G(c.Height) + " m tall, λ " + G(c.FrontalAreaIndex) + ", " + G(c.Length) + " × "
                        + G(c.Width) + " m about " + G(c.CentreX) + ", " + G(c.CentreZ) + " m, its axis at " + G(c.AxisDeg) + " deg";
            if (h.Wind.Cuts != null)
                foreach (CutSpec c in h.Wind.Cuts)
                    text += "; a cut's cavity flow (p7c-wind 1.10" + (c.Covered ? ", covered" : "") + "): " + G(c.Width) + " m wide at the lip, "
                        + G(c.Depth) + " m deep, " + c.CentreLine.Length + " centre-line points from " + G(c.CentreLine[0].X) + ", "
                        + G(c.CentreLine[0].Z) + " m, ends " + G(c.EndFirst) + " and " + G(c.EndLast) + " m";
            return text;
        }

        static string Limited(byte bits)
        {
            var parts = new List<string>();
            for (byte i = 0; i < 4; i++)
                if ((bits & (1 << i)) != 0)
                    parts.Add(CornerName(i));
            return string.Join(", ", parts);
        }

        static string CornerName(byte corner) =>
            corner == 0 ? "rear right" : corner == 1 ? "front right" : corner == 2 ? "rear left" : corner == 3 ? "front left" : "#" + corner;

        static string SetDownWhyName(byte why) =>
            why == 1 ? "unbalanced" : why == 2 ? "not finite" : why == 3 ? "too far from the placed pose" : why == 4 ? "another shape on the ground"
            : "why " + why;

        static string LegModeName(byte mode) =>
            Enum.IsDefined(typeof(Contact.LegMode), mode) ? ((Contact.LegMode)mode).ToString().ToLowerInvariant() : "mode " + mode;

        static string Names(NamedId[] names)
        {
            if (names.Length == 0) return "none";
            var parts = new List<string>();
            foreach (NamedId n in names) parts.Add(n.Id + " " + n.Name);
            return string.Join(", ", parts);
        }

        static string G(double v) => v.ToString("G6", CultureInfo.InvariantCulture);

        // The packs' cells (w26-air-and-battery 1.2): the circuit's numbers at its reference and the packs' start temperature.
        static string CellLine(LogHeader h)
        {
            CellSpec cell = h.Propulsion?.Packs[0].Cell;
            if (cell == null) return "none: n_s·OCV behind n_s·R/n_p (no battery entry)";
            CultureInfo c = CultureInfo.InvariantCulture;
            return "the circuit at " + cell.ReferenceTemperature.ToString("0.#", c) + " °C, half charge: R0 " + Milli(Half(cell, cell.R0))
                + ", R1 " + Milli(Half(cell, cell.R1)) + " (" + G(Half(cell, cell.R1) * cell.C1) + " s), R2 " + Milli(Half(cell, cell.R2)) + " ("
                + G(Half(cell, cell.R2) * cell.C2) + " s) mΩ a cell; heat capacity " + G(cell.CellMass * cell.SpecificHeat) + " J/K a cell; start at "
                + (double.IsNaN(h.StartPackTemperature) ? "the air's temperature (cold-soaked)" : h.StartPackTemperature.ToString("0.0", c) + " °C (kept warm)");
        }

        static double Half(CellSpec cell, double[] table)
        {
            int k = 0;
            while (k < cell.Soc.Length - 1 && cell.Soc[k] < 0.5) k++;
            return table[k];
        }

        static string Milli(double ohms) => (ohms * 1000).ToString("0.00", CultureInfo.InvariantCulture);

        // A step's packs: their bus voltage, currents and charge; with the cells their temperature and the sag from the open circuit split
        // into its ohmic part (the pack's current through n_s·R0/n_p at the step's charge and temperature) and its lagged part (the pairs').
        static void PackLines(TextWriter w, LogHeader h, in LoggedStep step)
        {
            ref readonly FlightState s = ref step.State;
            ref readonly StepTrace t = ref step.Trace;
            w.WriteLine("  packs " + G(t.PackVolts0) + " / " + G(t.PackVolts1) + " V, " + G(t.PackAmps0) + " / " + G(t.PackAmps1) + " A, charge "
                + G(s.PackCharge0) + " / " + G(s.PackCharge1));
            DronePack[] packs = h.Propulsion?.Packs;
            if (packs == null || packs[0].Cell == null) return;
            CultureInfo c = CultureInfo.InvariantCulture;
            var line = new StringBuilder("  packs' cells: ");
            for (int k = 0; k < 2; k++)
            {
                DronePack p = packs[k];
                var b = new Battery(p.Cell, p.Series, p.Parallel);
                double temperature = k == 0 ? s.PackTemperature0 : s.PackTemperature1, charge = k == 0 ? s.PackCharge0 : s.PackCharge1;
                double amps = k == 0 ? t.PackAmps0 : t.PackAmps1, fast = k == 0 ? s.PackPairFast0 : s.PackPairFast1, slow = k == 0 ? s.PackPairSlow0 : s.PackPairSlow1;
                b.Begin(charge, temperature);
                double ohmic = p.Series * (amps / p.Parallel) * b.SeriesResistance, lagged = p.Series * (fast + slow);
                if (k > 0) line.Append("; ");
                line.Append("pack " + k + " " + temperature.ToString("0.0", c) + " °C, open circuit " + G(p.Series * b.OpenCircuit) + " V, sag ohmic "
                    + G(ohmic) + " V, lagged " + G(lagged) + " V (fast " + G(p.Series * fast) + ", slow " + G(p.Series * slow) + ")");
            }
            w.WriteLine(line.ToString());
        }

        // The flight's air (w26-air-and-battery design 1.8): its settings and the state they make, the density at the aero block's
        // reference (or the standard's 1.225).
        static string AirLine(LogHeader h)
        {
            if (h.Air == null) return "the specs' own, the standard atmosphere's sea level (no air entry)";
            var a = new Air(h.Air);
            CultureInfo c = CultureInfo.InvariantCulture;
            double rho = (h.Aero != null ? h.Aero.AirDensity : Air.ReferenceDensity) * a.DensityRatio;
            return a.Temperature.ToString("0.#", c) + " °C, " + h.Air.Elevation.ToString("0", c) + " m, humidity " + h.Air.Humidity.ToString("0.00", c)
                + ": " + a.Pressure.ToString("0", c) + " Pa, " + rho.ToString("0.000", c) + " kg/m³ (× " + a.DensityRatio.ToString("0.0000", c)
                + "), viscosity × " + a.ViscosityRatio.ToString("0.000", c);
        }

        static string V(Double3 v, string format) =>
            "(" + v.X.ToString(format, CultureInfo.InvariantCulture) + ", " + v.Y.ToString(format, CultureInfo.InvariantCulture) + ", "
            + v.Z.ToString(format, CultureInfo.InvariantCulture) + ")";

        static string C4(in Corners c) => "(" + G(c.RearRight) + ", " + G(c.FrontRight) + ", " + G(c.RearLeft) + ", " + G(c.FrontLeft) + ")";
    }
}
