using System;
using System.Collections.Generic;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// The parts' cells (r2-step-speed 2.50; PropStrikes' PartStems): a grid over the parts' masses, so that a stem's link asks
    /// only the masses of its own cells. It is an index and no more. Each flight here is flown with it and without it
    /// (PropStrikes.PartCells off: every mass asked, as before), and two things are held:
    /// - every step is the same bit for bit;
    /// - without it, no mass a link's bounds met was missing from the cells' answer for that link (PropStrikes.PartCellMisses),
    ///   which is the cells' whole claim, checked at every ask and not only where a missed mass would have moved a bit.
    /// </summary>
    public sealed class PartStemCellTests
    {
        /// <summary>The flat weeds cell PartStemTests' skims fly over.</summary>
        static readonly XZ Weeds = new XZ(823.00, 34.60);

        sealed class Flown
        {
            public readonly List<ulong> Steps = new List<ulong>(16384);
            public int Held, Active, Pushed;
            public long Misses;
            readonly byte[] _record = new byte[LogFormat.StepSize];

            // A step flown: its hash (its whole log record less the sticks, the five groups' pushes, the stems cached and active).
            public void Add(FlightCore core)
            {
                LogFormat.EncodeStep(_record, core.State, default, core.Trace);
                ulong hash = GoldenFlights.Fnv(0xCBF29CE484222325UL, _record, 0, _record.Length);
                bool pushed = false;
                for (int g = 0; g < core.Strikes.PartLast.Length; g++)
                {
                    PropStrikes.PartRecord p = core.Strikes.PartLast[g];
                    hash = Mix(Mix(hash, p.Force), p.Leaves);
                    hash = unchecked((hash ^ (ulong)p.Stems) * 0x100000001B3UL);
                    pushed |= p.Stems > 0;
                }
                hash = unchecked((hash ^ (ulong)core.Strikes.PartCached) * 0x100000001B3UL);
                hash = unchecked((hash ^ (ulong)core.Strikes.PartActive) * 0x100000001B3UL);
                Steps.Add(hash);
                if (core.Strikes.PartCellsHeld) Held++;
                if (core.Strikes.PartActive > 0) Active++;
                if (pushed) Pushed++;
                Misses = core.Strikes.PartCellMisses;
            }

            static ulong Mix(ulong hash, Double3 v)
            {
                hash = unchecked((hash ^ (ulong)BitConverter.DoubleToInt64Bits(v.X)) * 0x100000001B3UL);
                hash = unchecked((hash ^ (ulong)BitConverter.DoubleToInt64Bits(v.Y)) * 0x100000001B3UL);
                return unchecked((hash ^ (ulong)BitConverter.DoubleToInt64Bits(v.Z)) * 0x100000001B3UL);
            }
        }

        // PartStemTests' skim, with the cells on or off from its first step: the drone level, its skids' bottoms height m over the
        // weeds cell's ground, along +z at speed m/s from 2 m short of the cell to 2 m past it.
        static Flown Skim(double speed, double height, bool cells)
        {
            double stand = SoilScenarios.Standing(RepositoryDrone.Spec());
            var start = new XZ(Weeds.X, Weeds.Z - 2 - 0.5 * speed * speed / 3);
            double y = StemScenarios.Ground(start) + height + stand;
            FlightCore core = StemScenarios.Start(new Double3(start.X, y, start.Z), false, null, out _, parts: true, velocity: new Double3(0, 0, speed));
            core.Strikes.PartCells = cells;
            var pilot = new SimPilot(core.Controller, new Double3(start.X, y, start.Z))
            {
                HoldVelocity = true, TargetVelocity = new Double3(0, 0, speed), ThrottleGain = 0.5, ThrottleDamping = 0.3,
            };
            if (!double.IsNaN(core.StartThrottle)) pilot.ThrottleBase = core.StartThrottle; // as PartStemTests' skim
            var flown = new Flown();
            double trim = 0;
            int steps = 16 + (int)((4 + 0.5 * speed * speed / 3) / speed / FlightCore.Dt);
            for (int k = 0; k < steps; k++)
            {
                ref readonly FlightState s = ref core.State;
                StickSample stick = CrosswindScenario.ArmStick(core, k);
                if (k >= 16)
                {
                    double ground = StemScenarios.Ground(new XZ(s.Position.X, s.Position.Z)), over = s.Position.Y - stand - ground;
                    trim += 5 * (height - over) * FlightCore.Dt;
                    pilot.Target = new Double3(start.X, ground + stand + height + trim, pilot.Target.Z);
                    stick = pilot.Sticks(core, s.Step * FlightCore.StepUs);
                }
                core.Advance(stick);
                flown.Add(core);
            }
            return flown;
        }

        // StemScenarios' landing in the densest tall cell from 1.2 m (PartStemTests' replayed one): the skids come down on the
        // stems' feet, where a part's push near a stem's base swings its tip far, into other cells. The switch is set after the
        // first step, which is flown 1.2 m up.
        static Flown Landing(bool cells)
        {
            var flown = new Flown();
            StemScenarios.Landing(parts: true, from: 1.2, stepped: core =>
            {
                core.Strikes.PartCells = cells;
                flown.Add(core);
            });
            return flown;
        }

        // Ploughing the weeds (the skids 0.3 m up: the body in the stems), skimming their tops (0.75 m) and landing on tall stems.
        [TestCase("plough", 2.0)]
        [TestCase("plough", 5.0)]
        [TestCase("skim", 5.0)]
        [TestCase("landing", 0.0)]
        public void WithTheCellsOrWithoutEveryStepIsTheSameBits(string flight, double speed)
        {
            Flown with = flight == "landing" ? Landing(true) : Skim(speed, flight == "plough" ? 0.3 : 0.75, true);
            Flown without = flight == "landing" ? Landing(false) : Skim(speed, flight == "plough" ? 0.3 : 0.75, false);
            int first = -1;
            for (int k = 0; k < with.Steps.Count && k < without.Steps.Count && first < 0; k++)
                if (with.Steps[k] != without.Steps[k]) first = k + 1;
            TestContext.Out.WriteLine($"{flight} at {speed} m/s: {with.Steps.Count} steps with the cells (held in {with.Held}, stems active in {with.Active}, "
                + $"pushing a part in {with.Pushed}); {without.Steps.Count} with every mass asked (held in {without.Held}, active in {without.Active}, "
                + $"pushing in {without.Pushed}): {without.Misses} masses met that the cells left out");
            Clauses.All(c =>
            {
                c.That(without.Steps.Count, Is.EqualTo(with.Steps.Count), "the steps flown");
                c.That(first, Is.EqualTo(-1), "the first step whose bits differ");
                c.That(without.Misses, Is.EqualTo(0), "the masses a link met that the cells left out");
                c.That(with.Held, Is.GreaterThanOrEqualTo(with.Active), "the cells hold the masses wherever a stem is active");
                c.That(without.Held, Is.EqualTo(with.Held), "and the same steps with the switch off, where they are checked");
                c.That(with.Pushed, Is.GreaterThan(100), "stems push the parts on the way");
            });
        }
    }
}
