// IMPORTANT: This script must comply with the manifest-selected Geurts Technical and Folder Structure techniques.
using System;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor.PackageManager;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Local Package Update behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class LocalPackageUpdateTests
    {
        private const string Commit = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        /// <summary>Creates a pinned documentation package update job for local update tests.</summary>
        /// <param name="version">The requested package version.</param>
        /// <param name="source">An optional source override.</param>
        /// <returns>The update job with the fixture commit.</returns>
        private static PackageJob Job(string version, string source = null) => new PackageJob {
            id = "com.geurts.gameforge.documentation", version = version, commit = Commit,
            source = source ?? "https://github.com/Geurtsy/com.geurts.gameforge.commandments.git#" + Commit };

        /// <summary>Asserts non Git Installation Cannot Be Replaced using isolated fixture state.</summary>
        /// <param name="source">Caller-supplied PackageSource input selecting the source for this operation.</param>
        [TestCase(PackageSource.Local)] [TestCase(PackageSource.Embedded)] [TestCase(PackageSource.Registry)]
        public void NonGitInstallationCannotBeReplaced(PackageSource source)
        {
            var installed = UpdateStatusTests.Package("0.18.0", null, "file:source", source);
            Assert.That(() => PackageOperations.ValidateInstall(Job("0.20.0"), installed), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("Only Git"));
        }
        /// <summary>Asserts older Git Release Cannot Replace Newer Installation using isolated fixture state.</summary>
        [Test] public void OlderGitReleaseCannotReplaceNewerInstallation()
        {
            var installed = UpdateStatusTests.Package("0.18.0", Commit);
            Assert.That(() => PackageOperations.ValidateInstall(Job("0.17.1"), installed), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("Downgrades"));
            Assert.DoesNotThrow(() => PackageOperations.ValidateInstall(Job("0.20.0"), installed));
        }
        /// <summary>Asserts unpinned And Local Jobs Are Rejected using isolated fixture state.</summary>
        /// <param name="source">Caller-supplied string input selecting the source for this operation.</param>
        [TestCase("file:C:/source")] [TestCase("file:C:/fixture.tgz")]
        [TestCase("https://github.com/Geurtsy/com.geurts.gameforge.commandments.git#main")]
        public void UnpinnedAndLocalJobsAreRejected(string source)
        { Assert.Throws<InvalidOperationException>(() => PackageOperations.ValidateInstall(Job("0.20.0", source), null)); }
        /// <summary>Asserts stale Available State Cannot Enable Downgrade using isolated fixture state.</summary>
        [Test] public void StaleAvailableStateCannotEnableDowngrade()
        {
            var entry = new BrickEntry { Installed = UpdateStatusTests.Package("0.18.0", Commit),
                AvailableVersion = "0.17.1", TargetSource = Job("0.17.1").source, UpdateState = UPDATE_STATE.AVAILABLE };
            Assert.That(entry.CanUpdate, Is.False);
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry), Does.Contain("Downgrades"));
        }
        /// <summary>Asserts catalogue Rejects Non Git Sources using isolated fixture state.</summary>
        /// <param name="kind">Caller-supplied string input selecting the kind for this operation.</param>
        /// <param name="source">Caller-supplied string input selecting the source for this operation.</param>
        [TestCase("registry", "com.geurts.gameforge.documentation@0.20.0")]
        [TestCase("tarball", "file:C:/fixture.tgz")]
        public void CatalogueRejectsNonGitSources(string kind, string source)
        { Assert.That(BrickCatalogue.ValidSource(new CatalogueEntry { sourceKind = kind, source = source, version = "0.20.0", developmentOnly = true }), Is.False); }
    }
}
