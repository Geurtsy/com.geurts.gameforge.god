// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Optional public Editor integration that reuses the companion's single documentation update lifecycle.</summary>
    internal static class DocumentationIntegration
    {
        private static readonly List<Func<string>> _operationGuards = new List<Func<string>>();
        internal static string ExternalOperationUnavailableReason
        {
            get
            {
                string owned = CommandmentsHost.UnavailableReason;
                if (owned != null) return owned;
                foreach (var guard in _operationGuards)
                {
                    string reason = guard();
                    if (!string.IsNullOrEmpty(reason)) return reason;
                }
                return null;
            }
        }
        /// <summary>Whether the companion is checking or changing documentation, its package, or required tools.</summary>
        public static bool IsBusy => DocumentationUpdaterController.IsBusy;
        /// <summary>Whether this project's Commandments module may start checks, content updates or setup actions.</summary>
        public static bool ModuleEnabled => DocumentationModule.Enabled;
        /// <summary>Reason the module preference cannot change until current work finishes.</summary>
        public static string ModuleToggleUnavailableReason => IsBusy || CommandmentsHost.EditorBusy ?
            "Wait for Commandments and Unity operations to finish and exit Play Mode before changing the module." : ExternalOperationUnavailableReason;
        /// <summary>Pauses or resumes this project's Commandments tools without uninstalling or deleting content.</summary>
        /// <param name="enabled">Whether new Commandments work is allowed. Enabling does not start a check.</param>
        public static void SetModuleEnabled(bool enabled)
        {
            if (enabled == ModuleEnabled) return;
            string reason = ModuleToggleUnavailableReason;
            if (reason != null) throw new InvalidOperationException(reason);
            DocumentationModule.SetEnabled(enabled);
        }
        /// <summary>Current documentation action outcome or progress description.</summary>
        public static string StatusMessage => !ModuleEnabled ? "Commandments module is off; package and installed guidance are retained." : DocumentationUpdaterController.StatusMessage;
        /// <summary>Last observed installed content version; Unknown is not an integrity assertion.</summary>
        public static string InstalledVersion => DocumentationUpdaterController.Status.InstalledVersion;
        /// <summary>Version returned by the last content check, or an explicit unknown/unavailable label.</summary>
        public static string AvailableVersion => DocumentationUpdaterController.Status.AvailableVersion;
        /// <summary>Current, UpdateAvailable or Unknown, based on the recorded successful commit and remote metadata.</summary>
        public static string Availability => DocumentationUpdaterController.Availability.ToString();
        /// <summary>Whether the last content operation failed.</summary>
        public static bool Failed => DocumentationUpdaterController.Status.Failed;
        /// <summary>Actionable explanation while a content operation cannot start, otherwise null.</summary>
        public static string ActionUnavailableReason => !ModuleEnabled ? "Enable the Commandments module to check or update its content." : ExternalOperationUnavailableReason ?? (IsBusy ? "Wait for the Commandments operation to finish." :
            !DocumentationDependencies.RequiredToolsAvailable ? "Install the required Odin Inspector and Quantum Console tools first." :
            EditorUtility.scriptCompilationFailed ? "Fix Unity script errors before updating documentation." :
            CommandmentsHost.EditorBusy ? "Exit Play Mode and wait for Unity compilation or asset imports to finish." : null);
        /// <summary>Measured progress from zero to one, or null when the total is unknown.</summary>
        public static float? Progress => DocumentationUpdaterController.Status.Progress != null &&
            DocumentationUpdaterController.Status.Progress.Fraction >= 0 ? DocumentationUpdaterController.Status.Progress.Fraction : (float?)null;

        /// <summary>Raised for content, package and required-tool state changes. Callers must unsubscribe when closed.</summary>
        public static event Action Changed
        {
            add { DocumentationUpdaterController.Changed += value; PackageOperations.Changed += value; CommandmentsHost.Changed += value; DocumentationModule.Changed += value; }
            remove { DocumentationUpdaterController.Changed -= value; PackageOperations.Changed -= value; CommandmentsHost.Changed -= value; DocumentationModule.Changed -= value; }
        }

        /// <summary>Checks content metadata through the existing controller without opening another window or replacing files.</summary>
        /// <returns>A task that completes after the check reports its outcome.</returns>
        public static Task CheckForUpdatesAsync()
        {
            string reason = ActionUnavailableReason;
            if (reason != null) throw new InvalidOperationException(reason);
            return DocumentationUpdaterController.CheckForUpdatesAsync(false);
        }

        /// <summary>Shows the existing cancel-default confirmation; acquisition and replacement require acceptance.</summary>
        public static void UpdateDocumentation() => DocumentationUpdaterController.ConfirmAndUpdate();

        /// <summary>Checks and updates content for a host with explicit saved consent covering all four managed targets.
        /// The host must explain overwrite/no-backup behavior when enabling its opt-in, default it off, and pass a live consent check.
        /// Ordinary companion startup and manual Update never use this entry point.</summary>
        /// <param name="stillAuthorized">True only while the opted-in host remains open and its saved setting is enabled.</param>
        /// <returns>The completed check/update; failures remain visible in the shared status.</returns>
        public static Task UpdateDocumentationAutomaticallyAsync(Func<bool> stillAuthorized)
        {
            if (stillAuthorized == null) throw new ArgumentNullException(nameof(stillAuthorized));
            throw new InvalidOperationException("Documentation schema-2 automatic consent cannot update Commandments. Update God and explicitly renew automatic-update consent.");
        }

        /// <summary>Updates Commandments only for a host with explicit consent for the schema-3 targets.</summary>
        /// <param name="stillAuthorized">Live consent for the new target set.</param>
        /// <returns>The existing bounded update operation.</returns>
        public static Task UpdateCommandmentsAutomaticallyAsync(Func<bool> stillAuthorized)
        {
            if (stillAuthorized == null) throw new ArgumentNullException(nameof(stillAuthorized));
            return DocumentationUpdaterController.UpdateAutomaticallyAsync(stillAuthorized);
        }

        /// <summary>Opens the existing companion window without introducing another updater.</summary>
        public static void OpenWindow() => CommandmentsWindow.ShowWindow();

        /// <summary>Creates an owned, hidden full dashboard for God. Opening it starts no checks; update actions remain explicit.</summary>
        /// <param name="navigate">Host navigation for another installed brick; null retains standalone setup navigation.</param>
        /// <returns>An unshown Editor window owned and disposed by the host. Existing standalone windows are unaffected.</returns>
        public static EditorWindow CreateEmbeddedWindow(Action<string> navigate)
        {
            var window = UnityEngine.ScriptableObject.CreateInstance<CommandmentsWindow>();
            window.EmbeddedInGod = true;
            window.EmbeddedNavigation = navigate;
            return window;
        }

        /// <summary>Registers an optional host operation guard without a dependency on that host package.</summary>
        /// <param name="unavailableReason">Returns an actionable reason while a conflicting operation is active, otherwise null.</param>
        /// <returns>A token that the host must dispose when its integration is unloaded.</returns>
        public static IDisposable RegisterOperationGuard(Func<string> unavailableReason)
        {
            if (unavailableReason == null) throw new ArgumentNullException(nameof(unavailableReason));
            _operationGuards.Add(unavailableReason);
            return new OperationGuard(unavailableReason);
        }

        private sealed class OperationGuard : IDisposable
        {
            private Func<string> _guard;
            internal OperationGuard(Func<string> guard) { _guard = guard; }
            /// <summary>Removes this optional host's operation guard.</summary>
            public void Dispose()
            {
                if (_guard == null) return;
                _operationGuards.Remove(_guard);
                _guard = null;
            }
        }
    }
}
