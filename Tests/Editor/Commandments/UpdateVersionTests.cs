// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Geurts.GameForge.God.Editor.Commandments.Tests
{
    /// <summary>Exercises version metadata, project authority and exact Git comparison through controlled sources.</summary>
    internal sealed class UpdateVersionTests
    {
        /// <summary>Verifies repository, revision and optional subfolder are preserved when building request routes.</summary>
        /// <param name="url">The selected UPM Git reference.</param>
        /// <param name="revision">The expected URL-encoded revision.</param>
        /// <param name="path">The expected manifest subfolder.</param>
        [TestCase("https://github.com/Geurtsy/com.geurts.gameforge.commandments.git", "HEAD", "")]
        [TestCase("git+https://github.com/Geurtsy/com.geurts.gameforge.commandments.git#main", "main", "")]
        [TestCase("git@github.com:Other/Fork.git?path=/Packages/docs#preview/ui", "preview%2Fui", "Packages/docs/")]
        [TestCase("ssh://git@github.com/Other/Fork.git#v0.4.0", "v0.4.0", "")]
        [TestCase("https://github.com/Other/Fork.git#aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "")]
        public void ChecksPreserveSelectedRepositoryRevisionAndPackagePath(string url, string revision, string path)
        {
            GitHubPackageSource source = GitHubPackageSource.Parse(url);
            Assert.That(source.CommitUrl, Does.EndWith("/commits/" + revision));
            Assert.That(source.VersionUrl("commit"), Does.EndWith("/commit/" + path + "package.json"));
            if (url.Contains("Other")) Assert.That(source.CommitUrl, Does.Contain("/Other/Fork/"));
        }

        /// <summary>Rejects unsupported source representations without fallback.</summary>
        /// <param name="url">The unsupported source selection.</param>
        [TestCase("git+file:///C:/fixture#main")]
        [TestCase("https://github.com.example.com/Owner/Repo.git")]
        [TestCase("https://github.com/Owner/Repo.git?path=../../private#main")]
        public void UnsupportedChecksNeverSilentlySwitchToTheOfficialSource(string url)
        {
            Assert.That(() => GitHubPackageSource.Parse(url), Throws.InstanceOf<NotSupportedException>());
        }

        /// <summary>Verifies the compact commit lookup selects the package manifest read.</summary>
        /// <returns>The asynchronous fixture check.</returns>
        [Test]
        public async Task PackageVersionIsFetchedAtResolvedCommitWithCompactMetadata()
        {
            string commit = new string('a', 40);
            var handler = new FixtureHandler(commit, "{\"name\":\"com.geurts.gameforge.god\",\"version\":\"0.5.0\"}");
            var progress = new List<UpdateProgress>();
            using (var metadata = new GitVersionMetadata(handler))
            {
                GitPackageVersion result = await metadata.ReadPackageAsync(GitVersionMetadata.OfficialPackageUrl,
                    CancellationToken.None, progress.Add);
                Assert.That(result.Commit, Is.EqualTo(commit));
                Assert.That(result.Version, Is.EqualTo("0.5.0"));
                Assert.That(handler.Urls[1], Does.Contain("/" + commit + "/package.json"));
                Assert.That(handler.Accept[0], Is.EqualTo("application/vnd.github.sha"));
                Assert.That(progress.Count, Is.EqualTo(2));
                Assert.That(progress[0].Fraction, Is.LessThan(0), "Unknown-duration steps must not invent percentages.");
            }
        }

        /// <summary>Rejects mismatched identities and incomplete package metadata.</summary>
        /// <param name="json">The invalid remote package manifest.</param>
        [TestCase("{\"name\":\"wrong.package\",\"version\":\"0.5.0\"}")]
        [TestCase("{\"name\":\"com.geurts.gameforge.god\"}")]
        public void InvalidRemotePackageVersionCannotReportCurrent(string json)
        {
            using (var metadata = new GitVersionMetadata(new FixtureHandler(new string('a', 40), json)))
                Assert.ThrowsAsync<InvalidDataException>(async () => await metadata.ReadPackageAsync(
                    GitVersionMetadata.OfficialPackageUrl, CancellationToken.None));
        }

        /// <summary>Checks that the bounded metadata response is rejected before version parsing.</summary>
        [Test]
        public void OversizedMetadataIsRejectedBeforeParsing()
        {
            using (var metadata = new GitVersionMetadata(new FixtureHandler(new string('a', DocumentationPackageConstants.MetadataLimitBytes + 1))))
                Assert.ThrowsAsync<InvalidDataException>(async () => await metadata.ReadPackageAsync(
                    GitVersionMetadata.OfficialPackageUrl, CancellationToken.None));
        }

        /// <summary>Verifies a failed check clears stale remote state and allows a new explicit observation.</summary>
        [Test]
        public void HttpFailureIsReportedAndCanBeRetried()
        {
            using (var metadata = new GitVersionMetadata(new FixtureHandler { ResponseStatus = HttpStatusCode.ServiceUnavailable }))
                Assert.ThrowsAsync<HttpRequestException>(async () => await metadata.ReadPackageAsync(
                    GitVersionMetadata.OfficialPackageUrl, CancellationToken.None));
            var status = new UpdateStatus { InstalledVersion = "0.4.0", InstalledCommit = new string('a', 40) };
            status.BeginCheck();
            status.CompleteCheck("0.5.0", new string('b', 40), true);
            status.BeginCheck();
            Assert.That(status.AvailableVersion, Is.EqualTo("Checking..."));
            Assert.That(status.RemoteCommit, Is.Null);
            status.FailCheck("Offline");
            Assert.That(status.AvailableVersion, Is.EqualTo("Unavailable"));
            Assert.That(status.InstalledVersion, Is.EqualTo("0.4.0"));
            Assert.That(status.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.UNKNOWN));
            Assert.That(status.IsChecking, Is.False);
            status.BeginCheck();
            status.CompleteCheck("0.4.0", new string('a', 40), true);
            Assert.That(status.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.CURRENT));
            Assert.That(status.Failed, Is.False);
        }

        /// <summary>Ensures equal version labels do not mask different source commits.</summary>
        [Test]
        public void SameVersionDifferentCommitStillOffersAnUpdate()
        {
            var status = new UpdateStatus { InstalledVersion = "0.5.0", InstalledCommit = new string('a', 40) };
            status.BeginCheck();
            status.CompleteCheck("0.5.0", new string('b', 40), true);
            Assert.That(status.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.UPDATE_AVAILABLE));
            status.CompleteCheck("0.5.0", new string('a', 40), false);
            Assert.That(status.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.UNKNOWN), "Local installs cannot claim Git equality.");
        }

        /// <summary>Verifies distinct explanations for changed commits and missing comparison state.</summary>
        [Test]
        public void DocumentationExplainsSameVersionRevisionChangesAndMissingRecordsSeparately()
        {
            var changed = new DocumentationCheckResult(DOCUMENTATION_AVAILABILITY.UPDATE_AVAILABLE,
                new string('b', 40), new string('a', 40), "0.11.0", "0.11.0");
            Assert.That(DocumentationUpdaterController.BuildCheckMessage(changed), Does.Contain("same version number (0.11.0)"));
            var unrecorded = new DocumentationCheckResult(DOCUMENTATION_AVAILABILITY.UPDATE_AVAILABLE,
                new string('b', 40), null, "0.11.0", "0.11.0");
            Assert.That(DocumentationUpdaterController.BuildCheckMessage(unrecorded), Does.Contain("cannot be verified"));
            Assert.That(DocumentationUpdaterController.BuildCheckMessage(unrecorded), Does.Not.Contain("different revision"));
        }

        /// <summary>Exercises local manifest limits, authority precedence and malformed authority refusal.</summary>
        [Test]
        public void InstalledDocumentationReadsOnlyItsVersionManifest()
        {
            string root = Path.Combine(Path.GetTempPath(), "GeurtsVersions-" + Guid.NewGuid().ToString("N"));
            string docs = Path.Combine(root, DocumentationPackageConstants.ManagedDocumentationDirectory);
            try
            {
                Assert.That(GitVersionMetadata.ReadInstalledDocumentationVersion(root), Is.EqualTo("Not installed"));
                Directory.CreateDirectory(docs);
                string manifest = Path.Combine(docs, GitVersionMetadata.ManifestPath);
                File.WriteAllText(manifest, "# Manifest\r\n\r\n**Version:** 0.11.0\r\n");
                Assert.That(GitVersionMetadata.ReadInstalledDocumentationVersion(root), Is.EqualTo("0.11.0"));
                File.WriteAllText(manifest, "no version");
                Assert.That(GitVersionMetadata.ReadInstalledDocumentationVersion(root), Does.StartWith("Unknown"));
                File.WriteAllText(manifest, new string('x', DocumentationPackageConstants.MetadataLimitBytes + 1));
                Assert.That(GitVersionMetadata.ReadInstalledDocumentationVersion(root), Does.Contain("too large"));
                File.WriteAllText(Path.Combine(docs, "AGENTS.md"), "**Version:** 0.68.0\r\n");
                Assert.That(GitVersionMetadata.ReadInstalledDocumentationVersion(root), Is.EqualTo("0.68.0"));
                File.WriteAllText(Path.Combine(docs, "AGENTS.md"), "Malformed authority");
                File.WriteAllText(manifest, "**Version:** 0.67.5\r\n");
                Assert.That(GitVersionMetadata.ReadInstalledDocumentationVersion(root), Does.StartWith("Unknown"));
            }
            finally { DocumentationFileOperations.DeleteDirectoryBestEffort(root); }
        }

        /// <summary>A valid authority is the sole remote version source, while malformed authority never triggers another request.</summary>
        [TestCase("**Version:** 0.68.0\n", true)] [TestCase("Malformed authority", false)]
        public async Task RemoteAuthorityMetadataHasNoMalformedFallback(string body, bool valid)
        {
            var handler = new FixtureHandler(body, "**Version:** 0.67.5\n");
            using (var metadata = new GitVersionMetadata(handler))
            {
                if (valid) Assert.That(await metadata.ReadDocumentationVersionAsync(new string('a', 40), CancellationToken.None), Is.EqualTo("0.68.0"));
                else Assert.ThrowsAsync<InvalidDataException>(async () => await metadata.ReadDocumentationVersionAsync(new string('a', 40), CancellationToken.None));
                Assert.That(handler.Urls.Count, Is.EqualTo(1));
                Assert.That(handler.Urls[0], Does.EndWith("/AGENTS.md"));
            }
        }

        /// <summary>Only an explicit not-found response permits one historical metadata request; service failures remain visible.</summary>
        [TestCase(HttpStatusCode.NotFound, true)] [TestCase(HttpStatusCode.ServiceUnavailable, false)]
        public async Task RemoteHistoricalFallbackRequiresMissingAuthority(HttpStatusCode status, bool fallback)
        {
            var handler = new FixtureHandler("not found", "**Version:** 0.67.5\n");
            handler.ResponseStatuses.Enqueue(status); handler.ResponseStatuses.Enqueue(HttpStatusCode.OK);
            using (var metadata = new GitVersionMetadata(handler))
            {
                if (fallback) Assert.That(await metadata.ReadDocumentationVersionAsync(new string('a', 40), CancellationToken.None), Is.EqualTo("0.67.5"));
                else Assert.ThrowsAsync<HttpRequestException>(async () => await metadata.ReadDocumentationVersionAsync(new string('a', 40), CancellationToken.None));
                Assert.That(handler.Urls.Count, Is.EqualTo(fallback ? 2 : 1));
                if (fallback) Assert.That(handler.Urls[1], Does.EndWith("/GeurtsTechniqueManifest.md"));
            }
        }

        /// <summary>Unknown totals do not invent fractions, while completed archives retain exact sizes.</summary>
        [Test]
        public void ArchiveMeasurementsRemainSeparateFromUpdateStagesAndResetForNewChecks()
        {
            var status = new UpdateStatus();
            var partial = UpdateProgress.ForDownload(409600, null);
            status.Report(partial);
            Assert.That(status.Download.ReceivedBytes, Is.EqualTo(409600));
            Assert.That(status.Download.TotalBytes, Is.Null);
            Assert.That(status.Download.Fraction, Is.Null);
            Assert.That(status.Download.SizeLabel, Does.Contain("400.0 KiB received · total unknown"));
            var completed = UpdateProgress.ForDownload(409661, 409661, true);
            status.Report(completed);
            status.Report(new UpdateProgress("Validating the documentation contract and required files..."));
            Assert.That(status.Progress.Fraction, Is.LessThan(0));
            Assert.That(status.Download, Is.SameAs(completed.Download));
            Assert.That(status.Download.Complete, Is.True);
            Assert.That(status.Download.SizeLabel, Is.EqualTo("Downloaded archive: 400.1 KiB / 400.1 KiB"));
            status.Failed = true; status.Message = "Validation failed."; status.Progress = null;
            Assert.That(status.Download, Is.SameAs(completed.Download), "Transfer completion never clears or overrides an update failure.");
            status.BeginCheck();
            Assert.That(status.Download, Is.Null, "A new operation cannot inherit an earlier archive size.");
            status.Report(partial); status.ClearDownload();
            Assert.That(status.Download, Is.Null);
        }

        /// <summary>Binary-unit formatting retains 64-bit byte counts and avoids locale-dependent decimal labels.</summary>
        [Test]
        public void ArchiveSizeFormattingUsesExactLongCountsAndInvariantUnits()
        {
            var old = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
                var progress = new CommandmentsDownloadProgress(2147483648, 4294967296, false);
                Assert.That(progress.ReceivedBytes, Is.EqualTo(2147483648));
                Assert.That(progress.TotalBytes, Is.EqualTo(4294967296));
                Assert.That(progress.Fraction, Is.EqualTo(.5f));
                Assert.That(progress.SizeLabel, Is.EqualTo("Downloading archive: 2048.00 MiB / 4096.00 MiB"));
                Assert.That(new CommandmentsDownloadProgress(0, null, false).Fraction, Is.Null);
                Assert.That(new CommandmentsDownloadProgress(0, 0, true).SizeLabel, Is.EqualTo("Downloaded archive: 0 B / 0 B"));
                Assert.Throws<ArgumentOutOfRangeException>(() => new CommandmentsDownloadProgress(-1, null, false));
                Assert.Throws<ArgumentOutOfRangeException>(() => new CommandmentsDownloadProgress(20, 10, false));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = old; }
        }

        /// <summary>Queues bounded metadata replies and records request routes and media types.</summary>
        private sealed class FixtureHandler : HttpMessageHandler
        {
            private readonly Queue<string> _responses;
            internal readonly List<string> Urls = new List<string>();
            internal readonly List<string> Accept = new List<string>();
            internal HttpStatusCode ResponseStatus = HttpStatusCode.OK;
            internal readonly Queue<HttpStatusCode> ResponseStatuses = new Queue<HttpStatusCode>();
            /// <summary>Seeds the controlled HTTP response sequence.</summary>
            /// <param name="responses">The successive fixture response bodies.</param>
            internal FixtureHandler(params string[] responses) { _responses = new Queue<string>(responses); }
            /// <summary>Records the request and returns the next controlled response.</summary>
            /// <param name="request">The metadata request under test.</param>
            /// <param name="cancellationToken">The requested cancellation token.</param>
            /// <returns>The generated HTTP response.</returns>
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Urls.Add(request.RequestUri.AbsoluteUri);
                Accept.Add(request.Headers.Accept.ToString());
                return Task.FromResult(new HttpResponseMessage(ResponseStatuses.Count > 0 ? ResponseStatuses.Dequeue() : ResponseStatus)
                { Content = new StringContent(_responses.Count > 0 ? _responses.Dequeue() : "") });
            }
        }
    }
}
