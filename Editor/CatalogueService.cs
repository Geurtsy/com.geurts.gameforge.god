// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Loads local data immediately; online refresh requires explicit action or an opted-in menu opening.</summary>
    public sealed class CatalogueService
    {
        public const string RemoteUrl = "https://raw.githubusercontent.com/Geurtsy/GeurtsGameForge_Commandments/main/GeurtsTechniques/GeurtsBrickCatalogue.json";
        public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        public static string LocalPath => Path.Combine(ProjectRoot, "GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsBrickCatalogue.json");
        private static string CachePath => Path.Combine(ProjectRoot, "Library/GeurtsGameForge/catalogue.json");
        private readonly string _cachePath, _localPath;
        private readonly Func<string, CancellationToken, Task<string>> _readText;
        public BrickCatalogue Catalogue { get; private set; } = new BrickCatalogue { schemaVersion = 1 };
        public string Message { get; private set; } = "No catalogue loaded.";
        public bool Busy { get; private set; }
        /// <summary>Measured fraction of the current download, or null for stages without a known total.</summary>
        public float? Progress { get; private set; }
        public bool Failed { get; private set; }
        internal bool Cancelled { get; private set; }
        internal long CompletedUtcTicks { get; private set; }
        internal TimeSpan RefreshTimeoutForTests = TimeSpan.FromSeconds(30);
        public event Action Changed;

        /// <summary>Creates a catalogue reader with optional isolated paths and transport.</summary>
        /// <param name="cachePath">Path where a validated catalogue is cached.</param>
        /// <param name="localPath">Installed catalogue path used when the cache is unavailable.</param>
        /// <param name="readText">Optional cancellable transport for isolated callers.</param>
        public CatalogueService(string cachePath = null, string localPath = null, Func<string, CancellationToken, Task<string>> readText = null)
        { _cachePath = cachePath ?? CachePath; _localPath = localPath ?? LocalPath; _readText = readText ?? ((url, token) => ReadMetadata(url, token, "application/vnd.github+json", value => Progress = value)); }

        /// <summary>Reads cache or installed documentation with no network access.</summary>
        public void LoadLocal()
        {
            foreach (string path in new[] { _cachePath, _localPath })
            {
                if (!File.Exists(path)) continue;
                try { Catalogue = BrickCatalogue.Parse(File.ReadAllText(path)); Failed = false; Message = "Local catalogue loaded. Online availability has not been checked."; return; }
                catch (Exception error) { Failed = true; Message = "Local catalogue could not be read: " + error.Message; }
            }
            if (!Failed) Message = "No local catalogue yet. Installed packages are still shown. Refresh to contact the documentation catalogue.";
        }

        /// <summary>Refreshes the authoritative catalogue while retaining the last useful data on any failure.</summary>
        /// <param name="cancellation">Caller-owned request cancellation token.</param>
        /// <returns>A task completing after the catalogue status records success, cancellation or failure.</returns>
        public async Task Refresh(CancellationToken cancellation = default)
        {
            if (Busy) return;
            Progress = null; Busy = true; Failed = Cancelled = false;
            using var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            try
            {
                Message = "Contacting the authoritative Geurts Game Forge Commandments catalogue…"; Changed?.Invoke();
                var download = _readText(RemoteUrl, requestCancellation.Token);
                await AwaitMetadata(download, RefreshTimeoutForTests, cancellation);
                string json = await download;
                cancellation.ThrowIfCancellationRequested();
                Progress = null; Message = "Validating the downloaded package catalogue…"; Changed?.Invoke();
                var candidate = BrickCatalogue.Parse(json);
                cancellation.ThrowIfCancellationRequested();
                Message = "Saving the verified catalogue for offline use…"; Changed?.Invoke();
                Directory.CreateDirectory(Path.GetDirectoryName(_cachePath));
                File.WriteAllText(_cachePath, json);
                Catalogue = candidate; Progress = 1;
                Message = "Catalogue refreshed at " + DateTime.Now.ToShortTimeString() + ".";
            }
            catch (OperationCanceledException) { Progress = null; Cancelled = true; Message = "Catalogue refresh cancelled. Previous catalogue retained."; }
            catch (Exception error) { Progress = null; Failed = true; Message = "Catalogue unavailable: " + error.Message + " Previous local data is retained; update availability is unknown until a check succeeds."; }
            finally
            {
                try { requestCancellation.Cancel(); }
                finally { Busy = false; CompletedUtcTicks = DateTime.UtcNow.Ticks; Changed?.Invoke(); }
            }
        }

        /// <summary>Bounds a metadata task even when its transport ignores cancellation, observing any later failure.</summary>
        /// <param name="operation">The already-started metadata task.</param>
        /// <param name="timeout">Maximum elapsed time allowed for this task.</param>
        /// <param name="cancellation">Current request cancellation, independent of the deadline.</param>
        /// <returns>A completed task only after the operation succeeds within its request lifetime.</returns>
        internal static async Task AwaitMetadata(Task operation, TimeSpan timeout, CancellationToken cancellation)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            Task elapsed = Task.Delay(timeout, deadline.Token);
            if (await Task.WhenAny(operation, elapsed) != operation)
            {
                // A late task has no authority to publish a result; still observe its eventual exception.
                _ = operation.ContinueWith(completed => { _ = completed.Exception; }, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                cancellation.ThrowIfCancellationRequested();
                throw new TimeoutException("The metadata request exceeded its time limit. Retry when the source is reachable.");
            }
            deadline.Cancel();
            await operation;
            cancellation.ThrowIfCancellationRequested();
        }

        /// <summary>Loads an explicit validation catalogue into this reader only; normal loading and refresh keep their standard sources.</summary>
        /// <param name="path">Local data-only catalogue used by an isolated validation caller.</param>
        public void LoadDevelopment(string path)
        {
            Catalogue = BrickCatalogue.Parse(File.ReadAllText(path));
            Message = "Local validation catalogue: " + path + ". Test packages are not public releases.";
            Failed = false;
            Changed?.Invoke();
        }

        /// <summary>Reads bounded GitHub JSON metadata through the shared downloader.</summary>
        /// <param name="url">Metadata request URL.</param>
        /// <param name="cancellation">Caller-owned request cancellation token.</param>
        /// <returns>A task returning the decoded response body.</returns>
        internal static async Task<string> ReadText(string url, CancellationToken cancellation)
            => await ReadMetadata(url, cancellation, "application/vnd.github+json");

        /// <summary>Reads bounded metadata for the supplied response media type.</summary>
        /// <param name="url">Metadata request URL.</param>
        /// <param name="cancellation">Caller-owned request cancellation token.</param>
        /// <param name="accept">Accepted response media type.</param>
        /// <returns>A task returning the decoded response body.</returns>
        internal static Task<string> ReadMetadata(string url, CancellationToken cancellation, string accept)
            => ReadMetadata(url, cancellation, accept, null);

        /// <summary>Downloads bounded metadata and optionally reports measured progress.</summary>
        /// <param name="url">Metadata request URL.</param>
        /// <param name="cancellation">Caller-owned request cancellation token.</param>
        /// <param name="accept">Accepted response media type.</param>
        /// <param name="progress">Optional callback receiving a fraction or null when the total is unknown.</param>
        /// <returns>A task returning the decoded body, or faulting when the transport fails.</returns>
        internal static async Task<string> ReadMetadata(string url, CancellationToken cancellation, string accept, Action<float?> progress)
        {
            using (var request = new UnityWebRequest(url, "GET"))
            {
                request.downloadHandler = new LimitedDownload(progress);
                request.timeout = 20;
                request.SetRequestHeader("Accept", accept);
                request.SetRequestHeader("Cache-Control", "no-cache");
                request.SetRequestHeader("User-Agent", "Geurts-Game-Forge-God");
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    if (cancellation.IsCancellationRequested) { request.Abort(); cancellation.ThrowIfCancellationRequested(); }
                    await Task.Delay(25, cancellation);
                }
                if (request.result != UnityWebRequest.Result.Success) throw new IOException(request.error + " (" + request.responseCode + "). Check connectivity and source access, then Retry.");
                return ((LimitedDownload)request.downloadHandler).Text;
            }
        }

        /// <summary>Accumulates a bounded UnityWebRequest response and reports measured progress.</summary>
        internal sealed class LimitedDownload : DownloadHandlerScript
        {
            private readonly MemoryStream _data = new MemoryStream();

            /// <summary>Decodes only received bytes directly from the owned buffer.</summary>
            internal string Text
            {
                get
                {
                    if (!_data.TryGetBuffer(out ArraySegment<byte> received))
                        throw new InvalidOperationException("The metadata response buffer is unavailable.");
                    return System.Text.Encoding.UTF8.GetString(received.Array, received.Offset, received.Count);
                }
            }
            private readonly Action<float?> _progress;
            private ulong _expected;
            /// <summary>Allocates the reusable Unity transfer buffer for this request.</summary>
            /// <param name="progress">Optional callback receiving the measured download fraction.</param>
            internal LimitedDownload(Action<float?> progress = null) : base(new byte[8192]) { _progress = progress; }
            /// <summary>Records the advertised response size and refreshes progress.</summary>
            /// <param name="contentLength">Advertised byte count, or zero when unavailable.</param>
            protected override void ReceiveContentLengthHeader(ulong contentLength)
            { _expected = contentLength; PublishProgress(); }
            /// <summary>Reports a measured fraction only when the total is usable.</summary>
            private void PublishProgress() => _progress?.Invoke(_expected > 0 && (ulong)_data.Length <= _expected
                ? (float)_data.Length / _expected : (float?)null);
            /// <summary>Appends the valid portion of the current transfer chunk within the response limit.</summary>
            /// <param name="data">Unity transfer buffer.</param>
            /// <param name="length">Number of new bytes in that buffer.</param>
            /// <returns>True when the chunk was accepted.</returns>
            protected override bool ReceiveData(byte[] data, int length)
            {
                if (data == null || _data.Length + length > 262144) return false;
                _data.Write(data, 0, length); PublishProgress(); return true;
            }
            /// <summary>Disposes the owned stream and releases Unity's download handler.</summary>
            public override void Dispose() { _data.Dispose(); base.Dispose(); }
        }
    }
}
