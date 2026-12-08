using System;
using System.IO;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w26-pid-wobble 1.2, gyro-sensor's first two requirements: the board's ICM-42688-P (GyroSensor) as Betaflight 4.5 sets it,
    // read at its own 8 kHz instants (FlightCore's predictor), and the loop's terms in the record. Each scenario's numbers are
    // design 10's hand calculation with its band; each has its known-wrong (the ideal gyro, model 112's ramp).
    public sealed class GyroSensorTests
    {
        const double Fs = 1e6 / GyroSensor.SampleUs; // the chip's 8 kHz
        static readonly bool[] PropsIn = { true, false, false, true };

        static GyroSensor Sensor(GyroSpec spec) => new GyroSensor(spec, new FlightRandom(0x450F).Open("imu.noise"));

        // The complex amplitude of x at hz over count samples from first (a whole number of the tone's periods), at rate fs.
        static (double re, double im) Project(double[] x, int first, int count, double hz, double fs)
        {
            double re = 0, im = 0;
            for (int n = first; n < first + count; n++)
            {
                double a = 2 * Math.PI * hz * n / fs;
                re += x[n] * Math.Cos(a);
                im -= x[n] * Math.Sin(a);
            }
            return (re * 2 / count, im * 2 / count);
        }

        // The reading's gain and lag (s) against a tone of amplitude °/s at hz on roll, after half a second, over one second.
        static (double gain, double lag) Tone(GyroSpec spec, double hz, double amplitude)
        {
            GyroSensor g = Sensor(spec);
            const int settle = 4000, window = 8000;
            var x = new double[settle + window];
            var y = new double[settle + window];
            for (int n = 0; n < x.Length; n++)
            {
                x[n] = amplitude * Math.Sin(2 * Math.PI * hz * n / Fs);
                y[n] = g.Sample(0, x[n], n);
            }
            (double xr, double xi) = Project(x, settle, window, hz, Fs);
            (double yr, double yi) = Project(y, settle, window, hz, Fs);
            double gain = Math.Sqrt((yr * yr + yi * yi) / (xr * xr + xi * xi));
            double phase = Math.Atan2(yi * xr - yr * xi, yr * xr + yi * xi);
            return (gain, -phase / (2 * Math.PI * hz));
        }

        // "The chain's delay and gain": 10 °/s at 10 Hz, the noise off, lags 0.98 ± 0.03 ms (derived: the anti-alias section
        // 0.870 ms and the output section 0.082 ms at 8 kHz, 0.952 ms) at its size within 0.2 %; 150 Hz reads 0.947 and 230 Hz
        // 0.783 of their size (± 0.010). The ideal gyro has no delay and fails it.
        [Test]
        public void TheChainsDelayAndGain()
        {
            var quiet = new GyroSpec { NoiseDensity = 0 };
            (double gain, double lag) slow = Tone(quiet, 10, 10), mid = Tone(quiet, 150, 100), high = Tone(quiet, 230, 100);
            (double gain, double lag) ideal = Tone(new GyroSpec { Chain = false }, 10, 10);
            TestContext.Out.WriteLine($"10 Hz: gain {slow.gain:F5}, lag {slow.lag * 1e3:F4} ms; 150 Hz: gain {mid.gain:F5}; 230 Hz: gain {high.gain:F5}; "
                + $"the ideal gyro at 10 Hz: gain {ideal.gain:F5}, lag {ideal.lag * 1e3:F4} ms");
            Assert.That(slow.lag * 1e3, Is.EqualTo(0.98).Within(0.03), "the chain's delay at 10 Hz, ms");
            Assert.That(slow.gain, Is.EqualTo(1).Within(0.002), "its size at 10 Hz");
            Assert.That(mid.gain, Is.EqualTo(0.947).Within(0.010), "150 Hz");
            Assert.That(high.gain, Is.EqualTo(0.783).Within(0.010), "230 Hz");
            Assert.That(Math.Abs(ideal.lag * 1e3 - 0.98), Is.GreaterThan(0.03), "the ideal gyro fails the delay");
        }

        // "The noise floor": the board still for 10 s reads 0.050 ± 0.006 °/s RMS (derived: 0.047 through the anti-alias section,
        // 0.050 with the codes), flat at 0.0028 °/s/√Hz from 5 to 100 Hz within 20 % (each of three bands), and no draw passes
        // 3.46σ (the Irwin–Hall sum's bound is 3.464σ, at four fields all ones). The ideal gyro reads nothing and fails it.
        [Test]
        public void TheNoiseFloor()
        {
            GyroSensor g = Sensor(new GyroSpec());
            SeedStream stream = new FlightRandom(0x450F).Open("imu.noise");
            const int samples = 80000, settle = 800;
            double worstDraw = 0;
            for (int a = 0; a < 3; a++)
            {
                var y = new double[samples - settle];
                double sum = 0;
                for (int n = 0; n < samples; n++)
                {
                    double v = g.Sample(a, 0, n);
                    worstDraw = Math.Max(worstDraw, Math.Abs(GyroSensor.Draw(stream.BitsAt((ulong)n * 3 + (ulong)a))));
                    if (n < settle) continue;
                    y[n - settle] = v;
                    sum += v * v;
                }
                double rms = Math.Sqrt(sum / y.Length);
                double[] psd = MicroMotion.Welch(y, Fs, 2048, out double df);
                double Band(double lo, double hi)
                {
                    double p = 0;
                    int k = 0;
                    for (int i = (int)Math.Ceiling(lo / df); i * df <= hi; i++, k++) p += psd[i];
                    return Math.Sqrt(p / k);
                }
                double low = Band(5, 25), middle = Band(25, 50), top = Band(50, 100);
                TestContext.Out.WriteLine($"axis {a}: RMS {rms:F4} deg/s; density {low:E3}, {middle:E3}, {top:E3} deg/s/rtHz over 5-25, 25-50, 50-100 Hz");
                Assert.That(rms, Is.EqualTo(0.050).Within(0.006), "the reading's RMS, axis " + a);
                foreach (double d in new[] { low, middle, top })
                    Assert.That(d, Is.EqualTo(0.0028).Within(0.0028 * 0.2), "flat at the data sheet's density, axis " + a);
            }
            TestContext.Out.WriteLine($"largest of {3 * samples} draws: {worstDraw:F3} sigma; the bound {GyroSensor.Draw(ulong.MaxValue):F5}");
            Assert.That(worstDraw, Is.LessThan(3.46), "no draw past 3.46 sigma");
            Assert.That(GyroSensor.Draw(ulong.MaxValue), Is.EqualTo(131070 * Math.Sqrt(3) / 65536).Within(1e-12), "the bound, all fields at their top");
            Assert.That(GyroSensor.Draw(0), Is.EqualTo(-GyroSensor.Draw(ulong.MaxValue)), "and at their bottom");
            Assert.That(g.Sigma, Is.EqualTo(0.0028 * Math.Sqrt(4000)).Within(1e-12), "sigma a sample, deg/s");

            GyroSensor ideal = Sensor(new GyroSpec { Chain = false });
            double still = 0;
            for (int n = 0; n < 8000; n++) still = Math.Max(still, Math.Abs(ideal.Sample(0, 0, n)));
            Assert.That(still, Is.Zero, "the ideal gyro reads no noise and fails the floor");
        }

        // "The codes and the range": 2500 °/s reads 1998.0 (32767 codes of 1/16.4 °/s), −2500 reads −1998.0 (−32768), and every
        // reading is a whole number of codes.
        [Test]
        public void TheCodesAndTheRange()
        {
            GyroSensor g = Sensor(new GyroSpec());
            double top = GyroSensor.CodeMax / 16.4, bottom = GyroSensor.CodeMin / 16.4;
            int odd = 0, readings = 0, off = 0;
            void Code(double r)
            {
                readings++;
                if (r != Math.Round(r * 16.4) / 16.4) odd++;
            }
            for (int n = 0; n < 16000; n++)
            {
                double up = g.Sample(0, 2500, n), down = g.Sample(1, -2500, n), sweep = g.Sample(2, 300 * Math.Sin(n * 0.0013) * Math.Sin(n * 0.00041), n);
                Code(up);
                Code(down);
                Code(sweep);
                if (n >= 800 && (up != top || down != bottom)) off++;
            }
            TestContext.Out.WriteLine($"2500 deg/s reads {top:F4}, -2500 reads {bottom:F4}; {off} settled readings off the clip; {odd} of {readings} readings off a code");
            Assert.That(top, Is.EqualTo(1998.0).Within(0.05));
            Assert.That(off, Is.Zero, "past 0.1 s, 2500 deg/s reads the top code and -2500 the bottom one");
            Assert.That(odd, Is.Zero, "every reading a whole multiple of 1/16.4 deg/s");
        }

        // The held roll: the repository's drone hovering at 300 m in calm air, its frame rigid and its rotors' wakes steady, a full
        // roll stick from step 1500 on a loop of P alone held at the PID sum's limit (every other term off), so two rotors' duties
        // are held up and two down: to step 1750 the rate stays short of the stick's 225 °/s by more than the limit's 11 °/s of P.
        // Over steps 1600–1750: the largest error of each loop's sample against the true rate at the loop's instant (the steps'
        // rates, linear between them), the mean error at the step's last loop, and the roll rate's acceleration, °/s². The limit,
        // 23 PID units, makes that acceleration the scenario's 500 °/s² (measured; the rotors' roll damping slows it as it grows).
        const double HeldLimit = 23;

        static (double worst, double last, double accel) HeldRoll(GyroSpec gyro)
        {
            FlightSetup setup = GoldenFlights.PoweredSetup(RepositoryDrone.Spec());
            setup.Wind = WindSetup.Of(WindLevel.Calm);
            setup.Modes = null;
            setup.RotorWake = null;
            setup.Gyro = gyro;
            FcSettings fc = FcSettings.Default;
            fc.p_pitch = fc.p_yaw = 0;
            fc.i_roll = fc.i_pitch = fc.i_yaw = 0;
            fc.d_roll = fc.d_pitch = fc.d_yaw = 0;
            fc.d_min_roll = fc.d_min_pitch = fc.d_min_yaw = 0;
            fc.f_roll = fc.f_pitch = fc.f_yaw = 0;
            fc.anti_gravity = false;
            fc.pidsum_limit = HeldLimit;
            setup.Settings = fc;
            var core = new FlightCore(setup);
            double worst = 0, last = 0, accel = 0;
            int count = 0;
            for (int k = 0; k < 1750; k++)
            {
                StickSample stick = GoldenFlights.PoweredStick(k);
                if (k >= 1500) stick.Roll = 1;
                double from = FlightCore.Gyro(core.State.BodyRate).Roll;
                core.Advance(stick);
                double to = FlightCore.Gyro(core.State.BodyRate).Roll;
                if (k < 1600) continue;
                Assert.That(core.State.Fc.MotorMixRange * 1000 / 2, Is.EqualTo(HeldLimit).Within(1e-9), "the roll held at the PID sum's limit at step " + k + ", the setpoint " + core.State.Fc.Setpoint.Roll + ", the rate " + to);
                double rise = to - from;
                if (gyro != null)
                    for (int j = 0; j < FlightController.LoopsPerStep; j++)
                        worst = Math.Max(worst, Math.Abs(core.GyroSample(2 * j + 1).Roll - (from + rise * j / FlightController.LoopsPerStep)));
                last += core.State.Fc.GyroPrev.Roll - (from + rise * (FlightController.LoopsPerStep - 1) / FlightController.LoopsPerStep);
                accel += rise / FlightCore.Dt;
                count++;
            }
            return (worst, last / count, accel / count);
        }

        // "The step adds no lag": the roll rate rising at about 500 °/s² under two rotors' held duties, the sensor's sections and
        // noise off (the ideal gyro), each loop's sample is the true rate at its instant within 0.2 °/s; model 112's ramp
        // (FlightSetup.Gyro null) reads it 0.75 ms late, 0.375 °/s low at 500 °/s², and fails.
        [Test]
        public void TheStepAddsNoLag()
        {
            (double worst, double last, double accel) board = HeldRoll(new GyroSpec { Chain = false });
            (double worst, double last, double accel) ramp = HeldRoll(null);
            TestContext.Out.WriteLine($"the roll rate rising at {board.accel:F1} deg/s2 (model 112's flight {ramp.accel:F1}): the board's samples within "
                + $"{board.worst:F5} deg/s of the true rate at their instants, the last loop's {board.last:F5} on average; model 112's ramp "
                + $"{ramp.last:F4} deg/s at the last loop, {-ramp.last / ramp.accel * 1e3:F4} ms late");
            Assert.That(board.accel, Is.EqualTo(500).Within(150), "the held roll's acceleration, deg/s2");
            Assert.That(board.worst, Is.LessThan(0.2), "each loop's sample at its own instant");
            Assert.That(-ramp.last / ramp.accel, Is.EqualTo(0.75e-3).Within(0.05e-3), "model 112's ramp reads 0.75 ms late");
            Assert.That(Math.Abs(ramp.last), Is.GreaterThan(0.2), "and fails the 0.2 deg/s");
        }

        // "The fold is the board's": a 2.5 kHz tone of 100 °/s on roll at the sensor, through Betaflight's LPF2 at the 8 kHz
        // samples (every other filter off), shows in the 4 kHz loop's gyro as a line at 1.5 kHz of 100 times the sensor's two
        // sections' and LPF2's gains at 2.5 kHz (within 10 %); from 4 to 480 Hz roll reads as the still pitch axis, the floor.
        [Test]
        public void TheFoldIsTheBoards()
        {
            FcSettings set = FcSettings.Default;
            set.gyro_lpf1_dyn_min_hz = 0;
            set.gyro_lpf1_static_hz = 0;
            set.gyro_notch1_hz = 0;
            set.gyro_notch2_hz = 0;
            set.rpm_filter_harmonics = 0;
            set.dyn_notch_count = 0;
            var fc = new FlightController(set, PropsIn);
            var s = new FcState();
            fc.Reset(ref s, default);
            GyroSensor g = Sensor(new GyroSpec());
            const int loops = 40000, settle = 400;
            var roll = new double[loops - settle];
            var pitch = new double[loops - settle];
            Corners duty = default;
            var loss = new MixerLoss();
            double Rate(long i) => 100 * Math.Sin(2 * Math.PI * 2500 * i / Fs);
            for (int loop = 0; loop < loops; loop++)
            {
                long n = 2L * loop;
                var half = new Axes3 { Roll = g.Sample(0, Rate(n), n), Pitch = g.Sample(1, 0, n), Yaw = g.Sample(2, 0, n) };
                var now = new Axes3 { Roll = g.Sample(0, Rate(n + 1), n + 1), Pitch = g.Sample(1, 0, n + 1), Yaw = g.Sample(2, 0, n + 1) };
                fc.Loop(ref s, false, half, now, default, ref duty, ref loss);
                if (loop < settle) continue;
                roll[loop - settle] = s.GyroFiltered.Roll;
                pitch[loop - settle] = s.GyroFiltered.Pitch;
            }
            double Gain(Biquad f, double hz)
            {
                double w = 2 * Math.PI * hz / Fs, c1 = Math.Cos(w), s1 = -Math.Sin(w), c2 = Math.Cos(2 * w), s2 = -Math.Sin(2 * w);
                double nr = f.B0 + f.B1 * c1 + f.B2 * c2, ni = f.B1 * s1 + f.B2 * s2;
                double dr = 1 + f.A1 * c1 + f.A2 * c2, di = f.A1 * s1 + f.A2 * s2;
                return Math.Sqrt((nr * nr + ni * ni) / (dr * dr + di * di));
            }
            double expected = 100 * Gain(Biquad.Lowpass(258, GyroSensor.SampleUs), 2500) * Gain(Biquad.Lowpass(2096, GyroSensor.SampleUs), 2500)
                * Gain(Biquad.Lowpass(set.gyro_lpf2_static_hz, GyroSensor.SampleUs), 2500);
            (double re, double im) = Project(roll, 0, roll.Length / 8 * 8, 1500, 4000);
            double line = Math.Sqrt(re * re + im * im);
            double[] withTone = MicroMotion.Welch(roll, 4000, 1024, out double df);
            double[] floor = MicroMotion.Welch(pitch, 4000, 1024, out _);
            double worst = 0;
            string bands = "";
            foreach ((double lo, double hi) in new[] { (4.0, 50.0), (50.0, 150.0), (150.0, 300.0), (300.0, 480.0) })
            {
                double a = 0, b = 0;
                for (int i = (int)Math.Ceiling(lo / df); i * df <= hi; i++)
                {
                    a += withTone[i];
                    b += floor[i];
                }
                worst = Math.Max(worst, a / b);
                bands += $" {lo:0}-{hi:0} Hz {a / b:F3};";
            }
            TestContext.Out.WriteLine($"the 1.5 kHz line {line:E4} deg/s against the sections' and LPF2's {expected:E4} ({line / expected:F4}); "
                + $"roll's power over pitch's:{bands}");
            Assert.That(line / expected, Is.EqualTo(1).Within(0.1), "the fold's level");
            Assert.That(worst, Is.LessThan(1.5), "nothing from 4 to 480 Hz above the floor");
        }

        // "It replays, allocates nothing and says what flew": 60 s of the powered golden's sticks on the repository's drone in the
        // air (no contacts) with the sensor, logged and replayed without Unity: every record bit for bit, the step 0 B after the
        // first, the header naming the sensor's values and its stream; and a flight on model 112's reading writes no gyro entry
        // and reads back as one.
        [Test]
        public void ItReplaysAllocatesNothingAndSaysWhatFlew()
        {
            const int steps = 60000;
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = GoldenFlights.PoweredSetup(spec);
            setup.Contacts = null;
            var core = new FlightCore(setup);
            LogHeader header = Header(setup, core, spec);
            var log = new MemoryStream();
            var recorder = new FlightRecorder(log, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            long allocated = 0;
            for (int k = 0; k < steps; k++)
            {
                long before = AllocProbe.Before();
                Step(core, k);
                if (k >= 1) allocated += AllocProbe.After(before);
                recorder.RecordStep(core.State, GoldenFlights.PoweredStick(k), core.Trace, core.Events);
            }
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            Assert.That(allocated, Is.Zero, "0 B a step after the first" + AllocProbe.Report());
            byte[] bytes = log.ToArray();
            ReplayResult r = FlightReplay.Run(new MemoryStream(bytes), id => id == "floor" ? FlightWorld.Floor() : null, spec.ContentHash);
            Assert.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), r.Message);
            Assert.That(r.Steps, Is.EqualTo(steps));

            LogHeader read = LogHeader.Read(new MemoryStream(bytes));
            Assert.That(read.Gyro, Is.Not.Null, "the sensor's entry");
            Assert.That((read.Gyro.AntiAliasHz, read.Gyro.OutputHz, read.Gyro.NoiseDensity, read.Gyro.CodesPerDps, read.Gyro.Chain),
                Is.EqualTo((258.0, 2096.0, 0.0028, 16.4, true)));
            Assert.That(read.Streams, Does.Contain("imu.noise"), "its stream among the opened");
            var text = new StringWriter();
            FlightSummary.Read(new MemoryStream(bytes)).Print(text);
            StringAssert.Contains("gyro: the board's ICM-42688-P at 8 kHz: anti-alias 258 Hz, output 2096 Hz", text.ToString());

            setup.Gyro = null;
            var old = new FlightCore(setup);
            LogHeader ramp = LogHeader.Read(new MemoryStream(Header(setup, old, spec).Encode()));
            Assert.That(ramp.Gyro, Is.Null, "no entry: model 112's reading");
            Assert.That(ramp.Streams, Does.Not.Contain("imu.noise"));
        }

        static void Step(FlightCore core, int k) => core.Advance(GoldenFlights.PoweredStick(k));

        static LogHeader Header(FlightSetup setup, FlightCore core, DroneSpec spec)
        {
            LogHeader h = LogHeader.For(setup, core);
            h.Build = "simtests";
            h.Isa = "test";
            h.WorldId = "floor";
            h.SetDrone(spec, spec.Nominal);
            return h;
        }

        // "The terms add up": over the powered golden with the sensor, at every step where the mixer delivers the whole demand
        // (armed, the I term live, each PID sum inside its limit, the mix's range within 1), the logged P, I, D and feedforward
        // terms are the PID sums that made the logged motor commands. The duty is affine in each corner's mix with one slope for
        // the four, and the Quad X columns are orthogonal and sum to zero, so each axis's column against the four duties is that
        // slope times 4/1000 times its PID sum: the ratio is the same on every axis (to rounding), and the slope is the motors'
        // share of the DShot range (0.4 to 1). A term left out, or one logged before its last factor, breaks it.
        [Test]
        public void TheTermsAddUp()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = GoldenFlights.PoweredSetup(spec);
            var clockwise = new bool[4];
            for (int i = 0; i < 4; i++) clockwise[i] = setup.Propulsion.Motors[i].Clockwise;
            int[] side = { +1, +1, -1, -1 }, end = { -1, +1, -1, +1 };
            var columns = new double[3][];
            for (int a = 0; a < 3; a++) columns[a] = new double[4];
            for (int c = 0; c < 4; c++)
            {
                columns[0][c] = -side[c];
                columns[1][c] = -end[c];
                columns[2][c] = clockwise[c] ? -1 : +1;
            }
            FcSettings fc = FcSettings.Default;
            int steps = 0, checkedSteps = 0;
            double worst = 0, lo = double.MaxValue, hi = 0;
            GoldenFlights.FlyPowered(spec, out FlightCore core, layout: LogFormat.StepSize, onRecord: record =>
            {
                steps++;
                LogFormat.DecodeStep(record, out FlightState s, out _, out StepTrace t);
                if (!s.Armed || s.Fc.MotorMixRange > 1) return;
                if ((s.Fc.Flags & FcFlags.AirmodeActive) == 0 && s.Fc.RcDataThrottle < fc.min_check) return;
                var sum = new double[3];
                for (int a = 0; a < 3; a++)
                {
                    sum[a] = t.PTerm[a] + s.Fc.ITerm[a] + t.DTerm[a] + t.FTerm[a];
                    if (Math.Abs(sum[a]) >= (a == 2 ? fc.pidsum_limit_yaw : fc.pidsum_limit) || Math.Abs(sum[a]) < 2) return;
                }
                var ratio = new double[3];
                for (int a = 0; a < 3; a++)
                {
                    double dot = 0;
                    for (int c = 0; c < 4; c++) dot += columns[a][c] * t.RotorCommand[c];
                    ratio[a] = dot / sum[a];
                }
                worst = Math.Max(worst, Math.Max(Math.Abs(ratio[1] / ratio[0] - 1), Math.Abs(ratio[2] / ratio[0] - 1)));
                double slope = ratio[0] * 1000 / 4;
                lo = Math.Min(lo, slope);
                hi = Math.Max(hi, slope);
                checkedSteps++;
            });
            TestContext.Out.WriteLine($"{checkedSteps} of {steps} steps with the whole demand delivered and every PID sum past 2 units: the axes' "
                + $"ratios agree within {worst:E2}; the duty's slope {lo:F4} to {hi:F4}");
            Assert.That(checkedSteps, Is.GreaterThan(500), "enough steps to judge");
            Assert.That(worst, Is.LessThan(1e-9), "P + I + D + F is the PID sum on every axis");
            Assert.That(lo, Is.GreaterThan(0.4));
            Assert.That(hi, Is.LessThanOrEqualTo(1));
        }
    }
}
