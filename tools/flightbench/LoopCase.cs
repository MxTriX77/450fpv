using System;
using System.Collections.Generic;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using static Fpv450.Sim.Tests.LoopScenario;

namespace Fpv450.FlightBench
{
    // The rate loop's map (w26-pid-wobble 1.1, design 2–7, docs/reference-notes/loop-margins.md): `--loop` prints, from the flown
    // code (LoopScenario), the roll, pitch and yaw loops' crossovers, margins and the peak of 1/(1 + L) over cargo 0.8 / 1 / 2 / 3
    // kg × state (descent 25 %, hover, cruise 20 m/s, static 75 %, static full) × pack 100 / 50 / 20 % × tune (the builder's
    // numbers, × 1.2, × 1.34, the 8S fixture); the light hover with the dynamic notches' flown positions; each factor of design 5
    // as its gain margin against its base; and the loop gain at the arms' modes at ζ 0.02 and 0.007 with and without the builder's
    // two notches (design 7, D-TBD-6). It prints; the bands are LoopMarginTests'. The design's §4 gain margin is printed beside
    // each row it has.
    internal static class LoopCase
    {
        static readonly double[] Cargo = { 0.8, 1, 2, 3 };
        static readonly Regime[] States = { Regime.Descent, Regime.Hover, Regime.Cruise, Regime.Static75, Regime.Full };
        static readonly double[] Packs = { 1, 0.5, 0.2 };

        // Design 4's roll gain margins, dB (the builder's numbers, 6S, a full pack), by state and cargo; NaN where it gives none.
        static double Design(Regime r, double cargo)
        {
            switch (r)
            {
                case Regime.Descent: return cargo == 0.8 ? 9.3 : double.NaN;
                case Regime.Hover: return cargo == 0.8 ? 5.6 : cargo == 1 ? 5.8 : cargo == 2 ? 6.9 : 8.3;
                case Regime.Cruise: return cargo == 0.8 ? 5.3 : double.NaN;
                case Regime.Static75: return cargo == 0.8 ? 4.0 : double.NaN;
                default: return cargo == 0.8 ? 3.3 : cargo == 1 ? 3.7 : cargo == 2 ? 5.6 : 7.1;
            }
        }

