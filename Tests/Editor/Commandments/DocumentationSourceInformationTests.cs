// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor.Commandments.Tests
{
    /// <summary>Checks candidate association, truthful size units, metadata limits and offline presentation.</summary>
    internal sealed class DocumentationSourceInformationTests
    {
        private static readonly string Commit = new string('a', 40), Tree = new string('b', 40), Blob = new string('c', 40);

        /// <summary>A usable HEAD supplies only compressed bytes and never opens its response content.</summary>
        [Test]
        public async Task PositiveHeadLengthUsesOneHeaderRequestWithoutReadingArchiveContent()
        {
            using (var handler = new MetadataHandler { HeadLength = 12345 })
            using (var transport = new GitHubDocumentationTransport(handler))
            {
                var result = await transport.ReadDownloadEstimateAsync(Commit, "0.63.2", CancellationToken.None);
                Assert.That(result.CompressedBytes, Is.EqualTo(12345));
                Assert.That(result.SourceFileBytes, Is.Null);
                Assert.That(result.Commit, Is.EqualTo(Commit));
                Assert.That(result.SizeLabel, Does.Contain("compressed ZIP"));
                Assert.That(handler.Requests.Count, Is.EqualTo(1));
                Assert.That(handler.HeadContentRead, Is.False);
            }
        }

        /// <summary>A complete tree includes embedded archives as ordinary stored source files.</summary>
        [Test]
        public async Task MissingLengthFallsBackToCompleteExactTreeWithoutArchiveAcquisition()
        {
            using (var handler = new MetadataHandler())
            using (var transport = new GitHubDocumentationTransport(handler))
            {
                var result = await transport.ReadDownloadEstimateAsync(Commit, "0.63.2", CancellationToken.None);
                Assert.That(result.CompressedBytes, Is.Null);
                Assert.That(result.SourceFileBytes, Is.EqualTo(600 + Encoding.UTF8.GetByteCount(handler.Attributes)));
                Assert.That(result.SourceFileCount, Is.EqualTo(3));
                Assert.That(result.SourceTree, Is.EqualTo(Tree));
                Assert.That(result.SourceSizeLabel, Does.Contain("Approximate source file size").And.Contain("uncompressed").And.Contain("embedded archives"));
                Assert.That(DocumentationSourcePresentation.Estimate(result), Does.Contain("not download size").And.Contain("resolves main again").And.Contain("Installed/extracted disk size: Unknown"));
                Assert.That(handler.Requests.Count, Is.EqualTo(4));
                Assert.That(handler.Requests.Count(url => url.StartsWith("HEAD ", StringComparison.Ordinal)), Is.EqualTo(1));
                Assert.That(handler.Requests.Any(url => url.StartsWith("GET https://codeload", StringComparison.Ordinal)), Is.False);
                Assert.That(handler.HeadContentRead, Is.False);
            }
        }

        /// <summary>Incomplete or ambiguous scope must never turn into an apparently useful number.</summary>
        [TestCase("truncated")]
        [TestCase("missing-truncated")]
        [TestCase("commit-mismatch")]
        [TestCase("tree-mismatch")]
        [TestCase("symlink")]
        [TestCase("submodule")]
        [TestCase("missing-size")]
        [TestCase("negative-size")]
        [TestCase("duplicate")]
        [TestCase("missing-parent")]
        [TestCase("lfs-config")]
        [TestCase("attribute-mismatch")]
        [TestCase("oversized")]
        [TestCase("rate-limit")]
        [TestCase("redirect")]
        public async Task UnverifiableMetadataKeepsBothSizesUnavailable(string fault)
        {
            using (var handler = new MetadataHandler { Fault = fault })
            using (var transport = new GitHubDocumentationTransport(handler))
            {
                var result = await transport.ReadDownloadEstimateAsync(Commit, "0.63.2", CancellationToken.None);
                Assert.That(result.SourceFileBytes, Is.Null, fault);
                Assert.That(result.CompressedBytes, Is.Null);
                Assert.That(result.SourceUnavailableReason, Is.Not.Null.And.Not.Empty);
                Assert.That(handler.Requests.Count, Is.LessThanOrEqualTo(4), "No retries, pagination or archive fallback.");
            }
        }

        /// <summary>Export rules, LFS substitutions and unrecognized macros prevent a misleading archive-scope sum.</summary>
        [TestCase("* export-ignore")]
        [TestCase("* export-subst")]
        [TestCase("*.zip filter=lfs diff=lfs merge=lfs -text")]
        [TestCase("[attr]custom text")]
        [TestCase("* custom")]
        public async Task ArchiveScopeChangingAttributesRefuseSourceEstimate(string attributes)
        {
            using (var handler = new MetadataHandler { Attributes = attributes })
            using (var transport = new GitHubDocumentationTransport(handler))
            {
                var result = await transport.ReadDownloadEstimateAsync(Commit, "0.63.2", CancellationToken.None);
                Assert.That(result.SourceFileBytes, Is.Null);
                Assert.That(result.SourceUnavailableReason, Does.Contain("attributes"));
            }
        }

        /// <summary>Cancellation propagates and cannot be converted into a successful metadata observation.</summary>
        [Test]
        public void CancellationPropagatesWithoutRetries()
        {
            using (var handler = new MetadataHandler())
            using (var transport = new GitHubDocumentationTransport(handler))
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Assert.CatchAsync<OperationCanceledException>(async () => await transport.ReadDownloadEstimateAsync(Commit, "0.63.2", cancellation.Token));
                Assert.That(handler.Requests, Is.Empty);
            }
        }

        /// <summary>A size failure remains optional and checks never substitute a remote version for a local observation.</summary>
        [Test]
        public async Task SizeFailurePreservesCommitComparisonAndIndependentLocalVersion()
        {
            string project = Path.Combine(Path.GetTempPath(), "SourceInformation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(project, "Assets"));
            try
            {
            using (var handler = new MetadataHandler { Fault = "rate-limit" })
            using (var transport = new GitHubDocumentationTransport(handler))
            {
                var service = new DocumentationUpdateService(project, transport);
                var result = await service.CheckForUpdateAsync(CancellationToken.None);
                Assert.That(result.RemoteCommit, Is.EqualTo(Commit));
                Assert.That(result.AvailableVersion, Is.EqualTo("0.63.2"));
                Assert.That(result.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.UPDATE_AVAILABLE));
                Assert.That(result.Estimate.SourceFileBytes, Is.Null);
                var status = new UpdateStatus { InstalledVersion = "0.50.0", InstalledCommit = Blob };
                status.CompleteCheck(result.AvailableVersion, result.RemoteCommit, true);
                status.Estimate = result.Estimate;
                var identity = new CommandmentsSourceInformation("local-only", status);
                Assert.That(identity.LocalVersion, Is.EqualTo("0.50.0"));
                Assert.That(identity.LastSuccessfulUpdateCommit, Is.EqualTo(Blob));
                Assert.That(identity.AvailableCommit, Is.EqualTo(Commit));
                Assert.That(identity.ObservedAtUtc, Is.Not.Null);
                status.BeginCheck();
                Assert.That(status.Estimate, Is.Null);
                Assert.That(status.SourceObservedAtUtc, Is.Null);
                status.FailCheck("offline");
                Assert.That(status.RemoteCommit, Is.Null);
                Assert.That(status.InstalledVersion, Is.EqualTo("0.50.0"));
            }
            }
            finally { DocumentationFileOperations.DeleteDirectoryBestEffort(project); }
        }

        /// <summary>Builds the real view without showing a native window; no remote action is started.</summary>
        [Test]
        public void OfflineViewContainsWrappedIdentityAndSizeReviewBeforeUpdate()
        {
            var previous = DocumentationUpdaterController.Service;
            string project = Path.Combine(Path.GetTempPath(), "OfflineSource-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(project, "Assets"));
            using (var handler = new MetadataHandler())
            using (var transport = new GitHubDocumentationTransport(handler))
            {
                var window = ScriptableObject.CreateInstance<CommandmentsWindow>();
                try
                {
                    DocumentationUpdaterController.Service = new DocumentationUpdateService(project, transport);
                    window.CreateGUI();
                    var root = window.rootVisualElement;
                    var identity = root.Q<Label>("commandments_versions");
                    var estimate = root.Q<Label>("commandments_download_estimate");
                    Assert.That(identity.text, Does.Contain("Documentation source:").And.Contain("Local declared version:").And.Contain("Last successful Update commit:").And.Contain("Publication: Unknown"));
                    Assert.That(estimate.style.whiteSpace.value, Is.EqualTo(WhiteSpace.Normal));
                    Assert.That(estimate.parent.IndexOf(estimate), Is.LessThan(estimate.parent.IndexOf(root.Q<Button>("commandments_update"))));
                    Assert.That(handler.Requests, Is.Empty);
                }
                finally { UnityEngine.Object.DestroyImmediate(window); DocumentationUpdaterController.Service = previous; DocumentationFileOperations.DeleteDirectoryBestEffort(project); }
            }
        }

        /// <summary>Only a direct complete ZIP representation can establish a compressed length.</summary>
        [TestCase("head-zero")]
        [TestCase("head-type")]
        [TestCase("head-range")]
        [TestCase("head-encoding")]
        [TestCase("head-redirect")]
        [TestCase("head-target")]
        public async Task UnsuitableHeadersUseSourceMetadataWithoutClaimingTransferSize(string fault)
        {
            using (var handler = new MetadataHandler { HeadLength = 12345, Fault = fault })
            using (var transport = new GitHubDocumentationTransport(handler))
            {
                var result = await transport.ReadDownloadEstimateAsync(Commit, "0.63.2", CancellationToken.None);
                Assert.That(result.CompressedBytes, Is.Null);
                Assert.That(result.SourceFileBytes, Is.Not.Null);
                Assert.That(handler.HeadContentRead, Is.False);
            }
        }

        /// <summary>Optional real metadata observation at an explicitly supplied immutable candidate; never acquires the archive.</summary>
        [Test]
        public async Task ExactPublishedCandidateMetadata()
        {
            string commit = Environment.GetEnvironmentVariable("GGF_SOURCE_METADATA_CANDIDATE");
            if (string.IsNullOrEmpty(commit)) Assert.Ignore("Set GGF_SOURCE_METADATA_CANDIDATE for an authorized exact-commit metadata check.");
            using (var transport = new GitHubDocumentationTransport())
            {
                string version = await transport.ReadVersionAsync(commit, CancellationToken.None);
                var result = await transport.ReadDownloadEstimateAsync(commit, version, CancellationToken.None);
                Assert.That(result.Commit, Is.EqualTo(commit));
                Assert.That(result.CompressedBytes.HasValue || result.SourceFileBytes.HasValue, Is.True,
                    result.UnavailableReason + " " + result.SourceUnavailableReason);
                if (commit == "ce2e7c066fbb8dfd7df47be7f6728f14df6e0397" && result.SourceFileBytes.HasValue)
                {
                    Assert.That(result.SourceFileBytes, Is.EqualTo(2201748));
                    Assert.That(result.SourceFileCount, Is.EqualTo(86));
                }
                TestContext.WriteLine(result.Version + " " + result.Commit + " " + result.SizeLabel + " " + result.SourceSizeLabel +
                    " sourceBytes=" + result.SourceFileBytes + " sourceTree=" + result.SourceTree);
            }
        }

        private sealed class MetadataHandler : HttpMessageHandler
        {
            internal readonly List<string> Requests = new List<string>();
            internal long? HeadLength;
            internal bool HeadContentRead;
            internal string Fault, Attributes = "# safe source rules\n* text=auto eol=crlf\n";

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                string url = request.RequestUri.AbsoluteUri;
                Requests.Add(request.Method + " " + url);
                Assert.That(request.Headers.Range, Is.Null);
                HttpContent content;
                var status = HttpStatusCode.OK;
                if (request.Method == HttpMethod.Head)
                {
                    content = new UnreadableHead(() => HeadContentRead = true);
                    content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/zip");
                    content.Headers.ContentLength = HeadLength;
                    if (Fault == "head-zero") content.Headers.ContentLength = 0;
                    if (Fault == "head-type") content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/html");
                    if (Fault == "head-range") content.Headers.ContentRange = new System.Net.Http.Headers.ContentRangeHeaderValue(0, 5, 12345);
                    if (Fault == "head-encoding") content.Headers.ContentEncoding.Add("gzip");
                    if (Fault == "head-redirect") status = HttpStatusCode.Redirect;
                    if (Fault == "head-target") return Task.FromResult(new HttpResponseMessage(status) { RequestMessage = new HttpRequestMessage(HttpMethod.Head, url + "/different"), Content = content });
                }
                else
                {
                    Assert.That(url, Does.Not.Contain("codeload.github.com"));
                    string json;
                    string attributeSha = Sha(Attributes);
                    if (url.Contains("info/refs"))
                    {
                        string packet = Commit + " refs/heads/main\0multi_ack\n";
                        string service = "# service=git-upload-pack\n";
                        content = new StringContent((service.Length + 4).ToString("x4") + service + "0000" + (packet.Length + 4).ToString("x4") + packet + "0000", Encoding.UTF8, "application/x-git-upload-pack-advertisement");
                        return Task.FromResult(new HttpResponseMessage(status) { RequestMessage = request, Content = content });
                    }
                    if (url.EndsWith("GeurtsTechniqueManifest.md", StringComparison.Ordinal))
                    {
                        content = new StringContent("**Version:** 0.63.2\n", Encoding.UTF8, "text/plain");
                        return Task.FromResult(new HttpResponseMessage(status) { RequestMessage = request, Content = content });
                    }
                    if (url.Contains("/commits/"))
                        json = "{\"sha\":\"" + (Fault == "commit-mismatch" ? Blob : Commit) + "\",\"tree\":{\"sha\":\"" + Tree + "\"}}";
                    else if (url.Contains("/blobs/"))
                        json = "{\"sha\":\"" + attributeSha + "\",\"size\":" + Encoding.UTF8.GetByteCount(Attributes) + ",\"encoding\":\"base64\",\"content\":\"" + Convert.ToBase64String(Encoding.UTF8.GetBytes(Fault == "attribute-mismatch" ? "changed" : Attributes)) + "\"}";
                    else
                    {
                        string entry = Entry("Guide.md", "blob", "100644", Blob, "100");
                        if (Fault == "symlink") entry = Entry("Guide.md", "blob", "120000", Blob, "100");
                        if (Fault == "submodule") entry = Entry("Guide.md", "commit", "160000", Blob, "100");
                        if (Fault == "missing-size") entry = entry.Replace(",\"size\":100", "");
                        if (Fault == "negative-size") entry = entry.Replace(":100", ":-1");
                        if (Fault == "lfs-config") entry = entry.Replace("Guide.md", ".lfsconfig");
                        if (Fault == "missing-parent") entry = entry.Replace("Guide.md", "missing/Guide.md");
                        string entries = entry + "," + Entry("installer.zip", "blob", "100644", Blob, "500") + "," + Entry(".gitattributes", "blob", "100644", attributeSha, Encoding.UTF8.GetByteCount(Attributes).ToString());
                        if (Fault == "duplicate") entries += "," + entry;
                        json = "{\"sha\":\"" + (Fault == "tree-mismatch" ? Blob : Tree) + "\",\"truncated\":" + (Fault == "truncated" ? "true" : "false") + ",\"tree\":[" + entries + "]}";
                        if (Fault == "missing-truncated") json = json.Replace("\"truncated\":false,", "");
                        if (Fault == "oversized") json = new string(' ', 2 * 1024 * 1024 + 1);
                    }
                    if (Fault == "rate-limit") status = HttpStatusCode.Forbidden;
                    if (Fault == "redirect") status = HttpStatusCode.Redirect;
                    content = new StringContent(json, Encoding.UTF8, "application/json");
                }
                return Task.FromResult(new HttpResponseMessage(status) { RequestMessage = request, Content = content });
            }
            private static string Entry(string path, string type, string mode, string sha, string size) =>
                "{\"path\":\"" + path + "\",\"type\":\"" + type + "\",\"mode\":\"" + mode + "\",\"sha\":\"" + sha + "\",\"size\":" + size + "}";
            private static string Sha(string text)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                using (var hash = SHA1.Create()) return BitConverter.ToString(hash.ComputeHash(Encoding.ASCII.GetBytes("blob " + bytes.Length + "\0").Concat(bytes).ToArray())).Replace("-", "").ToLowerInvariant();
            }
        }
        private sealed class UnreadableHead : HttpContent
        {
            private readonly Action _onRead;
            internal UnreadableHead(Action onRead) => _onRead = onRead;
            protected override bool TryComputeLength(out long length) { length = 0; return false; }
            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context)
            { _onRead(); throw new InvalidOperationException("HEAD response content must never be read."); }
        }
    }
}
