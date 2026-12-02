// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using UnityEditor;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Connects existing God callers to God's single public Commandments Editor service.</summary>
    [InitializeOnLoad]
    internal static class DocumentationBridge
    {
        private const string Assembly = ", Geurts.GameForge.God.Editor";
        private const string SetupName = "Geurts.GameForge.God.Editor.CommandmentsSetupIntegration" + Assembly;
        private const string ContentName = "Geurts.GameForge.God.Editor.CommandmentsIntegration" + Assembly;
        private const string CanonicalContentName = "Geurts.GameForge.God.Editor.CommandmentsIntegration" + Assembly;
        internal const string CompanionMenuPath = "Tools/Geurts Game Forge/Commandments Companion";
        internal const string PreviousCompanionMenuPath = "Tools/Geurts Game Forge/Documentation Companion";
        internal const string LegacyMenuPath = "Tools/Geurts Game Forge/Documentation";
        internal const string MissingMessage = "The God Commandments Editor service is unavailable. Reinstall the verified God release, then explicitly update Commandments before Build Forge setup.";
        internal const string UpgradeMessage = "Update God to a compatible release to use its Commandments Editor service.";
        private static readonly Type _setupType = typeof(CommandmentsSetupIntegration);
        private static readonly Type _contentType = typeof(CommandmentsIntegration);
        internal static Func<string, Type> ResolveTypeForTests;
        internal static Func<string, bool> ExecuteMenuItemForTests;
        private static Type SetupType => ResolveTypeForTests != null ? ResolveTypeForTests(SetupName) : _setupType;
        private static Type ContentType => ResolveTypeForTests != null ? ResolveTypeForTests(ContentName) : _contentType;

        internal static bool IsInstalled => SetupType != null;
        internal static bool SupportsContentActions => ContentType != null;
        internal static bool SupportsModuleToggle => ContentType?.GetMethod("SetModuleEnabled", BindingFlags.Public | BindingFlags.Static) != null &&
            ContentType.GetProperty("ModuleEnabled", BindingFlags.Public | BindingFlags.Static) != null;
        internal static bool ModuleEnabled => Read(ContentType, "ModuleEnabled", true);
        internal static string ModuleToggleUnavailableReason => Read<string>(ContentType, "ModuleToggleUnavailableReason", null);
        /// <summary>Forwards a module preference change to the active Commandments content owner.</summary>
        /// <param name="enabled">Whether to enable the module.</param>
        internal static void SetModuleEnabled(bool enabled) => Invoke(ContentType, "SetModuleEnabled", enabled);
        internal static bool SupportsAutomaticUpdates => false;
        /// <summary>Reads the owned service directly during dashboard polling.</summary>
        internal static bool IsBusy => ResolveTypeForTests == null ? CommandmentsIntegration.IsBusy :
            SupportsContentActions && Read(ContentType, "IsBusy", false);
        internal static bool BlocksPackageOperations => SupportsContentActions ? IsBusy : IsInstalled && Read(SetupType, "IsBusy", false);
        internal static bool IsSetupBlocked => !IsInstalled || !ModuleEnabled || Read(SetupType, "IsBusy", false);
        internal static string StatusMessage => !IsInstalled ? MissingMessage : !SupportsContentActions ? UpgradeMessage :
            Read(ContentType, "StatusMessage", "Check for documentation updates to retrieve its current source status.");
        internal static string InstalledContentVersion => Read(ContentType, "InstalledVersion", "Unknown");
        internal static string AvailableContentVersion => Read(ContentType, "AvailableVersion", "Not checked");
        internal static string ContentAvailability => Read(ContentType, "Availability", "Unknown");
        /// <summary>Reads the current outcome for dashboard status and severity.</summary>
        internal static bool ContentFailed => ResolveTypeForTests == null ? CommandmentsIntegration.Failed :
            Read(ContentType, "Failed", false);
        /// <summary>Reads the current measured progress when the operation supplies a total.</summary>
        internal static float? ContentProgress => ResolveTypeForTests == null ? CommandmentsIntegration.Progress :
            Read<float?>(ContentType, "Progress", null);
        /// <summary>Reads the current immutable transfer snapshot without reflection in the dashboard.</summary>
        internal static CommandmentsDownloadProgress ContentDownload => ResolveTypeForTests == null ? CommandmentsIntegration.DownloadProgress :
            Read<CommandmentsDownloadProgress>(ContentType, "DownloadProgress", null);
        internal static string ContentActionUnavailableReason => !IsInstalled ? MissingMessage :
            !SupportsContentActions ? UpgradeMessage : PackageOperations.instance.Busy ? "Wait for the package operation to finish." :
            BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy ? "Wait for Build Forge setup to finish." :
            Read<string>(ContentType, "ActionUnavailableReason", null);

        internal static event Action Changed
        {
            add { ContentType?.GetEvent("Changed", BindingFlags.Public | BindingFlags.Static)?.AddEventHandler(null, value); }
            remove { ContentType?.GetEvent("Changed", BindingFlags.Public | BindingFlags.Static)?.RemoveEventHandler(null, value); }
        }

        /// <summary>Checks content update availability through the compatible Commandments owner.</summary>
        /// <returns>The asynchronous metadata check.</returns>
        internal static Task CheckContentForUpdatesAsync()
        {
            EnsureContent();
            return (Task)Invoke(ContentType, "CheckForUpdatesAsync");
        }

        /// <summary>Invokes the Commandments owner&apos;s confirmed content update entry point.</summary>
        internal static void UpdateContent()
        {
            EnsureContent();
            Invoke(ContentType, "UpdateDocumentation");
        }

        /// <summary>Rejects legacy automatic content update requests before any work begins.</summary>
        /// <param name="stillAuthorized">The legacy caller&apos;s proposed authorization callback.</param>
        /// <returns>This API always throws before returning a task.</returns>
        internal static Task UpdateContentAutomaticallyAsync(Func<bool> stillAuthorized)
        {
            throw new InvalidOperationException(CommandmentsIntegration.AutomaticUpdateUnavailableReason);
        }

        /// <summary>Opens the installed content tool, a supported historical menu route or God when the content tool is absent.</summary>
        internal static void OpenDocumentation()
        {
            if (!IsInstalled) { BrickManagerWindow.Open(); return; }
            if (SupportsContentActions) Invoke(ContentType, "OpenWindow");
            else
            {
                Func<string, bool> executeMenu = ExecuteMenuItemForTests ?? EditorApplication.ExecuteMenuItem;
                if (!executeMenu(CompanionMenuPath) && !executeMenu(PreviousCompanionMenuPath) && !executeMenu(LegacyMenuPath))
                    throw new InvalidOperationException("The Commandments Companion window is unavailable. Update Game Forge God.");
            }
        }

        /// <summary>Loads the Codex guide template through the compatible setup owner.</summary>
        /// <param name="projectRoot">The Unity project whose documentation is read.</param>
        /// <returns>The template bytes.</returns>
        internal static byte[] LoadCodexGuide(string projectRoot) => (byte[])InvokeSetup("LoadCodexGuide", projectRoot);
        /// <summary>Tests the current Git ignore against the setup owner&apos;s approved template.</summary>
        /// <param name="projectRoot">The Unity project to inspect.</param>
        /// <returns>Whether its Git ignore is installed.</returns>
        internal static bool IsGitIgnoreInstalled(string projectRoot) => (bool)InvokeSetup("IsGitIgnoreInstalled", projectRoot);
        /// <summary>Installs the approved Git ignore through the compatible setup owner.</summary>
        /// <param name="projectRoot">The Unity project to update.</param>
        /// <returns>Whether the setup owner reports success.</returns>
        internal static bool InstallGitIgnore(string projectRoot) => (bool)InvokeSetup("InstallGitIgnore", projectRoot);
        /// <summary>Checks for the approved Codex guide at the supplied destination.</summary>
        /// <param name="projectRoot">The Unity project owning the template.</param>
        /// <param name="target">The guide location to inspect.</param>
        /// <returns>Whether the expected guide is installed there.</returns>
        internal static bool IsCodexGuideInstalled(string projectRoot, string target) => (bool)InvokeSetup("IsCodexGuideInstalled", projectRoot, target);
        /// <summary>Invokes installation of the approved guide at the selected destination.</summary>
        /// <param name="projectRoot">The Unity project owning the template.</param>
        /// <param name="target">The chosen guide destination.</param>
        /// <returns>Whether the setup owner reports success.</returns>
        internal static bool InstallCodexGuide(string projectRoot, string target) => (bool)InvokeSetup("InstallCodexGuide", projectRoot, target);

        /// <summary>Checks module availability before forwarding a selected setup call.</summary>
        /// <param name="method">The public setup method to invoke.</param>
        /// <param name="arguments">The caller-supplied setup arguments.</param>
        /// <returns>The setup owner&apos;s result.</returns>
        private static object InvokeSetup(string method, params object[] arguments)
        {
            if (!IsInstalled) throw new InvalidOperationException(MissingMessage);
            if (!ModuleEnabled) throw new InvalidOperationException("Enable the Commandments module before using its setup tools.");
            return Invoke(SetupType, method, arguments);
        }

        /// <summary>Rejects content actions when the installed owner, supported protocol or current operation state cannot accept them.</summary>
        private static void EnsureContent()
        {
            if (!IsInstalled) throw new InvalidOperationException(MissingMessage);
            if (!SupportsContentActions) throw new InvalidOperationException(UpgradeMessage);
            if (ContentActionUnavailableReason != null) throw new InvalidOperationException(ContentActionUnavailableReason);
        }

        /// <summary>Reads a compatible static property, using the caller&apos;s fallback if the member is missing.</summary>
        /// <param name="type">The optional owner type.</param>
        /// <param name="property">The public static property name.</param>
        /// <param name="fallback">The value used for an absent property.</param>
        /// <typeparam name="T">The expected property type.</typeparam>
        /// <returns>The current property value or fallback.</returns>
        private static T Read<T>(Type type, string property, T fallback)
        {
            var member = type?.GetProperty(property, BindingFlags.Public | BindingFlags.Static);
            return member == null ? fallback : (T)member.GetValue(null);
        }

        /// <summary>Calls a compatible public static member and propagates the original owner exception.</summary>
        /// <param name="type">The compatible owner type.</param>
        /// <param name="method">The public static method name.</param>
        /// <param name="arguments">The arguments to pass.</param>
        /// <returns>The result returned by the owner.</returns>
        private static object Invoke(Type type, string method, params object[] arguments)
        {
            var member = type.GetMethod(method, BindingFlags.Public | BindingFlags.Static);
            if (member == null) throw new InvalidOperationException(UpgradeMessage);
            try { return member.Invoke(null, arguments); }
            catch (TargetInvocationException error) when (error.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(error.InnerException).Throw();
                throw;
            }
        }
    }
}
