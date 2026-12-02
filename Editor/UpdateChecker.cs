// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Checks the configured Git reference or verified catalogue release without changing packages.</summary>
    public static class UpdateChecker
    {
        /// <summary>Carries the package identity and version from package.json at the selected revision.</summary>
        [Serializable] private sealed class Manifest { public string name = null; public string version = null; }
        /// <summary>Carries the root package tree reference from Git commit metadata.</summary>
        [Serializable] private sealed class GitCommit { public GitObject tree = null; }
        /// <summary>Carries a Git object identity and its path and kind when returned in a tree listing.</summary>
        [Serializable] private sealed class GitObject { public string sha = null; public string path = null; public string type = null; }
        /// <summary>Carries a Git tree listing and its completeness signal.</summary>
        [Serializable] private sealed class GitTree { public GitObject[] tree = null; public bool truncated = false; }
        /// <summary>Carries the ancestry status for the comparison between installed and candidate commits.</summary>
        [Serializable] private sealed class Comparison { public string status = null; }

        /// <summary>Checks one brick. Unknown, unreachable and development sources never become 'up to date'.</summary>
        /// <param name="entry">Caller-supplied BrickEntry input selecting the entry for this operation.</param>
        /// <param name="cancellation">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public static Task Check(BrickEntry entry, CancellationToken cancellation = default)
            => CheckConfigured(entry, null, cancellation);

        /// <summary>Checks the configured package source and retries access-denied metadata using the existing Git credentials.</summary>
        /// <param name="entry">Package row that receives the result.</param>
        /// <param name="changed">Optional observer of progress and state changes.</param>
        /// <param name="cancellation">Token for the metadata requests.</param>
        /// <returns>The task that completes when the check has updated the row.</returns>
        internal static async Task CheckConfigured(BrickEntry entry, Action changed, CancellationToken cancellation = default)
        {
            await Check(entry, CatalogueService.ReadMetadata, changed, cancellation);
            // Unity's Git installation can use saved credentials while public GitHub metadata cannot.
            if (entry.UpdateState == UPDATE_STATE.FAILED && (entry.CheckMessage.Contains("(404)") || entry.CheckMessage.Contains("(403)")))
                await GitCredentialMetadata.Check(entry, changed, cancellation);
        }

        /// <summary>Resolves and verifies one package candidate and records its availability without dispatching an update.</summary>
        /// <param name="entry">Package row to inspect and update with the result.</param>
        /// <param name="read">Reader of remote metadata by URL, cancellation token and accepted media type.</param>
        /// <param name="changed">Optional observer of progress and state changes.</param>
        /// <param name="cancellation">Token for the metadata requests.</param>
        /// <returns>The task that completes after the row records an outcome.</returns>
        internal static async Task Check(BrickEntry entry, Func<string, CancellationToken, string, Task<string>> read,
            Action changed = null, CancellationToken cancellation = default)
        {
            entry.TargetSource = null; entry.TargetCommit = null; entry.AvailableVersion = null; entry.CheckedSource = null;
            if (entry.IsPlanned)
            {
                entry.UpdateState = UPDATE_STATE.UNKNOWN;
                entry.CheckMessage = "Planned package. A release is not available yet.";
                entry.LastChecked = null;
                changed?.Invoke();
                return;
            }
            if (entry.Installed != null && entry.Installed.source != PackageSource.Git)
            {
                entry.UpdateState = UPDATE_STATE.LOCAL_DEVELOPMENT;
                entry.CheckMessage = "Only Git installations are supported. Preserve and publish source changes before switching to a verified Git release with Unity Package Manager.";
                changed?.Invoke(); return;
            }
            entry.UpdateState = UPDATE_STATE.CHECKING;
            Stage(entry, "Checking the configured package source…", changed);
            try
            {
                string source = SelectSource(entry, out bool catalogueSource);
                if (source == null)
                {
                    entry.UpdateState = UPDATE_STATE.UNKNOWN;
                    entry.CheckMessage = "No released catalogue source or supported configured Git source is known.";
                    return;
                }
                entry.CheckedSource = source;
                if (source.StartsWith("https://github.com/", StringComparison.Ordinal))
                {
                    var target = GitSource.Parse(source);
                    Stage(entry, "Resolving Git reference " + target.Revision + "…", changed);
                    // SHA media type avoids the large commit response, including unrelated file patches.
                    string commit = (await read("https://api.github.com/repos/" + target.Repository + "/commits/" +
                        Uri.EscapeDataString(target.Revision), cancellation, "application/vnd.github.sha")).Trim();
                    if (!IsCommit(commit)) throw new InvalidDataException("Git source returned no exact commit.");
                    Stage(entry, "Reading package version from Git revision " + Short(commit) + "…", changed);
                    var manifest = JsonUtility.FromJson<Manifest>(await read("https://raw.githubusercontent.com/" + target.Repository +
                        "/" + commit + "/" + (target.PackagePath.Length > 0 ? target.PackagePath + "/" : "") + "package.json",
                        cancellation, "application/json"));
                    if (manifest == null || manifest.name != entry.Id || !SemanticVersion.TryParse(manifest.version, out _))
                        throw new InvalidDataException("Source package identity/version does not match this entry.");
                    if (catalogueSource && manifest.version != entry.Catalogue.version)
                        throw new InvalidDataException("Catalogue version does not match the actual source package.");
                    entry.AvailableVersion = manifest.version;
                    entry.TargetCommit = commit;
                    // Keep a user's moving branch in their manifest so the next check still follows it.
                    // PackageOperations verifies the actual resolved version AND this checked commit.
                    source = target.Pinned(commit);
                    entry.TargetSource = source;
                    if (entry.Installed != null && SemanticVersion.TryParse(entry.Installed.version, out var installed) &&
                        SemanticVersion.TryParse(manifest.version, out var available) && installed.CompareTo(available) == 0 &&
                        IsCommit(entry.Installed.git?.hash) && entry.Installed.git.hash != commit)
                    {
                        // Only equal versions at different known commits need a subtree and ancestry comparison.
                        Stage(entry, "Comparing package contents for the two Git revisions…", changed);
                        string oldTree = await PackageTree(target, entry.Installed.git.hash, read, cancellation);
                        string newTree = await PackageTree(target, commit, read, cancellation);
                        if (oldTree == newTree)
                        {
                            entry.UpdateState = UPDATE_STATE.UP_TO_DATE;
                            entry.CheckMessage = "The package contents and version match Git. Only repository history changed.";
                            return;
                        }
                        Stage(entry, "Checking whether the Git revision is newer than the installed revision…", changed);
                        var comparison = JsonUtility.FromJson<Comparison>(await read("https://api.github.com/repos/" +
                            target.Repository + "/compare/" + entry.Installed.git.hash + "..." + commit + "?per_page=1",
                            cancellation, "application/vnd.github+json"));
                        if (comparison?.status == "behind")
                        {
                            SetInstalledNewer(entry, "The installed Git revision is newer than this source. No update is needed.");
                            return;
                        }
                        if (comparison?.status == "diverged")
                        {
                            entry.UpdateState = UPDATE_STATE.VERSION_WARNING;
                            entry.CheckMessage = "The package contents differ at the same version, and Git history has diverged. Review the revisions before continuing.";
                            return;
                        }
                        if (comparison?.status != "ahead") throw new InvalidDataException("Git returned no usable revision comparison.");
                    }
                }
                else
                    throw new InvalidOperationException("Only GitHub HTTPS package sources are supported. Publish the package to Git before installing it.");
                cancellation.ThrowIfCancellationRequested();
                entry.TargetSource = source;
                Classify(entry);
            }
            catch (OperationCanceledException)
            {
                ClearTarget(entry);
                entry.UpdateState = UPDATE_STATE.UNKNOWN; entry.CheckMessage = "Check cancelled. Update availability is unknown.";
            }
            catch (Exception error)
            {
                ClearTarget(entry);
                entry.UpdateState = UPDATE_STATE.FAILED; entry.CheckMessage = "Update check failed: " + error.Message;
            }
            finally { entry.LastChecked = DateTime.Now; changed?.Invoke(); }
        }

        /// <summary>Selects the source to check while retaining configured branches and tags and respecting the repository and folder boundary.</summary>
        /// <param name="entry">Package row with installed and catalogue source information.</param>
        /// <param name="catalogueSource">Whether the returned selection is a catalogue release.</param>
        /// <returns>The selected source URL, or null when no source is known.</returns>
        internal static string SelectSource(BrickEntry entry, out bool catalogueSource)
        {
            catalogueSource = entry.Catalogue?.released == true;
            string release = catalogueSource && BrickCatalogue.ValidSource(entry.Catalogue) ? entry.Catalogue.source : null;
            if (entry.Installed?.source != PackageSource.Git) return release;
            string configured = entry.Installed.packageId.Substring(entry.Id.Length + 1);
            var target = GitSource.Parse(configured);
            // Branches (including HEAD/main) and explicit tags remain the user's chosen source.
            // A commit-pinned release can advance through the catalogue, within the same repository/folder.
            if (!IsCommit(target.Revision) || release == null)
            { catalogueSource = false; return configured; }
            var catalogue = GitSource.Parse(release);
            if (!string.Equals(target.Repository, catalogue.Repository, StringComparison.OrdinalIgnoreCase) || target.PackagePath != catalogue.PackagePath)
            { catalogueSource = false; return configured; }
            return release;
        }

        /// <summary>Classifies the verified target against Unity's installed version and revision and records the result.</summary>
        /// <param name="entry">Package row with the checked target and the installed state.</param>
        internal static void Classify(BrickEntry entry)
        {
            if (entry.Installed != null && entry.Installed.source != PackageSource.Git)
            { entry.UpdateState = UPDATE_STATE.LOCAL_DEVELOPMENT; entry.CheckMessage = "Only Git installations are supported. Preserve and publish existing source changes before installing a verified Git release."; ClearTarget(entry); return; }
            if (entry.Installed == null) { entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.CheckMessage = "Installable source verified."; return; }
            if (!SemanticVersion.TryParse(entry.Installed.version, out var current) || !SemanticVersion.TryParse(entry.AvailableVersion, out var next))
            { entry.UpdateState = UPDATE_STATE.VERSION_WARNING; entry.CheckMessage = "Versions cannot be compared automatically. Review the target and Continue or Cancel."; return; }
            int comparison = next.CompareTo(current);
            if (entry.TargetCommit != null && entry.Installed.git?.hash == entry.TargetCommit && comparison != 0)
                throw new InvalidDataException("The installed version disagrees with package.json at the same Git commit.");
            if (comparison < 0) { SetInstalledNewer(entry, "Installed " + entry.Installed.version + " is newer than source " + entry.AvailableVersion + ". No update is needed."); return; }
            bool sameCommit = entry.TargetCommit != null && entry.Installed.git?.hash == entry.TargetCommit;
            if (comparison == 0 && entry.TargetCommit != null && !IsCommit(entry.Installed.git?.hash))
            { entry.UpdateState = UPDATE_STATE.VERSION_WARNING; entry.CheckMessage = "The version matches, but Unity did not report the installed Git revision. Review the source before continuing."; return; }
            entry.UpdateState = comparison > 0 || (entry.TargetCommit != null && !sameCommit) ? UPDATE_STATE.AVAILABLE : UPDATE_STATE.UP_TO_DATE;
            entry.CheckMessage = comparison > 0 ? "An update is available." :
                sameCommit ? "The configured Git version and revision are installed." :
                entry.TargetCommit != null ? "New package contents are available at the same version. Installed Git " + Short(entry.Installed.git?.hash) + " → " + Short(entry.TargetCommit) + "." :
                "The released version is installed.";
        }

        /// <summary>Resolves the Git tree containing the package at one exact commit, rejecting incomplete folder listings.</summary>
        /// <param name="source">Repository and package folder to resolve.</param>
        /// <param name="commit">Exact Git revision to inspect.</param>
        /// <param name="read">Reader of remote metadata by URL, cancellation token and accepted media type.</param>
        /// <param name="cancellation">Token for the metadata requests.</param>
        /// <returns>The identity of the root or selected package subtree.</returns>
        private static async Task<string> PackageTree(GitSource source, string commit,
            Func<string, CancellationToken, string, Task<string>> read, CancellationToken cancellation)
        {
            string api = "https://api.github.com/repos/" + source.Repository + "/git/";
            var metadata = JsonUtility.FromJson<GitCommit>(await read(api + "commits/" + commit, cancellation, "application/vnd.github+json"));
            string tree = metadata?.tree?.sha;
            if (!IsCommit(tree)) throw new InvalidDataException("Git returned no package tree.");
            foreach (string segment in source.PackagePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var contents = JsonUtility.FromJson<GitTree>(await read(api + "trees/" + tree, cancellation, "application/vnd.github+json"));
                if (contents?.tree == null || contents.truncated) throw new InvalidDataException("Git returned an incomplete package tree.");
                tree = contents.tree.FirstOrDefault(item => item.path == segment && item.type == "tree")?.sha;
                if (!IsCommit(tree)) throw new InvalidDataException("Git package folder was not found.");
            }
            return tree;
        }

        /// <summary>Publishes the current stage to the row and notifies its optional observer.</summary>
        /// <param name="entry">Package row being checked.</param>
        /// <param name="message">Status text for the current stage.</param>
        /// <param name="changed">Optional observer of row changes.</param>
        private static void Stage(BrickEntry entry, string message, Action changed) { entry.CheckMessage = message; changed?.Invoke(); }
        /// <summary>Discards the proposed source, commit and version when a check cannot support that target.</summary>
        /// <param name="entry">Package row whose target information is invalid.</param>
        private static void ClearTarget(BrickEntry entry) { entry.TargetSource = null; entry.TargetCommit = null; entry.AvailableVersion = null; }
        /// <summary>Records that the installed source is ahead and saves the reason shown to the user.</summary>
        /// <param name="entry">Package row being compared.</param>
        /// <param name="message">Explanation of how the installed source is newer.</param>
        private static void SetInstalledNewer(BrickEntry entry, string message) { entry.UpdateState = UPDATE_STATE.INSTALLED_NEWER; entry.CheckMessage = message; }
        /// <summary>Checks whether the value has the shape of a complete Git commit identifier.</summary>
        /// <param name="value">Commit text from Unity or the metadata source.</param>
        /// <returns>True when the text matches the expected hexadecimal shape.</returns>
        internal static bool IsCommit(string value) => Regex.IsMatch(value ?? "", "^[0-9a-fA-F]{40}$");
        /// <summary>Formats a compact revision label for package status messages.</summary>
        /// <param name="value">Revision text, which may be missing.</param>
        /// <returns>Up to eight characters of the identifier, or unknown.</returns>
        internal static string Short(string value) => string.IsNullOrEmpty(value) ? "unknown" : value.Substring(0, Math.Min(8, value.Length));

        /// <summary>Represents a GitHub repository, package subfolder and revision used by package metadata checks.</summary>
        internal sealed class GitSource
        {
            internal string Repository, PackagePath, Revision;
            /// <summary>Parses a supported GitHub source URL into the repository, optional folder and revision selector.</summary>
            /// <param name="source">Package URL in the configured or catalogue source format.</param>
            /// <returns>The parsed repository, package folder and revision selector.</returns>
            internal static GitSource Parse(string source)
            {
                if (!source.StartsWith("https://github.com/", StringComparison.Ordinal)) throw new InvalidOperationException("Only GitHub HTTPS metadata checks are supported for this source.");
                var uri = new Uri(source);
                string repository = uri.AbsolutePath.Trim('/');
                if (repository.EndsWith(".git", StringComparison.Ordinal)) repository = repository.Substring(0, repository.Length - 4);
                if (repository.Split('/').Length != 2 || !string.IsNullOrEmpty(uri.UserInfo)) throw new InvalidDataException("Invalid GitHub repository URL.");
                string path = uri.Query.StartsWith("?path=", StringComparison.Ordinal) ? Uri.UnescapeDataString(uri.Query.Substring(6)).Trim('/') : "";
                if (path.Contains("..") || path.Contains("\\") || path.Contains("&") || (uri.Query.Length > 0 && !uri.Query.StartsWith("?path="))) throw new InvalidDataException("Invalid Git package subfolder.");
                return new GitSource { Repository = repository, PackagePath = path, Revision = uri.Fragment.Length > 1 ? Uri.UnescapeDataString(uri.Fragment.Substring(1)) : "HEAD" };
            }
            /// <summary>Creates a package URL for the exact checked commit while retaining the package subfolder.</summary>
            /// <param name="commit">Exact commit to pin in the resulting URL.</param>
            /// <returns>The Git package URL at that commit.</returns>
            internal string Pinned(string commit) => "https://github.com/" + Repository + ".git" + (PackagePath.Length > 0 ? "?path=/" + PackagePath : "") + "#" + commit;
        }
    }
}
