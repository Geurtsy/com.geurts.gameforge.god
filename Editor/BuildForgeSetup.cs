// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using QFSW.QC;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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

        private static bool CanBuild() => !Busy && !DeveloperConsoleSetup.Busy && !Geurts.GameForge.Documentation.BuildForgeIntegration.IsBusy && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
            !EditorApplication.isUpdating && !BuildPipeline.isBuildingPlayer && !PackageOperations.instance.Busy;

        /// <summary>Creates only missing folders from the installed documentation's full project structure.</summary>
        /// <returns>The number of created and existing folders. Existing content is preserved.</returns>
        public static string CreateFolders()
        {
            RequireAvailable();
            Busy = true;
            try
            {
                string root = Path.GetDirectoryName(Application.dataPath);
                string[] folders = ForgeProjectLayout.Read(root);
                int created = CreateFolders(root, folders);
                return "Created " + created + " folders; " + (folders.Length - created) + " already existed.";
            }
            finally { Busy = false; }
        }

        /// <summary>Creates missing folders and scenes, configures startup and repairs scene ordering. Existing scene contents and unrelated entries are preserved.</summary>
        /// <returns>A concise report of the completed setup. Throws with an actionable explanation on failure.</returns>
        public static Task<string> BuildAsync() => SetupAsync(true);

        /// <summary>Sets up the bootstrap and development scenes after the folder step, preserving existing scene content and settings.</summary>
        /// <returns>A report of scene creation, bootstrap setup and build scene ordering.</returns>
        public static Task<string> SetupScenesAsync() => SetupAsync(false);

        private static async Task<string> SetupAsync(bool createFolders)
        {
            RequireAvailable();
            string root = Path.GetDirectoryName(Application.dataPath);
            string[] folders = ForgeProjectLayout.Read(root);
            if (!createFolders && !ForgeProjectLayout.Complete(root, folders, out string folderDetail))
                throw new InvalidOperationException("Complete the project folders step before setting up the bootstrap. " + folderDetail);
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
                if (createFolders) created = CreateFolders(root, folders);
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

        private static void RequireAvailable()
        {
            if (!CanBuild()) throw new InvalidOperationException("Exit Play Mode and wait for compilation, imports, builds and package operations before Build Forge.");
        }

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
                if (!Resources.Load<TMPro.TMP_Settings>("TMP Settings"))
                    throw new InvalidOperationException("The bootstrap console needs TextMesh Pro Essential Resources.");
                preview = EditorSceneManager.OpenPreviewScene(BootScenePath);
                DeveloperConsoleSetup.ValidateScene(preview);
                var bootstraps = DeveloperConsoleSetup.Components<ForgeBootstrap>(preview);
                var consoles = DeveloperConsoleSetup.Components<QuantumConsole>(preview);
                var bridges = DeveloperConsoleSetup.Components<DeveloperConsoleBridge>(preview);
                var events = DeveloperConsoleSetup.Components<EventSystem>(preview);
                if (bootstraps.Length != 1 || consoles.Length != 1 || bridges.Length != 1 || events.Length != 1)
                    throw new InvalidOperationException("SCN_BigBang needs one Forge Bootstrap, Quantum Console, console bridge and EventSystem.");
                if (!bootstraps[0].enabled || !bootstraps[0].gameObject.activeInHierarchy ||
                    !consoles[0].enabled || !consoles[0].gameObject.activeInHierarchy ||
                    !bridges[0].enabled || !bridges[0].gameObject.activeInHierarchy ||
                    !events[0].enabled || !events[0].gameObject.activeInHierarchy)
                    throw new InvalidOperationException("Enable the bootstrap, console, bridge and EventSystem objects and components in SCN_BigBang, then save the scene.");
                var input = events[0].GetComponent<InputSystemUIInputModule>();
                var lifetime = events[0].GetComponent<ForgeEventSystemLifetime>();
                if (!input || !input.enabled || !lifetime || !lifetime.enabled ||
                    new SerializedObject(bridges[0]).FindProperty("_console").objectReferenceValue != consoles[0])
                    throw new InvalidOperationException("The bootstrap console needs its input bridge and persistent Input System EventSystem connections.");
                var consoleSettings = new SerializedObject(consoles[0]);
                if (consoleSettings.FindProperty("_supportedState").intValue != (int)SupportedState.Always ||
                    !consoleSettings.FindProperty("_singletonMode").boolValue ||
                    !consoleSettings.FindProperty("_initialiseOnStartup").boolValue ||
                    consoleSettings.FindProperty("_activateOnStartup").boolValue ||
                    consoleSettings.FindProperty("_interceptDebugLogger").boolValue ||
                    !consoles[0].KeyConfig || consoles[0].KeyConfig.ToggleConsoleVisibilityKey.Key != KeyCode.BackQuote)
                    throw new InvalidOperationException("Run bootstrap setup to restore the persistent console configuration and backquote shortcut.");
                detail = "SCN_BigBang and SCN_DevPlayground are saved, the bootstrap console is connected, and all build scene lists have the required order.";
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
