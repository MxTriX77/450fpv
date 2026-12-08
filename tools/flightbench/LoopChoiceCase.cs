using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fpv450.Sim;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Wind;
using static Fpv450.Sim.Tests.WobbleScenario;

namespace Fpv450.FlightBench
{
    // The bench for D-TBD-2's loop choice (w26-pid-wobble 1.6a, docs/reference-notes/loop-choice.md): `--loopchoice [seeds]` flies
    // the three PID sets the decision puts on the same seeds: the builder's numbers (FcSettings.Default, today's default), the
    // pilot's fleet set OTU10 (rate-tracking.md §4b) and the builder's loop (× 1.34, design 6). The cells are the ones that can
    // rule a set in or out by evidence:
    // 1. the states the clips fly (pid-wobble-clips.md): a hover and a 20 m/s cruise in Calm, 0.8 and 3 kg, and a 75 % climb,
    //    read as the clips were (motion_bands.py): the 6–14 Hz roll, the narrowband peak of a Welch spectrum, and the twist scan
    //    on the camera's turn as the recorder's frames sample it;
    // 2. D-108's punch-out shake (ShakeScenario: past the kick, on full punches out of a descent), and PHY-10's other inputs;
    // 3. the 200 °/s roll step on PropulsionTests' rig (D-045's band), and the full-stick roll on rate-tracking's (§3's rows);
    // 4. the light, fresh, hard punch (WobbleScenario.Punch, 1.4's cell), held 3 s and read by the second.
    // seeds (200 by default) is the climbs', the punches' and the shake cells' count; the hovers and the cruises fly a fifth of
    // it. It prints; it asserts, tunes and changes nothing.
    internal static class LoopChoiceCase
    {
        sealed class Set
        {
            public string Short, Name;
            public Func<FcSettings, FcSettings> Of;
        }

        static readonly Set[] Sets =
        {
            new Set { Short = "numbers", Name = "the builder's numbers (today's default)", Of = s => s },
            new Set { Short = "OTU10", Name = "the fleet's OTU10 (roll and pitch × 1.2, yaw as built; the configs' own, RateTrackingCase's variant)", Of = Otu10 },
            new Set { Short = "loop", Name = "the builder's loop (P, I, D and D min × 1.34 on every axis, design 6)", Of = s => LoopScenario.Scaled(s, BusRatio) },
        };

        // The OTU10 configs' PIDs (rate-tracking §4b): roll 78 / 24 / 84, pitch 72 / 24 / 78, D min 72; yaw 45 / 30 as the builder's.
        static FcSettings Otu10(FcSettings s)
        {
            s.p_roll = 78; s.i_roll = 24; s.d_roll = 84; s.d_min_roll = 72;
            s.p_pitch = 72; s.i_pitch = 24; s.d_pitch = 78; s.d_min_pitch = 72;
            return s;
        }

        static readonly DroneSpec Spec = PoweredFlightCase.Drone();
        const double Deg = 57.29577951308232;

        public static bool Run(int seeds)
        {
            var clock = Stopwatch.StartNew();
            int few = Math.Max(1, seeds / 5);
            Console.WriteLine($"the three sets on seeds 1–{seeds} a climb, punch and shake cell, 1–{few} a hover and cruise cell; " + Power.Describe());
            foreach (Set set in Sets)
            {
                FcSettings s = set.Of(FcSettings.Default);
                Console.WriteLine($"  {set.Short}: {set.Name}: roll {F(s.p_roll, "0.#")} / {F(s.i_roll, "0.#")} / {F(s.d_roll, "0.#")}, D min {F(s.d_min_roll, "0.#")}; "
                    + $"pitch {F(s.p_pitch, "0.#")} / {F(s.i_pitch, "0.#")} / {F(s.d_pitch, "0.#")}, D min {F(s.d_min_pitch, "0.#")}; yaw {F(s.p_yaw, "0.#")} / {F(s.i_yaw, "0.#")}; feedforward {F(s.f_roll, "0")} on every set");
            }
            RateTrackingCase.SessionSetupPrepare(Spec);

            ClipStates(few, seeds);
            Console.WriteLine($"  [{clock.Elapsed.TotalSeconds:F0} s]");
            Shake(seeds);
            Console.WriteLine($"  [{clock.Elapsed.TotalSeconds:F0} s]");
            Steps();
            Console.WriteLine($"  [{clock.Elapsed.TotalSeconds:F0} s]");
            Punches(seeds);
            Console.WriteLine($"  [{clock.Elapsed.TotalSeconds:F0} s]");
            Console.WriteLine($"loopchoice: {clock.Elapsed.TotalMinutes:F1} min; " + Power.Describe());
            return true;
        }

        // ---------------------------------------------------------------- 1. the states the clips fly

        // The camera's roll and pitch rates (the pilot's axes, rad/s) over [settle, settle + seconds) from the pilot's first step,
        // flown as WobbleScenario.Hover flies (armed over 16 steps, SimPilot from then on, the signals read every step); held (the
        // mixer throttle, 0–1) takes the height loop's place from HoverSeconds on, as WobbleScenario.Descent's. The flight's state
        // over the window: the horizontal speed, the tilt, the climb, the mixer throttle.
        sealed class Flown
        {
            public double[] Roll, Pitch;
            public double Speed, Tilt, Climb, Throttle;
        }

        static Flown Fly(FlightSetup setup, double settle, double seconds, Action<SimPilot> pilotSetup = null, double held = double.NaN)
        {
            var core = new FlightCore(setup);
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            pilotSetup?.Invoke(pilot);
            int from = (int)(settle * 1000), n = (int)(seconds * 1000), cut = (int)(HoverSeconds * 1000);
            var f = new Flown { Roll = new double[n], Pitch = new double[n] };
            for (int k = 0; k < 16; k++) core.Advance(new StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = k >= 8 });
            double stick = double.IsNaN(held) ? double.NaN : StickFor(core.Controller, held);
            for (int k = 0; k < from + n; k++)
            {
                if (k == cut && !double.IsNaN(held)) pilot.HeldThrottle = stick;
                core.Advance(pilot.Sticks(core, core.State.Step * FlightCore.StepUs));
                core.GetSignals(out FeedSignals signals);
                if (k < from) continue;
                ref readonly FlightState s = ref core.State;
                Double3 w = signals.CameraAngularVelocity, up = s.Attitude.Rotate(new Double3(0, 1, 0));
                f.Roll[k - from] = -w.Z;
                f.Pitch[k - from] = w.X;
                f.Speed += Math.Sqrt(s.Velocity.X * s.Velocity.X + s.Velocity.Z * s.Velocity.Z) / n;
                f.Climb += s.Velocity.Y / n;
                f.Tilt += Math.Acos(Math.Min(1, up.Y)) * Deg / n;
                f.Throttle += (s.Fc.Throttle - 1000) / 1000 / n;
            }
            return f;
        }

