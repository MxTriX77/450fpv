using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Fpv450.Sim;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Wind;

namespace Fpv450.FlightBench
{
    // The drone's response to gusts (w27, the pilot's P53; GustScenario), on the pilot's flight: 1.7 kg of cargo, legs on, the
    // pilot's rates. `--gusts [seeds]` prints:
    // - the drone: its mass, inertia and trimmed rotors;
    // - a 3 m/s gust step from the nose, the left and below at a hover, a hover in 6 m/s from the left and a 10 m/s cruise:
    //   the air's force and moment over its first 5 ms, flown against the hand's sum of the code's own laws, its parts, and
    //   the angles, rates, drift and heave it makes with the pilot's sticks frozen (the controller alone), held by the pilot,
    //   and the rigid body's open-loop angle ½(M/I)t² at 0.25 s; then each aero law switched off in turn;
    // - the rate loop's rejection of a moment at the state, |1/(1 + L)| (LoopScenario's map), and the angle a 1 N·m moment
    //   makes at each frequency open and closed;
    // - 60 s of turbulence (the first 10 s left out) at a 3 m hover, a 15 m hover and a 10 m/s cruise at 15 m, in still air,
    //   plain Severe and the Severe thunderstorm's bursts, on `seeds` seeds (4 by default): the body's rates and angles,
    //   their bands, the position, the camera's turn a PAL field, the air at the body and at the hubs and the gradient across
    //   the drone against von Kármán's, the controller alone (the sticks frozen 1 s every 4 s); then each law switched off.
    // A diagnosis, not an acceptance: GustTests hold the computable expectations. It returns 1 only if a flight crashes.
    internal static class GustsCase
    {
        const double Deg = 180 / Math.PI;
        static bool _ok;

        internal static bool Run(int seeds)
        {
            _ok = true;
            DroneSpec spec = PoweredFlightCase.Drone();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Steps(spec);
            Loop(spec);
            Turbulence(spec, seeds);
            Console.WriteLine($"gusts: {clock.Elapsed.TotalSeconds:F0} s; " + (_ok ? "every flight held" : "a flight crashed (FAIL)"));
            return _ok;
        }

        static string V(Double3 v, string f = "+0.000;-0.000") => $"({v.X.ToString(f)}, {v.Y.ToString(f)}, {v.Z.ToString(f)})";

        // ---------------------------------------------------------------- the steps

        static readonly (GustScenario.State State, GustScenario.Gust Gust)[] Cells =
        {
            (GustScenario.State.Hover, GustScenario.Gust.Head), (GustScenario.State.Hover, GustScenario.Gust.Side),
            (GustScenario.State.Hover, GustScenario.Gust.Up), (GustScenario.State.HoverInWind, GustScenario.Gust.Head),
            (GustScenario.State.HoverInWind, GustScenario.Gust.Side), (GustScenario.State.HoverInWind, GustScenario.Gust.Up),
            (GustScenario.State.Cruise, GustScenario.Gust.Head), (GustScenario.State.Cruise, GustScenario.Gust.Side),
            (GustScenario.State.Cruise, GustScenario.Gust.Up),
        };

        static readonly GustScenario.Off[] Laws =
        {
            GustScenario.Off.Flapping, GustScenario.Off.Edgewise, GustScenario.Off.HForce, GustScenario.Off.Drag, GustScenario.Off.Interference,
        };

