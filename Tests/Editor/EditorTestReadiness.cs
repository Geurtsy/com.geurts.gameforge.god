// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Waits for real Editor work triggered by asset fixtures without bypassing production operation guards.</summary>
    internal static class EditorTestReadiness
    {
        /// <summary>Waits for the Editor to finish import, compilation and other work before a fixture proceeds.</summary>
        /// <returns>The Editor update sequence that waits for idle.</returns>
        internal static IEnumerator WaitForIdle()
        {
            // Asset changes can schedule an import for the following Editor update.
            yield return null;
            double deadline = EditorApplication.timeSinceStartup + 60;
            while (Busy && EditorApplication.timeSinceStartup < deadline) yield return null;
            Assert.That(Busy, Is.False, "Editor fixture did not become idle. Compiling=" + EditorApplication.isCompiling +
                ", importing=" + EditorApplication.isUpdating + ", playing=" + EditorApplication.isPlayingOrWillChangePlaymode +
                ", packages=" + PackageOperations.instance.Busy + ", documentation=" + DocumentationBridge.IsBusy +
                ". " + DocumentationBridge.StatusMessage);
        }

        private static bool Busy => EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode || PackageOperations.instance.Busy || DocumentationBridge.IsBusy;
    }
}
