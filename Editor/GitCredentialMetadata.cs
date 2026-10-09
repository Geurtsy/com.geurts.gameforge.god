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
        [Serializable] private sealed class Manifest { public string name; public string version; }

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
                string cache;
                using (var hash = SHA256.Create())
                    cache = Path.Combine(CatalogueService.ProjectRoot, "Library/GeurtsGameForge/git-metadata",
                        BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(target.Repository))).Replace("-", "").ToLowerInvariant());
                Directory.CreateDirectory(cache);
                await Run(cache, cancellation, "init", "--bare");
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
            catch (Exception error)
            {
                entry.UpdateState = UPDATE_STATE.FAILED;
                entry.CheckMessage = "Git metadata check failed: " + error.Message + " Check that Git can access this repository with your saved credentials, then retry.";
                entry.AvailableVersion = null; entry.TargetSource = null; entry.TargetCommit = null;
            }
            finally { entry.LastChecked = DateTime.Now; changed?.Invoke(); }
        }

        private static async Task<bool> IsAncestor(string cache, string older, string newer, CancellationToken cancellation)
        {
            var result = await Execute(cache, cancellation, "merge-base", "--is-ancestor", older, newer);
            if (result.ExitCode > 1) throw new IOException("Git could not compare the package revisions.");
            return result.ExitCode == 0;
        }

        internal static async Task<string> Run(string cache, CancellationToken cancellation, params string[] arguments)
        {
            var result = await Execute(cache, cancellation, arguments);
            if (result.ExitCode != 0) throw new IOException("Git " + (arguments[0] == "-c" ? "fetch" : arguments[0]) + " failed (exit " + result.ExitCode + ").");
            return result.Output;
        }

        private sealed class GitResult { internal int ExitCode; internal string Output; }
        private static async Task<GitResult> Execute(string cache, CancellationToken cancellation, params string[] arguments)
        {
            var info = new ProcessStartInfo("git")
            {
                WorkingDirectory = cache, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            info.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            info.EnvironmentVariables["GCM_INTERACTIVE"] = "Never";
            info.EnvironmentVariables["GIT_OPTIONAL_LOCKS"] = "0";
            // A deeply nested project makes pack filenames exceed MAX_PATH. Apply this to every
            // command, including Git's lazy manifest fetches, without changing the user's Git settings.
            info.Arguments = "-c core.longpaths=true " + string.Join(" ", Array.ConvertAll(arguments, Quote));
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

        internal static string Quote(string argument)
        {
            // ProcessStartInfo invokes Git directly; quote Windows arguments without invoking a shell.
            return "\"" + Regex.Replace(argument, "(\\\\*)\"", "$1$1\\\"").TrimEnd('\\') +
                new string('\\', argument.Length - argument.TrimEnd('\\').Length) +
                new string('\\', argument.Length - argument.TrimEnd('\\').Length) + "\"";
        }
    }
}
