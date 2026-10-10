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
        /// <summary>Checks the saved initial-scene reference on the selected bootstrap without editing scenes or build configuration.</summary>
        /// <param name="bootstrap">Caller-supplied ForgeBootstrap input selecting the bootstrap for this operation.</param>
        /// <returns>The ForgeAuthoringObjectResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeAuthoringObjectResult Bootstrap(ForgeBootstrap bootstrap)
        {
            if (!bootstrap) return new ForgeAuthoringObjectResult("Missing bootstrap", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "The selected bootstrap no longer exists.");
            var findings = new List<ForgeAuthoringFinding>();
            if (bootstrap.LoadOnStart)
            {
                string path = bootstrap.InitialScenePath;
                if (string.IsNullOrWhiteSpace(path) || path == bootstrap.gameObject.scene.path || !AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
                    findings.Add(ForgeAuthoringFinding.Detailed("Startup", "Initial Scene Path", "Assign a saved content scene different from the retained bootstrap. Scene Loading can supply its own starting destination when enabled.", ruleId: "initial_scene_reference", ownerPackageId: "com.geurts.gameforge.god", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
                else
                {
                    var profile = BuildProfile.GetActiveBuildProfile();
                    var scenes = profile && profile.overrideGlobalScenes ? profile.scenes : EditorBuildSettings.globalScenes;
                    if (!scenes.Any(scene => scene.enabled && scene.path == path)) findings.Add(ForgeAuthoringFinding.Detailed("Startup", "Initial Scene Path", "Enable this content scene in the effective Build Profile scene list before building.", ruleId: "initial_scene_build", ownerPackageId: "com.geurts.gameforge.god", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
                }
            }
            return ForgeAuthoringObjectResult.Checked(bootstrap, findings.Select(finding => finding.ForObject(bootstrap, "_initialScenePath")).ToArray());
        }
        /// <summary>Returns the same supported vendor-configuration error to inline and explicit project health checks.</summary>
        /// <param name="console">Caller-supplied QuantumConsole input selecting the console for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string ConsoleConfiguration(QuantumConsole console) => ForgeSetupRegistry.FindOwner<IForgeConsoleSetup>("com.geurts.gameforge.diagnostics")?.InspectConfiguration(console) ??
            (console ? "Diagnostics owns these legacy console references. Install Diagnostics to validate and configure them." : "Assign the retained legacy console reference or use Diagnostics console setup.");
        /// <summary>Checks existing console and gameplay-input references without installing or rewiring a console.</summary>
        /// <param name="bridge">Caller-supplied DeveloperConsoleBridge input selecting the bridge for this operation.</param>
        /// <returns>The ForgeAuthoringObjectResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeAuthoringObjectResult ConsoleBridge(DeveloperConsoleBridge bridge)
        {
            if (!bridge) return new ForgeAuthoringObjectResult("Missing console bridge", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "The selected bridge no longer exists.");
            var data = new SerializedObject(bridge);
            var console = (QuantumConsole)data.FindProperty("_console").objectReferenceValue;
            var findings = new List<ForgeAuthoringFinding>();
            string error = ConsoleConfiguration(console);
            if (error != null) findings.Add(ForgeAuthoringFinding.Detailed("Developer console", "Console", error, ruleId: "console_configuration", ownerPackageId: "com.geurts.gameforge.god", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
            if (console && console.gameObject.scene != bridge.gameObject.scene) findings.Add(ForgeAuthoringFinding.Detailed("Developer console", "Console", "Keep this bridge and its configured console in the same ordinary bootstrap scene.", ruleId: "console_scene_owner", ownerPackageId: "com.geurts.gameforge.god", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
            var input = data.FindProperty("_gameplayInput");
            for (int index = 0; index < input.arraySize; index++)
                if (!input.GetArrayElementAtIndex(index).objectReferenceValue) findings.Add(ForgeAuthoringFinding.Detailed("Gameplay input", "Gameplay Input [" + index + "]", "Assign an additional gameplay input asset or remove this empty entry. Active PlayerInput maps are handled automatically.", FORGE_AUTHORING_SEVERITY.WARNING, ruleId: "gameplay_input_reference", ownerPackageId: "com.geurts.gameforge.god", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
            return ForgeAuthoringObjectResult.Checked(bridge, findings.Select(finding => finding.ForObject(bridge, finding.Field.StartsWith("Gameplay Input [", System.StringComparison.Ordinal) ? "_gameplayInput.Array.data[" + finding.Field.Split('[')[1] : "_console")).ToArray());
        }
    }
}