        // One flight's reading, the series dropped.
        sealed class Reading
        {
            public double Roll, Pitch;            // the angle's 6–14 Hz RMS over the window, ° (WobbleScenario.BandRms)
            public double[] RollPsd, PitchPsd;    // the angle's Welch PSD, one-sided, a bin of WelchDf
            public int Windows, Twists, Controls; // the twist scan on the frames
            public bool[] Twisted;                // which of its windows are twists
            public Flown State;
        }

        static Reading Read(Flown f)
        {
            int n = f.Roll.Length;
            var r = new Reading
            {
                Roll = BandRms(Detrend(f.Roll, 0, n), FromHz, ToHz, true), Pitch = BandRms(Detrend(f.Pitch, 0, n), FromHz, ToHz, true),
            };
            double[] roll = Angle(f.Roll), pitch = Angle(f.Pitch);
            r.RollPsd = Welch(roll);
            r.PitchPsd = Welch(pitch);
            TwistScan(Frames(roll), Frames(pitch), r);
            f.Roll = f.Pitch = null;
            r.State = f;
            return r;
        }

        // The turn's angle, °, from its rate (rad/s), from 0.
        static double[] Angle(double[] rate)
        {
            var a = new double[rate.Length];
            double sum = 0;
            for (int i = 0; i < rate.Length; i++) a[i] = sum += rate[i] * FlightCore.Dt * Deg;
            return a;
        }

        // motion_bands.welch at 1 kHz: Hann windows of WelchN (2.048 s, the clips' 64 frames are 2.13 s) every half window, each
        // less its least-squares line; the mean one-sided PSD, °² a bin.
        const int WelchN = 2048;
        const double WelchDf = 1000.0 / WelchN;

        static double[] Welch(double[] x)
        {
            var psd = new double[WelchN / 2 + 1];
            double[] w = Hann(WelchN), re = new double[WelchN], im = new double[WelchN];
            double norm = w.Sum(v => v * v);
            int count = 0;
            for (int s = 0; s + WelchN <= x.Length; s += WelchN / 2, count++)
            {
                Taper(x, s, WelchN, w, re, im);
                Fft(re, im);
                for (int k = 0; k < psd.Length; k++) psd[k] += (k > 0 && k < WelchN / 2 ? 2 : 1) * (re[k] * re[k] + im[k] * im[k]) / norm;
            }
            for (int k = 0; k < psd.Length; k++) psd[k] /= count;
            return psd;
        }

        // wind_stats.hanning: the symmetric window.
        static double[] Hann(int n)
        {
            var w = new double[n];
            for (int k = 0; k < n; k++) w[k] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * k / (n - 1));
            return w;
        }

        // x[s, s + n) less its least-squares line (wind_stats.detrend_linear), times w, into re; im cleared.
        static void Taper(double[] x, int s, int n, double[] w, double[] re, double[] im)
        {
            double tm = (n - 1) / 2.0, mean = 0, sxy = 0, sxx = 0;
            for (int i = 0; i < n; i++) mean += x[s + i];
            mean /= n;
            for (int i = 0; i < n; i++)
            {
                sxy += (i - tm) * x[s + i];
                sxx += (i - tm) * (i - tm);
            }
            double slope = sxy / sxx;
            for (int i = 0; i < n; i++)
            {
                re[i] = (x[s + i] - mean - slope * (i - tm)) * w[i];
                im[i] = 0;
            }
        }

        // The recorder's frames (pid-wobble-clips.md §1, ground-micro-motion.md §6): each shows the newest whole PAL field, 30 a
        // second from 50, the fields advancing 2, 2, 1; a frame's turn is the mean over its field's read, FieldRead of the field's
        // 20 steps (287 rows in 18.4 ms, design 8). They are read on the frames' own clock, as motion_bands reads a clip where the
        // retime finds no field step (a hover, a straight cruise).
        const int FieldRead = 18;
        const double Fps = 30;

        static double[] Frames(double[] angle)
        {
            int count = 0;
            while ((5 * count + 2) / 3 * FlightCore.FieldSteps + FieldRead <= angle.Length) count++;
            var frames = new double[count];
            for (int j = 0; j < count; j++)
            {
                int start = (5 * j + 2) / 3 * FlightCore.FieldSteps;
                double sum = 0;
                for (int i = 0; i < FieldRead; i++) sum += angle[start + i];
                frames[j] = sum / FieldRead;
            }
            return frames;
        }

