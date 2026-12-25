using System;
using System.Globalization;
using Fpv450.App.Session;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Wind;

namespace Fpv450.FlightBench
{
    // Flight-model golden files and benchmarks (sim-core-build): `--golden` checks every case against its pinned
    // states, `--bench` times them and prints the power state next to the numbers (PLT-07), `--scenarios` flies the
    // aero and wind scenarios (p6-flight-core 1.5) with their known-wrong models, `--contacts` the ground-contact scenarios
    // on the stub (1.6) and on the test range (1.6b), `--wind-harness` K§8.5's acceptance harness (p7c-wind 1.2), `--shake
    // [first seed]` the throttle-punch shake's distribution on 40 seeds a cell (1–40 by default) and PHY-10's claims on
    // them, failing if one misses. `--landing` holds the touchdowns' toppling and the coil's rock against rigid-body
    // mechanics (1.6c, D-067). `--factory [seeds] [first]` flies the factory imbalance's baseline shake on 20 000 seeds by
    // default (p7f-damage 1.2). `--damage [seeds]` flies the damage harness's first cells along H01_D's wall, 8 seeds a cell by
    // default (p7f-damage 1.3). `--grind [seeds] [--seconds s] [--csv dir]` holds the throttle with the drone tipped onto its side,
    // a prop in the ground, on asphalt, dry soil, sod and grass, and `--grind-one <surface> <stick> <seed> [seconds] [rain]` one such run
    // with its 10 ms table; `--grind tip-in [seeds] [--seconds s] [--csv dir] [--no-groove]` feeds a turning prop into dry soil and sod on a
    // stand, at three duties and four feeds, with and without the soil's stones (w27-pilot-flight 1.6d); `--blade-break [seeds] [--seconds s]` cuts a blade in flight (root, half span, tip chip; every rotor;
    // hover and cruise); `--strike-rates [seeds]` flies walls, poles, branches and the ground at 3–10 m/s and `--strike-one
    // <wall|pole|branch|ground> <speed> <seed>` one with its passes (w27-prop-damage). `--floor [seconds]` flies full throttle under a timber floor until a motor fails, 180 s by default
    // (w20-hunter-track design 11). `--legs [seeds]` flies the legs' outcomes over touchdown speed, roll and drift, 40 seeds a
    // cell by default, with the clamp's preload and the tube's yield held at their bounds and the known-wrong models
    // (p7g-legs 1.4). `--probe` runs the world-query contact probe (p6-world-query-gallery 1.2); `--probe
    // --break <piece>` runs it with a known-wrong piece, which must fail. `--rate-tracking` flies stick steps on the session's
    // drone and prints the setpoint against the achieved rate and what limits it; `--rate-log <log>...` reads flight logs so.
    // `--liftoff-yaw` flies the pilot's own settings file through the game's chain: the curves, the lift-off and hover over cargo, and
    // the rate steps with what limits yaw; `--liftoff-log <log>...` reads the lift-offs and near-hovers of flight logs (w27, LiftoffYawCase).
    // `--abrasion [seeds]` stands the drone on its legs at a held throttle up to 30 s on each ground and judges the line's wear;
    // `--abrasion trace [csv]` traces the w27 cut on the slow lift-off ramp at the hunter-09 spawn (AbrasionCase).
    // `--loop` prints the rate loop's map, its margins over cargo, state, pack and tune, the factors that move them and the loop
    // gain at the arms' modes (w26-pid-wobble 1.1, LoopScenario). `--wobble [seeds]` flies the PID wobble's, the propwash's and the
    // damaged prop's scenarios, 200 seeds a punch and arrest cell by default, and prints them against the design (1.4, WobbleScenario).
    // `--loopchoice [seeds]` flies the three PID sets of D-TBD-2 on the same seeds in the cells that can rule one in or out: the states the
    // clips fly, D-108's punch-out shake, the roll step and the light punch, 200 seeds a cell by default (1.6a, LoopChoiceCase).
    // `--contact-modes` prints the contact's modes against the 1 ms step at 0–3 kg of cargo, legs on and off, against D-153's bounds
    // and design §2's rows, and flies the step's proof, the contact chain alone at 1 ms against 1/16 ms (w26-contact-step 1.1).
    // `--turns [calm | windy | severe]` flies turning routes low over the farmland's bushes and judges the laid line's rest
    // (w3-farmland-ground 2.4); `--bench farmland-line-step [calm | windy | severe]` flies the line case in that wind.
    // `--bench heavy-step` flies the heavy case twice (r1-measurements 1.09: the slow flights' setup on hunter-09, HeavyStepCase):
    // the same hash, its phase shares against the physics audit's §1.2, and the tools', the player's and the floor phone's lines.
    // `--bench heavy-step --no-cell` flies it on packs without their cell blocks (w26-air-and-battery 1.2's step cost, with and without).
    // `--tether [seeds]` flies the fiber's acceptance harness, the pilot's four causes on 20 seeds a row by default, and judges
    // design 16's targets and the known-wrong models (p7d-tether 1.11).
    // `--gusts [seeds]` prints the drone's response to gusts on the pilot's flight (w27, P53): gust steps against the hand's sum
    // of the code's laws, the loop's rejection, turbulence at a hover and a cruise in Severe and the storm's bursts, each aero
    // law switched off in turn, 4 seeds a cell by default (GustsCase, GustScenario).
    // `--storm [seeds]` holds the Severe thunderstorm's wind to the pilot's bounds and prints it against the published records:
    // its history on 200 seeds a level by default, a hover and a forward pass in each level (w23-storm-and-rain 1.2).
    // `--restarts [N] [--no-leaps]` does what R does N times, 30 by default: the pilot's storm start, unarmed, at rest (w24-flight-fixes 1.1),
    // each start's wake grid and flight hashed; `--no-leaps` builds the grids stepping every metre (WakeGrid.Leaps off,
    // w25-wind-cache), so the two runs' hashes compare.
    // `--replay-step <log> [--from S] [--to S] [--phases]` replays a flight log bit for bit and times its steps and their world queries
    // in that window of flight seconds against PLT-04 (w3-farmland-ground 2.1); `--phases` adds the step's time by phase from the
    // core's own timer (r1-measurements 1.04). `--ground [seeds] [--nominal-legs]` flies the liftoff harness on
    // Village's and House's grounds with its known-wrong models and Village's ground rows (w9-village-physics 2.9).
    // `--lens` flies rain flights (a hover, four airspeeds, sharp yaws and rolls, in Rain and in Severe rain) and prints the
    // lens's water in them and after the rain stops; `--lens-log <log> [seconds a row]` replays a flight log bit for bit and
    // prints its lens's water and each drop size's forces against its adhesion (w23-storm-and-rain 1.1).
    // `--aero-validation <module> | --list | --data | all` holds the flight model to the digitised benches of
    // tools/flightbench/data/aero-validation/, a module a note (w26-aero-validation design 3; AeroValidation): `prop` and `motor-prop`.
    internal static class Program
    {
        private static int Main(string[] args)
        {
            // The host's thread policy (r2-flight-threads), before any flight is made: FPV450_PACING=park parks the wind's worker
            // (no case here runs the flight thread), FPV450_THREADS=N takes the counts for N logical processors; the defaults are
            // spin and this machine's, and nothing is printed unless a variable is set.
            HostThreads threads = HostPacing.Use();
            if (HostPacing.Chosen) Console.WriteLine(HostPacing.Describe(threads));
            if (args.Length == 1 && args[0] == "--golden")
            {
                Console.WriteLine("flightbench: 6 golden cases registered");
                bool ok = FreeBodyCase.Golden();
                ok &= PoweredFlightCase.Golden();
                return ok ? 0 : 1;
            }
            if (args.Length == 1 && args[0] == "--bench")
            {
                Console.WriteLine("flightbench: 14 bench cases registered; " + Power.Describe());
                bool ok = FreeBodyCase.Bench();
                ok &= MassRebuildCase.Bench();
                ok &= PoweredFlightCase.Bench();
                ok &= LoggedStepCase.Bench();
                ok &= ContactProbeCase.Bench();
                ok &= ContactsCase.Bench();
                ok &= CanopyStepCase.Bench();
                ok &= PosadkaStepCase.Bench();
                ok &= PosadkaStepCase.BenchMap();
                ok &= PosadkaStepCase.BenchCut();
                ok &= AirframeCase.Bench();
                ok &= HousesStepCase.Bench();
                ok &= HousesWindowCase.Bench();
                ok &= FarmlandLineCase.Bench(WindLevel.Severe);
                if (!Power.OnAc) Console.WriteLine("flightbench: not on AC power, so these numbers are not evidence (PLT-07)");
                return ok ? 0 : 1;
            }
            if (args.Length == 2 && args[0] == "--bench" && args[1] == HousesWindowCase.Name)
            {
                Console.WriteLine("flightbench: " + HousesWindowCase.Name + " alone; " + Power.Describe());
                bool ok = HousesWindowCase.Bench();
                if (!Power.OnAc) Console.WriteLine("flightbench: not on AC power, so these numbers are not evidence (PLT-07)");
                return ok ? 0 : 1;
            }
            if (args.Length == 2 && args[0] == "--bench" && args[1] == HousesStepCase.Name)
            {
                Console.WriteLine("flightbench: " + HousesStepCase.Name + " alone; " + Power.Describe());
                bool ok = HousesStepCase.Bench();
                if (!Power.OnAc) Console.WriteLine("flightbench: not on AC power, so these numbers are not evidence (PLT-07)");
                return ok ? 0 : 1;
            }
            if (args.Length >= 2 && args.Length <= 3 && args[0] == "--bench" && args[1] == FarmlandLineCase.Name)
            {
                WindLevel level = WindLevel.Severe;
                if (args.Length == 3 && !Enum.TryParse(args[2], true, out level))
                {
                    Console.Error.WriteLine("usage: flightbench --bench " + FarmlandLineCase.Name + " [calm | windy | severe]");
                    return 2;
                }
                Console.WriteLine("flightbench: " + FarmlandLineCase.Name + " alone; " + Power.Describe());
                bool ok = FarmlandLineCase.Bench(level);
                if (!Power.OnAc) Console.WriteLine("flightbench: not on AC power, so these numbers are not evidence (PLT-07)");
                return ok ? 0 : 1;
            }
            if (args.Length == 3 && args[0] == "--bench" && args[1] == HeavyStepCase.Name && args[2] == "--no-cell")
            {
                Console.WriteLine("flightbench: " + HeavyStepCase.Name + " --no-cell alone; " + Power.Describe());
                bool ok = HeavyStepCase.Run(cells: false);
                if (!Power.OnAc) Console.WriteLine("flightbench: not on AC power, so these numbers are not evidence (PLT-07)");
                return ok ? 0 : 1;
            }
            if (args.Length == 2 && args[0] == "--bench" && args[1] == HeavyStepCase.Name)
            {
                Console.WriteLine("flightbench: " + HeavyStepCase.Name + " alone; " + Power.Describe());
                bool ok = HeavyStepCase.Run();
                if (!Power.OnAc) Console.WriteLine("flightbench: not on AC power, so these numbers are not evidence (PLT-07)");
                return ok ? 0 : 1;
            }
            if (args.Length == 2 && args[0] == "--bench" && args[1] == BuildCase.Name)
            {
                Console.WriteLine("flightbench: " + BuildCase.Name + " alone; " + Power.Describe());
                bool ok = BuildCase.Bench();
                if (!Power.OnAc) Console.WriteLine("flightbench: not on AC power, so these numbers are not evidence (PLT-07)");
                return ok ? 0 : 1;
            }
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--turns")
            {
                WindLevel level = WindLevel.Windy;
                if (args.Length == 2 && !Enum.TryParse(args[1], true, out level))
                {
                    Console.Error.WriteLine("usage: flightbench --turns [calm | windy | severe]");
                    return 2;
                }
                bool ok = TurnsCase.Run(level);
                if (!Power.OnAc) Console.WriteLine("flightbench: not on AC power, so these numbers are not evidence (PLT-07)");
                return ok ? 0 : 1;
            }
            if (args.Length == 1 && args[0] == "--scenarios")
            {
                Console.WriteLine("flightbench: the aero and wind scenarios (p6-flight-core 1.5)");
                return ScenariosCase.Run() ? 0 : 1;
            }
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--shake")
            {
                int first = 1;
                if (args.Length == 1 || int.TryParse(args[1], out first) && first >= 1)
                {
                    Console.WriteLine("flightbench: the throttle-punch shake's distribution and PHY-10's claims (p7b-airframe)");
                    return ShakeCase.Run(first) ? 0 : 1;
                }
            }
            if (args.Length == 1 && args[0] == "--contacts")
            {
                Console.WriteLine("flightbench: the ground-contact scenarios on the stub (p6-flight-core 1.6) and the test range (1.6b)");
                return ContactsCase.Run() ? 0 : 1;
            }
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--slopes")
            {
                Console.WriteLine("flightbench: the legs, a crash and a prop strike on slopes of 0–38° and at the farmland's ledge (w3-farmland-ground 2.2)");
                return SlopesCase.Run(args.Length == 2 ? args[1] : null) ? 0 : 1;
            }
            if (args.Length == 1 && args[0] == "--landing")
            {
                Console.WriteLine("flightbench: landing stability against rigid-body mechanics (p6-flight-core 1.6c, D-067)");
                return LandingCase.Run() ? 0 : 1;
            }
            if (args.Length >= 1 && args.Length <= 3 && args[0] == "--factory")
            {
                int seeds = 20000, first = 1;
                if ((args.Length < 2 || int.TryParse(args[1], out seeds) && seeds >= 10) && (args.Length < 3 || int.TryParse(args[2], out first) && first >= 1))
                {
                    Console.WriteLine("flightbench: the factory imbalance's baseline shake (p7f-damage 1.2), " + seeds + " seeds' hovers");
                    return FactoryCase.Run(seeds, first) ? 0 : 1;
                }
            }
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--floor")
            {
                double seconds = 180;
                if (args.Length < 2 || double.TryParse(args[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out seconds) && seconds >= 10)
                {
                    Console.WriteLine("flightbench: full throttle under a timber floor (w20-hunter-track design 11), " + seconds + " s");
                    return FloorCase.Run(seconds) ? 0 : 1;
                }
            }
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--damage")
            {
                int seeds = 8;
                if (args.Length < 2 || int.TryParse(args[1], out seeds) && seeds >= 1)
                {
                    Console.WriteLine("flightbench: blade strikes on H01_D's wall, the damage harness's first cells (p7f-damage 1.3), " + seeds + " seeds a cell");
                    return DamageCase.Run(seeds) ? 0 : 1;
                }
            }
            if (args.Length == 4 && args[0] == "--strike-one" && double.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double strikeSpeed)
                && ulong.TryParse(args[3], out ulong strikeSeed))
                return StrikeRateCase.One(args[1], strikeSpeed, strikeSeed) ? 0 : 1;
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--strike-rates")
            {
                int rateSeeds = 5;
                if (args.Length == 1 || int.TryParse(args[1], out rateSeeds) && rateSeeds > 0)
                {
                    Console.WriteLine($"flightbench: strikes a pilot expects to break a blade, at the pilot's setup (w27-prop-damage), {rateSeeds} seeds a cell");
                    return StrikeRateCase.Run(rateSeeds) ? 0 : 1;
                }
            }
            if (args.Length >= 1 && args[0] == "--blade-break" && BreakCase.Parse(args, out int breakSeeds, out double breakSeconds))
            {
                Console.WriteLine($"flightbench: a blade broken in flight at the pilot's setup (w27-prop-damage), {breakSeeds} seeds a cell");
                return BreakCase.Run(breakSeeds, breakSeconds) ? 0 : 1;
            }
            if (args.Length >= 2 && args[0] == "--grind" && args[1] == "tip-in"
                && GrindCase.Parse(Array.FindAll(args[1..], a => a != "--no-groove"), out int tipSeeds, out double tipSeconds, out string tipCsv, 3))
            {
                Console.WriteLine($"flightbench: a turning prop fed into the ground (w27-pilot-flight 1.6d), {tipSeeds} seeds a cell");
                return GrindCase.TipIn(tipSeeds, tipSeconds, tipCsv, Array.IndexOf(args, "--no-groove") < 0) ? 0 : 1;
            }
            if (args.Length >= 1 && args[0] == "--grind" && GrindCase.Parse(args, out int grindSeeds, out double grindSeconds, out string grindCsv))
            {
                Console.WriteLine($"flightbench: props grinding the ground at the pilot's setup (w27-prop-damage), {grindSeeds} seeds a cell");
                return GrindCase.Run(grindSeeds, grindSeconds, grindCsv) ? 0 : 1;
            }
            if (args.Length >= 4 && args.Length <= 6 && args[0] == "--grind-one" && double.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double oneStick)
                && ulong.TryParse(args[3], out ulong oneSeed))
            {
                double oneSeconds = 30;
                RainLevel oneRain = RainLevel.Sunny;
                if ((args.Length < 5 || double.TryParse(args[4], NumberStyles.Float, CultureInfo.InvariantCulture, out oneSeconds))
                    && (args.Length < 6 || Enum.TryParse(args[5], out oneRain)))
                    return GrindCase.One(args[1], oneStick, oneSeed, oneSeconds, oneRain) ? 0 : 1;
            }
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--legs")
            {
                int seeds = 40;
                if (args.Length < 2 || int.TryParse(args[1], out seeds) && seeds >= 1)
                {
                    Console.WriteLine("flightbench: the legs' outcomes over touchdown speed, roll and drift (p7g-legs 1.4), " + seeds + " seeds a cell");
                    return LegsCase.Run(seeds) ? 0 : 1;
                }
            }
            if (args.Length >= 3 && args.Length <= 4 && args[0] == "--ground" && args[args.Length - 2] == "--shaft"
                && double.TryParse(args[args.Length - 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double shaft))
            {
                // w17-four-legs 1.3: --ground [seeds] --shaft <r_s>, the tips' shaft friction ratio at a value of its band.
                int seeds = 10;
                if (args.Length == 3 || int.TryParse(args[1], out seeds) && seeds >= 2)
                {
                    Console.WriteLine("flightbench: the liftoff harness and Village's ground rows (w9-village-physics 2.9, p7a-ground design 13), " + seeds + " seeds a cell");
                    return GroundCase.Run(seeds, false, shaft) ? 0 : 1;
                }
            }
            if (args.Length >= 1 && args.Length <= 3 && args[0] == "--ground")
            {
                int seeds = 10;
                bool nominal = args[args.Length - 1] == "--nominal-legs";
                int counted = nominal ? args.Length - 1 : args.Length;
                if (counted == 1 || counted == 2 && int.TryParse(args[1], out seeds) && seeds >= 2)
                {
                    Console.WriteLine("flightbench: the liftoff harness and Village's ground rows (w9-village-physics 2.9, p7a-ground design 13), " + seeds + " seeds a cell");
                    return GroundCase.Run(seeds, nominal) ? 0 : 1;
                }
            }
            if (args.Length >= 1 && args[0] == "--sweep")
                return SweepCase.Run(args);
            if (args.Length >= 1 && args[0] == "--wind-harness")
                return WindHarnessCase.Run(args);
            if (args.Length == 1 && args[0] == "--loop")
            {
                Console.WriteLine("flightbench: the rate loop's map (w26-pid-wobble 1.1, reference-notes/loop-margins.md)");
                return LoopCase.Run() ? 0 : 1;
            }
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--wobble")
            {
                int seeds = 200;
                if (args.Length == 1 || int.TryParse(args[1], out seeds) && seeds >= 5)
                {
                    Console.WriteLine("flightbench: the PID wobble's, the propwash's and the damaged prop's scenarios (w26-pid-wobble 1.4)");
                    return WobbleCase.Run(seeds) ? 0 : 1;
                }
            }
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--loopchoice")
            {
                int seeds = 200;
                if (args.Length == 1 || int.TryParse(args[1], out seeds) && seeds >= 5)
                {
                    Console.WriteLine("flightbench: which PID set flies, the three sets on the same seeds (w26-pid-wobble 1.6a, D-TBD-2)");
                    bool ok = LoopChoiceCase.Run(seeds);
                    if (!Power.OnAc) Console.WriteLine("flightbench: not on AC power, so these numbers are not evidence (PLT-07)");
                    return ok ? 0 : 1;
                }
            }
            if (args.Length >= 1 && args.Length <= 3 && args[0] == "--contact-cost")
            {
                double seconds = 10;
                int rounds = 3;
                if ((args.Length < 2 || double.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) && seconds > 0)
                    && (args.Length < 3 || int.TryParse(args[2], out rounds) && rounds > 0))
                {
                    Console.WriteLine("flightbench: the contact step's remedy's cost on steps that touch (w26-contact-step 1.15, D-163)");
                    bool ok = ContactCostCase.Run(seconds, rounds);
                    if (!Power.OnAc) Console.WriteLine("flightbench: not on AC power, so these numbers are not evidence (PLT-07)");
                    return ok ? 0 : 1;
                }
            }
            if (args.Length == 1 && args[0] == "--contact-modes")
            {
                Console.WriteLine("flightbench: the contact's modes against the 1 ms step (w26-contact-step 1.1, design §2, D-153)");
                return ContactModesCase.Run() ? 0 : 1;
            }
            if (args.Length == 1 && args[0] == "--rate-tracking")
            {
                Console.WriteLine("flightbench: how the drone tracks its controller's setpoint (reference-notes/rate-tracking.md)");
                return RateTrackingCase.Run() ? 0 : 1;
            }
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--tether")
            {
                int seeds = 20;
                if (args.Length == 1 || int.TryParse(args[1], out seeds) && seeds >= 1)
                {
                    Console.WriteLine("flightbench: the fiber's acceptance harness, the pilot's four causes (p7d-tether 1.11)");
                    return TetherCase.Run(seeds) ? 0 : 1;
                }
            }
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--cuts")
            {
                int seeds = 20;
                if (args.Length == 1 || int.TryParse(args[1], out seeds) && seeds >= 1)
                {
                    Console.WriteLine("flightbench: the pilot's cut targets (p7d-tether 1.11i)");
                    return CutsCase.Run(seeds) ? 0 : 1;
                }
            }
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--gusts")
            {
                int seeds = 4;
                if (args.Length == 1 || int.TryParse(args[1], out seeds) && seeds >= 1)
                {
                    Console.WriteLine("flightbench: the drone's response to gusts on the pilot's flight (w27, P53; GustScenario)");
                    return GustsCase.Run(seeds) ? 0 : 1;
                }
            }
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--storm")
            {
                int seeds = 200;
                if (args.Length == 1 || int.TryParse(args[1], out seeds) && seeds >= 1)
                {
                    Console.WriteLine("flightbench: the Severe thunderstorm's wind against the pilot's bounds and the records (w23-storm-and-rain 1.2)");
                    return StormCase.Run(seeds) ? 0 : 1;
                }
            }
            if (args.Length >= 1 && args.Length <= 3 && args[0] == "--restarts")
            {
                int restarts = 30, n = args.Length;
                bool leaps = !(n > 1 && args[n - 1] == "--no-leaps");
                if (!leaps) n--;
                if (n == 1 || n == 2 && int.TryParse(args[1], out restarts) && restarts >= 1)
                {
                    Console.WriteLine("flightbench: what R does, again and again: the start at rest (w24-flight-fixes 1.1)");
                    return RestartCase.Run(restarts, leaps) ? 0 : 1;
                }
            }
            if (args.Length == 1 && args[0] == "--pitch-back")
            {
                Console.WriteLine("flightbench: the climb after a pitch-back at a fixed throttle (D-087)");
                return PitchBackCase.Run() ? 0 : 1;
            }
            if (args.Length >= 2 && args[0] == "--rate-log")
                return RateTrackingCase.RunLogs(args[1..]) ? 0 : 1;
            if (args.Length == 1 && args[0] == "--liftoff-yaw")
            {
                Console.WriteLine("flightbench: the pilot's settings file flown: the curves, the lift-off and the rate steps (docs/reviews/w27-liftoff-yaw.md)");
                return LiftoffYawCase.Run() ? 0 : 1;
            }
            if (args.Length >= 2 && args[0] == "--liftoff-log")
                return LiftoffYawCase.RunLogs(args[1..]) ? 0 : 1;
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "--abrasion" && (args.Length == 1 || int.TryParse(args[1], out _)))
            {
                Console.WriteLine("flightbench: the line under a drone standing on its legs at a held throttle (docs/reviews/w27-tether-abrasion.md)");
                return AbrasionCase.Run(args.Length == 2 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 8) ? 0 : 1;
            }
            if (args.Length >= 2 && args.Length <= 3 && args[0] == "--abrasion" && args[1] == "trace")
                return AbrasionCase.Trace(args.Length == 3 ? args[2] : null) ? 0 : 1;
            if (args.Length >= 2 && args[0] == "--replay-step")
            {
                double from = 0, to = double.MaxValue;
                bool good = true, phases = false;
                for (int i = 2; i < args.Length && good; i++)
                    if (args[i] == "--phases") phases = true;
                    else if (args[i] == "--from" && i + 1 < args.Length) good = double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out from);
                    else if (args[i] == "--to" && i + 1 < args.Length) good = double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out to);
                    else good = false;
                if (good)
                    return ReplayStepCase.Run(args[1], from, to, phases) ? 0 : 1;
            }
            if (args.Length == 1 && args[0] == "--lens")
            {
                Console.WriteLine("flightbench: the lens's water in flown rain flights, and after the rain stops (w23-storm-and-rain 1.1)");
                return LensCase.Run() ? 0 : 1;
            }
            if (args.Length >= 2 && args.Length <= 3 && args[0] == "--lens-log")
            {
                double every = 5;
                if (args.Length == 2 || double.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out every) && every >= 0.1)
                {
                    Console.WriteLine("flightbench: the lens's water on a recorded flight, replayed bit for bit (w23-storm-and-rain 1.1)");
                    return LensCase.RunLog(args[1], every) ? 0 : 1;
                }
            }
            if (args.Length >= 1 && args[0] == "--probe")
            {
                var piece = ContactProbeCase.Break.None;
                if (args.Length == 1 || args.Length == 3 && args[1] == "--break" && Enum.TryParse(args[2], true, out piece))
                    return ContactProbeCase.Run(piece) ? 0 : 1;
            }
            if (args.Length == 2 && args[0] == "--aero-validation")
                return AeroValidation.Run(args[1]);
            Console.Error.WriteLine("usage: flightbench --golden | --bench [houses-line-step | houses-window-step | heavy-step | farmland-line-step [calm | windy | severe]] | --turns [calm | windy | severe] | --scenarios | --shake [first seed] | --contacts | --slopes | --landing | --factory [seeds] [first seed] | --damage [seeds] | --grind [seeds] [--seconds s] [--csv dir] | --grind tip-in [seeds] [--seconds s] [--csv dir] [--no-groove] | --grind-one <surface> <stick> <seed> [seconds] [rain] | --blade-break [seeds] [--seconds s] | --strike-rates [seeds] | --strike-one <target> <speed> <seed> | --floor [seconds] | --legs [seeds] | --probe [--break latch|margin|refresh|spheres|disc] | --wind-harness <level> [...] | --rate-tracking | --liftoff-yaw | --liftoff-log <log>... | --abrasion [seeds] | --abrasion trace [csv] | --loop | --wobble [seeds] | --loopchoice [seeds] | --contact-modes | --contact-cost [seconds] [rounds] | --pitch-back | --tether [seeds] | --cuts [seeds] | --gusts [seeds] | --storm [seeds] | --restarts [N] [--no-leaps] | --rate-log <log>... | --replay-step <log> [--from S] [--to S] [--phases] | --lens | --lens-log <log> [seconds a row] | --sweep <map> <points> <seed> [...] | --aero-validation <module> | --list | --data | all");
            return 2;
        }
    }
}
