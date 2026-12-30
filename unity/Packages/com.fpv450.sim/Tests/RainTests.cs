using System;
using System.Collections.Generic;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // p7c-wind 1.7 (design 7, PHY-17, D-021): rain is a level of its own. "Rain without wind" (wind-turbulence spec), the
    // rain's draws in their classes, the film's bound, and a Sunny flight without rain.
    public class RainTests
    {
        [Test]
        public void RainWithoutWindKeepsCalmsWindAndItsDragFormula()
        {
            RainScenario.Result r = RainScenario.Fly(RepositoryDrone.Spec());
            FlightCore core = r.Core;

            // The rain's draws, named, in Severe rain's class, and the wind's draws Calm's, as in the Sunny flight.
            var rain = new List<ParameterDraw>();
            var wind = new List<string>();
            foreach (ParameterDraw d in core.Random.Draws)
                if (d.Stream.StartsWith("rain.", StringComparison.Ordinal)) rain.Add(d);
                else wind.Add(d.Stream + " " + d.Parameter + " " + d.Value.ToString("R"));
            var dryWind = new List<string>();
            foreach (ParameterDraw d in r.Sunny.Random.Draws) dryWind.Add(d.Stream + " " + d.Parameter + " " + d.Value.ToString("R"));
            Assert.That(wind, Is.EqualTo(dryWind), "the wind's draws are Calm's, as without rain");
            Assert.That(rain.Count, Is.EqualTo(2));
            Assert.That(rain[0].Parameter, Is.EqualTo("rain.rate_mm_h"));
            Assert.That(rain[0].Lo, Is.EqualTo(10));
            Assert.That(rain[0].Hi, Is.EqualTo(50));
            Assert.That(rain[1].Parameter, Is.EqualTo("rain.film_thickness_m"));
            Assert.That(core.Rain.RateMmPerHour, Is.InRange(10.0, 50.0));
            Assert.That(core.Wind.MeanSpeed, Is.EqualTo(r.Sunny.Wind.MeanSpeed));

            // The signals: live, the rate the draw, the air at the camera the trace's.
            Assert.That((r.LastSignals.Live & FeedSignalSet.RainRate) != 0 && (r.LastSignals.Live & FeedSignalSet.AirVelocityAtCamera) != 0);
            Assert.That(r.LastSignals.RainRateMmPerHour, Is.EqualTo(core.Rain.RateMmPerHour));
            Assert.That(r.LastSignals.AirVelocityAtCamera.Length(), Is.GreaterThan(0));
            Assert.That(r.LoggedMismatches, Is.EqualTo(0), "the record carries the rain's force, film and the camera's air");

            // The drag by its labelled formula, within 1 % (it is the same arithmetic, so far closer).
            Assert.That(r.WorstDragError, Is.LessThan(0.01));
            // Its size: at rest in still air, the drops' momentum flux ρ_w·R·V on the top silhouettes (body and coil),
            // straight down, within 1 %.
            FlightSetup still = GoldenFlights.PoweredSetup(RepositoryDrone.Spec());
            still.Wind = WindSetup.Of(WindLevel.Still);
            still.Rain = RainLevel.SevereThunderstorm;
            still.StartFlying = false; // at rest, as the hand has it
            var atRest = new FlightCore(still);
            atRest.Advance(new StickSample());
            DronePart coil = still.Mass.Part(still.Aero.CoilPart);
            // The coil's cylinder seen from above (since model 64 the canister's, tilted 15°: L·D·cos + π/4·D²·sin).
            double rate = atRest.Rain.RateMmPerHour, top = still.Aero.BodyArea.Y + Aero.CoilFlux(new Double3(0, 1, 0), coil);
            double hover = 1000 * rate / 3.6e6 * RainScenario.FormulaFall(rate) * top;
            Assert.That(-atRest.Trace.RainForce.Y, Is.EqualTo(hover).Within(0.01 * hover), "at rest, ρ_w·R·V on the top");
            Assert.That(Math.Abs(atRest.Trace.RainForce.X) + Math.Abs(atRest.Trace.RainForce.Z), Is.LessThan(1e-12 * hover));
        }

        [Test]
        public void TheFilmFillsToItsBoundAndWeighs()
        {
            RainScenario.Result r = RainScenario.Fly(RepositoryDrone.Spec(), 20000);
            RainField rain = r.Core.Rain;
            Assert.That(rain.FilmCapacity, Is.EqualTo(1000 * rain.FilmThickness * rain.WettedArea).Within(1e-12));
            Assert.That(r.FilmMass, Is.GreaterThan(0));
            Assert.That(r.FilmMass, Is.LessThanOrEqualTo(rain.FilmCapacity));
            // The flight's dive meets the floor at 20 m/s at 18.4 s, where its legs part and their pieces drop (p7g-legs 1.3): the
            // dry build is the start's less what dropped.
            double dropped = 0;
            for (int i = 0; i < Contact.LoosePieces.Slots; i++)
                if (r.Core.Loose != null && r.Core.Loose.Active(i)) dropped += r.Core.Loose.Body(i).Mass;
            Assert.That(r.Core.Body.Mass - (r.DryMass - dropped), Is.EqualTo(r.FilmMass).Within(1e-12), "the film is the body's");
            Assert.That(r.Core.Trace.FilmMass, Is.EqualTo(r.FilmMass));
        }

        [Test]
        public void ASunnyFlightOpensNoRain()
        {
            // A Sunny flight opens no rain stream and logs no rain. (Model 8's pins over its 1392 bytes, which a Sunny flight
            // flew bit for bit, went at the merge with unity/main: GoldenFlightTests.InStillAirTheGoldenFlightsAreModel15s
            // flies the Sunny goldens as main's, which has no rain.)
            DroneSpec spec = RepositoryDrone.Spec();
            var core = new FlightCore(GoldenFlights.PoweredSetup(spec));
            Assert.That(core.Rain, Is.Null);
            foreach (string s in core.Random.Opened) Assert.That(s, Does.Not.StartWith("rain."));
            core.GetSignals(out FeedSignals sig);
            Assert.That(sig.RainRateMmPerHour, Is.EqualTo(0));
        }

        [Test]
        public void TheRainGoldenHolds()
        {
            ulong hash = GoldenFlights.FlyPowered(RepositoryDrone.Spec(), out FlightCore core, wind: WindSetup.Of(WindLevel.Calm),
                rain: RainLevel.SevereThunderstorm, layout: GoldenFlights.GrooveLayout);
            Assert.That(hash, Is.EqualTo(GoldenFlights.RainPoweredHash), "the pinned golden (a re-record is audited and raises the model version)");
            Assert.That(core.Rain.FilmMass, Is.GreaterThan(0));
        }

        [Test]
        public void RainLevelsAreTheirClasses()
        {
            Assert.That(RainPreset.Of(RainLevel.Rain).RateLo, Is.EqualTo(2.5));
            Assert.That(RainPreset.Of(RainLevel.Rain).RateHi, Is.EqualTo(10));
            Assert.That(RainPreset.Of(RainLevel.SevereThunderstorm).RateLo, Is.EqualTo(10));
            Assert.That(RainPreset.Of(RainLevel.SevereThunderstorm).RateHi, Is.EqualTo(50));
            Assert.That(RainPreset.Named(RainLevel.Sunny), Is.Empty);
            Assert.That(() => RainPreset.Of(RainLevel.Sunny), Throws.ArgumentException);
            // Rain needs the airframe's silhouettes.
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = GoldenFlights.PoweredSetup(spec);
            setup.Aero = null;
            setup.Rain = RainLevel.Rain;
            Assert.That(() => new FlightCore(setup), Throws.ArgumentException);
        }
    }
}
