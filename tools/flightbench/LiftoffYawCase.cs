using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Fpv450.App.Session;
using Fpv450.Input.Radio;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Tether;
using Fpv450.Sim.Wind;
using Fpv450.UI;

namespace Fpv450.FlightBench
{
    // The pilot's w27 feedback on the rates, the yaw and the lift-off throttle (docs/reviews/w27-liftoff-yaw.md). `--liftoff-yaw`
    // flies the pilot's own fc-settings.json through the game's chain, headless: the file's text read by FcSettingsStore, the
    // session's setup (SessionSetup.Build: drone.json at the loadout, legs on, the coil full, a full 6S pack, Calm, the floor,
    // every airframe effect), the FlightCore and its controller; and prints:
    // 1. what the file holds against what the flight flies;
    // 2. the three throttle curves (the pilot's 12 / 12, FpvPrep's 4UMA 12 / 62, the player default 100 / 48) by the OSD's
    //    throttle number (Betaflight's calculateThrottlePercent, FlightOsd.ThrottlePercent);
    // 3. the lift-off and the hover at 0, 1, 1.7, 2 and 3 kg: the mixer throttle and the ESC duty the physics needs, read back
    //    through each curve as the stick and the OSD number (LiftoffTests' method: one straight-curve flight serves every
    //    curve), and checked by flying the pilot's own curve at 1.7 kg; and the rotors' thrust on the ground at the real 4UMA's
    //    lift-off command; then the same ramp at the pilot's hunter-09 spawn, dry, wet and saturated (Spawn);
    // 4. yaw steps with the pilot's yaw (80 / 240 °/s, expo 0.20) at the 1.7 kg hover and in cruise, and what limits them;
    // 5. roll and pitch steps with the same (4UMA's) rates.
    // `--liftoff-log <log>...` reads the pilot's own flight logs: each lift-off off the legs (the stick, the OSD number, the mixer
    // throttle, the ESC duty, the stick's rise, the time above the hover's throttle, the ground's hold, the pack) and the stick in
    // their airborne near-hovers.
    internal static class LiftoffYawCase
    {
        /// <summary>The pilot's fc-settings.json as the Calibrate screen saved it (format 3, the rows the screen edits; the rest
        /// the player default's).</summary>
        internal const string PilotsFile = "{\n  \"format\": \"fpv450 fc settings 3\",\n  \"settings\": {\n"
            + "    \"roll_rc_rate\": 5,\n    \"roll_srate\": 22,\n    \"roll_expo\": 45,\n"
            + "    \"pitch_rc_rate\": 5,\n    \"pitch_srate\": 22,\n    \"pitch_expo\": 45,\n"
            + "    \"yaw_rc_rate\": 8,\n    \"yaw_srate\": 24,\n    \"yaw_expo\": 20,\n"
            + "    \"thr_mid\": 12,\n    \"thr_expo\": 12\n  }\n}\n";

        /// <summary>The pilot's setup's cargo, kg (their setup.json).</summary>
        const double PilotsPayload = 1.7;

        /// <summary>FpvPrep's 4UMA profile (pilot): "liftoff: 26" % of power at the OSD's 42 on thr_mid 12 / thr_expo 62.</summary>
        const double FourUmaLiftoffOsd = 42;
        const int FourUmaIdle = 900; // the 4UMA configs' dshot_idle_value (pilot's saved quads): 9.00 %

        /// <summary>The pilot's lift-off on their own drone, the OSD's throttle number (pilot, w27 feedback; the w27 spec's
        /// lift-off scenario).</summary>
        const int LiftoffOsdLow = 20, LiftoffOsdHigh = 35;

        static readonly double[] Payloads = { 0, 1, PilotsPayload, 2, 3 };
        static readonly ulong[] Seeds = { 0x450F, 0x4510, 0x4511 };
        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        static readonly bool[] AnySpins = { true, false, false, true };

        /// <summary>drone.json's motors' derived full thrust on a full pack, kgf in all: the three-blade plant's (D-174; `fb
        /// --aero-validation motor-prop` section 4; model 119's was 14.17).</summary>
        const double FullThrustKgf = 15.76;

        // LiftoffTests' ramp: the stick brought up over LeadIn s to RampBelowHover of mixer throttle under the hover, then raised
        // RampPerSecond a second; airborne once no contact has touched for Airborne s.
        const double RampPerSecond = 0.005, RampBelowHover = 0.06, LeadIn = 3, Airborne = 0.1;

        static DroneSpec _spec;
        static MaterialRow[] _materials;
        static ulong _hash;

        // ---- the chain ----

