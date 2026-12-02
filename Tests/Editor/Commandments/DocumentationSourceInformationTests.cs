// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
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
                Assert.That(result.SourceSizeLabel, Does.Contain("Approximate uncompressed source file size").And.Contain("embedded archives"));
                Assert.That(DocumentationSourcePresentation.Estimate(result), Does.Contain("Download size unavailable").And.Contain("Installed/extracted disk size · Unknown"));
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

        /// <summary>Only the explicit Check requests size metadata; its failure leaves comparison usable.</summary>
        [Test]
        public async Task SizeFailurePreservesCommitComparisonAndIndependentLocalVersion()
        {
            string project = Path.Combine(Path.GetTempPath(), "SourceInformation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(project, "Assets"));
            try
            {
                var transport = new ComparisonTransport();
                var service = new DocumentationUpdateService(project, transport);
                var comparison = await service.CheckForUpdateAsync(CancellationToken.None);
                Assert.That(comparison.RemoteCommit, Is.EqualTo(Commit));
                Assert.That(transport.EstimateCalls, Is.Zero);
                var result = await service.CheckForUpdateAsync(CancellationToken.None, includeSizeMetadata: true);
                Assert.That(result.RemoteCommit, Is.EqualTo(Commit));
                Assert.That(result.AvailableVersion, Is.EqualTo("0.63.2"));
                Assert.That(result.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.UPDATE_AVAILABLE));
                Assert.That(result.Estimate, Is.Null);
                Assert.That(transport.EstimateCalls, Is.EqualTo(1));
                var status = new UpdateStatus { InstalledCommit = Blob };
                status.ObserveLocalVersion("0.50.0");
                var estimate = new CommandmentsDownloadEstimate(Commit, result.AvailableVersion, 42, null);
                status.CompleteCheck(result.AvailableVersion, result.RemoteCommit, true, estimate);
                var identity = new CommandmentsSourceInformation(status);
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
                    Assert.That(identity.text, Does.Contain("Source · https://github.com/Geurtsy/").And.Contain("Local snapshot version").And.Contain("Last successful Update commit").And.Contain("Publication · Unknown"));
                    Assert.That(estimate.style.whiteSpace.value, Is.EqualTo(WhiteSpace.Normal));
                    Assert.That(estimate.parent.IndexOf(estimate), Is.LessThan(estimate.parent.IndexOf(root.Q<Button>("commandments_update"))));
                    Assert.That(handler.Requests, Is.Empty);
                }
                finally { UnityEngine.Object.DestroyImmediate(window); DocumentationUpdaterController.Service = previous; DocumentationFileOperations.DeleteDirectoryBestEffort(project); }
            }
        }

        /// <summary>Only a direct complete ZIP representation can establish a compressed length.</summary>
        [TestCase("head-zero")]
        [TestCase("head-too-large")]
        [TestCase("head-chunked")]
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
            string commit = Environment.GetEnvironmentVariable("GGF_METADATA_VALIDATION_COMMIT");
            if (string.IsNullOrEmpty(commit)) Assert.Ignore("Set GGF_METADATA_VALIDATION_COMMIT for an explicit exact-source metadata check.");
            using (var transport = new GitHubDocumentationTransport())
            {
                string version = await transport.ReadVersionAsync(commit, CancellationToken.None);
                var result = await transport.ReadDownloadEstimateAsync(commit, version, CancellationToken.None);
                Assert.That(result.Commit, Is.EqualTo(commit));
                Assert.That(result.CompressedBytes.HasValue || result.SourceFileBytes.HasValue, Is.True,
                    result.UnavailableReason + " " + result.SourceUnavailableReason);
                Assert.That(GitVersionMetadata.IsVersion(version), Is.True);
                if (commit == "0822fb694b28e718feb707e314251e9645dd728f" && result.SourceFileBytes.HasValue)
                {
                    Assert.That(version, Is.EqualTo("0.81.52"));
                    Assert.That(result.SourceFileBytes, Is.EqualTo(2521603));
                    Assert.That(result.SourceFileCount, Is.EqualTo(92));
                }
                TestContext.WriteLine(result.Version + " " + result.Commit + " " + result.SizeLabel + " " + result.SourceSizeLabel +
                    " sourceBytes=" + result.SourceFileBytes + " sourceTree=" + result.SourceTree);
            }
        }

        /// <summary>A bounded test double for the service's commit comparison and optional size probe.</summary>
        private sealed class ComparisonTransport : IDocumentationTransport, IDocumentationSizeMetadataTransport
        {
            internal int EstimateCalls { get; private set; }

            /// <summary>Returns the fixed comparison candidate without contacting Git.</summary>
            public Task<string> ResolveHeadCommitAsync(CancellationToken cancellationToken) => Task.FromResult(Commit);
            /// <summary>Returns the candidate version used by the service test.</summary>
            public Task<string> ReadVersionAsync(string commit, CancellationToken cancellationToken) => Task.FromResult("0.63.2");
            /// <summary>Fails the test if an explicit metadata check tries to acquire the archive.</summary>
            public Task<DocumentationDownload> DownloadCommitAsync(string commit, string workingDirectory,
                CancellationToken cancellationToken, Action<UpdateProgress> progress = null) => throw new InvalidOperationException("Check must not download.");

            /// <summary>Counts the permitted probe and simulates unavailable optional metadata.</summary>
            public Task<CommandmentsDownloadEstimate> ReadDownloadEstimateAsync(string commit, string version, CancellationToken cancellationToken)
            {
                EstimateCalls++;
                throw new IOException("Metadata unavailable.");
            }
        }

        /// <summary>Serves bounded Git metadata fixtures for scope, header and cancellation tests.</summary>
        private sealed class MetadataHandler : HttpMessageHandler
        {
            internal readonly List<string> Requests = new List<string>();
            internal long? HeadLength;
            internal bool HeadContentRead;
            internal string Fault, Attributes = "# safe source rules\n* text=auto eol=crlf\n";

            /// <summary>Records and responds to each controlled candidate metadata request.</summary>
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
                    if (Fault == "head-too-large") content.Headers.ContentLength = DocumentationPackageConstants.ArchiveLimitBytes + 1;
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
                    string attributeSha = new string('d', 40);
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
                var response = new HttpResponseMessage(status) { RequestMessage = request, Content = content };
                if (Fault == "head-chunked") response.Headers.TransferEncodingChunked = true;
                return Task.FromResult(response);
            }
            /// <summary>Formats one fixture tree member with explicitly chosen identity and size.</summary>
            private static string Entry(string path, string type, string mode, string sha, string size) =>
                "{\"path\":\"" + path + "\",\"type\":\"" + type + "\",\"mode\":\"" + mode + "\",\"sha\":\"" + sha + "\",\"size\":" + size + "}";

        }
        /// <summary>Makes an attempted HEAD body read observable and fatal to the test.</summary>
        private sealed class UnreadableHead : HttpContent
        {
            private readonly Action _onRead;
            /// <summary>Stores the callback used to detect any attempted body read.</summary>
            internal UnreadableHead(Action onRead) => _onRead = onRead;
            /// <summary>Keeps fixture length unknown unless the response supplied a header.</summary>
            protected override bool TryComputeLength(out long length) { length = 0; return false; }
            /// <summary>Rejects any attempt to consume HEAD response content.</summary>
            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context)
            { _onRead(); throw new InvalidOperationException("HEAD response content must never be read."); }
        }
    }
}
