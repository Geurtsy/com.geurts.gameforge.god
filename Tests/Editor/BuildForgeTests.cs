// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Geurts.GameForge.God.Tests
{
    public sealed class BuildForgeTests
    {
        /// <summary>Repairs required build entries without changing unrelated scene state.</summary>
        [Test]
        public void SceneOrderingEnablesRequiredScenesAndPreservesOtherEntries()
        {
            var extra = new EditorBuildSettingsScene("Assets/Other.unity", false);
            var scenes = BuildForgeSetup.WithRequiredScenes(new[]
            {
                extra, new EditorBuildSettingsScene(BuildForgeSetup.DevelopmentScenePath, false),
                new EditorBuildSettingsScene(BuildForgeSetup.BootScenePath, false),
                new EditorBuildSettingsScene(BuildForgeSetup.DevelopmentScenePath, true)
            });
            Assert.That(scenes.Select(scene => scene.path), Is.EqualTo(new[] { BuildForgeSetup.BootScenePath, BuildForgeSetup.DevelopmentScenePath, extra.path }));
            Assert.That(scenes.Take(2).All(scene => scene.enabled), Is.True);
            Assert.That(scenes[2], Is.SameAs(extra));
            Assert.That(scenes[2].enabled, Is.False);
            var repeated = BuildForgeSetup.WithRequiredScenes(scenes);
            Assert.That(repeated.Select(scene => (scene.path, scene.enabled)), Is.EqualTo(scenes.Select(scene => (scene.path, scene.enabled))));
        }

        /// <summary>Rejects paths that could target another location or alias an existing directory.</summary>
        [TestCase("../outside")]
        [TestCase("Assets/../outside")]
        [TestCase("Assets//Folder")]
        [TestCase("Assets/Folder.")]
        [TestCase("Assets\\Folder")]
        [TestCase("C:/outside")]
        public void FolderPathsCannotEscapeOrUseAmbiguousNames(string path)
        {
            Assert.Throws<InvalidOperationException>(() => ForgeProjectLayout.SafePath(Path.GetTempPath(), path));
        }

        /// <summary>Requires a documentation definition that includes the scene baseline.</summary>
        [Test]
        public void OldOrIncompleteDocumentationCannotCreateProjectFolders()
        {
            Assert.Throws<InvalidOperationException>(() => ForgeProjectLayout.Parse(Path.GetTempPath(),
                "{\"schemaVersion\":\"1.0.0\",\"definitionVersion\":\"0.10.0\",\"managedFolderCount\":0,\"managedFolders\":[]}"));
            Assert.Throws<InvalidOperationException>(() => ForgeProjectLayout.Parse(Path.GetTempPath(), "{}"));
        }
    }
}
