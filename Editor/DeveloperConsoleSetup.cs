// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using QFSW.QC;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Compatibility route for previous God console callers. Diagnostics owns the only installer.</summary>
    public static class DeveloperConsoleSetup
    {
        internal static bool Busy => ForgeSetupRegistry.FindOwner<IForgeConsoleSetup>("com.geurts.gameforge.diagnostics")?.Busy == true;
        /// <summary>Legacy installed-code extension point, invoked only by explicit Diagnostics setup.</summary>
        public static event Func<QuantumConsole, bool> ConfigureConsole;
        /// <summary>Opens Diagnostics console setup for SCN_BigBang. It never changes the active scene.</summary>
        public static void AddToScene()
        {
            var owner = ForgeSetupRegistry.FindOwner<IForgeConsoleSetup>("com.geurts.gameforge.diagnostics");
            if (owner == null) throw new InvalidOperationException("Install Diagnostics and use its SCN_BigBang console setup tool.");
            owner.OpenOwner();
        }
        /// <summary>Allows the Diagnostics installer to preserve existing explicit setup extensions.</summary>
        /// <param name="console">Caller-supplied QuantumConsole input selecting the console for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public static bool ApplyLegacyExtensions(QuantumConsole console)
        {
            bool changed = false;
            if (ConfigureConsole != null) foreach (Func<QuantumConsole, bool> configure in ConfigureConsole.GetInvocationList()) changed |= configure(console);
            return changed;
        }
        // Read-only compatibility helper for old internal validation fixtures; no installer remains here.
        /// <summary>Finds components of the requested type across scene roots and inactive descendants.</summary>
        /// <param name="scene">The scene to enumerate.</param>
        /// <typeparam name="T">The component type to collect.</typeparam>
        /// <returns>The matching scene components.</returns>
        internal static T[] Components<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
    }
}