        // motion_bands.twist_scan: 32-frame windows (1.07 s) every 8 frames. A window is a twist when the roll rate's amplitude
        // spectrum (each bin's angle times 2πf), from 2 Hz to below the Nyquist, tops at 9–11 Hz above twice its RMS over 4–6 Hz
        // (WobbleScenario.PeaksIn's test) and its roll over 6–14 Hz is at least its pitch's; the same led by pitch is a control.
        // The clips' third clause, roll at least twice the tracker's noise, has no counterpart: the sim's turn has no tracker.
        const int Scan = 32, Hop = 8;

        static void TwistScan(double[] roll, double[] pitch, Reading r)
        {
            double[] w = Hann(Scan), re = new double[Scan], im = new double[Scan];
            double norm = w.Sum(v => v * v);
            r.Twisted = new bool[roll.Length < Scan ? 0 : (roll.Length - Scan) / Hop + 1];
            for (int s = 0; s + Scan <= roll.Length; s += Hop)
            {
                (bool rollPeaks, double rollBand) = Window(roll, s, w, norm, re, im);
                (bool pitchPeaks, double pitchBand) = Window(pitch, s, w, norm, re, im);
                r.Windows++;
                if (rollPeaks && rollBand >= pitchBand)
                {
                    r.Twisted[s / Hop] = true;
                    r.Twists++;
                }
                if (pitchPeaks && pitchBand >= rollBand) r.Controls++;
            }
        }

        // A clip's length in scan windows, at every start in each flight: how many of those stretches hold no twist. That is how
        // often a clip of that length, flown on the set at a random moment, would read as the clip did (no twist); the windows
        // overlap and the twists come in runs, so it is counted from the flown series, never from the twist share.
        static (int Clean, int Starts) Stretches(bool[] twisted, int length)
        {
            int clean = 0, starts = 0, inside = 0;
            for (int i = 0; i < twisted.Length; i++)
            {
                if (twisted[i]) inside++;
                if (i >= length && twisted[i - length]) inside--;
                if (i < length - 1) continue;
                starts++;
                if (inside == 0) clean++;
            }
            return (clean, starts);
        }

        static (bool Peaks, double Band) Window(double[] x, int s, double[] w, double norm, double[] re, double[] im)
        {
            const double df = Fps / Scan;
            Taper(x, s, Scan, w, re, im);
            Fft(re, im);
            int top = -1, levels = 0;
            double best = -1, level = 0, band = 0;
            for (int i = 1; i < Scan / 2; i++)
            {
                double p = 2 * (re[i] * re[i] + im[i] * im[i]) / norm, f = i * df, amp = Math.Sqrt(p) * 2 * Math.PI * f;
                if (f >= 2 && amp > best)
                {
                    best = amp;
                    top = i;
                }
                if (f >= 4 && f <= 6)
                {
                    level += amp * amp;
                    levels++;
                }
                if (f >= FromHz && f <= ToHz) band += p;
            }
            return (top * df >= 9 && top * df <= 11 && best > 2 * Math.Sqrt(level / levels), band);
        }

        // motion_bands.narrow_peak on the Welch PSDs: the roll rate's peak over 6–14 Hz (a parabola through the log power when
        // inside the band), its full width at half power, its power over the band's median, roll over pitch there.
        struct Peak
        {
            public double Hz, Width, OverMedian, RollOverPitch;
            public bool Inside;
        }

        static Peak NarrowPeak(double[] roll, double[] pitch)
        {
            var rate = new double[roll.Length];
            for (int k = 0; k < rate.Length; k++) rate[k] = roll[k] * Math.Pow(2 * Math.PI * k * WelchDf, 2);
            int[] bins = Enumerable.Range(1, rate.Length - 1).Where(k => k * WelchDf >= FromHz && k * WelchDf <= ToHz).ToArray();
            int top = bins[0];
            foreach (int k in bins) if (rate[k] > rate[top]) top = k;
            double peak = rate[top];
            var p = new Peak { Hz = top * WelchDf, Inside = bins[0] < top && top < bins[bins.Length - 1] };
            if (p.Inside && Math.Min(rate[top - 1], rate[top + 1]) > 0)
            {
                double a = Math.Log(rate[top - 1]), b = Math.Log(rate[top]), c = Math.Log(rate[top + 1]);
                if (a - 2 * b + c < 0) p.Hz += 0.5 * (a - c) / (a - 2 * b + c) * WelchDf;
            }
            double Edge(int step)
            {
                for (int i = top; 0 < i + step && i + step < rate.Length; i += step)
                    if (rate[i + step] <= peak / 2) return (i + (rate[i] - peak / 2) / (rate[i] - rate[i + step]) * step) * WelchDf;
                return double.NaN;
            }
            p.Width = Edge(1) - Edge(-1);
            double median = bins.Select(k => rate[k]).OrderBy(v => v).ElementAt(bins.Length / 2);
            p.OverMedian = peak / median;
            p.RollOverPitch = Math.Sqrt(roll[top] / pitch[top]);
            return p;
        }

        // The roll rate PSD's top over 2–40 Hz, Hz; and the angle's 6–14 Hz power over its 4–15.5 Hz power (the clips' band to
        // their Nyquist, pid-wobble-clips.md §4).
        static double TopHz(double[] psd)
        {
            int top = -1;
            double best = -1;
            for (int k = 1; k < psd.Length; k++)
            {
                double f = k * WelchDf, v = psd[k] * f * f;
                if (f >= PeakFromHz && f <= PeakToHz && v > best)
                {
                    best = v;
                    top = k;
                }
            }
            return top * WelchDf;
        }

        static double BandShare(double[] psd)
        {
            double band = 0, wide = 0;
            for (int k = 1; k < psd.Length; k++)
            {
                double f = k * WelchDf;
                if (f >= FromHz && f <= ToHz) band += psd[k];
                if (f >= 4 && f < 15.5) wide += psd[k];
            }
            return band / wide;
        }