        public static bool Run()
        {
            DroneSpec spec = PoweredFlightCase.Drone();
            Drive drone = LoopScenario.Drone(spec), eight = EightS(spec);
            FcSettings builder = FcSettings.Default;
            var tunes = new (string name, Drive drive, FcSettings settings)[]
            {
                ("the builder's numbers, 6S", drone, builder),
                ("the builder's numbers × 1.2, 6S", drone, Scaled(builder, 1.2)),
                ("the builder's numbers × 1.34, 6S", drone, Scaled(builder, 1.34)),
                ("the builder's numbers on the 8S fixture", eight, builder),
            };
            bool ok = true;

            Console.WriteLine();
            Console.WriteLine("The loop's frame: the exact build, rigid, no inflow in the hover; D min at rest, the dynamic notches at their start");
            Console.WriteLine("positions; the search " + F(FromHz, "0.0") + "–" + F(ToHz, "0") + " Hz. Per row: roll's gain crossover, phase margin, phase");
            Console.WriteLine("crossover, gain margin and peak of 1/(1 + L); pitch's and yaw's gain margins; the trim.");
            foreach (var tune in tunes)
            {
                Console.WriteLine();
                Console.WriteLine("== " + tune.name + " ==");
                foreach (double cargo in Cargo)
                    foreach (Regime state in States)
                        foreach (double pack in Packs)
                        {
                            Trim trim = TrimAt(tune.drive, cargo, state, pack, tune.settings);
                            Plant plant = PlantAt(trim);
                            Controller c = Snapshot(tune.settings, trim);
                            Margins roll = Measure(Loop(c, plant, 0)), pitch = Measure(Loop(c, plant, 1)), yaw = Measure(Loop(c, plant, 2));
                            if (!(roll.GainMarginDb > 0)) ok = false;
                            double design = tune.drive == drone && tune.settings.p_roll == builder.p_roll && pack == 1 ? Design(state, cargo) : double.NaN;
                            Console.WriteLine($"  {F(cargo, "0.0")} kg {Name(state),-14} {F(pack * 100, "0"),3} %  roll {Row(roll)}"
                                + $"  pitch {F(pitch.GainMarginDb, "0.0")} dB  yaw {F(yaw.GainMarginDb, "0.0")} dB"
                                + (double.IsNaN(design) ? "" : $"  [design {F(design, "0.0")} dB]")
                                + $"  (mixer {F(trim.MixerThrottle * 100, "0.0")} %, {F(trim.MeanSpeed, "0")} rad/s, {F(trim.BusVolts, "0.00")} V,"
                                + $" TPA {F(c.State.TpaFactor, "0.00")}, × {F(c.Transition, "0.00")} in the mixer)");
                        }
            }

            // The light hover in full, every axis, and with the dynamic notches where a full build's hover leaves them.
            Console.WriteLine();
            Console.WriteLine("== the light hover (1 kg, full pack, the builder's numbers, 6S) ==");
            Trim light = TrimAt(drone, 1, Regime.Hover, 1, builder);
            Plant lightPlant = PlantAt(light);
            Controller lightC = Snapshot(builder, light);
            Console.WriteLine("  " + light.Describe());
            for (int axis = 0; axis < 3; axis++)
                Console.WriteLine($"  {AxisNames[axis],-5} " + Measure(Loop(lightC, lightPlant, axis)));
            Console.WriteLine("  at 10 Hz: C " + Polar(lightC.Pid(0, 10)) + " PID units a °/s, mixer " + F(lightC.MixerGain * 1000, "0.0000")
                + "e-3 duty a unit, P " + Polar(lightPlant.At(0, 10)) + " °/s a unit of duty, L " + Polar(lightC.At(0, 10) * lightPlant.At(0, 10)));
            Console.WriteLine("  gyro chain at 10 Hz " + Polar(lightC.GyroChain(0, 10)) + ", D-term chain " + Polar(lightC.DtermChain(10)));
            double[,] flown = FlownNotches(spec, 1, 1);
            Controller flownC = Snapshot(builder, light);
            for (int a = 0; a < 3; a++)
                for (int p = 0; p < flownC.Fc.Filters.NotchCount; p++) flownC.DynHz[a, p] = flown[a, p];
            Console.WriteLine($"  the dynamic notches after a full build's 8 s hover, roll: {F(flown[0, 0], "0")} / {F(flown[0, 1], "0")} / {F(flown[0, 2], "0")} Hz"
                + $" (start {F(lightC.DynHz[0, 0], "0")} / {F(lightC.DynHz[0, 1], "0")} / {F(lightC.DynHz[0, 2], "0")})");
            for (int axis = 0; axis < 3; axis++)
                Console.WriteLine($"  {AxisNames[axis],-5} flown notches: " + Measure(Loop(flownC, lightPlant, axis)));

            Console.WriteLine("  the cruise's trim: " + TrimAt(drone, 0.8, Regime.Cruise, 1, builder).Describe());

            Factors(spec, drone, eight, builder, flown);
            Arms(drone, eight, builder);
            Console.WriteLine();
            Console.WriteLine(ok ? "every roll loop has a positive gain margin" : "FAIL: a roll loop without gain margin");
            return ok;
        }

