// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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

        /// <summary>Opens the staged project setup window without changing project content.</summary>
        [MenuItem("Tools/Geurts Game Forge/Build Forge", priority = 1)]
        public static void ShowBuildForge() => BuildForgeWindow.ShowWindow();

        private static bool CanBuild() => ForgeSetupRegistry.FindOwner<IForgeProjectTools>("com.geurts.gameforge.angels")?.Busy != true && !Busy && !DeveloperConsoleSetup.Busy && !CommandmentsIntegration.IsBusy && !EditorUtility.scriptCompilationFailed && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
            !EditorApplication.isUpdating && !BuildPipeline.isBuildingPlayer && !PackageOperations.instance.Busy;

        /// <summary>Compatibility entry point delegating full project folders to the optional Angels owner.</summary>
        /// <returns>The number of created and existing folders. Existing content is preserved.</returns>
        public static string CreateFolders()
        {
            var owner = ForgeSetupRegistry.FindOwner<IForgeProjectTools>("com.geurts.gameforge.angels");
            if (owner == null) throw new InvalidOperationException("Install Angels and open its Project folders tool. God owns bootstrap setup only.");
            return owner.CreateFolders();
        }

        /// <summary>Creates missing folders and scenes, configures startup and repairs scene ordering. Existing scene contents and unrelated entries are preserved.</summary>
        /// <returns>A concise report of the completed setup. Throws with an actionable explanation on failure.</returns>
        public static Task<string> BuildAsync() => SetupScenesAsync();

        /// <summary>Sets up the bootstrap and development scenes after the folder step, preserving existing scene content and settings.</summary>
        /// <returns>A report of scene creation, bootstrap setup and build scene ordering.</returns>
        public static Task<string> SetupScenesAsync()
        {
            try { return Task.FromResult(Setup()); }
            catch (Exception error) { return Task.FromException<string>(error); }
        }

        /// <summary>Checks only the saved bootstrap and required scene lists, without a console or optional package requirement.</summary>
        /// <returns>The scoped bootstrap assessment.</returns>
        public static ForgeSetupAssessment InspectBootstrap()
        {
            bool ready = ScenesComplete(out string detail);
            return new ForgeSetupAssessment(ready ? FORGE_SETUP_STATUS.READY : FORGE_SETUP_STATUS.NEEDS_ACTION, detail);
        }

        private static string Setup()
        {
            RequireAvailable();
            var readiness = CommandmentsIntegration.InspectLocalFoundation();
            if (!readiness.Ready) throw new InvalidOperationException(readiness.Reason);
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
                    if (Components<ForgeBootstrap>(boot).Length > 1)
                        throw new InvalidOperationException("Resolve duplicate Forge Bootstrap components in SCN_BigBang before setup.");
                }
                created = CreateFolders(root, folders);
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Exit Play Mode, then run Build Forge again to finish scene setup.");
                ValidateSceneAsset(root, BootScenePath);
                ValidateSceneAsset(root, DevelopmentScenePath);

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
                bool changed = false;
                if (Components<ForgeBootstrap>(boot).Length == 0)
                {
                    var bootstrap = new GameObject("CTRL_God_Bootstrap", typeof(ForgeBootstrap));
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
                    "The bootstrap loads DevPlayground additively by default. Existing authored startup settings are preserved. Optional console setup is available through Diagnostics.";
            }
            finally
            {
                Busy = false;
                if (!bootWasLoaded && boot.isLoaded && !boot.isDirty) EditorSceneManager.CloseScene(boot, !bootWasPresent);
                if (originalActive.isLoaded) SceneManager.SetActiveScene(originalActive);
            }
        }

        private static void RequireAvailable()
        {
            if (!CanBuild()) throw new InvalidOperationException("Exit Play Mode and wait for compilation, imports, builds and package operations before Build Forge.");
        }

        internal static T[] Components<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static int CreateFolders(string root, string[] folders)
        {
            int created = 0;
            foreach (string folder in folders)
            {
                // Recheck every ancestor immediately before creating or accepting a directory.
                string path = ForgeProjectLayout.SafePath(root, folder);
                if (Directory.Exists(path)) continue;
                if (File.Exists(path)) throw new InvalidOperationException("A file blocks the required folder: " + folder);
                Directory.CreateDirectory(path);
                created++;
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return created;
        }

        internal static bool FoldersComplete(out string detail)
        {
            try
            {
                string root = Path.GetDirectoryName(Application.dataPath);
                return ForgeProjectLayout.Complete(root, ForgeProjectLayout.Read(root), out detail);
            }
            catch (Exception error) { detail = error.Message; return false; }
        }

        // Inspect saved assets in a preview scene so status checks never open, save or dirty the user's scenes.
        internal static bool ScenesComplete(out string detail)
        {
            Scene preview = default;
            try
            {
                RequireAvailable();
                string root = Path.GetDirectoryName(Application.dataPath);
                foreach (string path in new[] { BootScenePath, DevelopmentScenePath })
                {
                    if (!File.Exists(ForgeProjectLayout.SafePath(root, path)) || !AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
                        throw new InvalidOperationException("Missing or unimportable scene: " + path);
                    var openScene = SceneManager.GetSceneByPath(path);
                    if (openScene.isLoaded && openScene.isDirty)
                        throw new InvalidOperationException("Save your changes to " + path + " before checking setup.");
                }
                if (!HasRequiredScenes(EditorBuildSettings.globalScenes))
                    throw new InvalidOperationException("The global scene list needs enabled SCN_BigBang at index 0 and SCN_DevPlayground at index 1, without duplicates.");
                foreach (string id in AssetDatabase.FindAssets("t:BuildProfile", new[] { "Assets" }))
                {
                    var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(AssetDatabase.GUIDToAssetPath(id));
                    if (profile && profile.overrideGlobalScenes && !HasRequiredScenes(profile.scenes))
                        throw new InvalidOperationException("Build Profile " + profile.name + " needs the required bootstrap and development scene order.");
                }
                preview = EditorSceneManager.OpenPreviewScene(BootScenePath);
                var bootstraps = Components<ForgeBootstrap>(preview);
                if (bootstraps.Length != 1 || !bootstraps[0].isActiveAndEnabled)
                    throw new InvalidOperationException("SCN_BigBang needs one enabled Forge Bootstrap on an active object.");
                detail = "SCN_BigBang and SCN_DevPlayground are saved with one enabled bootstrap and the required build scene order.";
                return true;
            }
            catch (Exception error) { detail = error.Message; return false; }
            finally { if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview); }
        }

        internal static bool HasRequiredScenes(EditorBuildSettingsScene[] scenes) => scenes != null && scenes.Length >= 2 &&
            scenes[0] != null && scenes[0].enabled && scenes[0].path == BootScenePath &&
            scenes[1] != null && scenes[1].enabled && scenes[1].path == DevelopmentScenePath &&
            scenes.Count(scene => scene != null && string.Equals(scene.path, BootScenePath, StringComparison.OrdinalIgnoreCase)) == 1 &&
            scenes.Count(scene => scene != null && string.Equals(scene.path, DevelopmentScenePath, StringComparison.OrdinalIgnoreCase)) == 1;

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