        static void Steps(DroneSpec spec)
        {
            int n = Cells.Length;
            var frozen = new GustScenario.StepResult[n];
            var held = new GustScenario.StepResult[n];
            var off = new GustScenario.StepResult[n, Laws.Length];
            Parallel.For(0, n * (2 + Laws.Length), j =>
            {
                int c = j % n, v = j / n;
                if (v == 0) frozen[c] = GustScenario.Step(spec, Cells[c].State, Cells[c].Gust);
                else if (v == 1) held[c] = GustScenario.Step(spec, Cells[c].State, Cells[c].Gust, frozen: false);
                else off[c, v - 2] = GustScenario.Step(spec, Cells[c].State, Cells[c].Gust, Laws[v - 2]);
            });
            GustScenario.StepResult h = frozen[0];
            Console.WriteLine($"the drone at {GustScenario.Payload:F1} kg of cargo, legs on, the coil full: {h.Mass:F3} kg, inertia roll {h.RollInertia:F4}, "
                + $"pitch {h.PitchInertia:F4}, yaw {h.YawInertia:F4} kg·m²; the hover's rotors {h.Rpm:F0} rpm, {h.Thrust:F2} N each");
            Console.WriteLine($"a {GustScenario.Amplitude:F0} m/s gust step ({GustScenario.Ramp * 1000:F0} ms ramp, uniform over the drone) at {GustScenario.StepHeight:F0} m; "
                + "force body N (right, up, forward), moment body N·m (x pitch nose down, y yaw nose right, z roll left), over 5 ms after the ramp:");
            for (int c = 0; c < n; c++)
            {
                GustScenario.StepResult r = frozen[c], p = held[c];
                Console.WriteLine($"  {Cells[c].State,-11} {Cells[c].Gust,-4}: trim {r.Rpm:F0} rpm {r.Thrust:F2} N");
                Console.WriteLine($"    flown: force {V(r.Force)} (air {V(r.AirForce)}), moment {V(r.Moment, "+0.0000;-0.0000")} (air {V(r.AirMoment, "+0.0000;-0.0000")})");
                Console.WriteLine($"    hand:  force {V(r.HandForce)}, moment {V(r.HandMoment, "+0.0000;-0.0000")} = hubs {V(r.HubPart, "+0.0000;-0.0000")} + H {V(r.HPart, "+0.0000;-0.0000")} "
                    + $"+ drag {V(r.DragPart, "+0.0000;-0.0000")} + thrust {V(r.ThrustPart, "+0.0000;-0.0000")}");
                double olPitch = -r.Moment.X / r.PitchInertia * 0.5 * 0.0625 * Deg, olRoll = -r.Moment.Z / r.RollInertia * 0.5 * 0.0625 * Deg;
                Console.WriteLine($"    open loop at 0.25 s (½(M/I)t²): roll {olRoll:+0.00;-0.00}°, pitch {olPitch:+0.00;-0.00}°");
                Console.WriteLine($"    sticks frozen: roll {r.Roll:+0.00;-0.00}° ({r.RollAt25:+0.00;-0.00} at 0.25 s, {r.RollAt50:+0.00;-0.00} at 0.5 s), pitch {r.Pitch:+0.00;-0.00}° "
                    + $"({r.PitchAt25:+0.00;-0.00}, {r.PitchAt50:+0.00;-0.00}), yaw {r.Yaw:+0.00;-0.00}°; rates {r.RollRate:+0.0;-0.0} / {r.PitchRate:+0.0;-0.0} / {r.YawRate:+0.0;-0.0} °/s; "
                    + $"drift {r.Drift:F2} m, heave {r.Heave:F3} m");
                Console.WriteLine($"    pilot holding: roll {p.Roll:+0.00;-0.00}°, pitch {p.Pitch:+0.00;-0.00}°, yaw {p.Yaw:+0.00;-0.00}°; rates {p.RollRate:+0.0;-0.0} / {p.PitchRate:+0.0;-0.0} / {p.YawRate:+0.0;-0.0} °/s; "
                    + $"drift {p.Drift:F2} m, heave {p.Heave:F3} m");
                for (int l = 0; l < Laws.Length; l++)
                {
                    GustScenario.StepResult o = off[c, l];
                    Console.WriteLine($"    {Laws[l],-12} off: air moment {V(o.AirMoment, "+0.0000;-0.0000")}, force {V(o.Force)}; roll {o.Roll:+0.00;-0.00}°, pitch {o.Pitch:+0.00;-0.00}°, "
                        + $"yaw {o.Yaw:+0.00;-0.00}°, rates {o.RollRate:+0.0;-0.0} / {o.PitchRate:+0.0;-0.0} / {o.YawRate:+0.0;-0.0} °/s");
                }
            }
        }