        static double[] MeanPsd(Reading[] runs, Func<Reading, double[]> of)
        {
            var m = new double[of(runs[0]).Length];
            foreach (Reading r in runs)
                for (int k = 0; k < m.Length; k++) m[k] += of(r)[k] / runs.Length;
            return m;
        }

        sealed class State
        {
            public string Name, Clips;
            public (string Letter, int Windows)[] Clean = { }; // the clips of this state that hold no twist, and their lengths in windows
            public Func<Set, ulong, FlightSetup> Setup;
            public double Settle, Seconds, Held = double.NaN;
            public Action<SimPilot> Pilot;
            public int Seeds;
        }

        // The light and the heavy hover as 1.4's heavy hover (WobbleScenario.CalmSetup: Calm, 20 m up, a full pack, 60 s; its
        // known draws), the cruise the same with the rotors' interference (the rear rotors in the front ones' wake, which forward
        // flight forms and a vertical one does not) held at 20 m/s by SimPilot as LoopScenario's cruise trim, and the climb at
        // a 75 % mixer throttle out of the punch's hover (still air, 300 m), SimPilot holding it level.
        static FlightSetup Calm(Set set, double payload, ulong seed, bool interference = false)
        {
            FlightSetup s = Setup(Spec, payload, seed, set.Of(FcSettings.Default));
            s.Wind = WindSetup.Of(WindLevel.Calm);
            s.StartPosition = new Double3(0, 20, 0);
            if (interference) s.Interference = Spec.BuildInterference();
            return s;
        }

        static void Cruise(SimPilot p)
        {
            p.HoldVelocity = true;
            p.TargetVelocity = new Double3(0, 0, LoopScenario.CruiseSpeed);
            p.MaxTiltSin = 0.8;
        }

        static void ClipStates(int few, int seeds)
        {
            const string hovers = "C, D, E near the ground: 0.000–0.014°; no 8–11 Hz roll line above about 0.005°; twists C 1/18 (the recorder's), D 2/21 (contact), E 0/27";
            const string cruises = "B, G, S calm: 0.000–0.040° (S 0.018–0.025°); twists B 3/35 (the recorder's), G 0/9, S 0/88; P in severe wind 0.014–0.044°";
            State[] states =
            {
                new State { Name = "hover, 0.8 kg, Calm, 20 m up, 60 s", Clips = hovers, Setup = (set, s) => Calm(set, 0.8, s), Settle = HoverSeconds, Seconds = 60, Seeds = few, Clean = new[] { ("E", 27) } },
                new State { Name = "hover, 3 kg, Calm, 20 m up, 60 s (1.4's heavy hover on the builder's numbers)", Clips = hovers, Setup = (set, s) => Calm(set, 3, s), Settle = HoverSeconds, Seconds = 60, Seeds = few, Clean = new[] { ("E", 27) } },
                new State { Name = "cruise 20 m/s, 0.8 kg, Calm, 20 m up, 45 s after 15 s to settle", Clips = cruises, Setup = (set, s) => Calm(set, 0.8, s, true), Pilot = Cruise, Settle = HoverSeconds + 15, Seconds = 45, Seeds = few, Clean = new[] { ("S", 88), ("G", 9) } },
                new State { Name = "cruise 20 m/s, 3 kg, Calm, 20 m up, 45 s after 15 s to settle", Clips = cruises, Setup = (set, s) => Calm(set, 3, s, true), Pilot = Cruise, Settle = HoverSeconds + 15, Seconds = 45, Seeds = few, Clean = new[] { ("S", 88), ("G", 9) } },
                new State { Name = "climb at 75 % mixer throttle, 0.8 kg, a full pack, still air; 1–4 s after the step", Clips = "none flies it", Setup = (set, s) => Setup(Spec, 0.8, s, set.Of(FcSettings.Default)), Held = 0.75, Settle = HoverSeconds + 1, Seconds = 3, Seeds = seeds },
            };
            Console.WriteLine();
            Console.WriteLine("== 1. The states the clips fly, read as the clips were: the camera's roll and pitch, 6–14 Hz RMS on the window; the mean Welch spectrum's "
                + "narrowband peak (motion_bands.narrow_peak); the twist scan on 30 frames a second (motion_bands.twist_scan; a planted sim-sized line fills over 80 % of the windows, broadband motion 3–4 %) ==");
            foreach (State st in states)
            {
                var cells = new Reading[Sets.Length][];
                for (int i = 0; i < Sets.Length; i++) cells[i] = new Reading[st.Seeds];
                Parallel.For(0, Sets.Length * st.Seeds, j =>
                {
                    int i = j / st.Seeds, s = j % st.Seeds;
                    cells[i][s] = Read(Fly(st.Setup(Sets[i], (ulong)(s + 1)), st.Settle, st.Seconds, st.Pilot, st.Held));
                });
                Console.WriteLine($"  {st.Name}; seeds 1–{st.Seeds}  [the clips: {st.Clips}]");
                for (int i = 0; i < Sets.Length; i++) PrintState(Sets[i], cells[i], cells[0], st.Clean);
            }
        }

