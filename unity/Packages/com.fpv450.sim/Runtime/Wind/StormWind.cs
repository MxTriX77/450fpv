using System;
using System.Collections.Generic;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;

namespace Fpv450.Sim.Wind
{
    /// <summary>
    /// The Severe thunderstorm's numbers (w23-storm-and-rain design 2, D-146), each labelled; the log header records them by
    /// name (Named). U is the chosen wind's drawn strength at the reference height (WindField.MeanSpeed), m/s.
    /// </summary>
    public sealed class StormPreset
    {
        /// <summary>The storm's stream: spell k reads its draws 5k to 5k + 4 (the kind, the level, the hold, the ramp into it,
        /// a burst's bearing). Draw 0, which spell 0 never reads (the chain starts in a burst), places the history's second 0
        /// (StartInBurst).</summary>
        public const string Stream = "wind.storm";

        /// <summary>The storm's long-run mean speed over U, m/s (pilot, D-146: "+3ms"), lulls and half-strength spells counted.</summary>
        public double MeanRise = 3;

        /// <summary>The strongest burst over U, m/s (pilot, D-146: "gusts - up to 7m/s"): the storm's slow speed never passes
        /// U + this; the field's turbulence rides on it (design 2.2).</summary>
        public double GustRise = 7;

        /// <summary>The weakest burst over U, m/s (assumed: one storm's surges differ by up to 2 m/s); a burst's rise is uniform
        /// from this to GustRise.</summary>
        public double BurstRiseLeast = 5;

        /// <summary>A half-strength spell's speed over the top (U + GustRise), uniform in these (the pilot's "N/2"; the spread
        /// assumed).</summary>
        public double HalfLo = 0.4, HalfHi = 0.6;

        /// <summary>A lull's speed over the top, uniform from 0 to this (the pilot's "no wind"; the bound assumed: under 1.3 m/s in
        /// Calm, 2.5 m/s in Severe).</summary>
        public double LullMost = 0.15;

        /// <summary>The chance that a burst follows a rest (a lull or a half-strength spell); else the other rest follows
        /// (assumed: 1.5 rests a burst, and the pilot's sequence N, nothing, N/2, N one time in three). After a burst a lull or
        /// a half-strength spell follows with equal chance.</summary>
        public double BurstAfterRest = 2.0 / 3.0;

        /// <summary>A burst and the rests after it, their ramps in, s (assumed: between four surges in 15 min, Skinner et al.
        /// 2014, and a gust front's two convergence maxima 11 min apart, Karan and Knupp).</summary>
        public double Cycle = 480;

        /// <summary>A ramp between two spells, s, log-uniform in these (published range: Lombardo et al. 2014's ramp-ups of
        /// 10–200 s near the surface; the distribution assumed); a half-cosine.</summary>
        public double RampLo = 10, RampHi = 200;

        /// <summary>A hold over its mean: HoldLeast + (1 − HoldLeast)·e, e exponential of mean 1, at most HoldMost (assumed:
        /// cov 0.6, the records' 0.48–0.69).</summary>
        public double HoldLeast = 0.4, HoldMost = 4;

        /// <summary>A burst's bearing off the flight's direction history, degrees, uniform either way (assumed: two bursts in a
        /// row then differ by 26° at the median and under 90° always, the records' 10–60° and 0–90°).</summary>
        public double TurnMostDeg = 45;

        /// <summary>The chain starts this many cycles before its own second 0, in a burst (assumed: the order's memory is a few
        /// spells); StartInBurst draws the history's second 0 among the bursts held by then.</summary>
        public int BurnInCycles = 10;

        /// <summary>D-172 (the pilot: "let's have always on the start"): the history's second 0 falls in a burst's hold, at a point
        /// drawn uniformly over the held time of the chain's bursts whose holds begin by the chain's own second 0 (draw 0), so a
        /// burst is chosen with a chance in proportion to its hold: a uniform moment of the chain's burst holds. The chain after
        /// it is D-146's. False reads the chain from its own second 0 wherever that falls: model 116's storm, about one start in
        /// ten in or near a lull (FlightSetup.StormWithoutBurstStart: the known-wrong and the kept audits' switch).</summary>
        public bool StartInBurst = true;

