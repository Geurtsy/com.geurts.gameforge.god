// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
using System.IO;
using System.Linq;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Tests
{
    public sealed class BuildForgeWindowTests
    {
        /// <summary>Opening the menu displays verified read-only ticks without running any installer or changing scene lists.</summary>
        [UnityTest]
        public IEnumerator OpeningBuildForgeShowsFourStepsWithoutChangingProjectContent()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string[] paths = { Path.Combine(root, ".gitignore"), Path.Combine(root, "AGENTS.md"),
                Path.Combine(root, BuildForgeSetup.BootScenePath), Path.Combine(root, BuildForgeSetup.DevelopmentScenePath) };
            var before = paths.Select(path => File.Exists(path) ? File.ReadAllBytes(path) : null).ToArray();
            var scenes = EditorBuildSettings.globalScenes.Select(scene => (scene.path, scene.enabled)).ToArray();
            BuildForgeWindow window = null;
            try
            {
                BuildForgeSetup.ShowBuildForge();
                window = Resources.FindObjectsOfTypeAll<BuildForgeWindow>().Single();
                for (int frame = 0; frame < 120 && window.rootVisualElement.Q<Toggle>("step-tick-3") == null; frame++) yield return null;
                for (int index = 0; index < 4; index++)
                {
                    var tick = window.rootVisualElement.Q<Toggle>("step-tick-" + index);
                    Assert.That(tick, Is.Not.Null, "Every setup step needs a visible tick.");
                    Assert.That(tick.enabledSelf, Is.False, "Completion cannot be set by clicking a checkbox.");
                    Assert.That(window.rootVisualElement.Q<Button>("step-action-" + index), Is.Not.Null);
                }
                Assert.That(window.rootVisualElement.Q<Button>("recheck-setup"), Is.Not.Null);
                Assert.That(window.rootVisualElement.Q<Button>("next-step"), Is.Not.Null);
                yield return null;
                for (int index = 0; index < paths.Length; index++)
                    Assert.That(File.Exists(paths[index]) ? File.ReadAllBytes(paths[index]) : null, Is.EqualTo(before[index]), paths[index]);
                Assert.That(EditorBuildSettings.globalScenes.Select(scene => (scene.path, scene.enabled)), Is.EqualTo(scenes));
            }
            finally { if (window) window.Close(); }
        }
    }
}
