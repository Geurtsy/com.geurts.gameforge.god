// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using NUnit.Framework;
using Geurts.GameForge.God.Editor;
namespace Geurts.GameForge.God.Tests
{
    /// <summary>Grouped queue validation must fail before dispatching any package mutation.</summary>
    public sealed class GroupedPackageOperationsTests
    {
        /// <summary>Restored legacy queues cannot dispatch; current manual groups retain their confirmed continuation.</summary>
        /// <param name="grouped">Whether Unity would receive a grouped installation.</param>
        /// <param name="confirmation">Missing legacy authority, current manual confirmation or a previous Editor session.</param>
        [TestCase(false, "legacy"), TestCase(true, "legacy"), TestCase(false, "current"), TestCase(true, "current"), TestCase(false, "previous"), TestCase(true, "previous")]
        [TestCase(false, "changed"), TestCase(true, "changed"), TestCase(false, "advanced"), TestCase(false, "revived")]
        public void ReloadRequiresRecordedManualConfirmation(bool grouped, string confirmation)
        {
            var queue = PackageOperations.instance;
            Assert.That(queue.Busy, Is.False, "The isolated fixture must have no unrelated package operation.");
            var field = typeof(PackageOperations).GetField("_record", BindingFlags.Instance | BindingFlags.NonPublic);
            var original = field.GetValue(queue);
            string path = Path.Combine(CatalogueService.ProjectRoot, "Library/GeurtsGameForge/operations.json");
            byte[] bytes = File.Exists(path) ? File.ReadAllBytes(path) : null;
            string previousSession = SessionState.GetString(PackageOperations.ConfirmationSessionKey, "");
            try
            {
                SessionState.EraseString(PackageOperations.ConfirmationSessionKey);
                var record = new OperationRecord { operationId = "legacy_opening", state = OPERATION_STATE.RUNNING,
                    groupedInstalls = grouped, confirmationPolicy = confirmation != "legacy" ? PackageOperations.ManualConfirmationPolicy : null,
                    confirmationSession = "confirmation_fixture" };
                record.jobs.Add(new PackageJob { id = BrickHost.GodId, name = "God", updating = true });
                if (confirmation == "revived") record.dispatched = true;
                if (confirmation == "current" || confirmation == "changed" || confirmation == "advanced" || confirmation == "revived")
                    PackageOperations.RememberConfirmation(record);
                if (confirmation == "changed") record.jobs[0].source = "https://example.test/other.git";
                if (confirmation == "advanced") record.index = 1;
                if (confirmation == "revived") record.dispatched = false;
                record = UnityEngine.JsonUtility.FromJson<OperationRecord>(UnityEngine.JsonUtility.ToJson(record));
                field.SetValue(queue, record);
                typeof(PackageOperations).GetMethod("Resume", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(queue, null);
                Assert.That(record.state, Is.EqualTo(confirmation == "current" ? OPERATION_STATE.RUNNING : OPERATION_STATE.FAILED));
                Assert.That(record.dispatched, Is.False);
                Assert.That(EditorApplication.update?.GetInvocationList().Count(callback =>
                    ReferenceEquals(callback.Target, queue) && callback.Method.Name == "Poll") ?? 0,
                    Is.EqualTo(confirmation == "current" ? 1 : 0), "Idle and refused queues leave no per-frame callback.");
                Assert.That(record.jobs.Count, Is.EqualTo(1), "Preserve the reviewed target list for a fresh explicit action.");
                if (confirmation != "current")
                {
                    Assert.That(record.message, Does.Contain("explicit user confirmation"));
                    typeof(PackageOperations).GetMethod("Poll", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(queue, null);
                    Assert.That(record.dispatched, Is.False);
                }
            }
            finally
            {
                field.SetValue(queue, original);
                typeof(PackageOperations).GetMethod("Resume", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(queue, null);
                SessionState.SetString(PackageOperations.ConfirmationSessionKey, previousSession);
                if (bytes != null) File.WriteAllBytes(path, bytes); else if (File.Exists(path)) File.Delete(path);
            }
        }

        /// <summary>Records an already completed legacy Unity request and prevents a second unconfirmed dispatch.</summary>
        [Test]
        public void VerifiedLegacyRequestDoesNotAuthorizeRemainingWork()
        {
            var queue = PackageOperations.instance;
            Assert.That(queue.Busy, Is.False);
            var installed = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(BrickHost).Assembly);
            Assert.That(installed?.git?.hash, Is.Not.Null.And.Not.Empty);
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var field = typeof(PackageOperations).GetField("_record", instance);
            var resume = typeof(PackageOperations).GetMethod("Resume", instance);
            var original = field.GetValue(queue);
            string path = Path.Combine(CatalogueService.ProjectRoot, "Library/GeurtsGameForge/operations.json");
            byte[] originalBytes = File.Exists(path) ? File.ReadAllBytes(path) : null;
            string originalConfirmation = SessionState.GetString(PackageOperations.ConfirmationSessionKey, "");
            var record = new OperationRecord { operationId = "legacy_active", dispatched = true, state = OPERATION_STATE.RUNNING };
            record.jobs.Add(new PackageJob { id = installed.name, name = installed.displayName,
                version = installed.version, commit = installed.git.hash });
            record.jobs.Add(new PackageJob { id = "com.geurts.gameforge.fixture-pending", name = "Pending fixture target" });
            try
            {
                field.SetValue(queue, record);
                resume.Invoke(queue, null);
                Assert.That(record.state, Is.EqualTo(OPERATION_STATE.FAILED));
                Assert.That(record.index, Is.EqualTo(1));
                Assert.That(record.dispatched, Is.False);
                Assert.That(record.history[0], Does.Contain("Verified the package result"));
                Assert.That(record.message, Does.Contain("remaining packages require a new explicit confirmation"));
                Assert.That(EditorApplication.update?.GetInvocationList().Any(callback =>
                    ReferenceEquals(callback.Target, queue) && callback.Method.Name == "Poll") ?? false, Is.False);
            }
            finally
            {
                field.SetValue(queue, original);
                resume.Invoke(queue, null);
                SessionState.SetString(PackageOperations.ConfirmationSessionKey, originalConfirmation);
                if (originalBytes != null) File.WriteAllBytes(path, originalBytes); else if (File.Exists(path)) File.Delete(path);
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