        static void PrintState(Set set, Reading[] runs, Reading[] numbers, (string Letter, int Windows)[] clean)
        {
            double[] roll = runs.Select(r => r.Roll).ToArray();
            double[] rollPsd = MeanPsd(runs, r => r.RollPsd), pitchPsd = MeanPsd(runs, r => r.PitchPsd);
            Peak cell = NarrowPeak(rollPsd, pitchPsd);
            Peak[] seeds = runs.Select(r => NarrowPeak(r.RollPsd, r.PitchPsd)).ToArray();
            int windows = runs.Sum(r => r.Windows), twists = runs.Sum(r => r.Twists), controls = runs.Sum(r => r.Controls);
            Console.WriteLine($"    {set.Short}: roll 6–14 Hz, °: {Spread(roll)}; pitch {Spread(runs.Select(r => r.Pitch).ToArray())}; roll over pitch, the median seed's {F(Median(runs.Select(r => r.Roll / r.Pitch)), "0.00")}");
            if (set != Sets[0])
                Console.WriteLine($"      its roll over the builder's numbers', seed by seed: {Spread(runs.Select((r, k) => r.Roll / numbers[k].Roll).ToArray(), "0.000")}");
            Console.WriteLine($"      the seeds' mean spectrum: the roll rate's top over 2–40 Hz at {F(TopHz(rollPsd), "0.0")} Hz; over 6–14 Hz at {F(cell.Hz, "0.00")} Hz "
                + $"({(cell.Inside ? "inside the band" : "at its edge")}), {F(cell.Width, "0.00")} Hz wide at half power (a pure line {F(1.44 * WelchDf, "0.00")}), "
                + $"× {F(cell.OverMedian, "0.0")} the band's median, roll over pitch there {F(cell.RollOverPitch, "0.00")}; 6–14 Hz holds {F(100 * BandShare(rollPsd), "0")} % of the roll's 4–15.5 Hz power");
            Console.WriteLine($"      seed by seed: the 6–14 Hz top inside the band on {seeds.Count(p => p.Inside)} of {runs.Length}; × the band's median {Spread(seeds.Select(p => p.OverMedian).ToArray(), "0.0")}; "
                + $"width {Spread(seeds.Select(p => p.Width).ToArray(), "0.00")} Hz");
            Console.WriteLine($"      the twist scan: {twists} roll-led twists in {windows} windows ({F(100.0 * twists / windows, "0.0")} %), {controls} pitch-led controls ({F(100.0 * controls / windows, "0.0")} %); "
                + $"a seed's twist share {Spread(runs.Select(r => 100.0 * r.Twists / r.Windows).ToArray(), "0.0")} %");
            foreach ((string letter, int length) in clean)
            {
                var each = runs.Select(r => Stretches(r.Twisted, length)).ToArray();
                Console.WriteLine($"      a stretch as long as {letter}'s {length} windows with no twist, as {letter} reads: {F(100.0 * each.Sum(e => e.Clean) / each.Sum(e => e.Starts), "0.0")} % of "
                    + $"{each.Sum(e => e.Starts)} starts; a seed's share {Spread(each.Select(e => 100.0 * e.Clean / e.Starts).ToArray(), "0.0")} %; none on {each.Count(e => e.Clean == 0)} of {runs.Length} seeds");
            }
            Console.WriteLine($"      the flight: {F(runs.Average(r => r.State.Speed), "0.0")} m/s across, {F(runs.Average(r => r.State.Climb), "0.0")} m/s up, tilt {F(runs.Average(r => r.State.Tilt), "0.0")}°, "
                + $"mixer throttle {F(100 * runs.Average(r => r.State.Throttle), "0.0")} %");
        }

        // ---------------------------------------------------------------- 2. D-108's punch-out shake

        static readonly (string Name, double Payload, double Drop, bool Gentle)[] ShakeCells =
        {
            ("0 kg, a full punch from the hover", 0, 0, false),
            ("0 kg, a gentle ramp from the hover", 0, 0, true),
            ("0 kg, a full punch out of a 0.3 s drop (2.5 m/s)", 0, 0.3, false),
            ("0 kg, a full punch out of a 0.6 s drop (5.3 m/s)", 0, 0.6, false),
            ("0 kg, a full punch out of a 1.0 s drop (9 m/s)", 0, 1.0, false),
            ("2 kg, a full punch from the hover", 2, 0, false),
            ("2 kg, a gentle ramp from the hover", 2, 0, true),
            ("2 kg, a full punch out of a 0.3 s drop", 2, 0.3, false),
            ("2 kg, a full punch out of a 0.6 s drop", 2, 0.6, false),
            ("2 kg, a full punch out of a 1.0 s drop", 2, 1.0, false),
        };

