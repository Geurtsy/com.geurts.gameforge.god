// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using QFSW.QC;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>On-demand project checks live with God, which owns setup facts. No scene changes or tests happen at registration.</summary>
    [InitializeOnLoad]
    internal static class GodEditorHealthChecks
    {
        static GodEditorHealthChecks() { GodHealthChecks.RegisterEditorChecks += Register; }
        private static void Register(BrickContext context)
        {
            context.Own(ForgeDiagnostics.Register(new ForgeHealthCheck { Owner = BrickHost.GodId, Id = "ProjectSetup", Description = "Saved bootstrap, development scene, build order and licensed console setup", Run = Check }));
        }
        private static ForgeCheckResult Check()
        {
            const string id = "ProjectSetup";
            var profile = BuildProfile.GetActiveBuildProfile();
            var scenes = (profile && profile.overrideGlobalScenes ? profile.scenes : EditorBuildSettings.globalScenes).Where(x => x.enabled).ToArray();
            if (scenes.Length < 2 || scenes[0].path != BuildForgeSetup.BootScenePath || scenes[1].path != BuildForgeSetup.DevelopmentScenePath)
                return new ForgeCheckResult(id, FORGE_CHECK_STATUS.FAIL, "Enabled build scenes do not start with BigBang then DevPlayground.", "Run Build Forge and review the active Build Profile scene list.");
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(BuildForgeSetup.BootScenePath) || !AssetDatabase.LoadAssetAtPath<SceneAsset>(BuildForgeSetup.DevelopmentScenePath))
                return new ForgeCheckResult(id, FORGE_CHECK_STATUS.FAIL, "A required saved scene is missing.", "Run Build Forge to create the missing project-owned scenes.");
            try { DeveloperConsoleSetup.FindPrefab(); DeveloperConsoleSetup.ValidateResources(); }
            catch (Exception error) { return new ForgeCheckResult(id, FORGE_CHECK_STATUS.FAIL, error.Message, "Import or repair your licensed Quantum Console and TMP resources, then run Build Forge."); }
            if (EditorApplication.isPlaying) return new ForgeCheckResult(id, FORGE_CHECK_STATUS.PASS, "Saved required scenes, effective build order and licensed resources are present. Runtime connection is checked separately.");
            var preview = EditorSceneManager.OpenPreviewScene(BuildForgeSetup.BootScenePath);
            try
            {
                var boot = DeveloperConsoleSetup.Components<ForgeBootstrap>(preview);
                var consoles = DeveloperConsoleSetup.Components<QuantumConsole>(preview);
                var events = DeveloperConsoleSetup.Components<EventSystem>(preview);
                bool valid = boot.Length == 1 && boot[0].LoadOnStart && boot[0].InitialScenePath == BuildForgeSetup.DevelopmentScenePath && consoles.Length == 1 && events.Length == 1 && events[0].GetComponent<InputSystemUIInputModule>() && events[0].GetComponent<ForgeEventSystemLifetime>();
                if (consoles.Length == 1)
                {
                    var serialized = new SerializedObject(consoles[0]);
                    valid &= consoles[0].GetComponent<DeveloperConsoleBridge>() && consoles[0].KeyConfig && consoles[0].KeyConfig.ToggleConsoleVisibilityKey.Key == KeyCode.BackQuote
                        && !serialized.FindProperty("_interceptDebugLogger").boolValue && serialized.FindProperty("_singletonMode").boolValue && serialized.FindProperty("_supportedState").intValue == (int)SupportedState.Always;
                }
                return new ForgeCheckResult(id, valid ? FORGE_CHECK_STATUS.PASS : FORGE_CHECK_STATUS.FAIL, valid ? "Saved bootstrap startup, one persistent tilde console and Input System EventSystem are configured; effective build order is correct." : "Saved bootstrap or console wiring does not match the required setup.", valid ? "" : "Review authored startup settings, then run Build Forge to repair the owned integration. No scenes were modified by this check.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
    }
}
