using System.Text;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;

namespace Fpv450.App
{
    /// <summary>
    /// The smoke test's leg flights (p7g-legs 1.5, AppFlow's -smokelegs): on the legs at the map's start, disarmed, each on a
    /// seed of its own, landing at Down m/s rolled RollDeg right side down so a leg is left in a state the player draws, then
    /// shot in the FPV and chase views. A level landing on the range's soil leaves no visible set at model 50 (at most 0.17° on
    /// seeds 1–6, and 0.02 m/s faster parts every leg); a rolled one takes the right side's legs first, and by the seed, the
    /// speed and the roll a leg is set, breaks or leaves its clamp. LegShotsTests flies each case on the test range, from the
    /// houses' start; the smoke test flies them on the farmland, from the village's.
    /// </summary>
    public static class LegShots
    {
        public sealed class Case
        {
            public string Name;
            public ulong Seed;
            public double Down, RollDeg; // the landing's speed at the start, m/s, and its roll
            public double ShotS; // the flight's time at the shot, s
            public int Leg; // the corner shown (Corners order)
            public LegFlags Flags; // its leg's state holds these at the shot
            public CornerState Corner; // and its corner is drawn so
            public double SetDeg; // its set at least, °
        }

        /// <summary>The flights, found by sweeps of seeds 1–4 at model 50: landings of 1–3 m/s rolled 0–20°, rises of 0.5–5 m/s.
        /// Model 57 moved the missing leg's: seed 1 at 5 m/s now breaks front right on the fall back, so the half has nothing to
        /// hang from. A sweep of seeds 1–24 at 4–5.75 m/s keeps the pulled-out leg and its folded half to rest on seed 11 at
        /// 4.25 m/s (and seeds 15, 17, 21 and 24 at 4.75); the other rises that pull it out hold it only in the air.
        /// Model 64 (the skid's frame, the canister) moved three, each held from 2.5 s to 3.5 s: the 2 m/s rolled landing now
        /// breaks legs, and seed 5 at 1.75 m/s rolled 10° sets rear right 3.5° (front right 2.5°, the other two intact in
        /// shape); seed 11 at 4.25 breaks every leg, and seed 13 at 4.5 m/s pulls rear right out with its half folded from a
        /// bent front right; seed 2 at 4 m/s no longer breaks front left, at 3.5 m/s it does (rear and front right break too).
        /// The line's models moved two: from model 70 seed 13 at 4.5 m/s breaks every leg and rear right's half goes with its
        /// tube, and from model 79 seed 2 at 3.5 m/s leaves front left's skid gone. A sweep of seeds 1–24 at 2–6 m/s, then
        /// 0.05 m/s around the held ones, keeps seed 14's rear right pulled out with its half folded from a bent front right
        /// from 5.70 to 5.80 m/s, and seed 2's front left broken and hanging (rear and front right broken too) from 1.90 to
        /// 2.05 m/s, each held from 2.5 s to 3.5 s.
        /// Model 99 with the legs drawn (w15-player-physics 1.1) moved all four; a sweep of seeds 1–24 (landings of 0.75–2.5 m/s
        /// rolled 5–20°, rises within 1 m/s of each case's and 3–8 m/s for the missing leg), each held from 2.5 s to 3.5 s: seed 5
        /// at 1.25 m/s rolled 15° sets rear right 5.6° (front right 3.8°, the other two intact); seed 3 at 2.75 m/s breaks rear
        /// right and leaves its half hanging, the rest intact; no rise leaves a pulled-out leg's half folded any more (the hanging
        /// half bears on the ground, 2.6b), so the missing leg is seed 1 at 4.5 m/s, rear right out and its half hanging unfolded
        /// from front right (at 4.75 too), the rest intact; and seed 6 at 2 m/s leaves front left broken and hanging (rear and
        /// front right broken too).
        /// The four separate legs (model 106) have no skid, so no half hangs: the rises, whose steel bar hooked rear right's skid,
        /// went, and the hanging leg's shot with them. The three landings are model 131's, each held from 2.5 s to 3.5 s on the test
        /// range and on the farmland: seed 15 at 1.2 m/s rolled 13.5° sets front left 4.3° (6.5° on the farmland), the right side's
        /// legs off (12.5–14.5° at 1.2 m/s, 1.15–1.35 m/s at 13.5°); seed 5 at 1.25 m/s rolled 25° breaks rear right (22–28° at
        /// 1.0–1.5 m/s); seed 2 at 1.25 m/s rolled 12° takes rear right off whole (12–13° at 1.0–1.5 m/s). Seed 3 at 1.25 m/s
        /// rolled 12.5° sets front left on the range alone: on the farmland that leg comes off.</summary>
        public static readonly Case[] Cases =
        {
            new Case { Name = "bent", Seed = 15, Down = 1.2, RollDeg = 13.5, ShotS = 2.5, Leg = 3, Flags = LegFlags.Set, Corner = CornerState.None, SetDeg = 3 },
            new Case { Name = "broken", Seed = 5, Down = 1.25, RollDeg = 25, ShotS = 2.5, Leg = 0, Flags = LegFlags.Broken, Corner = CornerState.Stub },
            new Case { Name = "missing", Seed = 2, Down = 1.25, RollDeg = 12, ShotS = 2.5, Leg = 0, Flags = LegFlags.Detached, Corner = CornerState.TubeGone },
        };

        /// <summary>Whether the pose shows the case's leg in its state.</summary>
        public static bool Shows(Case c, in PoseFrame pose)
        {
            var flags = (LegFlags)(byte)(pose.LegState >> (8 * c.Leg));
            return (flags & c.Flags) == c.Flags && LegPlacement.Corner(pose, c.Leg) == c.Corner && Degrees(pose.LegSet[c.Leg]) >= c.SetDeg;
        }

        /// <summary>Each leg's state, corner and set in a pose.</summary>
        public static string Describe(in PoseFrame pose)
        {
            var b = new StringBuilder();
            for (int c = 0; c < LegDamage.Legs; c++)
                b.Append(c > 0 ? "; " : "").Append(LegDamage.Names[c]).Append(' ').Append((LegFlags)(byte)(pose.LegState >> (8 * c)))
                    .Append(" / ").Append(LegPlacement.Corner(pose, c)).Append(' ').Append(Degrees(pose.LegSet[c]).ToString("0.00")).Append('°');
            return b.ToString();
        }

        static double Degrees(Double3 set) => set.Length() * 180 / System.Math.PI;

        /// <summary>The case's start: the rolled landing.</summary>
        public static void Apply(Case c, FlightSetup s)
        {
            // Rolled right side down by RollDeg about the body's forward axis, its lowest foot 2 mm over the ground.
            DetMath.SinCos(c.RollDeg * System.Math.PI / 360, out double sin, out double cos);
            s.StartAttitude = s.StartAttitude * new Quat(0, 0, -sin, cos);
            s.StartPosition = s.StartPosition + new Double3(0, 0.002 + System.Math.Abs(s.Contacts.Legs.Foot[0].X) * 2 * sin * cos, 0);
            s.StartVelocity = new Double3(0, -c.Down, 0);
        }
    }
}
