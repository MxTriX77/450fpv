using System;
using System.Collections.Generic;
using System.Reflection;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// w26-contact-step 1.1 (design §2, §4.2, D-153): the contact's modes against the 1 ms step, read from the files and the mass build
    /// (Table), and the step's proof, the contact chain alone flown at 1 ms and at a finer step (Fly). Also the recurring known-wrong's
    /// helper, the legs alike (LegsAlike). Without NUnit, so flightbench links it too.
    /// </summary>
    public static class ContactStepScenarios
    {
        const double G = 9.80665;

        /// <summary>The flight's step, s.</summary>
        public const double Dt = FlightCore.Dt;

        /// <summary>
        /// D-153's rule (both bounds assumed, named): a pair that can bear the drone at rest, at liftoff or in a landing (the legs, the
        /// soil, the sockets, the stand) keeps ω·dt ≤ GroundBound, so a touch or a release costs at most ¼(ω·dt)² = 2.5 % of its
        /// energy; every pair keeps ω·dt ≤ PairBound (15 %) and its test value S = (ω·dt)² + 2c·dt/m_eff ≤ TestValueBound, a quarter of
        /// the step's limit of 4 (derived, design §2).
        /// </summary>
        public const double GroundBound = 0.316, PairBound = 0.775, TestValueBound = 1;

        /// <summary>The cargo the table is built at, kg (the setup's 0.8–3.0 and the core's 0, D-149).</summary>
        public static readonly double[] Cargo = { 0, 1, 2, 3 };

        // ---- The legs alike (the recurring known-wrong) ----------------------------------------------------------------------

        /// <summary>
        /// The legs alike on a flight's setup (tasks.md: used by 1.1, 1.8, 1.10 and 1.11): the contacts' legs alike (below), no balance
        /// draw (the exact build) and the motors alike.
        /// </summary>
        public static FlightSetup LegsAlike(FlightSetup setup)
        {
            setup.Contacts = LegsAlike(setup.Contacts);
            setup.Placement = null;
            setup.Asymmetry = null;
            return setup;
        }

        /// <summary>
        /// A copy of contacts with the legs alike: leg.setdown 1.25 on every leg (SetDownMin = SetDownMax), every leg bound's minimum
        /// and maximum at its value (the strengths, the play and any bound a later law adds: each LegBound field of LegDamageSpec),
        /// and no leg.stiffness spread. Every draw then returns its value.
        /// </summary>
        public static ContactSpec LegsAlike(ContactSpec contacts)
        {
            if (contacts == null) return null;
            ContactSpec c = contacts.Clone();
            c.SetDownMin = c.SetDownMax = 1.25;
            if (c.Legs != null)
            {
                c.Legs.StiffnessSigma = c.Legs.StiffnessBound = 0;
                object legs = c.Legs;
                foreach (FieldInfo f in typeof(LegDamageSpec).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (f.FieldType != typeof(LegBound)) continue;
                    var b = (LegBound)f.GetValue(legs);
                    if (double.IsNaN(b.Value)) continue;
                    b.Min = b.Max = b.Value;
                    f.SetValue(legs, b);
                }
            }
            return c;
        }

        // ---- The mode table ------------------------------------------------------------------------------------------------

        /// <summary>
        /// One row of the table: a pair (or a mode of the drone on its supports) with its stiffness k (N/m, or N·m/rad for a mode about
        /// an axis), its mass m_eff (kg, or kg·m²) and its damper c (N·s/m, or N·m·s/rad), and what the 1 ms step makes of them. Ref is
        /// design §2's row it stands for ("" for none); Ground marks the ground chain (GroundBound), Legs a row the legs' spring sets.
        /// </summary>
        public struct ModeRow
        {
            public string Name, Ref;
            public bool Ground, Legs;
            public double Stiffness, Mass, Damping;

            /// <summary>ω·dt at the row's k and m_eff; the test value, the largest over the pair's orientations for a shape's row.</summary>
            public double OmegaDt, TestValue;

            public double Omega => OmegaDt / Dt;

            /// <summary>Steps in half a cycle, π/(ω·dt).</summary>
            public double Steps => Math.PI / OmegaDt;

            /// <summary>The most a make or a break moves an impact's energy, ¼(ω·dt)² (design §2).</summary>
            public double Energy => OmegaDt * OmegaDt / 4;

            public double Bound => Ground ? GroundBound : PairBound;
            public bool Passes => OmegaDt <= Bound && TestValue <= TestValueBound;

            public static ModeRow Of(string name, string reference, bool ground, bool legs, double k, double m, double c)
            {
                double w = Math.Sqrt(k / m) * Dt;
                return new ModeRow
                {
                    Name = name, Ref = reference, Ground = ground, Legs = legs, Stiffness = k, Mass = m, Damping = c, OmegaDt = w,
                    TestValue = w * w + 2 * c * Dt / m,
                };
            }
        }

        /// <summary>
        /// Design §2's ω·dt by its row (ModeRow.Ref) at 0 kg and at 2 kg of cargo, as task 1.1 corrected it from this table (NaN where it
        /// gives none): a value as (v, v), a range as its two ends, an upper bound as (NaN, x). Row 11 is the legs-off drone's.
        /// </summary>
        public static (double lo, double hi) DesignOmegaDt(string row, double cargo)
        {
            double n = double.NaN;
            bool zero = cargo == 0, two = cargo == 2;
            switch (row)
            {
                case "1": return zero ? (0.155, 0.155) : two ? (0.120, 0.120) : (n, n);
                case "2": return zero ? (0.133, 0.133) : two ? (0.109, 0.109) : (n, n);
                case "3r": return zero ? (0.209, 0.209) : two ? (0.168, 0.168) : (n, n);
                case "3p": return zero ? (0.206, 0.206) : (n, n);
                case "4": return zero ? (0.127, 0.142) : (n, n);
                case "5": return zero ? (0.085, 0.085) : (n, n);
                case "6": return zero ? (0.182, 0.182) : (n, n);
                case "7": return zero ? (0.030, 0.030) : (n, n);
                case "9": return zero ? (n, 0.12) : (n, n);
                case "10": return zero ? (n, 0.21) : (n, n);
                case "11": return zero ? (0.21, 0.21) : (n, n);
                case "12": return two ? (n, 0.19) : (n, n);
                case "13": return zero ? (0.40, 0.40) : (n, n);
                case "14": return zero ? (0.51, 0.51) : (n, n);
                case "15": return zero ? (0.56, 0.56) : (n, n);
                case "16": return zero ? (0.61, 0.61) : (n, n);
                case "17": return zero ? (0.73, 0.73) : two ? (0.54, 0.54) : (n, n);
                default: return (n, n);
            }
        }

        /// <summary>The rows past their bound.</summary>
        public static List<ModeRow> Failures(IEnumerable<ModeRow> rows)
        {
            var bad = new List<ModeRow>();
            foreach (ModeRow r in rows)
                if (!r.Passes) bad.Add(r);
            return bad;
        }

        /// <summary>The mass build at a cargo, legs on or off, the spool full (design §2's inputs).</summary>
        public static MassProperties Body(DroneSpec spec, double cargo, bool legs) =>
            spec.BuildMass(new Loadout { Payload = cargo, Legs = legs, CoilPaidOut = 0 }).Properties;

        /// <summary>
        /// The table at a cargo (kg), legs on or off, with the legs' spring legScale times the file's (64: the known-wrong), from
        /// drone.json, physics_materials.json and surfaces.json and the mass build, the drone level, each pair on a rigid face unless
        /// it is the soil's:
        /// - every contact shape at its farthest point from the centre of mass, its own spring along the normal (StiffnessUp across the
        ///   arm plane, Stiffness in it), with a floor below it, a floor above it and the worst other way; a leg's tube split at its
        ///   clamp's bottom edge (the jaws' mount above it); a blade flat, its mount's spring the most it has;
        /// - legs on: a tip on a rigid face, the drone's six modes on its four tips there, and in every soil set a tip and the worst
        ///   of the six modes on its loading line, on its unloading line at rest after a set-down of SetDownMin and of SetDownMax,
        ///   after design §2 row 6's hard landing (z_m 15 mm), and at max_sink_m;
        /// - legs off: an arm on a stand's post and the six modes on the four posts.
        /// </summary>
        public static ModeRow[] Table(DroneSpec spec, double cargo, bool legs, double legScale = 1)
        {
            var loadout = new Loadout { Payload = cargo, Legs = legs, CoilPaidOut = 0 };
            MassProperties body = spec.BuildMass(loadout).Properties;
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            ContactSpec c = spec.BuildContacts(loadout, materials, hash, SoilScenarios.Table());
            c.LegStiffness *= legScale;
            var rows = new List<ModeRow>();
            Shapes(spec, c, body, cargo, rows);
            if (legs) Tips(c, body, rows);
            else Posts(spec, c, body, rows);
            return rows.ToArray();
        }

        // The design §2 row a shape's row stands for, by its part and the way it is met.
        static string RefOf(string part, string way, double cargo)
        {
            if (part.StartsWith("motor_", StringComparison.Ordinal) && way == "other") return "14";
            if (part.StartsWith("arm_", StringComparison.Ordinal) && way == "other") return "16";
            if ((part == "plates" || part == "electronics") && way == "other") return "17";
            if (part == "payload" && way == "above" && cargo == 2) return "12";
            return "";
        }

        static void Shapes(DroneSpec spec, ContactSpec c, in MassProperties body, double cargo, List<ModeRow> rows)
        {
            double share = body.Mass * c.DampingMassShare;
            var legOf = new Dictionary<int, int>();
            if (c.Legs != null)
                for (int k = 0; k < 4; k++) legOf[c.Legs.Parts[k]] = k;
            foreach (ContactShape s in c.Shapes)
            {
                if (s.Role == ContactRole.Disc)
                {
                    Blade(c, s, body, share, rows);
                    continue;
                }
                if (s.Role != ContactRole.Body) continue;
                string part = spec.Parts[s.Part].Name;
                if (legOf.TryGetValue(s.Part, out int leg) && c.ClampedTube && c.Legs.StubStiffness > 0)
                {
                    // The tube below its clamp's bottom edge bends free; above it the jaws hold it on the clamp's mount (ClampedTube).
                    double edge = c.Legs.Clamp[leg].Y;
                    Double3 low = s.A.Y < s.B.Y ? s.A : s.B, high = s.A.Y < s.B.Y ? s.B : s.A;
                    Double3 at = new Double3(low.X, edge, low.Z);
                    Sweep(s.Name + " (free tube)", body, low, at, s.Radius, s.Stiffness, s.StiffnessUp, s.DampingRatio, share, false,
                        way => way == "other" ? "9" : "", rows);
                    Sweep(s.Name + " (in its jaws)", body, at, high, s.Radius, c.Legs.StubStiffness, c.Legs.StubStiffnessUp, s.DampingRatio, share,
                        false, way => way == "other" ? "15" : "", rows);
                    continue;
                }
                Sweep(s.Name, body, s.A, s.B, s.Radius, s.Stiffness, s.StiffnessUp, s.DampingRatio, share, false,
                    way => part == "canister" && s.Name.EndsWith("nozzle", StringComparison.Ordinal) && way == "below" ? "13" : RefOf(part, way, cargo),
                    rows);
            }
        }

        // A shape's segment A–B (a sphere: A = B) met with a floor below it, a floor above it and the worst other way (the drone level),
        // each at its worst end: the pair's spring along the normal, its damper 2ζ√(k·m·share) (ContactModel's body pairs).
        static readonly string[] AllWays = { "below", "above", "other" }, Flat = { "below", "above" };

        static void Sweep(string name, in MassProperties body, Double3 a, Double3 b, double radius, double k, double kUp, double zeta, double share,
            bool ground, Func<string, string> reference, List<ModeRow> rows, string[] ways = null)
        {
            foreach (string way in ways ?? AllWays)
            {
                ModeRow worst = default;
                double s = 0;
                bool any = false;
                foreach (Double3 n in Normals(way))
                    for (int e = 0; e < 2; e++)
                    {
                        Double3 point = (e == 0 ? a : b) - n * radius;
                        double up = n.Y * n.Y, kn = 1 / (up / kUp + (1 - up) / k), cn = 2 * zeta * Math.Sqrt(kn * share);
                        ModeRow r = ModeRow.Of(name + ", " + Way(way), reference(way), ground, false, kn, Effective(body, point, n), cn);
                        s = Math.Max(s, r.TestValue);
                        if (!any || r.OmegaDt > worst.OmegaDt) worst = r;
                        any = true;
                    }
                worst.TestValue = s;
                rows.Add(worst);
            }
        }

        static string Way(string way) => way == "below" ? "a floor below" : way == "above" ? "a floor above" : "the worst other way";

        // The contact normals (from the world into the drone, body axes, the drone level): a floor below is +y, above −y; the other ways
        // every 15° round and 30°, 60° up and down.
        static IEnumerable<Double3> Normals(string way)
        {
            if (way == "below")
            {
                yield return new Double3(0, 1, 0);
                yield break;
            }
            if (way == "above")
            {
                yield return new Double3(0, -1, 0);
                yield break;
            }
            double[] elevations = { -60, -30, 0, 30, 60 };
            foreach (double el in elevations)
                for (int k = 0; k < 24; k++)
                {
                    double e = el * Math.PI / 180, az = k * Math.PI / 12;
                    yield return new Double3(Math.Cos(e) * Math.Cos(az), Math.Sin(e), Math.Cos(e) * Math.Sin(az));
                }
        }

        // A prop's blade flat on a floor below or above, at its tip turned to the point of the rim farthest out from the centre of mass:
        // its mount's spring across the arm plane (the blade's own bending in series makes it softer: the most it has), the blade's ζ.
        static void Blade(ContactSpec c, ContactShape disc, in MassProperties body, double share, List<ModeRow> rows)
        {
            ContactShape blade = default;
            bool found = false;
            foreach (ContactShape s in c.Shapes)
                if (s.Role == ContactRole.Blade && s.Corner == disc.Corner)
                {
                    blade = s;
                    found = true;
                    break;
                }
            if (!found) return;
            Double3 hub = disc.A, out_ = hub - body.CenterOfMass;
            out_ = new Double3(out_.X, 0, out_.Z) * (1 / Math.Sqrt(out_.X * out_.X + out_.Z * out_.Z));
            Double3 tip = hub + out_ * disc.Radius;
            Sweep(disc.Name.Replace("disc", "blade") + " flat, at its tip", body, tip, tip, blade.Radius, blade.Stiffness, blade.StiffnessUp,
                blade.DampingRatio, share, false, way => "10", rows, Flat); // edgewise its own bending governs, which has no number here
        }

        /// <summary>m_eff = 1/(1/m + (r × n)·I⁻¹·(r × n)) at a body point for a normal n (design §2), r from the centre of mass.</summary>
        public static double Effective(in MassProperties body, Double3 point, Double3 n)
        {
            Double3 rn = Double3.Cross(point - body.CenterOfMass, n);
            return 1 / (body.InverseMass + Double3.Dot(rn, body.InverseInertia * rn));
        }

        // ---- The drone on its supports ----

        // Each support's point and its springs and dampers along the normal (+y) and across it (x and z), the drone level.
        struct Mount
        {
            public Double3 Point;
            public double Kv, Kh, Cv, Ch;
        }

        static void Tips(ContactSpec c, in MassProperties body, List<ModeRow> rows)
        {
            double share = body.Mass * c.DampingMassShare, ratio = c.FrictionStiffnessRatio;
            double k0 = c.LegStiffness, c0 = c.LegDamping;
            // The side give (LegGive): the tube's 3EI/L³ unloaded (the lever's statics soften it by the axial load: the most it has).
            double kt = c.LegTubeSideStiffness > 0 ? c.LegTubeSideStiffness : c.LegSideStiffness, cside = 2 * c.LegSideDampingRatio * Math.Sqrt(kt * share);
            var points = new List<Double3>();
            foreach (ContactShape s in c.Shapes)
                if (s.Role == ContactRole.Support) points.Add(s.A - new Double3(0, s.Radius, 0));
            double meff = double.PositiveInfinity;
            foreach (Double3 p in points) meff = Math.Min(meff, Effective(body, p, new Double3(0, 1, 0)));

            // A rigid face: the leg's spring and damper along it, across it the side give in series with the ground's anchor.
            rows.Add(ModeRow.Of("one tip on a rigid face", "1", true, true, k0, meff, c0));
            var rigid = Mounts(points, k0, Series(kt, ratio * k0), c0, Series(cside, Math.Sqrt(ratio) * c0));
            foreach (ModeRow r in Modes(body, rigid, "four tips on a rigid face: "))
                rows.Add(r);

            // Every soil set under the tips (ContactModel.Tips' laws, design §2 rows 4–6).
            double a = c.TipRadius, d = c.ShaftDiameter, area = Math.PI * a * a;
            double ret = (1 - c.TipPoisson * c.TipPoisson) * area / (2 * a * c.TipModulusRatio), firm = c.Surfaces.FirmLayer * area;
            double w4 = body.Mass * G / 4;
            foreach (SurfaceRow row in c.Surfaces.Surfaces)
                foreach (Moisture m in new[] { Moisture.Dry, Moisture.Wet, Moisture.Saturated })
                {
                    SoilSet set = row.Set(m);
                    if (set.Rigid || !(set.TipResistance > 0)) continue;
                    var soil = new Soil
                    {
                        K = set.TipResistance / c.TipReferenceDepth * area, Return = ret, Firm = firm, MaxSink = set.MaxSink,
                        Grip = c.ShaftFriction * (set.TipResistance / c.TipReferenceDepth) * Math.PI * d / 2, Wall = set.InterfaceAdhesion * Math.PI * d,
                    };
                    string at = row.Name + " " + m.ToString().ToLowerInvariant();
                    var states = new (string name, double zMax, bool loading)[]
                    {
                        ("loading", 0, true),
                        ("at rest after the lightest set-down", soil.Sink(c.SetDownMin * w4), false),
                        ("at rest after the heaviest set-down", soil.Sink(c.SetDownMax * w4), false),
                        ("after a hard landing (z_m 15 mm)", 0.015, false),
                        ("at max_sink_m", set.MaxSink, false),
                    };
                    foreach (var st in states)
                    {
                        soil.State(st.zMax, w4, st.loading, ratio, out double ks, out double ku, out double z, out bool wall);
                        double cs = set.Damping > 0 ? set.Damping * (area + (wall ? Math.PI * d * z : 0)) : 0;
                        double kv = Series(k0, ks), cv = cs > 0 ? Series(c0, cs) : 0;
                        double kh = Series(kt, ratio * ku), ch = cv > 0 ? Series(cside, Math.Sqrt(ratio) * cv) : 0;
                        string name = "in " + at + ", " + st.name;
                        rows.Add(ModeRow.Of("one tip " + name, "", true, true, kv, meff, cv));
                        ModeRow worst = default;
                        double s = 0;
                        foreach (ModeRow r in Modes(body, Mounts(points, kv, kh, cv, ch), "four tips " + name + ": "))
                        {
                            s = Math.Max(s, r.TestValue);
                            if (r.OmegaDt > worst.OmegaDt) worst = r;
                        }
                        worst.TestValue = s;
                        worst.Ref = row.Name == "meadow_sod" && m == Moisture.Dry && st.name.StartsWith("at rest", StringComparison.Ordinal) ? "4"
                            : row.Name == "meadow_sod" && m == Moisture.Dry && st.loading ? "5"
                            : row.Name == "dry_crust" && m == Moisture.Dry && st.zMax == 0.015 ? "6" : "";
                        rows.Add(worst);
                    }
                }
        }

        // A tip's soil (ContactModel.Tips): the face's loading line K·z, its unloading line from a deepest sink (Wong's, on Sneddon's
        // punch: K·z_m/δ_e, never below K), the firm layer past max_sink_m and the shaft's grip g·z² + w·z, all along the tip.
        struct Soil
        {
            public double K, Return, Firm, MaxSink, Grip, Wall;

            double Load(double z) => K * z + (z > MaxSink ? Firm * (z - MaxSink) : 0) + Grip * z * z + Wall * z;

            /// <summary>The sink at which the loading line carries f, m.</summary>
            public double Sink(double f)
            {
                double lo = 0, hi = 10;
                for (int i = 0; i < 200; i++)
                {
                    double mid = 0.5 * (lo + hi);
                    if (Load(mid) < f) lo = mid;
                    else hi = mid;
                }
                return 0.5 * (lo + hi);
            }

            /// <summary>
            /// The soil's springs under a tip carrying share at rest after a deepest sink zMax (or on its loading line): along the tip the
            /// face's rate and, at rest, the grip's stick in parallel (FrictionStiffnessRatio × the unloading line, while the grip holds:
            /// the stiffest the soil is); the unloading line the anchor across it scales with; the sink; and whether the shaft's wall
            /// damps (the grip held, not sliding).
            /// </summary>
            public void State(double zMax, double share, bool loading, double ratio, out double ks, out double ku, out double z, out bool wall)
            {
                if (loading || Load(zMax) < share * (1 - 1e-9))
                {
                    z = Sink(share);
                    ku = Unload(z);
                    ks = K + 2 * Grip * z + Wall + (z > MaxSink ? Firm : 0);
                    wall = false;
                    return;
                }
                ku = Unload(zMax);
                double firm = zMax > MaxSink ? Firm : 0;
                z = zMax - (Load(zMax) - share) / (ku + firm);
                ks = ku * (1 + ratio) + (z > MaxSink ? Firm : 0);
                wall = true;
            }

            double Unload(double zMax) => zMax > Return ? K * (zMax / Return) : K;
        }

        static void Posts(DroneSpec spec, ContactSpec c, in MassProperties body, List<ModeRow> rows)
        {
            double share = body.Mass * c.DampingMassShare, ratio = c.FrictionStiffnessRatio;
            ContactShape arm = default;
            foreach (ContactShape s in c.Shapes)
                if (s.Role == ContactRole.Body && spec.Parts[s.Part].Name.StartsWith("arm_", StringComparison.Ordinal)) arm = s;
            // The arm's underside on each post's top (LaunchStand: a post on each motor diagonal at post_radius_m), a rigid face (steel):
            // the arm's own spring across its plane, the anchor across the post's top.
            double r = spec.Stand.PostRadius * 0.7071067811865476, kv = arm.StiffnessUp, cv = 2 * arm.DampingRatio * Math.Sqrt(kv * share);
            var points = new List<Double3>();
            for (int k = 0; k < 4; k++)
            {
                Double3 m = spec.Motors[k].Position;
                points.Add(new Double3(m.X > 0 ? r : -r, -arm.Radius, m.Z > 0 ? r : -r));
            }
            double meff = double.PositiveInfinity;
            foreach (Double3 p in points) meff = Math.Min(meff, Effective(body, p, new Double3(0, 1, 0)));
            rows.Add(ModeRow.Of("an arm on a stand's post", "", true, false, kv, meff, cv));
            foreach (ModeRow row in Modes(body, Mounts(points, kv, ratio * kv, cv, Math.Sqrt(ratio) * cv), "four posts: ", false))
            {
                ModeRow m = row;
                m.Ref = m.Name.EndsWith("roll", StringComparison.Ordinal) ? "11" : "";
                rows.Add(m);
            }
        }

        static Mount[] Mounts(List<Double3> points, double kv, double kh, double cv, double ch)
        {
            var mounts = new Mount[points.Count];
            for (int i = 0; i < mounts.Length; i++) mounts[i] = new Mount { Point = points[i], Kv = kv, Kh = kh, Cv = cv, Ch = ch };
            return mounts;
        }

        static double Series(double a, double b) => a > 0 && b > 0 ? a * b / (a + b) : 0;

        // The rigid body's six modes on its mounts (the drone level, body axes, about the centre of mass): K = Σ BᵀSB with B = [I, −[r]×]
        // at each mount, M = m ⊕ I; with M = LLᵀ, the eigenvectors y of L⁻¹KL⁻ᵀ give φ = L⁻ᵀy (mass-normalised), ω² and the modal damper
        // φᵀCφ. Each mode is named by its largest share of y (sway across x, heave, sway along z, pitch, yaw, roll) and stated on that
        // coordinate's own mass (m, or the inertia about that axis), so k = ω²·m_ref and c = φᵀCφ·m_ref keep ω·dt and S.
        static readonly string[] ModeNames = { "sway across", "heave", "sway along", "pitch", "yaw", "roll" };
        static readonly string[] ModeRefs = { "7", "2", "7", "3p", "", "3r" };

        static List<ModeRow> Modes(MassProperties body, Mount[] mounts, string prefix, bool legs = true)
        {
            var k = new double[6, 6];
            var c = new double[6, 6];
            foreach (Mount mt in mounts)
            {
                Double3 r = mt.Point - body.CenterOfMass;
                // B: the mount's displacement from (u, θ): u + θ × r = u − r × θ.
                var b = new double[3, 6];
                for (int i = 0; i < 3; i++) b[i, i] = 1;
                b[0, 3] = 0; b[0, 4] = r.Z; b[0, 5] = -r.Y;
                b[1, 3] = -r.Z; b[1, 4] = 0; b[1, 5] = r.X;
                b[2, 3] = r.Y; b[2, 4] = -r.X; b[2, 5] = 0;
                double[] sk = { mt.Kh, mt.Kv, mt.Kh }, sc = { mt.Ch, mt.Cv, mt.Ch };
                for (int p = 0; p < 6; p++)
                    for (int q = 0; q < 6; q++)
                        for (int d = 0; d < 3; d++)
                        {
                            k[p, q] += b[d, p] * sk[d] * b[d, q];
                            c[p, q] += b[d, p] * sc[d] * b[d, q];
                        }
            }
            // T = L⁻¹ (block: 1/√m, then the inertia's Cholesky factor's inverse).
            var t = new double[6, 6];
            double sm = 1 / Math.Sqrt(body.Mass);
            for (int i = 0; i < 3; i++) t[i, i] = sm;
            Sym3 inertia = body.Inertia;
            double[,] l = new double[3, 3];
            l[0, 0] = Math.Sqrt(inertia.XX);
            l[1, 0] = inertia.XY / l[0, 0];
            l[2, 0] = inertia.XZ / l[0, 0];
            l[1, 1] = Math.Sqrt(inertia.YY - l[1, 0] * l[1, 0]);
            l[2, 1] = (inertia.YZ - l[2, 0] * l[1, 0]) / l[1, 1];
            l[2, 2] = Math.Sqrt(inertia.ZZ - l[2, 0] * l[2, 0] - l[2, 1] * l[2, 1]);
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                {
                    double v = i == j ? 1 : 0;
                    for (int q = 0; q < i; q++) v -= l[i, q] * t[3 + q, 3 + j];
                    t[3 + i, 3 + j] = v / l[i, i];
                }
            var a = new double[6, 6];
            for (int p = 0; p < 6; p++)
                for (int q = 0; q < 6; q++)
                {
                    double v = 0;
                    for (int i = 0; i < 6; i++)
                        for (int j = 0; j < 6; j++) v += t[p, i] * k[i, j] * t[q, j];
                    a[p, q] = v;
                }
            var y = new double[6, 6];
            Jacobi(a, y);
            double[] inertiaOf = { body.Mass, body.Mass, body.Mass, inertia.XX, inertia.YY, inertia.ZZ };
            var modes = new List<ModeRow>();
            for (int m = 0; m < 6; m++)
            {
                var phi = new double[6];
                int dominant = 0;
                for (int i = 0; i < 6; i++)
                {
                    if (y[i, m] * y[i, m] > y[dominant, m] * y[dominant, m]) dominant = i;
                    for (int j = 0; j < 6; j++) phi[i] += t[j, i] * y[j, m];
                }
                double cm = 0;
                for (int i = 0; i < 6; i++)
                    for (int j = 0; j < 6; j++) cm += phi[i] * c[i, j] * phi[j];
                double w2 = Math.Max(a[m, m], 0), mref = inertiaOf[dominant];
                modes.Add(ModeRow.Of(prefix + ModeNames[dominant], ModeRefs[dominant], true, legs, w2 * mref, mref, cm * mref));
            }
            return modes;
        }

        // Cyclic Jacobi on a symmetric matrix: a ends diagonal (its eigenvalues), v's columns the eigenvectors.
        static void Jacobi(double[,] a, double[,] v)
        {
            int n = a.GetLength(0);
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++) v[i, j] = i == j ? 1 : 0;
            for (int sweep = 0; sweep < 100; sweep++)
            {
                double off = 0, diag = 0;
                for (int p = 0; p < n; p++)
                {
                    diag += a[p, p] * a[p, p];
                    for (int q = p + 1; q < n; q++) off += a[p, q] * a[p, q];
                }
                if (off <= 1e-30 * diag) return;
                for (int p = 0; p < n - 1; p++)
                    for (int q = p + 1; q < n; q++)
                    {
                        if (a[p, q] == 0) continue;
                        double theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                        double tt = (theta >= 0 ? 1 : -1) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                        double cs = 1 / Math.Sqrt(tt * tt + 1), sn = tt * cs;
                        for (int k = 0; k < n; k++)
                        {
                            double akp = a[k, p], akq = a[k, q];
                            a[k, p] = cs * akp - sn * akq;
                            a[k, q] = sn * akp + cs * akq;
                        }
                        for (int k = 0; k < n; k++)
                        {
                            double apk = a[p, k], aqk = a[q, k];
                            a[p, k] = cs * apk - sn * aqk;
                            a[q, k] = sn * apk + cs * aqk;
                        }
                        for (int k = 0; k < n; k++)
                        {
                            double vkp = v[k, p], vkq = v[k, q];
                            v[k, p] = cs * vkp - sn * vkq;
                            v[k, q] = sn * vkp + cs * vkq;
                        }
                    }
            }
        }

        // ---- The proof: the contact chain alone at 1 ms and finer ---------------------------------------------------------------

        /// <summary>A drop of the proof (the spec's "a finer step changes nothing a pilot could feel"): the surface and its moisture, the
        /// descent and the speed along body +z at the touch (m/s), and the roll it touches at (deg, about body z).</summary>
        public struct DropCase
        {
            public string Surface;
            public Moisture Moisture;
            public double Down, Along, Tilt;

            public bool Level => Along == 0 && Tilt == 0;

            public override string ToString() =>
                Surface + " " + Moisture.ToString().ToLowerInvariant() + " " + Down.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m/s"
                + (Along != 0 ? " +" + Along.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m/s along" : "")
                + (Tilt != 0 ? " tilted " + Tilt.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "°" : "");
        }

        /// <summary>The spec's eleven drops: level at 0.5 and 1.0 m/s on asphalt, dry crust, dry and saturated meadow sod; 0.5 m/s with
        /// 0.3 m/s along on asphalt and on dry sod; 0.5 m/s tilted 10° on asphalt.</summary>
        public static readonly DropCase[] Drops = BuildDrops();

        static DropCase[] BuildDrops()
        {
            var d = new List<DropCase>();
            var grounds = new (string, Moisture)[] { ("asphalt", Moisture.Dry), ("dry_crust", Moisture.Dry), ("meadow_sod", Moisture.Dry), ("meadow_sod", Moisture.Saturated) };
            foreach (double down in new[] { 0.5, 1.0 })
                foreach (var (surface, moisture) in grounds)
                    d.Add(new DropCase { Surface = surface, Moisture = moisture, Down = down });
            d.Add(new DropCase { Surface = "asphalt", Moisture = Moisture.Dry, Down = 0.5, Along = 0.3 });
            d.Add(new DropCase { Surface = "meadow_sod", Moisture = Moisture.Dry, Down = 0.5, Along = 0.3 });
            d.Add(new DropCase { Surface = "asphalt", Moisture = Moisture.Dry, Down = 0.5, Tilt = 10 });
            return d.ToArray();
        }

        /// <summary>What a drop did after its first touch (a ground ContactMade): the descent at it (m/s); the most a leg carried (N);
        /// the rebound's speed, the centre of mass's fastest rise (m/s); the tips' deepest sink and the deepest at the end (m); the
        /// centre of mass's slide along the ground to the end (m); the time from the touch until it stays slower than 1 cm/s (s, NaN
        /// never); crashes, tunnels and events the buffer refused.</summary>
        public struct Landing
        {
            public double TouchSpeed, PeakLoad, Rebound, Deepest, RestSink, Slide, Rest;
            public int Crashes, Tunnels, Lost;
        }

        /// <summary>The speed under which the drone is at rest, m/s (the spec's 1 cm/s).</summary>
        public const double RestSpeed = 0.01;

        /// <summary>
        /// The contact chain alone, as FlightCore.Advance and Settle fly it: drone.json's nominal drone (1 kg of cargo) with its legs
        /// alike and the legs' spring legScale times the file's, ContactModel swept every dt/n, and n times a millisecond the step of
        /// ContactModel.Step (Forces → RigidBody.Step, in the passes ContactModel.Passes gives it where a pair touches or nears, or in
        /// `passes` when given) → Sense, gravity only (no rotors, no air, no line), from 2 mm over the floor of d's surface at the
        /// speed that touches at d.Down. Flown `seconds` (1 ms samples for the rest; every pass for the peaks). The reference is n = 16
        /// in one pass a sweep (passes 1): 1.1's chain, Forces → RigidBody.Step(dt/16) → Sense. halfStep flies 1.15's candidate (b).
        /// </summary>
        public static Landing Fly(DroneSpec spec, in DropCase d, int n, double legScale = 1, double seconds = 2.5, ulong seed = 0x450F, int? passes = null,
            bool halfStep = false)
        {
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            ContactSpec contacts = LegsAlike(spec.BuildContacts(spec.Nominal, materials, hash, SoilScenarios.Table()));
            contacts.LegStiffness *= legScale;
            MassProperties body = spec.BuildMass(spec.Nominal).Properties;
            FlightWorld world = SoilScenarios.Floor(d.Surface);
            var model = new ContactModel(contacts, world, body.Mass, d.Moisture, random: new FlightRandom(seed), dt: Dt / n) { HalfStepDamper = halfStep };
            var events = new StepEvents(StepEvents.ForContacts(contacts.Shapes.Length));
            var trace = new StepTrace();

            double tilt = d.Tilt * Math.PI / 180, gap = 0.002;
            var s = new FlightState { Attitude = new Quat(0, 0, Math.Sin(tilt / 2), Math.Cos(tilt / 2)) };
            double low = double.PositiveInfinity;
            foreach (ContactShape sh in contacts.Shapes)
                if (sh.Role == ContactRole.Support) low = Math.Min(low, s.Attitude.Rotate(sh.A).Y - sh.Radius);
            s.Position = new Double3(0, gap - low, 0);
            s.Velocity = new Double3(0, -Math.Sqrt(d.Down * d.Down - 2 * G * gap), d.Along);
            model.Sense(s, ref s, events);
            events.Clear();

            var r = new Landing { TouchSpeed = double.NaN, Rest = double.NaN };
            long touch = -1;
            Double3 at = default;
            FlightState was = s;
            int seen = 0, k = 0;
            // The step's events so far (a pass's touches and the sweep's), then the peaks once it has touched: every pass's end.
            void Read()
            {
                for (; seen < events.Count; seen++)
                {
                    FlightEvent e = events[seen];
                    if (e.Kind == EventKind.Crash) r.Crashes++;
                    if (e.Kind == EventKind.Tunnel) r.Tunnels++;
                    if (touch < 0 && e.Kind == EventKind.ContactMade && e.Object == WorldIds.Ground)
                    {
                        touch = k;
                        r.TouchSpeed = -ComVelocity(was, body).Y;
                        at = Com(s, body);
                    }
                }
                if (touch < 0) return;
                for (int c = 0; c < 4; c++) r.PeakLoad = Math.Max(r.PeakLoad, trace.LegLoad[c]);
                r.Rebound = Math.Max(r.Rebound, ComVelocity(s, body).Y);
                for (int c = 0; c < 4; c++) r.Deepest = Math.Max(r.Deepest, model.TipOf(c).Max);
            }
            Action<int> pass = j => Read();
            int steps = (int)(seconds / Dt + 0.5);
            for (k = 0; k < steps; k++)
            {
                for (int sub = 0; sub < n; sub++)
                {
                    Double3 force = default, moment = default;
                    was = s;
                    model.Step(ref s, body, passes ?? model.Passes(s), ref force, ref moment, ref trace, events, pass);
                    if (sub == n - 1) s.Step++;
                    model.Sense(was, ref s, events);
                    Read();
                    r.Lost += events.Lost;
                    events.Clear();
                    seen = 0;
                }
                if (touch < 0) continue;
                if (ComVelocity(s, body).Length() < RestSpeed) { if (double.IsNaN(r.Rest)) r.Rest = (k - touch + 1) * Dt; }
                else r.Rest = double.NaN;
            }
            for (int c = 0; c < 4; c++) r.RestSink = Math.Max(r.RestSink, model.TipOf(c).Sink);
            Double3 moved = Com(s, body) - at;
            r.Slide = Math.Sqrt(moved.X * moved.X + moved.Z * moved.Z);
            return r;
        }

        static Double3 Com(in FlightState s, in MassProperties body) => s.Position + s.Attitude.Rotate(body.CenterOfMass);

        static Double3 ComVelocity(in FlightState s, in MassProperties body) =>
            s.Velocity + s.Attitude.Rotate(Double3.Cross(s.BodyRate, body.CenterOfMass));

        /// <summary>
        /// The spec's tolerances between a drop at 1 ms (a) and its reference at 1/16 ms (b): the peak leg load and the rebound's speed
        /// within 3 %, the deepest and resting sinks within 3 % or 0.1 mm, the slide within 10 % or 1 mm, the time to rest within 10 %
        /// or 20 ms (both never at rest agree). Each miss named, with both values.
        /// </summary>
        public static List<string> Misses(in Landing a, in Landing b)
        {
            var m = new List<string>();
            Check(m, "peak leg load", a.PeakLoad, b.PeakLoad, 0.03, 0);
            Check(m, "rebound speed", a.Rebound, b.Rebound, 0.03, 0);
            Check(m, "deepest sink", a.Deepest, b.Deepest, 0.03, 1e-4);
            Check(m, "resting sink", a.RestSink, b.RestSink, 0.03, 1e-4);
            Check(m, "slide", a.Slide, b.Slide, 0.10, 1e-3);
            if (double.IsNaN(a.Rest) != double.IsNaN(b.Rest)) m.Add("time to rest: " + a.Rest + " against " + b.Rest);
            else if (!double.IsNaN(a.Rest)) Check(m, "time to rest", a.Rest, b.Rest, 0.10, 0.020);
            return m;
        }

        /// <summary>|a − b| within share of b or within floor.</summary>
        public static bool Agrees(double a, double b, double share, double floor) =>
            Math.Abs(a - b) <= Math.Max(share * Math.Abs(b), floor);

        static void Check(List<string> misses, string what, double a, double b, double share, double floor)
        {
            if (!Agrees(a, b, share, floor))
                misses.Add(what + ": " + a.ToString("G5", System.Globalization.CultureInfo.InvariantCulture) + " against "
                    + b.ToString("G5", System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
