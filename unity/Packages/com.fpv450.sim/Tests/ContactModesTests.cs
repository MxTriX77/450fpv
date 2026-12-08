using System;
using System.Collections.Generic;
using System.Globalization;
using Fpv450.Sim.Flight;
using NUnit.Framework;
using static Fpv450.Sim.Tests.ContactStepScenarios;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// w26-contact-step 1.1 (design §2, D-153): the contact's step held by a rule. The mode table from drone.json, physics_materials.json,
    /// surfaces.json and the mass build (ContactStepScenarios.Table) at 0–3 kg of cargo, legs on and off: every pair inside its bound
    /// (the ground chain ω·dt ≤ 0.316; every pair ω·dt ≤ 0.775 and S ≤ 1; both assumed, named), the legs' rows where the spec puts them,
    /// design §2's rows within 20 %, and the legs 64 times stiffer (the known-wrong) past the rule.
    /// </summary>
    public sealed class ContactModesTests
    {
        static void Print(string s) => TestContext.Progress.WriteLine(s);

        static string F(double v) => v.ToString("0.000", CultureInfo.InvariantCulture);

        // The legs' rows along the legs on a rigid face: a tip, and the drone's heave, pitch and roll on its four tips.
        static bool Bearing(in ModeRow r) =>
            r.Name == "one tip on a rigid face" || r.Name == "four tips on a rigid face: heave" || r.Name == "four tips on a rigid face: pitch"
            || r.Name == "four tips on a rigid face: roll";

        static bool Soil(in ModeRow r) => r.Name.StartsWith("one tip in ", StringComparison.Ordinal) || r.Name.StartsWith("four tips in ", StringComparison.Ordinal);

        [Test]
        public void EveryPairIsInsideItsBound()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            var problems = new List<string>();
            foreach (bool legs in new[] { true, false })
                foreach (double cargo in Cargo)
                {
                    ModeRow[] rows = Table(spec, cargo, legs);
                    string build = cargo + " kg, legs " + (legs ? "on" : "off") + ": ";
                    ModeRow worst = default, worstS = default;
                    double rigid = 0;
                    foreach (ModeRow r in rows)
                    {
                        if (r.OmegaDt > worst.OmegaDt) worst = r;
                        if (r.TestValue > worstS.TestValue) worstS = r;
                        if (!Bearing(r)) continue;
                        rigid = Math.Max(rigid, r.OmegaDt);
                        if (!(r.OmegaDt >= 0.10 && r.OmegaDt <= 0.21)) problems.Add(build + r.Name + " reads ω·dt " + F(r.OmegaDt) + ", not 0.10–0.21");
                    }
                    foreach (ModeRow r in Failures(rows))
                        problems.Add(build + r.Name + " past its bound: ω·dt " + F(r.OmegaDt) + " (" + F(r.Bound) + "), S " + F(r.TestValue));
                    if (legs)
                        foreach (ModeRow r in rows)
                            if (Soil(r) && !(r.OmegaDt < rigid)) problems.Add(build + r.Name + " reads ω·dt " + F(r.OmegaDt) + ", not under the rigid face's " + F(rigid));
                    Print(build + rows.Length + " rows; the legs on a rigid face up to ω·dt " + F(rigid) + "; the worst pair " + worst.Name + " at " + F(worst.OmegaDt)
                        + "; the worst S " + worstS.Name + " at " + F(worstS.TestValue));
                }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void TheTableIsTheDesigns()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            var problems = new List<string>();
            int compared = 0;
            foreach (var (cargo, legs) in new[] { (0.0, true), (2.0, true), (0.0, false) })
                foreach (ModeRow r in Table(spec, cargo, legs))
                {
                    var (lo, hi) = DesignOmegaDt(r.Ref, cargo);
                    if (double.IsNaN(hi)) continue;
                    compared++;
                    bool inside = double.IsNaN(lo) ? r.OmegaDt <= 1.2 * hi : r.OmegaDt >= 0.8 * lo && r.OmegaDt <= 1.2 * hi;
                    string design = double.IsNaN(lo) ? "≤ " + F(hi) : lo == hi ? F(lo) : F(lo) + "–" + F(hi);
                    Print("  row " + r.Ref + ", " + cargo + " kg: " + r.Name + " " + F(r.OmegaDt) + " against design §2's " + design);
                    if (!inside) problems.Add("row " + r.Ref + " at " + cargo + " kg: " + r.Name + " reads " + F(r.OmegaDt) + ", design §2 " + design);
                }
            Assert.That(compared, Is.GreaterThan(40), "the table's rows found no design row to compare");
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void AStifferLegFailsTheRule()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            foreach (double cargo in Cargo)
            {
                ModeRow[] rows = Table(spec, cargo, true, 64);
                double legs = 0;
                foreach (ModeRow r in rows)
                    if (Bearing(r)) legs = Math.Max(legs, r.OmegaDt);
                int bad = Failures(rows).Count;
                Print(cargo + " kg, the legs 64 times stiffer: the legs' rows up to ω·dt " + F(legs) + ", " + bad + " pairs past their bound");
                Assert.That(legs, Is.GreaterThan(1.0), "the 64-times legs' rows at " + cargo + " kg");
                Assert.That(bad, Is.GreaterThan(0), "the rule passes the 64-times legs at " + cargo + " kg");
            }
        }
    }
}
