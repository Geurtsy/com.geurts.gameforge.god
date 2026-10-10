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
    internal sealed class GitHubDocumentationTransportTests
    {
        private string _temporaryRoot;

        [SetUp]
        public void SetUp()
        {
            _temporaryRoot = Path.Combine(
                Path.GetTempPath(),
                "GeurtsDocumentationArchiveTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_temporaryRoot);
        }

        [TearDown]
        public void TearDown()
        {
            DocumentationFileOperations.DeleteDirectoryBestEffort(_temporaryRoot);
        }

        private static string Packet(string text) => (Encoding.UTF8.GetByteCount(text) + 4).ToString("x4") + text;

        private static string Advertisement(string commit) =>
            Packet("# service=git-upload-pack\n") + "0000" +
            Packet(new string('b', 40) + " HEAD\0multi_ack symref=HEAD:refs/heads/main\n") +
            Packet(commit + " refs/heads/main\n") + "0000";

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

        private sealed class ArchiveHandler : HttpMessageHandler
        {
            private readonly byte[] _archive;
            private readonly long? _length;
            internal int RequestCount;
            internal string Url;
            internal ArchiveHandler(byte[] archive, long? length) { _archive = archive; _length = length; }
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                token.ThrowIfCancellationRequested(); RequestCount++; Url = request.RequestUri.AbsoluteUri;
                var content = new ArchiveContent(_archive);
                if (_length.HasValue) content.Headers.ContentLength = _length.Value;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
            }
        }

        private sealed class ArchiveContent : HttpContent
        {
            private readonly byte[] _archive;
            internal ArchiveContent(byte[] archive) { _archive = archive; }
            protected override bool TryComputeLength(out long length) { length = 0; return false; }
            protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new MemoryStream(_archive, false));
            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context) => stream.WriteAsync(_archive, 0, _archive.Length);
        }

        private sealed class FixtureHandler : HttpMessageHandler
        {
            private readonly string _body;
            private readonly int _status;
            private readonly string _mediaType;
            internal string Url { get; private set; }
            internal int RequestCount { get; private set; }
            internal FixtureHandler(string body, int status = 200, string mediaType = "application/x-git-upload-pack-advertisement")
            { _body = body; _status = status; _mediaType = mediaType; }
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                Url = request.RequestUri.AbsoluteUri;
                RequestCount++;
                var response = new HttpResponseMessage((HttpStatusCode)_status) { Content = new StringContent(_body, Encoding.UTF8, _mediaType) };
                return Task.FromResult(response);
            }
        }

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
