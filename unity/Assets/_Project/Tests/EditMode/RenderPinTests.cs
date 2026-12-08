using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Fpv450.Tests.EditMode
{
    /// <summary>
    /// The render pin (r0-safety-net 3.2; look-baselines "The render settings are pinned line by line"): the render
    /// settings as <see cref="RenderPin"/> reads them now against the committed <c>Fixtures/render-pin.txt</c>, line by
    /// line, each moved line named with its committed value and its value now. Needs no GPU. The farmland's lines are left
    /// out, and said to be, when its local content is not linked (<c>pwsh tools/vendor/link.ps1</c>).
    /// </summary>
    public sealed class RenderPinTests
    {
        const int Shown = 50;

        [Test]
        public void Settings_AreTheCommittedLines()
        {
            List<string> now = RenderPin.Lines();
            foreach (string scene in RenderPin.NotCheckedScenes(now))
            {
                TestContext.Out.WriteLine($"{scene}: {RenderPin.NotChecked}, its local content is not linked (pwsh tools/vendor/link.ps1)");
                Debug.LogWarning($"[RenderPin] {scene} {RenderPin.NotChecked}: its local content is not linked");
            }
            List<string> moved = RenderPin.Differences(File.ReadAllLines(RenderPin.FilePath), now);
            if (moved.Count > 0)
                Assert.Fail($"{moved.Count} lines of the render pin moved ({RenderPin.FilePath}):\n" +
                            string.Join("\n", moved.Take(Shown)) + (moved.Count > Shown ? $"\n... and {moved.Count - Shown} more" : "") +
                            "\nA meant change is recorded again (-executeMethod Fpv450.RenderPin.Record), with its line in the ledger.");
        }

        [Test]
        public void Differences_NameTheKeyAndBothValues()
        {
            string[] committed = { "# a comment", "a = 1", "b = 2", "c = 3" };
            string[] now = { "a = 1", "b = 2.5", "d = 4" };
            Assert.That(RenderPin.Differences(committed, now), Is.EqualTo(new[]
            {
                "b: committed 2, now 2.5",
                "c: committed 3, now absent",
                "d: not in the pin, now 4",
            }));
        }

        [Test]
        public void Differences_LeaveOutASceneNotChecked()
        {
            string[] committed = { "scene.FarmLand = Assets/Farm_land/Scenes/FarmLand.unity", "scene.FarmLand.count.objects = 166", "scene.FarmLandB.x = 1" };
            string[] now = { $"scene.FarmLand = {RenderPin.NotChecked}: 3 of its references are not in the project", "scene.FarmLandB.x = 2" };
            Assert.That(RenderPin.NotCheckedScenes(now), Is.EqualTo(new[] { "scene.FarmLand" }));
            Assert.That(RenderPin.Differences(committed, now), Is.EqualTo(new[] { "scene.FarmLandB.x: committed 1, now 2" }));
        }
    }
}