        /// <summary>The preset by name, as the log header records it.</summary>
        public NamedValue[] Named() => new[]
        {
            new NamedValue("mean_rise_m_s", MeanRise), new NamedValue("gust_rise_m_s", GustRise),
            new NamedValue("burst_rise_least_m_s", BurstRiseLeast),
            new NamedValue("half_lo_over_top", HalfLo), new NamedValue("half_hi_over_top", HalfHi),
            new NamedValue("lull_most_over_top", LullMost), new NamedValue("burst_after_rest", BurstAfterRest),
            new NamedValue("cycle_s", Cycle), new NamedValue("ramp_lo_s", RampLo), new NamedValue("ramp_hi_s", RampHi),
            new NamedValue("hold_least_over_mean", HoldLeast), new NamedValue("hold_most_over_mean", HoldMost),
            new NamedValue("turn_most_deg", TurnMostDeg), new NamedValue("burn_in_cycles", BurnInCycles),
            new NamedValue(StartInBurstName, StartInBurst ? 1 : 0),
        };

        /// <summary>StartInBurst's name in the header: 1 the start in a burst, 0 model 116's read (a log without it flew that).</summary>
        public const string StartInBurstName = "start_in_burst";

        internal void Check()
        {
            if (!(MeanRise >= 0) || !(BurstRiseLeast >= 0 && GustRise >= BurstRiseLeast) || !(HalfLo >= 0 && HalfHi >= HalfLo && HalfHi <= 1)
                || !(LullMost >= 0 && LullMost <= 1) || !(BurstAfterRest > 0 && BurstAfterRest <= 1) || !(Cycle > 0)
                || !(RampLo > 0 && RampHi > RampLo) || !(HoldLeast >= 0 && HoldLeast < 1 && HoldMost > 1)
                || !(TurnMostDeg >= 0 && TurnMostDeg <= 180) || BurnInCycles < 0)
                throw new ArgumentException("the storm preset is out of its bounds");
        }
    }

    /// <summary>A spell's kind: a burst at the storm's strength, a half-strength spell, or a lull to near calm.</summary>
    public enum StormKind : byte { Burst = 0, Half = 1, Lull = 2 }

    /// <summary>One spell of a storm: its kind, the time its ramp starts, the ramp's duration and the time its hold ends (s
    /// from second 0 of the flight's history), the speed it holds (m/s at the reference height) and the bearing it holds off
    /// the flight's direction history (degrees).</summary>
    public readonly struct StormSpell
    {
        public readonly StormKind Kind;
        public readonly double RampStart, Ramp, HoldEnd, Speed, TurnDeg;

        public StormSpell(StormKind kind, double rampStart, double ramp, double holdEnd, double speed, double turnDeg)
        {
            Kind = kind;
            RampStart = rampStart;
            Ramp = ramp;
            HoldEnd = holdEnd;
            Speed = speed;
            TurnDeg = turnDeg;
        }

        /// <summary>The spell's hold, s.</summary>
        public double Hold => HoldEnd - RampStart - Ramp;
    }

    /// <summary>
    /// The Severe thunderstorm's wind over one flight (w23-storm-and-rain design 2, D-146): the storm's slow speed and its
    /// turn at each second of the flight's history, which WindField flies in place of the chosen wind's steady strength.
    /// - **The spells** (design 2.3): a chain of bursts (U + 5 to U + 7 m/s), half-strength spells (0.4–0.6 of the top) and
    ///   lulls (0–0.15 of it), each held and joined to the next by a half-cosine ramp of 10–200 s. After a burst a lull or a
    ///   half follows; after a rest a burst (2 in 3) or the other rest. A burst blows from an offset within ±45° of the
    ///   flight's direction history, turned to during the ramp into it and held through the rests after it.
    /// - **The timing** follows from the pilot's mean: with E_b the mean burst, ρ the mean rest and M = U + MeanRise, a
    ///   burst's share of the time is K/(1 + K), K = (M − ρ)/(E_b − M) (each spell counted with a mean ramp: a ramp's mean
    ///   speed is the mean of its ends), so over a cycle a burst holds share·Cycle − ramp and a rest
    ///   (1 − share)·Cycle·BurstAfterRest − ramp on average.
    /// - **The history:** the chain starts BurnInCycles cycles before its own second 0 in a burst. The history's second 0 is
    ///   ChainSecond, a point in a burst's hold drawn over the bursts held by the chain's second 0 (D-172, StartInBurst), and
    ///   the history is read at each second from the start second for the horizon. Counter-based on the stream wind.storm, so
    ///   it is a pure function of the seed, whatever the start second.
    /// Built at the flight's start; the step reads WindField's own arrays.
    /// </summary>
    public sealed class StormWind
    {
        const double Pi = 3.141592653589793;

