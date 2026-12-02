// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        /// <summary>Registers the Editor-specific health check provider with God&apos;s shared diagnostics.</summary>
        static GodEditorHealthChecks() { GodHealthChecks.RegisterEditorChecks += Register; }
        /// <summary>Registers the project setup check and ties its lifetime to the running God brick.</summary>
        /// <param name="context">The owning brick registration context.</param>
        private static void Register(BrickContext context)
        {
            context.Own(ForgeDiagnostics.Register(new ForgeHealthCheck { Owner = BrickHost.GodId, Id = "ProjectSetup", Description = "Saved bootstrap, development scene and build order", Run = Check }));
        }
        /// <summary>Checks the enabled build scenes and retained bootstrap setup for the current project.</summary>
        /// <returns>The current project setup health result.</returns>
        internal static ForgeCheckResult Check()
        {
            const string id = "ProjectSetup";
            var profile = BuildProfile.GetActiveBuildProfile();
            var scenes = (profile && profile.overrideGlobalScenes ? profile.scenes : EditorBuildSettings.globalScenes).Where(x => x.enabled).ToArray();
            if (scenes.Length < 2 || scenes[0].path != BuildForgeSetup.BootScenePath || scenes[1].path != BuildForgeSetup.DevelopmentScenePath)
                return new ForgeCheckResult(id, FORGE_CHECK_STATUS.FAIL, "Enabled build scenes do not start with BigBang then DevPlayground.", "Run Build Forge and review the active Build Profile scene list.");
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(BuildForgeSetup.BootScenePath) || !AssetDatabase.LoadAssetAtPath<SceneAsset>(BuildForgeSetup.DevelopmentScenePath))
                return new ForgeCheckResult(id, FORGE_CHECK_STATUS.FAIL, "A required saved scene is missing.", "Run Build Forge to create the missing project-owned scenes.");
            if (EditorApplication.isPlaying) return new ForgeCheckResult(id, FORGE_CHECK_STATUS.PASS, "Saved required scenes and effective build order are present. Runtime startup is checked separately.");
            var result = BuildForgeSetup.InspectBootstrap();
            return new ForgeCheckResult(id, result.Status == FORGE_SETUP_STATUS.READY ? FORGE_CHECK_STATUS.PASS : FORGE_CHECK_STATUS.FAIL,
                result.Detail, result.Status == FORGE_SETUP_STATUS.READY ? "" : "Open God Build Forge and review bootstrap setup.");
        }
    }
}
