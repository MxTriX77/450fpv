using System;
using System.IO;
using System.Text;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// w26-contact-step 1.2 (design §5, LB-001, LA-007, LA-009, LA-024): the sockets hold by friction. Each leg's tube keeps its offset
    /// in its socket's play as a state, held at its seat by μ·|P|·g/L and sliding at the kinetic value of it, against design §5.3's hand
    /// numbers: the hold at rest and at a touchdown's load, the stop, the stuck offset, the kinetic carry, the sway's work, the
    /// liftoff's unloading, the kinetic value 0 flown as the file without it, the header and the replay, 0 B on the ground; and the
    /// file's two derived numbers.
    /// </summary>
    public sealed class SocketTests
    {
        const double G = 9.80665, Dt = FlightCore.Dt;

        static void Print(string s) => TestContext.Progress.WriteLine(s);

        static DroneSpec Drone() => RepositoryDrone.Spec();

        static FlightSetup Setup(DroneSpec spec, string surface, ulong seed = 0x450F) =>
            SoilScenarios.Setup(spec, SoilScenarios.Floor(surface), new Double3(0, SoilScenarios.Standing(spec), 0), RainLevel.Sunny, seed);

        // ---- The chain alone ------------------------------------------------------------------------------------------------

        // The contact chain alone at the 1 ms step, as ContactStepScenarios.Fly flies it: drone.json's nominal drone (1 kg of cargo)
        // with its legs alike, gravity only, set on surface's floor with its feet on it (down 0) or 2 mm over it falling at `down`.
        sealed class Chain
        {
            public readonly ContactSpec Contacts;
            public readonly ContactModel Model;
            public readonly MassProperties Body;
            public FlightState S;
            public Double3 Force, Moment;
            public StepTrace Trace = new StepTrace();
            public int Crashes, Tunnels;
            readonly StepEvents _events;

            public Chain(string surface, Moisture moisture, double down)
            {
                DroneSpec spec = Drone();
                MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
                Contacts = ContactStepScenarios.LegsAlike(spec.BuildContacts(spec.Nominal, materials, hash, SoilScenarios.Table()));
                Body = spec.BuildMass(spec.Nominal).Properties;
                Model = new ContactModel(Contacts, SoilScenarios.Floor(surface), Body.Mass, moisture, random: new FlightRandom(0x450F), dt: Dt);
                _events = new StepEvents(StepEvents.ForContacts(Contacts.Shapes.Length));
                var s = new FlightState { Attitude = Quat.Identity };
                double low = double.PositiveInfinity;
                foreach (ContactShape sh in Contacts.Shapes)
                    if (sh.Role == ContactRole.Support) low = Math.Min(low, sh.A.Y - sh.Radius);
                double gap = down > 0 ? 0.002 : 0;
                s.Position = new Double3(0, gap - low, 0);
                s.Velocity = new Double3(0, down > 0 ? -Math.Sqrt(down * down - 2 * G * gap) : 0, 0);
                Model.Sense(s, ref s, _events);
                _events.Clear();
                S = s;
            }

            /// <summary>One free step: Forces → RigidBody.Step → Sense.</summary>
            public void Step()
            {
                Force = default;
                Moment = default;
                Model.Forces(ref S, Body, ref Force, ref Moment, ref Trace, _events);
                FlightState was = S;
                RigidBody.Step(ref S, in Body, FlightCore.Gravity + Force * Body.InverseMass, Moment, Dt);
                S.Step++;
                Model.Sense(was, ref S, _events);
                Count();
            }

            /// <summary>One step with the pose prescribed: the body moved to `to`, its attitude kept and not turning, at (to − now)/dt,
            /// the speed the anchors' stretch reads.</summary>
            public void Drive(Double3 to)
            {
                Force = default;
                Moment = default;
                Model.Forces(ref S, Body, ref Force, ref Moment, ref Trace, _events);
                FlightState was = S;
                S.Velocity = (to - S.Position) * (1 / Dt);
                S.Position = to;
                S.BodyRate = default;
                S.Step++;
                Model.Sense(was, ref S, _events);
                Count();
            }

            void Count()
            {
                for (int i = 0; i < _events.Count; i++)
                {
                    if (_events[i].Kind == EventKind.Crash) Crashes++;
                    if (_events[i].Kind == EventKind.Tunnel) Tunnels++;
                }
                _events.Clear();
            }

            /// <summary>The play's radius at the tip, ρ = ½·play·L (m).</summary>
            public double Radius(int c) => 0.5 * Model.Legs.Play(c) * Contacts.Legs.FreeLength;

            /// <summary>μ·|P|·g/L: the seat's static hold at the tip on leg c's drawn friction at the axial load p (N).</summary>
            public double Hold(int c, double p) => Model.Legs.Friction(c) * Math.Abs(p) * (Contacts.Legs.GripLength / Contacts.Legs.FreeLength);
        }

        // ---- The hold ---------------------------------------------------------------------------------------------------------

        [Test]
        public void TheSeatHoldsMuPGOverLAtRestAndAtATouchdownsLoad()
        {
            // Design §5.2–5.3: the hold is μ·|P|·g/L with P the leg's axial load of the last step: at rest on asphalt (the lever's path,
            // 0.253 N a leg at 12.16 N by hand) and through a touchdown on dry sod (the tips' path) past w17-four-legs design §3's 48 N a
            // leg (1.0 N by hand; today's tips take 31 N at 0.5 m/s and 42 N at 0.8 m/s, so the drop is 1.0 m/s). Each within 1 %; the kinetic hold at
            // 0.20/0.27 of it.
            var rest = new Chain("asphalt", Moisture.Dry, 0);
            var load = new double[4];
            for (int k = 0; k < 2000; k++)
            {
                for (int c = 0; c < 4; c++) load[c] = rest.Trace.LegLoad[c];
                rest.Step();
            }
            double ratio = rest.Contacts.Legs.FrictionKinetic.Value / rest.Contacts.Legs.Friction.Value;
            Assert.That(rest.S.Velocity.Length(), Is.LessThan(1e-4), "premise: at rest");
            Clauses.All(cl =>
            {
                for (int c = 0; c < 4; c++)
                {
                    TubeSocket t = rest.Model.SocketOf(c);
                    Print($"rest leg {c}: P {load[c]:F3} N, hold {t.Hold:F4} N (μ {rest.Model.Legs.Friction(c):F3}), slip {t.Slip:F4} N, "
                        + $"push {t.Push * 1e3:F4} mm, give {rest.Model.SideGive(c):F0} N/m, offset {t.Offset.Length() * 1e3:F4} mm of "
                        + $"{rest.Radius(c) * 1e3:F4}, {(t.Sliding ? "sliding" : "stuck")}");
                    cl.That(load[c], Is.InRange(10.0, 14.0), $"premise: leg {c} carries its quarter of 4.958 kg");
                    cl.That(t.Hold, Is.EqualTo(rest.Hold(c, load[c])).Within(1).Percent, $"leg {c}'s hold at rest");
                    cl.That(t.Slip, Is.EqualTo(ratio * rest.Hold(c, load[c])).Within(1).Percent, $"leg {c}'s kinetic hold at rest");
                }
            });

            var drop = new Chain("meadow_sod", Moisture.Dry, 1.0);
            var peak = new double[4];
            var peakHold = new double[4];
            var peakWant = new double[4];
            double worst = 0;
            int compared = 0;
            for (int k = 0; k < 1500; k++)
            {
                for (int c = 0; c < 4; c++) load[c] = drop.Trace.LegLoad[c];
                drop.Step();
                for (int c = 0; c < 4; c++)
                {
                    if (!(load[c] > 0) || !(drop.Trace.LegLoad[c] > 0)) continue;
                    double hold = drop.Model.SocketOf(c).Hold, want = drop.Hold(c, load[c]);
                    worst = Math.Max(worst, Math.Abs(hold - want) / want);
                    compared++;
                    if (load[c] > peak[c])
                    {
                        peak[c] = load[c];
                        peakHold[c] = hold;
                        peakWant[c] = want;
                    }
                }
            }
            Print($"touchdown: {compared} leg-steps compared, worst {worst * 100:F4} %; crashes {drop.Crashes}, tunnels {drop.Tunnels}");
            Clauses.All(cl =>
            {
                for (int c = 0; c < 4; c++)
                {
                    Print($"leg {c}: peak P {peak[c]:F2} N, hold {peakHold[c]:F4} N against {peakWant[c]:F4} N");
                    cl.That(peak[c], Is.GreaterThan(48.0), $"premise: leg {c} passes a touchdown's 48 N");
                    cl.That(peakHold[c], Is.EqualTo(peakWant[c]).Within(1).Percent, $"leg {c}'s hold at its peak load");
                }
                cl.That(compared, Is.GreaterThan(1000), "premise: the tips bore");
                cl.That(worst, Is.LessThanOrEqualTo(0.01), "every loaded step's hold within 1 %");
                cl.That(drop.Tunnels, Is.Zero, "no tunnel");
            });
        }

        // ---- The sway -------------------------------------------------------------------------------------------------------

        struct Swayed
        {
            /// <summary>The work the contacts took from the sway (J), each step's force taken at both ends of its move (the trapezoid),
            /// and by the step's own force alone (Left: the explicit step's, which an elastic spring driven along a set path books
            /// ½k·Δx² a step short of); Σ μk·|P|·(g/L)·path over the legs and the steps (J), and its share at the stop.</summary>
            public double Work, Left, Seat, SeatAtStop;

            /// <summary>The most |offset| over its stop's radius; the worst |k·push − F_k|/F_k on a sliding step off the stop, k the
            /// give the step's chain carried (this step's), and the law's own (the last step's, which the slide reads).</summary>
            public double MostOffset, WorstCarry, WorstLaw;

            /// <summary>Leg-steps that slid, that slid off the stop, and that moved an offset the seat held; steps flown.</summary>
            public int Slides, Carried, StuckMoves, Moves, Steps;
        }

        // The chain at rest on asphalt (2 s), its pose there.
        static Chain AtRest(out Double3 x0)
        {
            var chain = new Chain("asphalt", Moisture.Dry, 0);
            for (int k = 0; k < 2000; k++) chain.Step();
            Assert.That(chain.S.Velocity.Length(), Is.LessThan(1e-4), "premise: at rest");
            x0 = chain.S.Position;
            return chain;
        }

        // Where step n of a sway along x by ±amplitude at hz puts the body.
        static Double3 Swung(Double3 x0, double amplitude, double hz, int n) =>
            x0 + new Double3(amplitude * Math.Sin(2 * Math.PI * hz * (n + 1) * Dt), 0, 0);

        // The chain at rest on asphalt (2 s), then its body swayed along x by ±amplitude at hz for `cycles`, its height and attitude held.
        static Swayed Sway(double amplitude, double hz, int cycles)
        {
            Chain chain = AtRest(out Double3 x0);
            var was = new TubeSocket[4];
            var give = new double[4];
            for (int c = 0; c < 4; c++) was[c] = chain.Model.SocketOf(c);
            var r = new Swayed { Steps = (int)Math.Round(cycles / (hz * Dt)) };
            double before = 0; // the last step's move
            for (int n = 0; n < r.Steps; n++)
            {
                for (int c = 0; c < 4; c++) give[c] = chain.Model.SideGive(c);
                Double3 at = chain.S.Position, to = Swung(x0, amplitude, hz, n);
                chain.Drive(to);
                double move = to.X - at.X, f = chain.Force.X;
                r.Left -= f * move;
                r.Work -= f * 0.5 * (move + before);
                before = move;
                for (int c = 0; c < 4; c++)
                {
                    TubeSocket t = chain.Model.SocketOf(c);
                    Double3 d = t.Offset - was[c].Offset;
                    bool moved = d.X != 0 || d.Y != 0 || d.Z != 0;
                    if (moved) r.Moves++;
                    if (moved && !t.Sliding) r.StuckMoves++;
                    r.Seat += t.Slip * d.Length();
                    if (t.AtStop) r.SeatAtStop += t.Slip * d.Length();
                    r.MostOffset = Math.Max(r.MostOffset, t.Offset.Length() / chain.Radius(c));
                    if (t.Sliding)
                    {
                        r.Slides++;
                        if (!t.AtStop)
                        {
                            r.Carried++;
                            r.WorstCarry = Math.Max(r.WorstCarry, Math.Abs(Math.Abs(chain.Model.SideGive(c)) * t.Push - t.Slip) / t.Slip);
                            r.WorstLaw = Math.Max(r.WorstLaw, Math.Abs(Math.Abs(give[c]) * t.Push - t.Slip) / t.Slip);
                        }
                    }
                    was[c] = t;
                }
            }
            Assert.That(chain.Tunnels, Is.Zero, "no tunnel");
            return r;
        }

        [Test]
        public void TheSwaysWorkIsTheSeats()
        {
            // The spec's scenario (design §5.3): the chain at rest on asphalt swayed ±3 mm at 2 Hz for five cycles. The work the
            // contacts take from the sway is Σ μk·|P|·(g/L) times each socket's offset's path within 5 % (the rest: the leg's and the
            // anchor's dampers and the stick-slip's (F_s − F_k)²/2k); no offset passes its stop; an offset the seat holds does not move in
            // body axes (bit for bit); sliding off the stop, the chain carries F_k within 1 %. The work is the force along the path, each
            // step's force at both ends of its move: the step's own force alone books an elastic spring driven along a set path ½k·Δx²
            // short a step (the explicit step's, which a free flight does not drift by), about 1.3 mJ here from the tubes bent past their
            // stops (derived: four legs at 947 N/m over the 1.5 mm past the stop, ten times), so it is printed beside it.
            Swayed r = Sway(0.003, 2, 5);
            Print($"±3 mm at 2 Hz, 5 cycles: work {r.Work * 1e3:F4} mJ (the step's own force alone {r.Left * 1e3:F4} mJ), the seats' "
                + $"{r.Seat * 1e3:F4} mJ ({(r.Work / r.Seat - 1) * 100:F2} %, at the stop {r.SeatAtStop * 1e3:F4} mJ); most offset "
                + $"{r.MostOffset:F6} of the stop; {r.Slides} sliding leg-steps, {r.Carried} off the stop (worst carry {r.WorstCarry * 100:F4} % "
                + $"on the step's give, {r.WorstLaw * 100:F6} % on the law's), {r.Moves} moves, {r.StuckMoves} while held");
            Clauses.All(c =>
            {
                c.That(r.Slides, Is.GreaterThan(0), "premise: the seats slid");
                c.That(r.Work, Is.EqualTo(r.Seat).Within(5).Percent, "the sway's work is the seats'");
                c.That(r.MostOffset, Is.LessThanOrEqualTo(1 + 1e-12), "no offset passes its stop");
                c.That(r.StuckMoves, Is.Zero, "a held offset does not move in body axes");
                c.That(r.Carried, Is.GreaterThan(0), "premise: the seats slid off their stops");
                c.That(r.WorstCarry, Is.LessThanOrEqualTo(0.01), "sliding, the chain carries F_k");
            });
        }

        [Test]
        public void ASwayOfAFifthOfTheClearanceMovesNoSocket()
        {
            // The spec's scenario: ±0.15 mm at 2 Hz for five cycles moves no socket at all (design §5.3: four holds of 0.25 N against
            // the side give's push).
            Swayed r = Sway(0.00015, 2, 5);
            Print($"±0.15 mm at 2 Hz, 5 cycles: {r.Moves} moves, {r.Slides} sliding leg-steps, work {r.Work * 1e6:F4} µJ");
            Clauses.All(c =>
            {
                c.That(r.Moves, Is.Zero, "no socket's offset moves");
                c.That(r.Slides, Is.Zero, "no seat slides");
            });
        }

        // ---- The liftoff ------------------------------------------------------------------------------------------------------

        [TestCase("asphalt")]
        [TestCase("meadow_sod")]
        public void ALiftoffUnloadsTheHoldToNothing(string surface)
        {
            // Design §5.3: as a leg unloads at liftoff its hold goes to nothing with P, so the four offsets are free before the last
            // tip leaves. The start, a second armed at idle, then the throttle to 0.7 over 1.5 s (TipTests' liftoff), dry: each leg's
            // hold at its last step on the ground is under 1 % of its hold at rest.
            var core = new FlightCore(Setup(Drone(), surface));
            double y0 = core.State.Position.Y;
            var rest = new double[4];
            var last = new double[4];
            var lastStep = new int[] { -1, -1, -1, -1 };
            for (int k = 0; k < 4000; k++)
            {
                core.Advance(new StickSample
                {
                    HostUs = k * FlightCore.StepUs, Arm = k >= 8, Throttle = k < 1000 ? 0 : Math.Min(1, (k - 1000) / 1500.0) * 0.7,
                });
                for (int c = 0; c < 4; c++)
                {
                    if (k == 999) rest[c] = core.Contacts.SocketOf(c).Hold;
                    if (k < 1000 || !(core.Trace.LegLoad[c] != 0)) continue;
                    last[c] = core.Contacts.SocketOf(c).Hold;
                    lastStep[c] = k;
                }
            }
            int final = Math.Max(Math.Max(lastStep[0], lastStep[1]), Math.Max(lastStep[2], lastStep[3]));
            Print($"{surface}: lifted {core.State.Position.Y - y0:F3} m; the last tip left at step {final}");
            Clauses.All(cl =>
            {
                cl.That(core.State.Position.Y - y0, Is.GreaterThan(0.3), "premise: it lifted off");
                for (int c = 0; c < 4; c++)
                {
                    Print($"leg {c}: hold at rest {rest[c]:F4} N, at its last step on the ground ({lastStep[c]}) {last[c] * 1e3:F4} mN");
                    cl.That(rest[c], Is.GreaterThan(0.15), $"premise: leg {c}'s seat holds at rest");
                    cl.That(lastStep[c], Is.GreaterThan(1000), $"premise: leg {c} bore under throttle");
                    cl.That(last[c], Is.LessThan(0.01 * rest[c]), $"leg {c}'s hold goes to nothing as it leaves");
                }
            });
        }

        // ---- The switch off ---------------------------------------------------------------------------------------------------

        // A flight's step records hashed (FNV-1a): the start, a second armed at idle, the throttle to 0.7 over 1.5 s.
        static ulong Records(FlightSetup setup)
        {
            var core = new FlightCore(setup);
            ulong hash = 0xCBF29CE484222325UL;
            var record = new byte[LogFormat.StepSize];
            for (int k = 0; k < 3000; k++)
            {
                var stick = new StickSample { HostUs = k * FlightCore.StepUs, Arm = k >= 8, Throttle = k < 1000 ? 0 : Math.Min(1, (k - 1000) / 1500.0) * 0.7 };
                core.Advance(stick);
                LogFormat.EncodeStep(record, core.State, stick, core.Trace);
                for (int i = 0; i < record.Length; i++) hash = (hash ^ record[i]) * 0x100000001B3UL;
            }
            return hash;
        }

        // drone.json without the kinetic value's two fields.
        static DroneSpec WithoutKinetic()
        {
            var text = new StringBuilder();
            foreach (string line in RepositoryDrone.Text().Split('\n'))
                if (!line.TrimStart().StartsWith("\"friction_kinetic", StringComparison.Ordinal)) text.Append(line).Append('\n');
            return DroneSpec.Parse(text.ToString());
        }

        [TestCase("asphalt")]
        [TestCase("meadow_sod")]
        public void AKineticValueOfNothingFliesAsTheFileWithoutIt(string surface)
        {
            // Design §5.2: with no kinetic value the tube lies where the push puts it, model 117's play; the value 0 on the built drone
            // and the file without the field give the same records bit for bit, and the file's 0.20 flies otherwise.
            DroneSpec without = WithoutKinetic();
            Assert.That(without.Legs.Clamp.FrictionKinetic.Value, Is.Zero, "premise: the field is gone");
            FlightSetup zero = Setup(Drone(), surface);
            zero.Contacts.Legs.FrictionKinetic = default;
            ulong a = Records(zero), b = Records(Setup(without, surface)), held = Records(Setup(Drone(), surface));
            Print($"{surface}: kinetic 0 {a:X16}, absent {b:X16}, the file's {held:X16}");
            Assert.That(a, Is.EqualTo(b), "kinetic 0 and absent: the same records");
            Assert.That(held, Is.Not.EqualTo(a), "premise: the seats' friction moves the flight");
        }

        // ---- The log ----------------------------------------------------------------------------------------------------------

        // The header's bytes without one tagged entry (the prologue's length mended): an older build's header (TipTests').
        static byte[] Without(byte[] header, ushort tag)
        {
            const int Prologue = LogHeader.PrologueSize;
            var output = new MemoryStream();
            output.Write(header, 0, Prologue);
            int at = Prologue;
            while (at < header.Length)
            {
                ushort t = BitConverter.ToUInt16(header, at);
                int size = (int)BitConverter.ToUInt32(header, at + 2);
                if (t != tag) output.Write(header, at, 6 + size);
                at += 6 + size;
            }
            byte[] b = output.ToArray();
            BitConverter.GetBytes((uint)(b.Length - Prologue)).CopyTo(b, 12);
            return b;
        }

        [Test]
        public void TheHeaderCarriesTheKineticValueAndTheFlightReplays()
        {
            // Design §5.3: the kinetic value and its bounds in the header's entry of their own (tag 43); a recorded flight on asphalt (the
            // seats' hold through the start and the liftoff) replays bit for bit from it; a header without the entry reads no friction.
            DroneSpec spec = Drone();
            FlightSetup setup = Setup(spec, "asphalt");
            var core = new FlightCore(setup);
            LogHeader header = LogHeader.For(setup, core);
            header.WorldId = "floor";
            header.SetDrone(spec, spec.Nominal);
            var stream = new MemoryStream();
            var recorder = new FlightRecorder(stream, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            for (int k = 0; k < 3000; k++)
            {
                var stick = new StickSample { HostUs = k * FlightCore.StepUs, Arm = k >= 8, Throttle = k < 1000 ? 0 : Math.Min(1, (k - 1000) / 1500.0) * 0.7 };
                core.Advance(stick);
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
            }
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            LogHeader h = new FlightLogReader(new MemoryStream(stream.ToArray())).Header;
            LegBound file = spec.Legs.Clamp.FrictionKinetic;
            ContactScenarios.RepositoryMaterials(out ulong materials);
            ReplayResult r = FlightReplay.Run(new MemoryStream(stream.ToArray()), _ => SoilScenarios.Floor("asphalt"), spec.ContentHash, null,
                SoilScenarios.Table().Hash, materialsHash: materials);
            LegBound bare = LogHeader.Read(new MemoryStream(Without(LogHeader.For(setup, core).Encode(), 43))).Contacts.Legs.FrictionKinetic;
            Print($"header: kinetic {h.Contacts.Legs.FrictionKinetic.Value} in {h.Contacts.Legs.FrictionKinetic.Min}–"
                + $"{h.Contacts.Legs.FrictionKinetic.Max}; without the entry {bare.Value}; replay {r.Outcome}, {r.Steps} steps; {r.Message}");
            Clauses.All(c =>
            {
                c.That(file.Value, Is.EqualTo(0.20), "premise: the file's kinetic value");
                c.That(h.Contacts.Legs.FrictionKinetic.Value, Is.EqualTo(file.Value), "the header's value");
                c.That(h.Contacts.Legs.FrictionKinetic.Min, Is.EqualTo(file.Min), "the header's lower bound");
                c.That(h.Contacts.Legs.FrictionKinetic.Max, Is.EqualTo(file.Max), "the header's upper bound");
                c.That(h.Unknown, Is.Empty, "the reader knows the entry");
                c.That(bare.Value, Is.Zero, "a header without the entry reads no friction");
                c.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), r.Message);
            });
        }

        // ---- The cost ---------------------------------------------------------------------------------------------------------

        // Ten seconds on asphalt armed, the throttle stepped between 0.2 and 0.4 every half second (under the liftoff): the steps and
        // the sliding leg-steps counted, nothing allocated.
        static int Ground(FlightCore core, int from, int to)
        {
            int slides = 0;
            for (int k = from; k < to; k++)
            {
                core.Advance(new StickSample { HostUs = k * FlightCore.StepUs, Arm = true, Throttle = (k / 500) % 2 == 0 ? 0.2 : 0.4 });
                for (int c = 0; c < 4; c++)
                    if (core.Contacts.SocketOf(c).Sliding) slides++;
            }
            return slides;
        }

        // The chain swayed along x by ±3 mm at 2 Hz from step `from` to `to` (Sway's path, nothing booked): the sliding leg-steps.
        static int Swing(Chain chain, Double3 x0, int from, int to)
        {
            int slides = 0;
            for (int n = from; n < to; n++)
            {
                chain.Drive(Swung(x0, 0.003, 2, n));
                for (int c = 0; c < 4; c++)
                    if (chain.Model.SocketOf(c).Sliding) slides++;
            }
            return slides;
        }

        [Test]
        public void TenSecondsOnTheGroundAllocateNothing()
        {
            // Design §5.3: two Double3 and a flag a leg, 0 B in steady state: ten seconds of a flight on the ground (the whole core,
            // the seats holding) and ten seconds of the chain swayed as TheSwaysWorkIsTheSeats sways it (the seats sliding and at their
            // stops).
            DroneSpec spec = Drone();
            var core = new FlightCore(Setup(spec, "asphalt"));
            double y0 = core.State.Position.Y;
            Ground(core, 0, 1000);
            long before = AllocProbe.Before();
            int held = Ground(core, 1000, 11000);
            long flight = AllocProbe.After(before);
            Chain chain = AtRest(out Double3 x0);
            Swing(chain, x0, 0, 1000);
            before = AllocProbe.Before();
            int slides = Swing(chain, x0, 1000, 11000);
            long swayed = AllocProbe.After(before);
            Print($"{flight} B over 10 s of a flight on the ground ({held} sliding leg-steps; the body {(core.State.Position.Y - y0) * 1e3:F3} mm "
                + $"from its start); {swayed} B over 10 s of the chain swayed ({slides} sliding leg-steps)");
            Assert.That(core.State.Position.Y - y0, Is.LessThan(0.002), "premise: on the ground");
            Assert.That(core.Contacts.SocketOf(0).Hold, Is.GreaterThan(0), "premise: the seats hold");
            Assert.That(slides, Is.GreaterThan(1000), "premise: the seats slid");
            Assert.That(flight, Is.Zero, AllocProbe.Report());
            Assert.That(swayed, Is.Zero, AllocProbe.Report());
        }

        // ---- The file ---------------------------------------------------------------------------------------------------------

        [Test]
        public void TheFilesPlayAndStiffnessRatioAreTheirDerivations()
        {
            // drone.json (design §5.4–5.5): legs.clamp.play_rad and its bounds times grip_length_m are the bore's 0.2 mm clearance in
            // 0.1–0.4 mm (Knoop and Schoeppner 2017) within 2 %; contacts.friction_stiffness_ratio is Mindlin's 2(1 − ν)/(2 − ν) at the
            // tip's ν, 0.8235, within 1e-4.
            DroneSpec spec = Drone();
            double grip = spec.Legs.Clamp.GripLength;
            LegBound play = spec.Legs.Clamp.Play;
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            ContactSpec contacts = spec.BuildContacts(spec.Nominal, materials, hash, SoilScenarios.Table());
            double nu = contacts.TipPoisson, mindlin = 2 * (1 - nu) / (2 - nu);
            Print($"clearance {play.Value * grip * 1e3:F4} mm in {play.Min * grip * 1e3:F4}–{play.Max * grip * 1e3:F4} mm; ratio "
                + $"{contacts.FrictionStiffnessRatio} against Mindlin's {mindlin:F6} at ν {nu}");
            Clauses.All(c =>
            {
                c.That(play.Value * grip, Is.EqualTo(0.2e-3).Within(2).Percent, "the clearance");
                c.That(play.Min * grip, Is.EqualTo(0.1e-3).Within(2).Percent, "the clearance's lower bound");
                c.That(play.Max * grip, Is.EqualTo(0.4e-3).Within(2).Percent, "the clearance's upper bound");
                c.That(contacts.FrictionStiffnessRatio, Is.EqualTo(mindlin).Within(1e-4), "Mindlin's ratio at the tip's ν");
                c.That(contacts.FrictionStiffnessRatio, Is.EqualTo(0.8235).Within(1e-4), "0.8235");
            });
        }
    }
}
