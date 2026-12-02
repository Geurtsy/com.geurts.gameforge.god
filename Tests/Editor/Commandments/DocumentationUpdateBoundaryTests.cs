// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Editor.Commandments.Tests
{
    /// <summary>Exercises delayed confirmed replacement, comparison-only checks and optional capture without touching a live project.</summary>
    internal sealed class DocumentationUpdateBoundaryTests
    {
        private string _root, _project, _candidate, _reason;
        private DocumentationUpdateService _original;
        private DeferredTransport _transport;
        private MemoryCommitStore _store;
        private bool _restoreHost;

        /// <summary>Installs valid baseline content in a disposable project and substitutes only the controller's fixture service.</summary>
        /// <returns>The task completing baseline installation before the check starts.</returns>
        [SetUp]
        public async Task SetUp()
        {
            _restoreHost = BrickHost.Current != null;
            BrickHost.Shutdown();
            _reason = null;
            DocumentationUpdaterController.OutcomeDialogForTests = (title, message) => { };
            _root = Path.Combine(Path.GetTempPath(), "GFUpdate-" + Guid.NewGuid().ToString("N"));
            _project = Path.Combine(_root, "Project"); _candidate = Path.Combine(_root, "Candidate");
            Directory.CreateDirectory(Path.Combine(_project, "Assets")); Directory.CreateDirectory(_candidate);
            DocumentationUpdateServiceTests.CandidateFixture.Write(_candidate, "baseline guidance", "baseline route");
            _transport = new DeferredTransport(_candidate); _store = new MemoryCommitStore();
            var service = new DocumentationUpdateService(_project, _transport, _store);
            using (var prepared = await service.PrepareLatestAsync(CancellationToken.None)) service.Apply(prepared);
            _original = DocumentationUpdaterController.Service;
            DocumentationUpdaterController.Service = service;
            DocumentationUpdaterController.ReadinessForTests = () => _reason;
            _transport.Head = new string('b', 40);
        }

        /// <summary>Restores controller ownership and removes only the disposable fixture.</summary>
        [TearDown]
        public void TearDown()
        {
            DocumentationUpdaterController.Service = _original;
            DocumentationUpdaterController.ReadinessForTests = null;
            DocumentationUpdaterController.OutcomeDialogForTests = null;
            DocumentationUpdaterController.ConfirmForTests = null;
            DocumentationFileOperations.DeleteDirectoryBestEffort(_root);
            if (_restoreHost) BrickHost.Initialize();
        }

        /// <summary>Rechecks each injected readiness dimension after an asynchronous download on the confirmed manual path.</summary>
        /// <param name="state">The owner or Unity condition that becomes unavailable during acquisition.</param>
        /// <returns>The task completing the stopped-replacement and preservation assertions.</returns>
        [TestCase("module")]
        [TestCase("tools")]
        [TestCase("owner")]
        [TestCase("package")]
        [TestCase("compilation")]
        [TestCase("play")]
        [TestCase("import")]
        [TestCase("build")]
        public async Task ChangedReadinessDuringDownloadPreservesEveryTarget(string state)
        {
            var before = Snapshot(); _transport.DelayDownload = true;
            Task update = RunManualUpdate();
            Assert.That(_transport.Pending, Is.True);
            Assert.That(DocumentationUpdaterController.IsInstalling, Is.True);
            _reason = ReasonFor(state);
            _transport.ReleaseDownload();
            await update;
            Assert.That(Snapshot(), Is.EqualTo(before));
            Assert.That(_store.Commit, Is.EqualTo(new string('a', 40)));
            Assert.That(DocumentationUpdaterController.StatusMessage, Does.Contain("stopped before replacement").And.Contain(_reason));
            Assert.That(DocumentationUpdaterController.IsBusy, Is.False);
            Assert.That(Directory.Exists(_transport.WorkingDirectory), Is.False, "Owned staging content must be released after stopping.");
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>Permits a normal manual replacement despite the controller's own installation busy flag.</summary>
        /// <returns>The task completing the successful delayed replacement.</returns>
        [Test]
        public async Task ReadyManualUpdateIsNotBlockedByItsOwnInstallation()
        {
            _transport.DelayDownload = true;
            Task update = RunManualUpdate();
            Assert.That(DocumentationUpdaterController.IsBusy, Is.True);
            _transport.ReleaseDownload(); await update;
            Assert.That(_store.Commit, Is.EqualTo(_transport.Head));
            Assert.That(DocumentationUpdaterController.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.CURRENT));
            Assert.That(DocumentationUpdaterController.IsBusy, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>Checks equal commits while the managed manifest cannot be opened, then while it is missing.</summary>
        /// <returns>The task completing both read-only metadata comparisons.</returns>
        [Test]
        public async Task MetadataComparisonIgnoresLockedAndMissingManagedManifest()
        {
            _transport.Head = _store.Commit;
            string manifest = Path.Combine(_project, DocumentationPackageConstants.ManagedDocumentationDirectory, GitVersionMetadata.ManifestPath);
            using (var exclusive = new FileStream(manifest, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                await DocumentationUpdaterController.CheckForUpdatesAsync(false);
                Assert.That(DocumentationUpdaterController.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.CURRENT));
            }
            File.Delete(manifest);
            await DocumentationUpdaterController.CheckForUpdatesAsync(false);
            Assert.That(DocumentationUpdaterController.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.CURRENT));
            Assert.That(_transport.Downloads, Is.EqualTo(1), "A metadata check must never acquire an archive.");
        }

        /// <summary>Keeps matching source commits current when optional remote version text is unavailable.</summary>
        /// <returns>The task completing the comparison without an archive or managed-target read.</returns>
        [Test]
        public async Task OptionalVersionDisplayFailureDoesNotInvalidateMatchingCommit()
        {
            _transport.Head = _store.Commit;
            _transport.VersionFailure = new IOException("version display unavailable");
            await DocumentationUpdaterController.CheckForUpdatesAsync(false);
            Assert.That(DocumentationUpdaterController.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.CURRENT));
            Assert.That(DocumentationUpdaterController.Status.AvailableVersion, Is.EqualTo("Unavailable"));
            Assert.That(_transport.Downloads, Is.EqualTo(1));
        }

        /// <summary>Delivers one owned result at the correct severity through an active provider, without Unity fallback or mirroring.</summary>
        /// <param name="outcome">The successful, blocked, preference-warning or failed acquisition result to exercise.</param>
        /// <returns>The task completing the capture and independently visible status assertions.</returns>
        [TestCase("success"), TestCase("blocked"), TestCase("warning"), TestCase("failure")]
        public async Task ActiveCaptureReceivesExactlyOneOwnedOutcome(string outcome)
        {
            var capture = new RecordingCapture();
            using (ForgeLog.Attach(capture))
            {
                if (outcome == "blocked")
                    DocumentationUpdaterController.ConfirmForTests = () => { _reason = ReasonFor("owner"); return true; };
                if (outcome == "warning") _store.WriteFailure = new IOException("preference fixture failure");
                if (outcome == "failure") _transport.DownloadFailure = new IOException("download fixture failure");
                await RunManualUpdate();
                Assert.That(capture.Messages.Count, Is.EqualTo(1));
                var message = capture.Messages.Single();
                Assert.That(message.Topics, Does.Contain("Commandments"));
                Assert.That(message.Audience, Is.EqualTo(FORGE_AUDIENCE.DEVELOPER));
                Assert.That(message.Severity, Is.EqualTo(outcome == "success" ? FORGE_SEVERITY.INFO :
                    outcome == "failure" ? FORGE_SEVERITY.ERROR : FORGE_SEVERITY.WARNING));
                if (outcome == "failure") Assert.That(message.Details, Does.Contain("download fixture failure"));
                if (outcome == "success") Assert.That(_store.Commit, Is.EqualTo(_transport.Head));
                if (outcome == "warning") Assert.That(DocumentationUpdaterController.StatusMessage, Does.Contain("preference fixture failure"));
                if (outcome == "failure" || outcome == "blocked") Assert.That(DocumentationUpdaterController.Status.Failed, Is.True);
                Assert.That(DocumentationUpdaterController.StatusMessage, Is.Not.Empty);
            }
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>Keeps a failed operation visible when no capture provider is active, without emitting Unity output.</summary>
        /// <returns>The task completing the failure and preservation assertions.</returns>
        [Test]
        public async Task AbsentCaptureRetainsFailureStatusWithoutFallback()
        {
            Assert.That(ForgeLog.CaptureAvailable, Is.False);
            var before = Snapshot(); _transport.DownloadFailure = new IOException("offline fixture failure");
            await RunManualUpdate();
            Assert.That(DocumentationUpdaterController.Status.Failed, Is.True);
            Assert.That(DocumentationUpdaterController.StatusMessage, Does.Contain("offline fixture failure"));
            Assert.That(Snapshot(), Is.EqualTo(before));
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>Drives the actual current-action confirmation before any fixture acquisition.</summary>
        /// <returns>The task for the one confirmed replacement, if admitted.</returns>
        private static Task RunManualUpdate()
        {
            var previous = DocumentationUpdaterController.ConfirmForTests;
            DocumentationUpdaterController.ConfirmForTests ??= () => true;
            try
            {
                DocumentationUpdaterController.ConfirmAndUpdate();
                return DocumentationUpdaterController.RunConfirmedUpdateAsync();
            }
            finally { DocumentationUpdaterController.ConfirmForTests = previous; }
        }

        /// <summary>Verifies no work begins without an accepted current confirmation and that it is consumed once.</summary>
        /// <returns>The task completing the cancellation and single-acquisition assertions.</returns>
        [Test]
        public async Task ConfirmationIsRequiredAndConsumedOnce()
        {
            int before = _transport.Downloads;
            await DocumentationUpdaterController.RunConfirmedUpdateAsync();
            DocumentationUpdaterController.ConfirmForTests = () => false;
            await RunManualUpdate();
            Assert.That(_transport.Downloads, Is.EqualTo(before));

            DocumentationUpdaterController.ConfirmForTests = () => true;
            _transport.DelayDownload = true;
            Task update = RunManualUpdate();
            await DocumentationUpdaterController.RunConfirmedUpdateAsync();
            Assert.That(_transport.Downloads, Is.EqualTo(before + 1));
            _transport.ReleaseDownload();
            await update;
        }

        /// <summary>Obtains the production readiness explanation for a named fixture blocker.</summary>
        /// <param name="state">The controlled readiness condition.</param>
        /// <returns>The visible blocking reason.</returns>
        private static string ReasonFor(string state) => DocumentationUpdaterController.EvaluateReadiness(
            state != "module", state != "tools", state == "owner" ? "External owner started work." : null,
            state == "package", state == "compilation", state == "play" || state == "import" || state == "build");
        /// <summary>Captures every fixture file's identity and bytes for preservation comparisons.</summary>
        /// <returns>The deterministically ordered project snapshot.</returns>
        private string[] Snapshot() => Directory.GetFiles(_project, "*", SearchOption.AllDirectories).OrderBy(path => path)
            .Select(path => path.Substring(_project.Length) + ":" + Convert.ToBase64String(File.ReadAllBytes(path)) + ":" + File.GetLastWriteTimeUtc(path).Ticks).ToArray();

        /// <summary>Keeps a comparison commit and optional write failure in the test process.</summary>
        private sealed class MemoryCommitStore : IProjectInstallCommitStore
        {
            internal string Commit;
            internal Exception WriteFailure;
            /// <summary>Reads only the fixture's external comparison value.</summary>
            /// <returns>The last verified installed commit, or null before installation.</returns>
            public string Read() => Commit;
            /// <summary>Stores the comparison value after verification or simulates a preference failure.</summary>
            /// <param name="commit">The exact verified installed commit.</param>
            public void Write(string commit) { if (WriteFailure != null) throw WriteFailure; Commit = commit; }
        }
        /// <summary>Collects the structured owner outcomes submitted to the test logging route.</summary>
        private sealed class RecordingCapture : IForgeLogCapture
        {
            internal readonly List<ForgeLogMessage> Messages = new List<ForgeLogMessage>();
            public int ContractVersion => 1;
            /// <summary>Retains each delivered fixture record without re-emitting it to Unity.</summary>
            /// <param name="message">The single owned record delivered by the shared facade.</param>
            public void Capture(ForgeLogMessage message) => Messages.Add(message);
        }
        /// <summary>Supplies controlled source metadata and a download released explicitly by the test.</summary>
        private sealed class DeferredTransport : IDocumentationTransport
        {
            private readonly string _candidate;
            private TaskCompletionSource<DocumentationDownload> _download;
            private DocumentationDownload _staged;
            internal string Head = new string('a', 40);
            internal bool DelayDownload;
            internal Exception DownloadFailure;
            internal Exception VersionFailure;
            internal string WorkingDirectory;
            internal int Downloads;
            internal bool Pending => _download != null;
            /// <summary>Binds the controlled transport to the fixture's candidate directory.</summary>
            /// <param name="candidate">The staged documentation root.</param>
            internal DeferredTransport(string candidate) { _candidate = candidate; }
            /// <summary>Resolves the injected remote main without reading managed targets.</summary>
            /// <param name="token">The caller's cancellation token.</param>
            /// <returns>The injected exact source commit.</returns>
            public Task<string> ResolveHeadCommitAsync(CancellationToken token) => Task.FromResult(Head);
            /// <summary>Returns source display metadata without reading the installed manifest.</summary>
            /// <param name="commit">The resolved source commit.</param>
            /// <param name="token">The caller's cancellation token.</param>
            /// <returns>The valid fixture source version.</returns>
            public Task<string> ReadVersionAsync(string commit, CancellationToken token)
            {
                if (VersionFailure != null) throw VersionFailure;
                return Task.FromResult("0.11.0");
            }
            /// <summary>Stages a valid archive and optionally waits at the asynchronous download boundary.</summary>
            /// <param name="commit">The exact selected source commit.</param>
            /// <param name="workingDirectory">The owned disposable acquisition directory.</param>
            /// <param name="token">The caller's cancellation token.</param>
            /// <param name="progress">The optional actual-phase observer.</param>
            /// <returns>The staged archive, released only when the delayed fixture is resumed.</returns>
            public Task<DocumentationDownload> DownloadCommitAsync(string commit, string workingDirectory, CancellationToken token, Action<UpdateProgress> progress = null)
            {
                Downloads++; if (DownloadFailure != null) throw DownloadFailure;
                WorkingDirectory = workingDirectory;
                string candidate = Path.Combine(workingDirectory, "extracted");
                DocumentationFileOperations.CopyDirectory(_candidate, candidate);
                _staged = new DocumentationDownload(workingDirectory, candidate);
                if (!DelayDownload) return Task.FromResult(_staged);
                _download = new TaskCompletionSource<DocumentationDownload>(); return _download.Task;
            }
            /// <summary>Completes the pending download after the test finishes changing readiness.</summary>
            internal void ReleaseDownload() { var pending = _download; _download = null; pending.SetResult(_staged); }
        }
    }
}
