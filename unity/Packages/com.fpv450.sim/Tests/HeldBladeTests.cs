using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // A held blade pushes the drone no harder than its free shaft can carry (w27-pilot-flight 1.9i, docs/reviews/w27-held-blade.md; the hand
    // tools/flightbench/handcalc/w27_held_blade.py). The known-wrong (ContactSpec.FreeShaft off) is the model's before it: the blade stood still on the drone.
    public sealed class HeldBladeTests
    {
        const int fl = 3, Blades = 3;
        const double R = 0.127, Thick = 0.015; // the branch's radius
        static readonly Double3 Up = new Double3(0, 1, 0);
        static readonly DroneSpec Spec = RepositoryDrone.Spec();

        // The blade's own spring's K_β = I_b·ω0² with its rotor still, N·m (150 Hz), and a station's sections by hand (drone.json's sheet).
        static readonly double Flap = Enumerable.Range(0, Spec.Blade.Stations.Length).Sum(k => Spec.Blade.Density * Spec.Blade.Fill[k] * Spec.Blade.Chord[k] * Spec.Blade.Thickness[k]
            * Spec.Blade.Span * R * Math.Pow(Spec.Blade.Stations[k] * R, 2)) * Math.Pow(2 * Math.PI * 150, 2);

        static int Station(double r) => Math.Max(0, Math.Min(Spec.Blade.Stations.Length - 1, (int)((r / R - Spec.Blade.Stations[0]) / Spec.Blade.Span + 0.5)));

        // The steady push along the shaft at r that breaks a station, N (the hand's strength: 0.7·σ_f·c·t²/6 over the arm).
        static double Strength(double r) => Enumerable.Range(0, Spec.Blade.Stations.Length).Where(k => Spec.Blade.Stations[k] * R < r - 1e-4)
            .Min(k => 0.7 * Spec.Blade.FlexuralStrength * Spec.Blade.Chord[k] * Math.Pow(Spec.Blade.Thickness[k], 2) / 6 / (r - Spec.Blade.Stations[k] * R));

        // The blade across its motion and along it at r, m.
        static (double Front, double Plan) Section(double r)
        {
            int k = Station(r);
            double c = Spec.Blade.Chord[k], t = Spec.Blade.Thickness[k], a = Spec.Blade.SectionAngle[k];
            return (c * Math.Sin(a) + t * Math.Cos(a), c * Math.Cos(a) + t * Math.Sin(a));
        }

        /// <summary>fl's rotor, slow, stopped by a standing 30 mm timber branch the drone flies past at a speed, the branch's axis aside of its hub; from
        /// the stop on the drone is a free body in space with only the held blade's pushes on it, no gravity and no thrust.</summary>
        sealed class Branch
        {
            public readonly StrikeScenarios.Rig Rig;
            readonly Double3 _axis;
            public double Turned;              // the rotor's turn with the branch after the last step, rad/s
            public PropStrikes.PassRecord Last; // the held blade's last step

            /// <summary>Summed over the held steps, J: what the pushes took from the drone, what the rotor and its motor gave, what the wood took of the blade that met it, what of
            /// that was carved, what the slide took, and the spring's energy now.</summary>
            public double Drone, Rotor, Wood, Carved, Rubbed, Spring;

            /// <summary>The most in a step: the moment about the shaft its bearing would have passed the drone, N·m·s; the push along the blade's own motion past what the
            /// rotor's momentum took over the same lever, N·s; the push in the disc's plane, N.</summary>
            public double Bearing, Unpaid, InPlane;

            public int Held;

            public Branch(double aside, double speed, double duty, Action<ContactSpec> edit = null, double omega = 380, double angle = 0, ulong seed = 1)
            {
                Double3 hub = Spec.Motors[fl].Position;
                _axis = StrikeScenarios.Sky + new Double3(hub.X + aside, 0, 0);
                double z = -Math.Sqrt(Math.Pow(R + Thick, 2) - aside * aside) - 0.002;
                Double3 start = StrikeScenarios.Sky + new Double3(0, 0, z - hub.Z), v = new Double3(0, 0, speed);
                FlightSetup setup = StrikeScenarios.Setup(Spec, start, Quat.Identity, StrikeScenarios.One(StrikeScenarios.Rod("timber", _axis, Thick, 1)), seed, true, null, SoilScenarios.Table());
                edit?.Invoke(setup.Contacts);
                Rig = new StrikeScenarios.Rig(setup, duty);
                Rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
                Rig.Now.RotorSpeed[fl] = omega;
                Rig.Now.RotorAngle[fl] = angle;
                for (int k = 1; k < 200 && !Rig.Core.Strikes.Record.Any(r => r.Corner == fl && r.Jammed); k++) Rig.Step(start + v * (k * FlightCore.Dt), v);
                Assert.That(Rig.Core.Strikes.Record.Any(r => r.Corner == fl && r.Jammed), Is.True, "the premise: the branch stops the rotor");
                Rig.Core.Strikes.Record.Clear();
            }

            public Double3 Hub => Rig.Now.Position + Spec.Motors[fl].Position;

            /// <summary>How far the branch's axis lies off the held blade's line, m.</summary>
            public double Off(int blade)
            {
                double a = Rig.Now.RotorAngle[fl] + 2 * Math.PI * blade / Blades;
                Double3 line = new Double3(Math.Cos(a), 0, (Spec.Motors[fl].Clockwise ? -1 : 1) * Math.Sin(a)), d = _axis - Hub;
                d = d - Up * d.Y;
                return Double3.Dot(d, line) > 0 ? (d - line * Double3.Dot(d, line)).Length() : double.PositiveInfinity;
            }

            public double Away => new Double3((_axis - Hub).X, 0, (_axis - Hub).Z).Length();

            /// <summary>One step of the drone's hub moved at a velocity by a stand that takes the pushes; the held blade's record, if one was held.</summary>
            public PropStrikes.PassRecord? Drag(Double3 v)
            {
                Rig.Free = false;
                Rig.Core.Strikes.Record.Clear();
                Rig.Step(Rig.Now.Position + v * FlightCore.Dt, v);
                int at = Rig.Core.Strikes.Record.FindIndex(r => r.Corner == fl && r.Grind);
                return at < 0 ? (PropStrikes.PassRecord?)null : Rig.Core.Strikes.Record[at];
            }

            /// <summary>One step of the drone on its own way; false when no blade was held in it.</summary>
            public bool Step()
            {
                Rig.Free = true;
                Rig.Core.Strikes.Record.Clear();
                Double3 v0 = Rig.Now.Velocity;
                Rig.Step(Rig.Now.Position + v0 * FlightCore.Dt, v0);
                int at = Rig.Core.Strikes.Record.FindIndex(r => r.Corner == fl && r.Grind);
                if (at < 0) return false;
                Assert.That(Rig.Core.Strikes.Record.Count, Is.EqualTo(1), "the premise: nothing else pushes the drone");
                Held++;
                PropStrikes.PassRecord r = Last = Rig.Core.Strikes.Record[at];
                MassProperties body = Rig.Core.Body;
                Double3 dv = Rig.DeltaV, dw = Rig.DeltaRate, j = dv * body.Mass, spin = body.Inertia * dw, arm = r.Point - Hub;
                double a = arm.Length(), J = r.Inertia, before = Rig.SpeedBefore[fl] + Turned, after = Rig.Now.RotorSpeed[fl] + (r.Jammed ? r.Turn : 0);
                Bearing = Math.Max(Bearing, Math.Abs((spin + Double3.Cross(Rig.Now.Position + body.CenterOfMass - Hub, j)).Y));
                Unpaid = Math.Max(Unpaid, Math.Abs(Double3.Dot(j, r.Motion) * a - J * (after - before)) / a);
                InPlane = Math.Max(InPlane, (j - Up * j.Y).Length() / FlightCore.Dt);
                double bend = r.BendForce * a / Flap, want = -Double3.Dot(v0, r.Motion) / a;
                Drone -= Double3.Dot(v0, j); // the push's work at the speed it met the drone at: what j does to it within the step is the integrator's
                Rotor += 0.5 * J * (before * before - after * after);
                Carved += r.Used;
                Rubbed += r.Friction;
                Wood += 0.5 * J * ((before - want) * (before - want) - (after - want) * (after - want));
                Spring = 0.5 * Flap * bend * bend;
                Turned = r.Turn;
                Rig.Now.BodyRate = default;
                return true;
            }
        }

        // The kill test: what the drone receives is what the rotor, its motor and the wood exchange. Its bearing passes the drone no moment about the shaft, so
        // the branch's push along the blade's motion is the rotor's lost momentum over the blade's radius, and what the drone and the rotor lose in
        // energy the wood, the slide and the bent blade take, but for the step's own ½·K_β·Δβ² (6 % at 10 m/s). Eight ways past the branch: either side of the hub, at 3 and 10 m/s, the
        // motor cut and at the hover's duty, the drone climbing at 0.4 m/s to wind the blade. The known-wrong pushed the drone about the shaft and along
        // the blade's motion with the rotor giving nothing.
        [Test]
        public void TheDroneGetsWhatTheRotorAndTheWoodExchange()
        {
            Clauses.All(c =>
            {
                double wrongBearing = 0, wrongUnpaid = 0;
                foreach (double aside in new[] { -0.06, 0.06 })
                    foreach (double speed in new[] { 3.0, 10 })
                        foreach (double duty in new[] { 0, StrikeScenarios.HoverDuty(Spec) })
                            foreach (bool on in new[] { true, false })
                            {
                                var b = new Branch(aside, speed, duty, s => s.FreeShaft = on, angle: aside > 0 ? 1.4 : 0);
                                b.Rig.Now.Velocity = b.Rig.Now.Velocity + Up * 0.4;
                                while (b.Step() && b.Held < 200) { }
                                string at = $"{aside * 1e3} mm aside, {speed} m/s, duty {duty:F2}{(on ? "" : ", the known-wrong")}";
                                double took = b.Wood + b.Rubbed + b.Spring;
                                TestContext.Out.WriteLine($"{at}: held {b.Held} steps; the drone lost {b.Drone:F4} J and the rotor {b.Rotor:F4}: the wood took {b.Wood:F4} (carved {b.Carved:F4}), rubbed {b.Rubbed:F4}, "
                                    + $"in the bend {b.Spring:F4}; at most {b.Bearing:E1} N·m·s about the shaft, {b.Unpaid:E1} N·s unpaid, {b.InPlane:F0} N in the disc's plane");
                                if (!on)
                                {
                                    wrongBearing = Math.Max(wrongBearing, b.Bearing);
                                    wrongUnpaid = Math.Max(wrongUnpaid, b.Unpaid);
                                    continue;
                                }
                                c.That(b.Held, Is.GreaterThan(speed > 5 ? 8 : 25), $"{at}: the premise: it is held on the way past");
                                c.That(b.Bearing, Is.LessThan(1e-12), $"{at}: a moment about the free shaft, N·m·s");
                                c.That(b.Unpaid, Is.LessThan(1e-12), $"{at}: a push along the blade's motion that no rotor paid, N·s");
                                c.That(b.Carved, Is.LessThan(b.Wood + 1e-12), $"{at}: no more carved than the wood took, J");
                                c.That(b.Drone + b.Rotor, Is.EqualTo(took).Within(0.07 * took), $"{at}: the energy line, J");
                            }
                c.That(wrongBearing, Is.GreaterThan(0.01), "the known-wrong turned the drone about the shaft, N·m·s in a step");
                c.That(wrongUnpaid, Is.GreaterThan(0.1), "and pushed it with no rotor paying, N·s in a step");
            });
        }

        // Along its motion the held blade pushes with its stalled motor: Kt·(d·V/R − I0) over its radius, 12 N at the hover's duty and 17 at full stick on the rig's sagging packs,
        // however fast the drone goes by. The hub stands still, so nothing turns the rotor.
        [TestCase(0.57)]
        [TestCase(1.0)]
        public void AlongItsMotionItPushesWithItsMotor(double duty)
        {
            DroneMotor motor = Spec.Motors[fl];
            var b = new Branch(-0.06, 3, 0.57);
            b.Rig.Duty = duty;
            PropStrikes.PassRecord r = default;
            for (int k = 0; k < 2; k++) r = b.Drag(default).Value;
            double a = (r.Point - b.Hub).Length(), kt = 60 / (2 * Math.PI * motor.Kv), volts = b.Rig.Core.Propulsion.BusVolts;
            double hand = kt * (duty * volts / motor.Resistance - motor.NoLoadCurrent) / a, push = -Double3.Dot(r.Impulse, r.Motion) / FlightCore.Dt;
            TestContext.Out.WriteLine($"duty {duty}: {push:F1} N against the blade's motion at {a * 1e3:F1} mm, by hand {hand:F1} on {volts:F1} V");
            Assert.That(push, Is.EqualTo(hand).Within(5).Percent, "the stalled motor's push, N");
            Assert.That(Double3.Dot(r.Impulse, Up), Is.Zero.Within(0.05 * push * FlightCore.Dt), "and next to nothing along the shaft: its pitch has not climbed");
        }

        // Ground on by its motor, the blade climbs its own pitch in the wood and winds its spring by it: β = Δψ·tan θ, pushing the drone to the thrust's side. The hub stands still.
        [Test]
        public void GroundOnItClimbsItsPitch()
        {
            var b = new Branch(-0.06, 3, 1.0);
            double from = b.Rig.Now.RotorAngle[fl], turned = 0, a = 0;
            PropStrikes.PassRecord r = default;
            for (int k = 0; k < 5; k++)
            {
                r = b.Drag(default).Value;
                a = (r.Point - b.Hub).Length();
                turned = Math.IEEERemainder(b.Rig.Now.RotorAngle[fl] - from, 2 * Math.PI);
            }
            double hand = Flap * turned * Math.Tan(Spec.Blade.SectionAngle[Station(a)]) / a;
            TestContext.Out.WriteLine($"ground on {turned * 1e3:F2} mrad: {r.BendForce:F3} N up the shaft, by hand {hand:F3}");
            Assert.That(turned, Is.GreaterThan(1e-4), "the premise: its motor grinds it on");
            Assert.That(r.BendForce, Is.EqualTo(hand).Within(3).Percent, "N");
        }

        // Along the shaft the blade is its own spring: the hub lifted at 1 m/s winds it by z/r, so it pulls the drone back by K_β·z/r², 1.4 N a millimetre at 122 mm, until
        // it breaks at its flatwise strength there, 41 mm on. The known-wrong stopped the drone's own mass in the first step and broke the blade on that.
        [Test]
        public void AlongTheShaftItIsASpringThatBreaksAtItsStrength()
        {
            const double lift = 1;
            var b = new Branch(-0.06, 3, 0);
            double z = 0, a = 0, last = 0, factor = 0;
            bool broke = false;
            for (int k = 0; k < 80 && !broke; k++)
            {
                PropStrikes.PassRecord r = b.Drag(Up * lift).Value;
                a = (r.Point - b.Hub).Length();
                z += lift * FlightCore.Dt;
                last = -r.BendForce;
                factor = b.Rig.Core.Strikes.Strength(fl, r.Blade);
                Assert.That(last, Is.EqualTo(Flap * z / (a * a)).Within(0.5).Percent, $"{z * 1e3:F0} mm up, N");
                broke = r.Mode == StrikeMode.Break;
            }
            TestContext.Out.WriteLine($"at {a * 1e3:F1} mm it breaks {z * 1e3:F0} mm up under {last:F1} N, by hand {Strength(a) * factor:F1}");
            Assert.That(broke, Is.True);
            Assert.That(last, Is.EqualTo(Strength(a) * factor).Within(4).Percent, "the push it breaks under, N");
            Assert.That(b.Drag(Up * lift), Is.Null, "and holds nothing more");

            PropStrikes.PassRecord wrong = new Branch(-0.06, 3, 0, s => s.FreeShaft = false).Drag(Up * lift) ?? default;
            TestContext.Out.WriteLine($"the known-wrong: {wrong.Impulse.Length() / FlightCore.Dt:F0} N in the first step, {wrong.Mode}");
            Assert.That(wrong.Impulse.Length() / FlightCore.Dt, Is.GreaterThan(200), "the known-wrong's first millimetre, N");
        }

        // Along its span it slides: the wood's friction (μ_k 0.35) on what presses it, the motor's push and its own spring's, and the spring's push stands square to the
        // turned blade, β = F·r/K_β off the shaft. Drawn in and out along the blade at 1 m/s with the blade wound 8 mm up.
        [TestCase(1)]
        [TestCase(-1)]
        public void AlongItsSpanItRubsAndLeans(int way)
        {
            var b = new Branch(-0.06, 3, 0.57);
            for (int k = 0; k < 8; k++) b.Drag(Up);
            Clauses.All(c =>
            {
                for (int k = 0; k < 6; k++)
                {
                    double angle = b.Rig.Now.RotorAngle[fl] + 2 * Math.PI * b.Rig.Core.Strikes.Last.Blade / Blades;
                    var line = new Double3(Math.Cos(angle), 0, (Spec.Motors[fl].Clockwise ? -1 : 1) * Math.Sin(angle));
                    PropStrikes.PassRecord r = b.Drag(line * way).Value;
                    Double3 along = r.Point - b.Hub;
                    double a = along.Length(), motor = Math.Abs(Double3.Dot(r.Impulse, r.Motion)), press = Math.Abs(Double3.Dot(r.Impulse, Up)), beta = press / FlightCore.Dt * a / Flap;
                    double hand = -way * 0.35 * (motor + press) - press * beta, got = Double3.Dot(r.Impulse, along * (1 / a));
                    TestContext.Out.WriteLine($"{(way > 0 ? "in" : "out")}, step {k}: {got * 1e3:F2} N along the span, by hand {hand * 1e3:F2} (pressed {press * 1e3:F1} N, turned {beta:F3} rad)");
                    c.That(got, Is.EqualTo(hand).Within(1).Percent, "N·s along the span");
                }
            });
        }

        // The blade stands where the wood is: a stop leaves its leading edge at the branch's near side, and there it stays as the drone flies past, the branch's axis as
        // far off its line at the end as at the start. The known-wrong took the round branch for a wall across the rim: it held the blade centimetres short of the
        // wood, and on the drone, so the drone's way dragged it through the branch.
        [Test]
        public void ItKeepsItsPlaceInTheWood()
        {
            Clauses.All(c =>
            {
                double wrong = 0;
                foreach (double aside in new[] { -0.06, 0.06 })
                    foreach (double speed in new[] { 3.0, 10 })
                    {
                        var b = new Branch(aside, speed, 0, angle: aside > 0 ? 1.4 : 0);
                        double least = double.PositiveInfinity, most = 0, near = double.PositiveInfinity;
                        while (b.Step())
                        {
                            double off = b.Off(b.Last.Blade);
                            least = Math.Min(least, off);
                            most = Math.Max(most, off);
                            near = Math.Min(near, b.Away);
                        }
                        TestContext.Out.WriteLine($"{aside * 1e3} mm aside, {speed} m/s: {b.Held} steps, the branch's axis {least * 1e3:F1} to {most * 1e3:F1} mm off the blade's line, down to {near * 1e3:F0} mm from the hub");
                        c.That(near, Is.LessThan(0.068), "the premise: it goes by the hub, m");
                        c.That(most, Is.LessThan(Thick + 0.007), "m: within the branch and half a blade");
                        c.That(most - least, Is.LessThan(0.003), "m: and stays there");
                        var line = new Branch(aside, speed, 0, s => s.FreeShaft = false, angle: aside > 0 ? 1.4 : 0);
                        line.Step();
                        wrong = Math.Max(wrong, line.Off(line.Last.Blade));
                    }
                c.That(wrong, Is.GreaterThan(0.030), "the known-wrong's blade, m off the branch's axis");
            });
        }

        // Let go, the rotor goes on as the branch turned it: forward past the one side of the hub, to a blade's speed over the wood; a rotor turned backward starts from rest.
        [TestCase(0.06, 1.4)]
        [TestCase(-0.06, 0)]
        public void LetGoItTurnsOn(double aside, double angle)
        {
            var b = new Branch(aside, 3, 0, angle: angle);
            while (b.Step()) { }
            TestContext.Out.WriteLine($"{aside * 1e3} mm aside: turned at {b.Turned:F1} rad/s by the branch, let go at {b.Rig.Now.RotorSpeed[fl]:F1}");
            Assert.That(Math.Abs(b.Turned), Is.GreaterThan(3), "the premise: it was turned");
            Assert.That(b.Rig.Now.RotorSpeed[fl], Is.EqualTo(Math.Max(0, b.Turned)).Within(1).Percent);
        }

        // surfaces.json's soils without their stones: the blade's own push alone.
        static SurfaceTable Stoneless()
        {
            SurfaceTable table = SoilScenarios.Table().Clone();
            for (int i = 0; i < table.Surfaces.Length; i++) table.Surfaces[i].Dry.StoneFraction = 0;
            return table;
        }

        // In soil the soil itself is the weaker: fl's rotor, upright, 20 mm deep, is stopped at 450 rad/s and its hub drawn along the face at 3 m/s and lifted across it at 0.5.
        // The push along the blade's motion is at most the motor's and p·h·L, the one along its shaft at most p·b·L (0.6 to 27 N by hand, 40 on the track), and
        // the one along its span at most the soil's shear strength c on what presses it, (b + h)·L, and the bent blade's lean.
        [TestCase("dry_crust", 20000)]
        [TestCase("dirt_track", 30000)]
        [TestCase("meadow_sod", 6000)]
        [TestCase("tilled", 2000)]
        [TestCase("crater_spoil", 1000)]
        public void InSoilItPushesNoHarderThanTheSoilBears(string surface, double cohesion)
        {
            var side = new Quat(0, 0, Math.Sqrt(0.5), Math.Sqrt(0.5)); // body up along world −x: the disc upright
            SurfaceTable table = Stoneless();
            double p = cohesion * PropStrikes.BearingFactor;
            int seen = 0;
            Clauses.All(c =>
            {
                for (int n = 0; n < 6; n++)
                {
                    FlightSetup setup = StrikeScenarios.Setup(Spec, StrikeScenarios.RimInto(Spec, side, fl, default, Up, 0.02, 0), side, null, 1, true, SoilScenarios.Floor(surface), table);
                    setup.Contacts.SoilCohesionSigma = 0;
                    var rig = new StrikeScenarios.Rig(setup, 0.57);
                    rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
                    rig.Now.RotorSpeed[fl] = 450;
                    rig.Now.RotorAngle[fl] = 2 * Math.PI / Blades * n / 6;
                    Double3 shaft = side.Rotate(Up), v = new Double3(0, 0, 3) + shaft * 0.5;
                    double worst = 0, across = 0, slide = 0;
                    for (int k = 1; k <= 40; k++)
                    {
                        rig.Core.Strikes.Record.Clear();
                        rig.Step(setup.StartPosition + v * (k * FlightCore.Dt), v);
                        foreach (PropStrikes.PassRecord r in rig.Core.Strikes.Record.Where(r => r.Corner == fl && r.Grind))
                        {
                            Double3 hub = rig.Now.Position + side.Rotate(Spec.Motors[fl].Position);
                            double a = (r.Point - hub).Length(), span = 2 * (r.TipBefore * R - a);
                            (double front, double plan) = Section(a);
                            double along = Math.Abs(Double3.Dot(r.Impulse, r.Motion)) / FlightCore.Dt, motor = r.Inertia * r.SpeedBefore / a / FlightCore.Dt, up = Math.Abs(Double3.Dot(r.Impulse, shaft)) / FlightCore.Dt;
                            worst = Math.Max(worst, along - Math.Max(motor, 1.05 * p * front * span));
                            across = Math.Max(across, up - 1.05 * p * plan * span);
                            slide = Math.Max(slide, Math.Abs(Double3.Dot(r.Impulse, (r.Point - hub) * (1 / a))) / FlightCore.Dt - 1.05 * cohesion * (plan + front) * span - up * up * a / Flap);
                            seen++;
                        }
                    }
                    c.That(worst, Is.LessThan(0.01), $"{surface}, phase {n}: N along the motion past the motor's push and what the soil bears");
                    c.That(across, Is.LessThan(0.01), $"{surface}, phase {n}: N along the shaft past what the soil bears");
                    c.That(slide, Is.LessThan(0.01), $"{surface}, phase {n}: N along the span past the soil's shear strength and the blade's lean");
                }
            });
            TestContext.Out.WriteLine($"{surface}: {seen} held steps");
            Assert.That(seen, Is.GreaterThan(5), "the premise: a blade held in it");
        }

        // Pressed flat into soil the blade lies in it from its root out and is loaded all along: its load's middle, 70 mm out, bends the root. The upturned drone's fl, stopped at 450 rad/s on
        // dry crust, is pressed down at 1 m/s: its blade breaks at its flatwise strength there, 189 N by hand, before the soil yields under it. Judged only inboard of
        // where the soil begins, it never broke.
        [Test]
        public void PressedFlatIntoSoilItBreaksAtItsRoot()
        {
            var over = new Quat(1, 0, 0, 0);
            FlightSetup setup = StrikeScenarios.Setup(Spec, StrikeScenarios.RimInto(Spec, over, fl, default, Up, 0.002, 0), over, null, 1, true, SoilScenarios.Floor("dry_crust"), Stoneless());
            setup.Contacts.SoilCohesionSigma = 0;
            var rig = new StrikeScenarios.Rig(setup, 0);
            rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            PropStrikes.PassRecord last = default;
            double y = 0;
            bool broke = false;
            for (int k = 0; k < 120 && !broke; k++)
            {
                bool held = last.Grind || last.Jammed;
                if (!held) rig.Now.RotorSpeed[fl] = 450;
                y -= held ? FlightCore.Dt : 0;
                rig.Core.Strikes.Record.Clear();
                rig.Step(setup.StartPosition + Up * y, held ? Up * -1 : default);
                foreach (PropStrikes.PassRecord r in rig.Core.Strikes.Record.Where(r => r.Corner == fl && r.Jammed | r.Grind)) last = r;
                broke = last.Mode == StrikeMode.Break;
            }
            double a = (last.Point - (rig.Now.Position + over.Rotate(Spec.Motors[fl].Position))).Length(), hand = Strength(a) * rig.Core.Strikes.Strength(fl, last.Blade);
            TestContext.Out.WriteLine($"pressed {-y * 1e3:F0} mm: {Math.Abs(last.BendForce):F0} N at {a * 1e3:F0} mm, {(broke ? "breaks" : "whole")} (by hand {hand:F0} N), its tip then at {last.TipAfter * R * 1e3:F0} mm");
            Assert.That(broke, Is.True);
            Assert.That(Math.Abs(last.BendForce), Is.EqualTo(hand).Within(5).Percent, "N");
            Assert.That(last.TipAfter * R, Is.LessThan(a), "m: inboard of the load's middle");
        }

        // A blade skimming a face laid flat on its disc lies in a groove open to the face's side: a timber block over the drone, its underside 1 mm into fl's blades. Lifted into it the
        // blade pushes the drone down; let down again, the wood pulls nothing.
        [Test]
        public void FromAnOpenGrooveItOnlyPushesOut()
        {
            Double3 hub = StrikeScenarios.Sky + Spec.Motors[fl].Position;
            RuntimeObject[] over = StrikeScenarios.One(StrikeScenarios.Box("timber", new Double3(hub.X, hub.Y + 0.003 + 0.25, hub.Z), new Double3(1, 0.25, 1)));
            FlightSetup setup = StrikeScenarios.Setup(Spec, StrikeScenarios.Sky, Quat.Identity, over, 1, true, null, SoilScenarios.Table());
            var rig = new StrikeScenarios.Rig(setup, 0.57);
            rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            double down = 0, up = 0;
            int held = 0;
            double y = 0;
            for (int k = 0; k < 60; k++)
            {
                double v = k < 10 ? 0 : k < 20 ? 0.1 : -0.1;
                y += v * FlightCore.Dt;
                rig.Core.Strikes.Record.Clear();
                rig.Step(setup.StartPosition + Up * y, Up * v);
                foreach (PropStrikes.PassRecord r in rig.Core.Strikes.Record.Where(r => r.Corner == fl && r.Grind))
                {
                    held++;
                    down = Math.Min(down, r.BendForce);
                    up = Math.Max(up, r.BendForce);
                }
            }
            TestContext.Out.WriteLine($"held {held} steps: at most {-down:F1} N down, {up:F1} N up into the wood");
            Assert.That(held, Is.GreaterThan(30), "the premise: held in the wood");
            Assert.That(down, Is.LessThan(-1), "lifted a millimetre into it, N");
            Assert.That(up, Is.LessThanOrEqualTo(0), "a pull into the wood, N");
        }

        // The branch's rows of `flightbench --strike-rates`, which nothing held before: 8 seeds a speed into a 30 mm timber branch 60 mm outboard of fl's hub. In the tenth of a second
        // from the touch the stopped blades take from the drone what the hand has for them, under 0.7 N·s of the rotor's push and slide on a 5 kg drone, 5 % of its speed
        // at 3 m/s and less above; so it goes by on its line, and no motor meets the branch. The known-wrong takes half the speed at 3 m/s and swings a motor into the
        // branch on most seeds. What becomes of the drone after it, two of its rotors stopped, is `--strike-rates`'.
        [Test]
        public void ABranchDoesNotHoldTheDroneByAFreeRotor()
        {
            (double Kept, int Met) Fly(double speed, bool on)
            {
                var kept = new double[8];
                int met = 0;
                System.Threading.Tasks.Parallel.For(0, kept.Length, n =>
                {
                    double touch = double.NaN, then = double.NaN;
                    bool motor = false;
                    BreakScenarios.Strike(Spec, BreakScenarios.Target.Branch, speed, (ulong)(n + 1), 0.1, (core, since) =>
                    {
                        if (double.IsNaN(since)) return;
                        if (double.IsNaN(touch)) touch = core.State.Velocity.Z;
                        else then = core.State.Velocity.Z;
                        for (int i = 0; i < core.Events.Count; i++)
                            motor |= core.Events[i].Kind == EventKind.ContactMade && core.Events[i].Object >= 0 && core.Events[i].Part < Spec.Parts.Length
                                && Spec.Parts[core.Events[i].Part].Name.StartsWith("motor");
                    }, s => s.FreeShaft = on);
                    kept[n] = then / touch;
                    if (motor) System.Threading.Interlocked.Increment(ref met);
                });
                Array.Sort(kept);
                TestContext.Out.WriteLine($"{speed} m/s{(on ? "" : ", the known-wrong")}: {kept[0]:F3} to {kept[7]:F3} of the speed kept 0.1 s on, a motor met the branch on {met} of 8");
                return (kept[3], met);
            }
            Clauses.All(c =>
            {
                foreach (double speed in BreakScenarios.StrikeSpeeds)
                {
                    (double kept, int met) = Fly(speed, true);
                    c.That(kept, Is.GreaterThan(0.93), $"{speed} m/s: of its speed, the middle seed");
                    c.That(met, Is.LessThan(2), $"{speed} m/s: a motor met the branch");
                }
                (double Kept, int Met) wrong = Fly(3, false);
                c.That(wrong.Kept, Is.LessThan(0.6), "the known-wrong at 3 m/s: of its speed, the middle seed");
                c.That(wrong.Met, Is.GreaterThan(5), "and a motor swung into the branch");
            });
        }

        // A flight whose blades are held replays headless bit for bit, and the steps that hold one allocate nothing: the first hard hit on a wall whose props stand in the ground after it
        // for 50 steps.
        [Test]
        public void AFlightWithHeldBladesReplaysBitForBitAndAllocatesNothing()
        {
            MemoryStream stream = null;
            FlightRecorder recorder = null;
            long steps = 0, held = 0, passes = 0, bytes = 0, before = 0;
            for (ulong seed = 0x450F; seed < 0x450F + 24 && held <= 50; seed++) StrikeScenarios.HardHit(Spec, seed, null, (setup, core) =>
            {
                recorder?.Close();
                (stream, steps, held, passes, bytes) = (new MemoryStream(), 0, 0, 0, 0);
                LogHeader header = LogHeader.For(setup, core);
                header.WorldId = "test-range";
                header.SetDrone(Spec, Spec.Nominal);
                recorder = new FlightRecorder(stream, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            }, (core, stick) =>
            {
                long grew = steps > 0 ? AllocProbe.After(before) : 0;
                if (core.Strikes.Passes > passes && core.Strikes.Last.Grind)
                {
                    held++;
                    if (held > 1) bytes += grew; // the first is the code's own first run
                }
                passes = core.Strikes.Passes;
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
                steps++;
                before = AllocProbe.Before();
            });
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            ContactScenarios.RepositoryMaterials(out ulong materials);
            ReplayResult replay = FlightReplay.Run(new MemoryStream(stream.ToArray()), id => new FlightWorld(RangeScenarios.World), Spec.ContentHash,
                surfacesHash: SoilScenarios.Table().Hash, materialsHash: materials);
            TestContext.Out.WriteLine($"{held} of {steps} steps held a blade, {bytes} B in them; replay: {replay.Outcome}, {replay.Steps} steps; {replay.Message}");
            Assert.That(held, Is.GreaterThan(50), "the premise: blades held");
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
            Assert.That(replay.Steps, Is.EqualTo(steps));
            Assert.That(bytes, Is.Zero, "0 B a step" + AllocProbe.Report());
        }

        // The header's entry 62 carries the switch, and a log without the entry flew the held blade as a part of the drone: it reads as off.
        [Test]
        public void TheHeaderCarriesTheFreeShaft()
        {
            FlightSetup setup = StrikeScenarios.Setup(Spec, StrikeScenarios.Sky, Quat.Identity, null, 1, true, null, SoilScenarios.Table());
            var core = new FlightCore(setup);
            foreach (bool on in new[] { true, false })
            {
                setup.Contacts.FreeShaft = on;
                byte[] log = LogHeader.For(setup, core).Encode(), older = Without(log, 62);
                Assert.That(older.Length, Is.EqualTo(log.Length - 8), "the entry's tag, its length and two bytes");
                Assert.That(LogHeader.Read(new MemoryStream(log)).Contacts.FreeShaft, Is.EqualTo(on));
                Assert.That(LogHeader.Read(new MemoryStream(older)).Contacts.FreeShaft, Is.False, "a log without the entry");
            }
        }

        // A header's bytes without one entry (each a u16 tag, a u32 length and its bytes after the prologue, which holds their length).
        static byte[] Without(byte[] file, int tag)
        {
            int at = LogHeader.PrologueSize;
            while (BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(at)) != tag) at += 6 + (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at + 2));
            int size = 6 + (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at + 2));
            var cut = new byte[file.Length - size];
            Array.Copy(file, cut, at);
            Array.Copy(file, at + size, cut, at, cut.Length - at);
            BinaryPrimitives.WriteUInt32LittleEndian(cut.AsSpan(12), (uint)(cut.Length - LogHeader.PrologueSize));
            return cut;
        }
    }
}
