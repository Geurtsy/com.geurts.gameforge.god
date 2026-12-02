// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Optional metadata capability; legacy transports can still compare commits without an estimate.</summary>
    internal interface IDocumentationSizeMetadataTransport
    {
        /// <summary>Reads the bounded size evidence for a single selected content revision.</summary>
        Task<CommandmentsDownloadEstimate> ReadDownloadEstimateAsync(string commit, string version, CancellationToken cancellationToken);
    }

    /// <summary>Bounded, exact-candidate metadata only. Never acquires an archive or predicts compression.</summary>
    internal sealed class DocumentationSizeMetadata
    {
        private const string ApiRoot = "https://api.github.com/repos/Geurtsy/GeurtsGameForge_Commandments/git/";
        private const int TreeLimit = 2 * 1024 * 1024, AttributeLimit = 32 * 1024, MaximumAttributes = 8;
        private readonly HttpClient _client;

        /// <summary>Shares the transport's injected HTTP client, without changing its archive download behavior.</summary>
        internal DocumentationSizeMetadata(HttpClient client) => _client = client;

        /// <summary>Tries one HEAD; when length is unavailable, sums a complete verified-scope Git tree.</summary>
        internal async Task<CommandmentsDownloadEstimate> ReadAsync(string commit, string version, CancellationToken cancellationToken)
        {
            if (!IsSha(commit)) throw new ArgumentException("An exact commit identity is required.", nameof(commit));
            long? compressed = null, sourceBytes = null;
            int? fileCount = null;
            string treeSha = null, downloadReason = "the server supplied no Content-Length.", sourceReason = null;
            try
            {
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(10));
                    string url = string.Format(DocumentationPackageConstants.ArchiveUrlFormat, commit);
                    using (var request = new HttpRequestMessage(HttpMethod.Head, url))
                    {
                        request.Headers.Accept.ParseAdd("application/zip");
                        request.Headers.AcceptEncoding.ParseAdd("identity");
                        using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token))
                        {
                            if (response.StatusCode != HttpStatusCode.OK || response.RequestMessage?.RequestUri?.AbsoluteUri != url ||
                                response.Content.Headers.ContentType?.MediaType != "application/zip" ||
                                response.Content.Headers.ContentRange != null || response.Content.Headers.ContentEncoding.Any() ||
                                response.Headers.TransferEncodingChunked == true)
                                downloadReason = "archive headers could not establish an exact ZIP length.";
                            else
                                compressed = ReadArchiveLength(response);
                            // HEAD content is intentionally never opened, buffered or read.
                        }
                    }
                }
            }
            catch (Exception error) when (!(error is OperationCanceledException) || !cancellationToken.IsCancellationRequested)
            { downloadReason = "the header request failed or timed out."; }
            cancellationToken.ThrowIfCancellationRequested();
            if (!compressed.HasValue)
            {
                try
                {
                    using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                    {
                        timeout.CancelAfter(TimeSpan.FromSeconds(20));
                        var candidate = await ReadJsonAsync<CommitMetadata>("commits/" + commit, 128 * 1024, timeout.Token);
                        if (!string.Equals(candidate.sha, commit, StringComparison.OrdinalIgnoreCase) || candidate.tree == null || !IsSha(candidate.tree.sha))
                            throw new InvalidDataException("the commit-to-tree identity was not verified.");
                        var tree = await ReadJsonAsync<TreeMetadata>("trees/" + candidate.tree.sha + "?recursive=1", TreeLimit, timeout.Token);
                        ValidateTree(tree, candidate.tree.sha);
                        var attributes = tree.tree.Where(entry => Path.GetFileName(entry.path) == ".gitattributes").ToArray();
                        if (attributes.Length > MaximumAttributes) throw new InvalidDataException("too many attribute files to verify within the metadata budget.");
                        foreach (var entry in attributes)
                        {
                            if (entry.size > AttributeLimit) throw new InvalidDataException("an attribute file exceeds the metadata budget.");
                            var blob = await ReadJsonAsync<BlobMetadata>("blobs/" + entry.sha, 64 * 1024, timeout.Token);
                            byte[] bytes = VerifyAttributeBlob(blob, entry);
                            ValidateAttributes(new UTF8Encoding(false, true).GetString(bytes));
                        }
                        sourceBytes = tree.tree.Where(entry => entry.type == "blob").Aggregate(0L, (sum, entry) => checked(sum + entry.size.Value));
                        fileCount = tree.tree.Count(entry => entry.type == "blob");
                        treeSha = tree.sha;
                    }
                }
                catch (InvalidDataException error) { sourceReason = error.Message; }
                catch (Exception error) when (!(error is OperationCanceledException) || !cancellationToken.IsCancellationRequested)
                { sourceReason = "complete source metadata could not be verified within the request limits."; }
            }
            cancellationToken.ThrowIfCancellationRequested();
            return new CommandmentsDownloadEstimate(commit, version, compressed, downloadReason, sourceBytes, fileCount, treeSha, sourceReason);
        }

        /// <summary>Accepts only one explicit positive Content-Length within the supported archive limit.</summary>
        private static long? ReadArchiveLength(HttpResponseMessage response)
        {
            if (response.Content.Headers.TryGetValues("Content-Length", out var values) &&
                long.TryParse(values.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out long length) &&
                length > 0 && length <= DocumentationPackageConstants.ArchiveLimitBytes && !values.Skip(1).Any())
                return length;
            return null;
        }

        /// <summary>Reads only bounded official Git JSON; no pagination, retries or archive fallback.</summary>
        private async Task<T> ReadJsonAsync<T>(string relativeUrl, int limit, CancellationToken token)
        {
            string url = ApiRoot + relativeUrl;
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                request.Headers.Accept.ParseAdd("application/vnd.github+json");
                request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
                using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token))
                {
                    response.EnsureSuccessStatusCode();
                    if (response.StatusCode != HttpStatusCode.OK || response.RequestMessage?.RequestUri?.AbsoluteUri != url ||
                        response.Content.Headers.ContentType?.MediaType != "application/json")
                        throw new InvalidDataException("the source returned unexpected metadata.");
                    byte[] bytes = await GitHubDocumentationTransport.ReadBoundedAsync(response, limit, token);
                    using (var stream = new MemoryStream(bytes, false))
                    {
                        var serializer = new DataContractJsonSerializer(typeof(T), new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 40000 });
                        return (T)serializer.ReadObject(stream);
                    }
                }
            }
        }

        /// <summary>Requires the whole root archive scope and ordinary files, including embedded immutable archives.</summary>
        private static void ValidateTree(TreeMetadata tree, string expectedSha)
        {
            if (tree == null || tree.sha != expectedSha || tree.truncated || tree.tree == null || tree.tree.Length == 0 || tree.tree.Length > 10000)
                throw new InvalidDataException("the exact source tree is missing, mismatched, truncated or too large.");
            var paths = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in tree.tree)
            {
                if (entry == null || string.IsNullOrEmpty(entry.path) || entry.path.StartsWith("/", StringComparison.Ordinal) ||
                    entry.path.Contains("\\") || entry.path.Split('/').Any(part => part == "" || part == "." || part == "..") ||
                    !paths.Add(entry.path) || !IsSha(entry.sha))
                    throw new InvalidDataException("the source tree has invalid or duplicate entries.");
                if (entry.type == "tree" && entry.mode == "040000") continue;
                if (entry.type != "blob" || (entry.mode != "100644" && entry.mode != "100755") || !entry.size.HasValue || entry.size < 0)
                    throw new InvalidDataException("source scope includes a link, submodule or unverifiable file size.");
                string name = Path.GetFileName(entry.path);
                if (name == ".gitmodules" || name == ".lfsconfig")
                    throw new InvalidDataException("submodule or Git LFS configuration makes archive scope uncertain.");
            }
            var directories = new HashSet<string>(tree.tree.Where(entry => entry.type == "tree").Select(entry => entry.path), StringComparer.Ordinal);
            if (tree.tree.Any(entry => entry.path.Contains("/") && !directories.Contains(entry.path.Substring(0, entry.path.LastIndexOf('/')))))
                throw new InvalidDataException("the recursive source tree is incomplete.");
        }

        /// <summary>Checks the official attribute response against the tree’s blob identifier and declared size before interpreting scope.</summary>
        private static byte[] VerifyAttributeBlob(BlobMetadata blob, TreeEntry entry)
        {
            if (blob == null || blob.sha != entry.sha || blob.encoding != "base64" || blob.size != entry.size || blob.content == null)
                throw new InvalidDataException("attribute metadata did not match the exact source tree.");
            byte[] bytes = Convert.FromBase64String(blob.content);
            if (bytes.LongLength != entry.size) throw new InvalidDataException("attribute size did not match the exact source tree.");
            return bytes;
        }

        /// <summary>Accepts only proven content-neutral attributes; exclusions, substitution, filters and macros refuse estimation.</summary>
        internal static void ValidateAttributes(string text)
        {
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                string[] parts = Regex.Split(line, @"\s+");
                if (parts.Length < 2 || parts[0].StartsWith("[", StringComparison.Ordinal) || parts[0].Contains("\""))
                    throw new InvalidDataException("archive attributes cannot be safely interpreted.");
                if (parts.Skip(1).Any(value => value != "text" && value != "-text" && value != "!text" && value != "text=auto" && value != "eol=lf" && value != "eol=crlf"))
                    throw new InvalidDataException("archive attributes may exclude, substitute or expand source files.");
            }
        }

        /// <summary>Accepts the canonical lowercase Git object identifier used by the official API.</summary>
        private static bool IsSha(string value) => Regex.IsMatch(value ?? "", "^[0-9a-f]{40}$", RegexOptions.CultureInvariant);

        /// <summary>Maps the exact resolved commit to its root tree identity.</summary>
        [DataContract] private sealed class CommitMetadata
        {
            [DataMember(IsRequired = true)] internal string sha { get; set; }
            [DataMember(IsRequired = true)] internal TreeIdentity tree { get; set; }
        }
        /// <summary>Carries the root tree identifier from the commit response.</summary>
        [DataContract] private sealed class TreeIdentity { [DataMember(IsRequired = true)] internal string sha { get; set; } }
        /// <summary>Carries the recursive tree inventory and its completeness flag.</summary>
        [DataContract] private sealed class TreeMetadata
        {
            [DataMember(IsRequired = true)] internal string sha { get; set; }
            [DataMember(IsRequired = true)] internal bool truncated { get; set; }
            [DataMember(IsRequired = true)] internal TreeEntry[] tree { get; set; }
        }
        /// <summary>Carries the path, kind and logical blob size of one tracked item.</summary>
        [DataContract] private sealed class TreeEntry
        {
            [DataMember(IsRequired = true)] internal string path { get; set; }
            [DataMember(IsRequired = true)] internal string mode { get; set; }
            [DataMember(IsRequired = true)] internal string type { get; set; }
            [DataMember(IsRequired = true)] internal string sha { get; set; }
            [DataMember] internal long? size { get; set; }
        }
        /// <summary>Carries official Git attribute-file bytes and the reported blob identity.</summary>
        [DataContract] private sealed class BlobMetadata
        {
            [DataMember(IsRequired = true)] internal string sha { get; set; }
            [DataMember(IsRequired = true)] internal long size { get; set; }
            [DataMember(IsRequired = true)] internal string encoding { get; set; }
            [DataMember(IsRequired = true)] internal string content { get; set; }
        }
    }
}
