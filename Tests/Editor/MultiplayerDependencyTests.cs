// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Protects external-source resolution, cancellation and the exact dependency review before package mutation.</summary>
    public sealed class MultiplayerDependencyTests
    {
        private const string Commit = "1111111111111111111111111111111111111111";
        private const string FishyCommit = "2222222222222222222222222222222222222222";
        private const string DependencyCommit = "3333333333333333333333333333333333333333";

        /// <summary>Constructs a verified uninstalled Multiplayer target without touching project state.</summary>
        private static BrickEntry Entry() => new BrickEntry {
            Catalogue = new CatalogueEntry { id = MultiplayerInstallDependencies.MultiplayerId, name = "Geurts Game Forge Multiplayer",
                released = true, sourceKind = "git", source = "https://github.com/Geurtsy/GeurtsGameForge.git?path=Packages/com.geurts.gameforge.multiplayer#" + Commit,
                version = "0.5.0", dependencies = Array.Empty<CatalogueDependency>(), requiredTools = Array.Empty<string>(), minimumUnity = "6000.6", maximumUnity = "" },
            AvailableVersion = "0.5.0", TargetCommit = Commit,
            TargetSource = "https://github.com/Geurtsy/GeurtsGameForge.git?path=Packages/com.geurts.gameforge.multiplayer#" + Commit,
            UpdateState = UPDATE_STATE.AVAILABLE };

        /// <summary>Returns bounded official-source responses while preserving release-tag versus UPM-version differences.</summary>
        private static Task<string> Read(string url, CancellationToken cancellation, string accept)
        {
            cancellation.ThrowIfCancellationRequested();
            if (url.EndsWith("MultiplayerDependencies.json", StringComparison.Ordinal))
                return Task.FromResult("{\"packageVersion\":\"0.5.0\",\"fishNetRelease\":\"4.7.3\",\"fishNetCommit\":\"3333333333333333333333333333333333333333\",\"steamworksNetRelease\":\"2025.165.0\",\"steamworksNetCommit\":\"3333333333333333333333333333333333333333\",\"minimumFishNetVersion\":\"4.7.2\",\"minimumSteamworksNetVersion\":\"2025.165.0\",\"fishySteamworksRelease\":\"4.1.1\",\"fishySteamworksCommit\":\"" + FishyCommit + "\"}");
            if (url.EndsWith("releases/latest", StringComparison.Ordinal))
                return Task.FromResult("{\"tag_name\":\"" + (url.Contains("FishySteamworks") ? "4.1.1" : url.Contains("FishNet") ? "4.7.4" : "2025.165.0") + "\",\"draft\":false,\"prerelease\":false}");
            if (url.Contains("/commits/")) return Task.FromResult(url.Contains("FishySteamworks") ? FishyCommit : DependencyCommit);
            if (url.EndsWith("package.json", StringComparison.Ordinal))
                return Task.FromResult(url.Contains("FirstGearGames/FishNet") ? "{\"name\":\"com.firstgeargames.fishnet\",\"version\":\"4.7.2\"}" :
                    "{\"name\":\"com.rlabrecque.steamworks.net\",\"version\":\"2025.165.0\"}");
            throw new InvalidOperationException("Unexpected metadata request: " + url);
        }

        /// <summary>Requires immutable Git jobs for missing SDKs and includes exactly one bundled Steam transport.</summary>
        [Test] public async Task MissingDependenciesResolveFromOfficialStableReleases()
        {
            var plan = await MultiplayerInstallDependencies.Resolve(Entry(), Array.Empty<PackageInfo>(), Read, null, default);
            Assert.That(plan.Jobs.Select(item => item.id), Is.EquivalentTo(new[] { "com.firstgeargames.fishnet", "com.rlabrecque.steamworks.net" }));
            Assert.That(plan.Jobs.All(item => item.commit == DependencyCommit && item.source.EndsWith("#" + DependencyCommit, StringComparison.Ordinal)), Is.True);
            Assert.That(plan.Jobs.All(PackageOperations.ValidJobIdentity), Is.True, "The real package queue must admit the SDK plan.");
            foreach (var job in plan.Jobs) PackageOperations.ValidateInstall(job, null);
            Assert.That(plan.Summary, Does.Contain("FishySteamworks 4.1.1").And.Contain("included").And.Contain("2025.165.0"));
        }

        /// <summary>Limited API access still requires every qualified Git tag to match the reviewed immutable source.</summary>
        [TestCase(403, "latest")]
        [TestCase(429, "latest")]
        [TestCase(403, "commit")]
        [TestCase(403, "qualified")]
        public async Task LimitedApiUsesVerifiedQualifiedGitTags(int status, string stage)
        {
            var verifiedRepositories = new List<string>();
            Task<string> Limited(string url, CancellationToken token, string accept)
            {
                if (stage == "latest" && url.EndsWith("releases/latest", StringComparison.Ordinal) ||
                    stage == "commit" && url.Contains("/commits/") ||
                    stage == "qualified" && url.EndsWith("/commits/4.7.3", StringComparison.Ordinal))
                    throw new IOException("API access limited (" + status + ")");
                return Read(url, token, accept);
            }
            Task<string> VerifyTag(string repository, string tag, CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                verifiedRepositories.Add(repository);
                Assert.That(tag, Is.EqualTo(repository.EndsWith("FishySteamworks", StringComparison.Ordinal) ? "4.1.1" :
                    repository.EndsWith("FishNet", StringComparison.Ordinal) ? "4.7.3" : "2025.165.0"));
                return Task.FromResult(repository.EndsWith("FishySteamworks", StringComparison.Ordinal) ? FishyCommit : DependencyCommit);
            }
            var plan = await MultiplayerInstallDependencies.Resolve(Entry(), Array.Empty<PackageInfo>(), Limited, null, default, VerifyTag);
            Assert.That(verifiedRepositories.Count, Is.EqualTo(stage == "qualified" ? 1 : 3));
            Assert.That(plan.Jobs.All(item => item.commit == DependencyCommit), Is.True);
            Assert.That(plan.Summary, Does.Contain("latest release unknown").And.Contain("verified through Git"));
        }

        /// <summary>Changed tags, unreachable Git and cancellation cannot produce a fallback installation plan.</summary>
        [TestCase("changed tag")]
        [TestCase("unreachable")]
        [TestCase("cancelled")]
        [TestCase("unrelated HTTP failure")]
        public void LimitedApiDoesNotBypassSourceOrCancellationGuards(string failure)
        {
            using var cancellation = new CancellationTokenSource();
            int fallbacks = 0;
            Task<string> Limited(string url, CancellationToken token, string accept)
            {
                if (url.EndsWith("releases/latest", StringComparison.Ordinal))
                    throw new IOException("Unavailable (" + (failure == "unrelated HTTP failure" ? 500 : 403) + ")");
                return Read(url, token, accept);
            }
            Task<string> VerifyTag(string repository, string tag, CancellationToken token)
            {
                fallbacks++;
                if (failure == "unreachable") throw new IOException("Git unavailable");
                if (failure == "cancelled") cancellation.Cancel();
                return Task.FromResult(DependencyCommit);
            }
            Assert.CatchAsync<Exception>(async () => await MultiplayerInstallDependencies.Resolve(Entry(), Array.Empty<PackageInfo>(), Limited, null,
                cancellation.Token, VerifyTag));
            Assert.That(fallbacks, Is.EqualTo(failure == "unrelated HTTP failure" ? 0 : 1));
        }

        /// <summary>Private metadata uses the same frozen revision; unrelated failures never invoke saved Git access.</summary>
        [TestCase(403)]
        [TestCase(404)]
        [TestCase(500)]
        public async Task PrivateDeclarationFallbackPreservesSelectedRevision(int status)
        {
            var target = UpdateChecker.GitSource.Parse(Entry().TargetSource);
            int fallbacks = 0;
            Task<string> Unavailable(string url, CancellationToken token, string accept) => throw new IOException("Unavailable (" + status + ")");
            Task<string> SavedGit(UpdateChecker.GitSource selected, CancellationToken token)
            {
                fallbacks++; Assert.That(selected.Revision, Is.EqualTo(Commit));
                Assert.That(selected.PackagePath, Is.EqualTo("Packages/com.geurts.gameforge.multiplayer"));
                return Task.FromResult("selected declaration");
            }
            if (status == 500)
                Assert.ThrowsAsync<IOException>(async () => await MultiplayerInstallDependencies.ReadDeclaration(target, Unavailable, default, SavedGit));
            else Assert.That(await MultiplayerInstallDependencies.ReadDeclaration(target, Unavailable, default, SavedGit), Is.EqualTo("selected declaration"));
            Assert.That(fallbacks, Is.EqualTo(status == 500 ? 0 : 1));
            using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
            Assert.CatchAsync<OperationCanceledException>(async () => await MultiplayerInstallDependencies.ReadDeclaration(target, Unavailable, cancelled.Token, SavedGit));
            Assert.That(fallbacks, Is.EqualTo(status == 500 ? 0 : 1));
        }

        /// <summary>Rejects external removals and foreign mirrors at the same identity gate used by single and grouped dispatch.</summary>
        [Test] public void SdkDispatchRejectsOtherPackagesMirrorsAndRemovals()
        {
            var job = new PackageJob { id = "com.rlabrecque.steamworks.net", source = "https://github.com/rlabrecque/Steamworks.NET.git?path=/com.rlabrecque.steamworks.net#" + DependencyCommit };
            Assert.That(PackageOperations.ValidJobIdentity(job), Is.True);
            job.remove = true; Assert.That(PackageOperations.ValidJobIdentity(job), Is.False);
            job.remove = false; job.source = job.source.Replace("rlabrecque/Steamworks.NET", "other/Steamworks.NET");
            Assert.That(PackageOperations.ValidJobIdentity(job), Is.False);
            job.id = "com.other.package"; Assert.That(PackageOperations.ValidJobIdentity(job), Is.False);
        }

        /// <summary>Rejects stale bundled transport, preview metadata and unreachable sources before a plan can authorize mutation.</summary>
        [TestCase("changed tag")]
        [TestCase("preview")]
        [TestCase("offline")]
        public void UnverifiedLatestReleaseDoesNotProduceInstallPlan(string failure)
        {
            Task<string> Broken(string url, CancellationToken cancellation, string accept)
            {
                if (failure == "offline") throw new IOException("Offline");
                if (failure == "changed tag" && url.Contains("/commits/") && url.Contains("FishySteamworks"))
                    return Task.FromResult(DependencyCommit);
                if (failure == "preview" && url.EndsWith("releases/latest", StringComparison.Ordinal))
                    return Task.FromResult("{\"tag_name\":\"preview\",\"prerelease\":true}");
                return Read(url, cancellation, accept);
            }
            Assert.CatchAsync<Exception>(async () => await MultiplayerInstallDependencies.Resolve(Entry(), Array.Empty<PackageInfo>(), Broken, null, default));
        }

        /// <summary>Preserves a newer maintained source instead of silently downgrading it to an upstream release.</summary>
        [Test] public async Task NewerExistingSourcesAreRetainedAndChangedReviewIsRejected()
        {
            var installed = new[] { JsonUtility.FromJson<PackageInfo>("{\"m_Name\":\"com.firstgeargames.fishnet\",\"m_Version\":\"5.0.4-geurts.1\"}") };
            Assert.That(installed[0].name, Is.EqualTo("com.firstgeargames.fishnet"));
            var plan = await MultiplayerInstallDependencies.Resolve(Entry(), installed, Read, null, default);
            Assert.That(plan.Jobs.Select(item => item.id), Is.EquivalentTo(new[] { "com.rlabrecque.steamworks.net" }));
            plan.Validate(installed);
            Assert.Throws<InvalidOperationException>(() => plan.Validate(Array.Empty<PackageInfo>()));
        }

        /// <summary>Shows the frozen whole plan in one confirmation and dispatches no accepted mutation when cancelled.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public async Task ExplicitActionReviewsDependenciesTogether(bool accept)
        {
            using var controller = new BrickManagerController(new CatalogueService(), () => Array.Empty<PackageInfo>());
            controller.Entries.Clear(); var entry = Entry(); controller.Entries.Add(entry);
            controller.ExternalBusyReasonForTests = () => null;
            controller.RequiredToolProblemForTests = () => null;
            controller.DependencyReadForTests = Read;
            int reviews = 0, accepted = 0;
            controller.Confirm = (title, details, yes, no) => {
                reviews++; Assert.That(details, Does.Contain("4.7.2").And.Contain("upstream latest 4.7.4").And.Contain("4.1.1").And.Contain("2025.165.0"));
                Assert.That(no, Is.EqualTo("Cancel")); return accept;
            };
            controller.BeginForTests = (jobs, confirmed) => {
                if (confirmed) { accepted++; Assert.That(jobs.Count(), Is.EqualTo(3)); }
                return confirmed;
            };
            await controller.InstallWithDependencies(new[] { entry }, false);
            Assert.That(reviews, Is.EqualTo(1), controller.Message);
            Assert.That(accepted, Is.EqualTo(accept ? 1 : 0));
        }

        /// <summary>AI updates resolve the same official SDK group without foreground review or a second updater.</summary>
        [Test] public async Task BackgroundMultiplayerUsesResolvedGroupedTransaction()
        {
            var entry = StandaloneEntry(true);
            using var controller = new BrickManagerController(new CatalogueService(), () => new[] { entry.Installed });
            controller.Entries.Clear(); controller.Entries.Add(entry);
            controller.ExternalBusyReasonForTests = () => null; controller.RequiredToolProblemForTests = () => null;
            controller.DependencyReadForTests = ReadStandalone;
            controller.Confirm = (title, details, yes, no) => throw new InvalidOperationException("Foreground dialog forbidden");
            int dispatched = 0;
            controller.BeginForTests = (jobs, confirmed) => {
                Assert.That(confirmed, Is.True);
                Assert.That(jobs.Select(job => job.id), Is.EquivalentTo(new[] { entry.Id, "com.firstgeargames.fishnet", "com.rlabrecque.steamworks.net" }));
                dispatched++; return true;
            };
            Assert.That(await controller.UpdateInBackgroundAsync(new[] { entry }, true), Is.True, controller.Message);
            Assert.That(dispatched, Is.EqualTo(1));
        }

        /// <summary>Creates a standalone Multiplayer target with the retained external dependency contract.</summary>
        /// <param name="installed">Whether an older Git installation is eligible for Update.</param>
        private static BrickEntry StandaloneEntry(bool installed)
        {
            var entry = Entry();
            entry.Catalogue.version = entry.AvailableVersion = "0.6.0";
            entry.Catalogue.source = entry.TargetSource = "https://github.com/Geurtsy/com.geurts.gameforge.multiplayer.git#" + Commit;
            if (installed) entry.Installed = InstalledPackage(entry.Id, "0.5.0");
            return entry;
        }

        /// <summary>Supplies a registered package observation without changing Unity's actual packages.</summary>
        /// <param name="identifier">Package identity observed by the controller.</param>
        /// <param name="version">Installed semantic version used by action eligibility.</param>
        private static PackageInfo InstalledPackage(string identifier, string version)
        {
            string source = "https://github.com/Geurtsy/" + identifier + ".git";
            var package = UpdateStatusTests.Package(version, DependencyCommit, source);
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(PackageInfo).GetField("m_Name", flags).SetValue(package, identifier);
            typeof(PackageInfo).GetField("m_PackageId", flags).SetValue(package, identifier + "@" + source);
            return package;
        }

        /// <summary>Serves the standalone declaration through the same bounded official SDK responses.</summary>
        /// <param name="url">Requested official metadata endpoint.</param>
        /// <param name="cancellation">Cancellation of this explicit review.</param>
        /// <param name="accept">Requested metadata content type.</param>
        /// <returns>The controlled response without network or package mutation.</returns>
        private static async Task<string> ReadStandalone(string url, CancellationToken cancellation, string accept)
            => (await Read(url, cancellation, accept)).Replace("\"packageVersion\":\"0.5.0\"", "\"packageVersion\":\"0.6.0\"");

        /// <summary>Both bulk buttons exclude unrelated current/planned cards before Multiplayer's frozen review.</summary>
        /// <param name="updating">Selects Update All rather than Install All.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void BulkActionsReviewOnlyEligibleMultiplayerTargets(bool updating)
        {
            var multiplayer = StandaloneEntry(updating);
            var current = new BrickEntry { Catalogue = new CatalogueEntry { id = BrickHost.GodId, released = true },
                Installed = InstalledPackage(BrickHost.GodId, "0.47.4"), UpdateState = UPDATE_STATE.UP_TO_DATE };
            var planned = new BrickEntry { Catalogue = new CatalogueEntry { id = "com.geurts.gameforge.planned", released = false } };
            var installed = updating ? new[] { current.Installed, multiplayer.Installed } : new[] { current.Installed };
            using var controller = new BrickManagerController(new CatalogueService(), () => installed);
            controller.Entries.Clear(); controller.Entries.AddRange(new[] { current, multiplayer, planned });
            controller.ExternalBusyReasonForTests = () => null;
            controller.RequiredToolProblemForTests = () => null;
            controller.DependencyReadForTests = ReadStandalone;
            int reviews = 0, dispatches = 0;
            controller.Confirm = (title, details, yes, no) => { reviews++; return true; };
            controller.BeginForTests = (jobs, confirmed) => {
                Assert.That(confirmed, Is.True); dispatches++;
                Assert.That(jobs.Select(job => job.id), Is.EquivalentTo(new[] { multiplayer.Id, "com.firstgeargames.fishnet", "com.rlabrecque.steamworks.net" }));
                Assert.That(jobs.Single(job => job.id == multiplayer.Id).updating, Is.EqualTo(updating));
                return true;
            };
            // These are the real bulk-button arguments, including informational cards.
            controller.InstallOrUpdate(controller.Entries, updating);
            Assert.That(reviews, Is.EqualTo(1), controller.Message);
            Assert.That(dispatches, Is.EqualTo(1), controller.Message);
        }

        /// <summary>A current Multiplayer card starts no SDK lookup for another eligible bulk target.</summary>
        /// <param name="updating">Selects Update All rather than Install All.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void IneligibleMultiplayerDoesNotResolveDependencies(bool updating)
        {
            var multiplayer = StandaloneEntry(true); multiplayer.UpdateState = UPDATE_STATE.UP_TO_DATE;
            var other = Entry(); other.Catalogue.id = "com.geurts.gameforge.example";
            other.Catalogue.source = other.TargetSource = "https://github.com/Geurtsy/com.geurts.gameforge.example.git#" + Commit;
            if (updating) other.Installed = InstalledPackage(other.Id, "0.4.0");
            var installed = updating ? new[] { multiplayer.Installed, other.Installed } : new[] { multiplayer.Installed };
            using var controller = new BrickManagerController(new CatalogueService(), () => installed);
            controller.Entries.Clear(); controller.Entries.AddRange(new[] { multiplayer, other });
            controller.ExternalBusyReasonForTests = () => null;
            controller.RequiredToolProblemForTests = () => null;
            controller.DependencyReadForTests = (url, cancellation, accept) => throw new InvalidOperationException("An ineligible Multiplayer card must not resolve SDKs.");
            int dispatches = 0;
            controller.Confirm = (title, details, yes, no) => true;
            controller.BeginForTests = (jobs, confirmed) => {
                Assert.That(confirmed, Is.True); dispatches++;
                Assert.That(jobs.Select(job => job.id), Is.EquivalentTo(new[] { other.Id }));
                return true;
            };
            controller.InstallOrUpdate(controller.Entries, updating);
            Assert.That(dispatches, Is.EqualTo(1), controller.Message);
        }

        /// <summary>A genuine target change during resolution still blocks every review and package dispatch.</summary>
        [Test] public async Task ChangedMultiplayerTargetDuringResolutionRemainsBlocked()
        {
            using var controller = new BrickManagerController(new CatalogueService(), () => Array.Empty<PackageInfo>());
            controller.Entries.Clear(); var entry = StandaloneEntry(false); controller.Entries.Add(entry);
            controller.ExternalBusyReasonForTests = () => null;
            var declaration = new TaskCompletionSource<string>();
            controller.DependencyReadForTests = (url, cancellation, accept) => url.EndsWith("MultiplayerDependencies.json", StringComparison.Ordinal)
                ? declaration.Task : ReadStandalone(url, cancellation, accept);
            int reviews = 0, dispatches = 0;
            controller.Confirm = (title, details, yes, no) => { reviews++; return true; };
            controller.BeginForTests = (jobs, confirmed) => { dispatches++; return true; };
            var operation = controller.InstallWithDependencies(new[] { entry }, false);
            Assert.That(operation.IsCompleted, Is.False);
            entry.TargetCommit = new string('f', 40);
            entry.TargetSource = "https://github.com/Geurtsy/com.geurts.gameforge.multiplayer.git#" + entry.TargetCommit;
            declaration.SetResult(await ReadStandalone("MultiplayerDependencies.json", default, "application/json"));
            await operation;
            Assert.That(reviews, Is.Zero); Assert.That(dispatches, Is.Zero);
            Assert.That(controller.ActionNoticeMessage, Does.Contain("selected package changed"));
        }

        /// <summary>Closing during dependency resolution withdraws the action before confirmation and prevents duplicate clicks.</summary>
        [Test] public async Task ClosingControllerCancelsResolutionWithoutDispatch()
        {
            using var controller = new BrickManagerController(new CatalogueService(), () => Array.Empty<PackageInfo>());
            controller.Entries.Clear(); var entry = Entry(); controller.Entries.Add(entry);
            controller.ExternalBusyReasonForTests = () => null;
            controller.DependencyReadForTests = async (url, cancellation, accept) => { await Task.Delay(Timeout.Infinite, cancellation); return ""; };
            controller.Confirm = (a, b, c, d) => throw new Exception("A closed owner cannot ask for confirmation.");
            controller.BeginForTests = (jobs, confirmed) => throw new Exception("A closed owner cannot dispatch packages.");
            var operation = controller.InstallWithDependencies(new[] { entry }, false);
            Assert.That(controller.Busy, Is.True);
            controller.Dispose(); await operation;
        }

        /// <summary>Allows an explicitly reviewed upgrade of a known managed SDK, retaining its complete old folder and blocking a manual copy.</summary>
        [Test] public async Task PreparedSdkUpgradePreservesOldSourceAndRejectsUnmanagedImports()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-geurts-multiplayer-fixture") < 0)
                Assert.Ignore("Requires the disposable dependency fixture and its prepared SDK.");
            string root = Path.GetFullPath(Path.Combine(CatalogueService.ProjectRoot, "Packages/GeurtsCompatibility/c0d3c0d3c0d3"));
            Assert.That(Directory.Exists(root), Is.False);
            var original = PackageInfo.GetAllRegisteredPackages().Single(item => item.name == "com.rlabrecque.steamworks.net");
            try
            {
                foreach (string path in Directory.GetFiles(original.resolvedPath, "*", SearchOption.AllDirectories))
                {
                    string destination = Path.Combine(root, path.Substring(original.resolvedPath.Length + 1));
                    Assert.That(destination.Length, Is.LessThan(260));
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)); File.Copy(path, destination, false);
                }
                var package = UpdateStatusTests.Package(original.version, DependencyCommit, "file:GeurtsCompatibility/c0d3c0d3c0d3", PackageSource.Local);
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(PackageInfo).GetField("m_Name", flags).SetValue(package, original.name);
                typeof(PackageInfo).GetField("m_ResolvedPath", flags).SetValue(package, root);
                var before = Geurts.GameForge.Compatibility.Editor.CompatibilityPreflight.Validate("steamworks_net_2025_165_0_unity66_windows_x64", root);
                Task<string> ReadNewer(string url, CancellationToken cancellation, string accept) =>
                    url.EndsWith("package.json", StringComparison.Ordinal) && url.Contains("Steamworks.NET") ?
                    Task.FromResult("{\"name\":\"com.rlabrecque.steamworks.net\",\"version\":\"2025.166.0\"}") : Read(url, cancellation, accept);
                var plan = await MultiplayerInstallDependencies.Resolve(Entry(), new[] { package }, ReadNewer, null, default);
                var job = plan.Jobs.Single(item => item.id == original.name);
                Assert.That(job.compatibilityPreparedSource, Is.True);
                PackageOperations.ValidateInstall(job, package);
                Assert.That(Geurts.GameForge.Compatibility.Editor.CompatibilityPreflight.Validate("steamworks_net_2025_165_0_unity66_windows_x64", root).SourceFingerprint,
                    Is.EqualTo(before.SourceFingerprint));
                job.compatibilityPreparedSource = false;
                Assert.Throws<InvalidOperationException>(() => PackageOperations.ValidateInstall(job, package));
                job.compatibilityPreparedSource = true;
                typeof(PackageInfo).GetField("m_ResolvedPath", flags).SetValue(package, original.resolvedPath);
                Assert.Throws<InvalidOperationException>(() => PackageOperations.ValidateInstall(job, package));
            }
            finally
            {
                if (Directory.Exists(root) && Path.GetDirectoryName(root) == Path.GetFullPath(Path.Combine(CatalogueService.ProjectRoot, "Packages/GeurtsCompatibility")))
                    Directory.Delete(root, true);
            }
        }
    }
}
