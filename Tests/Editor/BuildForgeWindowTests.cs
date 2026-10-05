// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        [UnityTest] public IEnumerator OpeningShowsScopedFoundationAndBootstrapWithoutMutation()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string[] paths = { ".gitignore", ".gitattributes", "AGENTS.md", BuildForgeSetup.BootScenePath, BuildForgeSetup.DevelopmentScenePath, "Docs/GameDesign/GameDesignManifest.md" };
            var before = paths.Select(path => File.Exists(Path.Combine(root, path)) ? File.ReadAllBytes(Path.Combine(root, path)) : null).ToArray();
            var scenes = EditorBuildSettings.globalScenes.Select(scene => (scene.path, scene.enabled)).ToArray();
            BuildForgeWindow window = null;
            try
            {
                BuildForgeWindow.ShowWindow(); window = Resources.FindObjectsOfTypeAll<BuildForgeWindow>().Single();
                for (int i = 0; i < 120 && window.rootVisualElement.Q<Toggle>("step-tick-0") == null; i++) yield return null;
                var tick = window.rootVisualElement.Q<Toggle>("step-tick-0"); Assert.That(tick, Is.Not.Null); Assert.That(tick.enabledSelf, Is.False);
                Assert.That(window.rootVisualElement.Q<VisualElement>("foundation-status"), Is.Not.Null);
                Assert.That(window.rootVisualElement.Q<Button>("refresh-catalogue"), Is.Not.Null);
                Assert.That(window.rootVisualElement.Q<Button>("import-game-design"), Is.Null);
                Assert.That(window.rootVisualElement.Q<Button>("implant-console"), Is.Null);
                for (int i = 0; i < paths.Length; i++) Assert.That(File.Exists(Path.Combine(root, paths[i])) ? File.ReadAllBytes(Path.Combine(root, paths[i])) : null, Is.EqualTo(before[i]), paths[i]);
                Assert.That(EditorBuildSettings.globalScenes.Select(scene => (scene.path, scene.enabled)), Is.EqualTo(scenes));
            }
            finally { if (window) window.Close(); }
        }
    }
}
