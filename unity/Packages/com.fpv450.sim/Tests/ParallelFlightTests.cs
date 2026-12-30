using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// Flights flown at once in one process are the flights flown alone, bit for bit. A world's runtime objects (a test's floor, its
    /// target, the launch stand) serve one flight at a time: every FlightCore resets them and adds its own as it is built
    /// (IWorldQuery). Flights that shared one loaded map, built on one thread while another stepped, lost their floor for a step,
    /// a blade's pass with it, and flew apart from there (model 139: FloorScenarios' flights six at a time). So each thread
    /// flies its own view of the scenarios' maps (MapWorld.View through RangeScenarios.World, SoilScenarios.Range and
    /// SlopeScenarios.Farmland).
    /// </summary>
    public class ParallelFlightTests
    {
        const int Steps = 1000;

        // The drone armed in the air on the range (StrikeScenarios.Sky), under a timber slab 0.6 m over its origin or under none.
        static FlightCore Under(DroneSpec spec, bool slab)
        {
            Double3 start = StrikeScenarios.Sky;
            ShapeGeometry box = StrikeScenarios.Box("timber", start + new Double3(0, 0.63, 0), new Double3(3, 0.03, 3));
            FlightSetup setup = StrikeScenarios.Setup(spec, start, Quat.Identity, slab ? StrikeScenarios.One(box) : null);
            return new FlightCore(CrosswindScenario.InTheAir(setup));
        }

        // A second at full throttle: every step's record hashed, and the steps on which something touched.
        static ulong Fly(FlightCore core, out int touched)
        {
            var record = new byte[LogFormat.StepSize];
            ulong hash = 0xCBF29CE484222325UL;
            touched = 0;
            for (int k = 0; k < Steps; k++)
            {
                StickSample stick = CrosswindScenario.ArmStick(core, k);
                if (k >= 16) stick.Throttle = 1;
                core.Advance(stick);
                LogFormat.EncodeStep(record, core.State, stick, core.Trace);
                hash = GoldenFlights.Fnv(hash, record, 0, record.Length);
                if (core.Trace.ContactsTouching > 0) touched++;
            }
            return hash;
        }

        // The fault without its race: a flight is built under its slab; another thread builds a flight over the range with no
        // slab; the first then flies. Over one shared map the second's constructor took the first's slab away.
        [Test]
        public void AFlightBuiltOnAnotherThreadLeavesThisOnesSlabInPlace()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            ulong alone = Fly(Under(spec, true), out int touched);
            Assert.That(touched, Is.GreaterThan(100), "at full throttle the drone is pressed to its slab");
            FlightCore core = Under(spec, true);
            var other = new Thread(() => Under(spec, false));
            other.Start();
            other.Join();
            ulong after = Fly(core, out int touchedAfter);
            Assert.That(touchedAfter, Is.EqualTo(touched), "the slab is still there");
            Assert.That(after, Is.EqualTo(alone), "and the flight is the one flown alone, every record");
        }

        // A view is its map with runtime objects of its own: neither sees the other's.
        [Test]
        public void AViewOfAMapHasItsOwnRuntimeObjects()
        {
            MapWorld map = RangeScenarios.World, view = map.View();
            Assert.That(view.ContentHash, Is.EqualTo(map.ContentHash), "the same placed world");
            var box = new[] { StrikeScenarios.Box("timber", StrikeScenarios.Sky, new Double3(1, 1, 1)) };
            map.ResetRuntimeObjects();
            try
            {
                int id = view.AddObject("the view's", box);
                Assert.That(view.Geometry(id, 0, out _), Is.True);
                Assert.That(map.Geometry(id, 0, out _), Is.False, "the map has no runtime object");
                map.AddObject("the map's", box);
                map.AddObject("the map's second", box);
                Assert.That(view.ObjectName(id), Is.EqualTo("the view's"));
                Assert.That(view.ObjectName(id + 1), Is.Null, "nor the view the map's");
                view.ResetRuntimeObjects();
                Assert.That(map.ObjectName(id + 1), Is.EqualTo("the map's second"), "and a reset is each one's own");
            }
            finally
            {
                map.ResetRuntimeObjects();
            }
        }

        // The fault as it was seen: FloorScenarios' flat flights under the floor (the floor a runtime object on the range) four
        // at a time, each seed twice, against the same flights one at a time.
        [Test]
        public void FloorFlightsFlownAtOnceAreTheFlightsFlownAlone()
        {
            ulong[] seeds = { 0x450F, 1, 2, 3 };
            string Floor(ulong seed) => FloorScenarios.UnderTheFloor(RepositoryDrone.Spec(), 0, 3, seed: seed, tilt: 2).Describe();
            string[] alone = seeds.Select(Floor).ToArray();
            var atOnce = new string[2 * seeds.Length];
            Parallel.For(0, atOnce.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => atOnce[i] = Floor(seeds[i % seeds.Length]));
            for (int i = 0; i < atOnce.Length; i++)
                Assert.That(atOnce[i], Is.EqualTo(alone[i % seeds.Length]), "seed " + seeds[i % seeds.Length] + ", flight " + i + " of those flown at once");
        }
    }
}
