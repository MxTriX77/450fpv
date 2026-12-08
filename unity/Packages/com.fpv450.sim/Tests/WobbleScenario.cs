using System;
using System.Numerics;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Wind;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// The PID wobble's, the propwash's and the damaged prop's flights (w26-pid-wobble 1.4, design 8, 11, 12; spec
    /// rate-loop-margins requirement 3, gyro-sensor requirements 3 and 4; D-TBD-1, D-TBD-5). Each is the repository's drone as a
    /// pilot flies it (ShakeScenario.Setup: the motors' asymmetry with its per-flight draws, the rings, the flapping, each rotor's
    /// own wake and the airframe's modes; the board's gyro, model 113), so whatever wobble shows is the flown loop's own: nothing
    /// here adds a term to the pose, the feed or the renderer, and no constant is tuned.
    ///
    /// The measures, on the camera's turn rate (the body's rate with the frame's elastic turn, FeedSignals.CameraAngularVelocity,
    /// in the pilot's axes: roll −z, pitch +x) at 1 kHz over a window, its least-squares line removed:
    /// - the band's RMS, FromHz–ToHz: the rate's (°/s) and the angle's (°, each bin's rate over 2πf), on the window's own bins
    /// - the roll rate's amplitude spectrum on a PeakGridHz grid over PeakFromHz–PeakToHz (°/s), and its peak
    /// - D-108's field measure (ShakeScenario's, design 3i), mirrored here for a window of any length: the turn above
    ///   ShakeScenario.LowCorner, a field showing when its RMS reaches the larger of ShakeScenario.Visible and ShakeScenario.Margin
    ///   times the same flight's own fields over the ReferenceSeconds before the window
    ///
    /// The flights (each a named physical case; the numbers labelled):
    /// - Hover: held on station by SimPilot (the heavy, gentle case: 3 kg, 60 s, Calm)
    /// - Punch: the hover, then the throttle stick stepped to full and held PunchSeconds, sticks centred (the light, fresh, hard
    ///   punch: 0.8 kg, a full pack)
    /// - Arrest: PHY-10's arrested descent (ShakeScenario.Fly): the hover, the chop for ArrestDrop (9 m/s down), the full punch
    ///   until the descent stops, the hover's stick after; measured over ArrestSeconds from the punch
    /// - Descent: the hover, then the throttle stick held at a mixer throttle while SimPilot keeps the drone level and on
    ///   station; measured from DescentFrom to DescentTo after the cut, while the rotors sit in their ring (the wallow)
    /// - Damaged: DamageScenario's hover with 1 kg for DamageHoverSeconds, then the descent at DamageDescentThrottle; the board
    ///   gyro's own samples (8 kHz, before Betaflight's chain) in GyroFromHz–GyroToHz, the roll D term's line at the analysed
    ///   rotor's own rotation (correlated with its angle, as DamageScenario.Hover's 1/rev), and each motor's winding current
    ///   and temperature (the motors' heat, MotorHealth, with the contacts built for it)
    /// Test-side code (System.Math, allocations): the sim core's rules do not apply here.
    /// </summary>
    public static class WobbleScenario
    {
        /// <summary>The wobble's band, Hz (spec rate-loop-margins: the loop's phase crossover, 7–11 Hz, with a ring either side).</summary>
        public const double FromHz = 6, ToHz = 14;

        /// <summary>The spectrum's grid, Hz: its peak is searched over PeakFromHz–PeakToHz (the map's search band, design 4).</summary>
        public const double PeakFromHz = 2, PeakToHz = 40, PeakGridHz = 0.1;

        /// <summary>The hover before any input, s (ShakeScenario.HoverSeconds): the pilot's settling and the reference's 2 s.</summary>
        public const double HoverSeconds = ShakeScenario.HoverSeconds;

        /// <summary>The punch's hold at full throttle, s (spec: "held for 1.0 s").</summary>
        public const double PunchSeconds = 1.0;

        /// <summary>The chop before the arrest, s: 9 m/s down at it (ShakeCase's third drop, D-053's "from about 9 m/s").</summary>
        public const double ArrestDrop = 1.0;

        /// <summary>The arrest's window from the punch, s: the arrest (0.3–0.6 s at 0.8 kg, measured) and the ring after it.</summary>
        public const double ArrestSeconds = 0.6;

        /// <summary>The descent's window, s after the cut: the rotors in their ring (measured at 0.8 kg and 25 %: latched from
        /// 0.7–0.8 s, 3.8 m/s down, to 2.7–2.8 s, 13.8 m/s; past it the drone falls on to 23 m/s in the windmill state).</summary>
        public const double DescentFrom = 1.0, DescentTo = 2.6;

        /// <summary>The descent's mixer throttle (design 2's descent state, spec gyro-sensor: "sinks into its ring at 25 %").</summary>
        public const double DescentThrottle = 0.25;

        /// <summary>The damaged prop (design 11, D-TBD-5): one blade of the rear-right prop loses its outer 12.7 mm.</summary>
        public const int DamagedCorner = 0;
        public const double DamagedTip = 0.0127;

        /// <summary>The damaged prop's hover (spec: 120 s with 1 kg), and the descent after it (15 % mixer throttle) and its window.</summary>
        public const double DamageHoverSeconds = 120, DamageDescentThrottle = 0.15, DamageDescentFrom = 1, DamageDescentSeconds = 5;

        /// <summary>The raw gyro's band, Hz (spec gyro-sensor: every rotor's 1/rev and the arm's in-plane mode above it).</summary>
        public const double GyroFromHz = 100, GyroToHz = 250;

        /// <summary>The builder's bus ratio (design 6: the loaded 33.0 V over 24.6 V), the builder's loop as a fixture: the
        /// builder's numbers × it (LoopScenario.Scaled: P, I, D and D min of every axis).</summary>
        public const double BusRatio = 1.34;

        public static FcSettings BuildersNumbers => FcSettings.Default;
        public static FcSettings BuildersLoop => LoopScenario.Scaled(FcSettings.Default, BusRatio);

        /// <summary>The known-wrong: every gyro and D-term filter off (LoopScenario.NoFilters) on a tune's PIDs.</summary>
        public static FcSettings NoFilters(double scale) => LoopScenario.Scaled(LoopScenario.NoFilters(), scale);

        /// <summary>The ideal gyro, a known-wrong: the board's rate at the sample's instant, no noise, filter or code.</summary>
        public static GyroSpec Ideal => new GyroSpec { Chain = false };

        /// <summary>A known-wrong for roll's lead: the builder's loop with pitch flying roll's loop (roll's P, I, D and D min times
        /// the pitch-over-roll inertia at the payload), so the two axes' loops are alike (at the punch's state their gain margins
        /// within 0.01 dB, with no inflow and through the climb, 1.4b).</summary>
        public static FcSettings PitchFliesRollsLoop(DroneSpec spec, double payload)
        {
            FcSettings s = BuildersLoop;
            Sym3 inertia = spec.BuildMass(new Loadout { Payload = payload, Legs = true }).Properties.Inertia;
            double k = inertia.XX / inertia.ZZ;
            s.p_pitch = s.p_roll * k;
            s.i_pitch = s.i_roll * k;
            s.d_pitch = s.d_roll * k;
            s.d_min_pitch = s.d_min_roll * k;
            return s;
        }

        /// <summary>The punch's loop gain over the descent's (design 2: the thrust a unit of duty makes at full throttle, 1.37 of
        /// the hover's, over the 25 % descent's 0.58 with the airmode-off mixer): the descent flown on the builder's numbers times
        /// it is a known-wrong, the descent's loop at the arrest's gain (its map's peak at 8.7 Hz against 5.6 Hz, 1.4b).</summary>
        public const double ArrestGain = 2.36;

        const double Dt = FlightCore.Dt, Fs = 1 / FlightCore.Dt, Deg = 57.29577951308232, TwoPi = 2 * Math.PI;
        const int Arm = 16;

        // ---------------------------------------------------------------- setups

        /// <summary>The pilot's drone at a payload on a seed (ShakeScenario.Setup, modes on), a pack at charge, tuned.</summary>
        public static FlightSetup Setup(DroneSpec spec, double payload, ulong seed, FcSettings settings, double charge = 1, GyroSpec gyro = null)
        {
            FlightSetup s = ShakeScenario.Setup(spec, payload, seed);
            s.Settings = settings;
            s.StartPackCharge = charge;
            if (gyro != null) s.Gyro = gyro;
            return s;
        }

        /// <summary>The heavy hover's setup: in Calm (the pilot's level, its draws on the seed) 20 m over the floor (no ground's
        /// wash), a full pack.</summary>
        public static FlightSetup CalmSetup(DroneSpec spec, double payload, ulong seed)
        {
            FlightSetup s = Setup(spec, payload, seed, BuildersNumbers);
            s.Wind = WindSetup.Of(WindLevel.Calm);
            s.StartPosition = new Double3(0, 20, 0);
            return s;
        }

        // ---------------------------------------------------------------- the measures

        public struct Measure
        {
            /// <summary>The angle's RMS in FromHz–ToHz, degrees: roll, pitch.</summary>
            public double Roll, Pitch;

            /// <summary>The rate's RMS in FromHz–ToHz, °/s: roll, pitch.</summary>
            public double RollRate, PitchRate;

            /// <summary>The roll rate's amplitude spectrum's peak over PeakFromHz–PeakToHz: where, Hz, and its amplitude, °/s.</summary>
            public double PeakHz, Peak;

            /// <summary>The roll rate's amplitude on the grid (Grid), °/s, for a spectrum over seeds.</summary>
            public double[] Spectrum;

            /// <summary>The window's roll and pitch rates, °/s, their line removed (Detrend): for another band (BandRms).</summary>
            public double[] RollY, PitchY;

            /// <summary>D-108's measure over the window: the fields showing, the largest field's RMS turn, the reference's RMS
            /// and the threshold, degrees.</summary>
            public int Fields;
            public double FieldPeak, Hover, Threshold;

            /// <summary>The flight's own state over the window: the descent at its start (m/s down), when it was arrested (s
            /// after the input; NaN none), the share of it with a rotor in its ring, the mean rotor speed (rad/s), the mixer
            /// throttle's mean.</summary>
            public double Descent, ArrestedAfter, InRing, RotorSpeed, MixerThrottle;
        }

        /// <summary>The spectrum's grid, Hz.</summary>
        public static readonly double[] Grid = MakeGrid();

        static double[] MakeGrid()
        {
            int n = (int)Math.Round((PeakToHz - PeakFromHz) / PeakGridHz) + 1;
            var g = new double[n];
            for (int i = 0; i < n; i++) g[i] = PeakFromHz + i * PeakGridHz;
            return g;
        }

        /// <summary>x[from … from + n) (rad/s) in °/s with its least-squares line removed.</summary>
        public static double[] Detrend(double[] x, int from, int n)
        {
            double mi = (n - 1) / 2.0, sx = 0, sxy = 0, sxx = 0;
            for (int i = 0; i < n; i++) sx += x[from + i];
            double mean = sx / n;
            for (int i = 0; i < n; i++)
            {
                sxy += (i - mi) * (x[from + i] - mean);
                sxx += (i - mi) * (i - mi);
            }
            double slope = sxy / sxx;
            var y = new double[n];
            for (int i = 0; i < n; i++) y[i] = (x[from + i] - mean - slope * (i - mi)) * Deg;
            return y;
        }

        // The DFT of y at hz (the 1 kHz samples), the phasor stepped by multiplication.
        static Complex Dft(double[] y, double hz, double fs = Fs)
        {
            Complex step = Complex.FromPolarCoordinates(1, -TwoPi * hz / fs), p = 1, sum = 0;
            for (int i = 0; i < y.Length; i++)
            {
                sum += y[i] * p;
                p *= step;
            }
            return sum;
        }

        /// <summary>The RMS of y (°/s, detrended) in f0–f1 on the window's own bins (Parseval), of the rate or of the angle (°).</summary>
        public static double BandRms(double[] y, double f0, double f1, bool angle)
        {
            int n = y.Length;
            int k0 = Math.Max(1, (int)Math.Ceiling(f0 * n / Fs - 1e-9)), k1 = (int)Math.Floor(f1 * n / Fs + 1e-9);
            double sum = 0;
            for (int k = k0; k <= k1 && 2 * k < n; k++)
            {
                double f = k * Fs / n, amp = 2 * Dft(y, f).Magnitude / n, a = angle ? amp / (TwoPi * f) : amp;
                sum += 0.5 * a * a;
            }
            return Math.Sqrt(sum);
        }

        /// <summary>y's amplitude spectrum (°/s) on Grid.</summary>
        public static double[] Amplitudes(double[] y)
        {
            var a = new double[Grid.Length];
            for (int i = 0; i < Grid.Length; i++) a[i] = 2 * Dft(y, Grid[i]).Magnitude / y.Length;
            return a;
        }

        /// <summary>The largest of an amplitude spectrum on Grid over lo–hi: its frequency and size.</summary>
        public static (double Hz, double Amplitude) PeakOf(double[] spectrum, double lo = PeakFromHz, double hi = PeakToHz)
        {
            double best = -1, at = double.NaN;
            for (int i = 0; i < Grid.Length; i++)
                if (Grid[i] >= lo - 1e-9 && Grid[i] <= hi + 1e-9 && spectrum[i] > best)
                {
                    best = spectrum[i];
                    at = Grid[i];
                }
            return (at, best);
        }

        /// <summary>The root mean square of an amplitude spectrum on Grid over lo–hi: its level there, °/s.</summary>
        public static double LevelOf(double[] spectrum, double lo, double hi)
        {
            double sum = 0;
            int n = 0;
            for (int i = 0; i < Grid.Length; i++)
                if (Grid[i] >= lo - 1e-9 && Grid[i] <= hi + 1e-9)
                {
                    sum += spectrum[i] * spectrum[i];
                    n++;
                }
            return Math.Sqrt(sum / n);
        }

        /// <summary>Several flights' spectra as one: the root mean square of their amplitudes at each frequency (their mean power).</summary>
        public static double[] MeanSpectrum(Measure[] runs)
        {
            var m = new double[Grid.Length];
            foreach (Measure r in runs)
                for (int i = 0; i < Grid.Length; i++) m[i] += r.Spectrum[i] * r.Spectrum[i] / runs.Length;
            for (int i = 0; i < Grid.Length; i++) m[i] = Math.Sqrt(m[i]);
            return m;
        }

        /// <summary>
        /// A spectrum peaks at the loop's mode (spec: "peaks at 8.5–11 Hz"; the known-wrong's "no peak at 8.5–11 Hz above
        /// twice its level at 4–6 Hz"): its largest over PeakFromHz–PeakToHz lies in lo–hi and stands above twice its level at
        /// 4–6 Hz.
        /// </summary>
        public static bool PeaksIn(double[] spectrum, double lo, double hi)
        {
            (double hz, double peak) = PeakOf(spectrum);
            return hz >= lo && hz <= hi && PeakOf(spectrum, lo, hi).Amplitude > 2 * LevelOf(spectrum, 4, 6);
        }

        /// <summary>The window's measures from the camera's roll and pitch rates (rad/s) over [from, from + n).</summary>
        static Measure Of(double[] roll, double[] pitch, int from, int n)
        {
            double[] r = Detrend(roll, from, n), p = Detrend(pitch, from, n);
            var m = new Measure
            {
                Roll = BandRms(r, FromHz, ToHz, true), Pitch = BandRms(p, FromHz, ToHz, true),
                RollRate = BandRms(r, FromHz, ToHz, false), PitchRate = BandRms(p, FromHz, ToHz, false),
                Spectrum = Amplitudes(r), RollY = r, PitchY = p,
            };
            (m.PeakHz, m.Peak) = PeakOf(m.Spectrum);
            return m;
        }

        // ---------------------------------------------------------------- D-108's field measure

        /// <summary>
        /// D-108's field measure (design 3i), ShakeScenario.Fly's lines on a flight of any length: the camera's turn rate less
        /// a first-order low-pass of it at ShakeScenario.LowCorner, the angle that high-passed rate turns, leaking at the same
        /// corner; each field's RMS of that angle (three axes), degrees.
        /// </summary>
        sealed class Fields
        {
            readonly double _cut = 1 - 6.283185307179586 * ShakeScenario.LowCorner * FlightCore.Dt;
            Double3 _low, _angle;
            double _sum;
            int _count;

            /// <summary>One step's turn rate (body rad/s); the field's RMS turn when it closes, else NaN.</summary>
            public double Step(Double3 w)
            {
                _low = _low * _cut + w * (1 - _cut);
                _angle = _angle * _cut + (w - _low) * FlightCore.Dt;
                _sum += _angle.X * _angle.X + _angle.Y * _angle.Y + _angle.Z * _angle.Z;
                if (++_count < FlightCore.FieldSteps) return double.NaN;
                double rms = Math.Sqrt(_sum / _count) * Deg;
                _sum = 0;
                _count = 0;
                return rms;
            }
        }

        // ---------------------------------------------------------------- the flights

        /// <summary>A flight's per-step record from the pilot's first step: the camera's roll and pitch rates, rad/s, and the
        /// fields' RMS turns (NaN on the steps no field closes).</summary>
        sealed class Record
        {
            public readonly double[] Roll, Pitch, Field;
            readonly Fields _fields = new Fields();
            public int Count;

            public Record(int steps)
            {
                Roll = new double[steps];
                Pitch = new double[steps];
                Field = new double[steps];
            }

            public void Add(FlightCore core)
            {
                core.GetSignals(out FeedSignals signals);
                Double3 w = signals.CameraAngularVelocity;
                Roll[Count] = -w.Z;
                Pitch[Count] = w.X;
                Field[Count] = _fields.Step(w);
                Count++;
            }

            /// <summary>D-108's measure over [from, from + n) against the reference fields over the ReferenceSeconds before the
            /// input at step input (the hover's last 2 s).</summary>
            public void FieldsOf(ref Measure m, int input, int from, int n)
            {
                int reference = input - (int)(ShakeScenario.ReferenceSeconds * 1000);
                double sum = 0;
                int fields = 0;
                for (int k = reference; k < input; k++)
                    if (!double.IsNaN(Field[k]) && k + 1 - FlightCore.FieldSteps >= reference)
                    {
                        sum += Field[k] * Field[k];
                        fields++;
                    }
                m.Hover = Math.Sqrt(sum / fields);
                m.Threshold = Math.Max(ShakeScenario.Visible, ShakeScenario.Margin * m.Hover);
                for (int k = from; k < from + n; k++)
                    if (!double.IsNaN(Field[k]) && k + 1 - FlightCore.FieldSteps >= from)
                    {
                        m.FieldPeak = Math.Max(m.FieldPeak, Field[k]);
                        if (Field[k] >= m.Threshold) m.Fields++;
                    }
            }
        }

        static StickSample ArmStick(FlightCore core, int k) =>
            new StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = k >= 8 };

        static StickSample Held(FlightCore core, double throttle) =>
            new StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = true, Throttle = throttle };

        /// <summary>The throttle stick whose rcCommand is the mixer throttle (0–1), the curve inverted by bisection.</summary>
        public static double StickFor(FlightController fc, double mixerThrottle)
        {
            double lo = 0, hi = 1;
            for (int k = 0; k < 60; k++)
            {
                double mid = 0.5 * (lo + hi);
                if ((fc.ThrottleCommandOf(mid) - 1000) / 1000 < mixerThrottle) lo = mid;
                else hi = mid;
            }
            return 0.5 * (lo + hi);
        }

        /// <summary>The hover: SimPilot holds the start point for HoverSeconds, then for seconds more, measured.</summary>
        public static Measure Hover(FlightSetup setup, double seconds)
        {
            var core = new FlightCore(setup);
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            int hover = (int)(HoverSeconds * 1000), n = (int)(seconds * 1000);
            var rec = new Record(hover + n);
            for (int k = 0; k < Arm; k++) core.Advance(ArmStick(core, k));
            for (int k = 0; k < hover + n; k++)
            {
                core.Advance(pilot.Sticks(core, core.State.Step * FlightCore.StepUs));
                rec.Add(core);
            }
            Measure m = Of(rec.Roll, rec.Pitch, hover, n);
            rec.FieldsOf(ref m, hover, hover, n);
            return m;
        }

        /// <summary>The punch: the hover, then the throttle stick stepped to full and held for seconds, sticks centred; measured
        /// over the hold.</summary>
        public static Measure Punch(FlightSetup setup, double seconds = PunchSeconds) => Punch(new FlightCore(setup), setup, seconds);

        /// <summary>The punch on a core built from setup (a recorder's header is made from both before its first step); after
        /// (when given) sees each step, the arming's included, with the sticks it flew.</summary>
        public static Measure Punch(FlightCore core, FlightSetup setup, double seconds = PunchSeconds, Action<FlightCore, StickSample> after = null)
        {
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            int hover = (int)(HoverSeconds * 1000), n = (int)(seconds * 1000);
            var rec = new Record(hover + n);
            for (int k = 0; k < Arm; k++)
            {
                StickSample arm = ArmStick(core, k);
                core.Advance(arm);
                after?.Invoke(core, arm);
            }
            double speed = 0, throttle = 0;
            for (int k = 0; k < hover + n; k++)
            {
                StickSample sticks = k < hover ? pilot.Sticks(core, core.State.Step * FlightCore.StepUs) : Held(core, 1);
                core.Advance(sticks);
                after?.Invoke(core, sticks);
                rec.Add(core);
                if (k < hover) continue;
                ref readonly FlightState s = ref core.State;
                speed += (s.RotorSpeed[0] + s.RotorSpeed[1] + s.RotorSpeed[2] + s.RotorSpeed[3]) / 4 / n;
                throttle += (s.Fc.Throttle - 1000) / 1000 / n;
            }
            Measure m = Of(rec.Roll, rec.Pitch, hover, n);
            rec.FieldsOf(ref m, hover, hover, n);
            m.RotorSpeed = speed;
            m.MixerThrottle = throttle;
            m.ArrestedAfter = double.NaN;
            return m;
        }

        /// <summary>The arrest: PHY-10's arrested descent (ShakeScenario.Fly: the chop for ArrestDrop, a full punch until the
        /// descent stops), measured over ArrestSeconds from the punch.</summary>
        public static Measure Arrest(FlightSetup setup)
        {
            int input = Arm + (int)(HoverSeconds * 1000) + (int)(ArrestDrop * 1000);
            int end = input + (int)(ShakeScenario.WindowSeconds * 1000), n = (int)(ArrestSeconds * 1000);
            var rec = new Record(end);
            double ring = 0;
            int k = 0;
            ShakeScenario.Result r = ShakeScenario.Fly(setup, ArrestDrop, false, 1, (core, sticks) =>
            {
                rec.Add(core);
                if (k >= input && k < input + n && core.State.RingLatched != 0) ring += 1.0 / n;
                k++;
            });
            Measure m = Of(rec.Roll, rec.Pitch, input, n);
            rec.FieldsOf(ref m, input, input, n);
            m.Descent = r.Descent;
            m.ArrestedAfter = r.ArrestedAfter;
            m.InRing = ring;
            return m;
        }

        /// <summary>The descent: the hover, then the throttle stick held at a mixer throttle with SimPilot keeping the drone level
        /// and on station (its height loop off), measured from DescentFrom to DescentTo after the cut.</summary>
        public static Measure Descent(FlightSetup setup, double mixerThrottle = DescentThrottle)
        {
            var core = new FlightCore(setup);
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            int hover = (int)(HoverSeconds * 1000), end = hover + (int)(DescentTo * 1000), from = hover + (int)(DescentFrom * 1000), n = end - from;
            var rec = new Record(end);
            for (int k = 0; k < Arm; k++) core.Advance(ArmStick(core, k));
            double stick = StickFor(core.Controller, mixerThrottle), ring = 0, speed = 0, sink = 0;
            for (int k = 0; k < end; k++)
            {
                if (k == hover) pilot.HeldThrottle = stick;
                core.Advance(pilot.Sticks(core, core.State.Step * FlightCore.StepUs));
                rec.Add(core);
                if (k < from) continue;
                ref readonly FlightState s = ref core.State;
                if (s.RingLatched != 0) ring += 1.0 / n;
                speed += (s.RotorSpeed[0] + s.RotorSpeed[1] + s.RotorSpeed[2] + s.RotorSpeed[3]) / 4 / n;
                sink -= s.Velocity.Y / n;
            }
            Measure m = Of(rec.Roll, rec.Pitch, from, n);
            rec.FieldsOf(ref m, hover, from, n);
            m.InRing = ring;
            m.RotorSpeed = speed;
            m.Descent = sink;
            m.MixerThrottle = mixerThrottle;
            m.ArrestedAfter = double.NaN;
            return m;
        }

        // ---------------------------------------------------------------- the map with the board's gyro

        /// <summary>
        /// The loop gain of an axis with model 113's board gyro (1.2's GyroSensor; gyro.Chain off: the ideal gyro), from 1.1's
        /// map (LoopScenario: its controller and its plant's acceleration) with model 112's two terms swapped for the board's:
        /// - the reading: each loop reads the board's rate at its own instant, which the step's predictor integrates from the
        ///   sub-steps' own moments (FlightCore.Propel: ω_b(j + 1) = ω_b(j) + h·α_j, the next step starting from the state, which
        ///   the same sum makes), so per unit of acceleration at the 4 kHz sub-step the reading is T₄/(z − 1), in place of
        ///   LoopScenario.Timing's mean, step and ramp;
        /// - the 8 kHz front: the two samples a loop, the half one the board's rate at the half loop (the predictor's midpoint),
        ///   each through the chip's anti-alias and output sections (GyroSpec, at GyroSensor.SampleUs), then Betaflight's LPF2 on
        ///   the pair (FilterBank.FilterGyro), in place of LoopScenario.Controller.GyroChain's LPF2 term. The pair's image at
        ///   f + 4 kHz is folded as GyroChain folds it.
        /// The codes and the noise are not linear and are left out (0.061 °/s a code; the noise 0.05 °/s RMS).
        /// </summary>
        public static Func<double, Complex> BoardLoop(LoopScenario.Controller c, LoopScenario.Plant p, int axis, GyroSpec gyro)
        {
            FilterBank bank = c.Fc.Filters;
            Biquad antiAlias = Biquad.Lowpass(gyro.AntiAliasHz, GyroSensor.SampleUs), output = Biquad.Lowpass(gyro.OutputHz, GyroSensor.SampleUs);
            Complex Sensor(double hz) => gyro.Chain
                ? LoopScenario.Response(antiAlias, hz, GyroSensor.SampleUs) * LoopScenario.Response(output, hz, GyroSensor.SampleUs)
                : Complex.One;
            Complex Front(double hz, bool board)
            {
                double c4 = Math.Cos(Math.PI * hz * FlightController.LoopDt);
                Complex sum = 0;
                for (int image = 0; image < 2; image++)
                {
                    double f = hz + 4000 * image, g = image == 0 ? (1 + c4) / 2 : (1 - c4) / 2;
                    Complex h = board ? Sensor(f) : Complex.One;
                    h *= bank.Lpf2On
                        ? LoopScenario.Response(bank.GyroLpf2, f, GyroSensor.SampleUs)
                        : (1 + Complex.FromPolarCoordinates(1, -TwoPi * f * GyroSensor.SampleUs * 1e-6)) / 2;
                    sum += g * h;
                }
                return sum;
            }
            return hz =>
            {
                Complex z = Complex.FromPolarCoordinates(1, TwoPi * hz * FlightController.LoopDt);
                Complex reading = FlightController.LoopDt / (z - 1);
                return c.At(axis, hz) / Front(hz, false) * Front(hz, true) * p.Acceleration(axis, hz) * reading * Deg;
            };
        }

        /// <summary>The map at the punch's state (spec gyro-sensor: 0.8 kg, a full pack, the rotors at full throttle with no
        /// inflow), roll, on the board's gyro: its margins.</summary>
        public static LoopScenario.Margins PunchMap(DroneSpec spec, GyroSpec gyro, FcSettings settings)
        {
            LoopScenario.Trim t = LoopScenario.TrimAt(LoopScenario.Drone(spec), 0.8, LoopScenario.Regime.Full, 1, settings);
            return LoopScenario.Measure(BoardLoop(LoopScenario.Snapshot(settings, t), LoopScenario.PlantAt(t), 0, gyro));
        }

        // ---------------------------------------------------------------- the damaged prop

        public struct Damage
        {
            /// <summary>The board gyro's own samples (8 kHz, the chip's output) in GyroFromHz–GyroToHz over the hover's second
            /// half, RMS per axis (roll, pitch, yaw), °/s.</summary>
            public double GyroRoll, GyroPitch, GyroYaw;

            /// <summary>The roll D term's amplitude at the analysed rotor's own rotation, PID units: in the hover's second half and
            /// in the descent's window; and that rotor's rotation there, Hz.</summary>
            public double DHover, DDescent, HoverHz, DescentHz;

            /// <summary>The share of the descent's window with a rotor in its ring, and its sink, m/s.</summary>
            public double DescentInRing, DescentSink;

            /// <summary>Each motor's mean winding current over the hover's second half, A, and its winding's temperature at the
            /// hover's end, °C.</summary>
            public Corners Amps, Winding;

            /// <summary>The analysed motor's current over the other three's mean, less 1; its winding over their mean, °C.</summary>
            public double AmpsExcess => Amps[DamagedCorner] / ((Amps[0] + Amps[1] + Amps[2] + Amps[3] - Amps[DamagedCorner]) / 3) - 1;
            public double WindingExcess => Winding[DamagedCorner] - (Winding[0] + Winding[1] + Winding[2] + Winding[3] - Winding[DamagedCorner]) / 3;
        }

        /// <summary>The damaged prop's setup (DamageScenario.Setup: its effects, still air 300 m up) with 1 kg, a full pack, and
        /// the contacts built so the motors' heat is flown (MotorHealth; nothing touches 300 m up).</summary>
        public static FlightSetup DamageSetup(DroneSpec spec, ulong seed)
        {
            FlightSetup s = DamageScenario.Setup(spec, seed);
            Loadout loadout = spec.Nominal;
            loadout.Payload = 1;
            s.Mass = spec.BuildMass(loadout);
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            s.Contacts = spec.BuildContacts(loadout, materials, hash);
            s.StartPackCharge = 1;
            return s;
        }

        /// <summary>
        /// The damaged prop's flight (spec gyro-sensor: "the drone hovers for 120 s with 1 kg"; "and then descend at 15 %
        /// throttle"): DamageScenario's hover held by SimPilot for DamageHoverSeconds with the damage set before arming (null:
        /// sound props), measured over its second half; then the descent at DamageDescentThrottle with SimPilot keeping it level
        /// and on station, measured from DamageDescentFrom to DamageDescentSeconds after the cut.
        /// </summary>
        public static Damage Damaged(FlightSetup setup, Action<Propulsion> damage)
        {
            var core = new FlightCore(setup);
            damage?.Invoke(core.Propulsion);
            CrosswindScenario.Arm(core);
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            int hover = (int)(DamageHoverSeconds * 1000), half = hover / 2, cut = hover, from = cut + (int)(DamageDescentFrom * 1000);
            int end = cut + (int)(DamageDescentSeconds * 1000), n = end - from;
            var gyro = new Band8k[3];
            for (int a = 0; a < 3; a++) gyro[a] = new Band8k(GyroFromHz, GyroToHz);
            var r = new Damage();
            Complex dHover = 0, dDescent = 0;
            double turnHover = 0, turnDescent = 0, last = 0;
            double stick = StickFor(core.Controller, DamageDescentThrottle);
            for (int k = 0; k < end; k++)
            {
                if (k == cut) pilot.HeldThrottle = stick;
                core.Advance(pilot.Sticks(core, core.State.Step * FlightCore.StepUs));
                ref readonly FlightState s = ref core.State;
                double psi = s.RotorAngle[DamagedCorner], step = psi - last;
                if (step < 0) step += TwoPi;
                last = psi;
                if (k < half) continue;
                Complex e = Complex.FromPolarCoordinates(1, -psi);
                double d = core.Trace.DTerm.Roll;
                if (k < hover)
                {
                    for (int i = 0; i < 2 * FlightController.LoopsPerStep; i++)
                    {
                        Axes3 g = core.GyroSample(i);
                        gyro[0].Add(g.Roll);
                        gyro[1].Add(g.Pitch);
                        gyro[2].Add(g.Yaw);
                    }
                    dHover += d * e;
                    turnHover += step;
                    for (int c = 0; c < 4; c++) r.Amps[c] += Math.Sqrt(core.Propulsion.CurrentSquared(c) / FlightCore.Dt) / (hover - half);
                    if (k == hover - 1)
                        for (int c = 0; c < 4; c++) r.Winding[c] = core.Trace.WindingTemperature[c];
                }
                else if (k >= from)
                {
                    dDescent += d * e;
                    turnDescent += step;
                    if (s.RingLatched != 0) r.DescentInRing += 1.0 / n;
                    r.DescentSink -= s.Velocity.Y / n;
                }
            }
            r.GyroRoll = gyro[0].Rms;
            r.GyroPitch = gyro[1].Rms;
            r.GyroYaw = gyro[2].Rms;
            r.DHover = 2 * dHover.Magnitude / (hover - half);
            r.DDescent = 2 * dDescent.Magnitude / n;
            r.HoverHz = turnHover / TwoPi / ((hover - half) * Dt);
            r.DescentHz = turnDescent / TwoPi / (n * Dt);
            return r;
        }

        /// <summary>
        /// A band's RMS of an 8 kHz stream (the board gyro's samples), °/s: Hann-windowed segments of Segment samples (1.024 s),
        /// each one's band power from its FFT (2|X_k|²/(N·Σw²) on the bins in the band; the window's sidelobes keep the body's
        /// slow turning out of the band), averaged over the whole segments.
        /// </summary>
        public sealed class Band8k
        {
            public const int Segment = 8192;
            const double Rate = 8000;
            readonly double _lo, _hi;
            readonly double[] _x = new double[Segment];
            int _n, _segments;
            double _power;

            public Band8k(double lo, double hi)
            {
                _lo = lo;
                _hi = hi;
            }

            public void Add(double x)
            {
                _x[_n++] = x;
                if (_n < Segment) return;
                _n = 0;
                double mean = 0;
                for (int i = 0; i < Segment; i++) mean += _x[i] / Segment;
                var re = new double[Segment];
                var im = new double[Segment];
                double w2 = 0;
                for (int i = 0; i < Segment; i++)
                {
                    double w = 0.5 - 0.5 * Math.Cos(TwoPi * i / Segment);
                    re[i] = (_x[i] - mean) * w;
                    w2 += w * w;
                }
                Fft(re, im);
                double band = 0;
                for (int k = 1; k < Segment / 2; k++)
                {
                    double f = k * Rate / Segment;
                    if (f < _lo || f > _hi) continue;
                    band += 2 * (re[k] * re[k] + im[k] * im[k]) / (Segment * w2);
                }
                _power += band;
                _segments++;
            }

            public double Rms => _segments > 0 ? Math.Sqrt(_power / _segments) : double.NaN;
        }

        /// <summary>An in-place radix-2 FFT (the length a power of two).</summary>
        public static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j)
                {
                    (re[i], re[j]) = (re[j], re[i]);
                    (im[i], im[j]) = (im[j], im[i]);
                }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double a = -TwoPi / len, wr = Math.Cos(a), wi = Math.Sin(a);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int j = 0; j < len / 2; j++)
                    {
                        int u = i + j, v = i + j + len / 2;
                        double tr = re[v] * cr - im[v] * ci, ti = re[v] * ci + im[v] * cr;
                        re[v] = re[u] - tr;
                        im[v] = im[u] - ti;
                        re[u] += tr;
                        im[u] += ti;
                        double nr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = nr;
                    }
                }
            }
        }

        public static string F(double x, string format) => LoopScenario.F(x, format);

        public static string Describe(in Measure m) =>
            $"roll {F(m.Roll, "0.0000")}° ({F(m.RollRate, "0.000")} °/s), pitch {F(m.Pitch, "0.0000")}° ({F(m.PitchRate, "0.000")} °/s) in {FromHz:F0}–{ToHz:F0} Hz;"
            + $" roll rate's peak {F(m.Peak, "0.000")} °/s at {F(m.PeakHz, "0.0")} Hz; fields {m.Fields} (peak {F(m.FieldPeak, "0.000")}°, threshold {F(m.Threshold, "0.000")}°)";
    }
}