        static SessionInputs Inputs(double payload, in FcSettings settings, Action<FlightSetup> adjust, Action<SessionInputs> edit = null)
        {
            double chosen = Math.Max(payload, FlightChoices.PayloadMin);
            var inputs = new SessionInputs
            {
                Drone = _spec, Materials = _materials, MaterialsHash = _hash, Settings = settings,
                Choices = new FlightChoices { Payload = chosen, Legs = true, Wind = WindLevel.Calm },
                Adjust = s =>
                {
                    // Under the setup's 0.8 kg (D-149) the sim core's own loadout: drone.json at that payload, as the tests fly it.
                    if (payload != chosen)
                    {
                        var loadout = new Loadout { Payload = payload, Legs = true };
                        s.Mass = _spec.BuildMass(loadout);
                        s.Contacts = _spec.BuildContacts(loadout, _materials, _hash);
                        s.Contacts.Legs?.DrawStiffness();
                    }
                    adjust?.Invoke(s);
                },
            };
            edit?.Invoke(inputs);
            return inputs;
        }

        /// <summary>The session's flight, armed. aloft: begun flying at its hover (FlightSetup.StartFlying, w27-pilot-flight 1.10), for
        /// a start in the air; the session's own begins at rest.</summary>
        internal static FlightCore Armed(SessionInputs inputs, ulong seed, bool aloft = false)
        {
            FlightSetup setup = SessionSetup.Build(inputs, seed, out _, out _);
            setup.StartFlying = aloft;
            var core = new FlightCore(setup);
            for (int k = 0; k < 16; k++)
            {
                StickSample arm = CrosswindScenario.ArmStick(core, k);
                arm.HostUs = 0;
                core.Advance(arm);
            }
            if (!core.State.Armed) throw new InvalidOperationException("not armed");
            return core;
        }

        static FcSettings Curve(in FcSettings s, double mid, double expo)
        {
            FcSettings c = s;
            c.thr_mid = mid;
            c.thr_expo = expo;
            return c;
        }

        static double Mixer(FlightController fc, double stick) => (fc.ThrottleCommandOf(stick) - 1000) / 1000;

        internal static double StickFor(FlightController fc, double throttle)
        {
            double lo = 0, hi = 1;
            for (int it = 0; it < 60; it++)
            {
                double mid = (lo + hi) / 2;
                if (Mixer(fc, mid) < throttle) lo = mid; else hi = mid;
            }
            return (lo + hi) / 2;
        }

        /// <summary>The OSD's throttle number of a stick (FlightOsd: Betaflight's calculateThrottlePercent at min_check).</summary>
        static int Osd(double stick, double minCheck) => FlightOsd.ThrottlePercent(1000 + 1000 * stick, minCheck);

        /// <summary>The stick of an OSD number's channel (its lower edge).</summary>
        static double StickOfOsd(double osd, double minCheck) => (minCheck + osd * (2000 - minCheck) / 100 - 1000) / 1000;

        static double MeanDuty(in FlightState s) => (s.EscCommand[0] + s.EscCommand[1] + s.EscCommand[2] + s.EscCommand[3]) / 4;

        static double MeanRpm(in FlightState s) => (s.RotorSpeed[0] + s.RotorSpeed[1] + s.RotorSpeed[2] + s.RotorSpeed[3]) / 4 * 60 / (2 * Math.PI);

        static double SumThrust(FlightCore core)
        {
            double t = 0;
            for (int c = 0; c < 4; c++) t += core.Propulsion.Thrust(c);
            return t;
        }

        sealed class Lift
        {
            public double Mass, Hover, HoverDuty, HoverRpm, HoverVolts, Liftoff, LiftoffDuty, LiftoffStick = double.NaN, LeastFy;
        }

        // The hover 100 m up (the closed-loop pilot, the last two of eight seconds) and the lift-off off the legs on the floor.
        static Lift Measure(double payload, in FcSettings settings, double charge)
        {
            var r = new Lift();
            FcSettings fs = settings;
            FlightCore aloft = Armed(Inputs(payload, fs, s => { s.StartPosition += new Double3(0, 100, 0); s.StartPackCharge = charge; }), Seeds[0], aloft: true);
            r.Mass = aloft.Body.Mass;
            var pilot = new SimPilot(aloft.Controller, aloft.State.Position);
            int n = 0;
            for (int k = 0; k < 8000; k++)
            {
                aloft.Advance(pilot.Sticks(aloft, aloft.State.Step * FlightCore.StepUs));
                if (k < 6000) continue;
                r.Hover += (aloft.State.Fc.Throttle - 1000) / 1000;
                r.HoverDuty += MeanDuty(aloft.State);
                r.HoverRpm += MeanRpm(aloft.State);
                r.HoverVolts += aloft.Trace.PackVolts0;
                n++;
            }
            r.Hover /= n;
            r.HoverDuty /= n;
            r.HoverRpm /= n;
            r.HoverVolts /= n;

            Ramp(Inputs(payload, fs, s => s.StartPackCharge = charge), Seeds[0], r);
            return r;
        }