        // Design 5: each factor's gain margin against its base (the roll loop).
        static void Factors(DroneSpec spec, Drive drone, Drive eight, FcSettings builder, double[,] flown)
        {
            Console.WriteLine();
            Console.WriteLine("== what moves the margin (design 5), roll ==");
            double Gm(Drive d, double cargo, Regime r, double pack, FcSettings s, Action<Controller> change = null)
            {
                Trim t = TrimAt(d, cargo, r, pack, s);
                Controller c = Snapshot(s, t);
                change?.Invoke(c);
                return Measure(Loop(c, PlantAt(t), 0)).GainMarginDb;
            }
            void Line(string what, string size, params double[] gm)
            {
                var parts = new List<string>();
                foreach (double g in gm) parts.Add(F(g, "0.00"));
                Console.WriteLine($"  {what,-52} {size,-44} {string.Join(" → ", parts)} dB");
            }
            Line("cargo 3 → 2 → 1 → 0.8 kg, hover", "the mass build", Gm(drone, 3, Regime.Hover, 1, builder), Gm(drone, 2, Regime.Hover, 1, builder),
                Gm(drone, 1, Regime.Hover, 1, builder), Gm(drone, 0.8, Regime.Hover, 1, builder));
            Line("static thrust, hover → 75 % → full, 0.8 kg", "the rotors' speed, the sag, TPA", Gm(drone, 0.8, Regime.Hover, 1, builder),
                Gm(drone, 0.8, Regime.Static75, 1, builder), Gm(drone, 0.8, Regime.Full, 1, builder));
            Line("a fast cruise, 0.8 kg (hover → cruise)", "20 m/s", Gm(drone, 0.8, Regime.Hover, 1, builder), Gm(drone, 0.8, Regime.Cruise, 1, builder));
            Line("a descent, 0.8 kg (hover → 25 %)", "the airmode-off mixer included", Gm(drone, 0.8, Regime.Hover, 1, builder), Gm(drone, 0.8, Regime.Descent, 1, builder));
            Line("the pack, full → 50 % → 20 %, 1 kg hover", "the assumed OCV (B3)", Gm(drone, 1, Regime.Hover, 1, builder),
                Gm(drone, 1, Regime.Hover, 0.5, builder), Gm(drone, 1, Regime.Hover, 0.2, builder));
            double baseGm = Gm(drone, 1, Regime.Hover, 1, builder);
            Line("cold air, −15 °C, 1 kg hover (ρ only)", "k_T × 1.116; the winding and magnets are B2's", baseGm,
                Gm(drone.With("cold air", p => p.Props.ThrustCoefficient *= 1.116), 1, Regime.Hover, 1, builder));

            Trim light = TrimAt(drone, 1, Regime.Hover, 1, builder);
            Push punch = AntiGravity(builder, light, 0.2, 0.9, 0.080), chop = AntiGravity(builder, light, 0.7, 0.3, 0.060);
            Line("anti-gravity, a punch 0.2 → 0.9 in 80 ms, 1 kg hover", $"P × {F(punch.PeakP, "0.00")}, K_i × {F(punch.PeakI, "0.0")}", baseGm,
                Gm(drone, 1, Regime.Hover, 1, builder, c => c.AntiGravityOverride = punch.PeakAntiGravity));
            Line("anti-gravity, a chop 0.7 → 0.3 in 60 ms, 1 kg hover", $"P × {F(chop.PeakP, "0.00")}, K_i × {F(chop.PeakI, "0.0")}", baseGm,
                Gm(drone, 1, Regime.Hover, 1, builder, c => c.AntiGravityOverride = chop.PeakAntiGravity));
            foreach ((string name, Push push) in new[] { ("punch", punch), ("chop", chop) })
            {
                Controller boosted = Snapshot(builder, light);
                boosted.AntiGravityOverride = push.PeakAntiGravity;
                Console.WriteLine($"    the {name} at its peak: " + Measure(Loop(boosted, PlantAt(light), 0)));
            }

            // D min at a 10 °/s wobble at 10 Hz: the settled controller looped on with the wobble, its factor's mean over the last half second.
            Controller wobble = Snapshot(builder, light);
            FcState s = wobble.State;
            var stick = new StickSample { Arm = true, Throttle = light.Stick };
            double dMin = 0, rest = wobble.State.DMinLpf.Roll;
            int loops = FlightController.LoopHz;
            for (int k = 0; k < loops; k++)
            {
                wobble.Driver.Loop(ref s, stick, new Axes3 { Roll = 10 * Math.Sin(2 * Math.PI * 10 * k * FlightController.LoopDt) });
                if (k >= loops / 2) dMin += s.DMinLpf.Roll / (loops / 2);
            }
            Line("D min at a 10 °/s wobble at 10 Hz, 1 kg hover", $"D × {F(dMin / rest, "0.0000")} of its rest", baseGm,
                Gm(drone, 1, Regime.Hover, 1, builder, c => c.DMinOverride = dMin));
            Line("dynamic notches where a full build's hover leaves them", $"roll at {F(flown[0, 0], "0")} / {F(flown[0, 1], "0")} / {F(flown[0, 2], "0")} Hz", baseGm,
                Gm(drone, 1, Regime.Hover, 1, builder, c =>
                {
                    for (int a = 0; a < 3; a++)
                        for (int p = 0; p < c.Fc.Filters.NotchCount; p++) c.DynHz[a, p] = flown[a, p];
                }));
            Console.WriteLine($"  {"the sensor's chain in place of the ramp",-52} {"task 1.2 (the gyro on the board) measures it",-44}");
            Line("the rotor inertia × 0.7 / × 1.3, 1 kg hover", "drone.json's own band", baseGm,
                Gm(drone.With("J × 0.7", p => { for (int i = 0; i < 4; i++) p.Motors[i].RotorInertia *= 0.7; }), 1, Regime.Hover, 1, builder),
                Gm(drone.With("J × 1.3", p => { for (int i = 0; i < 4; i++) p.Motors[i].RotorInertia *= 1.3; }), 1, Regime.Hover, 1, builder));
            Line("the winding at 0.085 Ω, 1 kg hover", "the other published bench", baseGm,
                Gm(drone.With("R 0.085", p => { for (int i = 0; i < 4; i++) p.Motors[i].Resistance = 0.085; }), 1, Regime.Hover, 1, builder));
            Line("the prop at k_T 1.55e-5 / 1.69e-5, 1 kg hover", "the bench's own (LA-001)", baseGm,
                Gm(drone.With("kT 1.55", p => p.Props.ThrustCoefficient = 1.55e-5), 1, Regime.Hover, 1, builder),
                Gm(drone.With("kT 1.69", p => p.Props.ThrustCoefficient = 1.69e-5), 1, Regime.Hover, 1, builder));
            Line("the builder's bus, 8S, the same numbers, 1 kg hover", "the 8S fixture", baseGm, Gm(eight, 1, Regime.Hover, 1, builder));
            FcSettings airmode = builder;
            airmode.airmode = true;
            Line("airmode on, 1 kg hover", "the mixer's transition at 1", baseGm, Gm(drone, 1, Regime.Hover, 1, airmode));

            // The builder's bus at 10 Hz (spec): the thrust's response a unit of duty, and the loop gains of × 1.34 and of the fixture.
            Trim light8 = TrimAt(eight, 1, Regime.Hover, 1, builder);
            Plant p6 = PlantAt(light), p8 = PlantAt(light8);
            Controller c134 = Snapshot(Scaled(builder, 1.34), light), c8 = Snapshot(builder, light8);
            Console.WriteLine($"  at 10 Hz in the 1 kg hover: the 8S fixture's thrust a unit of duty × {F(p8.Acceleration(0, 10).Magnitude / p6.Acceleration(0, 10).Magnitude, "0.000")}"
                + $" the drone's; |L| × 1.34 on 6S {F((c134.At(0, 10) * p6.At(0, 10)).Magnitude, "0.000")}, the builder's on 8S {F((c8.At(0, 10) * p8.At(0, 10)).Magnitude, "0.000")}"
                + $" (mixer {F(light.MixerThrottle * 100, "0.0")} % against {F(light8.MixerThrottle * 100, "0.0")} %: × {F(c134.Transition, "0.00")} against {F(c8.Transition, "0.00")}"
                + $" in the mixer, TPA {F(c134.State.TpaFactor, "0.00")} against {F(c8.State.TpaFactor, "0.00")})");
        }

        // Design 7: the loop gain at the arms' modes.
        static void Arms(Drive drone, Drive eight, FcSettings builder)
        {
            Console.WriteLine();
            Console.WriteLine($"== the arms' modes (design 7, D-TBD-6): over {F(ArmFromHz, "0")}–{F(ArmToHz, "0")} Hz the largest |L| and the largest of its modal part"
                + " (the frame's elastic turn alone), with |L| there; hover, full pack ==");
            foreach (Drive d in new[] { drone, eight })
                foreach (double cargo in Cargo)
                {
                    Trim t = TrimAt(d, cargo, Regime.Hover, 1, builder);
                    if (d == drone)
                        Console.WriteLine($"  {F(cargo, "0.0")} kg: every mode as built {Hz(AirframeModesHz(t))} Hz; with the mounts × 1000 stiffer"
                            + $" (the cargo, coil and pack turning with the plates) {Hz(AirframeModesHz(t, 1000))} Hz");
                    Plant p = PlantAt(t);
                    Controller with = Snapshot(builder, t), without = Snapshot(WithoutTheNotches(builder), t);
                    for (int axis = 0; axis < 2; axis++)
                        foreach (double zeta in new[] { 0.02, 0.007 })
                        {
                            ArmGain a = ArmModes(t, p, with, axis, zeta), b = ArmModes(t, p, without, axis, zeta);
                            var modes = new List<string>();
                            foreach (double hz in a.ModesHz) modes.Add(F(hz, "0.0"));
                            Console.WriteLine($"  {d.Name,-24} {F(cargo, "0.0")} kg {AxisNames[axis],-5} ζ {F(zeta, "0.000")}: modes {string.Join(" / ", modes)} Hz;"
                                + $" with the notches |L| {F(a.Loop, "0.000")} at {F(a.PeakHz, "0.0")} Hz, modal {F(a.Modal, "0.000")} at {F(a.ModalHz, "0.0")} Hz (|L| {F(a.LoopAtModal, "0.000")});"
                                + $" without |L| {F(b.Loop, "0.000")} at {F(b.PeakHz, "0.0")} Hz, modal {F(b.Modal, "0.000")} at {F(b.ModalHz, "0.0")} Hz (|L| {F(b.LoopAtModal, "0.000")})");
                        }
                }
        }

        static string Hz(double[] hz)
        {
            var parts = new List<string>();
            foreach (double h in hz) parts.Add(F(h, "0.0"));
            return string.Join(" / ", parts);
        }

        static string Row(in Margins m) =>
            $"{F(m.GainCrossoverHz, "0.00")} Hz {F(m.PhaseMarginDeg, "0.0")}° | {F(m.PhaseCrossoverHz, "0.00")} Hz {F(m.GainMarginDb, "0.00")} dB | {F(m.Peak, "0.00")} @ {F(m.PeakHz, "0.0")} Hz";

        static string Polar(System.Numerics.Complex z) => F(z.Magnitude, "0.0000") + " at " + F(z.Phase * 180 / Math.PI, "0.0") + "°";
    }
}
