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
