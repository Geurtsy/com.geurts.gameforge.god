// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Resolves official stable multiplayer dependencies only for a current explicit install or update.</summary>
    internal static class MultiplayerInstallDependencies
    {
        internal const string MultiplayerId = "com.geurts.gameforge.multiplayer";

        /// <summary>Describes the transport source already included in the reviewed Multiplayer target.</summary>
        [Serializable] private sealed class BundledTransport
        {
            public string packageVersion = null;
            public string fishySteamworksRelease = null;
            public string fishySteamworksCommit = null;
            public string minimumFishNetVersion = null;
            public string minimumSteamworksNetVersion = null;
            public string fishNetRelease = null;
            public string fishNetCommit = null;
            public string steamworksNetRelease = null;
            public string steamworksNetCommit = null;
        }

        /// <summary>Reads the upstream stable release identity without accepting drafts or previews.</summary>
        [Serializable] private sealed class Release
        {
            public string tag_name = null;
            public bool draft = false;
            public bool prerelease = false;
        }

        /// <summary>Reads the external package's real UPM identity and version at its frozen commit.</summary>
        [Serializable] private sealed class Manifest
        {
            public string name = null;
            public string version = null;
        }

        /// <summary>Captures all dependency changes, retained installed inputs and the included transport for one review.</summary>
        internal sealed class Plan
        {
            internal PackageJob[] Jobs = Array.Empty<PackageJob>();
            internal string Summary;
            internal string InstalledIdentity;

            /// <summary>Rejects a changed external installation after resolution or modal confirmation.</summary>
            internal void Validate(IEnumerable<PackageInfo> installed)
            {
                var packages = installed.ToArray();
                if (InstalledIdentity != CaptureInstalled(packages))
                    throw new InvalidOperationException("Multiplayer dependencies changed during review. Select Install or Update again.");
                foreach (var job in Jobs) PackageOperations.ValidateInstall(job, packages.FirstOrDefault(item => item.name == job.id));
            }
        }

        /// <summary>Recognizes releases supporting the bundled transport and explicit dependency transaction contract.</summary>
        internal static bool Applies(BrickEntry entry) => entry.Id == MultiplayerId &&
            SemanticVersion.TryParse(entry.AvailableVersion, out var version) &&
            SemanticVersion.TryParse("0.5.0", out var minimum) && version.CompareTo(minimum) >= 0;

        /// <summary>Preserves manually imported SDKs and refuses a second transport instead of creating duplicate assemblies.</summary>
        internal static void CheckExistingImports(IEnumerable<PackageInfo> installed)
        {
            var packages = installed.ToArray();
            if (packages.Any(item => item.name == "com.firstgeargames.fishysteamworks"))
                throw new InvalidOperationException("A separate FishySteamworks package is installed. Reconcile that import before installing Multiplayer's included transport; nothing was removed.");
            foreach (var identity in new[] { (Package: "com.firstgeargames.fishnet", Assembly: "FishNet.Runtime"),
                (Package: "com.rlabrecque.steamworks.net", Assembly: "com.rlabrecque.steamworks.net"),
                (Package: MultiplayerId, Assembly: "FishySteamworks") })
            {
                var assembly = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().FirstOrDefault(item => item.GetName().Name == identity.Assembly);
                if (assembly != null && !packages.Any(item => item.name == identity.Package))
                    throw new InvalidOperationException(identity.Assembly + " is already imported outside its managed package. Preserve and reconcile that import before installing a duplicate.");
            }
        }

        /// <summary>Freezes latest stable official releases before any confirmation or UPM mutation.</summary>
        internal static async Task<Plan> Resolve(BrickEntry entry, IEnumerable<PackageInfo> installed,
            Func<string, CancellationToken, string, Task<string>> read, Action<string> progress, CancellationToken cancellation,
            Func<string, string, CancellationToken, Task<string>> readTagCommit = null)
        {
            var packages = installed.ToArray();
            var plan = new Plan { InstalledIdentity = CaptureInstalled(packages) };
            var target = UpdateChecker.GitSource.Parse(entry.TargetSource);
            if (!UpdateChecker.IsCommit(entry.TargetCommit) || target.Revision != entry.TargetCommit)
                throw new InvalidDataException("Check Multiplayer's exact Git target before installing dependencies.");
            var transport = JsonUtility.FromJson<BundledTransport>(await ReadDeclaration(target, read, cancellation));
            if (transport == null || transport.packageVersion != entry.AvailableVersion)
                throw new InvalidDataException("The Multiplayer dependency declaration does not match the selected release.");

            // FishySteamworks ships inside Multiplayer with a supported assembly wrapper; importing another copy would duplicate its types/GUIDs.
            progress?.Invoke("Checking the latest stable FishySteamworks transport…");
            var fishy = await Compatible("FirstGearGames/FishySteamworks", transport.fishySteamworksRelease,
                transport.fishySteamworksCommit, read, cancellation, readTagCommit);
            var jobs = new List<PackageJob>();
            var summaries = new List<string> { "FishySteamworks " + fishy.Tag + " · included in Multiplayer (" + fishy.Commit + ")" + fishy.Reason };
            foreach (var dependency in new[] {
                (Id: "com.firstgeargames.fishnet", Name: "FishNet", Repository: "FirstGearGames/FishNet", Path: "Assets/FishNet"),
                (Id: "com.rlabrecque.steamworks.net", Name: "Steamworks.NET", Repository: "rlabrecque/Steamworks.NET", Path: "com.rlabrecque.steamworks.net") })
            {
                cancellation.ThrowIfCancellationRequested();
                progress?.Invoke("Resolving the latest stable " + dependency.Name + "…");
                var release = dependency.Name == "FishNet" ? await Compatible(dependency.Repository, transport.fishNetRelease,
                    transport.fishNetCommit, read, cancellation, readTagCommit) : await Compatible(dependency.Repository, transport.steamworksNetRelease,
                    transport.steamworksNetCommit, read, cancellation, readTagCommit);
                var manifest = JsonUtility.FromJson<Manifest>(await read("https://raw.githubusercontent.com/" + dependency.Repository +
                    "/" + release.Commit + "/" + dependency.Path + "/package.json", cancellation, "application/json"));
                if (manifest == null || manifest.name != dependency.Id || !SemanticVersion.TryParse(manifest.version, out var available))
                    throw new InvalidDataException(dependency.Name + " returned an invalid package manifest.");
                string required = dependency.Name == "FishNet" ? transport.minimumFishNetVersion : transport.minimumSteamworksNetVersion;
                if (!SemanticVersion.TryParse(required, out var minimum) || available.CompareTo(minimum) < 0 || manifest.version.Contains("-"))
                    throw new InvalidDataException(dependency.Name + " has no stable release satisfying this Multiplayer version's declared minimum.");
                var current = packages.SingleOrDefault(item => item.name == dependency.Id);
                if (current != null && SemanticVersion.TryParse(current.version, out var existing) && existing.CompareTo(available) >= 0)
                {
                    summaries.Add(dependency.Name + " " + current.version + " · retained (current or newer)" + release.Reason);
                    continue;
                }
                var job = new PackageJob { id = dependency.Id, name = dependency.Name, version = manifest.version, commit = release.Commit,
                    source = "https://github.com/" + dependency.Repository + ".git?path=/" + dependency.Path + "#" + release.Commit,
                    updating = current != null, compatibilityPreparedSource = current?.source == PackageSource.Local };
                PackageOperations.ValidateInstall(job, current);
                jobs.Add(job);
                summaries.Add(dependency.Name + ": " + (current?.version ?? "not installed") + " → " + manifest.version + " (" + release.Commit + ")" + release.Reason);
            }
            cancellation.ThrowIfCancellationRequested();
            plan.Jobs = jobs.ToArray();
            plan.Summary = string.Join("\n", summaries);
            return plan;
        }

        /// <summary>Uses saved Git access for a private declaration while preserving its exact selected revision.</summary>
        internal static async Task<string> ReadDeclaration(UpdateChecker.GitSource target,
            Func<string, CancellationToken, string, Task<string>> read, CancellationToken cancellation,
            Func<UpdateChecker.GitSource, CancellationToken, Task<string>> privateRead = null)
        {
            if (!UpdateChecker.IsCommit(target.Revision)) throw new InvalidDataException("An exact Multiplayer revision is required.");
            cancellation.ThrowIfCancellationRequested();
            try
            {
                return await read("https://raw.githubusercontent.com/" + target.Repository + "/" + target.Revision + "/" +
                    (target.PackagePath.Length > 0 ? target.PackagePath + "/" : "") + "MultiplayerDependencies.json", cancellation, "application/json");
            }
            catch (IOException error) when (error.Message.Contains("(404)") || error.Message.Contains("(403)"))
            {
                cancellation.ThrowIfCancellationRequested();
                return await (privateRead ?? GitCredentialMetadata.ReadMultiplayerDeclaration)(target, cancellation);
            }
        }

        /// <summary>Allows an explicitly reviewed SDK upgrade from an exact Compatibility-managed output while retaining its folder.</summary>
        internal static bool CanReplacePreparedSource(PackageJob job, PackageInfo installed)
        {
            if (installed?.source != PackageSource.Local || string.IsNullOrEmpty(installed.resolvedPath) || job.id != installed.name)
                return false;
            if (!IsOfficialSdkTarget(job)) return false;
            string managed = Path.GetFullPath(Path.Combine(CatalogueService.ProjectRoot, "Packages/GeurtsCompatibility"));
            string root = Path.GetFullPath(installed.resolvedPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!string.Equals(Path.GetDirectoryName(root), managed, StringComparison.OrdinalIgnoreCase) ||
                !System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(root), "^[a-f0-9]{12}$")) return false;
            // Native UPM changes only the selected reference. The prior prepared folder is never overwritten or deleted.
            for (var directory = new DirectoryInfo(root); directory != null; directory = directory.Parent)
                if ((directory.Attributes & FileAttributes.ReparsePoint) != 0) return false;
            var profiles = Geurts.GameForge.Compatibility.Editor.CompatibilityPreflight.Profiles().Where(item =>
                !item.privateLicensedSource && item.optionalInstalledPackageIdentity == installed.name && item.outputVersion == installed.version).ToArray();
            if (profiles.Length != 1) return false;
            var profile = profiles[0];
            var source = Geurts.GameForge.Compatibility.Editor.CompatibilityPreflight.Validate(profile.identifier, root);
            return source.Admitted && source.AlreadyCompatible &&
                Geurts.GameForge.Compatibility.Editor.CompatibilityPreflight.InspectNativeRequirements(profile.identifier).Satisfied;
        }

        /// <summary>Restricts external package dispatch to the two official SDK repositories and exact UPM subpaths.</summary>
        internal static bool IsOfficialSdkTarget(PackageJob job)
        {
            if (job == null || string.IsNullOrWhiteSpace(job.source) ||
                job.id != "com.firstgeargames.fishnet" && job.id != "com.rlabrecque.steamworks.net") return false;
            try
            {
                var target = UpdateChecker.GitSource.Parse(job.source);
                return job.id == "com.firstgeargames.fishnet" && target.Repository == "FirstGearGames/FishNet" && target.PackagePath == "Assets/FishNet" ||
                    job.id == "com.rlabrecque.steamworks.net" && target.Repository == "rlabrecque/Steamworks.NET" && target.PackagePath == "com.rlabrecque.steamworks.net";
            }
            catch (ArgumentException) { return false; }
            catch (FormatException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (InvalidDataException) { return false; }
        }

        /// <summary>Selects the release-qualified stable dependency instead of installing an untested newer upstream revision.</summary>
        private static async Task<(string Tag, string Commit, string Reason)> Compatible(string repository, string qualifiedTag, string qualifiedCommit,
            Func<string, CancellationToken, string, Task<string>> read, CancellationToken cancellation,
            Func<string, string, CancellationToken, Task<string>> readTagCommit)
        {
            if (string.IsNullOrWhiteSpace(qualifiedTag) || !UpdateChecker.IsCommit(qualifiedCommit))
                throw new InvalidDataException(repository + " has no verified compatible source in this Multiplayer release.");
            string observed;
            string reason;
            try
            {
                var latest = await Latest(repository, read, cancellation);
                if (latest.Tag == qualifiedTag && latest.Commit == qualifiedCommit) return (latest.Tag, latest.Commit, "");
                observed = (await read("https://api.github.com/repos/" + repository + "/commits/" + Uri.EscapeDataString(qualifiedTag),
                    cancellation, "application/vnd.github.sha")).Trim();
                reason = " · upstream latest " + latest.Tag + " is not qualified; using the newest verified compatible release";
            }
            catch (IOException error) when (error.Message.Contains("(403)") || error.Message.Contains("(429)"))
            {
                // Latest-release availability is advisory; the release-qualified tag must still match its reviewed commit.
                cancellation.ThrowIfCancellationRequested();
                observed = (await (readTagCommit ?? GitCredentialMetadata.ReadReleaseTagCommit)(repository, qualifiedTag, cancellation)).Trim();
                cancellation.ThrowIfCancellationRequested();
                reason = " · GitHub API access limited; latest release unknown; qualified release verified through Git";
            }
            if (observed != qualifiedCommit) throw new InvalidDataException(repository + " changed its qualified release identity. No package was installed.");
            return (qualifiedTag, qualifiedCommit, reason);
        }

        /// <summary>Resolves a stable release tag to its immutable commit, preserving vendor tag and package-version differences.</summary>
        private static async Task<(string Tag, string Commit)> Latest(string repository,
            Func<string, CancellationToken, string, Task<string>> read, CancellationToken cancellation)
        {
            var release = JsonUtility.FromJson<Release>(await read("https://api.github.com/repos/" + repository + "/releases/latest",
                cancellation, "application/vnd.github+json"));
            if (release == null || release.draft || release.prerelease || string.IsNullOrWhiteSpace(release.tag_name))
                throw new InvalidDataException(repository + " has no verified stable release. Retry when its source is available.");
            string commit = (await read("https://api.github.com/repos/" + repository + "/commits/" + Uri.EscapeDataString(release.tag_name),
                cancellation, "application/vnd.github.sha")).Trim();
            if (!UpdateChecker.IsCommit(commit)) throw new InvalidDataException(repository + " did not resolve to an exact commit.");
            return (release.tag_name, commit);
        }

        /// <summary>Captures package identity/source observations so a stale review cannot replace changed user inputs.</summary>
        private static string CaptureInstalled(IEnumerable<PackageInfo> packages) => string.Join("\n", packages
            .Where(item => item.name == "com.firstgeargames.fishnet" || item.name == "com.rlabrecque.steamworks.net" || item.name == "com.firstgeargames.fishysteamworks")
            .OrderBy(item => item.name).Select(item => item.name + "|" + item.version + "|" + item.source + "|" + item.packageId + "|" + item.git?.hash));
    }
}