        // ---------------------------------------------------------------- the loop

        static readonly double[] LoopHz = { 0.1, 0.25, 0.5, 1, 2, 4, 6.5, 10 };

        static void Loop(DroneSpec spec)
        {
            FcSettings settings = GustScenario.PilotSettings();
            LoopScenario.Trim trim = LoopScenario.TrimAt(LoopScenario.Drone(spec), GustScenario.Payload, LoopScenario.Regime.Hover, 0.9, settings);
            LoopScenario.Controller c = LoopScenario.Snapshot(settings, trim);
            LoopScenario.Plant p = LoopScenario.PlantAt(trim);
            Sym3 inertia = trim.Mass.Properties.Inertia;
            double[] axisInertia = { inertia.ZZ, inertia.XX, inertia.YY };
            Console.WriteLine($"the rate loop at the hover ({trim.Describe()}), the pilot's settings: |1/(1 + L)| and the angle of a 1 N·m sinusoidal moment, open / closed, deg:");
            for (int axis = 0; axis < 3; axis++)
            {
                Func<double, Complex> loop = LoopScenario.Loop(c, p, axis);
                var line = new System.Text.StringBuilder($"  {LoopScenario.AxisNames[axis],-5} {LoopScenario.Measure(loop)}\n       ");
                foreach (double hz in LoopHz)
                {
                    Complex s = 1 / (1 + loop(hz));
                    double w = 2 * Math.PI * hz, open = Deg / (axisInertia[axis] * w * w);
                    line.Append($" {hz:0.##} Hz {s.Magnitude:F3} ({open:F2}/{open * s.Magnitude:F3});");
                }
                Console.WriteLine(line.ToString());
            }
        }

        // ---------------------------------------------------------------- the turbulence

        static readonly GustScenario.Case[] Cases = { GustScenario.Case.Hover3, GustScenario.Case.Hover15, GustScenario.Case.Cruise };
        static readonly GustScenario.Air[] Airs = { GustScenario.Air.Still, GustScenario.Air.Severe, GustScenario.Air.Storm };
        static readonly GustScenario.Off[] TurbulenceLaws =
        {
            GustScenario.Off.Flapping, GustScenario.Off.Edgewise, GustScenario.Off.HForce, GustScenario.Off.Drag, GustScenario.Off.Interference,
            GustScenario.Off.OwnWake | GustScenario.Off.Asymmetry,
        };

