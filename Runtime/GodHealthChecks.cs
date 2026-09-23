// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.God
{
    /// <summary>God owns bootstrap, dependency and settings facts. No check executes during registration.</summary>
    public static class GodHealthChecks
    {
        /// <summary>God's optional Editor assembly contributes project-asset checks during the same lifecycle.</summary>
        public static event Action<BrickContext> RegisterEditorChecks;
        /// <summary>Publishes on-demand checks scoped to God's lifecycle.</summary>
        public static void Register(BrickContext context)
        {
            RegisterEditorChecks?.Invoke(context);
            context.Own(ForgeDiagnostics.Register(new ForgeHealthCheck { Owner = BrickHost.GodId, Id = "Bricks", Description = "Registered brick startup and dependencies", Run = () =>
            {
                var registrations = BrickHost.Current.Registrations.ToArray();
                var failed = registrations.Where(x => x.Status == BRICK_STATUS.FAILED || x.Status == BRICK_STATUS.WAITING_FOR_DEPENDENCY).ToArray();
                return new ForgeCheckResult("Bricks", failed.Length == 0 ? FORGE_CHECK_STATUS.PASS : FORGE_CHECK_STATUS.FAIL,
                    string.Join("\n", registrations.Select(x => x.Brick.DisplayName + ": " + x.Status + " — " + x.Message)), failed.Length == 0 ? "" : "Enable required providers and retry the failed brick in Game Forge God.");
            }}));
            context.Own(ForgeDiagnostics.Register(new ForgeHealthCheck { Owner = BrickHost.GodId, Id = "Settings", Description = "Read and validate each installed brick's retained settings", Run = () =>
            {
                foreach (var item in BrickHost.Current.Registrations) context.Settings.Read(item.Brick.Id);
                return new ForgeCheckResult("Settings", FORGE_CHECK_STATUS.PASS, "Every registered brick's settings identity and JSON envelope were readable.");
            }}));
            context.Own(ForgeDiagnostics.Register(new ForgeHealthCheck { Owner = BrickHost.GodId, Id = "Bootstrap", Description = "Required runtime build scenes and bootstrap", Run = () =>
            {
                if (!Application.isPlaying) return new ForgeCheckResult("Bootstrap", FORGE_CHECK_STATUS.SKIPPED, "Runtime bootstrap is checked in Play Mode. Editor setup checks are provided by God.Editor.");
                bool scenes = SceneUtility.GetScenePathByBuildIndex(0) == "Assets/_Project/Scenes/Boot/SCN_BigBang.unity" && SceneUtility.GetScenePathByBuildIndex(1) == ForgeBootstrap.DefaultScenePath;
                bool bootstrap = UnityEngine.Object.FindAnyObjectByType<ForgeBootstrap>() != null;
                return new ForgeCheckResult("Bootstrap", scenes && bootstrap ? FORGE_CHECK_STATUS.PASS : FORGE_CHECK_STATUS.FAIL, "Required scene order: " + scenes + "; live bootstrap: " + bootstrap, scenes && bootstrap ? "" : "Run Build Forge and start from SCN_BigBang.");
            }}));
        }
    }
}
