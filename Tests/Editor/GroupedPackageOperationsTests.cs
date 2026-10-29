// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Geurts.GameForge.God.Editor;
namespace Geurts.GameForge.God.Tests
{
    /// <summary>Grouped queue validation must fail before dispatching any package mutation.</summary>
    public sealed class GroupedPackageOperationsTests
    {
        /// <summary>Restored legacy queues cannot dispatch; current manual groups retain their confirmed continuation.</summary>
        /// <param name="grouped">Whether Unity would receive a grouped installation.</param>
        /// <param name="confirmed">Whether this release recorded an explicit confirmed user action.</param>
        [TestCase(false, false), TestCase(true, false), TestCase(false, true), TestCase(true, true)]
        public void ReloadRequiresRecordedManualConfirmation(bool grouped, bool confirmed)
        {
            var queue = PackageOperations.instance;
            Assert.That(queue.Busy, Is.False, "The isolated fixture must have no unrelated package operation.");
            var field = typeof(PackageOperations).GetField("_record", BindingFlags.Instance | BindingFlags.NonPublic);
            var original = field.GetValue(queue);
            string path = Path.Combine(CatalogueService.ProjectRoot, "Library/GeurtsGameForge/operations.json");
            byte[] bytes = File.Exists(path) ? File.ReadAllBytes(path) : null;
            try
            {
                var record = new OperationRecord { operationId = "legacy_opening", state = OPERATION_STATE.RUNNING,
                    groupedInstalls = grouped, confirmationPolicy = confirmed ? PackageOperations.ManualConfirmationPolicy : null };
                record.jobs.Add(new PackageJob { id = BrickHost.GodId, name = "God", updating = true });
                field.SetValue(queue, record);
                typeof(PackageOperations).GetMethod("Resume", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(queue, null);
                Assert.That(record.state, Is.EqualTo(confirmed ? OPERATION_STATE.RUNNING : OPERATION_STATE.FAILED));
                Assert.That(record.dispatched, Is.False);
                Assert.That(record.jobs.Count, Is.EqualTo(1), "Preserve the reviewed target list for a fresh explicit action.");
                if (!confirmed)
                {
                    Assert.That(record.message, Does.Contain("explicit user confirmation"));
                    typeof(PackageOperations).GetMethod("Poll", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(queue, null);
                    Assert.That(record.dispatched, Is.False);
                }
            }
            finally
            {
                field.SetValue(queue, original);
                if (bytes != null) File.WriteAllBytes(path, bytes); else if (File.Exists(path)) File.Delete(path);
            }
        }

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
