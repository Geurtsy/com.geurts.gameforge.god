// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Checks real release metadata, or the installed Git reference, without running package mutations.</summary>
    public static class UpdateChecker
    {
        [Serializable] private sealed class Manifest { public string name; public string version; }
        [Serializable] private sealed class Commit { public string sha; }

        /// <summary>Checks one brick. Unknown, unreachable and development sources never become 'up to date'.</summary>
        public static async Task Check(BrickEntry entry, CancellationToken cancellation = default)
        {
            entry.TargetSource = null; entry.TargetCommit = null;
            if (entry.IsLocal) { entry.UpdateState = UPDATE_STATE.LOCAL_DEVELOPMENT; return; }
            entry.UpdateState = UPDATE_STATE.CHECKING;
            entry.CheckMessage = "Checking the configured package source…";
            try
            {
                string source = entry.Catalogue?.released == true ? entry.Catalogue.source : null;
                if (entry.Installed?.source == PackageSource.Registry || entry.Catalogue?.sourceKind == "registry")
                {
                    var search = Client.Search(entry.Id, false);
                    while (!search.IsCompleted) { cancellation.ThrowIfCancellationRequested(); await Task.Delay(25, cancellation); }
                    if (search.Status == StatusCode.Failure) throw new IOException(search.Error?.message ?? "Unity registry search failed.");
                    var package = System.Linq.Enumerable.FirstOrDefault(search.Result, item => item.name == entry.Id);
                    if (package == null) throw new IOException("The configured Unity registries did not return this package.");
                    entry.AvailableVersion = entry.Catalogue?.released == true ? entry.Catalogue.version : package.versions.latestCompatible;
                    if (string.IsNullOrEmpty(entry.AvailableVersion)) throw new IOException("No verified compatible registry release is known.");
                    source = entry.Id + "@" + entry.AvailableVersion;
                }
                if (source == null && entry.Installed?.source == PackageSource.Git)
                    source = entry.Installed.packageId.Substring(entry.Id.Length + 1);
                if (source == null) { entry.UpdateState = UPDATE_STATE.UNKNOWN; entry.CheckMessage = "No released catalogue source or supported configured Git source is known."; return; }
                if (source.StartsWith("file:", StringComparison.Ordinal))
                {
                    if (entry.Catalogue?.developmentOnly != true || !File.Exists(source.Substring(5))) throw new IOException("The controlled local package archive is missing.");
                    entry.AvailableVersion = entry.Catalogue.version;
                }
                else if (source.StartsWith("https://github.com/", StringComparison.Ordinal))
                {
                    var target = GitSource.Parse(source);
                    if (entry.Installed?.source == PackageSource.Git)
                    {
                        var configured = GitSource.Parse(entry.Installed.packageId.Substring(entry.Id.Length + 1));
                        if (target.Repository != configured.Repository || target.PackagePath != configured.PackagePath)
                            throw new InvalidOperationException("The catalogue points to a different repository or package folder. Update the configured source explicitly in Unity Package Manager.");
                    }
                    var commit = JsonUtility.FromJson<Commit>(await CatalogueService.ReadText("https://api.github.com/repos/" + target.Repository + "/commits/" + Uri.EscapeDataString(target.Revision), cancellation));
                    if (commit?.sha == null || commit.sha.Length != 40) throw new InvalidDataException("Git source returned no exact commit.");
                    var manifest = JsonUtility.FromJson<Manifest>(await CatalogueService.ReadText("https://raw.githubusercontent.com/" + target.Repository + "/" + commit.sha + "/" + (target.PackagePath.Length > 0 ? target.PackagePath + "/" : "") + "package.json", cancellation));
                    if (manifest == null || manifest.name != entry.Id || string.IsNullOrEmpty(manifest.version)) throw new InvalidDataException("Source package identity/version does not match this entry.");
                    if (entry.Catalogue?.released == true && manifest.version != entry.Catalogue.version) throw new InvalidDataException("Catalogue version does not match the actual source package.");
                    entry.AvailableVersion = manifest.version; entry.TargetCommit = commit.sha;
                    source = target.Pinned(commit.sha);
                }
                else if (source.StartsWith(entry.Id + "@", StringComparison.Ordinal))
                {
                    // The controller serializes checks, so no registry Search overlaps a package mutation.
                }
                else throw new InvalidOperationException("Automatic checks support GitHub HTTPS packages and explicit local test archives. This source needs a manual Unity Package Manager check.");
                entry.TargetSource = source;
                if (entry.Installed == null) { entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.CheckMessage = "Installable source verified."; return; }
                if (entry.TargetCommit != null && entry.Installed.git?.hash == entry.TargetCommit)
                { entry.UpdateState = UPDATE_STATE.UP_TO_DATE; entry.CheckMessage = "The configured release commit is installed."; return; }
                if (!SemanticVersion.TryParse(entry.Installed.version, out var current) || !SemanticVersion.TryParse(entry.AvailableVersion, out var next))
                { entry.UpdateState = UPDATE_STATE.VERSION_WARNING; entry.CheckMessage = "Versions cannot be compared automatically. Review the target and Continue or Cancel."; return; }
                int comparison = next.CompareTo(current);
                entry.UpdateState = comparison > 0 ? UPDATE_STATE.AVAILABLE : comparison < 0 || entry.TargetCommit != null ? UPDATE_STATE.VERSION_WARNING : UPDATE_STATE.UP_TO_DATE;
                entry.CheckMessage = comparison > 0 ? "An update is available." : comparison < 0 ? "The source version is older than the installed version. Continuing will downgrade this package." : entry.TargetCommit != null ? "The version number is unchanged, but the source commit differs. Review before continuing." : "The released version is installed.";
            }
            catch (OperationCanceledException) { entry.UpdateState = UPDATE_STATE.UNKNOWN; entry.CheckMessage = "Check cancelled. Update availability is unknown."; }
            catch (Exception error) { entry.UpdateState = UPDATE_STATE.FAILED; entry.CheckMessage = "Update check failed: " + error.Message; }
        }

        internal sealed class GitSource
        {
            internal string Repository, PackagePath, Revision;
            internal static GitSource Parse(string source)
            {
                if (!source.StartsWith("https://github.com/", StringComparison.Ordinal)) throw new InvalidOperationException("Only GitHub HTTPS metadata checks are supported for this source.");
                var uri = new Uri(source);
                string repository = uri.AbsolutePath.Trim('/');
                if (repository.EndsWith(".git", StringComparison.Ordinal)) repository = repository.Substring(0, repository.Length - 4);
                if (repository.Split('/').Length != 2 || !string.IsNullOrEmpty(uri.UserInfo)) throw new InvalidDataException("Invalid GitHub repository URL.");
                string path = uri.Query.StartsWith("?path=", StringComparison.Ordinal) ? Uri.UnescapeDataString(uri.Query.Substring(6)).Trim('/') : "";
                if (path.Contains("..") || path.Contains("\\") || (uri.Query.Length > 0 && !uri.Query.StartsWith("?path="))) throw new InvalidDataException("Invalid Git package subfolder.");
                return new GitSource { Repository = repository, PackagePath = path, Revision = uri.Fragment.Length > 1 ? Uri.UnescapeDataString(uri.Fragment.Substring(1)) : "HEAD" };
            }
            internal string Pinned(string commit) => "https://github.com/" + Repository + ".git" + (PackagePath.Length > 0 ? "?path=/" + PackagePath : "") + "#" + commit;
        }
    }
}
