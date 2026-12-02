// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Reads private repository metadata through Git's existing credential helper, with no source checkout.</summary>
    internal static class GitCredentialMetadata
    {
        internal const int MaximumPathLength = 259;
        // Credential Manager also writes a .NET startup sentinel under TEMP. Reserve its
        // longer filename, allowing 32 characters for its version; this exceeds the reserve
        // for Git pack/index files with 64-character object hashes and lock suffixes.
        private static readonly string _generatedPathSuffix = Path.Combine("system-commandline-sentinel-files",
            "dotnet-suggest-registration-git-credential-manager, Version=" + new string('9', 32) +
            ", Culture=neutral, PublicKeyToken=null");
        /// <summary>Reads the package identity and version from a remotely checked Unity manifest.</summary>
        [Serializable] private sealed class Manifest { public string name = null; public string version = null; }

        /// <summary>Checks private Git package metadata and records progress on the selected catalogue entry.</summary>
        /// <param name="entry">The brick to check.</param>
        /// <param name="changed">An optional observer for progress notifications.</param>
        /// <param name="cancellation">The cancellation signal for metadata operations.</param>
        internal static async Task Check(BrickEntry entry, Action changed, CancellationToken cancellation)
        {
            entry.UpdateState = UPDATE_STATE.CHECKING;
            entry.AvailableVersion = null; entry.TargetSource = null; entry.TargetCommit = null;
            void Stage(string message) { entry.CheckMessage = message; changed?.Invoke(); }
            try
            {
                string source = UpdateChecker.SelectSource(entry, out bool catalogueSource);
                var target = UpdateChecker.GitSource.Parse(source);
                entry.CheckedSource = source;
                Stage("Checking Git using your saved Git credentials…");
                cancellation.ThrowIfCancellationRequested();
                string cache = CacheDirectory(CatalogueService.ProjectRoot, target.Repository);
                Directory.CreateDirectory(cache);
                // User templates can contain arbitrarily deep paths; this metadata-only repository needs none.
                await Run(cache, cancellation, "init", "--bare", "--template=");
                string repository = "https://github.com/" + target.Repository + ".git";
                await Run(cache, cancellation, "config", "remote.origin.url", repository);
                await Run(cache, cancellation, "config", "remote.origin.promisor", "true");
                await Run(cache, cancellation, "config", "remote.origin.partialclonefilter", "blob:none");
                Stage("Fetching Git revision metadata; package assets are not checked out…");
                await Run(cache, cancellation, "-c", "protocol.version=2", "fetch", "--filter=blob:none", "--depth=32", "--no-tags", "--", "origin", target.Revision);
                string commit = (await Run(cache, cancellation, "rev-parse", "FETCH_HEAD")).Trim();
                if (!UpdateChecker.IsCommit(commit)) throw new InvalidDataException("Git returned no exact revision.");
                Stage("Reading package version at Git revision " + UpdateChecker.Short(commit) + "…");
                string packagePath = target.PackagePath.Length > 0 ? target.PackagePath + "/" : "";
                var manifest = JsonUtility.FromJson<Manifest>(await Run(cache, cancellation, "show", commit + ":" + packagePath + "package.json"));
                if (manifest?.name != entry.Id || !SemanticVersion.TryParse(manifest.version, out _))
                    throw new InvalidDataException("The Git package identity/version does not match this card.");
                if (catalogueSource && manifest.version != entry.Catalogue.version)
                    throw new InvalidDataException("Catalogue version does not match the actual Git package.");
                entry.AvailableVersion = manifest.version; entry.TargetCommit = commit;
                entry.TargetSource = target.Pinned(commit);
                if (entry.Installed != null && SemanticVersion.TryParse(entry.Installed.version, out var current) &&
                    SemanticVersion.TryParse(manifest.version, out var available) && current.CompareTo(available) == 0 &&
                    UpdateChecker.IsCommit(entry.Installed.git?.hash) && entry.Installed.git.hash != commit)
                {
                    Stage("Comparing installed and available package folders through Git…");
                    string installed = entry.Installed.git.hash;
                    await Run(cache, cancellation, "-c", "protocol.version=2", "fetch", "--filter=blob:none", "--depth=32", "--no-tags", "--", "origin", installed);
                    string suffix = target.PackagePath.Length > 0 ? ":" + target.PackagePath : "^{tree}";
                    string oldTree = (await Run(cache, cancellation, "rev-parse", installed + suffix)).Trim();
                    string newTree = (await Run(cache, cancellation, "rev-parse", commit + suffix)).Trim();
                    if (oldTree == newTree)
                    { entry.UpdateState = UPDATE_STATE.UP_TO_DATE; entry.CheckMessage = "The package contents and version match Git. Only repository history changed."; return; }
                    if (await IsAncestor(cache, commit, installed, cancellation))
                    { entry.UpdateState = UPDATE_STATE.INSTALLED_NEWER; entry.CheckMessage = "The installed Git revision is newer than this source. No update is needed."; return; }
                    if (!await IsAncestor(cache, installed, commit, cancellation))
                    {
                        entry.UpdateState = UPDATE_STATE.VERSION_WARNING;
                        entry.CheckMessage = "Package contents differ at the same version. The available Git history does not establish an update order; review the revisions before continuing.";
                        return;
                    }
                }
                UpdateChecker.Classify(entry);
            }
            catch (OperationCanceledException)
            {
                entry.UpdateState = UPDATE_STATE.UNKNOWN; entry.CheckMessage = "Git check cancelled. Availability is unknown.";
                entry.AvailableVersion = null; entry.TargetSource = null; entry.TargetCommit = null;
            }
            catch (PathTooLongException error)
            {
                entry.UpdateState = UPDATE_STATE.FAILED;
                entry.CheckMessage = "Git metadata check blocked: " + error.Message;
                entry.AvailableVersion = null; entry.TargetSource = null; entry.TargetCommit = null;
            }
            catch (Exception error)
            {
                entry.UpdateState = UPDATE_STATE.FAILED;
                entry.CheckMessage = "Git metadata check failed: " + error.Message + " Check that Git can access this repository with your saved credentials, then retry.";
                entry.AvailableVersion = null; entry.TargetSource = null; entry.TargetCommit = null;
            }
            finally { entry.LastChecked = DateTime.Now; changed?.Invoke(); }
        }

        /// <summary>Reads only the selected Multiplayer declaration through the existing noninteractive Git credential path.</summary>
        internal static async Task<string> ReadMultiplayerDeclaration(UpdateChecker.GitSource target, CancellationToken cancellation)
        {
            if (!UpdateChecker.IsCommit(target.Revision)) throw new InvalidDataException("An exact declaration revision is required.");
            cancellation.ThrowIfCancellationRequested();
            string cache = CacheDirectory(CatalogueService.ProjectRoot, target.Repository);
            Directory.CreateDirectory(cache);
            await Run(cache, cancellation, "init", "--bare", "--template=");
            await Run(cache, cancellation, "config", "remote.origin.url", "https://github.com/" + target.Repository + ".git");
            await Run(cache, cancellation, "config", "remote.origin.promisor", "true");
            await Run(cache, cancellation, "config", "remote.origin.partialclonefilter", "blob:none");
            await Run(cache, cancellation, "-c", "protocol.version=2", "fetch", "--filter=blob:none", "--depth=1", "--no-tags", "--", "origin", target.Revision);
            string commit = (await Run(cache, cancellation, "rev-parse", "FETCH_HEAD")).Trim();
            if (commit != target.Revision) throw new InvalidDataException("The declaration revision changed during resolution.");
            string path = (target.PackagePath.Length > 0 ? target.PackagePath + "/" : "") + "MultiplayerDependencies.json";
            return await Run(cache, cancellation, "show", commit + ":" + path);
        }

        /// <summary>Verifies an official dependency tag through noninteractive Git when GitHub API access is limited.</summary>
        /// <param name="repository">One of Multiplayer's three official external repositories.</param>
        /// <param name="tag">The exact release-qualified tag, never a floating branch.</param>
        /// <param name="cancellation">Cancels resolution before a package plan is returned.</param>
        /// <returns>The peeled immutable commit of the fetched tag.</returns>
        internal static async Task<string> ReadReleaseTagCommit(string repository, string tag, CancellationToken cancellation)
        {
            if (repository != "FirstGearGames/FishySteamworks" && repository != "FirstGearGames/FishNet" && repository != "rlabrecque/Steamworks.NET")
                throw new InvalidDataException("The dependency repository is not an official Multiplayer source.");
            if (string.IsNullOrWhiteSpace(tag)) throw new InvalidDataException("An exact qualified release tag is required.");
            cancellation.ThrowIfCancellationRequested();
            string cache = CacheDirectory(CatalogueService.ProjectRoot, repository);
            Directory.CreateDirectory(cache);
            await Run(cache, cancellation, "check-ref-format", "refs/tags/" + tag);
            await Run(cache, cancellation, "init", "--bare", "--template=");
            await Run(cache, cancellation, "config", "remote.origin.url", "https://github.com/" + repository + ".git");
            await Run(cache, cancellation, "config", "remote.origin.promisor", "true");
            await Run(cache, cancellation, "config", "remote.origin.partialclonefilter", "blob:none");
            await Run(cache, cancellation, "-c", "protocol.version=2", "fetch", "--filter=blob:none", "--depth=1", "--no-tags", "--", "origin", "refs/tags/" + tag);
            string commit = (await Run(cache, cancellation, "rev-parse", "FETCH_HEAD^{commit}")).Trim();
            cancellation.ThrowIfCancellationRequested();
            if (!UpdateChecker.IsCommit(commit)) throw new InvalidDataException("The qualified dependency tag did not resolve to an exact commit.");
            return commit;
        }

        /// <summary>Selects a short, project/repository-scoped cache without creating or migrating content.</summary>
        internal static string CacheDirectory(string projectRoot, string repository, string temporaryRoot = null)
        {
            string project = AbsolutePath(projectRoot);
            RequireShortPath(project);
            string temporary = AbsolutePath(temporaryRoot ?? Path.GetTempPath());
            string key;
            using (var hash = SHA256.Create())
                // URL-safe Base64 retains the entire SHA-256 identity in a shorter folder name.
                key = Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(
                    project.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToUpperInvariant() +
                    "\n" + repository.ToLowerInvariant()))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            string cache = Path.Combine(temporary, "GGF", "g2", key);
            ValidateCachePath(cache);
            return cache;
        }

        /// <summary>The reserved output path is an estimate; its full absolute length must fit before Git starts.</summary>
        internal static string ReservedOutputPath(string cache) => Path.Combine(AbsolutePath(cache), _generatedPathSuffix);

        /// <summary>Rejects unsafe cache roots and foreseeable generated paths before any filesystem mutation.</summary>
        internal static void ValidateCachePath(string cache)
        {
            string absolute = AbsolutePath(cache);
            RequireShortPath(absolute);
            RequireShortPath(ReservedOutputPath(absolute));
            // A linked ancestor would invalidate both the location and its path-length calculation.
            for (var directory = new DirectoryInfo(absolute); directory != null; directory = directory.Parent)
            {
                if (!directory.Exists) continue;
                if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Git metadata cache cannot use a linked directory: " + directory.FullName + ". Choose an ordinary short temporary directory and retry.");
            }
        }

        /// <summary>Rejects relative metadata paths and returns a normalized absolute path.</summary>
        /// <param name="path">The candidate path.</param>
        /// <returns>The normalized fully qualified path.</returns>
        private static string AbsolutePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
                throw new ArgumentException("Git metadata paths must be fully qualified.");
            return Path.GetFullPath(path);
        }

        /// <summary>Rejects Git metadata paths outside the Forge Windows path-length limit.</summary>
        /// <param name="path">The resolved path including any reserved output component.</param>
        private static void RequireShortPath(string path)
        {
            if (path.Length > MaximumPathLength)
                throw new PathTooLongException("Git metadata path \"" + path + "\" is " + path.Length +
                    " characters; the maximum is 259, including reserved Git output names. Choose a shorter temporary directory and retry. This Git operation was not started.");
        }

        /// <summary>Checks commit ancestry through the validated local Git metadata cache.</summary>
        /// <param name="cache">The repository cache to query.</param>
        /// <param name="older">The proposed ancestor commit.</param>
        /// <param name="newer">The proposed descendant commit.</param>
        /// <param name="cancellation">The cancellation signal for Git.</param>
        /// <returns>Whether the older commit is an ancestor of the newer commit.</returns>
        private static async Task<bool> IsAncestor(string cache, string older, string newer, CancellationToken cancellation)
        {
            var result = await Execute(cache, cancellation, "merge-base", "--is-ancestor", older, newer);
            if (result.ExitCode > 1) throw new IOException("Git could not compare the package revisions.");
            return result.ExitCode == 0;
        }

        /// <summary>Runs a Git metadata command and reports command failure without forwarding raw diagnostics.</summary>
        /// <param name="cache">The repository cache to use as working directory.</param>
        /// <param name="cancellation">The cancellation signal for Git.</param>
        /// <param name="arguments">The Git arguments supplied by the current metadata operation.</param>
        /// <returns>The bounded standard output on success.</returns>
        internal static async Task<string> Run(string cache, CancellationToken cancellation, params string[] arguments)
        {
            var result = await Execute(cache, cancellation, arguments);
            if (result.ExitCode != 0) throw new IOException("Git " + (arguments[0] == "-c" ? "fetch" : arguments[0]) + " failed (exit " + result.ExitCode + ").");
            return result.Output;
        }

        /// <summary>Carries a Git metadata process exit code and bounded standard output.</summary>
        private sealed class GitResult { internal int ExitCode; internal string Output; }
        /// <summary>Runs Git directly in the verified cache and captures its bounded process result.</summary>
        /// <param name="cache">The repository cache to verify and use.</param>
        /// <param name="cancellation">The cancellation signal for the process.</param>
        /// <param name="arguments">Arguments for the scoped Git metadata operation.</param>
        /// <returns>The exit code and standard output.</returns>
        private static async Task<GitResult> Execute(string cache, CancellationToken cancellation, params string[] arguments)
        {
            cancellation.ThrowIfCancellationRequested();
            ValidateCachePath(cache); // Recheck before every write and lazy manifest fetch.
            var info = new ProcessStartInfo("git")
            {
                WorkingDirectory = cache, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            info.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            info.EnvironmentVariables["GCM_INTERACTIVE"] = "Never";
            info.EnvironmentVariables["GIT_OPTIONAL_LOCKS"] = "0";
            // Keep Git's temporary output inside the validated cache and avoid detached maintenance writers.
            info.EnvironmentVariables["TMP"] = cache;
            info.EnvironmentVariables["TEMP"] = cache;
            info.EnvironmentVariables["TMPDIR"] = cache;
            info.Arguments = "-c gc.auto=0 -c maintenance.auto=false " + string.Join(" ", Array.ConvertAll(arguments, Quote));
            using (var process = new Process { StartInfo = info })
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(60));
                process.Start();
                Task<string> output = ReadBounded(process.StandardOutput);
                Task error = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
                try
                {
                    while (!process.HasExited)
                    {
                        if (output.IsFaulted) await output;
                        await Task.Delay(25, timeout.Token);
                    }
                    string text = await output;
                    await error; // Drain Git diagnostics without exposing credential-helper output.
                    // Verify concrete generated names as well as the preflight reserve.
                    foreach (string generated in Directory.EnumerateFileSystemEntries(cache, "*", SearchOption.AllDirectories))
                        RequireShortPath(Path.GetFullPath(generated));
                    return new GitResult { ExitCode = process.ExitCode, Output = text };
                }
                catch (OperationCanceledException)
                {
                    if (!process.HasExited) process.Kill();
                    if (!cancellation.IsCancellationRequested) throw new TimeoutException("Git metadata request timed out.");
                    throw;
                }
                finally { if (!process.HasExited) process.Kill(); }
            }
        }

        /// <summary>Reads Git metadata text with a hard 256 KiB character-count limit.</summary>
        /// <param name="reader">The process output reader.</param>
        /// <returns>The bounded text read from the stream.</returns>
        internal static async Task<string> ReadBounded(StreamReader reader)
        {
            var text = new StringBuilder();
            var buffer = new char[4096];
            int count;
            while ((count = await reader.ReadAsync(buffer, 0, buffer.Length)) != 0)
            {
                if (text.Length + count > 262144) throw new IOException("Git metadata exceeds the 256 KiB limit.");
                text.Append(buffer, 0, count);
            }
            return text.ToString();
        }

        /// <summary>Quotes one Windows process argument for direct Git invocation.</summary>
        /// <param name="argument">The argument to encode.</param>
        /// <returns>The quoted Windows argument.</returns>
        internal static string Quote(string argument)
        {
            // ProcessStartInfo invokes Git directly; quote Windows arguments without invoking a shell.
            return "\"" + Regex.Replace(argument, "(\\\\*)\"", "$1$1\\\"").TrimEnd('\\') +
                new string('\\', argument.Length - argument.TrimEnd('\\').Length) +
                new string('\\', argument.Length - argument.TrimEnd('\\').Length) + "\"";
        }
    }
}
