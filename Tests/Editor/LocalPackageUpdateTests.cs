// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.TestTools;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Tests
{
    public sealed class LocalPackageUpdateTests
    {
        private const string Id = "com.geurts.gameforge.documentation";
        private string _root;
        [UnitySetUp] public IEnumerator WaitForEditor() => EditorTestReadiness.WaitForIdle();

        [SetUp] public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "GeurtsLocalPackageUpdate-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }
        [TearDown] public void TearDown()
        {
            Directory.Delete(_root, true);
        }
        private string Source(string name, string version = "0.5.2")
        {
            string path = Path.Combine(_root, name); Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path, "package.json"), "{\"name\":\"" + Id + "\",\"version\":\"" + version + "\"}");
            return path;
        }
        private BrickEntry Local(string path)
        {
            var package = UpdateStatusTests.Package("0.5.2", null, "file:" + path, PackageSource.Local);
            typeof(PackageInfo).GetField("m_ResolvedPath", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(package, path);
            return new BrickEntry { Installed = package, Catalogue = new CatalogueEntry { id = Id, name = "Geurts Game Forge Documentation", released = true, version = "0.5.1", sourceKind = "git" },
                TargetSource = "https://github.com/Geurtsy/com.geurts.gameforge.documentation.git#" + new string('a', 40), TargetCommit = new string('a', 40), AvailableVersion = "0.5.1", UpdateState = UPDATE_STATE.LOCAL_DEVELOPMENT };
        }

        [Test] public void LocalUpdateWarnsAboutExactFolderAndCancelDoesNotOverwrite()
        {
            string path = Source("local"); File.WriteAllText(Path.Combine(path, "edit.txt"), "local change");
            var controller = new BrickManagerController();
            bool asked = false;
            controller.Confirm = (title, text, yes, no) =>
            {
                asked = true; Assert.That(text, Does.Contain("This will overwrite local changes"));
                Assert.That(text, Does.Contain(path)); Assert.That(text, Does.Contain("0.5.2 → 0.5.1"));
                Assert.That(yes, Is.EqualTo("Overwrite local changes")); Assert.That(no, Is.EqualTo("Cancel")); return false;
            };
            var entry = Local(path); controller.Entries.Clear(); controller.Entries.Add(entry);
            controller.InstallOrUpdate(new[] { entry }, true);
            Assert.That(asked, Is.True, controller.Message);
            Assert.That(File.ReadAllText(Path.Combine(path, "edit.txt")), Is.EqualTo("local change"));
            Assert.That(PackageOperations.instance.Busy, Is.False);
        }

        [Test] public void OverwriteReplacesEditsAndExtraFilesButPreservesGitAndSiblingPackages()
        {
            string target = Source("local"), published = Source("published", "0.5.3");
            File.WriteAllText(Path.Combine(target, "edited.cs"), "local");
            Directory.CreateDirectory(Path.Combine(target, "extra")); File.WriteAllText(Path.Combine(target, "extra", "untracked.txt"), "discard");
            File.WriteAllText(Path.Combine(target, ".git"), "gitdir: metadata elsewhere");
            string sibling = Source("sibling");
            File.WriteAllText(Path.Combine(published, "edited.cs"), "published");
            LocalPackageOverwrite.Apply(published, target, Id, "0.5.3");
            Assert.That(File.ReadAllText(Path.Combine(target, "edited.cs")), Is.EqualTo("published"));
            Assert.That(Directory.Exists(Path.Combine(target, "extra")), Is.False);
            Assert.That(File.ReadAllText(Path.Combine(target, ".git")), Is.EqualTo("gitdir: metadata elsewhere"));
            Assert.That(File.Exists(Path.Combine(sibling, "package.json")), Is.True);
            Assert.That(File.ReadAllText(Path.Combine(target, "package.json")), Is.EqualTo(File.ReadAllText(Path.Combine(published, "package.json"))));
        }

        [Test] public void InvalidReleaseAndOverlappingPathsFailBeforeDeletingLocalFiles()
        {
            string target = Source("local"), source = Source("published");
            File.WriteAllText(Path.Combine(target, "keep.txt"), "keep");
            Assert.Throws<InvalidDataException>(() => LocalPackageOverwrite.Apply(source, target, Id, "9.9.9"));
            Assert.Throws<InvalidOperationException>(() => LocalPackageOverwrite.Apply(target, target, Id, "0.5.2"));
            Assert.Throws<InvalidDataException>(() => LocalPackageOverwrite.ValidateTarget(target, "com.geurts.gameforge.wrong"));
            Assert.That(File.ReadAllText(Path.Combine(target, "keep.txt")), Is.EqualTo("keep"));
        }

        [Test] public void PublishedLocalUpdateRequiresSuccessfulCheck()
        {
            var entry = Local(Source("local"));
            Assert.That(BrickManagerController.CanUsePublished(entry), Is.True);
            entry.UpdateState = UPDATE_STATE.FAILED;
            Assert.That(BrickManagerController.CanUsePublished(entry), Is.False);
        }
    }
}
