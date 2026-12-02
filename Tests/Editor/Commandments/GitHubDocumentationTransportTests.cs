// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Geurts.GameForge.God.Editor.Commandments.Tests
{
    /// <summary>Verifies Commandments Git discovery, archive transfer and extraction with controlled HTTP responses.</summary>
    internal sealed class GitHubDocumentationTransportTests
    {
        private string _temporaryRoot;

        /// <summary>Creates a unique temporary folder for archive test inputs and extraction outputs.</summary>
        [SetUp]
        public void SetUp()
        {
            _temporaryRoot = Path.Combine(
                Path.GetTempPath(),
                "GeurtsDocumentationArchiveTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_temporaryRoot);
        }

        /// <summary>Removes the temporary workspace owned by the archive tests.</summary>
        [TearDown]
        public void TearDown()
        {
            DocumentationFileOperations.DeleteDirectoryBestEffort(_temporaryRoot);
        }

        /// <summary>Encodes one Git protocol packet with the UTF-8 byte count of its payload and header.</summary>
        /// <param name="text">Packet payload to frame.</param>
        /// <returns>The hexadecimal length header followed by the original payload.</returns>
        private static string Packet(string text) => (Encoding.UTF8.GetByteCount(text) + 4).ToString("x4") + text;

        /// <summary>Builds a Git service advertisement with distinct HEAD and main identities.</summary>
        /// <param name="commit">Commit advertised for the main branch.</param>
        /// <returns>The framed fixture response body.</returns>
        private static string Advertisement(string commit) =>
            Packet("# service=git-upload-pack\n") + "0000" +
            Packet(new string('b', 40) + " HEAD\0multi_ack symref=HEAD:refs/heads/main\n") +
            Packet(commit + " refs/heads/main\n") + "0000";

        /// <summary>Checks that an advertisement selects main and normalizes its commit even when HEAD and another branch differ.</summary>
        [Test]
        public void GitReferenceDiscoverySelectsMainRatherThanHeadOrAnotherBranch()
        {
            string commit = new string('A', 40);
            string data = Advertisement(commit);
            data = data.Substring(0, data.Length - 4) + Packet(new string('c', 40) + " refs/heads/feature/é\n") + "0000";
            Assert.That(GitHubDocumentationTransport.ParseHeadCommitMetadata(Encoding.UTF8.GetBytes(data)),
                Is.EqualTo(commit.ToLowerInvariant()));
            Assert.That(DocumentationPackageConstants.HeadCommitAdvertisementUrl,
                Is.EqualTo(DocumentationPackageConstants.RepositoryUrl + "/info/refs?service=git-upload-pack"));
        }

        /// <summary>Strict UTF-8 applies to ignored reference names and first-record capability bytes.</summary>
        /// <param name="insideCapabilities">Whether to corrupt the capability list instead of a later reference.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void InvalidUtf8InUnusedPacketCannotYieldAnInstallCommit(bool insideCapabilities)
        {
            string advertisement = Advertisement(new string('a', 40));
            if (!insideCapabilities)
                advertisement = advertisement.Substring(0, advertisement.Length - 4) +
                    Packet(new string('c', 40) + " refs/heads/unused-marker\n") + "0000";
            const string capabilities = "multi_ack";
            const string name = "unused-marker";
            byte[] bytes = Encoding.UTF8.GetBytes(advertisement);
            int offset = advertisement.IndexOf(insideCapabilities ? capabilities : name, StringComparison.Ordinal);
            Assert.That(offset, Is.GreaterThanOrEqualTo(0));
            bytes[offset] = 0xFF;
            Assert.Throws<DecoderFallbackException>(() => GitHubDocumentationTransport.ParseHeadCommitMetadata(bytes));
        }

        /// <summary>Requires four literal hexadecimal digits even for a flush packet.</summary>
        [Test]
        public void NullPaddedFlushCannotYieldAnInstallCommit()
        {
            byte[] bytes = Encoding.UTF8.GetBytes(Advertisement(new string('a', 40)));
            bytes[bytes.Length - 1] = 0;
            var error = Assert.Throws<InvalidDataException>(() => GitHubDocumentationTransport.ParseHeadCommitMetadata(bytes));
            Assert.That(error.Message, Is.EqualTo("The Git packet length is invalid."));
        }

        /// <summary>Checks that malformed, ambiguous or oversized advertisements cannot select an installation revision.</summary>
        /// <param name="fault">Variation applied to the otherwise valid advertisement.</param>
        [TestCase("truncated")]
        [TestCase("trailing")]
        [TestCase("duplicate")]
        [TestCase("missing")]
        [TestCase("zero")]
        [TestCase("invalidsha")]
        [TestCase("service")]
        [TestCase("length")]
        [TestCase("capabilities")]
        [TestCase("oversized")]
        public void InvalidGitAdvertisementsCannotYieldAnInstallCommit(string fault)
        {
            string commit = new string('a', 40);
            string data = Advertisement(commit);
            switch (fault)
            {
                case "truncated": data = data.Substring(0, data.Length - 1); break;
                case "trailing": data += "extra"; break;
                case "duplicate": data = data.Substring(0, data.Length - 4) + Packet(commit + " refs/heads/main\n") + "0000"; break;
                case "missing": data = data.Replace("refs/heads/main\n", "refs/heads/else\n"); break;
                case "zero": data = Advertisement(new string('0', 40)); break;
                case "invalidsha": data = Advertisement(new string('g', 40)); break;
                case "service": data = data.Replace("git-upload-pack", "git-receive-pak"); break;
                case "length": data = "zzzz" + data.Substring(4); break;
                case "capabilities": data = data.Replace('\0', ' '); break;
                case "oversized": data = new string('a', DocumentationPackageConstants.MetadataLimitBytes + 1); break;
            }
            Assert.Throws<InvalidDataException>(() => GitHubDocumentationTransport.ParseHeadCommitMetadata(Encoding.UTF8.GetBytes(data)));
        }

        /// <summary>Verifies that resolution calls the Git discovery endpoint once and honors cancellation.</summary>
        [Test]
        public async Task ResolutionUsesOnlyGitDiscoveryAndPropagatesCancellation()
        {
            using (var handler = new FixtureHandler(Advertisement(new string('a', 40))))
            using (var transport = new GitHubDocumentationTransport(handler))
            using (var cancellation = new CancellationTokenSource())
            {
                Assert.That(await transport.ResolveHeadCommitAsync(cancellation.Token), Is.EqualTo(new string('a', 40)));
                Assert.That(handler.Url, Is.EqualTo(DocumentationPackageConstants.HeadCommitAdvertisementUrl));
                Assert.That(handler.RequestCount, Is.EqualTo(1));
                cancellation.Cancel();
                Assert.CatchAsync<OperationCanceledException>(async () => await transport.ResolveHeadCommitAsync(cancellation.Token));
            }
        }

        /// <summary>Verifies that an unsuccessful HTTP status or wrong media type cannot provide a commit.</summary>
        /// <param name="status">HTTP status returned by the fixture.</param>
        /// <param name="mediaType">Content type on the fixture response.</param>
        [TestCase(403, "application/x-git-upload-pack-advertisement")]
        [TestCase(200, "text/html")]
        public void HttpFailureOrUnexpectedContentCannotYieldACommit(int status, string mediaType)
        {
            using (var handler = new FixtureHandler(Advertisement(new string('a', 40)), status, mediaType))
            using (var transport = new GitHubDocumentationTransport(handler))
            {
                Assert.CatchAsync<Exception>(async () => await transport.ResolveHeadCommitAsync(CancellationToken.None));
                Assert.That(handler.RequestCount, Is.EqualTo(1), "No automatic retry is permitted.");
            }
        }

        /// <summary>Transfers one pinned archive with known, chunked or zero-length-header measurements.</summary>
        [TestCase("known")]
        [TestCase("unknown")]
        [TestCase("zero")]
        public async Task ArchiveDownloadReportsBytesAndItsExactCompletedSize(string lengthKind)
        {
            string commit = new string('a', 40);
            byte[] archive = TransferArchive(commit);
            var observations = new List<UpdateProgress>();
            using (var handler = new ArchiveHandler(archive, lengthKind == "known" ? archive.Length : lengthKind == "zero" ? 0 : (long?)null))
            using (var transport = new GitHubDocumentationTransport(handler))
            {
                // NUnit blocks the Unity synchronization context; pure transport I/O runs independently.
                var download = await Task.Run(() => transport.DownloadCommitAsync(
                    commit, _temporaryRoot, CancellationToken.None, observations.Add)).ConfigureAwait(false);
                var transfers = observations.Where(value => value.Download != null).Select(value => value.Download).ToArray();
                Assert.That(transfers.Length, Is.GreaterThanOrEqualTo(4), "Initial, streamed chunks and completion must be visible.");
                Assert.That(transfers[0].ReceivedBytes, Is.Zero);
                Assert.That(transfers.Take(transfers.Length - 1).All(value => !value.Complete), Is.True);
                Assert.That(transfers.Take(transfers.Length - 1).All(value => value.TotalBytes.HasValue), Is.EqualTo(lengthKind == "known"));
                Assert.That(transfers.Take(transfers.Length - 1).All(value => value.Fraction.HasValue), Is.EqualTo(lengthKind == "known"));
                Assert.That(transfers.Select(value => value.ReceivedBytes), Is.Ordered);
                var completed = transfers.Last();
                Assert.That(completed.ReceivedBytes, Is.EqualTo(archive.Length));
                Assert.That(completed.TotalBytes, Is.EqualTo(archive.Length));
                Assert.That(completed.Complete, Is.True);
                Assert.That(completed.Fraction, Is.EqualTo(1));
                Assert.That(observations.Last().Fraction, Is.LessThan(0), "Extraction must not inherit a download percentage.");
                Assert.That(handler.RequestCount, Is.EqualTo(1), "Do not add HEAD, range probes or a second archive download.");
                Assert.That(handler.Url, Is.EqualTo(string.Format(DocumentationPackageConstants.ArchiveUrlFormat, commit)));
                Assert.That(File.Exists(Path.Combine(download.CandidateRoot, "content.bin")), Is.True);
            }
        }

        /// <summary>Length mismatches fail before extraction and never report a completed transfer.</summary>
        [TestCase(-128)]
        [TestCase(128)]
        public void IncorrectArchiveLengthFailsWithoutCompletion(int difference)
        {
            byte[] archive = TransferArchive(new string('a', 40));
            var observations = new List<UpdateProgress>();
            using (var handler = new ArchiveHandler(archive, archive.Length + difference))
            using (var transport = new GitHubDocumentationTransport(handler))
            {
                Assert.ThrowsAsync<InvalidDataException>(() => Task.Run(() => transport.DownloadCommitAsync(
                    new string('a', 40), _temporaryRoot, CancellationToken.None, observations.Add)));
                Assert.That(observations.Any(value => value.Download?.Complete == true), Is.False);
                Assert.That(observations.Last().Download.ReceivedBytes, Is.EqualTo(archive.Length), "Retain actual received bytes even when the declared total is invalid.");
                Assert.That(observations.Last().Download.TotalBytes.HasValue, Is.EqualTo(difference > 0));
                Assert.That(observations.Any(value => value.Message.StartsWith("Extracting")), Is.False);
                Assert.That(Directory.EnumerateFileSystemEntries(Path.Combine(_temporaryRoot, "extracted")), Is.Empty);
                Assert.That(handler.RequestCount, Is.EqualTo(1));
            }
        }

        /// <summary>Streaming cancellation stops acquisition without a complete or installed-content claim.</summary>
        [Test]
        public void CancelledArchiveTransferRetainsOnlyActualBytes()
        {
            var observations = new List<UpdateProgress>();
            using (var cancellation = new CancellationTokenSource())
            using (var handler = new ArchiveHandler(TransferArchive(new string('a', 40)), null))
            using (var transport = new GitHubDocumentationTransport(handler))
            {
                Assert.CatchAsync<OperationCanceledException>(() => Task.Run(() => transport.DownloadCommitAsync(
                    new string('a', 40), _temporaryRoot, cancellation.Token, value =>
                    { observations.Add(value); if (value.Download?.ReceivedBytes > 0) cancellation.Cancel(); })));
                Assert.That(observations.Any(value => value.Download?.ReceivedBytes > 0), Is.True);
                Assert.That(observations.Any(value => value.Download?.Complete == true), Is.False);
                Assert.That(observations.Any(value => value.Message.StartsWith("Extracting")), Is.False);
                Assert.That(handler.RequestCount, Is.EqualTo(1));
            }
        }

        /// <summary>Builds a deterministic archive large enough for the transfer tests to observe intermediate reads.</summary>
        /// <param name="commit">Commit encoded in the archive's wrapper directory.</param>
        /// <returns>The compressed archive bytes served to the transport.</returns>
        private static byte[] TransferArchive(string commit)
        {
            using (var output = new MemoryStream())
            {
                using (var archive = new ZipArchive(output, ZipArchiveMode.Create, true))
                using (var entry = archive.CreateEntry("GeurtsGameForge_Commandments-" + commit + "/content.bin", CompressionLevel.NoCompression).Open())
                {
                    var content = new byte[150000]; new Random(12).NextBytes(content); entry.Write(content, 0, content.Length);
                }
                return output.ToArray();
            }
        }

        /// <summary>Serves fixture archive bytes with an optional advertised length and records the request path and count.</summary>
        private sealed class ArchiveHandler : HttpMessageHandler
        {
            private readonly byte[] _archive;
            private readonly long? _length;
            internal int RequestCount;
            internal string Url;
            /// <summary>Configures the archive bytes and the optional length sent in the response header.</summary>
            /// <param name="archive">Complete archive response body.</param>
            /// <param name="length">Declared content length to send, or null to omit it.</param>
            internal ArchiveHandler(byte[] archive, long? length) { _archive = archive; _length = length; }
            /// <summary>Records the archive request and returns the configured body and length unless cancelled.</summary>
            /// <param name="request">Archive request under test.</param>
            /// <param name="token">Cancellation token to observe before serving the response.</param>
            /// <returns>The fixture archive response.</returns>
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                token.ThrowIfCancellationRequested(); RequestCount++; Url = request.RequestUri.AbsoluteUri;
                var content = new ArchiveContent(_archive);
                if (_length.HasValue) content.Headers.ContentLength = _length.Value;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
            }
        }

        /// <summary>Provides an archive response body whose length cannot be inferred when the header is omitted.</summary>
        private sealed class ArchiveContent : HttpContent
        {
            private readonly byte[] _archive;
            /// <summary>Binds a reusable fixture byte buffer to the response content.</summary>
            /// <param name="archive">Archive bytes to serve.</param>
            internal ArchiveContent(byte[] archive) { _archive = archive; }
            /// <summary>Tells the HTTP stack that the fixture body has no computed content length.</summary>
            /// <param name="length">Unused computed length output.</param>
            /// <returns>False, so the fixture can simulate omitted length metadata.</returns>
            protected override bool TryComputeLength(out long length) { length = 0; return false; }
            /// <summary>Opens a read-only stream over the fixture archive.</summary>
            /// <returns>A stream positioned at the start of the original archive bytes.</returns>
            protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new MemoryStream(_archive, false));
            /// <summary>Writes the fixture archive body through HTTP content serialization.</summary>
            /// <param name="stream">Destination stream supplied by the HTTP implementation.</param>
            /// <param name="context">Transport context supplied by the HTTP implementation.</param>
            /// <returns>The task that completes when all fixture bytes have been written.</returns>
            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context) => stream.WriteAsync(_archive, 0, _archive.Length);
        }

        /// <summary>Returns a controlled Git advertisement or HTTP failure and records metadata requests.</summary>
        private sealed class FixtureHandler : HttpMessageHandler
        {
            private readonly string _body;
            private readonly int _status;
            private readonly string _mediaType;
            internal string Url { get; private set; }
            internal int RequestCount { get; private set; }
            /// <summary>Configures the body, status and media type of the metadata response.</summary>
            /// <param name="body">Text to send in the response.</param>
            /// <param name="status">HTTP status code to simulate.</param>
            /// <param name="mediaType">Content type to advertise.</param>
            internal FixtureHandler(string body, int status = 200, string mediaType = "application/x-git-upload-pack-advertisement")
            { _body = body; _status = status; _mediaType = mediaType; }
            /// <summary>Records the metadata request and returns the configured response unless cancelled.</summary>
            /// <param name="request">Git discovery request under test.</param>
            /// <param name="token">Cancellation token to observe before serving the response.</param>
            /// <returns>The controlled HTTP response.</returns>
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                Url = request.RequestUri.AbsoluteUri;
                RequestCount++;
                var response = new HttpResponseMessage((HttpStatusCode)_status) { Content = new StringContent(_body, Encoding.UTF8, _mediaType) };
                return Task.FromResult(response);
            }
        }

        /// <summary>Verifies that explicit GitHub ZIP directory entries allow extraction of the expected contract under the candidate root.</summary>
        [Test]
        public void ExtractCommitArchiveAcceptsGitHubDirectoryEntries()
        {
            string commit = new string('a', 40);
            string wrapper = "GeurtsGameForge_Commandments-" + commit;
            string archivePath = Path.Combine(_temporaryRoot, "documentation.zip");
            string extractionRoot = Path.Combine(_temporaryRoot, "extracted");
            Directory.CreateDirectory(extractionRoot);

            using (FileStream archiveStream = File.Create(archivePath))
            using (ZipArchive archive = new ZipArchive(archiveStream, ZipArchiveMode.Create, false))
            {
                archive.CreateEntry(wrapper + "/");
                archive.CreateEntry(wrapper + "/GeurtsTechniques/");
                ZipArchiveEntry contract = archive.CreateEntry(
                    wrapper + "/GeurtsTechniques/GeurtsCommandmentsCompanionContract.json");
                using (StreamWriter writer = new StreamWriter(contract.Open()))
                {
                    writer.Write("{}");
                }
            }

            string candidate = GitHubDocumentationTransport.ExtractCommitArchive(
                archivePath,
                extractionRoot,
                commit);

            Assert.That(candidate, Is.EqualTo(extractionRoot));
            Assert.That(
                File.ReadAllText(Path.Combine(
                    extractionRoot,
                    "GeurtsTechniques",
                    "GeurtsCommandmentsCompanionContract.json")),
                Is.EqualTo("{}"));
        }

        /// <summary>Verifies that archive traversal paths are rejected before any output can be written outside the extraction root.</summary>
        [Test]
        public void ExtractCommitArchiveRejectsTraversalBeforeWritingOutsideExtractionRoot()
        {
            string commit = new string('b', 40);
            string wrapper = "GeurtsGameForge_Commandments-" + commit;
            string archivePath = Path.Combine(_temporaryRoot, "documentation.zip");
            string extractionRoot = Path.Combine(_temporaryRoot, "extracted");
            string escapedPath = Path.Combine(_temporaryRoot, "escaped.txt");
            Directory.CreateDirectory(extractionRoot);

            using (FileStream archiveStream = File.Create(archivePath))
            using (ZipArchive archive = new ZipArchive(archiveStream, ZipArchiveMode.Create, false))
            {
                ZipArchiveEntry traversal = archive.CreateEntry(wrapper + "/../escaped.txt");
                using (StreamWriter writer = new StreamWriter(traversal.Open()))
                {
                    writer.Write("must not escape");
                }
            }

            Assert.Throws<InvalidDataException>(() =>
                GitHubDocumentationTransport.ExtractCommitArchive(
                    archivePath,
                    extractionRoot,
                    commit));
            Assert.That(File.Exists(escapedPath), Is.False);
        }
    }
}
