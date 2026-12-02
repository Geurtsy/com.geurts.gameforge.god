// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Owns bounded source metadata and exact-commit archive acquisition.</summary>
    internal interface IDocumentationTransport
    {
        /// <summary>Resolves the current official main commit.</summary>
        /// <param name="cancellationToken">Cancels the discovery request.</param>
        /// <returns>The confirmed source commit in lowercase hexadecimal.</returns>
        Task<string> ResolveHeadCommitAsync(CancellationToken cancellationToken);

        /// <summary>Reads the documentation package version from the selected commit.</summary>
        /// <param name="commit">The previously resolved source revision.</param>
        /// <param name="cancellationToken">Cancels the metadata request.</param>
        /// <returns>The version declared by the selected authority.</returns>
        Task<string> ReadVersionAsync(string commit, CancellationToken cancellationToken);

        /// <summary>Downloads and extracts one already selected content revision.</summary>
        /// <param name="commit">The exact authoritative source commit.</param>
        /// <param name="workingDirectory">The owned acquisition directory outside the project.</param>
        /// <param name="cancellationToken">Cancels the download.</param>
        /// <param name="progress">Optional transfer and extraction observations.</param>
        /// <returns>The extracted candidate before contract validation.</returns>
        Task<DocumentationDownload> DownloadCommitAsync(
            string commit,
            string workingDirectory,
            CancellationToken cancellationToken, Action<UpdateProgress> progress = null);
    }

    /// <summary>Uses the official Git discovery and pinned archive URLs with bounded reads.</summary>
    internal sealed class GitHubDocumentationTransport : IDocumentationTransport, IDocumentationSizeMetadataTransport, IDisposable
    {
        private static readonly UTF8Encoding _strictUtf8 = new UTF8Encoding(false, true);
        private static readonly byte[] _serviceDeclaration = Encoding.ASCII.GetBytes("# service=git-upload-pack");
        private static readonly byte[] _mainReference = Encoding.ASCII.GetBytes("refs/heads/" + DocumentationPackageConstants.RepositoryBranch);
        private static readonly byte[] _referenceSeparators = { (byte)' ', (byte)'\r', (byte)'\n', 0 };
        private readonly HttpClient _client;

        /// <summary>Creates the non-redirecting official source client or uses the supplied transport fixture.</summary>
        /// <param name="handler">An optional HTTP handler owned by the transport.</param>
        internal GitHubDocumentationTransport(HttpMessageHandler handler = null)
        {
            _client = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false });
            _client.Timeout = TimeSpan.FromSeconds(90);
            _client.DefaultRequestHeaders.UserAgent.ParseAdd(
                DocumentationPackageConstants.PackageName);
            _client.DefaultRequestHeaders.Accept.ParseAdd("application/x-git-upload-pack-advertisement");
            _client.DefaultRequestHeaders.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
        }

        /// <summary>Resolves main through bounded Git reference discovery without the GitHub REST API.</summary>
        public async Task<string> ResolveHeadCommitAsync(CancellationToken cancellationToken)
        {
            using (HttpRequestMessage request = new HttpRequestMessage(
                       HttpMethod.Get,
                       DocumentationPackageConstants.HeadCommitAdvertisementUrl))
            using (HttpResponseMessage response = await _client.SendAsync(
                       request,
                       HttpCompletionOption.ResponseHeadersRead,
                       cancellationToken))
            {
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentType?.MediaType != "application/x-git-upload-pack-advertisement")
                    throw new InvalidDataException("The documentation source did not return a Git reference advertisement.");
                byte[] bytes = await ReadBoundedAsync(
                    response,
                    DocumentationPackageConstants.MetadataLimitBytes,
                    cancellationToken);
                return ParseHeadCommitMetadata(bytes);
            }
        }

        /// <summary>Reads bounded authority version metadata at the resolved commit, retaining a missing-entry fallback for historical packages.</summary>
        public async Task<string> ReadVersionAsync(string commit, CancellationToken cancellationToken)
        {
            using (var metadata = new GitVersionMetadata())
            {
                return await metadata.ReadDocumentationVersionAsync(commit, cancellationToken);
            }
        }

        /// <summary>Reads only the candidate's permitted size metadata during an explicit Check action.</summary>
        public Task<CommandmentsDownloadEstimate> ReadDownloadEstimateAsync(string commit, string version, CancellationToken cancellationToken) =>
            new DocumentationSizeMetadata(_client).ReadAsync(commit, version, cancellationToken);

        /// <summary>Downloads the exact commit once, reporting measured archive bytes before safe extraction.</summary>
        /// <param name="commit">Resolved authoritative commit identity.</param>
        /// <param name="workingDirectory">Owned temporary acquisition directory outside the Unity project.</param>
        /// <param name="cancellationToken">Cancellation for acquisition and streaming.</param>
        /// <param name="progress">Optional shared stage and byte measurements; totals may be unknown.</param>
        /// <returns>The safely extracted candidate, still requiring contract validation before replacement.</returns>
        public async Task<DocumentationDownload> DownloadCommitAsync(
            string commit,
            string workingDirectory,
            CancellationToken cancellationToken, Action<UpdateProgress> progress = null)
        {
            if (string.IsNullOrWhiteSpace(commit) ||
                !Regex.IsMatch(commit, "^[0-9a-f]{40}$", RegexOptions.CultureInvariant))
            {
                throw new ArgumentException("A resolved 40-character commit identity is required.", nameof(commit));
            }

            Directory.CreateDirectory(workingDirectory);
            string archivePath = Path.Combine(workingDirectory, "documentation.zip");
            string extractionRoot = Path.Combine(workingDirectory, "extracted");
            Directory.CreateDirectory(extractionRoot);

            string archiveUrl = string.Format(
                DocumentationPackageConstants.ArchiveUrlFormat,
                Uri.EscapeDataString(commit));

            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, archiveUrl))
            using (HttpResponseMessage response = await _client.SendAsync(
                       request,
                       HttpCompletionOption.ResponseHeadersRead,
                       cancellationToken))
            {
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength.HasValue &&
                    response.Content.Headers.ContentLength.Value > DocumentationPackageConstants.ArchiveLimitBytes)
                {
                    throw new InvalidDataException("The documentation archive exceeds the download limit.");
                }

                long? length = response.Content.Headers.ContentLength;
                if (length.GetValueOrDefault() <= 0) length = null;
                long received = 0;
                progress?.Invoke(UpdateProgress.ForDownload(0, length));
                using (Stream input = await response.Content.ReadAsStreamAsync())
                using (FileStream output = new FileStream(
                           archivePath,
                           FileMode.CreateNew,
                           FileAccess.Write,
                           FileShare.None,
                           81920,
                           true))
                {
                    await CopyBoundedAsync(
                        input,
                        output,
                        DocumentationPackageConstants.ArchiveLimitBytes,
                        cancellationToken,
                        total =>
                        {
                            received = total;
                            if (length.HasValue && total > length.Value)
                            {
                                progress?.Invoke(UpdateProgress.ForDownload(received, null));
                                throw new InvalidDataException("The documentation download exceeds its declared archive size.");
                            }
                            progress?.Invoke(UpdateProgress.ForDownload(received, length));
                        });
                }
                if (length.HasValue && received != length.Value)
                    throw new InvalidDataException("The documentation download did not match its declared archive size.");
                progress?.Invoke(UpdateProgress.ForDownload(received, received, true));
            }

            progress?.Invoke(new UpdateProgress("Extracting the downloaded documentation archive..."));
            string candidateRoot = ExtractCommitArchive(archivePath, extractionRoot, commit);
            return new DocumentationDownload(workingDirectory, candidateRoot);
        }

        /// <summary>Disposes the owned HTTP client and its handler.</summary>
        public void Dispose()
        {
            _client.Dispose();
        }

        /// <summary>Validates the complete advertisement and selects exactly one nonzero main identity.</summary>
        /// <param name="bytes">The bounded UTF-8 Git packet sequence.</param>
        /// <returns>The main commit in lowercase hexadecimal.</returns>
        internal static string ParseHeadCommitMetadata(byte[] bytes)
        {
            if (bytes == null)
                throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length > DocumentationPackageConstants.MetadataLimitBytes)
                throw new InvalidDataException("The Git advertisement exceeds the metadata limit.");

            int offset = 0;
            ReadOnlySpan<byte> service = ReadGitPacket(bytes, ref offset);
            while (!service.IsEmpty && service[service.Length - 1] == '\n')
                service = service.Slice(0, service.Length - 1);
            if (!service.SequenceEqual(_serviceDeclaration) || !ReadGitPacket(bytes, ref offset).IsEmpty)
                throw new InvalidDataException("The Git advertisement has an invalid service header.");

            int commitOffset = -1;
            bool firstReference = true;
            while (true)
            {
                ReadOnlySpan<byte> packet = ReadGitPacket(bytes, ref offset);
                if (packet.IsEmpty) break;
                if (packet[packet.Length - 1] != '\n')
                    throw new InvalidDataException("The Git reference record is incomplete.");
                ReadOnlySpan<byte> record = packet.Slice(0, packet.Length - 1);
                int capabilities = record.IndexOf((byte)0);
                if (firstReference != (capabilities >= 0))
                    throw new InvalidDataException("The Git reference capabilities are misplaced.");
                firstReference = false;
                if (capabilities >= 0) record = record.Slice(0, capabilities);

                if (record.Length < 42 || record[40] != ' ')
                    throw new InvalidDataException("The Git reference record is invalid.");

                bool zeroCommit = true;
                for (int index = 0; index < 40; index++)
                {
                    int digit = HexDigit(record[index]);
                    if (digit < 0)
                        throw new InvalidDataException("The Git reference record is invalid.");
                    zeroCommit &= digit == 0;
                }

                ReadOnlySpan<byte> reference = record.Slice(41);
                if (reference.IndexOfAny(_referenceSeparators) >= 0)
                    throw new InvalidDataException("The Git reference record is invalid.");
                if (reference.SequenceEqual(_mainReference))
                {
                    if (commitOffset >= 0 || zeroCommit)
                        throw new InvalidDataException("The documentation main reference is ambiguous or invalid.");
                    commitOffset = offset - packet.Length;
                }
            }

            if (offset != bytes.Length || commitOffset < 0)
                throw new InvalidDataException("The Git advertisement has no unique main commit or contains trailing data.");

            // Normalize the selected commit after all records and the final flush have passed.
            Span<char> normalizedCommit = stackalloc char[40];
            for (int index = 0; index < normalizedCommit.Length; index++)
            {
                char digit = (char)bytes[commitOffset + index];
                normalizedCommit[index] = digit >= 'A' && digit <= 'F' ? (char)(digit + ('a' - 'A')) : digit;
            }
            return new string(normalizedCommit);
        }

        /// <summary>Advances over a strictly validated packet and returns its payload within the original response.</summary>
        /// <param name="bytes">The complete advertisement.</param>
        /// <param name="offset">The byte cursor advanced past a packet or flush.</param>
        /// <returns>The unchanged packet bytes, or an empty span for a flush marker.</returns>
        private static ReadOnlySpan<byte> ReadGitPacket(byte[] bytes, ref int offset)
        {
            if (bytes.Length - offset < 4)
                throw new InvalidDataException("The Git packet length is invalid.");
            int length = 0;
            for (int index = 0; index < 4; index++)
            {
                int digit = HexDigit(bytes[offset + index]);
                if (digit < 0)
                    throw new InvalidDataException("The Git packet length is invalid.");
                length = length * 16 + digit;
            }

            offset += 4;
            if (length == 0) return default;
            if (length < 5 || length > 65520 || length - 4 > bytes.Length - offset)
                throw new InvalidDataException("The Git packet is truncated or invalid.");

            // Capabilities and ignored refs still need the same strict UTF-8 validation.
            int payloadLength = length - 4;
            _strictUtf8.GetCharCount(bytes, offset, payloadLength);
            ReadOnlySpan<byte> packet = bytes.AsSpan(offset, payloadLength);
            offset += payloadLength;
            return packet;
        }

        /// <summary>Converts an ASCII hexadecimal digit without decoding the whole packet.</summary>
        /// <param name="value">One candidate packet or commit digit.</param>
        /// <returns>The hexadecimal value, or a negative value for any other byte.</returns>
        private static int HexDigit(byte value)
        {
            if (value >= '0' && value <= '9') return value - '0';
            if (value >= 'a' && value <= 'f') return value - 'a' + 10;
            if (value >= 'A' && value <= 'F') return value - 'A' + 10;
            return -1;
        }

        /// <summary>Reads remote metadata under the same declared and actual byte limit.</summary>
        /// <param name="response">The HTTP response with the owned content stream.</param>
        /// <param name="limit">Maximum admissible metadata bytes.</param>
        /// <param name="cancellationToken">Cancels the streaming read.</param>
        /// <returns>The complete bounded metadata body.</returns>
        internal static async Task<byte[]> ReadBoundedAsync(
            HttpResponseMessage response,
            long limit,
            CancellationToken cancellationToken)
        {
            if (response.Content.Headers.ContentLength.HasValue &&
                response.Content.Headers.ContentLength.Value > limit)
            {
                throw new InvalidDataException("The remote metadata response exceeds the allowed size.");
            }

            using (Stream input = await response.Content.ReadAsStreamAsync())
            using (MemoryStream output = new MemoryStream())
            {
                await CopyBoundedAsync(input, output, limit, cancellationToken);
                return output.ToArray();
            }
        }

        /// <summary>Copies a response stream incrementally and rejects oversized data before writing it.</summary>
        /// <param name="input">The source response stream.</param>
        /// <param name="output">The owned destination stream.</param>
        /// <param name="limit">Maximum accepted bytes.</param>
        /// <param name="cancellationToken">Cancels reads and writes.</param>
        /// <param name="progress">An optional observer of accepted cumulative bytes.</param>
        private static async Task CopyBoundedAsync(
            Stream input,
            Stream output,
            long limit,
            CancellationToken cancellationToken, Action<long> progress = null)
        {
            byte[] buffer = new byte[81920];
            long total = 0;
            while (true)
            {
                int read = await input.ReadAsync(buffer, 0, buffer.Length, cancellationToken);
                if (read == 0)
                {
                    return;
                }

                total += read;
                if (total > limit)
                {
                    throw new InvalidDataException("The remote response exceeds the allowed size.");
                }

                await output.WriteAsync(buffer, 0, read, cancellationToken);
                progress?.Invoke(total);
            }
        }

        /// <summary>Extracts regular entries under the expected commit wrapper and verifies the result.</summary>
        /// <param name="archivePath">The bounded downloaded archive.</param>
        /// <param name="extractionRoot">The owned temporary destination.</param>
        /// <param name="commit">The commit which owns the wrapper name.</param>
        /// <returns>The extracted candidate directory.</returns>
        internal static string ExtractCommitArchive(string archivePath, string extractionRoot, string commit)
        {
            string expectedWrapper = "GeurtsGameForge_Commandments-" + commit;
            long extractedBytes = 0;
            bool foundFile = false;

            using (FileStream archiveStream = File.OpenRead(archivePath))
            using (ZipArchive archive = new ZipArchive(archiveStream, ZipArchiveMode.Read, false))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string archiveName = entry.FullName.Replace('\\', '/');
                    if (string.IsNullOrWhiteSpace(archiveName))
                    {
                        continue;
                    }

                    bool isDirectory = archiveName.EndsWith("/", StringComparison.Ordinal);
                    string normalizedArchiveName = isDirectory
                        ? archiveName.TrimEnd('/')
                        : archiveName;
                    string[] segments = normalizedArchiveName.Split('/');
                    if (segments.Length < 1 ||
                        !string.Equals(segments[0], expectedWrapper, StringComparison.Ordinal))
                    {
                        throw new InvalidDataException("The archive is not the resolved documentation commit.");
                    }

                    if (IsSymbolicLink(entry))
                    {
                        throw new InvalidDataException("The documentation archive contains a symbolic link.");
                    }

                    if (segments.Length == 1)
                    {
                        if (!isDirectory)
                        {
                            throw new InvalidDataException("The archive contains a file in place of its wrapper directory.");
                        }

                        continue;
                    }

                    string relativePath = string.Join("/", segments, 1, segments.Length - 1);

                    string target = DocumentationFileOperations.GetSafeFullPath(extractionRoot, relativePath);
                    if (isDirectory)
                    {
                        Directory.CreateDirectory(target);
                        continue;
                    }

                    extractedBytes += entry.Length;
                    if (extractedBytes > DocumentationPackageConstants.ExtractedLimitBytes)
                    {
                        throw new InvalidDataException("The extracted documentation exceeds the allowed size.");
                    }

                    string parent = Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(parent))
                    {
                        Directory.CreateDirectory(parent);
                    }

                    if (File.Exists(target) || Directory.Exists(target))
                    {
                        throw new InvalidDataException("The documentation archive contains a duplicate path.");
                    }

                    using (Stream input = entry.Open())
                    using (FileStream output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        input.CopyTo(output);
                    }

                    foundFile = true;
                }
            }

            if (!foundFile)
            {
                throw new InvalidDataException("The documentation archive contains no files.");
            }

            DocumentationFileOperations.EnsureRegularTree(extractionRoot);
            return extractionRoot;
        }

        /// <summary>Identifies ZIP entries marked as Unix symbolic links.</summary>
        /// <param name="entry">The untrusted archive entry.</param>
        /// <returns>Whether the stored file type represents a link.</returns>
        private static bool IsSymbolicLink(ZipArchiveEntry entry)
        {
            const int unixFileTypeMask = 0xF000;
            const int unixSymbolicLink = 0xA000;
            int unixMode = (entry.ExternalAttributes >> 16) & unixFileTypeMask;
            return unixMode == unixSymbolicLink;
        }

    }
}
