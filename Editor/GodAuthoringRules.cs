// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;
using System.Linq;
using QFSW.QC;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Read-only God authoring rules shared by inspectors, explicit health checks and repeatable checks.</summary>
    public static class GodAuthoringRules
    {
        public static ForgeAuthoringObjectResult Bootstrap(ForgeBootstrap bootstrap)
        {
            if (!bootstrap) return new ForgeAuthoringObjectResult("Missing bootstrap", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "The selected bootstrap no longer exists.");
            var findings = new List<ForgeAuthoringFinding>();
            if (bootstrap.LoadOnStart)
            {
                string path = bootstrap.InitialScenePath;
                if (string.IsNullOrWhiteSpace(path) || path == bootstrap.gameObject.scene.path || !AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
                    findings.Add(new ForgeAuthoringFinding("Startup", "Initial Scene Path", "Assign a saved content scene different from the retained bootstrap. Scene Loading can supply its own starting destination when enabled."));
                else
                {
                    var profile = BuildProfile.GetActiveBuildProfile();
                    var scenes = profile && profile.overrideGlobalScenes ? profile.scenes : EditorBuildSettings.globalScenes;
                    if (!scenes.Any(scene => scene.enabled && scene.path == path)) findings.Add(new ForgeAuthoringFinding("Startup", "Initial Scene Path", "Enable this content scene in the effective Build Profile scene list before building."));
                }
            }
            return ForgeAuthoringObjectResult.Checked(bootstrap, findings.ToArray());
        }
        /// <summary>Returns the same supported vendor-configuration error to inline and explicit project health checks.</summary>
        public static string ConsoleConfiguration(QuantumConsole console)
        {
            if (!console) return "Assign the licensed Quantum Console instance from the retained bootstrap.";
            var data = new SerializedObject(console);
            if (data.FindProperty("_singletonMode").boolValue) return "Disable Quantum Console Singleton Mode through God's explicit console setup; the ordinary retained bootstrap owns its lifetime.";
            if (data.FindProperty("_interceptDebugLogger").boolValue) return "Disable the vendor debug-log interceptor through God's console setup to preserve Forge's single capture route.";
            if (data.FindProperty("_supportedState").intValue != (int)SupportedState.Always) return "Use supported state Always so the authored developer console remains available in release players.";
            if (!console.KeyConfig || console.KeyConfig.ToggleConsoleVisibilityKey.Key != KeyCode.BackQuote) return "Assign the configured backquote/tilde key binding through God's explicit console setup.";
            return null;
        }
        public static ForgeAuthoringObjectResult ConsoleBridge(DeveloperConsoleBridge bridge)
        {
            if (!bridge) return new ForgeAuthoringObjectResult("Missing console bridge", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "The selected bridge no longer exists.");
            var data = new SerializedObject(bridge);
            var console = (QuantumConsole)data.FindProperty("_console").objectReferenceValue;
            var findings = new List<ForgeAuthoringFinding>();
            string error = ConsoleConfiguration(console);
            if (error != null) findings.Add(new ForgeAuthoringFinding("Developer console", "Console", error));
            if (console && console.gameObject.scene != bridge.gameObject.scene) findings.Add(new ForgeAuthoringFinding("Developer console", "Console", "Keep this bridge and its configured console in the same ordinary bootstrap scene."));
            var input = data.FindProperty("_gameplayInput");
            for (int index = 0; index < input.arraySize; index++)
                if (!input.GetArrayElementAtIndex(index).objectReferenceValue) findings.Add(new ForgeAuthoringFinding("Gameplay input", "Gameplay Input [" + index + "]", "Assign an additional gameplay input asset or remove this empty entry. Active PlayerInput maps are handled automatically.", FORGE_AUTHORING_SEVERITY.WARNING));
            return ForgeAuthoringObjectResult.Checked(bridge, findings.ToArray());
        }
    }
}
