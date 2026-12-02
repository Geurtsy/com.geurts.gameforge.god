// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Geurts.GameForge.God.Editor.Commandments.Tests
{
    /// <summary>Verifies the Commandments service's read-only check, confirmed replacement and project preservation boundaries.</summary>
    internal sealed class DocumentationUpdateServiceTests
    {
        private string _temporaryRoot;
        private string _projectRoot;
        private string _candidateTemplate;
        private FixtureTransport _transport;
        private DocumentationUpdateService _service;

        /// <summary>Creates a fresh disposable project and valid source archive for each isolated update check.</summary>
        [SetUp]
        public void SetUp()
        {
            _temporaryRoot = Path.Combine(
                Path.GetTempPath(),
                "GeurtsDocumentationTests-" + Guid.NewGuid().ToString("N"));
            _projectRoot = Path.Combine(_temporaryRoot, "BareUnityProject");
            _candidateTemplate = Path.Combine(_temporaryRoot, "CandidateTemplate");
            Directory.CreateDirectory(Path.Combine(_projectRoot, "Assets"));
            Directory.CreateDirectory(_candidateTemplate);
            Directory.CreateDirectory(Path.Combine(_projectRoot, ".github"));
            CandidateFixture.Write(_candidateTemplate, "new documentation", "new route");

            _transport = new FixtureTransport(_candidateTemplate, Commit('a'));
            _service = new DocumentationUpdateService(_projectRoot, _transport);
        }

        /// <summary>Releases the fixture comparison state and removes only its owned temporary content.</summary>
        [TearDown]
        public void TearDown()
        {
            new ProjectInstallCommitStore(_projectRoot).ClearForTests();
            DocumentationFileOperations.DeleteDirectoryBestEffort(_temporaryRoot);
        }

        /// <summary>Renamed acquisition preserves legacy notes and the user-owned guide byte-for-byte.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task RenamePreservesLegacyContentAndUserGuide()
        {
            string legacy = Path.Combine(_projectRoot, "GeurtsGameForgeDocumentation");
            Directory.CreateDirectory(legacy);
            string notes = Path.Combine(legacy, "PersonalNotes.md");
            string guide = Path.Combine(_projectRoot, "AGENTS.md");
            File.WriteAllText(notes, "User notes in the old snapshot");
            File.WriteAllText(guide, "User guide pointing to the old entry");
            byte[] originalNotes = File.ReadAllBytes(notes), originalGuide = File.ReadAllBytes(guide);
            DateTime stamp = File.GetLastWriteTimeUtc(notes);
            await InstallAsync(_service);
            Assert.That(File.ReadAllBytes(notes), Is.EqualTo(originalNotes));
            Assert.That(File.GetLastWriteTimeUtc(notes), Is.EqualTo(stamp));
            Assert.That(File.ReadAllBytes(guide), Is.EqualTo(originalGuide));
            Assert.That(Directory.Exists(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments")), Is.True);
        }

        /// <summary>Acquires the selected real immutable archive, validates routing and preserves unlisted user content.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task ExactPublishedGitCandidateAcquisitionRoutesAiAndPreservesUserContent()
        {
            string commit = Environment.GetEnvironmentVariable("GGF_COMMANDMENTS_CANDIDATE");
            if (string.IsNullOrEmpty(commit)) Assert.Ignore("Set GGF_COMMANDMENTS_CANDIDATE to a pushed exact Git candidate for acquisition validation.");
            string legacy = Path.Combine(_projectRoot, "GeurtsGameForgeDocumentation");
            Directory.CreateDirectory(legacy);
            File.WriteAllText(Path.Combine(legacy, "User.md"), "preserve legacy content");
            Directory.CreateDirectory(Path.Combine(_projectRoot, "Docs", "GameDesign"));
            string design = Path.Combine(_projectRoot, "Docs", "GameDesign", "Game.md");
            File.WriteAllText(design, "preserve design content");
            File.WriteAllText(Path.Combine(_projectRoot, "AGENTS.md"), "preserve user guide");
            using (var realTransport = new GitHubDocumentationTransport())
            {
                var download = await realTransport.DownloadCommitAsync(commit, Path.Combine(_temporaryRoot, "RealCandidate"), CancellationToken.None);
                var contract = DocumentationContractReader.LoadAndValidate(download.CandidateRoot);
                var prepared = new PreparedDocumentationUpdate(commit, download, contract);
                _service.Apply(prepared);
                foreach (ManagedAiRoute route in DocumentationPackageConstants.ExpectedManagedAiRoutes)
                {
                    string target = DocumentationFileOperations.GetSafeFullPath(_projectRoot, route.Destination);
                    Assert.That(File.ReadAllText(target), Does.Contain("GeurtsGameForgeCommandments/" + (new Version(contract.PackageVersion) >= new Version(0, 68, 0) ? "AGENTS.md" : "AI_READ_FIRST.md")));
                    Assert.That(DocumentationFileOperations.FilesEqual(target, DocumentationFileOperations.GetSafeFullPath(download.CandidateRoot, route.Source)), Is.True);
                }
                Assert.That(DocumentationContractReader.LoadAndValidate(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments")).PackageVersion, Is.EqualTo(contract.PackageVersion));
                Assert.That(ReadInstalledCommit(), Is.EqualTo(commit));
                Assert.That(File.ReadAllText(design), Is.EqualTo("preserve design content"));
                Assert.That(File.ReadAllText(Path.Combine(legacy, "User.md")), Is.EqualTo("preserve legacy content"));
                string rootInstructions = File.ReadAllText(Path.Combine(_projectRoot, "AGENTS.md"));
                if (contract.SchemaVersion == DocumentationPackageConstants.RootGuideSchemaVersion)
                    Assert.That(rootInstructions, Does.StartWith("preserve user guide").And.Contain("./GeurtsGameForgeCommandments/AGENTS.md"));
                else Assert.That(rootInstructions, Is.EqualTo("preserve user guide"));
            }
        }

        /// <summary>Verifies initial installation copies the complete guidance and exact three routes without creating a Codex guide.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task BareProjectInstallCreatesDocumentationAndEveryDeclaredRoute()
        {
            await InstallAsync(_service);

            string documentation = Path.Combine(_projectRoot, "GeurtsGameForgeCommandments");
            Assert.That(File.ReadAllText(Path.Combine(documentation, "Guide.md")), Is.EqualTo("new documentation"));

            foreach (ManagedAiRoute route in DocumentationPackageConstants.ExpectedManagedAiRoutes)
            {
                string source = DocumentationFileOperations.GetSafeFullPath(documentation, route.Source);
                string target = DocumentationFileOperations.GetSafeFullPath(_projectRoot, route.Destination);
                Assert.That(File.Exists(target), Is.True, route.Destination);
                Assert.That(DocumentationFileOperations.FilesEqual(source, target), Is.True, route.Destination);
            }

            Assert.That(ReadInstalledCommit(), Is.EqualTo(Commit('a')));
            Assert.That(File.Exists(Path.Combine(_projectRoot, "AGENTS.md")), Is.False,
                "Documentation Update must not create a root Codex guide.");
        }

        /// <summary>Verifies replacement removes obsolete managed content while preserving unlisted files and game design.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task ConfirmedUpdateReplacesOnlyDocumentationAndDeclaredAiRoutes()
        {
            string documentation = Path.Combine(_projectRoot, "GeurtsGameForgeCommandments");
            Directory.CreateDirectory(documentation);
            File.WriteAllText(Path.Combine(documentation, "obsolete.txt"), "remove me");
            File.WriteAllText(Path.Combine(documentation, "Guide.md"), "old documentation");

            foreach (ManagedAiRoute route in DocumentationPackageConstants.ExpectedManagedAiRoutes)
            {
                string target = DocumentationFileOperations.GetSafeFullPath(_projectRoot, route.Destination);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.WriteAllText(target, "old managed route");
            }

            string gameDesign = Path.Combine(_projectRoot, "Docs", "GameDesign", "Design.md");
            Directory.CreateDirectory(Path.GetDirectoryName(gameDesign));
            byte[] gameDesignBytes = Encoding.UTF8.GetBytes("user-authored design \u2603");
            File.WriteAllBytes(gameDesign, gameDesignBytes);
            DateTime gameDesignWriteTime = new DateTime(2024, 3, 4, 5, 6, 8, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(gameDesign, gameDesignWriteTime);

            string unlistedInstruction = Path.Combine(_projectRoot, ".github", "instructions", "user.instructions.md");
            File.WriteAllText(unlistedInstruction, "user owned");
            DateTime unlistedWriteTime = new DateTime(2024, 5, 6, 7, 8, 10, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(unlistedInstruction, unlistedWriteTime);

            await InstallAsync(_service);

            Assert.That(File.Exists(Path.Combine(documentation, "obsolete.txt")), Is.False);
            Assert.That(File.ReadAllText(Path.Combine(documentation, "Guide.md")), Is.EqualTo("new documentation"));
            Assert.That(File.ReadAllBytes(gameDesign), Is.EqualTo(gameDesignBytes));
            Assert.That(File.GetLastWriteTimeUtc(gameDesign), Is.EqualTo(gameDesignWriteTime));
            Assert.That(File.ReadAllText(unlistedInstruction), Is.EqualTo("user owned"));
            Assert.That(File.GetLastWriteTimeUtc(unlistedInstruction), Is.EqualTo(unlistedWriteTime));
        }

        /// <summary>Verifies whole-content Update preserves the user-owned root guide and never provisions a missing guide.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task DocumentationUpdatePreservesRootGuidesAndDoesNotCreateThem()
        {
            string guide = Path.Combine(_projectRoot, "AGENTS.md");
            File.WriteAllText(guide, "user guide");
            await InstallAsync(_service);
            Assert.That(File.ReadAllText(guide), Is.EqualTo("user guide"));
            Assert.That(File.Exists(Path.Combine(_projectRoot, "AGENT.md")), Is.False);
            Assert.That(File.Exists(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments", "AGENTS.md")), Is.False);
        }

        /// <summary>Verifies a metadata check requests no archive and preserves existing documentation and design bytes and timestamps.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task StartupMetadataCheckDoesNotDownloadOrMutateProjectFiles()
        {
            string documentation = Path.Combine(_projectRoot, "GeurtsGameForgeCommandments");
            Directory.CreateDirectory(documentation);
            string existing = Path.Combine(documentation, "existing.md");
            File.WriteAllText(existing, "existing docs");
            DateTime existingWriteTime = new DateTime(2024, 1, 2, 3, 4, 6, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(existing, existingWriteTime);

            string gameDesign = Path.Combine(_projectRoot, "Docs", "GameDesign", "Design.md");
            Directory.CreateDirectory(Path.GetDirectoryName(gameDesign));
            File.WriteAllText(gameDesign, "design");
            DateTime gameDesignWriteTime = new DateTime(2024, 2, 3, 4, 5, 6, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(gameDesign, gameDesignWriteTime);

            DocumentationCheckResult result = await _service.CheckForUpdateAsync(CancellationToken.None);

            Assert.That(result.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.UPDATE_AVAILABLE));
            Assert.That(_transport.ResolveCalls, Is.EqualTo(1));
            Assert.That(_transport.DownloadCalls, Is.EqualTo(0));
            Assert.That(File.ReadAllText(existing), Is.EqualTo("existing docs"));
            Assert.That(File.GetLastWriteTimeUtc(existing), Is.EqualTo(existingWriteTime));
            Assert.That(File.ReadAllText(gameDesign), Is.EqualTo("design"));
            Assert.That(File.GetLastWriteTimeUtc(gameDesign), Is.EqualTo(gameDesignWriteTime));
        }

        /// <summary>Verifies matching commit metadata remains current despite uninspected local drift and a missing route.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task MatchingInstalledCommitNeedsNoArchiveRequest()
        {
            await InstallAsync(_service);
            string installedGuide = Path.Combine(
                _projectRoot,
                "GeurtsGameForgeCommandments",
                "Guide.md");
            string installedAgents = Path.Combine(_projectRoot, ".github/copilot-instructions.md");
            File.WriteAllText(installedGuide, "local drift remains uninspected");
            File.Delete(installedAgents);
            _transport.ResetCounts();

            DocumentationCheckResult result = await _service.CheckForUpdateAsync(CancellationToken.None);

            Assert.That(result.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.CURRENT));
            Assert.That(result.InstalledVersion, Is.EqualTo("0.11.0"));
            Assert.That(result.AvailableVersion, Is.EqualTo("0.11.0"));
            Assert.That(_transport.VersionCommit, Is.EqualTo(result.RemoteCommit));
            Assert.That(_transport.ResolveCalls, Is.EqualTo(1));
            Assert.That(_transport.DownloadCalls, Is.EqualTo(0));
            Assert.That(File.ReadAllText(installedGuide), Is.EqualTo("local drift remains uninspected"));
            Assert.That(File.Exists(installedAgents), Is.False);
        }

        /// <summary>Verifies local manifest drift and unavailable version display do not override the remote commit comparison.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task DocumentationVersionsCanDifferAndMetadataFailureDoesNotInstall()
        {
            await InstallAsync(_service);
            string manifest = Path.Combine(_projectRoot, DocumentationPackageConstants.ManagedDocumentationDirectory,
                GitVersionMetadata.ManifestPath);
            File.WriteAllText(manifest, "# Manifest\n**Version:** 0.10.0\n");
            Assert.That((await _service.CheckForUpdateAsync(CancellationToken.None)).Availability,
                Is.EqualTo(DOCUMENTATION_AVAILABILITY.CURRENT), "Local manifest drift is outside a metadata check.");
            _transport.HeadCommit = Commit('b');
            _transport.ResetCounts();
            DocumentationCheckResult result = await _service.CheckForUpdateAsync(CancellationToken.None);
            Assert.That(result.InstalledVersion, Is.EqualTo("Unknown"));
            Assert.That(result.AvailableVersion, Is.EqualTo("0.11.0"));
            Assert.That(result.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.UPDATE_AVAILABLE));
            Assert.That(_transport.VersionCommit, Is.EqualTo(Commit('b')));
            _transport.VersionFailure = new IOException("offline version metadata");
            DocumentationCheckResult displayFailure = await _service.CheckForUpdateAsync(CancellationToken.None);
            Assert.That(displayFailure.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.UPDATE_AVAILABLE));
            Assert.That(displayFailure.AvailableVersion, Is.EqualTo("Unavailable"));
            Assert.That(_transport.DownloadCalls, Is.Zero);
            Assert.That(ReadInstalledCommit(), Is.EqualTo(Commit('a')));
            Assert.That(File.ReadAllText(manifest), Does.Contain("0.10.0"));
        }

        /// <summary>Verifies one project cannot inherit another project’s successful installed-commit comparison state.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task LastSuccessfulCommitSignalIsScopedPerUnityProject()
        {
            await InstallAsync(_service);

            string otherProject = Path.Combine(_temporaryRoot, "OtherUnityProject");
            Directory.CreateDirectory(Path.Combine(otherProject, "Assets"));
            FixtureTransport otherTransport = new FixtureTransport(_candidateTemplate, Commit('a'));
            DocumentationUpdateService otherService = new DocumentationUpdateService(otherProject, otherTransport);
            try
            {
                DocumentationCheckResult result = await otherService.CheckForUpdateAsync(CancellationToken.None);
                Assert.That(result.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.UPDATE_AVAILABLE));
                Assert.That(result.InstalledCommit, Is.Null);
                Assert.That(otherTransport.DownloadCalls, Is.EqualTo(0));
            }
            finally
            {
                new ProjectInstallCommitStore(otherProject).ClearForTests();
            }
        }

        /// <summary>Verifies acquisition failure occurs before any replacement or successful-commit change.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task RemoteAcquisitionFailurePreservesAllManagedTargetsAndInstallSignal()
        {
            await InstallAsync(_service);
            Dictionary<string, FileSnapshot> before = CaptureManagedFiles(_projectRoot);
            string beforeCommit = ReadInstalledCommit();

            FixtureTransport failingTransport = new FixtureTransport(_candidateTemplate, Commit('b'))
            {
                DownloadFailure = new IOException("simulated remote failure")
            };
            DocumentationUpdateService failingService = new DocumentationUpdateService(_projectRoot, failingTransport);

            Assert.ThrowsAsync<IOException>(async () =>
                await failingService.PrepareLatestAsync(CancellationToken.None));

            AssertSnapshotsEqual(before, CaptureManagedFiles(_projectRoot));
            Assert.That(ReadInstalledCommit(), Is.EqualTo(beforeCommit));
        }

        /// <summary>Rejects an unsupported contract schema before touching the disposable project.</summary>
        [Test]
        public void InvalidContractFailsBeforeAnyProjectMutation()
        {
            string contract = Path.Combine(
                _candidateTemplate,
                "GeurtsTechniques",
                "GeurtsCommandmentsCompanionContract.json");
            File.WriteAllText(contract, File.ReadAllText(contract).Replace(
                "\"schemaVersion\": \"3.0.0\"",
                "\"schemaVersion\": \"9.0.0\""));

            string existingAgents = Path.Combine(_projectRoot, ".github/copilot-instructions.md");
            File.WriteAllText(existingAgents, "untouched");

            InvalidDataException exception = Assert.ThrowsAsync<InvalidDataException>(async () =>
                await _service.PrepareLatestAsync(CancellationToken.None));

            Assert.That(exception.Message, Does.Contain("Unsupported documentation contract value for schemaVersion"));
            Assert.That(File.ReadAllText(existingAgents), Is.EqualTo("untouched"));
            Assert.That(Directory.Exists(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments")), Is.False);
            Assert.That(ReadInstalledCommit(), Is.Null);
        }

        /// <summary>Rejects a source contract that expands the closed set of managed targets.</summary>
        [Test]
        public void RemoteManagedTargetMismatchFailsBeforeAnyProjectMutation()
        {
            string contract = Path.Combine(
                _candidateTemplate,
                "GeurtsTechniques",
                "GeurtsCommandmentsCompanionContract.json");
            File.WriteAllText(contract, File.ReadAllText(contract).Replace(
                "\"target\": \".github/copilot-instructions.md\"",
                "\"target\": \".github/unlisted.md\""));

            string existingAgents = Path.Combine(_projectRoot, ".github/copilot-instructions.md");
            File.WriteAllText(existingAgents, "still untouched");

            Assert.ThrowsAsync<InvalidDataException>(async () =>
                await _service.PrepareLatestAsync(CancellationToken.None));

            Assert.That(File.ReadAllText(existingAgents), Is.EqualTo("still untouched"));
            Assert.That(Directory.Exists(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments")), Is.False);
            Assert.That(ReadInstalledCommit(), Is.Null);
        }

        /// <summary>Rejects confirmation targets that differ from the supported four-target replacement contract.</summary>
        [Test]
        public void RemoteConfirmationTargetMismatchFailsBeforeAnyProjectMutation()
        {
            string contract = Path.Combine(
                _candidateTemplate,
                "GeurtsTechniques",
                "GeurtsCommandmentsCompanionContract.json");
            File.WriteAllText(contract, File.ReadAllText(contract).Replace(
                "{ \"path\": \".github/copilot-instructions.md\", \"effect\": \"replace-complete-file\" }",
                "{ \"path\": \".github/unlisted.md\", \"effect\": \"replace-complete-file\" }"));

            Assert.ThrowsAsync<InvalidDataException>(async () =>
                await _service.PrepareLatestAsync(CancellationToken.None));
            Assert.That(Directory.Exists(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments")), Is.False);
        }

        /// <summary>Rejects inconsistent candidate versions before acquiring mutation authority.</summary>
        [Test]
        public void ContractAndManifestVersionMismatchFailsBeforeAnyProjectMutation()
        {
            string contract = Path.Combine(
                _candidateTemplate,
                "GeurtsTechniques",
                "GeurtsCommandmentsCompanionContract.json");
            File.WriteAllText(contract, File.ReadAllText(contract).Replace(
                "\"packageVersion\": \"0.11.0\"",
                "\"packageVersion\": \"0.12.0\""));

            Assert.ThrowsAsync<InvalidDataException>(async () =>
                await _service.PrepareLatestAsync(CancellationToken.None));
            Assert.That(Directory.Exists(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments")), Is.False);
        }

        /// <summary>Verifies a comparison-state storage warning retains the successfully verified content replacement.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task CommitPreferenceFailureDoesNotFailOrUndoVerifiedContentUpdate()
        {
            ThrowingCommitStore failingStore = new ThrowingCommitStore();
            DocumentationUpdateService targetService = new DocumentationUpdateService(
                _projectRoot,
                _transport,
                failingStore);

            DocumentationApplyResult result;
            using (PreparedDocumentationUpdate prepared =
                   await targetService.PrepareLatestAsync(CancellationToken.None))
            {
                result = targetService.Apply(prepared);
            }

            Assert.That(result.CommitPersisted, Is.False);
            Assert.That(result.Warning, Does.Contain("updated successfully"));
            Assert.That(result.Warning, Does.Contain("may offer the same update again"));
            Assert.That(
                File.ReadAllText(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments", "Guide.md")),
                Is.EqualTo("new documentation"));
            Assert.That(File.ReadAllText(Path.Combine(_projectRoot, ".github/copilot-instructions.md")), Is.EqualTo("new route: copilot-instructions.md"));
        }

        /// <summary>Verifies confirmed whole-file replacement handles the exact managed read-only route.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task ReadOnlyManagedAiFileIsDirectlyReplacedAfterConfirmation()
        {
            string agentsPath = Path.Combine(_projectRoot, ".github/copilot-instructions.md");
            File.WriteAllText(agentsPath, "old route");
            File.SetAttributes(agentsPath, File.GetAttributes(agentsPath) | FileAttributes.ReadOnly);

            await InstallAsync(_service);

            Assert.That(File.ReadAllText(agentsPath), Is.EqualTo("new route: copilot-instructions.md"));
        }

        /// <summary>Accepts a consistent newer candidate and its declared validation entry without expanding project targets.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task NewerPackageVersionAndAdditionalValidationEntryRemainSupported()
        {
            string contractPath = Path.Combine(
                _candidateTemplate,
                "GeurtsTechniques",
                "GeurtsCommandmentsCompanionContract.json");
            string contract = File.ReadAllText(contractPath)
                .Replace("\"packageVersion\": \"0.11.0\"", "\"packageVersion\": \"0.12.0\"")
                .Replace(
                    "\"Tools/AIAgentInstructionTemplates/instructions/geurts-game-design.instructions.md\"\n  ],\n  \"updateUi\"",
                    "\"Tools/AIAgentInstructionTemplates/instructions/geurts-game-design.instructions.md\",\n    \"Guide.md\"\n  ],\n  \"updateUi\"");
            File.WriteAllText(contractPath, contract);

            string manifestPath = Path.Combine(_candidateTemplate, "GeurtsTechniqueManifest.md");
            File.WriteAllText(
                manifestPath,
                File.ReadAllText(manifestPath).Replace(
                    "**Version:** 0.11.0",
                    "**Version:** 0.12.0"));

            await InstallAsync(_service);

            Assert.That(
                File.ReadAllText(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments", "Guide.md")),
                Is.EqualTo("new documentation"));
        }

        /// <summary>Accepts a valid later candidate’s closed validation list instead of requiring an obsolete release entry.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task LaterValidationListMayReplaceAnInitialReleaseEntry()
        {
            string contractPath = Path.Combine(
                _candidateTemplate,
                "GeurtsTechniques",
                "GeurtsCommandmentsCompanionContract.json");
            File.WriteAllText(
                contractPath,
                File.ReadAllText(contractPath).Replace(
                    "\"GeurtsTechniques/GeurtsCommandmentsCompanionTechnique.md\"",
                    "\"Guide.md\""));

            await InstallAsync(_service);

            Assert.That(
                File.ReadAllText(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments", "Guide.md")),
                Is.EqualTo("new documentation"));
        }

        /// <summary>Rejects undeclared contract fields rather than silently extending the update protocol.</summary>
        [Test]
        public void UnknownContractFieldFailsBeforeAnyProjectMutation()
        {
            string contractPath = Path.Combine(
                _candidateTemplate,
                "GeurtsTechniques",
                "GeurtsCommandmentsCompanionContract.json");
            File.WriteAllText(
                contractPath,
                File.ReadAllText(contractPath).Replace("\r\n", "\n").Replace(
                    "{\n  \"schemaVersion\"",
                    "{\n  \"contractVersion\": \"1.0.0\",\n  \"schemaVersion\""));

            string existingAgents = Path.Combine(_projectRoot, ".github/copilot-instructions.md");
            File.WriteAllText(existingAgents, "untouched");

            InvalidDataException exception = Assert.ThrowsAsync<InvalidDataException>(async () =>
                await _service.PrepareLatestAsync(CancellationToken.None));

            Assert.That(exception.Message, Does.Contain("Unknown contract field"));
            Assert.That(File.ReadAllText(existingAgents), Is.EqualTo("untouched"));
            Assert.That(Directory.Exists(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments")), Is.False);
        }

        /// <summary>Rejects noncanonical validation paths before source acceptance.</summary>
        [Test]
        public void BackslashValidationPathFailsBeforeAnyProjectMutation()
        {
            string contractPath = Path.Combine(
                _candidateTemplate,
                "GeurtsTechniques",
                "GeurtsCommandmentsCompanionContract.json");
            File.WriteAllText(
                contractPath,
                File.ReadAllText(contractPath).Replace(
                    "GeurtsTechniques/GeurtsCommandmentsCompanionTechnique.md",
                    "GeurtsTechniques\\\\GeurtsCommandmentsCompanionTechnique.md"));

            InvalidDataException exception = Assert.ThrowsAsync<InvalidDataException>(async () =>
                await _service.PrepareLatestAsync(CancellationToken.None));
            Assert.That(exception.Message, Does.Contain("use '/' separators"));
            Assert.That(Directory.Exists(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments")), Is.False);
        }

        /// <summary>Rejects repository metadata in the archive instead of installing executable Git state.</summary>
        [Test]
        public void GitMetadataFileFailsBeforeAnyProjectMutation()
        {
            File.WriteAllText(Path.Combine(_candidateTemplate, ".git"), "gitdir: elsewhere");

            InvalidDataException exception = Assert.ThrowsAsync<InvalidDataException>(async () =>
                await _service.PrepareLatestAsync(CancellationToken.None));
            Assert.That(exception.Message, Does.Contain("Git metadata"));
            Assert.That(Directory.Exists(Path.Combine(_projectRoot, "GeurtsGameForgeCommandments")), Is.False);
        }

        /// <summary>Verifies replacement breaks a managed hard link without writing to its external peer.</summary>
        /// <returns>The task completing this isolated asynchronous operation.</returns>
        [Test]
        public async Task ManagedHardLinkCannotRedirectAWriteOutsideTheProject()
        {
            string agentsPath = Path.Combine(_projectRoot, ".github/copilot-instructions.md");
            string escapedPath = Path.Combine(_temporaryRoot, "escaped-agents.md");
            File.WriteAllText(escapedPath, "outside content");
            bool created = CreateHardLink(agentsPath, escapedPath, IntPtr.Zero);
            Assert.That(
                created,
                Is.True,
                "The hard-link test fixture could not be created. Win32 error: " + Marshal.GetLastWin32Error());

            using (PreparedDocumentationUpdate prepared =
                   await _service.PrepareLatestAsync(CancellationToken.None))
            {
                _service.Apply(prepared);
            }

            Assert.That(File.ReadAllText(escapedPath), Is.EqualTo("outside content"));
            Assert.That(File.ReadAllText(agentsPath), Is.EqualTo("new route: copilot-instructions.md"));
        }

        /// <summary>Every retained automatic entry point refuses before callbacks, metadata, downloads or managed-target writes.</summary>
        /// <param name="entry">The compatibility surface under test.</param>
        [TestCase("schema_two"), TestCase("schema_three"), TestCase("public"), TestCase("controller"), TestCase("bridge")]
        public void AutomaticContentEntryPointsRefuseWithoutWork(string entry)
        {
            // Give every potentially writable target existing user-authored bytes.
            var targets = DocumentationPackageConstants.ExpectedManagedAiRoutes.Select(route => route.Destination)
                .Concat(new[] { "GeurtsGameForgeCommandments/Guide.md", "AGENTS.md", "Docs/GameDesign/Primary.md" });
            var before = new Dictionary<string, FileSnapshot>(StringComparer.Ordinal);
            foreach (string relative in targets)
            {
                string path = Path.Combine(_projectRoot, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, "preserve " + relative);
                before.Add(relative, FileSnapshot.Capture(path));
            }

            var original = DocumentationUpdaterController.Service;
            DocumentationUpdaterController.Service = _service;
            Func<bool> consent = () => throw new Exception("Saved consent must never be evaluated.");
            try
            {
                var error = Assert.Throws<InvalidOperationException>(() =>
                {
                    switch (entry)
                    {
                        case "schema_two": DocumentationIntegration.UpdateDocumentationAutomaticallyAsync(consent); break;
                        case "schema_three": DocumentationIntegration.UpdateCommandmentsAutomaticallyAsync(consent); break;
                        case "public": CommandmentsIntegration.UpdateCommandmentsAutomaticallyAsync(consent); break;
                        case "controller": DocumentationUpdaterController.UpdateAutomaticallyAsync(consent); break;
                        case "bridge": DocumentationBridge.UpdateContentAutomaticallyAsync(consent); break;
                    }
                });
                Assert.That(error.Message, Does.Contain("Automatic updates are unavailable"));
                Assert.That(_transport.ResolveCalls + _transport.DownloadCalls, Is.Zero);
                Assert.That(ReadInstalledCommit(), Is.Null.Or.Empty);
                AssertSnapshotsEqual(before, before.Keys.ToDictionary(relative => relative,
                    relative => FileSnapshot.Capture(Path.Combine(_projectRoot, relative)), StringComparer.Ordinal));
                Assert.That(DocumentationBridge.SupportsAutomaticUpdates, Is.False);
            }
            finally { DocumentationUpdaterController.Service = original; }
        }

        /// <summary>Creates a Windows hard link for the fixture that tests write containment.</summary>
        /// <param name="fileName">Path at which to create the link.</param>
        /// <param name="existingFileName">Path to the existing fixture file.</param>
        /// <param name="securityAttributes">Optional Windows security attributes pointer.</param>
        /// <returns>True when Windows creates the link.</returns>
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateHardLinkW")]
        private static extern bool CreateHardLink(
            string fileName,
            string existingFileName,
            IntPtr securityAttributes);

        /// <summary>Prepares and applies a fixture update and disposes its owned acquisition directory.</summary>
        /// <param name="targetService">Service under test for the target fixture.</param>
        /// <returns>The task that completes after the prepared update has been applied.</returns>
        private async Task InstallAsync(DocumentationUpdateService targetService)
        {
            using (PreparedDocumentationUpdate prepared =
                   await targetService.PrepareLatestAsync(CancellationToken.None))
            {
                targetService.Apply(prepared);
            }
        }

        /// <summary>Reads the service's comparison-only record for the current fixture project.</summary>
        /// <returns>The last successfully installed Git commit, or null when no successful installation was recorded.</returns>
        private string ReadInstalledCommit()
        {
            return new DocumentationInstaller(_projectRoot).ReadLastSuccessfulCommit();
        }

        /// <summary>Captures the fixture guide and declared instruction targets for preservation assertions.</summary>
        /// <param name="root">Project root containing the managed paths.</param>
        /// <returns>Snapshots keyed by project-relative path.</returns>
        private static Dictionary<string, FileSnapshot> CaptureManagedFiles(string root)
        {
            List<string> paths = new List<string>
            {
                "GeurtsGameForgeCommandments/Guide.md"
            };
            paths.AddRange(DocumentationPackageConstants.ExpectedManagedAiRoutes.Select(route => route.Destination));

            return paths.ToDictionary(
                path => path,
                path => FileSnapshot.Capture(DocumentationFileOperations.GetSafeFullPath(root, path)),
                StringComparer.Ordinal);
        }

        /// <summary>Compares the expected and actual managed paths, file bytes, timestamps and attributes.</summary>
        /// <param name="expected">Snapshots captured before the operation.</param>
        /// <param name="actual">Snapshots captured after the operation.</param>
        private static void AssertSnapshotsEqual(
            IReadOnlyDictionary<string, FileSnapshot> expected,
            IReadOnlyDictionary<string, FileSnapshot> actual)
        {
            Assert.That(actual.Keys, Is.EquivalentTo(expected.Keys));
            foreach (string path in expected.Keys)
            {
                Assert.That(actual[path].Bytes, Is.EqualTo(expected[path].Bytes), path);
                Assert.That(actual[path].LastWriteUtc, Is.EqualTo(expected[path].LastWriteUtc), path);
                Assert.That(actual[path].Attributes, Is.EqualTo(expected[path].Attributes), path);
            }
        }

        /// <summary>Constructs a deterministic 40-character identifier for fixture commits.</summary>
        /// <param name="character">Character to repeat in the fixture identifier.</param>
        /// <returns>The fixture commit identifier.</returns>
        private static string Commit(char character)
        {
            return new string(character, 40);
        }

        /// <summary>Supplies controlled remote metadata and archive contents while counting requests from the service.</summary>
        private sealed class FixtureTransport : IDocumentationTransport
        {
            private readonly string _templateRoot;

            /// <summary>Initializes the isolated transport with an extracted archive template and a synthetic head.</summary>
            /// <param name="templateRoot">Folder containing the fixture archive members.</param>
            /// <param name="headCommit">Identifier to return as the resolved Git head.</param>
            internal FixtureTransport(string templateRoot, string headCommit)
            {
                _templateRoot = templateRoot;
                HeadCommit = headCommit;
            }

            internal string HeadCommit { get; set; }
            internal Exception ResolveFailure { get; set; }
            internal Exception DownloadFailure { get; set; }
            internal Exception VersionFailure { get; set; }
            internal string VersionCommit { get; private set; }
            internal int ResolveCalls { get; private set; }
            internal int DownloadCalls { get; private set; }

            /// <summary>Returns the injected remote head or its configured failure without inspecting project targets.</summary>
            /// <param name="cancellationToken">The caller cancellation token for the isolated transport request.</param>
            /// <returns>The task completing this isolated asynchronous operation.</returns>
            public Task<string> ResolveHeadCommitAsync(CancellationToken cancellationToken)
            {
                ResolveCalls++;
                if (ResolveFailure != null)
                {
                    throw ResolveFailure;
                }

                return Task.FromResult(HeadCommit);
            }

            /// <summary>Copies the valid fixture archive into its owned staging directory and invokes the download boundary hook.</summary>
            /// <param name="commit">The exact source commit selected for this operation.</param>
            /// <param name="workingDirectory">The owned temporary acquisition directory, outside the managed project targets.</param>
            /// <param name="cancellationToken">The caller cancellation token for the isolated transport request.</param>
            /// <param name="progress">The optional observer for actual acquisition phases.</param>
            /// <returns>The task completing this isolated asynchronous operation.</returns>
            public Task<DocumentationDownload> DownloadCommitAsync(
                string commit,
                string workingDirectory,
                CancellationToken cancellationToken, Action<UpdateProgress> progress = null)
            {
                DownloadCalls++;
                if (DownloadFailure != null)
                {
                    throw DownloadFailure;
                }

                string candidate = Path.Combine(workingDirectory, "extracted");
                DocumentationFileOperations.CopyDirectory(_templateRoot, candidate);
                return Task.FromResult(new DocumentationDownload(workingDirectory, candidate));
            }

            /// <summary>Reads display metadata only from the fixture source archive at the requested commit.</summary>
            /// <param name="commit">The exact source commit selected for this operation.</param>
            /// <param name="cancellationToken">The caller cancellation token for the isolated transport request.</param>
            /// <returns>The task completing this isolated asynchronous operation.</returns>
            public Task<string> ReadVersionAsync(string commit, CancellationToken cancellationToken)
            {
                VersionCommit = commit;
                if (VersionFailure != null) throw VersionFailure;
                return Task.FromResult(GitVersionMetadata.ParseDocumentationVersion(
                    File.ReadAllText(Path.Combine(_templateRoot, GitVersionMetadata.ManifestPath))));
            }

            /// <summary>Resets only the metadata-resolution and archive-download request counters.</summary>
            internal void ResetCounts()
            {
                ResolveCalls = 0;
                DownloadCalls = 0;
            }
        }

        /// <summary>Simulates a missing installed commit and a preference-write failure for installer tests.</summary>
        private sealed class ThrowingCommitStore : IProjectInstallCommitStore
        {
            /// <summary>Returns no installed comparison value for the deliberately failing preference fixture.</summary>
            /// <returns>No stored commit, so the fixture cannot imply a successful prior installation.</returns>
            public string Read()
            {
                return null;
            }

            /// <summary>Simulates preference-write failure after the installer verifies its managed targets.</summary>
            /// <param name="commit">The exact source commit selected for this operation.</param>
            public void Write(string commit)
            {
                throw new IOException("simulated preference failure");
            }
        }

        /// <summary>Captures file data and metadata so fixtures can detect writes that preserve the original text.</summary>
        private sealed class FileSnapshot
        {
            /// <summary>Stores the three observations used by the target-preservation tests.</summary>
            /// <param name="bytes">File bytes at capture time.</param>
            /// <param name="lastWriteUtc">File's UTC last-write timestamp.</param>
            /// <param name="attributes">File attributes at capture time.</param>
            private FileSnapshot(byte[] bytes, DateTime lastWriteUtc, FileAttributes attributes)
            {
                Bytes = bytes;
                LastWriteUtc = lastWriteUtc;
                Attributes = attributes;
            }

            internal byte[] Bytes { get; }
            internal DateTime LastWriteUtc { get; }
            internal FileAttributes Attributes { get; }

            /// <summary>Reads a regular fixture file's bytes, last-write timestamp and attributes.</summary>
            /// <param name="path">Resolved path to the managed fixture file.</param>
            /// <returns>The captured file state.</returns>
            internal static FileSnapshot Capture(string path)
            {
                return new FileSnapshot(
                    File.ReadAllBytes(path),
                    File.GetLastWriteTimeUtc(path),
                    File.GetAttributes(path));
            }
        }

        /// <summary>Requires first-install root routing, preservation, idempotence and complete schema-4 success.</summary>
        /// <returns>The asynchronous prepared-install check.</returns>
        [Test]
        public async Task RootRoutingInstallationPreservesUserInstructionsAndIsIdempotent()
        {
            WriteRootRoutingCandidate();
            string guide = Path.Combine(_projectRoot, "AGENTS.md");
            byte[] user = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes("# User rules\nKeep these instructions.\n")).ToArray();
            File.WriteAllBytes(guide, user);
            await InstallAsync(_service);
            byte[] installed = File.ReadAllBytes(guide);
            Assert.That(installed.Take(user.Length), Is.EqualTo(user));
            Assert.That(File.ReadAllText(guide), Does.Contain("./GeurtsGameForgeCommandments/AGENTS.md"));
            Assert.That(File.ReadAllText(guide), Does.Not.Contain("./GeurtsGameForgeCommandments/AI_READ_FIRST.md"));
            Assert.That(ReadInstalledCommit(), Is.EqualTo(Commit('a')));
            await InstallAsync(_service);
            Assert.That(File.ReadAllBytes(guide), Is.EqualTo(installed));
        }

        /// <summary>Creates the portable root guide when a confirmed installation starts from a bare project.</summary>
        /// <returns>The asynchronous prepared-install check.</returns>
        [Test]
        public async Task RootRoutingInstallationCreatesMissingProjectGuide()
        {
            WriteRootRoutingCandidate();
            await InstallAsync(_service);
            string text = File.ReadAllText(Path.Combine(_projectRoot, "AGENTS.md"));
            Assert.That(text, Does.Contain("GEURTS-CODEX-ROOT:BEGIN version=\"1.2.0\""));
            Assert.That(text, Does.Contain("regular conversations"));
            Assert.That(text.Replace("\r\n", ""), Does.Not.Contain("\n"));
        }

        /// <summary>Rejects malformed, unsupported and competing user routes before replacing existing documentation.</summary>
        /// <param name="instructions">The conflicting root guide that must remain unchanged.</param>
        /// <returns>The asynchronous preparation and rejection check.</returns>
        [TestCase("<!-- GEURTS-CODEX-ROOT:BEGIN version=\"9.0.0\" -->\ncustom\n<!-- GEURTS-CODEX-ROOT:END -->")]
        [TestCase("<!-- GEURTS-CODEX-ROOT:BEGIN version=\"1.2.0\" -->\nmodified\n<!-- GEURTS-CODEX-ROOT:END -->")]
        [TestCase("Use GeurtsGameForgeCommandments/AI_READ_FIRST.md instead.")]
        public async Task RootRoutingConflictPreservesAllExistingTargets(string instructions)
        {
            WriteRootRoutingCandidate();
            string guide = Path.Combine(_projectRoot, "AGENTS.md");
            File.WriteAllText(guide, instructions);
            string existing = Path.Combine(_projectRoot, "GeurtsGameForgeCommandments");
            Directory.CreateDirectory(existing);
            File.WriteAllText(Path.Combine(existing, "User.md"), "existing snapshot");
            using (var prepared = await _service.PrepareLatestAsync(CancellationToken.None))
                Assert.Throws<InvalidDataException>(() => _service.Apply(prepared));
            Assert.That(File.ReadAllText(guide), Is.EqualTo(instructions));
            Assert.That(File.ReadAllText(Path.Combine(existing, "User.md")), Is.EqualTo("existing snapshot"));
            Assert.That(File.Exists(Path.Combine(_projectRoot, ".github", "copilot-instructions.md")), Is.False);
        }

        /// <summary>Preserves a user edit made between root-guide preflight and the atomic write.</summary>
        [Test]
        public void RootRoutingConcurrentEditIsPreserved()
        {
            WriteRootRoutingCandidate();
            var prepared = ProjectRootAgentRoute.Prepare(_projectRoot, _candidateTemplate);
            string guide = Path.Combine(_projectRoot, "AGENTS.md");
            File.WriteAllText(guide, "New instructions after review.");
            Assert.Throws<IOException>(() => prepared.Apply());
            Assert.That(File.ReadAllText(guide), Is.EqualTo("New instructions after review."));
        }

        /// <summary>Upgrades the isolated inert fixture to the new closed contract and direct-entry JSON registry.</summary>
        private void WriteRootRoutingCandidate()
        {
            string contractPath = Path.Combine(_candidateTemplate, DocumentationPackageConstants.ContractRelativePath);
            string contract = File.ReadAllText(contractPath).Replace("\r\n", "\n").Replace("\"schemaVersion\": \"3.0.0\"", "\"schemaVersion\": \"4.0.0\"");
            contract = contract.Replace("\"effect\": \"replace-complete-file\" }\n    ]", "\"effect\": \"replace-complete-file\" },\n      { \"path\": \"AGENTS.md\", \"effect\": \"replace-managed-block\" }\n    ]");
            contract = contract.Replace("\"target\": \".github/instructions/geurts-game-design.instructions.md\" }\n  ]", "\"target\": \".github/instructions/geurts-game-design.instructions.md\" },\n    { \"template\": \"GeurtsTechniques/GeurtsAgentTechnique.md\", \"target\": \"AGENTS.md\" }\n  ]");
            File.WriteAllText(contractPath, contract);
            File.WriteAllText(Path.Combine(_candidateTemplate, "GeurtsTechniques/GeurtsAgentTechnique.md"),
                "# Agent technique\n**Version:** 1.5.0\n<!-- GEURTS-CODEX-ROOT-TEMPLATE:BEGIN version=\"1.2.0\" -->\n```markdown\nWhenever game design is involved, including regular conversations, resolve this route relative to the directory containing this AGENTS.md:\n\n`./GeurtsGameForgeCommandments/AGENTS.md`\n\nRead every selected specialist.\n```\n<!-- GEURTS-CODEX-ROOT-TEMPLATE:END -->\n");
            File.WriteAllText(Path.Combine(_candidateTemplate, "AGENTS.md"), "# Entry\n**Version:** 0.11.0\n<!-- GEURTS-REGISTRY: GeurtsTechniques/GeurtsDocumentationRegistry.json -->\n");
            string registryPath = Path.Combine(_candidateTemplate, "GeurtsTechniques/GeurtsDocumentationRegistry.json");
            File.WriteAllText(registryPath, "");
            string[] paths = Directory.GetFiles(_candidateTemplate, "*", SearchOption.AllDirectories)
                .Select(path => DocumentationFileOperations.GetRelativePath(_candidateTemplate, path).Replace('\\', '/')).ToArray();
            string files = string.Join(",", paths.Select(path => "{\"path\":\"" + path + "\",\"version\":\"0.11.0\",\"role\":\"Fixture\"}"));
            File.WriteAllText(registryPath, "{\"schemaVersion\":\"1.0.0\",\"packageVersion\":\"0.11.0\",\"files\":[" + files + "],\"controlledSections\":[]}");
        }

        /// <summary>Builds legacy-format Commandments candidates to exercise retained service compatibility.</summary>
        internal static class CandidateFixture
        {
            /// <summary>Creates a fixture archive tree with a manifest, contract, guide and instruction templates inside the supplied root.</summary>
            /// <param name="root">Owned candidate directory.</param>
            /// <param name="guideText">Body of the fixture guide.</param>
            /// <param name="routePrefix">Text identifying this variant in the instruction templates.</param>
            internal static void Write(string root, string guideText, string routePrefix)
            {
                Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["AI_READ_FIRST.md"] = "Read GeurtsTechniqueManifest.md next.",
                    ["GeurtsTechniques/GeurtsAgentTechnique.md"] = "# Codex guide technique",
                    ["README.md"] = "**Version:** 0.11.0",
                    ["Guide.md"] = guideText,
                    ["GeurtsTechniques/GeurtsCommandmentsCompanionTechnique.md"] = "# Companion technique",
                    ["GeurtsTechniques/GeurtsCommandmentsCompanionContract.json"] = ContractJson,
                    ["Tools/AIAgentInstructionTemplates/copilot-instructions.md"] = routePrefix + ": copilot-instructions.md",
                    ["Tools/AIAgentInstructionTemplates/instructions/geurts-unity.instructions.md"] = routePrefix + ": geurts-unity.instructions.md",
                    ["Tools/AIAgentInstructionTemplates/instructions/geurts-game-design.instructions.md"] = routePrefix + ": geurts-game-design.instructions.md"
                };

                List<string> registeredPaths = files.Keys.ToList();
                registeredPaths.Add("GeurtsTechniqueManifest.md");
                files["GeurtsTechniqueManifest.md"] = BuildManifest(registeredPaths);
                foreach (KeyValuePair<string, string> file in files)
                {
                    DocumentationFileOperations.WriteUtf8(
                        DocumentationFileOperations.GetSafeFullPath(root, file.Key),
                        file.Value);
                }
            }

            /// <summary>Builds the legacy fixture package file table with stable path ordering.</summary>
            /// <param name="paths">The paths materialized for the legacy candidate.</param>
            /// <returns>Manifest text that registers the supplied paths.</returns>
            private static string BuildManifest(IEnumerable<string> paths)
            {
                StringBuilder builder = new StringBuilder();
                builder.AppendLine("# Manifest");
                builder.AppendLine("**Version:** 0.11.0");
                builder.AppendLine("<!-- GEURTS-PACKAGE-FILES:BEGIN -->");
                builder.AppendLine("| Path | Version | Role |");
                builder.AppendLine("|---|---:|---|");
                foreach (string path in paths.OrderBy(path => path, StringComparer.Ordinal))
                {
                    builder.Append("| `").Append(path).AppendLine("` | 0.11.0 | Test fixture. |");
                }

                builder.AppendLine("<!-- GEURTS-PACKAGE-FILES:END -->");
                return builder.ToString();
            }

            private const string ContractJson = @"{
  ""schemaVersion"": ""3.0.0"",
  ""packageVersion"": ""0.11.0"",
  ""source"": {
    ""repository"": ""https://github.com/Geurtsy/GeurtsGameForge_Commandments.git"",
    ""branch"": ""main"",
    ""selection"": ""exact-resolved-head-commit-archive""
  },
  ""destination"": {
    ""projectRelativePath"": ""GeurtsGameForgeCommandments"",
    ""replacement"": ""complete-directory"",
    ""access"": ""logically-read-only""
  },
  ""validationEntries"": [
    ""AI_READ_FIRST.md"",
    ""GeurtsTechniqueManifest.md"",
    ""GeurtsTechniques/GeurtsCommandmentsCompanionTechnique.md"",
    ""GeurtsTechniques/GeurtsCommandmentsCompanionContract.json"",
    ""Tools/AIAgentInstructionTemplates/copilot-instructions.md"",
    ""Tools/AIAgentInstructionTemplates/instructions/geurts-unity.instructions.md"",
    ""Tools/AIAgentInstructionTemplates/instructions/geurts-game-design.instructions.md""
  ],
  ""updateUi"": {
    ""actionLabel"": ""Update Geurts Game Forge Commandments"",
    ""confirmationDefault"": ""cancel"",
    ""cancelResult"": ""no-network-or-filesystem-change"",
    ""confirmationTargets"": [
      { ""path"": ""GeurtsGameForgeCommandments"", ""effect"": ""replace-complete-directory"" },
      { ""path"": "".github/copilot-instructions.md"", ""effect"": ""replace-complete-file"" },
      { ""path"": "".github/instructions/geurts-unity.instructions.md"", ""effect"": ""replace-complete-file"" },
      { ""path"": "".github/instructions/geurts-game-design.instructions.md"", ""effect"": ""replace-complete-file"" }
    ]
  },
  ""routeMappings"": [
    { ""template"": ""Tools/AIAgentInstructionTemplates/copilot-instructions.md"", ""target"": "".github/copilot-instructions.md"" },
    { ""template"": ""Tools/AIAgentInstructionTemplates/instructions/geurts-unity.instructions.md"", ""target"": "".github/instructions/geurts-unity.instructions.md"" },
    { ""template"": ""Tools/AIAgentInstructionTemplates/instructions/geurts-game-design.instructions.md"", ""target"": "".github/instructions/geurts-game-design.instructions.md"" }
  ]
}";
        }
    }
}
