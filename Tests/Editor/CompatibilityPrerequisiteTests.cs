// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.IO;
using NUnit.Framework;
using UnityEngine;
namespace Geurts.GameForge.God.Editor.Tests
{
    /// <summary>Checks the actual required independent source-preparation cohort before package mutation.</summary>
    public sealed class CompatibilityPrerequisiteTests
    {
        /// <summary>Delegates fresh admission of the real prepared source graph without changing project settings or installed source.</summary>
        [Test] public void ActualPreparedFixturePassesFreshRequiredToolAdmission()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (!File.Exists(Path.Combine(root, "ForgePrivateCompatibilityValidation.marker")))
                Assert.Ignore("Requires the explicitly prepared isolated licensed compatibility fixture.");
            string before = File.ReadAllText(Path.Combine(root, "ProjectSettings/ProjectSettings.asset"));
            Assert.That(BrickManagerController.ToolProblem(), Is.Null);
            Assert.That(File.ReadAllText(Path.Combine(root, "ProjectSettings/ProjectSettings.asset")), Is.EqualTo(before));
        }
    }
}
