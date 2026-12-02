// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Build Forge behavior with isolated inputs and owned fixture cleanup.</summary>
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

        /// <summary>A completion tick requires the enabled baseline and rejects duplicate or reordered entries.</summary>
        [Test]
        public void SceneCompletionRejectsMissingDisabledReorderedAndDuplicateEntries()
        {
            var baseline = BuildForgeSetup.WithRequiredScenes(Array.Empty<EditorBuildSettingsScene>());
            Assert.That(BuildForgeSetup.HasRequiredScenes(baseline), Is.True);
            Assert.That(BuildForgeSetup.HasRequiredScenes(null), Is.False);
            Assert.That(BuildForgeSetup.HasRequiredScenes(baseline.Take(1).ToArray()), Is.False);
            Assert.That(BuildForgeSetup.HasRequiredScenes(baseline.Reverse().ToArray()), Is.False);
            Assert.That(BuildForgeSetup.HasRequiredScenes(baseline.Concat(new[]
                { new EditorBuildSettingsScene(BuildForgeSetup.BootScenePath.ToUpperInvariant(), false) }).ToArray()), Is.False);
            baseline[1].enabled = false;
            Assert.That(BuildForgeSetup.HasRequiredScenes(baseline), Is.False);
        }

        /// <summary>Folder progress reflects current disk state without creating missing folders or accepting blocking files.</summary>
        [Test]
        public void FolderCompletionIsReadOnlyAndDetectsLaterRemoval()
        {
            string root = Path.Combine(Path.GetTempPath(), "ForgeFolderStatus" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string assets = Path.Combine(root, "Assets");
            var folders = new[] { "Assets", "Assets/_Project" };
            try
            {
                Assert.That(ForgeProjectLayout.Complete(root, folders, out string missing), Is.False);
                Assert.That(missing, Does.Contain("2 of 2"));
                Assert.That(Directory.Exists(assets), Is.False, "Reading setup status must not create folders.");
                Directory.CreateDirectory(Path.Combine(assets, "_Project"));
                Assert.That(ForgeProjectLayout.Complete(root, folders, out _), Is.True);
                Directory.Delete(Path.Combine(assets, "_Project"));
                Assert.That(ForgeProjectLayout.Complete(root, folders, out _), Is.False);
                File.WriteAllText(Path.Combine(assets, "_Project"), "Preserve existing content");
                Assert.Throws<InvalidOperationException>(() => ForgeProjectLayout.Complete(root, folders, out _));
                Assert.That(File.ReadAllText(Path.Combine(assets, "_Project")), Is.EqualTo("Preserve existing content"));
            }
            finally { Directory.Delete(root, true); }
        }

        /// <summary>Rejects paths that could target another location or alias an existing directory.</summary>
        /// <param name="path">Explicit destination or lookup path interpreted by this owner&apos;s documented asset or filesystem contract.</param>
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

        /// <summary>Resolves an exact folder spelling and refuses an existing case-only alias.</summary>
        [Test]
        public void ExistingFolderCasingIsPreserved()
        {
            string root = Path.Combine(Path.GetTempPath(), "ForgePathCase" + Guid.NewGuid().ToString("N"));
            string actual = Path.Combine(root, "AssetSource");
            Directory.CreateDirectory(actual);
            try
            {
                Assert.That(ForgeProjectLayout.SafePath(root, "AssetSource"), Is.EqualTo(actual));
                var conflict = Assert.Throws<InvalidOperationException>(() => ForgeProjectLayout.SafePath(root, "assetsource"));
                Assert.That(conflict.Message, Is.EqualTo("Existing path differs only in case: " + actual));
            }
            finally
            {
                Directory.Delete(actual);
                Directory.Delete(root);
            }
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
