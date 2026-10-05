// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Copy into Assets/Editor beside GodBootstrapProbe in a fresh isolated Git-backed validation project.</summary>
public static class GodBootstrapValidation
{
    private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    /// <summary>Runs actual explicit Build Forge setup and saves a player-only ownership probe through native Unity APIs.</summary>
    public static async void Setup()
    {
        try
        {
            if (!File.Exists(Path.Combine(Root, "ComplianceValidation.marker"))) throw new InvalidOperationException("Use the marked isolated compliance fixture.");
            Directory.CreateDirectory(Path.Combine(Root, "Evidence"));
            Geurts.GameForge.God.BrickHost.Initialize();
            // Only this marked fixture disables an optional startup provider to exercise God alone.
            Geurts.GameForge.God.BrickHost.Current.SetEnabled("com.geurts.gameforge.sceneloading", false);
            EditorSceneManager.playModeStartScene = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string result = await BuildForgeSetup.SetupScenesAsync();
            Scene boot = EditorSceneManager.OpenScene(BuildForgeSetup.BootScenePath, OpenSceneMode.Single);
            var owner = new GameObject("DBG_Compliance_BootstrapProbe"); SceneManager.MoveGameObjectToScene(owner, boot); owner.AddComponent<GodBootstrapProbe>();
            if (!EditorSceneManager.SaveScene(boot)) throw new InvalidOperationException("Could not save isolated bootstrap fixture.");
            File.WriteAllText(Path.Combine(Root, "BuildForgeValidation.marker"), "Isolated generated-scene acceptance fixture");
            File.WriteAllText(Path.Combine(Root, "Evidence", "setup.txt"), Application.unityVersion + "\n" + result);
            EditorApplication.Exit(0);
        }
        catch (Exception error) { File.WriteAllText(Path.Combine(Root, "Evidence", "setup-failure.txt"), error.ToString()); EditorApplication.Exit(1); }
    }

    /// <summary>Builds the marked fixture with the Windows Mono backend.</summary>
    public static void BuildMono() => Build(ScriptingImplementation.Mono2x, "Mono");
    /// <summary>Builds the marked fixture with Windows IL2CPP and high managed stripping.</summary>
    public static void BuildIL2CPP() => Build(ScriptingImplementation.IL2CPP, "IL2CPP");
    private static void Build(ScriptingImplementation backend, string name)
    {
        if (!File.Exists(Path.Combine(Root, "ComplianceValidation.marker"))) throw new InvalidOperationException("Use the marked isolated compliance fixture.");
        PlayerSettings.companyName = "GeurtsComplianceValidation";
        PlayerSettings.productName = "GodBootstrapOwnership" + name;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, backend);
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, backend == ScriptingImplementation.IL2CPP ? ManagedStrippingLevel.High : ManagedStrippingLevel.Low);
        string folder = Path.Combine(Root, "Evidence", name); Directory.CreateDirectory(folder);
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { BuildForgeSetup.BootScenePath, BuildForgeSetup.DevelopmentScenePath },
            target = BuildTarget.StandaloneWindows64,
            locationPathName = Path.Combine(folder, "BootstrapProbe.exe"), options = BuildOptions.None
        });
        File.WriteAllText(Path.Combine(folder, "build.txt"), report.summary.result + "\nerrors=" + report.summary.totalErrors + "\nwarnings=" + report.summary.totalWarnings + "\nunity=" + Application.unityVersion);
        if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException(name + " player build failed.");
    }
}
