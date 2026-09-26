// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Loads local data immediately; online refresh occurs only on window opening or explicit user action.</summary>
    public sealed class CatalogueService
    {
        public const string RemoteUrl = "https://raw.githubusercontent.com/Geurtsy/GeurtsGameForge_Documentation/main/GeurtsTechniques/GeurtsBrickCatalogue.json";
        public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        public static string LocalPath => Path.Combine(ProjectRoot, "GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsBrickCatalogue.json");
        private static string CachePath => Path.Combine(ProjectRoot, "Library/GeurtsGameForge/catalogue.json");
        private readonly string _cachePath, _localPath;
        private readonly Func<string, CancellationToken, Task<string>> _readText;
        public BrickCatalogue Catalogue { get; private set; } = new BrickCatalogue { schemaVersion = 1 };
        public string Message { get; private set; } = "No catalogue loaded.";
        public bool Busy { get; private set; }
        public bool Failed { get; private set; }
        internal bool Cancelled { get; private set; }
        internal long CompletedUtcTicks { get; private set; }
        public event Action Changed;

        /// <summary>Creates a catalogue reader; explicit paths/transport support isolated failure testing.</summary>
        public CatalogueService(string cachePath = null, string localPath = null, Func<string, CancellationToken, Task<string>> readText = null)
        { _cachePath = cachePath ?? CachePath; _localPath = localPath ?? LocalPath; _readText = readText ?? ReadText; }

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
        public async Task Refresh(CancellationToken cancellation = default)
        {
            if (Busy) return;
            Busy = true; Failed = Cancelled = false; Message = "Contacting the authoritative Geurts Game Forge Documentation catalogue…"; Changed?.Invoke();
            try
            {
                string json = await _readText(RemoteUrl, cancellation);
                Message = "Validating the downloaded package catalogue…"; Changed?.Invoke();
                var candidate = BrickCatalogue.Parse(json);
                Message = "Saving the verified catalogue for offline use…"; Changed?.Invoke();
                Directory.CreateDirectory(Path.GetDirectoryName(_cachePath));
                File.WriteAllText(_cachePath, json);
                Catalogue = candidate;
                Message = "Catalogue refreshed at " + DateTime.Now.ToShortTimeString() + ".";
            }
            catch (OperationCanceledException) { Cancelled = true; Message = "Catalogue refresh cancelled. Previous catalogue retained."; }
            catch (Exception error) { Failed = true; Message = "Catalogue unavailable: " + error.Message + " Previous local data is retained; update availability is unknown until a check succeeds."; }
            finally { Busy = false; CompletedUtcTicks = DateTime.UtcNow.Ticks; Changed?.Invoke(); }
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

        internal static async Task<string> ReadText(string url, CancellationToken cancellation)
            => await ReadMetadata(url, cancellation, "application/vnd.github+json");

        internal static async Task<string> ReadMetadata(string url, CancellationToken cancellation, string accept)
        {
            using (var request = new UnityWebRequest(url, "GET"))
            {
                request.downloadHandler = new LimitedDownload();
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

        private sealed class LimitedDownload : DownloadHandlerScript
        {
            private readonly MemoryStream _data = new MemoryStream();
            internal string Text => System.Text.Encoding.UTF8.GetString(_data.ToArray());
            internal LimitedDownload() : base(new byte[8192]) { }
            protected override bool ReceiveData(byte[] data, int length)
            {
                if (data == null || _data.Length + length > 262144) return false;
                _data.Write(data, 0, length); return true;
            }
            public override void Dispose() { _data.Dispose(); base.Dispose(); }
        }
    }
}
