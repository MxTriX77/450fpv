using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using NUnit.Framework.Internal;

namespace Fpv450.Sim.Tests
{
    // Assert.Multiple for Unity's NUnit: Unity ships NUnit 3.5 (com.unity.ext.nunit), and Assert.Multiple came in 3.6.
    // Every clause is checked, each failing one is written as Assert.That writes it (its message, then the expected and the
    // flown value), and the test then fails once with all of them. tools/unitynunit keeps 3.6-and-later APIs out of the build.
    public sealed class Clauses
    {
        readonly List<string> failures = new List<string>();

        public static void All(Action<Clauses> clauses)
        {
            var c = new Clauses();
            clauses(c);
            if (c.failures.Count == 0) return;
            var all = new StringBuilder($"{c.failures.Count} {(c.failures.Count == 1 ? "clause" : "clauses")} failed:");
            for (int k = 0; k < c.failures.Count; k++)
                all.Append($"\n  {k + 1}) ").Append(c.failures[k].TrimStart());
            Assert.Fail(all.ToString());
        }

        public void That<TActual>(TActual actual, IResolveConstraint expression, string message)
        {
            ConstraintResult result = expression.Resolve().ApplyTo(actual);
            if (result.IsSuccess) return;
            var writer = new TextMessageWriter(message);
            result.WriteMessageTo(writer);
            failures.Add(writer.ToString());
        }
    }
}