        static void Shake(int seeds)
        {
            int cellsCount = ShakeCells.Length;
            var runs = new ShakeScenario.Result[Sets.Length, cellsCount, seeds];
            Parallel.For(0, Sets.Length * cellsCount * seeds, j =>
            {
                int i = j / (cellsCount * seeds), c = j / seeds % cellsCount, s = j % seeds;
                FlightSetup setup = ShakeScenario.Setup(Spec, ShakeCells[c].Payload, (ulong)(s + 1));
                setup.Settings = Sets[i].Of(FcSettings.Default);
                runs[i, c, s] = ShakeScenario.Fly(setup, ShakeCells[c].Drop, ShakeCells[c].Gentle, 1);
            });
            Console.WriteLine();
            Console.WriteLine($"== 2. D-108's punch-out shake (ShakeScenario: the drone 300 m up in still air, 0.9 of a pack; a field shows when it reaches {F(ShakeScenario.Margin, "0.00")} × the same flight's hover "
                + $"and at least {F(ShakeScenario.Visible, "0.000")}°; past the kick: shown for {F(ShakeScenario.KickSeconds, "0.0")} s or more); seeds 1–{seeds} a cell ==");
            for (int i = 0; i < Sets.Length; i++)
            {
                Console.WriteLine($"  {Sets[i].Short}:");
                int past = 0, descents = 0;
                for (int c = 0; c < cellsCount; c++)
                {
                    ShakeScenario.Result[] cell = Enumerable.Range(0, seeds).Select(s => runs[i, c, s]).ToArray();
                    double[] lengths = cell.Select(r => r.Duration).OrderBy(d => d).ToArray();
                    int shown = cell.Count(r => r.Fields > 0), kick = cell.Count(r => ShakeScenario.PastTheKick(r));
                    int pilots = cell.Count(r => ShakeScenario.LastsInTenths(r.Duration, 0.3, 0.7));
                    if (ShakeCells[c].Drop > 0)
                    {
                        past += kick;
                        descents += seeds;
                    }
                    Console.WriteLine($"    {ShakeCells[c].Name}: shown {shown}/{seeds}, past the kick {kick}/{seeds}; the length's median {F(lengths[seeds / 2], "0.00")} s, its 90 % {F(lengths[seeds - 1 - seeds / 10], "0.00")} s, "
                        + $"the longest {F(lengths[seeds - 1], "0.00")} s; 0.3–0.7 s on {pilots}/{seeds}; the peak's median {F(Median(cell.Select(r => r.Peak)), "0.000")}° (the threshold's {F(Median(cell.Select(r => r.Threshold)), "0.000")}°)"
                        + (ShakeCells[c].Drop == 1.0 && ShakeCells[c].Payload == 0 ? $"; the pilot's band (most in 0.3–0.7 s, and the median): {(ShakeScenario.PilotBand(pilots, seeds, lengths[seeds / 2]) ? "met" : "missed")}" : ""));
                }
                Console.WriteLine($"    past the kick on the six full punches out of a descent: {past}/{descents} ({F(100.0 * past / descents, "0.0")} %) [D-108: 21.5 % on model 96, 200 seeds; model 113: 187/720, 26.0 %, 120 seeds]");
                if (i == 0) continue;
                int more = 0, fewer = 0;
                for (int c = 0; c < cellsCount; c++)
                {
                    if (ShakeCells[c].Drop == 0) continue;
                    for (int s = 0; s < seeds; s++)
                    {
                        bool mine = ShakeScenario.PastTheKick(runs[i, c, s]), theirs = ShakeScenario.PastTheKick(runs[0, c, s]);
                        if (mine && !theirs) more++;
                        if (theirs && !mine) fewer++;
                    }
                }
                Console.WriteLine($"    against the builder's numbers, flight by flight (the same seed and cell): past the kick here only {more}, there only {fewer} "
                    + $"(a difference resolved past twice its noise when |{more} − {fewer}| > {F(2 * Math.Sqrt(more + fewer), "0.0")})");
            }
        }

        // ---------------------------------------------------------------- 3. the roll step

        struct StepRead
        {
            public double Target, Rise, Peak, Overshoot, Settle, LastMean, LastSpread;
        }

        static void Steps()
        {
            Console.WriteLine();
            Console.WriteLine("== 3. The roll step ==");
            Console.WriteLine("  PropulsionTests' rig (TheBuildersPidsHoldAStableLoop: the skids fixture at its nominal loadout, 500 m, still air, no rotor in-plane drag, no draws; "
                + "held 8 s by SimPilot, then a 200 °/s roll step at the hover's stick, 2 s; the body's rate) [D-045's band 20–40 %; the test prints 31.3 % on the builder's numbers on model 113; its comment's 34.3 % is an older model's]");
            var rig = new StepRead[Sets.Length];
            Parallel.For(0, Sets.Length, i => rig[i] = Step200(Sets[i].Of(FcSettings.Default)));
            for (int i = 0; i < Sets.Length; i++)
                Console.WriteLine($"    {Sets[i].Short}: 90 % in {F(1000 * rig[i].Rise, "0")} ms, peak {F(rig[i].Peak, "0.0")} °/s (overshoot {F(100 * rig[i].Overshoot, "0.0")} %), within 5 % from {F(1000 * rig[i].Settle, "0")} ms; "
                    + $"the last second {F(rig[i].LastMean, "0.00")} °/s mean, {F(rig[i].LastSpread, "0.00")} °/s peak to peak; D-045's band: {(rig[i].Overshoot >= 0.20 && rig[i].Overshoot <= 0.40 ? "inside" : "outside")}");

            ulong[] seeds = { 0x450F, 0x4510, 0x4511 };
            Console.WriteLine($"  rate-tracking's rig (RateTrackingCase: the session's drone, 1 kg, Calm, 100 m, the player default's rates and feedforward with the set's PIDs; held 6 s, "
                + $"then full roll stick for 2 s at the hover's throttle; the mean of seeds 0x{seeds[0]:X}–0x{seeds[2]:X}) [rate-tracking §3, model 36: as built 49 ms (33 %), OTU10 45 ms (38 %)]");
            var full = new StepRead[Sets.Length, seeds.Length];
            Parallel.For(0, Sets.Length * seeds.Length, j => full[j / seeds.Length, j % seeds.Length] = FullStick(Sets[j / seeds.Length].Of(RateTrackingCase.PlayerDefault()), seeds[j % seeds.Length]));
            for (int i = 0; i < Sets.Length; i++)
            {
                double rise = 0, overshoot = 0, target = 0;
                for (int s = 0; s < seeds.Length; s++)
                {
                    rise += full[i, s].Rise / seeds.Length;
                    overshoot += full[i, s].Overshoot / seeds.Length;
                    target = full[i, s].Target;
                }
                Console.WriteLine($"    {Sets[i].Short}: to {F(target, "0.0")} °/s, 90 % in {F(1000 * rise, "0")} ms, overshoot {F(100 * overshoot, "0.0")} % "
                    + $"(per seed {string.Join(" / ", Enumerable.Range(0, seeds.Length).Select(s => $"{F(1000 * full[i, s].Rise, "0")} ms, {F(100 * full[i, s].Overshoot, "0.0")} %"))})");
            }
        }

