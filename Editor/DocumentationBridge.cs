// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using UnityEditor;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Uses only the optional companion's public Editor API; God has no compile-time or package dependency on it.</summary>
    [InitializeOnLoad]
    internal static class DocumentationBridge
    {
        private const string Assembly = ", Geurts.GameForge.Documentation.Editor";
        private const string SetupName = "Geurts.GameForge.Documentation.BuildForgeIntegration" + Assembly;
        private const string ContentName = "Geurts.GameForge.Documentation.DocumentationIntegration" + Assembly;
        private const string CanonicalContentName = "Geurts.GameForge.Commandments.CommandmentsIntegration" + Assembly;
        internal const string CompanionMenuPath = "Tools/Geurts Game Forge/Commandments Companion";
        internal const string PreviousCompanionMenuPath = "Tools/Geurts Game Forge/Documentation Companion";
        internal const string LegacyMenuPath = "Tools/Geurts Game Forge/Documentation";
        internal const string MissingMessage = "Install the Commandments Companion package in Game Forge God, then use Update Geurts Game Forge Commandments to install the project guidance before Build Forge setup.";
        internal const string UpgradeMessage = "Update the Commandments Companion package to 0.9.0 or later to check and update documentation here. You can also open its Commandments Companion window.";
        private static readonly Type _setupType = Type.GetType(SetupName, false);
        private static readonly Type _contentType = Type.GetType(CanonicalContentName, false) ?? Type.GetType(ContentName, false);
        private static readonly IDisposable _operationGuard;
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
        internal static void SetModuleEnabled(bool enabled) => Invoke(ContentType, "SetModuleEnabled", enabled);
        internal static bool SupportsAutomaticUpdates => ContentType?.GetMethod("UpdateCommandmentsAutomaticallyAsync", BindingFlags.Public | BindingFlags.Static) != null;
        internal static bool IsBusy => SupportsContentActions && Read(ContentType, "IsBusy", false);
        internal static bool BlocksPackageOperations => SupportsContentActions ? IsBusy : IsInstalled && Read(SetupType, "IsBusy", false);
        internal static bool IsSetupBlocked => !IsInstalled || !ModuleEnabled || Read(SetupType, "IsBusy", false);
        internal static string StatusMessage => !IsInstalled ? MissingMessage : !SupportsContentActions ? UpgradeMessage :
            Read(ContentType, "StatusMessage", "Check for documentation updates to retrieve its current source status.");
        internal static string InstalledContentVersion => Read(ContentType, "InstalledVersion", "Unknown");
        internal static string AvailableContentVersion => Read(ContentType, "AvailableVersion", "Not checked");
        internal static string ContentAvailability => Read(ContentType, "Availability", "Unknown");
        internal static bool ContentFailed => Read(ContentType, "Failed", false);
        internal static float? ContentProgress => Read<float?>(ContentType, "Progress", null);
        internal static string ContentActionUnavailableReason => !IsInstalled ? MissingMessage :
            !SupportsContentActions ? UpgradeMessage : PackageOperations.instance.Busy ? "Wait for the package operation to finish." :
            BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy ? "Wait for Build Forge setup to finish." :
            Read<string>(ContentType, "ActionUnavailableReason", null);

        internal static event Action Changed
        {
            add { ContentType?.GetEvent("Changed", BindingFlags.Public | BindingFlags.Static)?.AddEventHandler(null, value); }
            remove { ContentType?.GetEvent("Changed", BindingFlags.Public | BindingFlags.Static)?.RemoveEventHandler(null, value); }
        }

        static DocumentationBridge()
        {
            if (_contentType?.GetMethod("RegisterOperationGuard", BindingFlags.Public | BindingFlags.Static) == null) return;
            _operationGuard = (IDisposable)Invoke(_contentType, "RegisterOperationGuard", (Func<string>)(() =>
                PackageOperations.instance.Busy ? "Wait for the Game Forge God package operation to finish." :
                BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy ? "Wait for Build Forge setup to finish." : null));
            AssemblyReloadEvents.beforeAssemblyReload += () => _operationGuard.Dispose();
        }

        internal static Task CheckContentForUpdatesAsync()
        {
            EnsureContent();
            return (Task)Invoke(ContentType, "CheckForUpdatesAsync");
        }

        internal static void UpdateContent()
        {
            EnsureContent();
            Invoke(ContentType, "UpdateDocumentation");
        }

        internal static Task UpdateContentAutomaticallyAsync(Func<bool> stillAuthorized)
        {
            if (!ModuleEnabled) return Task.CompletedTask;
            EnsureContent();
            if (!SupportsAutomaticUpdates) throw new InvalidOperationException("Update the Commandments Companion package to 0.14.0 or later and renew target-specific consent to enable automatic content updates.");
            return (Task)Invoke(ContentType, "UpdateCommandmentsAutomaticallyAsync", stillAuthorized);
        }

        internal static void OpenDocumentation()
        {
            if (!IsInstalled) { BrickManagerWindow.Open(); return; }
            if (SupportsContentActions) Invoke(ContentType, "OpenWindow");
            else
            {
                Func<string, bool> executeMenu = ExecuteMenuItemForTests ?? EditorApplication.ExecuteMenuItem;
                if (!executeMenu(CompanionMenuPath) && !executeMenu(PreviousCompanionMenuPath) && !executeMenu(LegacyMenuPath))
                    throw new InvalidOperationException("The Commandments Companion window is unavailable. Update the Commandments Companion package in Game Forge God.");
            }
        }

        internal static byte[] LoadCodexGuide(string projectRoot) => (byte[])InvokeSetup("LoadCodexGuide", projectRoot);
        internal static bool IsGitIgnoreInstalled(string projectRoot) => (bool)InvokeSetup("IsGitIgnoreInstalled", projectRoot);
        internal static bool InstallGitIgnore(string projectRoot) => (bool)InvokeSetup("InstallGitIgnore", projectRoot);
        internal static bool IsCodexGuideInstalled(string projectRoot, string target) => (bool)InvokeSetup("IsCodexGuideInstalled", projectRoot, target);
        internal static bool InstallCodexGuide(string projectRoot, string target) => (bool)InvokeSetup("InstallCodexGuide", projectRoot, target);

        private static object InvokeSetup(string method, params object[] arguments)
        {
            if (!IsInstalled) throw new InvalidOperationException(MissingMessage);
            if (!ModuleEnabled) throw new InvalidOperationException("Enable the Commandments Companion module before using its setup tools.");
            return Invoke(SetupType, method, arguments);
        }

        private static void EnsureContent()
        {
            if (!IsInstalled) throw new InvalidOperationException(MissingMessage);
            if (!SupportsContentActions) throw new InvalidOperationException(UpgradeMessage);
            if (ContentActionUnavailableReason != null) throw new InvalidOperationException(ContentActionUnavailableReason);
        }

        private static T Read<T>(Type type, string property, T fallback)
        {
            var member = type?.GetProperty(property, BindingFlags.Public | BindingFlags.Static);
            return member == null ? fallback : (T)member.GetValue(null);
        }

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
