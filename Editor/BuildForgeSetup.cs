// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Creates the documented project baseline using installed assets and Unity's scene APIs.</summary>
    public static class BuildForgeSetup
    {
        public const string BootScenePath = "Assets/_Project/Scenes/Boot/SCN_BigBang.unity";
        public const string DevelopmentScenePath = ForgeBootstrap.DefaultScenePath;
        private const string TemplateRoot = "Packages/com.geurts.gameforge.god/Editor/SceneTemplates/";
        public static bool Busy { get; private set; }

        /// <summary>Runs project setup and reports the result in the Editor.</summary>
        [MenuItem("Tools/Geurts Game Forge/Build Forge", priority = 1)]
        public static async void ShowBuildForge()
        {
            try
            {
                string result = await BuildAsync();
                GodLog.Info(result);
                if (!Application.isBatchMode) EditorUtility.DisplayDialog("Build Forge", result, "Done");
            }
            catch (Exception error)
            {
                GodLog.Warning("Build Forge: " + error.Message);
                if (!Application.isBatchMode) EditorUtility.DisplayDialog("Build Forge needs attention", error.Message, "OK");
            }
        }

        [MenuItem("Tools/Geurts Game Forge/Build Forge", true)]
        private static bool CanBuild() => !Busy && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
            !EditorApplication.isUpdating && !BuildPipeline.isBuildingPlayer && !PackageOperations.instance.Busy;

        /// <summary>Creates missing folders and scenes, configures startup and repairs scene ordering. Existing scene contents and unrelated entries are preserved.</summary>
        /// <returns>A concise report of the completed setup. Throws with an actionable explanation on failure.</returns>
        public static async Task<string> BuildAsync()
        {
            if (!CanBuild()) throw new InvalidOperationException("Exit Play Mode and wait for compilation, imports and package operations before Build Forge.");
            string root = Path.GetDirectoryName(Application.dataPath);
            string[] folders = ForgeProjectLayout.Read(root);
            ValidateSceneAsset(root, BootScenePath);
            ValidateSceneAsset(root, DevelopmentScenePath);
            string developmentTemplate = TemplateRoot + (EditorSettings.defaultBehaviorMode == EditorBehaviorMode.Mode2D ? "ForgeDevelopment2D.unity" : "ForgeDevelopment3D.unity");
            string bootTemplate = TemplateRoot + "ForgeBootstrap.unity";
            if (!File.Exists(DevelopmentScenePath)) ValidateTemplate(developmentTemplate);
            if (!File.Exists(BootScenePath)) ValidateTemplate(bootTemplate);
            var profiles = AssetDatabase.FindAssets("t:BuildProfile", new[] { "Assets" })
                .Select(id => AssetDatabase.LoadAssetAtPath<BuildProfile>(AssetDatabase.GUIDToAssetPath(id)))
                .Where(profile => profile && profile.overrideGlobalScenes).ToArray();
            foreach (var profile in profiles) RequireEditable(AssetDatabase.GetAssetPath(profile));
            RequireEditable("ProjectSettings/EditorBuildSettings.asset");
            var prefab = DeveloperConsoleSetup.FindPrefab();
            DeveloperConsoleSetup.ValidateResources();

            var originalActive = SceneManager.GetActiveScene();
            var boot = SceneManager.GetSceneByPath(BootScenePath);
            bool bootWasPresent = boot.IsValid();
            bool bootWasLoaded = boot.isLoaded;
            int created = 0, sceneCount = 0;
            Busy = true;
            try
            {
                // Inspect an existing bootstrap before the first write, including when it was not open.
                if (!bootWasLoaded && File.Exists(BootScenePath)) boot = EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Additive);
                if (boot.isLoaded)
                {
                    DeveloperConsoleSetup.ValidateScene(boot);
                    if (DeveloperConsoleSetup.Components<ForgeBootstrap>(boot).Length > 1)
                        throw new InvalidOperationException("Resolve duplicate Forge Bootstrap components in SCN_BigBang before setup.");
                }
                foreach (string folder in folders)
                {
                    string path = ForgeProjectLayout.SafePath(root, folder);
                    if (Directory.Exists(path)) continue;
                    Directory.CreateDirectory(path);
                    created++;
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                await DeveloperConsoleSetup.EnsureResources();
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Exit Play Mode, then run Build Forge again to finish scene setup.");
                ValidateSceneAsset(root, BootScenePath);
                ValidateSceneAsset(root, DevelopmentScenePath);
                if (boot.isLoaded) DeveloperConsoleSetup.ValidateScene(boot);

                if (!File.Exists(DevelopmentScenePath))
                {
                    var development = CopySceneTemplate(root, developmentTemplate, DevelopmentScenePath);
                    bool saved = false;
                    try { Save(development, DevelopmentScenePath); saved = true; sceneCount++; }
                    finally { if (saved) EditorSceneManager.CloseScene(development, true); }
                }
                bool newBoot = !boot.isLoaded;
                if (newBoot) { boot = CopySceneTemplate(root, bootTemplate, BootScenePath); sceneCount++; }
                // New GameObjects must be born in the bootstrap, without dirtying the user's active scene.
                SceneManager.SetActiveScene(boot);
                bool changed = DeveloperConsoleSetup.EnsureInScene(boot, prefab);
                if (DeveloperConsoleSetup.Components<ForgeBootstrap>(boot).Length == 0)
                {
                    var bootstrap = new GameObject("Forge Bootstrap", typeof(ForgeBootstrap));
                    SceneManager.MoveGameObjectToScene(bootstrap, boot);
                    Undo.RegisterCreatedObjectUndo(bootstrap, "Add Forge bootstrap");
                    changed = true;
                }
                if (newBoot || changed) Save(boot, BootScenePath);

                EditorBuildSettings.globalScenes = WithRequiredScenes(EditorBuildSettings.globalScenes);
                foreach (var profile in profiles)
                {
                    Undo.RecordObject(profile, "Set Forge build scenes");
                    profile.scenes = WithRequiredScenes(profile.scenes);
                    EditorUtility.SetDirty(profile);
                    AssetDatabase.SaveAssetIfDirty(profile);
                }
                // Leave any deliberate project-specific Play Mode entry override intact.
                if (!EditorSceneManager.playModeStartScene)
                    EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(BootScenePath);
                return "Forge ready. Created " + created + " folders; " + (folders.Length - created) + " already existed. Created " + sceneCount + " scenes.\n\n" +
                    "Build index 0: SCN_BigBang (Boot)\nBuild index 1: SCN_DevPlayground (Test)\n" +
                    "Updated the global scene list and " + profiles.Length + " Build Profile overrides.\n\n" +
                    "The bootstrap contains Quantum Console and loads DevPlayground additively by default. Existing startup and console settings are preserved on subsequent runs.";
            }
            finally
            {
                Busy = false;
                if (!bootWasLoaded && boot.isLoaded && !boot.isDirty) EditorSceneManager.CloseScene(boot, !bootWasPresent);
                if (originalActive.isLoaded) SceneManager.SetActiveScene(originalActive);
            }
        }

        private static void ValidateTemplate(string path)
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
                throw new InvalidOperationException("The God scene template is missing or unimportable. Repair the God package before Build Forge: " + path);
        }

        // Opening a copied scene additively preserves untitled scenes; NewScene(Additive) requires them to be saved.
        private static Scene CopySceneTemplate(string root, string template, string path)
        {
            ValidateSceneAsset(root, path);
            if (File.Exists(path)) throw new InvalidOperationException("A scene appeared during setup and was preserved. Run Build Forge again: " + path);
            ValidateTemplate(template);
            if (!AssetDatabase.CopyAsset(template, path)) throw new IOException("Unity could not create the scene from its God template: " + path);
            return EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        internal static EditorBuildSettingsScene[] WithRequiredScenes(EditorBuildSettingsScene[] scenes) =>
            new[] { new EditorBuildSettingsScene(BootScenePath, true), new EditorBuildSettingsScene(DevelopmentScenePath, true) }
                .Concat((scenes ?? Array.Empty<EditorBuildSettingsScene>()).Where(scene =>
                    !string.Equals(scene.path, BootScenePath, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(scene.path, DevelopmentScenePath, StringComparison.OrdinalIgnoreCase))).ToArray();

        private static void ValidateSceneAsset(string root, string path)
        {
            string full = ForgeProjectLayout.SafePath(root, path);
            if (Directory.Exists(full) || (File.Exists(full) && !AssetDatabase.LoadAssetAtPath<SceneAsset>(path)))
                throw new InvalidOperationException("A conflicting or unimportable asset occupies " + path + ". Resolve it before Build Forge; existing content will not be replaced.");
            var scene = SceneManager.GetSceneByPath(path);
            if (scene.isLoaded && scene.isDirty)
                throw new InvalidOperationException("Save your changes to " + path + " before Build Forge.");
            RequireEditable(path);
        }

        private static void RequireEditable(string path)
        {
            if (File.Exists(path) && ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0 || !AssetDatabase.IsOpenForEdit(path)))
                throw new InvalidOperationException("Check out or make this file writable before Build Forge: " + path);
        }

        private static void Save(Scene scene, string path)
        {
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new IOException("Unity could not save " + path + ". The scene remains open for inspection.");
        }
    }
}