        // PropulsionTests.StepResponse, line for line (its helpers Core, Arm and HoldHeight, NoInPlaneDrag and SkidsDrone).
        static StepRead Step200(FcSettings settings)
        {
            DroneSpec skids = Skids();
            PropulsionSpec propulsion = skids.BuildPropulsion();
            propulsion.Props.HForce = 0;
            var core = new FlightCore(new FlightSetup
            {
                Seed = 1, World = FlightWorld.Floor(), Mass = skids.BuildMass(skids.Nominal), Propulsion = propulsion,
                StartPosition = new Double3(0, 500, 0), StartAttitude = Quat.Identity, StartPackCharge = 1, Settings = settings,
            });
            for (int k = 0; k < 8; k++) core.Advance(new StickSample { Arm = false });
            for (int k = 0; k < 8; k++) core.Advance(new StickSample { Arm = true });
            var pilot = new SimPilot(core.Controller, core.State.Position);
            double trim = 0;
            int n = 0;
            for (int k = 0; k < 8000; k++)
            {
                StickSample sticks = pilot.Sticks(core, core.State.Step * FlightCore.StepUs);
                core.Advance(sticks);
                if (k < 6000) continue;
                trim += sticks.Throttle;
                n++;
            }
            trim /= n;
            double lo = 0, hi = 1;
            for (int it = 0; it < 60; it++)
            {
                double mid = (lo + hi) / 2;
                if (core.Controller.SetpointOf(0, mid) < 200) lo = mid; else hi = mid;
            }
            double stick = (lo + hi) / 2;
            var r = new StepRead { Target = 200, Rise = double.NaN };
            double lastMin = double.MaxValue, lastMax = double.MinValue;
            for (int k = 0; k < 2000; k++)
            {
                core.Advance(new StickSample { Throttle = trim, Roll = stick, Arm = true });
                double rate = FlightCore.Gyro(core.State.BodyRate).Roll;
                r.Peak = Math.Max(r.Peak, rate);
                if (Math.Abs(rate - 200) > 10) r.Settle = (k + 1) / 1000.0;
                if (double.IsNaN(r.Rise) && rate >= 180) r.Rise = (k + 1) / 1000.0;
                if (k < 1000) continue;
                lastMin = Math.Min(lastMin, rate);
                lastMax = Math.Max(lastMax, rate);
                r.LastMean += rate / 1000;
            }
            r.Overshoot = (r.Peak - 200) / 200;
            r.LastSpread = lastMax - lastMin;
            return r;
        }

        // RateTrackingCase.Fly's roll step at full stick, its rise and overshoot (the hold only).
        static StepRead FullStick(FcSettings settings, ulong seed)
        {
            var core = new FlightCore(RateTrackingCase.Setup(Spec, 1, settings, seed));
            long Us() => core.State.Step * FlightCore.StepUs;
            for (int k = 0; k < 8; k++) core.Advance(new StickSample { HostUs = Us(), Arm = false });
            for (int k = 0; k < 8; k++) core.Advance(new StickSample { HostUs = Us(), Arm = true });
            var pilot = new SimPilot(core.Controller, core.State.Position);
            double trim = 0;
            int n = 0;
            for (int k = 0; k < 6000; k++)
            {
                StickSample st = pilot.Sticks(core, Us());
                core.Advance(st);
                if (k < 5000) continue;
                trim += st.Throttle;
                n++;
            }
            trim /= n;
            for (int k = 0; k < 200 || core.State.Step % 4 != 0; k++) core.Advance(new StickSample { HostUs = Us(), Arm = true, Throttle = trim });
            var r = new StepRead { Target = core.Controller.SetpointOf(0, 1), Rise = double.NaN };
            for (int k = 0; k < 2000; k++)
            {
                core.Advance(new StickSample { HostUs = Us(), Arm = true, Throttle = trim, Roll = 1 });
                double rate = FlightCore.Gyro(core.State.BodyRate).Roll;
                if (double.IsNaN(r.Rise) && rate >= 0.9 * r.Target) r.Rise = (k + 1) * FlightCore.Dt;
                r.Peak = Math.Max(r.Peak, rate);
            }
            r.Overshoot = (r.Peak - r.Target) / r.Target;
            return r;
        }

        // The skids fixture (assets-src/drone/drone_skids.json, PropulsionTests' drone), found from the working directory up.
        static DroneSpec Skids()
        {
            for (string dir = Directory.GetCurrentDirectory(); dir != null; dir = Path.GetDirectoryName(dir))
            {
                string path = Path.Combine(dir, "assets-src/drone/drone_skids.json");
                if (File.Exists(path)) return DroneSpec.Parse(File.ReadAllText(path));
            }
            throw new FileNotFoundException("assets-src/drone/drone_skids.json was not found from " + Directory.GetCurrentDirectory());
        }

        // ---------------------------------------------------------------- 4. the light, fresh, hard punch

        const double PunchHold = 3;

        struct PunchRead
        {
            public double[] Roll, Pitch;  // per second of the hold, the angle's 6–14 Hz RMS, °
            public double[] Spectrum;     // the first second's roll rate amplitude on Grid (1.4's cell)
            public double PeakHz, Throttle;
            public int Fields;
        }