        // The lift-off: the stick brought up and raised as LiftoffTests does it, from RampBelowHover under r.Hover; the first
        // contact-free step that stays free for Airborne s. LeastFy: the contacts' least vertical force over the 0.5 s before
        // it, N (negative: the ground holds the drone down).
        static void Ramp(SessionInputs inputs, ulong seed, Lift r)
        {
            FlightCore core = Armed(inputs, seed);
            r.Mass = core.Body.Mass;
            FlightController fc = core.Controller;
            double from = StickFor(fc, r.Hover - RampBelowHover);
            int lead = (int)(LeadIn / FlightCore.Dt), airborne = (int)(Airborne / FlightCore.Dt), free = 0;
            var fy = new double[500];
            for (int k = 0; k < lead + (int)(3 * RampBelowHover / RampPerSecond / FlightCore.Dt); k++)
            {
                double stick = k < lead ? from * k / lead : from + RampPerSecond * (k - lead) * FlightCore.Dt;
                core.Advance(new StickSample { Throttle = stick, Arm = true });
                if (core.Trace.ContactsTouching > 0)
                {
                    fy[k % fy.Length] = core.Trace.ContactForce.Y;
                    free = 0;
                    continue;
                }
                if (k < lead) continue;
                if (free++ == 0)
                {
                    r.Liftoff = (core.State.Fc.Throttle - 1000) / 1000;
                    r.LiftoffDuty = MeanDuty(core.State);
                    r.LiftoffStick = stick;
                    r.LeastFy = double.MaxValue;
                    foreach (double x in fy) r.LeastFy = Math.Min(r.LeastFy, x);
                }
                if (free >= airborne) return;
            }
            throw new InvalidOperationException("no lift-off");
        }

        // The rotors' thrust standing on the floor at a held throttle command (the drone stays down): the mean of the last second
        // of three, kgf in all, and the ESC duty. The rotors stand 0.44 m up, so the ground's cushion is in it.
        static (double kgf, double duty) GroundThrust(double payload, in FcSettings straight, double command)
        {
            FlightCore core = Armed(Inputs(payload, straight, null), Seeds[0]);
            double stick = StickFor(core.Controller, command), thrust = 0, duty = 0;
            int n = 0;
            for (int k = 0; k < 3000; k++)
            {
                core.Advance(new StickSample { Throttle = stick * Math.Min(1, k / 1000.0), Arm = true });
                if (k < 2000) continue;
                thrust += SumThrust(core);
                duty += MeanDuty(core.State);
                n++;
            }
            return (thrust / n / 9.80665, duty / n);
        }

        static string P(double x) => double.IsNaN(x) ? "-" : (100 * x).ToString("0.0", C);
        static string F(double x, string f) => double.IsNaN(x) ? "-" : x.ToString(f, C);
        static string Ms(double s) => double.IsNaN(s) ? "never" : (1000 * s).ToString("0", C);

        /// <summary>The drone, the materials and the session's setup, once (Run and AbrasionCase).</summary>
        internal static void Prepare()
        {
            _spec = PoweredFlightCase.Drone();
            _materials = ContactScenarios.RepositoryMaterials(out _hash);
            RateTrackingCase.SessionSetupPrepare(_spec);
        }

        internal static ulong SeedOf(int i) => Seeds[i];

        /// <summary>The 1.7 kg hover's mixer throttle 100 m up in Calm on the straight curve (§3a's row, Measure's hover).</summary>
        internal static double HoverMixer(in FcSettings file) => Measure(PilotsPayload, Curve(file, 50, 0), 1).Hover;

