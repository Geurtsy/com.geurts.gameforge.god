// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using NUnit.Framework;
using Geurts.GameForge.God.Editor;
namespace Geurts.GameForge.God.Tests
{
    /// <summary>Grouped queue validation must fail before dispatching any package mutation.</summary>
    public sealed class GroupedPackageOperationsTests
    {
        /// <summary>Duplicate identities and removals cannot enter a grouped install.</summary>
        [Test]
        public void GroupRejectsDuplicateIdentityAndRemovalBeforeDispatch()
        {
            if (PackageOperations.instance.Busy) Assert.Ignore("An unrelated operation owns the queue.");
            var job = new PackageJob { id = "com.geurts.gameforge.test", remove = true };
            Assert.Throws<ArgumentException>(() => PackageOperations.instance.BeginTogether(new[] { job }, true));
            job.remove = false;
            Assert.Throws<ArgumentException>(() => PackageOperations.instance.BeginTogether(new[] { job, job }, true));
            Assert.That(PackageOperations.instance.Busy, Is.False);
        }
        /// <summary>Malformed immutable source identity cannot start a package request.</summary>
        [Test]
        public void GroupRejectsUnverifiedSourcesBeforeDispatch()
        {
            if (PackageOperations.instance.Busy) Assert.Ignore("An unrelated operation owns the queue.");
            Assert.Throws<InvalidOperationException>(() => PackageOperations.instance.BeginTogether(new[] { new PackageJob { id = "com.geurts.gameforge.test", version = "1.0.0", source = "https://example.test/source.git#main" } }, true));
            Assert.That(PackageOperations.instance.Busy, Is.False);
        }
    }
}
