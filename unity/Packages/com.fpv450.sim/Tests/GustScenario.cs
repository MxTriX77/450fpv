using System;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Wind;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// The drone's response to gusts (w27, the pilot's P53: "a little bit more responsiveness to the gusts"; P31; PHY-13a,
    /// PHY-14), headless, on the pilot's own flight: the repository's drone at 1.7 kg of cargo, legs on, the coil full, the
    /// whole airframe as the player flies it (FlightSession: the motors' asymmetry, the rings, the ground effect, each rotor's
    /// own wake, the flapping, the rotors in each other's wake, the modes, the body's and the coil's drag), the board's gyro
    /// and the builder's PIDs (D-166) on the pilot's saved rates (FpvPrep's 4UMA profile).
    /// - **A gust step** (Step): the drone held by the closed-loop pilot (SimPilot) in one of three states (a hover in still
    ///   air, a hover in a steady 6 m/s from the left, a 10 m/s cruise north in still air) meets a uniform 3 m/s gust from the
    ///   nose, from the left or from below (GustFront.Uniform, a 10 ms smooth ramp at every point at once), and the same flight
    ///   without the gust is flown beside it on the same seed. The sim is deterministic, so the two are the same bits until the
    ///   gust: their difference is the gust's response alone. Read: the air's force and moment over the first 5 ms after the
    ///   ramp (before the loop's thrust moves), the angles' and rates' largest change over 2 s, the drift and the heave over 3 s;
    ///   with the pilot's sticks frozen at the gust (the flight controller's correction alone) or held by the pilot. The same
    ///   moment summed by hand from the code's own laws on the trimmed state (Hand) is what the flown one must match.
    /// - **Turbulence** (Fly): 60 s held in plain Severe or in the Severe thunderstorm's bursts (a start second whose 60 s lie
    ///   inside a burst), hovering at 3 m or 15 m over open ground or cruising north at 10 m/s at 15 m, the first 10 s
    ///   discarded: the body's rates and angles (RMS, peaks, bands to 10 Hz), the position and the height, the camera's motion
    ///   per PAL field, the air at the body and at each hub (axial and in-plane) and the gradient across the drone; and windows
    ///   with the pilot's sticks frozen for 1 s (the controller alone).
    /// Basic operations only in what the core is fed (SimPilot's), so the flights give the same bits on every runtime; the
    /// analysis may use System.Math.
    /// </summary>
    public static class GustScenario
    {
        const double RadToDeg = 57.29577951308232, DegToRad = 0.017453292519943295;

        /// <summary>The pilot's cargo, kg (pilot: their saved setup, w27-pilot-words).</summary>
        public const double Payload = 1.7;

        /// <summary>The pilot's saved controller settings (pilot: their fc-settings.json, FpvPrep's 4UMA profile, CLI values):
        /// roll and pitch rc_rate 5, srate 22, expo 45; yaw 8, 24, 20; thr_mid 12, thr_expo 12. The rest the defaults (the
        /// builder's PIDs and filters, D-166).</summary>
        public static FcSettings PilotSettings()
        {
            FcSettings s = FcSettings.Default;
            s.roll_rc_rate = s.pitch_rc_rate = 5;
            s.roll_srate = s.pitch_srate = 22;
            s.roll_expo = s.pitch_expo = 45;
            s.yaw_rc_rate = 8;
            s.yaw_srate = 24;
            s.yaw_expo = 20;
            s.thr_mid = 12;
            s.thr_expo = 12;
            return s;
        }

        /// <summary>The laws switched off, one at a time, to see which carries the response.</summary>
        [Flags]
        public enum Off
        {
            None = 0,
            /// <summary>The rotors' flapping: their hub moments and the edgewise flow's thrust and torque (Flapping null).</summary>
            Flapping = 1,
            /// <summary>The edgewise flow's thrust and torque alone (EdgewiseThrust false; the hub moments stay).</summary>
            Edgewise = 2,
            /// <summary>The rotors' in-plane drag (the H-force 0).</summary>
            HForce = 4,
            /// <summary>The body's and the coil's drag (Aero null).</summary>
            Drag = 8,
            /// <summary>The rotors in each other's wake (Interference null).</summary>
            Interference = 16,
            /// <summary>Each rotor's own wake unsteadiness (RotorWake null): the hover's floor, not the wind's.</summary>
            OwnWake = 32,
            /// <summary>The motors' asymmetry (Asymmetry and Placement null): the floor, not the wind's.</summary>
            Asymmetry = 64,
        }

        /// <summary>The pilot's flight's setup at a payload in a wind, with the laws `off` switched off.</summary>
        public static FlightSetup Setup(DroneSpec spec, WindSetup wind, ulong seed, Off off = Off.None, double payload = Payload)
        {
            Loadout loadout = spec.Nominal;
            loadout.Payload = payload;
            loadout.CoilPaidOut = 0;
            PropulsionSpec propulsion = spec.BuildPropulsion();
            if ((off & Off.HForce) != 0) propulsion.Props.HForce = 0;
            RotorFlappingSpec flapping = (off & Off.Flapping) != 0 ? null : spec.BuildFlapping();
            if (flapping != null && (off & Off.Edgewise) != 0) flapping.EdgewiseThrust = false;
            return new FlightSetup
            {
                Seed = seed,
                Settings = PilotSettings(),
                World = FlightWorld.Floor(),
                Mass = spec.BuildMass(loadout),
                Propulsion = propulsion,
                Aero = (off & Off.Drag) != 0 ? null : spec.BuildAero(),
                Wind = wind,
                CameraPosition = spec.CameraPosition,
                Asymmetry = (off & Off.Asymmetry) != 0 ? null : spec.BuildAsymmetry(),
                Placement = (off & Off.Asymmetry) != 0 ? null : spec.BuildPlacement(),
                VortexRing = spec.BuildVortexRing(),
                GroundEffect = spec.BuildGroundEffect(),
                RotorWake = (off & Off.OwnWake) != 0 ? null : spec.BuildRotorWake(),
                Flapping = flapping,
                Interference = (off & Off.Interference) != 0 ? null : spec.BuildInterference(),
                Modes = spec.BuildModes(),
                StartPackCharge = 0.9,
            };
        }

        // ---------------------------------------------------------------- the gust step

        public enum State { Hover, HoverInWind, Cruise }

        public enum Gust { Head, Side, Up }

        /// <summary>The step: its size, m/s (assumed: about 2σ_u of Severe's field, 1.56 m/s); the settling before it, s; its
        /// ramp, s (assumed: faster than the loop's thrust, so the first window reads the air alone); the window the air's
        /// force and moment are read over after the ramp, s; how long the angles and the rates are watched, and the drift.</summary>
        public const double Amplitude = 3, Settle = 12, Ramp = 0.010, Window = 0.005, Watch = 2, DriftWatch = 3;

        /// <summary>The step's height, m; the hover-in-wind state's steady wind, m/s, from the left (west, the nose north); the
        /// cruise's ground speed north, m/s (the brief's).</summary>
        public const double StepHeight = 10, SideWind = 6, CruiseSpeed = 10;

        public struct StepResult
        {
            /// <summary>The gust's flown net force and moment over the window (body N, N·m about the centre of mass), and the
            /// air's share (Trace.AeroForce, AeroMoment: the drags, the H-force and the hub moments).</summary>
            public Double3 Force, Moment, AirForce, AirMoment;

            /// <summary>The same summed by hand from the code's laws on the trimmed state (Hand), and its parts' moments: the
            /// hub moments, the H-force's arm, the body's and the coil's drag, the thrust change.</summary>
            public Double3 HandForce, HandMoment, HubPart, HPart, DragPart, ThrustPart;

            /// <summary>The largest change over Watch (deg; roll right, pitch nose up, yaw nose right positive, as signed at
            /// the largest), and at 0.25 s and 0.5 s.</summary>
            public double Roll, Pitch, Yaw, RollAt25, PitchAt25, YawAt25, RollAt50, PitchAt50, YawAt50;

            /// <summary>The largest body-rate change over Watch, deg/s (roll right, pitch up, yaw right positive).</summary>
            public double RollRate, PitchRate, YawRate;

            /// <summary>The largest horizontal and vertical position change over DriftWatch, m.</summary>
            public double Drift, Heave;

            /// <summary>The body's inertia, kg·m² (roll, pitch, yaw), and mass, kg.</summary>
            public double RollInertia, PitchInertia, YawInertia, Mass;

            /// <summary>The trimmed rotors' mean speed (rpm) and thrust (N).</summary>
            public double Rpm, Thrust;
        }

        static Double3 GustVector(Gust gust, double amplitude)
        {
            // The nose points north (+Z), the right side east (+X), up +Y (DetMath.cs's frame).
            switch (gust)
            {
                case Gust.Head: return new Double3(0, 0, -amplitude); // blowing at the nose, toward the tail
                case Gust.Side: return new Double3(amplitude, 0, 0); // from the left, toward the right
                default: return new Double3(0, amplitude, 0); // from below
            }
        }

        static WindSetup StepWind(State state) =>
            state == State.HoverInWind ? WindSetup.SteadyFrom(270, SideWind) : WindSetup.Of(WindLevel.Still);

        static FlightCore StepCore(DroneSpec spec, State state, Off off, ulong seed, Double3 gust, double skewGain, out SimPilot pilot,
            out FlightSetup setup)
        {
            setup = Setup(spec, StepWind(state), seed, off);
            if (!double.IsNaN(skewGain) && setup.Flapping != null) setup.Flapping.SkewGain = skewGain;
            setup.StartPosition = new Double3(0, StepHeight, 0);
            CrosswindScenario.PromptStartOnTheUnprotectedEsc(setup); // in the air
            if (state == State.Cruise) setup.StartVelocity = new Double3(0, 0, CruiseSpeed);
            if (gust.X != 0 || gust.Y != 0 || gust.Z != 0)
            {
                // A uniform step at every point at once (the body origin's front), its 10 ms smooth ramp centred Ramp/2 after
                // Settle: the front runs east at Speed over Width = Speed·Ramp; the drone never moves east by more than
                // centimetres, so its timing is the front's.
                const double speed = 100;
                setup.Wind.Front = new GustFront
                {
                    Start = new Double3(-speed * (Settle + 0.5 * Ramp), 0, 0), Normal = new Double3(1, 0, 0), Speed = speed,
                    Delta = gust, Width = speed * Ramp, Uniform = true,
                };
            }
            var core = new FlightCore(setup);
            CrosswindScenario.Arm(core);
            pilot = new SimPilot(core.Controller, setup.StartPosition) { PositionIntegral = 0.1 };
            if (state == State.Cruise)
            {
                pilot.HoldVelocity = true;
                pilot.TargetVelocity = new Double3(0, 0, CruiseSpeed);
            }
            return core;
        }

        /// <summary>
        /// One gust step and the same flight without it, side by side; `frozen` freezes both pilots' sticks at the step (the
        /// controller's correction alone), else the pilot keeps holding. `amplitude` the step's size, m/s; `skewGain` the
        /// flapping's Pitt–Peters gain in place of its own (a known-wrong: 0 for a uniform inflow over the disc).
        /// </summary>
        public static StepResult Step(DroneSpec spec, State state, Gust gust, Off off = Off.None, bool frozen = true, ulong seed = 0x450F,
            double amplitude = Amplitude, double skewGain = double.NaN)
        {
            Double3 g = GustVector(gust, amplitude);
            FlightCore a = StepCore(spec, state, off, seed, default, skewGain, out SimPilot pa, out _);
            FlightCore b = StepCore(spec, state, off, seed, g, skewGain, out SimPilot pb, out FlightSetup setup);
            var r = new StepResult();
            // The front's ramp starts at flight time Settle (the core's step Settle·1000, arming's steps included): k = at
            // advances that step.
            int at = (int)(Settle * 1000 - a.State.Step);
            int steps = at + (int)(DriftWatch * 1000) + 1;
            StickSample sa = default, sb = default;
            int window = 0;
            for (int k = 0; k < steps; k++)
            {
                if (k == at)
                {
                    // The trimmed state just before the gust: the hand's numbers from it.
                    Hand(a, setup, g, ref r);
                    r.Mass = a.Body.Mass;
                    r.RollInertia = a.Body.Inertia.ZZ;
                    r.PitchInertia = a.Body.Inertia.XX;
                    r.YawInertia = a.Body.Inertia.YY;
                }
                if (!frozen || k < at)
                {
                    sa = pa.Sticks(a, a.State.Step * FlightCore.StepUs);
                    sb = pb.Sticks(b, b.State.Step * FlightCore.StepUs);
                }
                else
                {
                    sa.HostUs = a.State.Step * FlightCore.StepUs;
                    sb.HostUs = b.State.Step * FlightCore.StepUs;
                }
                a.Advance(sa);
                b.Advance(sb);
                if (k < at) continue;
                double t = (k + 1 - at) * 0.001;
                // The window just after the ramp: the net and the air's force and moment, body axes.
                if (t > Ramp && t <= Ramp + Window + 1e-9)
                {
                    Quat qa = a.State.Attitude, qb = b.State.Attitude;
                    r.Force = r.Force + (qb.InverseRotate(b.Trace.NetForce) - qa.InverseRotate(a.Trace.NetForce));
                    r.AirForce = r.AirForce + (qb.InverseRotate(b.Trace.AeroForce) - qa.InverseRotate(a.Trace.AeroForce));
                    r.Moment = r.Moment + (b.Trace.NetMoment - a.Trace.NetMoment);
                    r.AirMoment = r.AirMoment + (b.Trace.AeroMoment - a.Trace.AeroMoment);
                    window++;
                }
                if (t <= Watch + 1e-9)
                {
                    Angles(a.State.Attitude, b.State.Attitude, out double roll, out double pitch, out double yaw);
                    Keep(ref r.Roll, roll);
                    Keep(ref r.Pitch, pitch);
                    Keep(ref r.Yaw, yaw);
                    if (Math.Abs(t - 0.25) < 0.0005) { r.RollAt25 = roll; r.PitchAt25 = pitch; r.YawAt25 = yaw; }
                    if (Math.Abs(t - 0.5) < 0.0005) { r.RollAt50 = roll; r.PitchAt50 = pitch; r.YawAt50 = yaw; }
                    Double3 dw = b.State.BodyRate - a.State.BodyRate;
                    Keep(ref r.RollRate, -dw.Z * RadToDeg);
                    Keep(ref r.PitchRate, -dw.X * RadToDeg);
                    Keep(ref r.YawRate, dw.Y * RadToDeg);
                }
                Double3 dp = b.State.Position - a.State.Position;
                r.Drift = Math.Max(r.Drift, Math.Sqrt(dp.X * dp.X + dp.Z * dp.Z));
                r.Heave = Math.Max(r.Heave, Math.Abs(dp.Y));
            }
            a.Wind.Dispose();
            b.Wind.Dispose();
            double n = 1.0 / window;
            r.Force = r.Force * n;
            r.AirForce = r.AirForce * n;
            r.Moment = r.Moment * n;
            r.AirMoment = r.AirMoment * n;
            return r;
        }

        static void Keep(ref double most, double v)
        {
            if (Math.Abs(v) > Math.Abs(most)) most = v;
        }

        /// <summary>The rotation from attitude a to b as roll right, pitch nose up and yaw nose right, deg (small angles: the
        /// relative rotation's vector in a's body axes).</summary>
        public static void Angles(Quat a, Quat b, out double roll, out double pitch, out double yaw)
        {
            Quat d = a.Conjugate() * b;
            double s = d.W < 0 ? -2 : 2; // the shorter way
            roll = -s * d.Z * RadToDeg;
            pitch = -s * d.X * RadToDeg;
            yaw = s * d.Y * RadToDeg;
        }

        /// <summary>
        /// The gust's force and moment summed by hand from the code's own laws on the trimmed state: each isolated rotor's
        /// thrust, H-force and hub moment at its trimmed speed with the trimmed air at its hub and with the gust added
        /// (a probe Propulsion of the same props and flapping, without the rings, the ground, the own wake or the other rotors'
        /// wakes), and the body's and the coil's drag at their centres (Aero). The difference, about the centre of mass, body
        /// axes. The controller's thrust is held: the rotor speeds are the trimmed ones.
        /// </summary>
        static void Hand(FlightCore core, FlightSetup setup, Double3 gust, ref StepResult r)
        {
            ref readonly FlightState s = ref core.State;
            var probe = new Propulsion(setup.Propulsion) { Flapping = core.Flapping };
            var hubs = new Double3[4];
            var gusted = new Double3[4];
            for (int i = 0; i < 4; i++)
            {
                hubs[i] = core.Wind.At(s.Position + s.Attitude.Rotate(probe.Hub(i)));
                gusted[i] = hubs[i] + gust;
            }
            Double3 com = core.Body.CenterOfMass;
            double rpm = 0, thrust = 0;
            Double3 hub = default, h = default, t = default, force = default;
            var t0 = new double[4];
            var h0 = new Double3[4];
            var m0 = new Double3[4];
            probe.BeginStep(s, hubs);
            for (int i = 0; i < 4; i++)
            {
                double w = s.RotorSpeed[i];
                t0[i] = probe.Thrust(i);
                h0[i] = probe.HForce(i, w);
                m0[i] = core.Flapping != null ? probe.HubMoment(i, w, t0[i]) : default;
                rpm += w * 60 / (2 * Math.PI) / 4;
                thrust += t0[i] / 4;
            }
            probe.BeginStep(s, gusted);
            for (int i = 0; i < 4; i++)
            {
                double w = s.RotorSpeed[i];
                double dt = probe.Thrust(i) - t0[i];
                Double3 dh = probe.HForce(i, w) - h0[i];
                Double3 dm = core.Flapping != null ? probe.HubMoment(i, w, probe.Thrust(i)) - m0[i] : default;
                Double3 arm = probe.Hub(i) - com;
                hub = hub + dm;
                h = h + Double3.Cross(arm, dh);
                t = t + Double3.Cross(arm, new Double3(0, dt, 0));
                force = force + dh + new Double3(0, dt, 0);
            }
            Double3 drag = default;
            if (core.Aero != null)
            {
                Double3 v = s.Attitude.InverseRotate(s.Velocity);
                Double3 cp = core.Aero.Spec.BodyCenterOfPressure;
                Double3 air0 = v + Double3.Cross(s.BodyRate, cp) - s.Attitude.InverseRotate(core.Wind.At(s.Position + s.Attitude.Rotate(cp)));
                Double3 air1 = air0 - s.Attitude.InverseRotate(gust);
                Double3 df = core.Aero.Body(air1) - core.Aero.Body(air0);
                force = force + df;
                drag = drag + Double3.Cross(cp - com, df);
                int coil = core.Aero.Spec.CoilPart;
                if (coil >= 0)
                {
                    DronePart part = setup.Mass.Part(coil);
                    Double3 c0 = v + Double3.Cross(s.BodyRate, part.Position)
                        - s.Attitude.InverseRotate(core.Wind.At(s.Position + s.Attitude.Rotate(part.Position)));
                    Double3 c1 = c0 - s.Attitude.InverseRotate(gust);
                    Double3 dc = core.Aero.Coil(c1, part) - core.Aero.Coil(c0, part);
                    force = force + dc;
                    drag = drag + Double3.Cross(part.Position - com, dc);
                }
            }
            r.HubPart = hub;
            r.HPart = h;
            r.ThrustPart = t;
            r.DragPart = drag;
            r.HandMoment = hub + h + t + drag;
            r.HandForce = force;
            r.Rpm = rpm;
            r.Thrust = thrust;
        }

        // ---------------------------------------------------------------- turbulence

        public enum Case { Hover3, Hover15, Cruise }

        public enum Air { Still, Severe, Storm }

        /// <summary>The flight, its discarded start and the frozen windows' length and period, s; the record's rate, Hz.</summary>
        public const double Seconds = 60, Discard = 10, FrozenSeconds = 1, FrozenPeriod = 4;
        public const int RecordHz = 100;

        /// <summary>A storm flight starts where its whole flight lies in a burst: the storm's slow speed at least the chosen
        /// wind's strength plus this, m/s (the storm's least burst, StormPreset.BurstRiseLeast).</summary>
        public const double BurstFloor = 5;

        /// <summary>The PAL picture's pixels per degree at its centre (derived: half the 720-sample line over the lens's
        /// focal length in half-widths, FeedSettings.focalHalfWidths 1.005: 361.8 px/rad).</summary>
        public const double PixelsPerDeg = 360 * 1.005 * DegToRad;

        /// <summary>The bands of the spectra, Hz.</summary>
        public static readonly double[] Bands = { 0.1, 0.5, 1, 2, 4, 10 };

        public sealed class Turbulence
        {
            public Case Case;
            public Air Air;
            public ulong Seed;
            public int StartSecond;
            public double Strength, StormSpeed, Height;

            /// <summary>Roll, pitch and yaw: the body rate's RMS and largest, deg/s; the angle's RMS about its run mean (linear
            /// trend out) and largest deviation, deg; the angle's RMS in each band of Bands, deg.</summary>
            public double[] RateRms = new double[3], RatePeak = new double[3], AngleRms = new double[3], AnglePeak = new double[3];
            public double[,] AngleBand = new double[3, 5];

            /// <summary>The horizontal position's RMS and largest distance from its mean (hover) or its track (cruise: across
            /// and along the held speed's line), m; the height's RMS and largest error, m.</summary>
            public double HorizontalRms, HorizontalPeak, HeightRms, HeightPeak;

            /// <summary>The camera's turn from one PAL field to the next (20 ms), RMS and largest, deg (its largest axis), and
            /// that RMS in pixels at the picture's centre.</summary>
            public double FieldTurnRms, FieldTurnPeak;

            /// <summary>The air at the body: its mean speed, m/s, and σ along the run's mean wind, across it and vertical.</summary>
            public double WindMean, SigmaU, SigmaV, SigmaW;

            /// <summary>The air at each hub in body axes: σ of the axial component (mean over the four), σ of the in-plane
            /// components, m/s; σ of the gradients across the drone, m/s: the axial air front less rear, left less right and
            /// the diagonals' difference (each pair's mean), and the in-plane air's front less rear.</summary>
            public double AxialSigma, InPlaneSigma, PitchGradient, RollGradient, DiagonalGradient, InPlaneGradient;

            /// <summary>The frozen windows (the controller alone): the angle change's RMS 0.5 s and 1 s into a window, deg
            /// (roll, pitch, yaw), and the same in the held flight's windows at the same times.</summary>
            public double[] Frozen50 = new double[3], Frozen100 = new double[3], Held50 = new double[3], Held100 = new double[3];

            /// <summary>The footage's residual (K§8.6 T1, T2, T5; tools/wind/wind_stats.py): the angle less its Gaussian-weighted
            /// mean over σ = ResidualSigma, its std and kurtosis (T9a, T9b), deg (roll, pitch, yaw).</summary>
            public double[] ResidualStd = new double[3], ResidualKurtosis = new double[3];

            /// <summary>The residual's kicks past 3σ (its own σ): the share of the time beyond (a Gaussian's 0.27 %) and the kicks a
            /// minute (each entry from inside 3σ counted once), roll, pitch and yaw.</summary>
            public double[] ResidualBeyond3 = new double[3], ResidualKicks3 = new double[3];

            /// <summary>The along-wind air at the body: its integral time scale (the autocorrelation summed to its first zero), s;
            /// and the time scale's two readings from the field's own scale at the height, L(z)/U: at the reference height's
            /// mean (the frozen drift as built) and at the height's own mean (Taylor at the local mean, Kaimal's frame).</summary>
            public double WindTime, WindTimeAtReference, WindTimeAtLocal;

            /// <summary>The kurtosis of the axial air's front-less-rear difference across the drone (the velocity increment at the
            /// arms' spacing) and of the axial air at one hub.</summary>
            public double GradientKurtosis, AxialKurtosis;

            public bool Crashed;
        }

        /// <summary>The first start second whose `seconds` lie in a burst of the seed's Severe thunderstorm, or −1.</summary>
        public static int BurstStart(ulong seed, double seconds)
        {
            using (var field = new WindField(WindSetup.Of(WindLevel.Severe), new FlightRandom(seed), null, new StormPreset()))
            {
                int n = field.Storm.Seconds, need = (int)seconds + 2;
                double floor = field.MeanSpeed + BurstFloor;
                int run = 0;
                for (int i = 0; i < n; i++)
                {
                    run = field.StrengthAt(i) >= floor ? run + 1 : 0;
                    if (run >= need) return i - need + 1;
                }
                return -1;
            }
        }

        /// <summary>One turbulence flight; `frozen` flies the frozen windows (and fills only their numbers).</summary>
        public static Turbulence Fly(DroneSpec spec, Case c, Air air, ulong seed, Off off = Off.None, bool frozen = false)
        {
            WindSetup wind = WindSetup.Of(air == Air.Still ? WindLevel.Still : WindLevel.Severe);
            int startSecond = 0;
            if (air == Air.Storm)
            {
                startSecond = BurstStart(seed, Seconds);
                if (startSecond < 0) throw new InvalidOperationException("seed " + seed + " has no burst of " + Seconds + " s");
                wind.StartSecond = startSecond;
            }
            FlightSetup setup = Setup(spec, wind, seed, off);
            if (air == Air.Storm) setup.Rain = RainLevel.SevereThunderstorm;
            double height = c == Case.Hover3 ? 3 : 15;
            setup.StartPosition = new Double3(0, height, 0);
            CrosswindScenario.PromptStartOnTheUnprotectedEsc(setup); // in the air
            if (c == Case.Cruise) setup.StartVelocity = new Double3(0, 0, CruiseSpeed);
            var core = new FlightCore(setup);
            CrosswindScenario.Arm(core);
            var pilot = new SimPilot(core.Controller, setup.StartPosition) { PositionIntegral = 0.1 };
            if (c == Case.Cruise)
            {
                pilot.HoldVelocity = true;
                pilot.TargetVelocity = new Double3(0, 0, CruiseSpeed);
            }
            var r = new Turbulence
            {
                Case = c, Air = air, Seed = seed, StartSecond = startSecond, Height = height,
                Strength = air == Air.Still ? 0 : core.Wind.MeanSpeed,
            };
            int steps = (int)(Seconds * 1000), from = (int)(Discard * 1000), every = 1000 / RecordHz;
            int records = (steps - from) / every;
            var angle = new double[3][];
            for (int a = 0; a < 3; a++) angle[a] = new double[records];
            var px = new double[records];
            var pz = new double[records];
            var py = new double[records];
            var ux = new double[records];
            var uz = new double[records];
            var gf = new double[records];
            var a0 = new double[records];
            double[] rate2 = new double[3];
            int rateN = 0;
            // The air: sums for the means and the second moments.
            var windSum = new double[3];
            var windSq = new double[6]; // xx, yy, zz, xz, and the storm speed's sum
            var hubAxial = new double[4];
            var hubAxial2 = new double[4];
            var hubPlane = new double[8];
            var hubPlane2 = new double[8];
            var grad = new double[4];
            var grad2 = new double[4];
            double stormSum = 0;
            int airN = 0;
            var axial = new double[4];
            var plane = new Double3[4];
            // The frozen windows.
            var frozenSq50 = new double[3];
            var frozenSq100 = new double[3];
            int frozenN = 0;
            Quat windowStart = Quat.Identity;
            int windowAt = -1;
            StickSample stick = default;
            Quat lastField = core.State.Attitude;
            double fieldSq = 0;
            int fieldN = 0;
            for (int k = 0; k < steps; k++)
            {
                bool freeze = false;
                if (k >= from)
                {
                    double tw = (k - from) * 0.001;
                    double phase = tw - Math.Floor(tw / FrozenPeriod) * FrozenPeriod;
                    if (phase < 0.0005)
                    {
                        windowStart = core.State.Attitude;
                        windowAt = k;
                    }
                    freeze = frozen && phase < FrozenSeconds;
                }
                if (!freeze) stick = pilot.Sticks(core, core.State.Step * FlightCore.StepUs);
                else stick.HostUs = core.State.Step * FlightCore.StepUs;
                core.Advance(stick);
                if (core.State.Crashed) r.Crashed = true;
                if (k < from) continue;
                ref readonly FlightState s = ref core.State;
                int j = k - from;
                if (windowAt >= 0 && (k - windowAt == 500 || k - windowAt == 1000))
                {
                    Angles(windowStart, s.Attitude, out double roll, out double pitch, out double yaw);
                    double[] sq = k - windowAt == 500 ? frozenSq50 : frozenSq100;
                    sq[0] += roll * roll;
                    sq[1] += pitch * pitch;
                    sq[2] += yaw * yaw;
                    if (k - windowAt == 1000) frozenN++;
                }
                if (j % 20 == 0)
                {
                    // A PAL field every 20 ms: the camera's turn since the last one.
                    Angles(lastField, s.Attitude, out double fr, out double fp, out double fy);
                    double most = Math.Max(Math.Abs(fr), Math.Max(Math.Abs(fp), Math.Abs(fy)));
                    if (j > 0)
                    {
                        fieldSq += fr * fr + fp * fp + fy * fy;
                        fieldN++;
                        r.FieldTurnPeak = Math.Max(r.FieldTurnPeak, most);
                    }
                    lastField = s.Attitude;
                }
                Double3 w = s.BodyRate;
                rate2[0] += w.Z * w.Z;
                rate2[1] += w.X * w.X;
                rate2[2] += w.Y * w.Y;
                rateN++;
                r.RatePeak[0] = Math.Max(r.RatePeak[0], Math.Abs(w.Z) * RadToDeg);
                r.RatePeak[1] = Math.Max(r.RatePeak[1], Math.Abs(w.X) * RadToDeg);
                r.RatePeak[2] = Math.Max(r.RatePeak[2], Math.Abs(w.Y) * RadToDeg);
                if (j % every == 0 && j / every < records)
                {
                    int i = j / every;
                    Euler(s.Attitude, out angle[0][i], out angle[1][i], out angle[2][i]);
                    px[i] = s.Position.X;
                    py[i] = s.Position.Y;
                    pz[i] = s.Position.Z - (c == Case.Cruise ? CruiseSpeed * (k + 1) * 0.001 : 0);
                    ux[i] = core.Trace.Wind.X;
                    uz[i] = core.Trace.Wind.Z;
                    Double3 f = s.Attitude.InverseRotate(core.Trace.RotorWind[1]), b = s.Attitude.InverseRotate(core.Trace.RotorWind[3]);
                    Double3 f2 = s.Attitude.InverseRotate(core.Trace.RotorWind[0]), b2 = s.Attitude.InverseRotate(core.Trace.RotorWind[2]);
                    gf[i] = 0.5 * (f.Y + b.Y - f2.Y - b2.Y);
                    a0[i] = f.Y;
                }
                // The air.
                Double3 body = core.Trace.Wind;
                windSum[0] += body.X; windSum[1] += body.Y; windSum[2] += body.Z;
                windSq[0] += body.X * body.X; windSq[1] += body.Y * body.Y; windSq[2] += body.Z * body.Z; windSq[3] += body.X * body.Z;
                stormSum += air == Air.Storm ? core.Wind.StrengthAt((int)(k * 0.001)) : 0;
                for (int i = 0; i < 4; i++)
                {
                    Double3 b = s.Attitude.InverseRotate(core.Trace.RotorWind[i]);
                    axial[i] = b.Y;
                    plane[i] = b;
                    hubAxial[i] += b.Y;
                    hubAxial2[i] += b.Y * b.Y;
                    hubPlane[2 * i] += b.X; hubPlane[2 * i + 1] += b.Z;
                    hubPlane2[2 * i] += b.X * b.X; hubPlane2[2 * i + 1] += b.Z * b.Z;
                }
                // Corners: 0 rear right, 1 front right, 2 rear left, 3 front left.
                double gp = 0.5 * (axial[1] + axial[3] - axial[0] - axial[2]);
                double gr = 0.5 * (axial[2] + axial[3] - axial[0] - axial[1]);
                double gd = 0.5 * (axial[0] + axial[3] - axial[1] - axial[2]);
                double gi = 0.5 * (plane[1].Z + plane[3].Z - plane[0].Z - plane[2].Z);
                grad[0] += gp; grad2[0] += gp * gp;
                grad[1] += gr; grad2[1] += gr * gr;
                grad[2] += gd; grad2[2] += gd * gd;
                grad[3] += gi; grad2[3] += gi * gi;
                airN++;
            }
            core.Wind.Dispose();

            double invN = 1.0 / airN;
            for (int a = 0; a < 3; a++) r.RateRms[a] = Math.Sqrt(rate2[a] / rateN) * RadToDeg;
            for (int a = 0; a < 3; a++)
            {
                double[] x = Detrend(angle[a]);
                double sum = 0, peak = 0;
                foreach (double v in x) { sum += v * v; peak = Math.Max(peak, Math.Abs(v)); }
                r.AngleRms[a] = Math.Sqrt(sum / x.Length);
                r.AnglePeak[a] = peak;
                double[] bands = BandRms(x, RecordHz, Bands);
                for (int b = 0; b < bands.Length; b++) r.AngleBand[a, b] = bands[b];
            }
            double[] hx = Detrend(px), hz = Detrend(pz), hy = Detrend(py);
            double hs = 0, ys = 0;
            for (int i = 0; i < hx.Length; i++)
            {
                double d2 = hx[i] * hx[i] + hz[i] * hz[i];
                hs += d2;
                r.HorizontalPeak = Math.Max(r.HorizontalPeak, Math.Sqrt(d2));
                ys += hy[i] * hy[i];
            }
            r.HorizontalRms = Math.Sqrt(hs / hx.Length);
            r.HeightRms = Math.Sqrt(ys / hy.Length);
            for (int i = 0; i < py.Length; i++) r.HeightPeak = Math.Max(r.HeightPeak, Math.Abs(py[i] - height));
            r.FieldTurnRms = Math.Sqrt(fieldSq / Math.Max(1, fieldN));
            double mx = windSum[0] * invN, my = windSum[1] * invN, mz = windSum[2] * invN;
            double speed = Math.Sqrt(mx * mx + mz * mz);
            double ux0 = speed > 0 ? mx / speed : 1, uz0 = speed > 0 ? mz / speed : 0;
            double cxx = windSq[0] * invN - mx * mx, czz = windSq[2] * invN - mz * mz, cxz = windSq[3] * invN - mx * mz;
            r.WindMean = speed;
            r.SigmaU = Math.Sqrt(Math.Max(0, ux0 * ux0 * cxx + 2 * ux0 * uz0 * cxz + uz0 * uz0 * czz));
            r.SigmaV = Math.Sqrt(Math.Max(0, uz0 * uz0 * cxx - 2 * ux0 * uz0 * cxz + ux0 * ux0 * czz));
            r.SigmaW = Math.Sqrt(Math.Max(0, windSq[1] * invN - my * my));
            r.StormSpeed = stormSum * invN;
            double ax = 0, ip = 0;
            for (int i = 0; i < 4; i++)
            {
                double m = hubAxial[i] * invN;
                ax += Math.Sqrt(Math.Max(0, hubAxial2[i] * invN - m * m)) / 4;
                for (int q = 0; q < 2; q++)
                {
                    double mp = hubPlane[2 * i + q] * invN;
                    ip += Math.Sqrt(Math.Max(0, hubPlane2[2 * i + q] * invN - mp * mp)) / 8;
                }
            }
            r.AxialSigma = ax;
            r.InPlaneSigma = ip;
            double Sigma(int i) => Math.Sqrt(Math.Max(0, grad2[i] * invN - (grad[i] * invN) * (grad[i] * invN)));
            r.PitchGradient = Sigma(0);
            r.RollGradient = Sigma(1);
            r.DiagonalGradient = Sigma(2);
            r.InPlaneGradient = Sigma(3);
            for (int a = 0; a < 3; a++)
            {
                double[] res = Residual(angle[a], ResidualSigma * RecordHz);
                r.ResidualStd[a] = Std(res);
                r.ResidualKurtosis[a] = Kurtosis(res);
                Kicks(res, 3, RecordHz, out r.ResidualBeyond3[a], out r.ResidualKicks3[a]);
            }
            r.GradientKurtosis = Kurtosis(gf);
            r.AxialKurtosis = Kurtosis(a0);
            if (air != Air.Still)
            {
                var along = new double[records];
                for (int i = 0; i < records; i++) along[i] = ux[i] * ux0 + uz[i] * uz0;
                r.WindTime = IntegralTime(Detrend(along), RecordHz);
                double scale = WindPreset.Of(WindLevel.Severe).HorizontalScaleAt(height);
                double reference = air == Air.Storm ? r.StormSpeed : r.Strength, local = LocalMean(reference, height);
                r.WindTimeAtReference = scale / reference;
                r.WindTimeAtLocal = scale / local;
            }
            if (frozenN > 0)
                for (int a = 0; a < 3; a++)
                {
                    double[] to50 = frozen ? r.Frozen50 : r.Held50, to100 = frozen ? r.Frozen100 : r.Held100;
                    to50[a] = Math.Sqrt(frozenSq50[a] / frozenN);
                    to100[a] = Math.Sqrt(frozenSq100[a] / frozenN);
                }
            return r;
        }

        // ---------------------------------------------------------------- the field alone

        /// <summary>The field alone at a fixed point (no drone): the along-wind turbulence's integral time scale, s, and two
        /// points' vertical turbulence's difference (the increment over a horizontal separation along the mean wind), its
        /// kurtosis. A Severe field (or its one-scale known-wrong, or its Gaussian one: w27-gusts design 2's) on a seed, sampled at
        /// `hz` for `seconds` at a height over flat ground; the strength and the scale at the height, for the readings'
        /// expectations.</summary>
        public struct FieldReading
        {
            public double Strength, Scale, IntegralTime, IncrementKurtosis, IncrementSigma;
        }

        public static FieldReading Field(ulong seed, double height, double separation, double seconds, double hz = 20, bool oneScale = false,
            bool gaussian = false)
        {
            WindSetup setup = WindSetup.Of(WindLevel.Severe);
            setup.OneScale = oneScale;
            setup.Gaussian = gaussian;
            using (var field = new WindField(setup, new FlightRandom(seed)))
            {
                int n = (int)(seconds * hz), stride = (int)(1000 / hz);
                double b = field.FromDeg * DegToRad, ux = -Math.Sin(b), uz = -Math.Cos(b); // the air blows toward the bearing's opposite
                var p = new Double3(0, height, 0);
                var q = new Double3(ux * separation, height, uz * separation); // downwind of p
                var along = new double[n];
                var dw = new double[n];
                for (int i = 0; i < n; i++)
                {
                    field.Begin((long)i * stride, p, 0);
                    Double3 a = field.Turbulence(p), c = field.Turbulence(q);
                    along[i] = a.X * ux + a.Z * uz;
                    dw[i] = c.Y - a.Y;
                }
                WindPreset preset = oneScale ? WindPreset.Of(WindLevel.Severe).OneScale() : WindPreset.Of(WindLevel.Severe);
                return new FieldReading
                {
                    Strength = field.MeanSpeed, Scale = preset.HorizontalScaleAt(height),
                    IntegralTime = IntegralTime(Detrend(along), hz), IncrementKurtosis = Kurtosis(dw), IncrementSigma = Std(dw),
                };
            }
        }

        /// <summary>The field's stationarity near the ground (w27-pilot-flight 1.5): the along-wind air's difference between two
        /// heights over one point of flat ground (Severe on a seed, sampled at `hz` for `seconds`), its σ over the first minute and
        /// over the last, m/s. Sheared: each height read where design 1 as written carries its air, at its own drift r(z)·X(t), r
        /// the log profile's ratio to the reference height's mean (w27-gusts §5's known-wrong).</summary>
        public static void Shear(ulong seed, double low, double high, double seconds, double hz, bool sheared, out double first, out double last)
        {
            using (var field = new WindField(WindSetup.Of(WindLevel.Severe), new FlightRandom(seed)))
            {
                int n = (int)(seconds * hz), stride = (int)(1000 / hz), minute = (int)(60 * hz);
                double b = field.FromDeg * DegToRad, ux = -Math.Sin(b), uz = -Math.Cos(b);
                double rl = LocalMean(1, low) - 1, rh = LocalMean(1, high) - 1;
                var d = new double[n];
                for (int i = 0; i < n; i++)
                {
                    field.Begin((long)i * stride, new Double3(0, low, 0), 0);
                    Double3 x = sheared ? field.Drift : default;
                    Double3 a = field.Turbulence(new Double3(-rl * x.X, low, -rl * x.Z)), c = field.Turbulence(new Double3(-rh * x.X, high, -rh * x.Z));
                    d[i] = (c.X - a.X) * ux + (c.Z - a.Z) * uz;
                }
                first = Std(d, 0, minute);
                last = Std(d, n - minute, n);
            }
        }

        /// <summary>The field's mean speed at a height over flat ground for a strength at the reference height (its log profile:
        /// ln((z − d)/z₀) over ln((z_ref − d)/z₀), WindPreset's d and z₀).</summary>
        public static double LocalMean(double strength, double height)
        {
            WindPreset p = WindPreset.Of(WindLevel.Severe);
            double d = p.DisplacementRatio * p.CoverHeight;
            return strength * Math.Log((height - d) / p.Roughness) / Math.Log((p.ReferenceHeight - d) / p.Roughness);
        }

        /// <summary>Roll right, pitch nose up and the heading (nose right of north), deg, from an attitude.</summary>
        public static void Euler(Quat q, out double roll, out double pitch, out double heading)
        {
            Double3 nose = q.Rotate(new Double3(0, 0, 1)), right = q.Rotate(new Double3(1, 0, 0)), up = q.Rotate(new Double3(0, 1, 0));
            pitch = Math.Asin(Math.Max(-1, Math.Min(1, nose.Y))) * RadToDeg;
            roll = Math.Atan2(-right.Y, up.Y) * RadToDeg;
            heading = Math.Atan2(nose.X, nose.Z) * RadToDeg;
        }

        /// <summary>The footage's residual's Gaussian σ, s (tools/wind/wind_stats.py's TREND_SIGMA_S).</summary>
        public const double ResidualSigma = 0.6;

        /// <summary>A record less its Gaussian-weighted mean over σ = sigma samples (wind_stats.residual away from the run's ends;
        /// 3σ dropped at each end).</summary>
        public static double[] Residual(double[] x, double sigma)
        {
            int h = (int)(3 * sigma), n = x.Length;
            var w = new double[2 * h + 1];
            double sum = 0;
            for (int k = -h; k <= h; k++) sum += w[k + h] = Math.Exp(-0.5 * (k / sigma) * (k / sigma));
            var y = new double[Math.Max(0, n - 2 * h)];
            for (int i = h; i < n - h; i++)
            {
                double m = 0;
                for (int k = -h; k <= h; k++) m += w[k + h] * x[i + k];
                y[i - h] = x[i] - m / sum;
            }
            return y;
        }

        public static double Std(double[] x)
        {
            double m = 0, v = 0;
            foreach (double a in x) m += a;
            m /= x.Length;
            foreach (double a in x) v += (a - m) * (a - m);
            return Math.Sqrt(v / x.Length);
        }

        /// <summary>The std of x[from] to x[to − 1].</summary>
        public static double Std(double[] x, int from, int to)
        {
            double m = 0, v = 0;
            for (int i = from; i < to; i++) m += x[i];
            m /= to - from;
            for (int i = from; i < to; i++) v += (x[i] - m) * (x[i] - m);
            return Math.Sqrt(v / (to - from));
        }

        /// <summary>The kurtosis (the fourth moment over the variance squared: 3 for a Gaussian).</summary>
        public static double Kurtosis(double[] x)
        {
            double m = 0, v = 0, q = 0;
            foreach (double a in x) m += a;
            m /= x.Length;
            foreach (double a in x)
            {
                double d = (a - m) * (a - m);
                v += d;
                q += d * d;
            }
            v /= x.Length;
            return v > 0 ? q / x.Length / (v * v) : 0;
        }

        /// <summary>A record's excursions past `sigmas` of its own σ about its mean: the share of the samples beyond, and the
        /// excursions a minute (one per entry from inside), the record sampled at `hz`.</summary>
        public static void Kicks(double[] x, double sigmas, double hz, out double beyond, out double perMinute)
        {
            double m = 0;
            foreach (double a in x) m += a;
            m /= x.Length;
            double limit = sigmas * Std(x);
            int outside = 0, entries = 0;
            bool was = false;
            foreach (double a in x)
            {
                bool now = Math.Abs(a - m) > limit;
                if (now) outside++;
                if (now && !was) entries++;
                was = now;
            }
            beyond = (double)outside / x.Length;
            perMinute = entries / (x.Length / hz / 60);
        }

        /// <summary>A record's integral time scale, s: its autocorrelation summed to its first zero.</summary>
        public static double IntegralTime(double[] x, double hz)
        {
            int n = x.Length;
            double v = 0;
            foreach (double a in x) v += a * a;
            double t = 0;
            for (int lag = 0; lag < n / 2; lag++)
            {
                double c = 0;
                for (int i = 0; i + lag < n; i++) c += x[i] * x[i + lag];
                c /= v;
                if (c <= 0) break;
                t += (lag == 0 ? 0.5 : 1) * c;
            }
            return t / hz;
        }

        /// <summary>A record less its least-squares line.</summary>
        public static double[] Detrend(double[] x)
        {
            int n = x.Length;
            double st = 0, sx = 0, stt = 0, stx = 0;
            for (int i = 0; i < n; i++) { st += i; sx += x[i]; stt += (double)i * i; stx += i * x[i]; }
            double slope = (n * stx - st * sx) / (n * stt - st * st), icept = (sx - slope * st) / n;
            var y = new double[n];
            for (int i = 0; i < n; i++) y[i] = x[i] - (icept + slope * i);
            return y;
        }

        /// <summary>The RMS of a (detrended) record in each band [edges[b], edges[b + 1]) Hz: its Hann-windowed periodogram, the
        /// window's power restored, summed over the band.</summary>
        public static double[] BandRms(double[] x, double hz, double[] edges)
        {
            int n = 1;
            while (n < x.Length) n <<= 1;
            var re = new double[n];
            var im = new double[n];
            double wsum = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double w = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (x.Length - 1));
                re[i] = x[i] * w;
                wsum += w * w;
            }
            Fft(re, im);
            var bands = new double[edges.Length - 1];
            double df = hz / n;
            for (int k = 1; k < n / 2; k++)
            {
                // Parseval over the padded n: Σ_t (w·x)² = Σ_k |X_k|²/n, and E Σ_t (w·x)² = σ²·Σw², so the one-sided bins'
                // 2|X_k|²/(n·Σw²) sum to the record's variance.
                double f = k * df, p = 2 * (re[k] * re[k] + im[k] * im[k]) / (n * wsum);
                for (int b = 0; b < bands.Length; b++)
                    if (f >= edges[b] && f < edges[b + 1]) bands[b] += p;
            }
            for (int b = 0; b < bands.Length; b++) bands[b] = Math.Sqrt(bands[b]);
            return bands;
        }

        /// <summary>An in-place radix-2 FFT (n a power of two).</summary>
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
                double ang = -2 * Math.PI / len, wr = Math.Cos(ang), wi = Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = i + k + len / 2;
                        double tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - tr; im[b] = im[a] - ti;
                        re[a] += tr; im[a] += ti;
                        double nr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = nr;
                    }
                }
            }
        }
    }
}