        static void Punches(int seeds)
        {
            var runs = new PunchRead[Sets.Length, seeds];
            Parallel.For(0, Sets.Length * seeds, j =>
            {
                int i = j / seeds, s = j % seeds;
                Measure m = Punch(Setup(Spec, 0.8, (ulong)(s + 1), Sets[i].Of(FcSettings.Default)), PunchHold);
                var p = new PunchRead { Roll = new double[(int)PunchHold], Pitch = new double[(int)PunchHold], Throttle = m.MixerThrottle, Fields = m.Fields };
                for (int t = 0; t < (int)PunchHold; t++)
                {
                    double[] roll = Line(m.RollY, 1000 * t, 1000), pitch = Line(m.PitchY, 1000 * t, 1000);
                    p.Roll[t] = BandRms(roll, FromHz, ToHz, true);
                    p.Pitch[t] = BandRms(pitch, FromHz, ToHz, true);
                    if (t > 0) continue;
                    p.Spectrum = Amplitudes(roll);
                    p.PeakHz = PeakOf(p.Spectrum).Hz;
                }
                runs[i, s] = p;
            });
            Console.WriteLine();
            Console.WriteLine($"== 4. The light, fresh, hard punch (WobbleScenario.Punch: 0.8 kg, a full pack, still air 300 m up; hover {HoverSeconds:F0} s, then the throttle stick to full, "
                + $"sticks centred, held {PunchHold:F0} s); the first second is 1.4's cell; seeds 1–{seeds} ==");
            Console.WriteLine("  [1.4 on model 113: the builder's loop 0.108° (a line at 9.4 Hz, × 10.4 its 4–6 Hz level, 195 of 200 seeds peaking at 8.5–11 Hz); the numbers 0.078° (8.1 Hz, × 3.1: no line, 58 of 200)]");
            for (int i = 0; i < Sets.Length; i++)
            {
                PunchRead[] p = Enumerable.Range(0, seeds).Select(s => runs[i, s]).ToArray();
                double[] first = p.Select(r => r.Roll[0]).ToArray();
                var cell = p.Select(r => new Measure { Spectrum = r.Spectrum }).ToArray();
                double[] spectrum = MeanSpectrum(cell);
                (double hz, _) = PeakOf(spectrum);
                Console.WriteLine($"    {Sets[i].Short}: the first second's roll 6–14 Hz, °: {Spread(first)}; at 0.10° or more on {first.Count(r => r >= 0.10)} of {seeds}, above 3.5° on {first.Count(r => r > 3.5)}; "
                    + $"pitch {Spread(p.Select(r => r.Pitch[0]).ToArray())}; roll over pitch, the median seed's {F(Median(p.Select(r => r.Roll[0] / r.Pitch[0])), "0.00")}");
                Console.WriteLine($"      the seeds' mean spectrum peaks at {F(hz, "0.0")} Hz; its 8.5–11 Hz peak × {F(PeakOf(spectrum, 8.5, 11).Amplitude / LevelOf(spectrum, 4, 6), "0.0")} its 4–6 Hz level "
                    + $"({(PeaksIn(spectrum, 8.5, 11) ? "a line at 8.5–11 Hz" : "no line at 8.5–11 Hz")}); each seed's own peak at 8.5–11 Hz on {p.Count(r => r.PeakHz >= 8.5 && r.PeakHz <= 11)} of {seeds}");
                if (i > 0)
                    Console.WriteLine($"      its first second over the builder's numbers', seed by seed: {Spread(p.Select((r, s) => r.Roll[0] / runs[0, s].Roll[0]).ToArray(), "0.000")}");
                Console.WriteLine($"      roll 6–14 Hz by second of the hold, the median °: {string.Join(" / ", Enumerable.Range(0, (int)PunchHold).Select(t => F(Median(p.Select(r => r.Roll[t])), "0.0000")))}; "
                    + $"its 95 %: {string.Join(" / ", Enumerable.Range(0, (int)PunchHold).Select(t => F(Quantile(p.Select(r => r.Roll[t]), 0.95), "0.0000")))}; "
                    + $"the third over the first, seed by seed: {Spread(p.Select(r => r.Roll[2] / r.Roll[0]).ToArray(), "0.00")}");
                Console.WriteLine($"      D-108's fields over the {PunchHold:F0} s hold: on {p.Count(r => r.Fields > 0)} of {seeds} flights; mixer throttle {F(100 * p.Average(r => r.Throttle), "0.0")} %");
            }
        }

        // y[from, from + n) (°/s) less its least-squares line.
        static double[] Line(double[] y, int from, int n)
        {
            double mi = (n - 1) / 2.0, mean = 0, sxy = 0, sxx = 0;
            for (int i = 0; i < n; i++) mean += y[from + i];
            mean /= n;
            for (int i = 0; i < n; i++)
            {
                sxy += (i - mi) * (y[from + i] - mean);
                sxx += (i - mi) * (i - mi);
            }
            double slope = sxy / sxx;
            var r = new double[n];
            for (int i = 0; i < n; i++) r[i] = y[from + i] - mean - slope * (i - mi);
            return r;
        }

        // ---------------------------------------------------------------- the spreads

        static double Median(System.Collections.Generic.IEnumerable<double> x) => Quantile(x, 0.5);

        static double Quantile(System.Collections.Generic.IEnumerable<double> x, double q)
        {
            double[] a = x.Where(v => !double.IsNaN(v)).OrderBy(v => v).ToArray();
            if (a.Length == 0) return double.NaN;
            if (q == 0.5 && a.Length % 2 == 0) return 0.5 * (a[a.Length / 2 - 1] + a[a.Length / 2]);
            return a[(int)Math.Min(a.Length - 1, Math.Round(q * (a.Length - 1)))];
        }

        // min / 5 % / median / 95 % / max, as WobbleCase prints them.
        static string Spread(double[] x, string format = "0.0000")
        {
            double[] a = x.Where(v => !double.IsNaN(v)).OrderBy(v => v).ToArray();
            if (a.Length == 0) return "—";
            return $"{F(a[0], format)} / {F(Quantile(a, 0.05), format)} / {F(Median(a), format)} / {F(Quantile(a, 0.95), format)} / {F(a[a.Length - 1], format)}"
                + (a.Length < x.Length ? $" ({x.Length - a.Length} none)" : "");
        }
    }
}