        static void Turbulence(DroneSpec spec, int seeds)
        {
            var jobs = new List<(GustScenario.Case c, GustScenario.Air a, GustScenario.Off off, bool frozen, ulong seed)>();
            foreach (GustScenario.Case c in Cases)
                foreach (GustScenario.Air a in Airs)
                    for (int s = 0; s < (a == GustScenario.Air.Still ? 1 : seeds); s++)
                    {
                        jobs.Add((c, a, GustScenario.Off.None, false, (ulong)(s + 1)));
                        if (a != GustScenario.Air.Still) jobs.Add((c, a, GustScenario.Off.None, true, (ulong)(s + 1)));
                    }
            foreach (GustScenario.Case c in new[] { GustScenario.Case.Hover3, GustScenario.Case.Cruise })
                foreach (GustScenario.Off off in TurbulenceLaws)
                    for (int s = 0; s < seeds; s++)
                        jobs.Add((c, GustScenario.Air.Severe, off, false, (ulong)(s + 1)));
            var runs = new GustScenario.Turbulence[jobs.Count];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Parallel.For(0, jobs.Count, j => runs[j] = GustScenario.Fly(spec, jobs[j].c, jobs[j].a, jobs[j].seed, jobs[j].off, jobs[j].frozen));
            Console.WriteLine($"turbulence: {jobs.Count} flights of {GustScenario.Seconds:F0} s in {clock.Elapsed.TotalSeconds:F0} s, the first {GustScenario.Discard:F0} s left out; "
                + "means over the seeds [least–most]; roll, pitch, yaw:");
            foreach (GustScenario.Turbulence r in runs)
                if (r.Crashed)
                {
                    _ok = false;
                    Console.WriteLine($"  CRASHED: {r.Case} {r.Air} seed {r.Seed}");
                }
            foreach (GustScenario.Case c in Cases)
                foreach (GustScenario.Air a in Airs)
                {
                    var held = new List<GustScenario.Turbulence>();
                    var fro = new List<GustScenario.Turbulence>();
                    for (int j = 0; j < jobs.Count; j++)
                        if (jobs[j].c == c && jobs[j].a == a && jobs[j].off == GustScenario.Off.None)
                            (jobs[j].frozen ? fro : held).Add(runs[j]);
                    Print($"{c} {a}", held, fro);
                }
            Console.WriteLine("each law switched off, plain Severe:");
            foreach (GustScenario.Case c in new[] { GustScenario.Case.Hover3, GustScenario.Case.Cruise })
                foreach (GustScenario.Off off in TurbulenceLaws)
                {
                    var held = new List<GustScenario.Turbulence>();
                    for (int j = 0; j < jobs.Count; j++)
                        if (jobs[j].c == c && jobs[j].off == off) held.Add(runs[j]);
                    Print($"{c} Severe, {off} off", held, null);
                }
        }

        static string Stat(List<GustScenario.Turbulence> runs, Func<GustScenario.Turbulence, double> f, string format)
        {
            double sum = 0, lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            foreach (GustScenario.Turbulence r in runs)
            {
                double v = f(r);
                sum += v;
                lo = Math.Min(lo, v);
                hi = Math.Max(hi, v);
            }
            string mean = (sum / runs.Count).ToString(format);
            return runs.Count > 1 ? $"{mean} [{lo.ToString(format)}–{hi.ToString(format)}]" : mean;
        }