        public readonly StormPreset Preset;

        /// <summary>U: the chosen wind's drawn strength the storm stands on, m/s.</summary>
        public readonly double Strength;

        /// <summary>The storm's strongest burst and its long-run mean, m/s at the reference height: U + GustRise, U + MeanRise.</summary>
        public readonly double Top, Mean;

        /// <summary>A burst's share of the time, a ramp's mean duration, and a burst's and a rest's mean hold, s (derived).</summary>
        public readonly double BurstShare, MeanRamp, BurstHold, RestHold;

        /// <summary>The spells that reach into the history, in order.</summary>
        public readonly StormSpell[] Spells;

        /// <summary>The chain's own time at the history's second 0, s (derived from the seed): a point in a burst's hold
        /// (StartInBurst), or 0 (model 116's read).</summary>
        public readonly double ChainSecond;

        readonly double[] _speed, _turn;

        /// <summary>The storm of a flight whose chosen wind drew `strength`, read from `startSecond` for `horizon` seconds; its
        /// stream opened on `random` (at the flight's start).</summary>
        public StormWind(StormPreset preset, FlightRandom random, double strength, int startSecond, int horizon)
        {
            if (preset == null) throw new ArgumentNullException(nameof(preset));
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (!(strength > 0) || startSecond < 0 || horizon < 1) throw new ArgumentException("the storm needs a strength, a start second and a horizon");
            preset.Check();
            Preset = preset;
            Strength = strength;
            Top = strength + preset.GustRise;
            Mean = strength + preset.MeanRise;
            double burst = strength + 0.5 * (preset.BurstRiseLeast + preset.GustRise);
            double rest = Top * 0.5 * (0.5 * (preset.HalfLo + preset.HalfHi) + 0.5 * preset.LullMost);
            double k = (Mean - rest) / (burst - Mean);
            BurstShare = k / (1 + k);
            MeanRamp = (preset.RampHi - preset.RampLo) / DetMath.Log(preset.RampHi / preset.RampLo);
            BurstHold = BurstShare * preset.Cycle - MeanRamp;
            RestHold = (1 - BurstShare) * preset.Cycle * preset.BurstAfterRest - MeanRamp;
            if (!(burst > Mean) || !(Mean > rest) || !(BurstHold > 0) || !(RestHold > 0))
                throw new ArgumentException("the storm's bounds leave no time for its bursts or its rests at this strength");
            _speed = new double[horizon + 1];
            _turn = new double[horizon + 1];
            Spells = Build(random.Open(StormPreset.Stream), startSecond, out ChainSecond);
        }

        /// <summary>The seconds the history holds (the horizon and one).</summary>
        public int Seconds => _speed.Length;

        /// <summary>The storm's slow speed at second i of the flight, m/s at the reference height; past the horizon its last.</summary>
        public double SpeedAt(int second) => _speed[second < 0 ? 0 : second >= _speed.Length ? _speed.Length - 1 : second];

        /// <summary>The storm's bearing off the flight's direction history at second i of the flight, degrees.</summary>
        public double TurnDegAt(int second) => _turn[second < 0 ? 0 : second >= _turn.Length ? _turn.Length - 1 : second];

