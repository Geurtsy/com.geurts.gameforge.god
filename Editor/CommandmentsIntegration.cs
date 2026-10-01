// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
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
        /// <summary>Version of this public Editor API, independent of the content contract.</summary>
        public const string ApiVersion = "1.0.0";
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
        /// <summary>Exact local entry path, computed without reading project content.</summary>
        public static string LocalEntryPath => Path.Combine(CatalogueService.ProjectRoot, DocumentationPackageConstants.ManagedDocumentationDirectory, "AI_READ_FIRST.md");
        /// <summary>Shared state changes; callers must unsubscribe when their host closes.</summary>
        public static event Action Changed { add { DocumentationIntegration.Changed += value; } remove { DocumentationIntegration.Changed -= value; } }
        /// <summary>Pauses or resumes new work while retaining content and consent. Enabling starts no work.</summary>
        /// <param name="enabled">Requested module preference.</param>
        public static void SetModuleEnabled(bool enabled) => DocumentationIntegration.SetModuleEnabled(enabled);
        /// <summary>Explicit metadata-only check; never downloads an archive or writes project content.</summary>
        /// <returns>The shared check operation, whose outcome is also available in status.</returns>
        public static Task CheckForUpdatesAsync() => DocumentationIntegration.CheckForUpdatesAsync();
        /// <summary>Shows the one cancel-default four-target confirmation before any acquisition.</summary>
        public static void UpdateCommandments() => DocumentationIntegration.UpdateDocumentation();
        /// <summary>Compatibility spelling for the same confirmed action.</summary>
        public static void UpdateDocumentation() => UpdateCommandments();
        /// <summary>Uses explicit saved schema-3 consent only during a deliberate opted-in host opening.
        /// Never call from startup/restoration. Closing the host or withdrawing consent stops pending replacement.</summary>
        /// <param name="stillAuthorized">Live check for the explained four-target consent and open host.</param>
        /// <returns>The bounded shared check/update operation; no retry loop.</returns>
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
        /// Start with AI_READ_FIRST.md, then its manifest and selected files. This never reads game-design content.</summary>
        /// <param name="relativePath">Safe archive-relative file path within the local Commandments folder.</param>
        /// <returns>The file's text. Missing, linked, unsafe or oversized paths throw an actionable exception.</returns>
        public static string ReadLocalDocument(string relativePath)
        {
            return ReadLocalDocumentAt(CatalogueService.ProjectRoot, relativePath);
        }
        internal static string ReadLocalDocumentAt(string project, string relativePath)
        {
            string managed = DocumentationPackageConstants.ManagedDocumentationDirectory;
            string root = DocumentationFileOperations.GetSafeFullPath(project, managed);
            string file = DocumentationFileOperations.GetSafeFullPath(root, relativePath);
            DocumentationFileOperations.EnsureManagedTargetIsRegular(project, managed + "/" + relativePath, false);
            using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (input.Length > 4 * 1024 * 1024) throw new InvalidDataException("The selected local Commandments file exceeds 4 MiB.");
                using (var reader = new StreamReader(input, new UTF8Encoding(false, true), true)) return reader.ReadToEnd();
            }
        }
    }

    /// <summary>Supported Editor setup helpers, separate from the four-target content-update permission.</summary>
    public static class CommandmentsSetupIntegration
    {
        /// <summary>Whether a conflict, disabled module or missing prerequisite blocks setup.</summary>
        public static bool IsBusy => !CommandmentsIntegration.ModuleEnabled || BuildForgeIntegration.IsBusy;
        /// <summary>Reads the approved installed Git ignore payload without writing.</summary>
        /// <param name="projectRoot">Absolute selected Unity root.</param>
        /// <returns>Validated payload bytes.</returns>
        public static byte[] LoadGitIgnore(string projectRoot) => BuildForgeIntegration.LoadGitIgnore(projectRoot);
        /// <summary>Renders the installed Codex guide without writing.</summary>
        /// <param name="projectRoot">Absolute selected Unity root.</param>
        /// <returns>Validated payload bytes.</returns>
        public static byte[] LoadCodexGuide(string projectRoot) => BuildForgeIntegration.LoadCodexGuide(projectRoot);
        /// <summary>Checks only the selected guide and its installed template.</summary>
        /// <param name="projectRoot">Absolute selected Unity root.</param>
        /// <param name="target">Explicitly selected guide file.</param>
        /// <returns>Whether its bytes match the template.</returns>
        public static bool IsCodexGuideInstalled(string projectRoot, string target) => BuildForgeIntegration.IsCodexGuideInstalled(projectRoot, target);
        /// <summary>Checks the approved Git ignore text without mutation.</summary>
        /// <param name="projectRoot">Absolute selected Unity root.</param>
        /// <returns>Whether the approved payload is installed.</returns>
        public static bool IsGitIgnoreInstalled(string projectRoot) => BuildForgeIntegration.IsGitIgnoreInstalled(projectRoot);
        /// <summary>Installs only a separately selected guide after its own cancel-default confirmation.</summary>
        /// <param name="projectRoot">Absolute selected Unity root.</param>
        /// <param name="target">Explicitly selected guide file.</param>
        /// <returns>True on verified installation, false on cancellation.</returns>
        public static bool InstallCodexGuide(string projectRoot, string target) => BuildForgeIntegration.InstallCodexGuide(projectRoot, target);
        /// <summary>Creates a missing Git ignore after confirmation; existing differing content is preserved.</summary>
        /// <param name="projectRoot">Absolute selected Unity root.</param>
        /// <returns>True on verified creation/reuse, false on cancellation or preserved differing content.</returns>
        public static bool InstallGitIgnore(string projectRoot) => BuildForgeIntegration.InstallGitIgnore(projectRoot);
    }
}
