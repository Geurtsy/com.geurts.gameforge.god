// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Coordinates the one content owner with existing God and Unity operations.</summary>
    [InitializeOnLoad]
    internal static class CommandmentsHost
    {
        internal const string TransitionMessage = "Commandments tools are now included in God. Update the installed Companion to compatibility adapter 0.15.0 or newer, or remove it through Unity Package Manager after migrating any custom Editor references. Content updates are paused until this transition is complete; existing files and consent are retained.";
        private static readonly HashSet<string> _imports = new HashSet<string>();
        private static readonly Type _legacy = Type.GetType("Geurts.GameForge.Documentation.DocumentationIntegration, Geurts.GameForge.Documentation.Editor", false);
        private static readonly IDisposable _legacyGuard;
        internal static Func<Type> LegacyForTests;
        internal static event Action Changed;
        internal static bool Importing => _imports.Count != 0;
        internal static bool EditorBusy => EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer || Importing;
        internal static bool LegacyOwnerPresent => IsLegacyOwner(LegacyForTests != null ? LegacyForTests() : _legacy);
        internal static bool LegacyBusy
        {
            get
            {
                Type type = LegacyForTests != null ? LegacyForTests() : _legacy;
                return IsLegacyOwner(type) && type.GetProperty("IsBusy", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is bool busy && busy;
            }
        }
        /// <summary>Identifies a companion type that still owns operations under the legacy protocol.</summary>
        /// <param name="type">The discovered companion type, if present.</param>
        /// <returns>Whether the type is present without passive adapter protocol version one.</returns>
        internal static bool IsLegacyOwner(Type type) => type != null &&
            !(type.GetProperty("AdapterProtocolVersion", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is int version && version == 1);
        internal static string UnavailableReason => LegacyOwnerPresent ? TransitionMessage :
            PackageOperations.instance.Busy ? "Wait for the Game Forge God package operation to finish." :
            BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy ? "Wait for Build Forge setup to finish." : null;

        /// <summary>Coordinates operation guards and package import events during the transition from the legacy companion.</summary>
        static CommandmentsHost()
        {
            // Older supported Companions honor this guard from every content/setup action.
            // New God blocks too: never race two implementations during the transition.
            if (IsLegacyOwner(_legacy))
            {
                var register = _legacy.GetMethod("RegisterOperationGuard", BindingFlags.Public | BindingFlags.Static);
                if (register != null) _legacyGuard = (IDisposable)register.Invoke(null, new object[] { (Func<string>)(() => TransitionMessage) });
            }
            AssetDatabase.importPackageStarted += Started;
            AssetDatabase.importPackageCompleted += Finished;
            AssetDatabase.importPackageCancelled += Finished;
            AssetDatabase.importPackageFailed += Failed;
            AssemblyReloadEvents.beforeAssemblyReload += Dispose;
        }
        /// <summary>Records an active package import and notifies Commandments clients.</summary>
        /// <param name="name">The package import name reported by Unity.</param>
        private static void Started(string name) { _imports.Add(name); Changed?.Invoke(); }
        /// <summary>Removes a completed or cancelled import and notifies Commandments clients.</summary>
        /// <param name="name">The package import name reported by Unity.</param>
        private static void Finished(string name) { _imports.Remove(name); Changed?.Invoke(); }
        /// <summary>Clears the import guard when Unity reports a failed import.</summary>
        /// <param name="name">The failed package import name.</param>
        /// <param name="error">The error message supplied by Unity.</param>
        private static void Failed(string name, string error) => Finished(name);
        /// <summary>Releases the legacy operation guard and unregisters package import event handlers.</summary>
        private static void Dispose()
        {
            _legacyGuard?.Dispose();
            AssetDatabase.importPackageStarted -= Started;
            AssetDatabase.importPackageCompleted -= Finished;
            AssetDatabase.importPackageCancelled -= Finished;
            AssetDatabase.importPackageFailed -= Failed;
        }
    }
}