        // The chain in its own time from its start (design 2.3), held through its second 0; the history's second 0 placed in it
        // (`origin`, D-172); the history read at each second from `start`, the chain grown as the read needs; the spells that
        // reach into the history, in the history's time. With StartInBurst off the origin is 0 and every number is model 116's.
        StormSpell[] Build(SeedStream stream, int start, out double origin)
        {
            StormPreset p = Preset;
            double logRamp = DetMath.Log(p.RampHi / p.RampLo), holdCap = (p.HoldMost - p.HoldLeast) / (1 - p.HoldLeast);
            var chain = new List<StormSpell>();
            double first = -p.BurnInCycles * p.Cycle;
            chain.Add(new StormSpell(StormKind.Burst, first, 0, first + Hold(BurstHold, WindField.Unit(stream, 2), holdCap),
                Strength + p.BurstRiseLeast + (p.GustRise - p.BurstRiseLeast) * WindField.Unit(stream, 1), p.TurnMostDeg * (2 * WindField.Unit(stream, 4) - 1)));
            while (chain[chain.Count - 1].HoldEnd <= 0) chain.Add(Next(stream, chain, logRamp, holdCap));
            origin = p.StartInBurst ? BurstPoint(chain, WindField.Unit(stream, 0)) : 0;
            int k = 0;
            for (int i = 0; i < _speed.Length; i++)
            {
                double now = origin + (start + i);
                while (now >= chain[k].HoldEnd)
                    if (++k == chain.Count) chain.Add(Next(stream, chain, logRamp, holdCap));
                StormSpell spell = chain[k];
                double s = spell.Ramp > 0 ? (now - spell.RampStart) / spell.Ramp : 1;
                if (s >= 1)
                {
                    _speed[i] = spell.Speed;
                    _turn[i] = spell.TurnDeg;
                    continue;
                }
                StormSpell before = chain[k - 1];
                s = 0.5 * (1 - DetMath.Cos(Pi * s));
                _speed[i] = before.Speed + (spell.Speed - before.Speed) * s;
                _turn[i] = before.TurnDeg + (spell.TurnDeg - before.TurnDeg) * s;
            }
            var spells = new List<StormSpell>();
            double from = origin + start, to = origin + (start + _speed.Length - 1);
            foreach (StormSpell c in chain)
                if (c.HoldEnd > from && c.RampStart <= to)
                    spells.Add(new StormSpell(c.Kind, c.RampStart - origin, c.Ramp, c.HoldEnd - origin, c.Speed, c.TurnDeg));
            return spells.ToArray();
        }

        // The chain's next spell after its last (design 2.3): spell k from its draws 5k to 5k + 4. After a burst a lull or a half;
        // after a rest a burst (BurstAfterRest) or the other rest. A rest holds the burst's bearing.
        StormSpell Next(SeedStream stream, List<StormSpell> chain, double logRamp, double holdCap)
        {
            StormPreset p = Preset;
            StormSpell last = chain[chain.Count - 1];
            ulong d = 5 * (ulong)chain.Count;
            double u = WindField.Unit(stream, d), x = WindField.Unit(stream, d + 1);
            StormKind kind = last.Kind == StormKind.Burst ? (u < 0.5 ? StormKind.Lull : StormKind.Half)
                : u < p.BurstAfterRest ? StormKind.Burst : last.Kind == StormKind.Lull ? StormKind.Half : StormKind.Lull;
            double ramp = p.RampLo * DetMath.Exp(WindField.Unit(stream, d + 3) * logRamp), level, turn = last.TurnDeg;
            if (kind == StormKind.Burst)
            {
                level = Strength + p.BurstRiseLeast + (p.GustRise - p.BurstRiseLeast) * x;
                turn = p.TurnMostDeg * (2 * WindField.Unit(stream, d + 4) - 1);
            }
            else level = Top * (kind == StormKind.Half ? p.HalfLo + (p.HalfHi - p.HalfLo) * x : p.LullMost * x);
            double holdEnd = last.HoldEnd + ramp + Hold(kind == StormKind.Burst ? BurstHold : RestHold, WindField.Unit(stream, d + 2), holdCap);
            return new StormSpell(kind, last.HoldEnd, ramp, holdEnd, level, turn);
        }

        // D-172: the chain's time at the history's second 0, from the uniform draw u: a point uniform over the held time of the
        // bursts whose holds begin by the chain's own second 0 (spell 0 always among them), so a burst is chosen in proportion
        // to its hold.
        static double BurstPoint(List<StormSpell> chain, double u)
        {
            double held = 0;
            foreach (StormSpell s in chain)
                if (s.Kind == StormKind.Burst && s.RampStart + s.Ramp <= 0) held += s.Hold;
            double x = u * held;
            StormSpell chosen = chain[0];
            foreach (StormSpell s in chain)
            {
                if (s.Kind != StormKind.Burst || !(s.RampStart + s.Ramp <= 0)) continue;
                chosen = s;
                if (x < s.Hold) break;
                x -= s.Hold;
            }
            return chosen.RampStart + chosen.Ramp + DetMath.Min(x, chosen.Hold);
        }

        // A hold of the given mean from the uniform draw u: mean·(HoldLeast + (1 − HoldLeast)·e), e exponential of mean 1, at
        // most cap (so the hold is at most HoldMost means).
        double Hold(double mean, double u, double cap) =>
            mean * (Preset.HoldLeast + (1 - Preset.HoldLeast) * DetMath.Min(-DetMath.Log(1 - u), cap));
    }
}