        static void Print(string name, List<GustScenario.Turbulence> held, List<GustScenario.Turbulence> frozen)
        {
            if (held.Count == 0) return;
            GustScenario.Turbulence first = held[0];
            string storm = first.Air == GustScenario.Air.Storm ? $", the storm's slow speed {Stat(held, r => r.StormSpeed, "F1")} m/s from second {Stat(held, r => r.StartSecond, "F0")}" : "";
            Console.WriteLine($"  {name} ({held.Count} seeds; the level's strength {Stat(held, r => r.Strength, "F2")} m/s{storm}):");
            Console.WriteLine($"    air at the body: mean {Stat(held, r => r.WindMean, "F2")} m/s, σ u {Stat(held, r => r.SigmaU, "F2")}, v {Stat(held, r => r.SigmaV, "F2")}, w {Stat(held, r => r.SigmaW, "F2")} m/s; "
                + $"at the hubs σ axial {Stat(held, r => r.AxialSigma, "F2")}, in-plane {Stat(held, r => r.InPlaneSigma, "F2")} m/s; across the drone σ axial front−rear {Stat(held, r => r.PitchGradient, "F3")}, "
                + $"left−right {Stat(held, r => r.RollGradient, "F3")}, diagonals {Stat(held, r => r.DiagonalGradient, "F3")}, in-plane front−rear {Stat(held, r => r.InPlaneGradient, "F3")} m/s");
            for (int a = 0; a < 3; a++)
            {
                int axis = a;
                var bands = new System.Text.StringBuilder();
                for (int b = 0; b < GustScenario.Bands.Length - 1; b++)
                {
                    int band = b;
                    bands.Append($" {GustScenario.Bands[b]:0.#}–{GustScenario.Bands[b + 1]:0.#} Hz {Stat(held, r => r.AngleBand[axis, band], "F3")};");
                }
                Console.WriteLine($"    {LoopScenario.AxisNames[a],-5}: rate RMS {Stat(held, r => r.RateRms[axis], "F2")} °/s, most {Stat(held, r => r.RatePeak[axis], "F1")}; angle RMS {Stat(held, r => r.AngleRms[axis], "F3")}°, "
                    + $"most {Stat(held, r => r.AnglePeak[axis], "F2")}°; bands:{bands}");
            }
            var residual = new System.Text.StringBuilder();
            for (int a = 0; a < 3; a++)
            {
                int axis = a;
                residual.Append($" {LoopScenario.AxisNames[a]} {Stat(held, r => r.ResidualStd[axis], "F3")}° (kurtosis {Stat(held, r => r.ResidualKurtosis[axis], "F2")});");
            }
            Console.WriteLine($"    the footage's residual (σ {GustScenario.ResidualSigma:F1} s, K§8.6 T1/T2/T5, T9):{residual}");
            var kicks = new System.Text.StringBuilder();
            for (int a = 0; a < 3; a++)
            {
                int axis = a;
                kicks.Append($" {LoopScenario.AxisNames[a]} {Stat(held, r => 100 * r.ResidualBeyond3[axis], "F2")} % of the time, {Stat(held, r => r.ResidualKicks3[axis], "F2")}/min;");
            }
            Console.WriteLine($"    its kicks past 3σ (a Gaussian's 0.27 % of the time):{kicks}");
            if (first.Air != GustScenario.Air.Still)
                Console.WriteLine($"    the along-wind air's integral time {Stat(held, r => r.WindTime, "F2")} s; L(z)/U at the reference height's mean {Stat(held, r => r.WindTimeAtReference, "F2")} s, "
                    + $"at the height's own mean {Stat(held, r => r.WindTimeAtLocal, "F2")} s; kurtosis of the axial air at a hub {Stat(held, r => r.AxialKurtosis, "F2")}, "
                    + $"of its front−rear difference {Stat(held, r => r.GradientKurtosis, "F2")}");
            Console.WriteLine($"    position: horizontal RMS {Stat(held, r => r.HorizontalRms, "F2")} m, most {Stat(held, r => r.HorizontalPeak, "F2")} m; height RMS {Stat(held, r => r.HeightRms, "F3")} m, "
                + $"most {Stat(held, r => r.HeightPeak, "F2")} m; the camera's turn a PAL field RMS {Stat(held, r => r.FieldTurnRms, "F3")}° "
                + $"({Stat(held, r => r.FieldTurnRms * GustScenario.PixelsPerDeg, "F1")} px at the centre), most {Stat(held, r => r.FieldTurnPeak, "F2")}°");
            if (frozen != null && frozen.Count > 0)
                Console.WriteLine($"    the angle's change over a window, RMS, roll / pitch / yaw: pilot holding 0.5 s {Stat(held, r => r.Held50[0], "F3")} / {Stat(held, r => r.Held50[1], "F3")} / "
                    + $"{Stat(held, r => r.Held50[2], "F3")}°, 1 s {Stat(held, r => r.Held100[0], "F3")} / {Stat(held, r => r.Held100[1], "F3")} / {Stat(held, r => r.Held100[2], "F3")}°; "
                    + $"sticks frozen (the controller alone) 0.5 s {Stat(frozen, r => r.Frozen50[0], "F3")} / {Stat(frozen, r => r.Frozen50[1], "F3")} / {Stat(frozen, r => r.Frozen50[2], "F3")}°, "
                    + $"1 s {Stat(frozen, r => r.Frozen100[0], "F3")} / {Stat(frozen, r => r.Frozen100[1], "F3")} / {Stat(frozen, r => r.Frozen100[2], "F3")}°");
        }
    }
}