        public static bool Run()
        {
            Prepare();
            bool ok = true;

            // ---- 1. The file against the flight ----
            FcSettings file = FcSettingsStore.FromJson(PilotsFile);
            FlightCore flown = Armed(Inputs(PilotsPayload, file, null), Seeds[0]);
            FcSettings f = flown.Settings;
            FlightController fc = flown.Controller;
            Console.WriteLine("## 1. The pilot's fc-settings.json through FcSettingsStore and SessionSetup.Build into the flight");
            Console.WriteLine("| Setting | The file | Flown (FlightCore.Settings) |");
            Console.WriteLine("|---|---|---|");
            foreach (FcSettingRow row in FcSettingRow.Rows)
            {
                double inFile = row.Get(file), inFlight = row.Get(f);
                ok &= inFile == inFlight;
                Console.WriteLine($"| {row.Name} | {F(inFile, "0.##")} | {F(inFlight, "0.##")}{(inFile == inFlight ? "" : " MISMATCH")} |");
            }
            Console.WriteLine($"| deadband / yaw_deadband | (player default) | {F(f.deadband, "0")} / {F(f.yaw_deadband, "0")} |");
            Console.WriteLine($"| rc_smoothing_auto_factor | (player default) | {F(f.rc_smoothing_auto_factor, "0")}: setpoint cutoff {F(fc.SetpointCutoffHz, "0")} Hz |");
            Console.WriteLine($"| f_roll / f_pitch / f_yaw | (player default) | {F(f.f_roll, "0")} / {F(f.f_pitch, "0")} / {F(f.f_yaw, "0")}, transition {F(f.feedforward_transition, "0")} |");
            Console.WriteLine($"| yaw P / I / D, pidsum_limit_yaw | (player default) | {F(f.p_yaw, "0")} / {F(f.i_yaw, "0")} / {F(f.d_yaw, "0")}, {F(f.pidsum_limit_yaw, "0")} |");
            Console.WriteLine($"| airmode, dshot_idle_value, min_check | (player default) | {(f.airmode ? "on" : "off")}, {F(f.dshot_idle_value, "0")}, {F(f.min_check, "0")} |");
            Console.WriteLine();
            Console.WriteLine("| Axis | Centre, deg/s | Setpoint at stick 0.25 / 0.5 / 0.75 / 1.0, deg/s |");
            Console.WriteLine("|---|---|---|");
            string[] axes = { "roll", "pitch", "yaw" };
            for (int a = 0; a < 3; a++)
                Console.WriteLine($"| {axes[a]} | {F(a == 2 ? f.yaw_rc_rate * 10 : a == 1 ? f.pitch_rc_rate * 10 : f.roll_rc_rate * 10, "0")} | "
                    + $"{F(fc.SetpointOf(a, 0.25), "0.0")} / {F(fc.SetpointOf(a, 0.5), "0.0")} / {F(fc.SetpointOf(a, 0.75), "0.0")} / {F(fc.SetpointOf(a, 1), "0.0")} |");

            // ---- 2. The curves by the OSD's number ----
            (string name, FlightController fc)[] curves =
            {
                ("the pilot's 12 / 12", fc),
                ("4UMA's 12 / 62", new FlightController(Curve(file, 12, 62), AnySpins)),
                ("the player default 100 / 48", new FlightController(FcSettingsStore.PlayerDefault, AnySpins)),
            };
            double minCheck = f.min_check;
            Console.WriteLine();
            Console.WriteLine($"## 2. The throttle command (rcCommand after min_check {minCheck:0} and the curve, % of 1000-2000 us) at each OSD throttle number");
            Console.WriteLine("| OSD % | Stick (0-1) | " + string.Join(" | ", Array.ConvertAll(curves, c => c.name)) + " |");
            Console.WriteLine("|---|---|---|---|---|");
            foreach (double osd in new double[] { 0, 10, 20, 25, 30, 35, 40, 42, 50, 53, 60, 70, 80, 90, 100 })
            {
                double stick = StickOfOsd(osd, minCheck);
                Console.WriteLine($"| {osd:0} | {stick:0.0000} | " + string.Join(" | ", Array.ConvertAll(curves, c => P(Mixer(c.fc, stick)))) + " |");
            }
            double fourUmaCommand = Mixer(curves[1].fc, StickOfOsd(FourUmaLiftoffOsd, minCheck));
            Console.WriteLine($"4UMA's lift-off: the OSD's {FourUmaLiftoffOsd:0} on 12 / 62 is a command of {P(fourUmaCommand)} % (FpvPrep's 'liftoff: 26'); "
                + $"the ESC duty there is {P(FourUmaIdle / 10000.0 + (1 - FourUmaIdle / 10000.0) * fourUmaCommand)} % on the 4UMA's idle 9 %, "
                + $"{P(fc.DutyOf(fourUmaCommand))} % on the sim's 5.5 %");

            // ---- 3. Lift-off and hover ----
            FcSettings straight = Curve(file, 50, 0);
            var lifts = new Lift[Payloads.Length + 2];
            var ground = new (double kgf, double duty)[Payloads.Length];
            Parallel.For(0, lifts.Length + Payloads.Length, i =>
            {
                if (i < Payloads.Length) lifts[i] = Measure(Payloads[i], straight, 1);
                else if (i == Payloads.Length) lifts[i] = Measure(PilotsPayload, straight, 0.5);
                else if (i == Payloads.Length + 1) lifts[i] = Measure(PilotsPayload, file, 1);
                else ground[i - lifts.Length] = GroundThrust(Payloads[i - lifts.Length], straight, fourUmaCommand);
            });
            Console.WriteLine();
            Console.WriteLine("## 3. Lift-off and hover (Calm, the floor, legs on, a full 6S pack unless noted; the stick raised 0.5 % a second)");
            Console.WriteLine("Mixer: the throttle command after the curve and the RC smoothing, % (FpvPrep's 'power'). Duty: the ESCs' mean, % of DShot 48-2047.");
            Console.WriteLine($"T/W: drone.json's derived {FullThrustKgf} kgf at full duty on a full pack over the all-up mass.");
            Console.WriteLine("| Bottle | All up, kg | T/W | Hover: mixer / duty / rpm / pack V | Lift-off: mixer / duty | "
                + string.Join(" | ", Array.ConvertAll(curves, c => c.name + ": lift-off stick / OSD, hover OSD")) + " | Rotors on the ground at 4UMA's lift-off command: kgf / duty |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|");
            for (int i = 0; i < Payloads.Length + 1; i++)
            {
                Lift r = lifts[i];
                string bottle = i < Payloads.Length ? $"{Payloads[i]:0.0} kg" : $"{PilotsPayload:0.0} kg, the pack at 50 %";
                var cells = new List<string>();
                foreach (var c in curves)
                {
                    double ls = StickFor(c.fc, r.Liftoff), hs = StickFor(c.fc, r.Hover);
                    cells.Add($"{P(ls)} / {Osd(ls, minCheck)}, {Osd(hs, minCheck)}");
                }
                string g = i < Payloads.Length ? $"{F(ground[i].kgf, "0.00")} / {P(ground[i].duty)}" : "-";
                Console.WriteLine($"| {bottle} | {F(r.Mass, "0.000")} | {F(FullThrustKgf / r.Mass, "0.00")} | {P(r.Hover)} / {P(r.HoverDuty)} / {F(r.HoverRpm, "0")} / {F(r.HoverVolts, "0.00")} | "
                    + $"{P(r.Liftoff)} / {P(r.LiftoffDuty)} | {string.Join(" | ", cells)} | {g} |");
            }
            Lift own = lifts[Payloads.Length + 1];
            Console.WriteLine($"Flown on the pilot's own curve (12 / 12) at {PilotsPayload} kg: lift-off at stick {P(own.LiftoffStick)} %, OSD {Osd(own.LiftoffStick, minCheck)}, "
                + $"mixer {P(own.Liftoff)} %, duty {P(own.LiftoffDuty)} %");

            // The w27 spec's lift-off (w27-pilot-flight, "The lift-off on the pilot's curves"): 1.7 kg off dry ground on the player
            // default curve lifts off inside the pilot's 20-35 % of the OSD.
            double defaultStick = StickFor(curves[2].fc, lifts[2].Liftoff);
            int defaultOsd = Osd(defaultStick, minCheck);
            bool liftsInside = defaultOsd >= LiftoffOsdLow && defaultOsd <= LiftoffOsdHigh;
            Console.WriteLine($"The spec's lift-off: {PilotsPayload} kg off the floor on the player default 100 / 48 at stick {P(defaultStick)} %, OSD {defaultOsd}, "
                + $"inside the pilot's {LiftoffOsdLow}-{LiftoffOsdHigh}: {(liftsInside ? "PASS" : "FAIL")}");
            ok &= liftsInside;

            ok &= Spawn(file, lifts[2].Hover, curves);

            // ---- 4 and 5. The rate steps ----
            ok &= Steps(file);
            return ok;
        }

        // ---- 3b. The lift-off at the pilot's spawn ----

        /// <summary>The pilot's setup at the hunter-09 spawn, Calm, the rain's soil without the storm's wind (RainWithoutStorm: the
        /// ground alone), the line flown with its cuts or without them (TetherWithoutCuts); adjust edits the setup after.</summary>
        internal static SessionInputs SpawnInputs(in FcSettings file, Rain rain, bool cuts, double payload = PilotsPayload, Action<FlightSetup> adjust = null) =>
            WorldInputs(file, rain, cuts, payload, adjust, x =>
            {
                HunterWorld.Value.ApplyTo(x);
                x.Choices.StartPoint = "spawn";
            });

        /// <summary>As SpawnInputs on the world place puts the session in (its world and start points).</summary>
        internal static SessionInputs WorldInputs(in FcSettings file, Rain rain, bool cuts, double payload, Action<FlightSetup> adjust, Action<SessionInputs> place) =>
            Inputs(payload, file, x => { x.RainWithoutStorm = true; x.TetherWithoutCuts = !cuts; adjust?.Invoke(x); }, x =>
            {
                place(x);
                x.Surfaces = SurfacesTable.Value;
                x.Tether = TetherFile.Value;
                x.Choices.Rain = rain;
            });

        // hunter-09 and the two tables, loaded once and shared by the flights (MapWorld's own rule).
        internal static readonly Lazy<FlightWorldChoice> HunterWorld = new Lazy<FlightWorldChoice>(() =>
        {
            string root = Path.GetDirectoryName(ContactScenarios.RepositoryFile(Path.Combine("maps", FlightWorlds.HunterMap, "layout.json")));
            return FlightWorlds.Hunter(Path.GetDirectoryName(Path.GetDirectoryName(root)));
        });
        static readonly Lazy<SurfaceTable> SurfacesTable = new Lazy<SurfaceTable>(() =>
            SurfaceTable.Parse(File.ReadAllText(ContactScenarios.RepositoryFile(SurfaceTable.RelativePath))));
        static readonly Lazy<TetherTable> TetherFile = new Lazy<TetherTable>(() =>
            TetherTable.Parse(File.ReadAllText(ContactScenarios.RepositoryFile(TetherTable.RelativePath))));

        // The pilot's own flights lift off the hunter-09 spawn in their setup's Severe thunderstorm. The same ramp there, Calm and
        // the rain's soil without the storm's wind (RainWithoutStorm: the ground alone), dry, wet and saturated, on the pilot's
        // curve, three seeds (each draws the legs' stiffness): the lift-off's mixer throttle and the ground's least vertical
        // force before it. The hover is the floor's (the air is the same). The line is flown but never cut (TetherWithoutCuts):
        // this slow ramp stands seconds near the hover's throttle, and its wash wears the line on the ground through (Abrasion,
        // seed 0 dry at 9 s), which the pilot's quick lift-offs never do.
        static bool Spawn(in FcSettings file, double hover, (string name, FlightController fc)[] curves)
        {
            Rain[] weathers = { Rain.Sunny, Rain.Rain, Rain.SevereThunderstorm };
            var runs = new Lift[weathers.Length, Seeds.Length];
            FcSettings fs = file;
            Parallel.For(0, runs.Length, i =>
            {
                int w = i / Seeds.Length, n = i % Seeds.Length;
                var r = new Lift { Hover = hover };
                Ramp(SpawnInputs(fs, weathers[w], false), Seeds[n], r);
                runs[w, n] = r;
            });
            double minCheck = fs.min_check;
            Console.WriteLine();
            Console.WriteLine($"### 3b. The lift-off at the pilot's hunter-09 spawn, {PilotsPayload} kg, Calm, the rain's soil without the storm's wind, flown on the pilot's 12 / 12");
            Console.WriteLine("The mixer at lift-off read back through each curve as the stick and the OSD (one flight serves every curve).");
            Console.WriteLine("Least Fy: the contacts' least vertical force over the 0.5 s before the lift-off, N (negative: the ground holds the legs down). The weight is "
                + $"{F(runs[0, 0].Mass * 9.80665, "0.0")} N.");
            Console.WriteLine("| Rain (the soil) | Seed | Lift-off: mixer % / duty % | " + string.Join(" | ", Array.ConvertAll(curves, c => c.name + ": stick % / OSD"))
                + " | Least Fy, N |");
            Console.WriteLine("|---|---|---|---|---|---|---|");
            for (int w = 0; w < weathers.Length; w++)
                for (int n = 0; n < Seeds.Length; n++)
                {
                    Lift r = runs[w, n];
                    Console.WriteLine($"| {weathers[w]} ({SurfaceTable.MoistureOf(weathers[w] == Rain.SevereThunderstorm ? RainLevel.SevereThunderstorm : weathers[w] == Rain.Rain ? RainLevel.Rain : RainLevel.Sunny)}) "
                        + $"| {n} | {P(r.Liftoff)} / {P(r.LiftoffDuty)} | "
                        + string.Join(" | ", Array.ConvertAll(curves, c => $"{P(StickFor(c.fc, r.Liftoff))} / {Osd(StickFor(c.fc, r.Liftoff), minCheck)}"))
                        + $" | {F(r.LeastFy, "0.0")} |");
                }
            return true;
        }

        // ---- the rate steps (RateTrackingCase.Fly on the session's setup) ----

        sealed class Variant
        {
            public string Name;
            public Func<FcSettings, FcSettings> Settings;
            public Action<FlightSetup> Setup;
        }

        static readonly Variant[] YawVariants =
        {
            new Variant { Name = "as flown (the pilot's file)" },
            new Variant { Name = "pidsum_limit_yaw 1000", Settings = s => { s.pidsum_limit_yaw = 1000; return s; } },
            new Variant { Name = "airmode on", Settings = s => { s.airmode = true; return s; } },
            // The builder's yaw, the player default's until D-173 (format 3's): what the file flew before the 4UMA's.
            new Variant { Name = "the builder's yaw: P 45, I 30", Settings = s => { s.p_yaw = 45; s.i_yaw = 30; return s; } },
            // The pilot's 4UMA configs (FpvPrepConfigurator/quads, profile 2 of each dump): yaw P 80 / I 60 (two dumps) and P 120 /
            // I Betaflight's default 80 (the later ones), F 0, D 0.
            new Variant { Name = "4UMA's earlier yaw: P 80, I 60", Settings = s => { s.p_yaw = 80; s.i_yaw = 60; return s; } },
            new Variant { Name = "4UMA's yaw: P 120, I 80", Settings = s => { s.p_yaw = 120; s.i_yaw = 80; return s; } },
            new Variant { Name = "4UMA's yaw, pidsum_limit_yaw 1000", Settings = s => { s.p_yaw = 120; s.i_yaw = 80; s.pidsum_limit_yaw = 1000; return s; } },
            new Variant { Name = "drag torque kappa x1.25", Setup = s => s.Propulsion.Props.TorqueRatio *= 1.25 },
        };

        sealed class Job
        {
            public string Group;
            public Variant Variant;
            public int Axis;
            public double Stick, Cruise;
            public RateTrackingCase.Result[] Runs = new RateTrackingCase.Result[Seeds.Length];
        }

        static bool Steps(in FcSettings file)
        {
            var jobs = new List<Job>();
            foreach (double cruise in new[] { 0.0, 18 })
                for (int axis = 0; axis < 3; axis++)
                    foreach (double stick in new[] { 1.0, 0.5 })
                        jobs.Add(new Job { Group = "as flown", Variant = YawVariants[0], Axis = axis, Stick = stick, Cruise = cruise });
            for (int v = 1; v < YawVariants.Length; v++)
                foreach (double stick in new[] { 1.0, 0.5 })
                    jobs.Add(new Job { Group = "yaw limits", Variant = YawVariants[v], Axis = 2, Stick = stick });
            var flights = new List<(Job job, int seed)>();
            foreach (Job j in jobs)
                for (int s = 0; s < Seeds.Length; s++) flights.Add((j, s));
            FcSettings pilots = file;
            Parallel.For(0, flights.Count, i =>
            {
                (Job j, int s) = flights[i];
                FcSettings fs = j.Variant.Settings != null ? j.Variant.Settings(pilots) : pilots;
                FlightSetup setup = SessionSetup.Build(Inputs(PilotsPayload, fs, x => x.StartPosition += new Double3(0, 100, 0)), Seeds[s], out _, out _);
                setup.StartFlying = true; // 100 m up
                j.Variant.Setup?.Invoke(setup);
                double hold = j.Stick >= 1 ? (j.Axis == 2 ? 1.2 : 2.0) : 1.0;
                j.Runs[s] = RateTrackingCase.Fly(setup, j.Axis, j.Stick, hold, 0, j.Cruise);
            });

            string[] axisName = { "roll", "pitch", "yaw" };
            Console.WriteLine();
            Console.WriteLine($"## 4-5. Rate steps with the pilot's file at {PilotsPayload} kg (the session's drone, 100 m up, Calm, a full pack; the mean of {Seeds.Length} seeds)");
            Console.WriteLine("t63 / t90: from the stick's step to the body rate's 63 / 90 % of the setpoint. Steady: the mean rate from 0.5 s to the hold's end. Peak accel: the largest 5 ms rise of the rate, deg/s^2.");
            Console.WriteLine("| Where | Axis | Stick | Setpoint | Mixer thr % | t63 | t90 | Steady | Peak (overshoot %) | Peak accel | Stop | Axis sat % | Motor full % | Motor idle % |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (Job j in jobs)
            {
                if (j.Group != "as flown") continue;
                RateTrackingCase.Result r = RateTrackingCase.Mean(j.Runs);
                Console.WriteLine($"| {(j.Cruise > 0 ? $"cruise {j.Cruise:0} m/s" : "hover")} | {axisName[j.Axis]} | {j.Stick:0.0} | {F(r.Target, "0.0")} | {P(r.Hover)} | "
                    + $"{Ms(r.Rise63)} | {Ms(r.Rise)} | {F(r.Target * (1 + r.SteadyError), "0.0")} | {F(r.Peak, "0.0")} ({P(r.Overshoot)}) | {F(r.PeakAccel, "0")} | "
                    + $"{Ms(r.Stop)} | {P(r.SatShare)} | {P(r.FullShare)} | {P(r.IdleShare)} |");
            }
            Console.WriteLine();
            Console.WriteLine($"### What limits yaw: one element changed, the {PilotsPayload} kg hover");
            Console.WriteLine("| Variant | Stick | Setpoint | t63 | t90 | Steady | Peak (overshoot %) | Peak accel | Stop | Axis sat % | Motor full % | Motor idle % |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (Job j in jobs)
            {
                if (j.Axis != 2 || j.Cruise > 0) continue;
                RateTrackingCase.Result r = RateTrackingCase.Mean(j.Runs);
                Console.WriteLine($"| {j.Variant.Name} | {j.Stick:0.0} | {F(r.Target, "0.0")} | {Ms(r.Rise63)} | {Ms(r.Rise)} | {F(r.Target * (1 + r.SteadyError), "0.0")} | "
                    + $"{F(r.Peak, "0.0")} ({P(r.Overshoot)}) | {F(r.PeakAccel, "0")} | {Ms(r.Stop)} | {P(r.SatShare)} | {P(r.FullShare)} | {P(r.IdleShare)} |");
            }
            RateTrackingCase.Result yaw = RateTrackingCase.Mean(jobs[4].Runs);
            Console.WriteLine($"{PilotsPayload} kg: {F(yaw.Mass, "0.000")} kg all up, yaw inertia {F(yaw.Inertia, "0.0000")} kg.m2");
            return true;
        }

        // ---- the pilot's own flights ----

        static double Setting(LogHeader h, string name)
        {
            foreach (SettingValue v in h.Settings)
                if (v.Name == name) return BitConverter.Int64BitsToDouble(v.Bits);
            return double.NaN;
        }

        /// <summary>Each log's lift-offs off the ground (armed, touching for 0.5 s, then no contact for 0.3 s): the stick, the OSD's
        /// number, the mixer throttle and the ESC duty at that step; the stick's rise over the 0.5 s before; how long the mixer
        /// had been at or above HoverMixer before; and the contacts' least vertical force over that 0.5 s (negative: the ground
        /// pulls down). Then the stick in its airborne near-hovers (armed, no contact within 1 s, under 2 m/s horizontally and
        /// 0.3 m/s vertically, the yaw under 10 deg/s and the tilt under 10 deg).</summary>
        public static bool RunLogs(string[] paths)
        {
            const int Sat = 500, Free = 300, Window = 500;
            const double HoverMixer = 0.49; // the 1.7 kg hover's mixer throttle, Calm and in the pilot's own near-hovers (measured)
            Console.WriteLine($"Rise: the stick's rise over the {Window} ms before the lift-off, % a second. Above: how long the mixer throttle had been at or above {P(HoverMixer)} % before it. "
                + "Least Fy: the contacts' least vertical force over that window, N (negative: the ground pulls the drone down).");
            Console.WriteLine("| Log | Model | World | Bottle | Wind | Rain | Curve | All up, kg | Lift-off s | Stick % | OSD | Mixer % | Duty % | Rise %/s | Above, ms | Least Fy, N | Pack charge % | Near-hover s | Its OSD: median (10-90 %) | Its mixer % | Its duty % |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            int index = 0;
            foreach (string path in paths)
            {
                index++;
                FlightLogReader reader;
                try { reader = FlightLogReader.Open(path); }
                catch (Exception e) { Console.WriteLine($"| {index} | unreadable: {e.Message} |"); continue; }
                using (reader)
                {
                    LogHeader h = reader.Header;
                    double minCheck = Setting(h, "min_check");
                    string curve = $"{Setting(h, "thr_mid"):0} / {Setting(h, "thr_expo"):0}";
                    string head = $"| {index} | {h.ModelVersion} | {h.WorldId} | {h.Loadout.Payload:0.0} kg | {h.Wind.Level} | {h.Rain} | {curve} | {h.Body.Mass:0.000}";
                    var stick = new double[Window];
                    var fy = new double[Window];
                    int touching = 0, free = 0, lifts = 0, sinceTouch = int.MaxValue / 2, above = 0, k = 0;
                    LoggedStep at = default;
                    double rise = 0, leastFy = 0, aboveAt = 0;
                    var hoverOsd = new List<double>();
                    double hoverMixer = 0, hoverDuty = 0;
                    bool pending = false;
                    while (reader.Next())
                    {
                        if (reader.Kind != LogFormat.StepBlock) continue;
                        reader.ReadStep(out LoggedStep st);
                        int slot = k++ % Window;
                        double oldest = stick[slot];
                        stick[slot] = st.Stick.Throttle;
                        fy[slot] = st.Trace.ContactForce.Y;
                        bool armed = st.State.Armed, touch = st.Trace.ContactsTouching > 0;
                        double mixer = (st.State.Fc.Throttle - 1000) / 1000;
                        above = armed && mixer >= HoverMixer ? above + 1 : 0;
                        if (touch) sinceTouch = 0; else sinceTouch++;
                        if (!armed) { touching = free = 0; pending = false; continue; }
                        if (touch)
                        {
                            pending = false;
                            free = 0;
                            touching++;
                            continue;
                        }
                        if (free == 0 && touching >= Sat && k >= Window)
                        {
                            pending = true;
                            at = st;
                            rise = (st.Stick.Throttle - oldest) / (Window * FlightCore.Dt);
                            aboveAt = above * FlightCore.Dt;
                            leastFy = double.MaxValue;
                            foreach (double x in fy) leastFy = Math.Min(leastFy, x);
                        }
                        touching = 0;
                        free++;
                        if (pending && free >= Free)
                        {
                            pending = false;
                            lifts++;
                            Console.WriteLine($"{head} | {at.State.Step * FlightCore.Dt:0.0} | {P(at.Stick.Throttle)} | {Osd(at.Stick.Throttle, minCheck)} | "
                                + $"{P((at.State.Fc.Throttle - 1000) / 1000)} | {P(MeanDuty(at.State))} | {P(rise)} | {Ms(aboveAt)} | {F(leastFy, "0.0")} | "
                                + $"{P((at.State.PackCharge0 + at.State.PackCharge1) / 2)} | | | | |");
                        }
                        Double3 v = st.State.Velocity;
                        Axes3 g = FlightCore.Gyro(st.State.BodyRate);
                        Double3 up = st.State.Attitude.Rotate(new Double3(0, 1, 0));
                        if (sinceTouch > 1000 && Math.Sqrt(v.X * v.X + v.Z * v.Z) < 2 && Math.Abs(v.Y) < 0.3 && Math.Abs(g.Yaw) < 10 && up.Y > Math.Cos(10 * Math.PI / 180))
                        {
                            hoverOsd.Add(Osd(st.Stick.Throttle, minCheck));
                            hoverMixer += mixer;
                            hoverDuty += MeanDuty(st.State);
                        }
                    }
                    hoverOsd.Sort();
                    int m = hoverOsd.Count;
                    string near = m > 0
                        ? $"{m * FlightCore.Dt:0.0} | {hoverOsd[m / 2]:0} ({hoverOsd[(int)(0.1 * (m - 1))]:0}-{hoverOsd[(int)(0.9 * (m - 1))]:0}) | {P(hoverMixer / m)} | {P(hoverDuty / m)}"
                        : "0 | - | - | -";
                    Console.WriteLine($"{head} | {(lifts == 0 ? "no lift-off" : $"{lifts} lift-off(s) above")} | | | | | | | | | {near} |");
                }
            }
            return true;
        }
    }
}
