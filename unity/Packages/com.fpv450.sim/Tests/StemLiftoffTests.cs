using System;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// w9-village-physics 2.12's addendum (design.md "## 2.12", "Addendum"): a liftoff from inside standing straw, on the range's
    /// S04 patch and in Village's densest tall cell, dry, in Rain and in Severe rain, flown by the liftoff harness's own flight
    /// (LiftoffScenarios.Fly, a vertical touch and a glide); and the step's guard that a state that is not finite fails in the step
    /// it appears, naming the part.
    /// </summary>
    public class StemLiftoffTests
    {
        static readonly RainLevel[] Weathers = { RainLevel.Sunny, RainLevel.Rain, RainLevel.SevereThunderstorm };

        static void Liftoffs(string name, Func<FlightWorld> open, Func<FlightWorld, Double3> foot)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            foreach (RainLevel rain in Weathers)
                for (ulong seed = 1; seed <= 2; seed++)
                {
                    FlightWorld world = open();
                    Double3 at = foot(world);
                    LiftoffScenarios.Liftoff r = LiftoffScenarios.Fly(spec, world, at, 0.478, rain, seed, seed % 2 == 0);
                    TestContext.Out.WriteLine($"{name}, {rain}, seed {seed} ({(seed % 2 == 0 ? "glide" : "vertical")}): off at {r.Off:F3} s, throttle {r.OffThrottle:F3}; "
                        + $"sink {Max(r.Sink) * 1000:F2} mm; lone {(r.Lone >= 0 ? LegDamage.Names[r.Lone] : "--")} {r.LoneHold * 1000:F0} ms; pull {r.Pull:F1} N; "
                        + $"crashes {r.Crashes}, tunnels {r.Tunnels}");
                    Assert.That(double.IsNaN(r.Off), Is.False, $"{name}, {rain}, seed {seed}: the drone lifts off");
                    Assert.That(r.Crashes, Is.EqualTo(0));
                    Assert.That(r.Tunnels, Is.EqualTo(0));
                }
        }

        static double Max(double[] a) => Math.Max(Math.Max(a[0], a[1]), Math.Max(a[2], a[3]));

        // The range's S04 patch: its straw mat's pieces stand 0.125 m on a soil box set in a hole in the ground plane, and its
        // stalks stand in the mat. The drone starts with its skids 2 mm over the highest face under each (LiftoffScenarios.Over).
        // Since 2.6's addendum it starts on one mat piece (SoilScenarios.PatchMat): at the patch's centre the rear-right foot stood
        // 6 cm past a mat piece's edge, over the 0.125 m step to the soil box, its joint support on the edge. Armed at idle, that
        // support creeps off the straw's edge, the corner drops into the step (about 27° about the other diagonal, past the soft
        // legs' 14.4° roll tip) and the drone rolls onto its side, its downhill legs kinking: a landing half on a step, which the
        // physics never promised to lift off from (2.6's addendum: at the centre Rain seed 1 was off at 0.580 s on the legs' old
        // crack and is never off on the corrected legs; on a rest balanced on one diagonal which way it goes is not robust).
        [Test]
        public void ALiftoffFromTheRangesStrawIsFlown()
        {
            Liftoffs("S04 patch", () => new FlightWorld(SoilScenarios.Range()), w => SoilScenarios.PatchMat(w));
        }

        // w26-contact-step 1.17: at rest on the S04 mat (the straw liftoff's own idle rest, the Severe storm, seed 1, vertical) the legs
        // carry the drone's weight along them and no more: the mean of their four axial loads over the rest's last half second within
        // 5 % of m·g (the idle rotors' thrust takes the rest). A part inside a straw tile presses the face it came in by, so a tube in
        // the straw its tip bears takes no pair and a tip keeps its tile's top (ContactSpec.LayerFace). Known-wrong: model 115's nearest
        // face, where the tubes were pushed down on the overlapping tiles' bottom faces, a tip past a tile's middle lost its top to a
        // bottom face and was pulled down, the legs carried up to 126.5 N, a socket came off at 0.57 s and the drone lay on that corner.
        [Test]
        public void AtRestOnTheStrawTheLegsCarryTheDronesWeight()
        {
            (double legs, double weight, double low, double high) = StrawRest(true);
            (double wrong, double wrongWeight, double wrongLow, double wrongHigh) = StrawRest(false);
            TestContext.Out.WriteLine($"at rest on S04's straw: the legs carry {legs:F2} N along them (each step {low:F2}–{high:F2}) for a "
                + $"{weight:F2} N drone; model 115's nearest face {wrong:F2} N ({wrongLow:F2}–{wrongHigh:F2}) for {wrongWeight:F2} N");
            Assert.That(legs, Is.EqualTo(weight).Within(5).Percent, "the legs carry the drone's weight");
            Assert.That(Math.Abs(wrong - wrongWeight), Is.GreaterThan(0.05 * wrongWeight), "known-wrong: model 115's nearest face misses it");
        }

        // The straw liftoff's idle rest (2 s armed): the mean of the legs' four axial loads over its last 0.5 s, the mean weight m·g
        // there, and the least and most of the sum in a step.
        static (double Legs, double Weight, double Low, double High) StrawRest(bool layerFace)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            var world = new FlightWorld(SoilScenarios.Range());
            double legs = 0, weight = 0, low = double.PositiveInfinity, high = double.NegativeInfinity;
            int steps = 0;
            LiftoffScenarios.Fly(spec, world, SoilScenarios.PatchMat(world), 0.478, RainLevel.SevereThunderstorm, 1, false,
                edit: s => s.Contacts.LayerFace = layerFace, observe: core =>
                {
                    long k = core.State.Step;
                    if (k <= 1500 || k > 2000) return;
                    double sum = 0;
                    for (int c = 0; c < 4; c++) sum += core.Trace.LegLoad[c];
                    legs += sum;
                    weight += core.Body.Mass * -FlightCore.Gravity.Y;
                    low = Math.Min(low, sum);
                    high = Math.Max(high, sum);
                    steps++;
                });
            return (legs / steps, weight / steps, low, high);
        }

        // Village's densest tall cell: the field's stems stand round the legs and under the discs as the rotors spin up.
        [Test]
        public void ALiftoffFromVillagesTallStemsIsFlown()
        {
            Liftoffs("Village's densest tall cell", () => new FlightWorld(SlopeScenarios.Farmland()), _ =>
                new Double3(StemScenarios.Dense.X, StemScenarios.Ground(StemScenarios.Dense), StemScenarios.Dense.Z));
        }

        // The defect's first link: a start over the S04 patch's hole read the ground as −∞ and put the body there. The core now
        // refuses a start that is not finite, naming the field.
        [Test]
        public void AStartThatIsNotFiniteIsRefused()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            var world = new FlightWorld(SoilScenarios.Range());
            FlightSetup setup = SoilScenarios.Setup(spec, world, SoilScenarios.PatchCentre(world), RainLevel.Rain, 1);
            setup.StartPosition = new Double3(0, double.NegativeInfinity, 0);
            var e = Assert.Throws<ArgumentException>(() => new FlightCore(setup));
            TestContext.Out.WriteLine(e.Message);
            Assert.That(e.Message, Does.Contain("StartPosition"));
        }

        // The step's guard: a body rate the step cannot carry (1e308 rad/s) overflows in its first step, and the step throws
        // there, naming the quantity and the part that made it, before anything downstream (the rain film's mass) reads it.
        [Test]
        public void AValueThatIsNotFiniteFailsInItsStep()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            var world = new FlightWorld(SoilScenarios.Range());
            FlightSetup setup = SoilScenarios.Setup(spec, world, SoilScenarios.TrackStart(world) + new Double3(0, 2, 0), RainLevel.Rain, 1);
            setup.StartBodyRate = new Double3(1e308, 0, 0);
            var core = new FlightCore(setup);
            var e = Assert.Throws<NonFiniteStateException>(() =>
            {
                for (int k = 0; k < 10; k++) core.Advance(new StickSample { HostUs = core.State.Step * FlightCore.StepUs });
            });
            TestContext.Out.WriteLine(e.Message);
            Assert.That(e.Step, Is.EqualTo(0).Or.EqualTo(1), "in the step it appears");
            Assert.That(e.Part, Is.Not.Empty);
        }
    }
}
