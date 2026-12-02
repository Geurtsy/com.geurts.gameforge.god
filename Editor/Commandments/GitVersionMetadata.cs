// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Bounded, read-only version metadata pinned to a resolved Git commit.</summary>
    internal sealed class GitVersionMetadata : IDisposable
    {
        internal const string OfficialPackageUrl = "https://github.com/Geurtsy/com.geurts.gameforge.god.git";
        internal const string ManifestPath = "GeurtsTechniqueManifest.md";
        private readonly HttpClient _client;

        /// <summary>Creates the bounded HTTP client used for version metadata.</summary>
        /// <param name="handler">An optional controlled HTTP handler owned by the client.</param>
        internal GitVersionMetadata(HttpMessageHandler handler = null)
        {
            _client = handler == null ? new HttpClient() : new HttpClient(handler);
            _client.Timeout = TimeSpan.FromSeconds(45);
            _client.DefaultRequestHeaders.UserAgent.ParseAdd(DocumentationPackageConstants.PackageName);
            _client.DefaultRequestHeaders.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
        }

        /// <summary>Reads one bounded UTF-8 metadata response using an optional request media type.</summary>
        /// <param name="url">The selected metadata endpoint.</param>
        /// <param name="token">Cancels the request and response read.</param>
        /// <param name="accept">Optional request media type.</param>
        /// <returns>The decoded response text.</returns>
        internal async Task<string> ReadTextAsync(string url, CancellationToken token, string accept = null)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                if (accept != null) request.Headers.Accept.ParseAdd(accept);
                using (HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token))
                {
                    response.EnsureSuccessStatusCode();
                    return Encoding.UTF8.GetString(await GitHubDocumentationTransport.ReadBoundedAsync(
                        response, DocumentationPackageConstants.MetadataLimitBytes, token));
                }
            }
        }

        /// <summary>Resolves the selected package's Git revision and validates package.json at that exact commit.</summary>
        /// <param name="gitReference">The configured UPM Git source and revision.</param>
        /// <param name="token">Cancels the read-only metadata requests.</param>
        /// <param name="progress">Optional observer of revision and manifest stages.</param>
        /// <returns>The resolved commit and its declared package version.</returns>
        internal async Task<GitPackageVersion> ReadPackageAsync(string gitReference, CancellationToken token,
            Action<UpdateProgress> progress = null)
        {
            GitHubPackageSource source = GitHubPackageSource.Parse(gitReference);
            progress?.Invoke(new UpdateProgress("Resolving the package's selected Git revision..."));
            // The SHA media type returns only the hash, never a potentially huge commit diff.
            string commit = (await ReadTextAsync(source.CommitUrl, token, "application/vnd.github.sha")).Trim();
            if (!Regex.IsMatch(commit, "^[0-9a-fA-F]{40}$"))
                throw new InvalidDataException("GitHub did not return a valid package commit identity.");
            commit = commit.ToLowerInvariant();
            progress?.Invoke(new UpdateProgress("Reading package.json at Git commit " + commit.Substring(0, 8) + "..."));
            string json = await ReadTextAsync(source.VersionUrl(commit), token);
            PackageVersionJson metadata = JsonUtility.FromJson<PackageVersionJson>(json);
            if (metadata == null || metadata.name != DocumentationPackageConstants.PackageName || !IsVersion(metadata.version))
                throw new InvalidDataException("Git package.json has a missing or invalid package name or version.");
            return new GitPackageVersion(metadata.version, commit);
        }

        /// <summary>Parses the declared package version from one selected metadata source.</summary>
        internal static string ParseDocumentationVersion(string manifest)
        {
            Match match = Regex.Match(manifest ?? "", @"(?m)^\*\*Version:\*\*[ \t]+([^\s]+)[ \t]*\r?$", RegexOptions.CultureInvariant);
            if (!match.Success || !IsVersion(match.Groups[1].Value))
                throw new InvalidDataException("The documentation manifest has no valid version number.");
            return match.Groups[1].Value;
        }

        /// <summary>Reads bounded metadata from the exact remote authority; only a missing historical AGENTS path permits the legacy alias.</summary>
        internal async Task<string> ReadDocumentationVersionAsync(string commit, CancellationToken token)
        {
            string source = "https://raw.githubusercontent.com/Geurtsy/GeurtsGameForge_Commandments/" + Uri.EscapeDataString(commit) + "/";
            using (var request = new HttpRequestMessage(HttpMethod.Get, source + CommandmentsPackageRegistry.EntryPath))
            using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token))
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                    return ParseDocumentationVersion(await ReadTextAsync(source + ManifestPath, token));
                response.EnsureSuccessStatusCode();
                return ParseDocumentationVersion(Encoding.UTF8.GetString(await GitHubDocumentationTransport.ReadBoundedAsync(
                    response, DocumentationPackageConstants.MetadataLimitBytes, token)));
            }
        }

        /// <summary>Reads bounded local authority metadata without scanning content or acquiring anything.</summary>
        internal static string ReadInstalledDocumentationVersion(string projectRoot)
        {
            string directory = Path.Combine(projectRoot, DocumentationPackageConstants.ManagedDocumentationDirectory);
            if (!Directory.Exists(directory)) return "Not installed";
            try
            {
                // Only the selected authority's metadata is read; no traversal, acquisition or integrity claim.
                string file = Path.Combine(directory, CommandmentsPackageRegistry.GetEntryPath(projectRoot));
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0 ||
                    (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                    return "Unknown (linked manifest)";
                using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (input.Length > DocumentationPackageConstants.MetadataLimitBytes)
                        return "Unknown (manifest too large)";
                    using (var reader = new StreamReader(input, Encoding.UTF8, true))
                        return ParseDocumentationVersion(reader.ReadToEnd());
                }
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException ||
                                              exception is UnauthorizedAccessException || exception is ArgumentException)
            {
                return "Unknown (manifest unavailable or invalid)";
            }
        }

        /// <summary>Checks whether a metadata value has the supported version form.</summary>
        /// <param name="version">The version text returned by a metadata source.</param>
        /// <returns>Whether the text can be displayed as a package version.</returns>
        internal static bool IsVersion(string version) => !string.IsNullOrEmpty(version) &&
            Regex.IsMatch(version, @"^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant);

        /// <summary>Disposes the metadata HTTP client.</summary>
        public void Dispose() => _client.Dispose();

        /// <summary>Carries only the Git package identity and version needed for version checks.</summary>
        [Serializable]
        private sealed class PackageVersionJson
        {
            public string name = null;
            public string version = null;
        }
    }

    /// <summary>Pairs a validated package version with the exact Git commit that supplied it.</summary>
    internal sealed class GitPackageVersion
    {
        /// <summary>Records the resolved source commit and its declared package version.</summary>
        /// <param name="version">The valid package version.</param>
        /// <param name="commit">The selected source commit.</param>
        internal GitPackageVersion(string version, string commit) { Version = version; Commit = commit; }
        internal string Version { get; }
        internal string Commit { get; }
    }

    /// <summary>Retains a supported GitHub repository, revision and optional UPM subfolder.</summary>
    internal sealed class GitHubPackageSource
    {
        private string _repository;
        private string _revision;
        private string _path;
        internal string CommitUrl => "https://api.github.com/repos/" + _repository + "/commits/" + Uri.EscapeDataString(_revision);
        /// <summary>Formats the package manifest route at the resolved commit.</summary>
        /// <param name="commit">The exact revision obtained from the commit endpoint.</param>
        /// <returns>The raw package.json URL with its selected subfolder.</returns>
        internal string VersionUrl(string commit) => "https://raw.githubusercontent.com/" + _repository + "/" + commit + "/" + _path + "package.json";

        /// <summary>Parses a supported GitHub UPM reference without switching to another repository or revision.</summary>
        /// <param name="reference">The installed or configured Git source string.</param>
        /// <returns>The validated source selection used by subsequent metadata requests.</returns>
        internal static GitHubPackageSource Parse(string reference)
        {
            string value = reference ?? "";
            if (value.StartsWith("git+", StringComparison.Ordinal)) value = value.Substring(4);
            if (value.StartsWith("git@github.com:", StringComparison.OrdinalIgnoreCase))
                value = "ssh://git@github.com/" + value.Substring("git@github.com:".Length);
            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri uri) || uri.Host != "github.com" ||
                (uri.Scheme != "https" && uri.Scheme != "ssh" && uri.Scheme != "git"))
                throw new NotSupportedException("Version checking supports public github.com Git sources. This package can still be updated from its configured Git URL.");
            string repository = uri.AbsolutePath.Trim('/');
            if (repository.EndsWith(".git", StringComparison.Ordinal)) repository = repository.Substring(0, repository.Length - 4);
            if (!Regex.IsMatch(repository, @"^[\w.-]+/[\w.-]+$"))
                throw new NotSupportedException("The configured GitHub repository URL could not be read.");
            string path = "";
            if (!string.IsNullOrEmpty(uri.Query))
            {
                if (!uri.Query.StartsWith("?path=", StringComparison.Ordinal) || uri.Query.Contains("&"))
                    throw new NotSupportedException("The configured Git URL has unsupported query parameters.");
                string decoded = Uri.UnescapeDataString(uri.Query.Substring(6)).TrimStart('/');
                foreach (string segment in decoded.Split('/'))
                {
                    if (segment.Length == 0 || segment == "." || segment == ".." || segment.Contains("\\"))
                        throw new NotSupportedException("The configured package subfolder is invalid.");
                    path += Uri.EscapeDataString(segment) + "/";
                }
            }
            return new GitHubPackageSource
            {
                _repository = repository,
                _revision = string.IsNullOrEmpty(uri.Fragment) ? "HEAD" : Uri.UnescapeDataString(uri.Fragment.Substring(1)),
                _path = path
            };
        }
    }
}
