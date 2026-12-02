// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using Geurts.GameForge.God.Editor.Commandments;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Supported Editor-only Commandments service for God, Angels, BigBang and custom tools.
    /// Reading status or subscribing starts no work. All actions share God's single guarded controller.</summary>
    public static class CommandmentsIntegration
    {
        private const int MaximumLocalDocumentBytes = 4 * 1024 * 1024;

        /// <summary>Version of this public Editor API, independent of the content contract.</summary>
        public const string ApiVersion = "1.3.0";
        /// <summary>Oldest local content containing the integrated setup contracts.</summary>
        public const string MinimumContentVersion = "0.45.0";
        /// <summary>Exact managed local content directory; package integrations must never fall back to the old name.</summary>
        public const string ManagedContentDirectory = DocumentationPackageConstants.ManagedDocumentationDirectory;
        /// <summary>Exact package that owns the service; the compatibility adapter is never required.</summary>
        public const string OwnerPackageId = "com.geurts.gameforge.god";
        /// <summary>Reports active content work only; package work has its existing God owner.</summary>
        public static bool IsBusy => DocumentationIntegration.IsBusy || CommandmentsHost.LegacyBusy;
        /// <summary>Reads the retained per-project module preference.</summary>
        public static bool ModuleEnabled => DocumentationIntegration.ModuleEnabled;
        /// <summary>Explains why the module cannot switch during conflicting work.</summary>
        public static string ModuleToggleUnavailableReason => DocumentationIntegration.ModuleToggleUnavailableReason;
        /// <summary>Last shared operation status, or an actionable transition explanation.</summary>
        public static string StatusMessage => CommandmentsHost.LegacyOwnerPresent ? CommandmentsHost.TransitionMessage : DocumentationIntegration.StatusMessage;
        /// <summary>Last observed local version; never an integrity claim.</summary>
        public static string InstalledVersion => DocumentationIntegration.InstalledVersion;
        /// <summary>Last explicitly checked remote version; unknown until checked.</summary>
        public static string AvailableVersion => DocumentationIntegration.AvailableVersion;
        /// <summary>Written current, available or unknown comparison state.</summary>
        public static string Availability => DocumentationIntegration.Availability;
        /// <summary>Whether the last content operation failed.</summary>
        public static bool Failed => DocumentationIntegration.Failed;
        /// <summary>Actual conflict or dependency explanation, or null when an action may start.</summary>
        public static string ActionUnavailableReason => DocumentationIntegration.ActionUnavailableReason;
        /// <summary>Measured fraction, or null when the underlying operation supplies no total.</summary>
        public static float? Progress => DocumentationIntegration.Progress;
        /// <summary>Measured archive bytes from the latest content operation, or null before acquisition.
        /// Retained through validation and its outcome; checking or starting another update clears it.
        /// Reading this snapshot starts no network or filesystem work.</summary>
        public static CommandmentsDownloadProgress DownloadProgress => DocumentationUpdaterController.Status.Download;
        /// <summary>Exact local entry path, computed without reading project content.</summary>
        public static string LocalEntryPath => Path.Combine(CatalogueService.ProjectRoot, DocumentationPackageConstants.ManagedDocumentationDirectory,
            CommandmentsPackageRegistry.GetEntryPath(CatalogueService.ProjectRoot) == CommandmentsPackageRegistry.EntryPath ? CommandmentsPackageRegistry.EntryPath : "AI_READ_FIRST.md");
        /// <summary>Shared state changes; callers must unsubscribe when their host closes.</summary>
        public static event Action Changed { add { DocumentationIntegration.Changed += value; } remove { DocumentationIntegration.Changed -= value; } }
        /// <summary>Pauses or resumes new work while retaining content and consent. Enabling starts no work.</summary>
        /// <param name="enabled">Requested module preference.</param>
        public static void SetModuleEnabled(bool enabled) => DocumentationIntegration.SetModuleEnabled(enabled);
        /// <summary>Explicit metadata-only check; never downloads an archive or writes project content.</summary>
        /// <returns>The shared check operation, whose outcome is also available in status.</returns>
        public static Task CheckForUpdatesAsync() => DocumentationIntegration.CheckForUpdatesAsync();
        /// <summary>Shows the one cancel-default confirmation including portable root routing before any acquisition.</summary>
        public static void UpdateCommandments() => DocumentationIntegration.UpdateDocumentation();
        /// <summary>Compatibility spelling for the same confirmed action.</summary>
        public static void UpdateDocumentation() => UpdateCommandments();
        /// <summary>Explains why retained automatic update APIs are unavailable.</summary>
        internal const string AutomaticUpdateUnavailableReason = "Automatic updates are unavailable. Choose Update or Update All and accept its confirmation. Saved consent cannot authorize package or Commandments replacement.";

        /// <summary>Refuses automatic updates before callbacks, network requests or project access.</summary>
        /// <param name="stillAuthorized">Retained compatibility argument; never invoked.</param>
        /// <returns>Never returns; automatic replacement is unavailable.</returns>
        public static Task UpdateCommandmentsAutomaticallyAsync(Func<bool> stillAuthorized) => DocumentationIntegration.UpdateCommandmentsAutomaticallyAsync(stillAuthorized);
        /// <summary>Opens God's Commandments view offline.</summary>
        public static void OpenWindow() => DocumentationIntegration.OpenWindow();
        /// <summary>Creates a hidden view without checks or updates; the host owns its destruction.</summary>
        /// <param name="navigate">Optional navigation callback for other God tools.</param>
        /// <returns>An independent hidden Editor window.</returns>
        public static EditorWindow CreateEmbeddedWindow(Action<string> navigate) => DocumentationIntegration.CreateEmbeddedWindow(navigate);
        /// <summary>Registers a host operation conflict without adding a second service owner.</summary>
        /// <param name="unavailableReason">Returns a useful reason during conflicting work, otherwise null.</param>
        /// <returns>A token to dispose at host teardown.</returns>
        public static IDisposable RegisterOperationGuard(Func<string> unavailableReason) => DocumentationIntegration.RegisterOperationGuard(unavailableReason);
        /// <summary>Explicitly reads one UTF-8 local Commandments file, without networking or writes.
        /// Start with AGENTS.md and its selected files; older copies retain their legacy entry. This never reads game-design content.</summary>
        /// <param name="relativePath">Safe archive-relative file path within the local Commandments folder.</param>
        /// <returns>The file's text. Missing, linked, unsafe or oversized paths throw an actionable exception.</returns>
        public static string ReadLocalDocument(string relativePath)
        {
            return ReadLocalDocumentAt(CatalogueService.ProjectRoot, relativePath);
        }
        /// <summary>Reads exact bytes from one bounded regular local Commandments file. Starts no network work.</summary>
        /// <param name="relativePath">Safe path relative to the managed Commandments directory.</param>
        /// <returns>A caller-owned byte array preserving encoding, BOM and newlines.</returns>
        public static byte[] ReadLocalBytes(string relativePath) => ReadLocalBytesAt(CatalogueService.ProjectRoot, relativePath);
        /// <summary>Reads one exact local Commandments file from an explicitly selected project root; no other project content is read.</summary>
        /// <param name="projectRoot">The absolute path to the selected Unity project.</param>
        /// <param name="relativePath">The path relative to the managed Commandments directory.</param>
        /// <returns>A caller-owned byte array containing the exact on-disk content.</returns>
        public static byte[] ReadLocalBytes(string projectRoot, string relativePath) => ReadLocalBytesAt(projectRoot, relativePath);
        /// <summary>Reads an exact bounded snapshot of an explicitly selected local Commandments file.</summary>
        /// <param name="project">The Unity project containing the managed Commandments directory.</param>
        /// <param name="relativePath">The path relative to that directory.</param>
        /// <returns>Fresh bytes from the validated file, in their original order.</returns>
        internal static byte[] ReadLocalBytesAt(string project, string relativePath)
        {
            string file = ResolveLocalReadPath(project, relativePath);
            using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            long length = input.Length;
            if (length > MaximumLocalDocumentBytes)
                throw new InvalidDataException("The selected local Commandments file exceeds 4 MiB.");

            // Fill the returned array directly and reject a short or extended read.
            var bytes = new byte[(int)length];
            int offset = 0;
            while (offset < bytes.Length)
            {
                int count = input.Read(bytes, offset, bytes.Length - offset);
                if (count == 0)
                    throw new EndOfStreamException("The selected local Commandments file became shorter during the read.");
                offset += count;
            }
            if (input.ReadByte() != -1)
                throw new IOException("The selected local Commandments file grew during the read.");
            return bytes;
        }
        /// <summary>Explicitly validates local foundation content. Call from an action or scoped refresh, never from repaint.
        /// This does not inspect AI routes, project guides, scenes or game design, and starts no network work.</summary>
        /// <returns>Separate local readiness, content version and an actionable reason.</returns>
        public static CommandmentsReadiness InspectLocalFoundation() => InspectLocalFoundationAt(CatalogueService.ProjectRoot);
        /// <summary>Checks a selected project’s local setup foundation without remote access or mutation.</summary>
        /// <param name="project">The selected Unity project root.</param>
        /// <returns>Local readiness, detected version and an actionable reason.</returns>
        internal static CommandmentsReadiness InspectLocalFoundationAt(string project)
        {
            try
            {
                string managed = DocumentationPackageConstants.ManagedDocumentationDirectory;
                DocumentationFileOperations.EnsureManagedTargetIsRegular(project, managed, true);
                string root = DocumentationFileOperations.GetSafeFullPath(project, managed);
                var contract = DocumentationContractReader.LoadAndValidate(root);
                if (new Version(contract.PackageVersion) < new Version(MinimumContentVersion))
                    return new CommandmentsReadiness(false, contract.PackageVersion, "Update local Commandments to " + MinimumContentVersion + " or newer through God.");
                ValidateFoundationContract(project, contract.PackageVersion);
                return new CommandmentsReadiness(true, contract.PackageVersion, "Compatible local Commandments validated. Remote availability is checked separately.");
            }
            catch (Exception error) { return new CommandmentsReadiness(false, null, "Local Commandments are unavailable or incompatible: " + error.Message + " Open Commandments in God to acquire or repair them."); }
        }
        /// <summary>Deserializes the local setup contract for compatibility and ownership checks.</summary>
        [Serializable] private sealed class SetupContract
        {
            public string schemaVersion = null, packageVersion = null, minimumGodVersion = null, minimumEditorApiVersion = null, bootstrapProfile = null, bootstrapOwner = null, projectToolsOwner = null, consoleOwner = null, confirmationDefault = null, compatibilityOwner = null, minimumCompatibilityVersion = null;
            public int setupContributionVersion = 0;
            public bool commandmentsRequiredForEditorMutation = false, commandmentsRuntimeDependency = false;
            public string[] statuses = null;
        }
        /// <summary>Verifies the setup contract, installed prerequisites and registered project layout before reporting readiness.</summary>
        /// <param name="project">The selected Unity project root.</param>
        /// <param name="packageVersion">The version validated from the installed Commandments contract.</param>
        private static void ValidateFoundationContract(string project, string packageVersion)
        {
            foreach (string entry in new[] { CommandmentsPackageRegistry.GetEntryPath(project), "GeurtsTechniques/GeurtsForgeSetupTechnique.md" })
                if (string.IsNullOrWhiteSpace(ReadLocalDocumentAt(project, entry))) throw new InvalidDataException("Required foundation entry is empty: " + entry);
            var contract = UnityEngine.JsonUtility.FromJson<SetupContract>(ReadLocalDocumentAt(project, "GeurtsTechniques/GeurtsForgeSetupContract.json"));
            if (contract == null || contract.schemaVersion != "1.0.0" || contract.packageVersion != packageVersion || contract.setupContributionVersion != 1 ||
                contract.bootstrapProfile != "bootstrap" || contract.bootstrapOwner != "god-bootstrap" || contract.projectToolsOwner != "com.geurts.gameforge.angels" || contract.consoleOwner != "com.geurts.gameforge.diagnostics" ||
                contract.confirmationDefault != "cancel" || !contract.commandmentsRequiredForEditorMutation || contract.commandmentsRuntimeDependency ||
                !System.Version.TryParse(contract.minimumGodVersion, out var god) || !System.Version.TryParse(UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(CommandmentsIntegration).Assembly)?.version, out var installed) || god > installed ||
                !System.Version.TryParse(contract.minimumEditorApiVersion, out var api) || api > new System.Version(ApiVersion) || api.Major != 1 ||
                contract.statuses == null || !contract.statuses.SequenceEqual(new[] { "unknown", "available", "in-progress", "ready", "needs-action", "blocked", "disabled", "failed", "not-applicable" }))
                throw new InvalidDataException("The local setup contract is incompatible with this God release. Update God and Commandments as a compatible cohort.");
            if (new Version(packageVersion) >= new Version("0.68.0"))
            {
                var compatibility = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(Geurts.GameForge.Compatibility.Editor.CompatibilityPreflight).Assembly);
                if (contract.compatibilityOwner != "com.geurts.gameforge.compatibility" ||
                    !Version.TryParse(contract.minimumCompatibilityVersion, out var minimumCompatibility) ||
                    minimumCompatibility < new Version("0.1.0") || compatibility == null ||
                    !Version.TryParse(compatibility.version, out var installedCompatibility) || installedCompatibility < minimumCompatibility)
                    throw new InvalidDataException("The local setup contract requires the published independent Compatibility prerequisite. Install its compatible release explicitly before using this God cohort.");
            }
            ForgeProjectLayout.Read(project, false);
        }

        /// <summary>Decodes a bounded regular local Commandments file using its retained text encoding rules.</summary>
        /// <param name="project">The Unity project containing the managed Commandments directory.</param>
        /// <param name="relativePath">The path relative to that directory.</param>
        /// <returns>The decoded document text.</returns>
        internal static string ReadLocalDocumentAt(string project, string relativePath)
        {
            string file = ResolveLocalReadPath(project, relativePath);
            using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (input.Length > MaximumLocalDocumentBytes)
                throw new InvalidDataException("The selected local Commandments file exceeds 4 MiB.");
            using var reader = new StreamReader(input, new UTF8Encoding(false, true), true);
            return reader.ReadToEnd();
        }

        /// <summary>Resolves a contained Commandments file and rejects linked or mismatched managed targets.</summary>
        /// <param name="project">The Unity project containing the managed Commandments directory.</param>
        /// <param name="relativePath">The file path relative to that directory.</param>
        /// <returns>The validated absolute path to open.</returns>
        private static string ResolveLocalReadPath(string project, string relativePath)
        {
            string managed = DocumentationPackageConstants.ManagedDocumentationDirectory;
            string root = DocumentationFileOperations.GetSafeFullPath(project, managed);
            string file = DocumentationFileOperations.GetSafeFullPath(root, relativePath);
            DocumentationFileOperations.EnsureManagedTargetIsRegular(project, managed + "/" + relativePath, false);
            return file;
        }
    }

    /// <summary>Immutable archive-transfer measurements, independent of installation success or local content integrity.</summary>
    /// <remarks>A missing total uses activity rather than a percentage. Complete means the download ended,
    /// not that extraction, validation or all confirmed installation targets succeeded.</remarks>
    public sealed class CommandmentsDownloadProgress
    {
        /// <summary>Actual compressed archive bytes received in the current transfer.</summary>
        public long ReceivedBytes { get; }
        /// <summary>Positive response length, or the exact received length after transfer completion; otherwise null.</summary>
        public long? TotalBytes { get; }
        /// <summary>Whether the archive transfer has reached its end; subsequent update stages remain separate.</summary>
        public bool Complete { get; }
        /// <summary>Measured transfer fraction, or null when the total is unavailable.</summary>
        public float? Fraction => TotalBytes.GetValueOrDefault() > 0 ? (float)((double)ReceivedBytes / TotalBytes.Value) : (float?)null;
        /// <summary>Readable binary-unit archive sizes suitable for wrapped status presentation.</summary>
        public string SizeLabel => (Complete ? "Downloaded archive: " : "Downloading archive: ") + FormatSize(ReceivedBytes) +
            (TotalBytes.HasValue ? " / " + FormatSize(TotalBytes.Value) : " received · total unknown");

        /// <summary>Captures validated transfer bytes and settles the final total when the archive ends.</summary>
        /// <param name="received">The measured compressed bytes received.</param>
        /// <param name="total">The optional server-reported length.</param>
        /// <param name="complete">Whether the archive transfer has finished.</param>
        internal CommandmentsDownloadProgress(long received, long? total, bool complete)
        {
            if (received < 0 || total < 0 || (total.HasValue && received > total.Value))
                throw new ArgumentOutOfRangeException(nameof(received), "Archive byte measurements must be nonnegative and bounded by the total.");
            ReceivedBytes = received;
            TotalBytes = complete ? received : total.GetValueOrDefault() > 0 ? total : null;
            Complete = complete;
        }

        /// <summary>Formats a byte count with invariant binary units for the status view.</summary>
        /// <param name="bytes">The nonnegative byte count to display.</param>
        /// <returns>The size and its display unit.</returns>
        /// <summary>Formats measured and estimated byte values with consistent binary units.</summary>
        internal static string FormatSize(long bytes) => bytes >= 1048576
            ? (bytes / 1048576d).ToString("0.00", CultureInfo.InvariantCulture) + " MiB"
            : bytes >= 1024 ? (bytes / 1024d).ToString("0.0", CultureInfo.InvariantCulture) + " KiB"
            : bytes.ToString(CultureInfo.InvariantCulture) + " B";
    }

    /// <summary>Immutable result of an explicit local check, independent of remote metadata or module preference.</summary>
    public sealed class CommandmentsReadiness
    {
        public bool Ready { get; }
        public string Version { get; }
        public string Reason { get; }
        /// <summary>Creates a local foundation assessment.</summary>
        public CommandmentsReadiness(bool ready, string version, string reason) { Ready = ready; Version = version; Reason = reason; }
    }

    /// <summary>Supported Editor setup helpers, separate from the confirmed-target content-update permission.</summary>
    public static class CommandmentsSetupIntegration
    {
        private static IForgeProjectTools Owner => ForgeSetupRegistry.FindOwner<IForgeProjectTools>("com.geurts.gameforge.angels") ??
            throw new InvalidOperationException("Project tools now belong to Angels. Install Angels and open its owning workflow; God does not require it for bootstrap.");

        /// <summary>Whether a conflict, disabled module or missing prerequisite blocks setup.</summary>
        public static bool IsBusy => ForgeSetupRegistry.FindOwner<IForgeProjectTools>("com.geurts.gameforge.angels") is not IForgeProjectTools owner || owner.Busy || ForgeEditorOperations.UnavailableReason != null;
        /// <summary>Reads the approved installed Git ignore payload without writing.</summary>
        /// <param name="projectRoot">Absolute selected Unity root.</param>
        /// <returns>Validated payload bytes.</returns>
        public static byte[] LoadGitIgnore(string projectRoot) => Owner.LoadGitIgnore(projectRoot);
        /// <summary>Renders the installed Codex guide without writing.</summary>
        /// <param name="projectRoot">Absolute selected Unity root.</param>
        /// <returns>Validated payload bytes.</returns>
        public static byte[] LoadCodexGuide(string projectRoot) => Owner.LoadCodexGuide(projectRoot);
        /// <summary>Checks only the selected guide and its installed template.</summary>
        /// <param name="projectRoot">Absolute selected Unity root.</param>
        /// <param name="target">Explicitly selected guide file.</param>
        /// <returns>Whether its bytes match the template.</returns>
        public static bool IsCodexGuideInstalled(string projectRoot, string target) => Owner.IsCodexGuideInstalled(projectRoot, target);
        /// <summary>Checks the approved Git ignore text without mutation.</summary>
        /// <param name="projectRoot">Absolute selected Unity root.</param>
        /// <returns>Whether the approved payload is installed.</returns>
        public static bool IsGitIgnoreInstalled(string projectRoot) => Owner.IsGitIgnoreInstalled(projectRoot);
        /// <summary>Installs only a separately selected guide after its own cancel-default confirmation.</summary>
        /// <param name="projectRoot">Absolute selected Unity root.</param>
        /// <param name="target">Explicitly selected guide file.</param>
        /// <returns>True on verified installation, false on cancellation.</returns>
        public static bool InstallCodexGuide(string projectRoot, string target) => Owner.InstallCodexGuide(projectRoot, target);
        /// <summary>Creates a missing Git ignore after confirmation; existing differing content is preserved.</summary>
        /// <param name="projectRoot">Absolute selected Unity root.</param>
        /// <returns>True on verified creation/reuse, false on cancellation or preserved differing content.</returns>
        public static bool InstallGitIgnore(string projectRoot) => Owner.InstallGitIgnore(projectRoot);
    }
}
