using System;
using System.Collections.Generic;
using System.IO;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// The parts' stems' cache holds every stem its parts can meet before its next rebuild (r2-step-speed 2.56, design 18;
    /// ContactSpec.StemsHeld, header entry 57). What it holds changes a result in one way only, by not holding a stem the parts meet;
    /// so while it holds them all, where and when it was rebuilt changes no bit. Each flight here is flown as built, then with its
    /// cache rebuilt every step, at half the refresh, taken 1, 4 and 16 steps after the pose it was built for, and made 0.05 and
    /// 0.3 m wider and lower:
    /// - r2-step-speed 2.13's flights through the stems;
    /// - constructed ones that model 133's cache misses, where the switch off must differ (the known-wrong): a stem's top within its
    ///   half thickness under the lowest part, a lodged stem leaning toward a far corner of the parts (level, rolled and pitched),
    ///   a field laid flat by a storm with a tumbling drone in it, and the farmland's densest cell, which holds more than its 4,096.
    /// </summary>
    public sealed class StemsHeldTests
    {
        /// <summary>The flat weeds cell PartStemTests' skims fly over; the farmland's densest cell of all (its stems from the ground up).</summary>
        static readonly XZ Weeds = new XZ(823.00, 34.60), Densest = new XZ(869.63, 151.86);

        /// <summary>How a flight's cache is made: the rule (held: 2.56's; else model 133's) and the comparison's terms.</summary>
        sealed class How
        {
            public string Name;
            public bool Held = true;
            public double Refresh = PropStrikes.StemCacheRefresh, Wider;
            public int Late;

            public void Set(FlightCore core)
            {
                core.Strikes.PartCacheRefresh = Refresh;
                core.Strikes.PartCacheWider = Wider;
                core.Strikes.PartCacheLate = Late;
            }
        }

        static readonly How Built = new How { Name = "as built" }, Before = new How { Name = "model 133's", Held = false };

        static readonly How[] Moved =
        {
            new How { Name = "every step", Refresh = -1 },
            new How { Name = "half the refresh", Refresh = 0.5 * PropStrikes.StemCacheRefresh },
            new How { Name = "1 step late", Refresh = 0.5 * PropStrikes.StemCacheRefresh, Late = 1 },
            new How { Name = "4 steps late", Refresh = 0.5 * PropStrikes.StemCacheRefresh, Late = 4 },
            new How { Name = "16 steps late", Refresh = 0.5 * PropStrikes.StemCacheRefresh, Late = 16 },
            new How { Name = "0.05 m wider", Wider = 0.05 },
            new How { Name = "0.3 m wider", Wider = 0.3 },
        };

        sealed class Flown
        {
            public readonly List<ulong> Steps = new List<ulong>(16384);
            public readonly List<int> Active = new List<int>(16384);
            public int Pushed, Cached;
            public double Reach;
            public bool Full;
            public FlightCore Core;
            readonly byte[] _record = new byte[LogFormat.StepSize];

            // A step flown: its hash (its whole log record less the sticks, the five groups' pushes, the stems active).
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
                hash = unchecked((hash ^ (ulong)core.Strikes.PartActive) * 0x100000001B3UL);
                Steps.Add(hash);
                Active.Add(core.Strikes.PartActive);
                if (pushed) Pushed++;
                Cached = Math.Max(Cached, core.Strikes.PartCached);
                Reach = Math.Max(Reach, core.Strikes.PartCacheReach);
                Full |= core.Strikes.PartCacheFull;
                Core = core;
            }

            static ulong Mix(ulong hash, Double3 v)
            {
                hash = unchecked((hash ^ (ulong)BitConverter.DoubleToInt64Bits(v.X)) * 0x100000001B3UL);
                hash = unchecked((hash ^ (ulong)BitConverter.DoubleToInt64Bits(v.Y)) * 0x100000001B3UL);
                return unchecked((hash ^ (ulong)BitConverter.DoubleToInt64Bits(v.Z)) * 0x100000001B3UL);
            }
        }

        // The first step whose bits differ (1 the first), or −1.
        static int Differ(Flown a, Flown b)
        {
            for (int k = 0; k < a.Steps.Count && k < b.Steps.Count; k++)
                if (a.Steps[k] != b.Steps[k]) return k + 1;
            return a.Steps.Count == b.Steps.Count ? -1 : Math.Min(a.Steps.Count, b.Steps.Count) + 1;
        }

        // A flight as built and with its cache moved every way: the same bits at every step, and the cache never full.
        static Flown MovedAsBuilt(string name, Func<How, Flown> fly)
        {
            Flown built = fly(Built);
            var differ = new int[Moved.Length];
            bool full = built.Full;
            for (int m = 0; m < Moved.Length; m++)
            {
                Flown moved = fly(Moved[m]);
                differ[m] = Differ(built, moved);
                full |= moved.Full;
            }
            TestContext.Out.WriteLine($"{name}: {built.Steps.Count} steps, stems pushing a part in {built.Pushed}, cached at most {built.Cached} within {built.Reach:F4} m; the first step to differ: "
                + string.Join(", ", Array.ConvertAll(Moved, m => m.Name + " " + differ[Array.IndexOf(Moved, m)])));
            Clauses.All(c =>
            {
                for (int m = 0; m < Moved.Length; m++) c.That(differ[m], Is.EqualTo(-1), name + ": the first step that differs with the cache " + Moved[m].Name);
                c.That(full, Is.False, name + ": the cache was full");
            });
            return built;
        }

        // ---- 2.13's flights ---------------------------------------------------------------------------------------------

        // Level over the ground at speed m/s along +z, the skids' bottoms height m up, from 2 m short of the cell to 2 m past it.
        static Flown Skim(double speed, double height, XZ cell, How how)
        {
            double stand = SoilScenarios.Standing(RepositoryDrone.Spec());
            var start = new XZ(cell.X, cell.Z - 2 - 0.5 * speed * speed / 3);
            double y = StemScenarios.Ground(start) + height + stand;
            FlightCore core = StemScenarios.Start(new Double3(start.X, y, start.Z), false, null, out _, parts: true, velocity: new Double3(0, 0, speed),
                edit: s => s.Contacts.StemsHeld = how.Held);
            how.Set(core);
            var pilot = new SimPilot(core.Controller, new Double3(start.X, y, start.Z))
            {
                HoldVelocity = true, TargetVelocity = new Double3(0, 0, speed), ThrottleGain = 0.5, ThrottleDamping = 0.3,
            };
            if (!double.IsNaN(core.StartThrottle)) pilot.ThrottleBase = core.StartThrottle;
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

        // Out and back through the dense cell with the skids low.
        static Flown Shuffle(double height, double speed, double seconds, How how)
        {
            var start = new XZ(StemScenarios.Dense.X, StemScenarios.Dense.Z - 0.8);
            double y = StemScenarios.Ground(start) + height - StemScenarios.HubOverOrigin;
            FlightCore core = StemScenarios.Start(new Double3(start.X, y, start.Z), false, null, out _, parts: true, edit: s => s.Contacts.StemsHeld = how.Held);
            how.Set(core);
            var pilot = new SimPilot(core.Controller, new Double3(start.X, y, start.Z));
            if (!double.IsNaN(core.StartThrottle)) pilot.ThrottleBase = core.StartThrottle;
            var flown = new Flown();
            int steps = (int)(seconds / FlightCore.Dt);
            for (int k = 0; k < 16 + 1500 + steps; k++)
            {
                ref readonly FlightState s = ref core.State;
                StickSample stick = CrosswindScenario.ArmStick(core, k);
                if (k >= 16)
                {
                    if (k >= 1516)
                    {
                        pilot.HoldVelocity = true;
                        int phase = (k - 1516) * 4 / steps;
                        pilot.TargetVelocity = new Double3(phase == 1 || phase == 2 ? 0.3 * speed : 0, 0, phase % 2 == 0 ? speed : -speed);
                    }
                    double over = s.Position.Y + StemScenarios.HubOverOrigin - StemScenarios.Ground(new XZ(s.Position.X, s.Position.Z));
                    pilot.Target = new Double3(pilot.Target.X, pilot.Target.Y + 2 * (height - over) * FlightCore.Dt, pilot.Target.Z);
                    stick = pilot.Sticks(core, s.Step * FlightCore.StepUs);
                }
                core.Advance(stick);
                flown.Add(core);
            }
            return flown;
        }

        static Flown Fly(string flight, How how)
        {
            var flown = new Flown();
            void Stepped(FlightCore core)
            {
                how.Set(core);
                flown.Add(core);
            }
            void Edit(FlightSetup s) => s.Contacts.StemsHeld = how.Held;
            switch (flight)
            {
                case "plough at 2 m/s": return Skim(2, 0.3, Weeds, how);
                case "plough at 5 m/s": return Skim(5, 0.3, Weeds, how);
                case "skim at 5 m/s": return Skim(5, 0.75, Weeds, how);
                case "dense plough at 2 m/s": return Skim(2, 0.3, StemScenarios.Dense, how);
                case "dense plough at 5 m/s": return Skim(5, 0.3, StemScenarios.Dense, how);
                case "over the dense cell at 6 m/s": return Skim(6, 1.7, StemScenarios.Dense, how);
                case "landing": StemScenarios.Landing(parts: true, from: 1.2, stepped: Stepped, edit: Edit); return flown;
                case "landing forward": StemScenarios.Landing(forward: 0.5, parts: true, from: 1.2, stepped: Stepped, edit: Edit); return flown;
                case "approach": StemScenarios.Approach(parts: true, stepped: Stepped, edit: Edit); return flown;
                case "creep": StemScenarios.Creep(height: 0.4, speed: 0.3, seconds: 6, parts: true, stepped: Stepped, edit: Edit); return flown;
                case "shuffle": return Shuffle(0.31, 0.5, 8, how);
                case "slow shuffle": return Shuffle(0.30, 0.15, 12, how);
                default: throw new ArgumentException(flight);
            }
        }

        [Timeout(1200000)] // Unity's own limit is 180 s
        [TestCase("plough at 2 m/s")]
        [TestCase("plough at 5 m/s")]
        [TestCase("skim at 5 m/s")]
        [TestCase("dense plough at 2 m/s")]
        [TestCase("dense plough at 5 m/s")]
        [TestCase("over the dense cell at 6 m/s")]
        [TestCase("landing")]
        [TestCase("landing forward")]
        [TestCase("approach")]
        [TestCase("creep")]
        [TestCase("shuffle")]
        [TestCase("slow shuffle")]
        public void WhereAndWhenItWasRebuiltChangesNoBit(string flight)
        {
            Flown built = MovedAsBuilt(flight, how => Fly(flight, how));
            Flown before = Fly(flight, Before);
            TestContext.Out.WriteLine($"model 133's cache: at most {before.Cached}; the first step to differ {Differ(built, before)}");
            Assert.That(Differ(built, before), Is.EqualTo(-1), "none of these flights met a stem model 133's cache did not hold");
        }

        // ---- constructed cases --------------------------------------------------------------------------------------------

        /// <summary>A constructed case: a drone let go (never armed, its props at rest) at a pose, and the stems lodged before it comes.</summary>
        sealed class Case
        {
            public DroneSpec Drone = RepositoryDrone.Spec();
            public Func<IWorldQuery> World;
            public Double3 At, Velocity, Spin;
            public Quat Attitude = Quat.Identity;
            public int Steps = 200;

            /// <summary>The lean (rad, along x and z) stem (base, tip, length) is lodged at, or null for none; with it the cache of the first step
            /// is made ListWider wider, so that the stems are in it to be lodged.</summary>
            public Func<Double3, Double3, double, XZ?> Lodge;
            public double ListWider = 0.2;

            public FlightCore Start(bool held)
            {
                FlightSetup setup = SoilScenarios.Setup(Drone, new FlightWorld(World()), At);
                setup.StartVelocity = Velocity;
                setup.StartBodyRate = Spin;
                setup.StartAttitude = Attitude;
                setup.Contacts.PartStems = true;
                setup.Contacts.StemsHeld = held;
                return new FlightCore(setup);
            }

            public static void Fall(FlightCore core) => core.Advance(new StickSample { HostUs = core.State.Step * FlightCore.StepUs });

            // Flown how: the stems lodged after the first step, the cache rebuilt at the second, and the steps from there kept.
            public Flown Fly(How how)
            {
                FlightCore core = Start(how.Held);
                if (Lodge != null)
                {
                    core.Strikes.PartCacheWider = ListWider;
                    Fall(core);
                    Assert.That(core.Strikes.PartCacheFull, Is.False, "the stems to lodge fit either cache");
                    for (int k = 0; k < core.Strikes.PartCached; k++)
                    {
                        core.Strikes.PartStem(k, out Double3 b, out Double3 tip, out double length, out _);
                        XZ? lean = Lodge(b, tip, length);
                        if (lean.HasValue) core.Strikes.LodgeStem(k, lean.Value.X, lean.Value.Z, core.State.Step);
                    }
                    core.Strikes.PartCacheWider = how.Wider;
                    core.Strikes.PartCacheRefresh = -1;
                    Fall(core);
                }
                how.Set(core);
                var flown = new Flown();
                for (int k = 0; k < Steps; k++)
                {
                    Fall(core);
                    flown.Add(core);
                }
                return flown;
            }
        }

        // The case's purity, and the known-wrong's difference.
        static void MissedBefore(string name, Case c)
        {
            Flown built = MovedAsBuilt(name, c.Fly), before = c.Fly(Before);
            int first = Differ(built, before), fewer = 0;
            for (int k = 0; k < built.Active.Count; k++)
                if (before.Active[k] < built.Active[k]) fewer++;
            TestContext.Out.WriteLine($"{name}, model 133's cache: at most {before.Cached}{(before.Full ? " (full)" : "")}; the first step to differ {first}"
                + (first > 0 ? $": {built.Active[first - 1]} stems on the parts, {before.Active[first - 1]} with model 133's cache, fewer in {fewer} of the {built.Active.Count} steps" : ""));
            Assert.That(first, Is.GreaterThan(0), name + ": model 133's cache must miss a stem here (the known-wrong)");
        }

        // The parts of a drone at rest at a pose about the origin: their lowest point's core and the masses' bounds.
        sealed class Parts
        {
            public Double3 Low;           // the core point of the lowest part, over the body origin
            public double LowY;           // its bottom, over the body origin
            public readonly List<(Double3 lo, Double3 hi)> Masses = new List<(Double3, Double3)>();
            public readonly List<(Double3 a, Double3 b, double r)> Shapes = new List<(Double3, Double3, double)>();

            public Parts(FlightCore core)
            {
                var masses = new SortedDictionary<int, (Double3 lo, Double3 hi)>();
                LowY = double.PositiveInfinity;
                for (int i = 0; i < core.Contacts.ShapeCount; i++)
                {
                    ContactShape sh = core.Contacts.Shape(i);
                    if (core.Contacts.ShapeOff(i) || sh.Role == ContactRole.Disc || sh.Role == ContactRole.Blade && !core.Contacts.Resting(sh.Corner)) continue;
                    Double3 a = core.State.Attitude.Rotate(sh.A), b = core.State.Attitude.Rotate(sh.B);
                    double r = sh.Radius;
                    Shapes.Add((a, b, r));
                    foreach (Double3 p in new[] { a, b })
                    {
                        if (p.Y - r < LowY)
                        {
                            LowY = p.Y - r;
                            Low = p;
                        }
                        Double3 lo = p - new Double3(r, r, r), hi = p + new Double3(r, r, r);
                        if (masses.TryGetValue(sh.Part, out (Double3 lo, Double3 hi) m))
                        {
                            lo = new Double3(Math.Min(lo.X, m.lo.X), Math.Min(lo.Y, m.lo.Y), Math.Min(lo.Z, m.lo.Z));
                            hi = new Double3(Math.Max(hi.X, m.hi.X), Math.Max(hi.Y, m.hi.Y), Math.Max(hi.Z, m.hi.Z));
                        }
                        masses[sh.Part] = (lo, hi);
                    }
                }
                Masses.AddRange(masses.Values);
            }
        }

        static FlightCore Placed(Case c, double wider)
        {
            FlightCore core = c.Start(true);
            core.Strikes.PartCacheWider = wider;
            Case.Fall(core);
            return core;
        }

        // A drawn stem, 5 mm thick and upright, its top 0.3 mm further under a leg's tip than the 0.1 m model 133's cache looked
        // down: the tip falls into the 2.2 mm its half thickness reaches over that, at 1.4 mm a step, before the cache is rebuilt.
        [Test]
        public void ADrawnStemUnderTheLowestPartIsMet()
        {
            var c = new Case { World = () => new ElementWorld(new MicroElement[0]), At = new Double3(0, 2, 0), Steps = 160 };
            var parts = new Parts(Placed(c, 0));
            const double length = 0.6;
            var foot = new Double3(parts.Low.X, 0, parts.Low.Z);
            var stem = new MicroElement
            {
                Id = (9UL << 32) | 1, Kind = MicroKind.Stem, Anchored = true, PointCount = 2, P0 = foot, P1 = foot + new Double3(0, length, 0),
                P2 = foot + new Double3(0, length, 0), Diameter = 0.005, Parent = -1, ParentShape = -1,
            };
            c.World = () => new ElementWorld(new[] { stem });
            c.At = new Double3(0, length + PropStrikes.StemCacheRefresh + 0.0003 - parts.LowY, 0);
            MissedBefore("a drawn stem under the lowest part", c);
        }

        // The same with a stem of the field, in the farmland's densest tall cell, left standing upright by what passed before: of the
        // stems there, the one whose half thickness reaches furthest over what model 133's rule took (its length over its square's
        // highest ground), with the leg's tip that is lowest as it arrives let go right over it.
        [Test]
        public void AFieldStemUnderTheLowestPartIsMet()
        {
            var c = new Case { World = SlopeScenarios.Farmland, At = new Double3(StemScenarios.Dense.X, StemScenarios.Ground(StemScenarios.Dense) + 1.2, StemScenarios.Dense.Z), Steps = 160 };
            FlightCore core = Placed(c, 0.5);
            double most = 0, over = 0;
            Double3 foot = default;
            for (int k = 0; k < core.Strikes.PartCached; k++)
            {
                core.Strikes.PartStem(k, out Double3 b, out _, out double length, out double thickness);
                if (length < 0.6) continue;
                // Its square's ground at its highest (the centre's and its half diagonal's rise), as the cache takes it.
                var g = new GroundSample[1];
                SlopeScenarios.Farmland().SampleGround(new[] { new XZ((Math.Floor(b.X / 0.1) + 0.5) * 0.1, (Math.Floor(b.Z / 0.1) + 0.5) * 0.1) }, g);
                Double3 n = g[0].Normal;
                double high = g[0].Height + Math.Sqrt(n.X * n.X + n.Z * n.Z) / n.Y * 0.05 * Math.Sqrt(2), reach = b.Y + 0.5 * thickness - high;
                if (reach <= most) continue;
                most = reach;
                over = high + length;
                foot = b;
            }
            // The same fall clear of the stems: its lowest point as the cache is built (the second step, once the stem is set upright),
            // and the leg's tip that is lowest once it has come down the refresh.
            c.At = new Double3(foot.X, over + 3, foot.Z);
            FlightCore free = c.Start(true);
            Case.Fall(free);
            Case.Fall(free);
            double from = free.State.Position.Y + new Parts(free).LowY;
            while (free.State.Position.Y + new Parts(free).LowY > from - PropStrikes.StemCacheRefresh) Case.Fall(free);
            Double3 tip = free.State.Position + new Parts(free).Low;
            c.At = c.At + new Double3(foot.X - tip.X, over + PropStrikes.StemCacheRefresh + 0.0001 - from, foot.Z - tip.Z);
            c.Lodge = (b, _, length) => b.X == foot.X && b.Z == foot.Z ? new XZ(0, 0) : (XZ?)null;
            TestContext.Out.WriteLine($"the stem at ({foot.X:F3}, {foot.Z:F3}): its half thickness reaches {most * 1000:F2} mm over model 133's rule");
            MissedBefore("a field stem under the lowest part", c);
        }

        // A stem of the farmland's densest tall cell, lodged toward the drone by whatever passed before, that a far corner of the parts
        // comes to: of the stems there, the one based furthest past model 133's reach when its natural link's bounds come within the
        // scan's reach of a mass's corner, the drone let go 0.09 m short of that at 1.5 m/s. Its lean takes it through a part. The
        // last one turns as it comes, so that its corner reaches further than it did where its cache was built.
        [TestCase("level", 0, 0, 0)]
        [TestCase("rolled 35 deg", 0, 35, 0)]
        [TestCase("pitched 50 deg", 50, 0, 0)]
        [TestCase("yawing 45 deg into it", 0, 0, 45)]
        public void ALodgedStemTowardAFarCornerIsMet(string pose, double pitch, double roll, double yaw)
        {
            const double speed = 1.5, inside = 0.004;
            const int steps = 60; // from the cache's build, the second step, to the corner's
            double half = Math.PI / 360, travel = speed * steps * FlightCore.Dt;
            Quat attitude = (new Quat(0, -Math.Sin(yaw * half), 0, Math.Cos(yaw * half)) * new Quat(Math.Sin(pitch * half), 0, 0, Math.Cos(pitch * half))
                * new Quat(0, 0, Math.Sin(roll * half), Math.Cos(roll * half))).Normalized();
            var c = new Case
            {
                World = SlopeScenarios.Farmland, Attitude = attitude, Steps = 120, At = new Double3(StemScenarios.Dense.X, StemScenarios.Ground(StemScenarios.Dense) + 5, StemScenarios.Dense.Z),
                Spin = new Double3(0, yaw * Math.PI / 180 / (steps * FlightCore.Dt), 0),
            };
            // The same fall clear of the stems, less its way across: how far it moves, and its parts then.
            FlightCore free = c.Start(true);
            for (int k = 0; k < steps + 2; k++) Case.Fall(free);
            var parts = new Parts(free);
            Double3 moved = free.State.Position - c.At;
            c.At = c.At + new Double3(0, -4, 0);
            FlightCore core = Placed(c, 0.5);
            double reach = 0, grow = 0, most = double.NegativeInfinity;
            foreach (ContactShape sh in core.Contacts.Spec.Shapes) reach = Math.Max(reach, Math.Max(sh.A.Length(), sh.B.Length()) + sh.Radius);
            foreach ((Double3 a, Double3 b, double r) in parts.Shapes) grow = Math.Max(grow, r);
            Double3 at = default, stemBase = default;
            XZ stemLean = default, way = default;
            for (int k = 0; k < core.Strikes.PartCached; k++)
            {
                core.Strikes.PartStem(k, out Double3 b, out Double3 tip, out double length, out _);
                if (length < 0.7) continue;
                foreach ((Double3 lo, Double3 hi) in parts.Masses)
                    for (int side = 0; side < 4; side++)
                    {
                        // The tip toward the mass's corner on this side, the base past it.
                        double sx = side % 2 == 0 ? 1 : -1, sz = side / 2 == 0 ? 1 : -1;
                        if (!((b.X - tip.X) * sx > 0 && (b.Z - tip.Z) * sz > 0)) continue;
                        double px = tip.X - (sx > 0 ? hi.X : lo.X) - sx * (grow + 0.01 - inside), pz = tip.Z - (sz > 0 ? hi.Z : lo.Z) - sz * (grow + 0.01 - inside);
                        double dx = b.X - px, dz = b.Z - pz, far = Math.Sqrt(dx * dx + dz * dz);
                        double past = far + travel - (reach + PropStrikes.StemCacheRefresh + length * Math.Sin(PropStrikes.StemNaturalLean));
                        if (past <= most) continue;
                        // The drone with that mass half way up the stem, and the nearest part's point its lean can reach.
                        double py = b.Y + 0.5 * length - 0.5 * (lo.Y + hi.Y), nearest = double.PositiveInfinity;
                        XZ lean = default;
                        foreach ((Double3 pa, Double3 pb, _) in parts.Shapes)
                            for (int u = 0; u <= 4; u++)
                            {
                                Double3 x = pa + (pb - pa) * (0.25 * u) + new Double3(px, py, pz) - b;
                                double r = Math.Sqrt(x.X * x.X + x.Z * x.Z);
                                if (!(x.Y > 0) || x.Length() > 0.95 * length || r >= nearest) continue;
                                nearest = r;
                                lean = new XZ(x.X / r * Math.Atan2(r, x.Y), x.Z / r * Math.Atan2(r, x.Y));
                            }
                        if (double.IsPositiveInfinity(nearest) || py + parts.LowY < StemScenarios.Ground(new XZ(px, pz)) + 0.05) continue;
                        most = past;
                        stemBase = b;
                        stemLean = lean;
                        way = new XZ(dx / far, dz / far);
                        at = new Double3(px, py, pz) - moved - new Double3(way.X, 0, way.Z) * (speed * (steps + 2) * FlightCore.Dt);
                    }
            }
            c.At = at;
            c.Velocity = new Double3(way.X * speed, 0, way.Z * speed);
            c.Lodge = (b, tip, length) => b.X == stemBase.X && b.Z == stemBase.Z ? stemLean : (XZ?)null;
            TestContext.Out.WriteLine($"the stem at ({stemBase.X:F3}, {stemBase.Z:F3}) leaning {Math.Sqrt(stemLean.X * stemLean.X + stemLean.Z * stemLean.Z) * 180 / Math.PI:F0} deg toward the drone: "
                + $"based {most * 1000:F1} mm past model 133's reach as the drone is let go");
            MissedBefore("a lodged stem toward a far corner, " + pose, c);
        }

        // Throw n: the tall cells with every stem of 0.4 m or more about a spot lodged toward it, at 40 to 80 deg by its place (as a drone
        // that worked its way in there left them), and the drone thrown tumbling into it from there.
        static Case Thrown(int n, int pattern = 0)
        {
            var rng = new Random(2560 + n);
            double Pick(double most) => (2 * rng.NextDouble() - 1) * most;
            XZ cell = n % 2 == 0 ? StemScenarios.Dense : Weeds;
            var start = new XZ(cell.X + Pick(0.3), cell.Z + Pick(0.3));
            return new Case
            {
                World = SlopeScenarios.Farmland, At = new Double3(start.X, StemScenarios.Ground(start) + 0.8, start.Z),
                Attitude = new Quat(Pick(1), Pick(1), Pick(1), Pick(1)).Normalized(), Velocity = new Double3(Pick(2), 0, Pick(2)),
                Spin = new Double3(Pick(8), Pick(8), Pick(8)), Steps = 400, ListWider = 0.3,
                Lodge = (b, tip, length) =>
                {
                    double dx = b.X - start.X, dz = b.Z - start.Z;
                    if (length < 0.4 || dx * dx + dz * dz > 0.8 * 0.8) return null;
                    var place = new Random((int)(long)(b.X * 1e4) * 31 + (int)(long)(b.Z * 1e4));
                    double far = Math.Sqrt(dx * dx + dz * dz), lean = Math.PI * (2 + 2 * place.NextDouble()) / 9, way = 2 * Math.PI * place.NextDouble();
                    return pattern == 0 ? new XZ(-dx / far * lean, -dz / far * lean) : new XZ(lean * Math.Cos(way), lean * Math.Sin(way));
                },
            };
        }

        [Test, Timeout(1200000)]
        public void ALodgedFieldIsMetTheSameWhereverItWasRebuilt()
        {
            for (int n = 0; n < 6; n++) MovedAsBuilt("thrown into the lodged field " + n, Thrown(n).Fly);
        }

        // The farmland's densest cell holds more stems within the parts' reach than model 133's 4,096 slots: a drone let go over it met
        // only the first of them, from the south, and which those were hung on where its cache was rebuilt.
        [Test, Timeout(1200000)]
        public void TheDensestCellIsHeldWhole()
        {
            var c = new Case { World = SlopeScenarios.Farmland, At = new Double3(Densest.X, StemScenarios.Ground(Densest) + 0.5, Densest.Z - 0.3), Velocity = new Double3(0, 0, 1.5), Steps = 500 };
            Flown before = c.Fly(Before), beforeMoved = c.Fly(new How { Name = Before.Name + ", every step", Held = false, Refresh = -1 });
            TestContext.Out.WriteLine($"model 133's cache: {before.Cached}, full {before.Full}; rebuilt every step the first step to differ is {Differ(before, beforeMoved)}");
            Assert.That(before.Full, Is.True, "model 133's cache is full here");
            Assert.That(Differ(before, beforeMoved), Is.GreaterThan(0), "and what it held hung on where it was rebuilt");
            MissedBefore("the densest cell", c);
        }

        // The farmland with no ground west of a line (a map's edge, a shaft): a world with ground under no hub has no field there.
        sealed class Shore : IWorldQuery
        {
            readonly IWorldQuery _map = SlopeScenarios.Farmland();
            readonly double _x;

            public Shore(double x) => _x = x;

            public void SampleGround(ReadOnlySpan<XZ> points, Span<GroundSample> results)
            {
                _map.SampleGround(points, results);
                for (int i = 0; i < points.Length; i++)
                    if (points[i].X < _x) results[i] = new GroundSample { Height = double.NegativeInfinity, Normal = new Double3(0, 1, 0), Surface = WorldIds.NoSurface, Flags = GroundFlags.Hole };
            }

            public ulong ContentHash => _map.ContentHash ^ 0x5502;
            public int QueryVersion => _map.QueryVersion;
            public int StaticContacts(in Capsule previous, in Capsule current, double margin, Span<StaticContact> results, QueryFilter filter = QueryFilter.None) =>
                _map.StaticContacts(previous, current, margin, results, filter);
            public bool ShapeContact(int obj, int shape, in Capsule previous, in Capsule current, double margin, out StaticContact contact) =>
                _map.ShapeContact(obj, shape, previous, current, margin, out contact);
            public void Raycast(ReadOnlySpan<Ray> rays, double maxDistance, Span<RayHit> hits, QueryFilter filter = QueryFilter.None) => _map.Raycast(rays, maxDistance, hits, filter);
            public int WiresNear(Double3 centre, double radius, Span<Conductor> results) => _map.WiresNear(centre, radius, results);
            public int SnagsNear(Double3 centre, double radius, Span<SnagSegment> results) => _map.SnagsNear(centre, radius, results);
            public bool Geometry(int obj, int shape, out ShapeGeometry geometry) => _map.Geometry(obj, shape, out geometry);
            public int MicroDetailNear(Double3 centre, double radius, MicroKind kinds, Span<MicroElement> results) => _map.MicroDetailNear(centre, radius, kinds, results);
            public int StemsNear(XZ centre, double radius, double height, Span<StemPatch> results) => _map.StemsNear(centre, radius, height, results);
            public bool Feature(int obj, int shape, out GroundFeature feature) => _map.Feature(obj, shape, out feature);
            public int AddObject(string name, ReadOnlySpan<ShapeGeometry> shapes) => _map.AddObject(name, shapes);
            public void ResetRuntimeObjects() => _map.ResetRuntimeObjects();
            public string ObjectName(int obj) => _map.ObjectName(obj);
            public string MaterialName(ushort material) => _map.MaterialName(material);
            public ushort MaterialId(string name) => _map.MaterialId(name);
            public string SurfaceName(byte surface) => _map.SurfaceName(surface);
        }

        // The drone comes over ground from where there is none under any of its hubs, its front ones 10 mm short of it at 1.5 m/s: the field
        // is there from the step the first is over it, not from the next 0.1 m.
        [Test]
        public void TheFieldIsMetFromTheStepThereIsGround()
        {
            double hub = 0;
            foreach (ContactShape sh in RepositoryDrone.Spec().BuildContacts(RepositoryDrone.Spec().Nominal, ContactScenarios.RepositoryMaterials(out ulong hash), hash, SoilScenarios.Table()).Shapes)
                if (sh.Role == ContactRole.Disc) hub = Math.Max(hub, sh.A.X);
            XZ at = StemScenarios.Dense;
            MissedBefore("over ground from none", new Case
            {
                World = () => new Shore(at.X), At = new Double3(at.X - hub - 0.01, StemScenarios.Ground(at) + 0.6, at.Z), Velocity = new Double3(1.5, 0, 0), Steps = 120,
            });
        }

        // The cache against its own rules: at any pose, every stem of a cache 0.3 m wider and lower whose base is within the reach, the
        // refresh and its own natural lean's reach, and that upright reaches the lowest point less the refresh and its half thickness.
        [TestCase("farmland")]
        [TestCase("test-range")]
        public void EveryStemTheRulesAllowIsInIt(string name)
        {
            long allowed = 0, longest = 0;
            for (int n = 0; n < 150; n++)
            {
                var rng = new Random(4100 + n);
                double Pick(double most) => (2 * rng.NextDouble() - 1) * most;
                XZ cell = n % 3 == 0 ? StemScenarios.Dense : n % 3 == 1 ? Weeds : Densest;
                var c = new Case { Attitude = new Quat(Pick(1), Pick(1), Pick(1), Pick(1)).Normalized() };
                if (name == "farmland")
                {
                    c.World = SlopeScenarios.Farmland;
                    c.At = new Double3(cell.X + Pick(1.5), StemScenarios.Ground(cell) + 0.5 + 1.2 * rng.NextDouble(), cell.Z + Pick(1.5));
                }
                else
                {
                    c.World = () => RangeScenarios.World;
                    c.At = RangeScenarios.Straw + new Double3(Pick(1.5), 0.4 + rng.NextDouble(), Pick(1.5));
                }
                FlightCore built = Placed(c, 0), wider = Placed(c, 0.3);
                var has = new HashSet<(double, double, double)>();
                for (int k = 0; k < built.Strikes.PartCached; k++)
                {
                    built.Strikes.PartStem(k, out Double3 b, out _, out double length, out _);
                    has.Add((b.X, b.Z, length));
                }
                Double3 origin = built.State.Position;
                double low = origin.Y + new Parts(built).LowY, reach = built.Strikes.PartCacheReach + PropStrikes.StemCacheRefresh;
                for (int k = 0; k < wider.Strikes.PartCached; k++)
                {
                    wider.Strikes.PartStem(k, out Double3 b, out Double3 tip, out double length, out double thickness);
                    double dx = b.X - origin.X, dz = b.Z - origin.Z, lean = Math.Sqrt((tip.X - b.X) * (tip.X - b.X) + (tip.Z - b.Z) * (tip.Z - b.Z));
                    if (Math.Sqrt(dx * dx + dz * dz) > reach + lean || b.Y + length + 0.5 * thickness < low - PropStrikes.StemCacheRefresh) continue;
                    allowed++;
                    if (dx * dx + dz * dz + (b.Y - origin.Y) * (b.Y - origin.Y) > 1) longest++;
                    if (!has.Contains((b.X, b.Z, length)))
                        Assert.Fail($"pose {n}: the stem at ({b.X:F3}, {b.Z:F3}), {length:F3} m long, {Math.Sqrt(dx * dx + dz * dz):F3} m across, is allowed and not held");
                }
            }
            TestContext.Out.WriteLine($"{name}: {allowed} stems allowed in 150 poses, {longest} of them based over 1 m away, every one held");
            Assert.That(longest, Is.GreaterThan(0));
        }

        // A stem drawn longer than its layer's tallest top (a length is read between the table's 0.05 m steps) that leans past that top's
        // reach: farmland's at (747.168, 938.670), 0.6933 m over a top of 0.6705 m. Its base is put 0.2 mm inside the reach, the refresh and
        // its own lean's reach, the drone level and at rest: a cache that looked at the layer to its top only would leave it out.
        [Test]
        public void AStemLongerThanItsLayersTopIsHeld()
        {
            var at = new XZ(747.168, 938.670);
            int Find(FlightCore core, out Double3 b, out double length, out double lean)
            {
                for (int k = 0; k < core.Strikes.PartCached; k++)
                {
                    core.Strikes.PartStem(k, out b, out Double3 tip, out length, out _);
                    lean = Math.Sqrt((tip.X - b.X) * (tip.X - b.X) + (tip.Z - b.Z) * (tip.Z - b.Z));
                    if (Math.Abs(b.X - at.X) < 0.0006 && Math.Abs(b.Z - at.Z) < 0.0006 && Math.Abs(length - 0.6933) < 0.0001) return k;
                }
                b = default;
                length = lean = 0;
                return -1;
            }
            var c = new Case { World = SlopeScenarios.Farmland, At = new Double3(at.X, StemScenarios.Ground(at) + 0.45, at.Z) };
            FlightCore over = Placed(c, 0);
            Assert.That(Find(over, out Double3 stem, out double long1, out double reach), Is.GreaterThanOrEqualTo(0), "the stem is there");

            var patches = new StemPatch[64];
            int count = SlopeScenarios.Farmland().StemsNear(at, 1e-3, 0, patches);
            double top = 0; // the tallest top under its length: its layer's
            for (int p = 0; p < count; p++)
                if (patches[p].HeightMax < long1) top = Math.Max(top, patches[p].HeightMax);
            double across = over.Strikes.PartCacheReach + PropStrikes.StemCacheRefresh + reach - 0.0002;
            c.At = new Double3(stem.X - across, stem.Y + 0.45, stem.Z);
            FlightCore far = Placed(c, 0);
            TestContext.Out.WriteLine($"{long1:F4} m long over a top of {top:F4} m, leaning {reach * 1000:F1} mm where the top's reach is {top * Math.Sin(PropStrikes.StemNaturalLean) * 1000:F1} mm, based {across:F4} m from the origin");
            Clauses.All(k =>
            {
                k.That(top, Is.EqualTo(0.6705).Within(0.0001), "its layer's tallest top");
                k.That(reach, Is.GreaterThan(top * Math.Sin(PropStrikes.StemNaturalLean) + 0.0002), "its own lean reaches past the top's");
                k.That(far.Strikes.PartCacheReach, Is.EqualTo(over.Strikes.PartCacheReach).Within(1e-9), "the same pose, further off");
                k.That(Find(far, out _, out _, out _), Is.GreaterThanOrEqualTo(0), "the cache holds it");
            });
        }

        // What the cache's slots are sized by: the widest the parts can reach, a resting prop's blades at any angle and the drone at any
        // attitude, and there the most stems of each layer that any cell the reach touches holds, over every map we ship. The held stems are
        // that many on the mean at most, and chance (a place's hash) spreads them by the root of their number: the slots keep six of those.
        [Timeout(1200000)] // Unity's own limit is 180 s
        [TestCase("farmland")]
        [TestCase("hunter-09")]
        public void TheSlotsHoldTheDensestCells(string name)
        {
            var c = new Case { World = () => new ElementWorld(new MicroElement[0]), At = new Double3(0, 2, 0) };
            FlightCore core = Placed(c, 0);
            var masses = new Dictionary<int, List<(Double3 p, double r)>>();
            double grow = 0, widest = 0;
            for (int i = 0; i < core.Contacts.ShapeCount; i++)
            {
                ContactShape sh = core.Contacts.Shape(i);
                if (!masses.TryGetValue(sh.Part, out List<(Double3, double)> of)) masses[sh.Part] = of = new List<(Double3, double)>();
                if (sh.Role == ContactRole.Disc)
                {
                    widest = Math.Max(widest, sh.A.Length() + sh.Radius);
                    for (int a = 0; a < 360; a += 5) of.Add((sh.A + new Double3(Math.Cos(a * Math.PI / 180), 0, Math.Sin(a * Math.PI / 180)) * sh.Radius, 0.003));
                    continue;
                }
                grow = Math.Max(grow, sh.Radius);
                if (sh.Role == ContactRole.Blade) continue; // on the disc's rim, at any angle
                of.Add((sh.A, sh.Radius));
                of.Add((sh.B, sh.Radius));
            }
            grow += 0.01; // the scan's, a thick stem's half diameter
            foreach (List<(Double3 p, double r)> of in masses.Values)
                foreach ((Double3 p, double pr) in of)
                    foreach ((Double3 q, double qr) in of)
                    {
                        // A corner of a mass's bounds is p's most along one axis and q's along another across it: over every attitude the most
                        // of (u.p)^2 + (w.q)^2, u and w a right angle apart, is (S + sqrt(S^2 - 4 (p.q)^2)) / 2, S = p^2 + q^2 (derived).
                        double sum = Double3.Dot(p, p) + Double3.Dot(q, q), dot = Double3.Dot(p, q);
                        double corner = Math.Sqrt(0.5 * (sum + Math.Sqrt(Math.Max(0, sum * sum - 4 * dot * dot))));
                        widest = Math.Max(widest, corner + Math.Sqrt((pr + grow) * (pr + grow) + (qr + grow) * (qr + grow)));
                    }
            double level = core.Strikes.PartCacheReach, near = widest + PropStrikes.StemCacheRefresh;

            // Each cell's stems a layer, from the ground up, over the layer's own circle.
            MapWorld map = name == "farmland" ? SlopeScenarios.Farmland() : MapWorld.Load(RangeScenarios.Root, name);
            const int n = 1024, layers = 16;
            const double side = 1000.0 / n;
            var held = new float[n * n * layers];
            var patches = new StemPatch[64];
            for (int row = 0; row < n; row++)
                for (int col = 0; col < n; col++)
                {
                    int count = map.StemsNear(new XZ((col + 0.5) * side, 1000 - (row + 0.5) * side), 1e-3, 0, patches);
                    for (int p = 0; p < count; p++)
                    {
                        double r = near + (patches[p].HeightMax + PropStrikes.StemReachStep) * Math.Sin(PropStrikes.StemNaturalLean);
                        held[(row * n + col) * layers + patches[p].Layer] = (float)(patches[p].Density * Math.PI * r * r);
                    }
                }
            double most = 0;
            for (int row = 0; row < n; row++)
                for (int col = 0; col < n; col++)
                {
                    // The reach, up to 1.07 m, touches cells two over at most.
                    double here = 0;
                    for (int l = 0; l < layers; l++)
                    {
                        float layer = 0;
                        for (int y = Math.Max(0, row - 2); y <= Math.Min(n - 1, row + 2); y++)
                            for (int x = Math.Max(0, col - 2); x <= Math.Min(n - 1, col + 2); x++) layer = Math.Max(layer, held[(y * n + x) * layers + l]);
                        here += layer;
                    }
                    most = Math.Max(most, here);
                }
            TestContext.Out.WriteLine($"{name}: the parts reach {widest:F4} m at most (level, the props at rest: {level:F4}); at most {most:F0} stems held on the mean, of {PropStrikes.PartCacheSize} slots");
            Clauses.All(k =>
            {
                k.That(level, Is.LessThanOrEqualTo(widest), "the reach by hand holds the flown one");
                k.That(most, Is.GreaterThan(PropStrikes.PartCacheBefore), "model 133's slots could not hold them");
                k.That(most + 6 * Math.Sqrt(most), Is.LessThan(PropStrikes.PartCacheSize), "the slots hold the densest cells");
            });
        }

        // The drawn stems one rebuild can ask for, over the range's patches of them (S04, all along it), from the widest reach
        // TheSlotsHoldTheDensestCells finds (0.4973 m) and the refresh; and none longer than the sphere allows a stem, 2.2 m.
        [Test, Timeout(1200000)]
        public void TheDrawnListHoldsTheRangesStems()
        {
            var found = new MicroElement[PropStrikes.DrawnMax];
            int most = 0;
            double longest = 0;
            for (double x = -140; x <= 160; x += 0.5)
                for (double z = -20; z <= 20; z += 0.5)
                {
                    int n = RangeScenarios.World.MicroDetailNear(new Double3(x, 0.3, z), Math.Sqrt(2) * (0.4973 + PropStrikes.StemCacheRefresh) + 2.2, MicroKind.Stem, found);
                    most = Math.Max(most, n);
                    for (int k = 0; k < n && k < found.Length; k++)
                        longest = Math.Max(longest, (found[k].P1 - found[k].P0).Length() + (found[k].P2 - found[k].P1).Length());
                }
            TestContext.Out.WriteLine($"at most {most} drawn stems in a rebuild's sphere, of {PropStrikes.DrawnMax}; the longest {longest:F3} m");
            Clauses.All(k =>
            {
                k.That(most, Is.InRange(1, PropStrikes.DrawnMax), "the list holds them");
                k.That(longest, Is.LessThanOrEqualTo(2.2), "the sphere reaches every stem's base");
            });
        }

        // The range's drawn stems (S04, up to 1.2 m long, some leaning by their own length): thrown into them.
        [Test, Timeout(1200000)]
        public void TheDrawnStemsAreMetTheSameWhereverItWasRebuilt()
        {
            int pushed = 0;
            for (int n = 0; n < 6; n++)
            {
                var rng = new Random(2580 + n);
                double Pick(double most) => (2 * rng.NextDouble() - 1) * most;
                var c = new Case
                {
                    World = () => RangeScenarios.World, At = RangeScenarios.Straw + new Double3(Pick(0.5), 1.2, Pick(0.5)), Attitude = new Quat(Pick(1), Pick(1), Pick(1), Pick(1)).Normalized(),
                    Velocity = new Double3(Pick(2), 0, Pick(2)), Spin = new Double3(Pick(8), Pick(8), Pick(8)), Steps = 500,
                };
                Flown built = MovedAsBuilt("thrown into the range's stems " + n, c.Fly), before = c.Fly(Before);
                TestContext.Out.WriteLine($"   model 133's cache: at most {before.Cached}; the first step to differ {Differ(built, before)}");
                pushed += built.Pushed;
            }
            Assert.That(pushed, Is.GreaterThan(100), "the stems push the parts");
        }

        // ---- the switch in the log ----------------------------------------------------------------------------------------

        // The header keeps the switch both ways in its own entry (57), and a log without the entry flew model 133's cache.
        [TestCase(true)]
        [TestCase(false)]
        public void TheHeaderKeepsTheSwitch(bool held)
        {
            var c = new Case { World = () => new ElementWorld(new MicroElement[0]), At = new Double3(0, 2, 0) };
            FlightSetup setup = SoilScenarios.Setup(c.Drone, new FlightWorld(c.World()), c.At);
            setup.Contacts.StemsHeld = held;
            byte[] header = LogHeader.For(setup, new FlightCore(setup)).Encode();
            Assert.That(LogHeader.Read(new MemoryStream(header)).Contacts.StemsHeld, Is.EqualTo(held), "the header keeps the switch");

            // The entries less this one, the header's length (the prologue's last four bytes) with them.
            var without = new List<byte>(header);
            int at = LogHeader.PrologueSize;
            while (BitConverter.ToUInt16(header, at) != 57) at += 6 + (int)BitConverter.ToUInt32(header, at + 2);
            int size = 6 + (int)BitConverter.ToUInt32(header, at + 2);
            without.RemoveRange(at, size);
            byte[] length = BitConverter.GetBytes(BitConverter.ToUInt32(header, LogHeader.PrologueSize - 4) - (uint)size);
            for (int k = 0; k < 4; k++) without[LogHeader.PrologueSize - 4 + k] = length[k];
            Assert.That(LogHeader.Read(new MemoryStream(without.ToArray())).Contacts.StemsHeld, Is.False, "a log without the entry flew model 133's cache");
        }
    }
}
