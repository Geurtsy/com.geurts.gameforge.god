// IMPORTANT: This script must comply with the manifest-selected Geurts Technical and Folder Structure techniques.
using System;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor.PackageManager;

namespace Geurts.GameForge.God.Tests
{
    public sealed class LocalPackageUpdateTests
    {
        private const string Commit = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private static PackageJob Job(string version, string source = null) => new PackageJob {
            id = "com.geurts.gameforge.documentation", version = version, commit = Commit,
            source = source ?? "https://github.com/Geurtsy/com.geurts.gameforge.documentation.git#" + Commit };

        [TestCase(PackageSource.Local)] [TestCase(PackageSource.Embedded)] [TestCase(PackageSource.Registry)]
        public void NonGitInstallationCannotBeReplaced(PackageSource source)
        {
            var installed = UpdateStatusTests.Package("0.18.0", null, "file:source", source);
            Assert.That(() => PackageOperations.ValidateInstall(Job("0.20.0"), installed), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("Only Git"));
        }
        [Test] public void OlderGitReleaseCannotReplaceNewerInstallation()
        {
            var installed = UpdateStatusTests.Package("0.18.0", Commit);
            Assert.That(() => PackageOperations.ValidateInstall(Job("0.17.1"), installed), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("Downgrades"));
            Assert.DoesNotThrow(() => PackageOperations.ValidateInstall(Job("0.20.0"), installed));
        }
        [TestCase("file:C:/source")] [TestCase("file:C:/fixture.tgz")]
        [TestCase("https://github.com/Geurtsy/com.geurts.gameforge.documentation.git#main")]
        public void UnpinnedAndLocalJobsAreRejected(string source)
        { Assert.Throws<InvalidOperationException>(() => PackageOperations.ValidateInstall(Job("0.20.0", source), null)); }
        [Test] public void StaleAvailableStateCannotEnableDowngrade()
        {
            var entry = new BrickEntry { Installed = UpdateStatusTests.Package("0.18.0", Commit),
                AvailableVersion = "0.17.1", TargetSource = Job("0.17.1").source, UpdateState = UPDATE_STATE.AVAILABLE };
            Assert.That(entry.CanUpdate, Is.False);
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry), Does.Contain("Downgrades"));
        }
        [TestCase("registry", "com.geurts.gameforge.documentation@0.20.0")]
        [TestCase("tarball", "file:C:/fixture.tgz")]
        public void CatalogueRejectsNonGitSources(string kind, string source)
        { Assert.That(BrickCatalogue.ValidSource(new CatalogueEntry { sourceKind = kind, source = source, version = "0.20.0", developmentOnly = true }), Is.False); }
    }
}
