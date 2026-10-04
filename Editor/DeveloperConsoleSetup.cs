// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using QFSW.QC;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Explicitly instantiates the installed commercial prefab; no vendor assets are bundled with God.</summary>
    public static class DeveloperConsoleSetup
    {
        private static bool _adding;
        internal static bool Busy => _adding;
        /// <summary>Optional installed bricks extend the existing console during explicit setup. Return true when scene data changed.</summary>
        public static event Func<QuantumConsole, bool> ConfigureConsole;

        private static bool CanAdd() => !_adding && !BuildForgeSetup.Busy && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating && !BuildPipeline.isBuildingPlayer &&
            !PackageOperations.instance.Busy && !DocumentationBridge.IsBusy;

        /// <summary>Adds a developer-only Quantum Console and EventSystem to the open scene with Undo support.</summary>
        public static async void AddToScene()
        {
            if (!CanAdd()) { GodLog.Warning("Wait for Editor setup to finish and exit Play Mode before adding a developer console."); return; }
            _adding = true;
            try
            {
                var scene = SceneManager.GetActiveScene();
                ValidateScene(scene);
                if (Components<QuantumConsole>(scene).Length != 0)
                    throw new InvalidOperationException("A Quantum Console already exists in the open scene. Configure that instance instead of adding a duplicate.");
                var prefab = FindPrefab();
                ValidateResources();
                await EnsureResources();
                if (scene.isLoaded && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    ValidateScene(scene);
                    EnsureInScene(scene, prefab);
                    Selection.activeGameObject = Components<QuantumConsole>(scene).Single().gameObject;
                }
            }
            catch (Exception error) { GodLog.Warning("Developer console setup: " + error.Message); }
            finally { _adding = false; }
        }

        internal static GameObject FindPrefab()
        {
            bool srp = GraphicsSettings.currentRenderPipeline != null;
            string expected = srp ? "Quantum Console (SRP).prefab" : "Quantum Console.prefab";
            var paths = AssetDatabase.FindAssets("Quantum Console t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
                .Where(item => item.EndsWith("/" + expected, StringComparison.Ordinal)).ToArray();
            if (paths.Length != 1) throw new InvalidOperationException("Expected exactly one installed " + expected + ". Import Quantum Console through your licensed distribution, or resolve duplicate prefabs.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]);
            if (!prefab || prefab.GetComponentsInChildren<QuantumConsole>(true).Length != 1)
                throw new InvalidOperationException("The installed Quantum Console prefab is incomplete: " + paths[0]);
            return prefab;
        }

        private static string ResourcesPackage => Path.Combine(
            UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TMPro.TMP_Settings).Assembly).resolvedPath,
            "Package Resources/TMP Essential Resources.unitypackage");

        internal static void ValidateResources()
        {
            if (Resources.Load<TMPro.TMP_Settings>("TMP Settings")) return;
            if (Directory.Exists("Assets/TextMesh Pro") || File.Exists("Assets/TextMesh Pro"))
                throw new InvalidOperationException("TextMesh Pro resources are incomplete. Use Window > TextMeshPro > Import TMP Essential Resources to review and repair the existing assets before Build Forge.");
            if (!File.Exists(ResourcesPackage)) throw new InvalidOperationException("The installed Unity UI package is missing TMP Essential Resources. Repair that package before Build Forge.");
        }

        internal static async Task EnsureResources()
        {
            if (Resources.Load<TMPro.TMP_Settings>("TMP Settings")) return;
            var completion = new TaskCompletionSource<bool>();
            void Completed(string name) { if (name == "TMP Essential Resources") completion.TrySetResult(true); }
            void Failed(string name, string error) { if (name == "TMP Essential Resources") completion.TrySetException(new InvalidOperationException("TMP resource import failed: " + error)); }
            void Cancelled(string name) { if (name == "TMP Essential Resources") completion.TrySetException(new InvalidOperationException("TMP resource import was cancelled. Run Build Forge again when ready.")); }
            AssetDatabase.importPackageCompleted += Completed;
            AssetDatabase.importPackageFailed += Failed;
            AssetDatabase.importPackageCancelled += Cancelled;
            try
            {
                AssetDatabase.ImportPackage(ResourcesPackage, false);
                await completion.Task;
            }
            finally
            {
                AssetDatabase.importPackageCompleted -= Completed;
                AssetDatabase.importPackageFailed -= Failed;
                AssetDatabase.importPackageCancelled -= Cancelled;
            }
            if (!Resources.Load<TMPro.TMP_Settings>("TMP Settings"))
                throw new InvalidOperationException("TMP Essential Resources did not import successfully. Check Unity's import messages, then run Build Forge again.");
        }

        internal static T[] Components<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        internal static void ValidateScene(Scene scene)
        {
            if (Components<QuantumConsole>(scene).Length > 1 || Components<EventSystem>(scene).Length > 1)
                throw new InvalidOperationException("Resolve duplicate Quantum Consoles or EventSystems in " + scene.name + " before setup.");
            if (Components<DeveloperConsoleBridge>(scene).Length > 1)
                throw new InvalidOperationException("Resolve duplicate Developer Console Bridges in " + scene.name + " before setup.");
            var events = Components<EventSystem>(scene).FirstOrDefault();
            if (events && events.GetComponents<BaseInputModule>().Any(module => !(module is InputSystemUIInputModule)))
                throw new InvalidOperationException("The EventSystem in " + scene.name + " uses another input module. Configure it with InputSystemUIInputModule before setup.");
        }

        internal static bool EnsureInScene(Scene scene, GameObject prefab)
        {
            bool changed = false;
            var console = Components<QuantumConsole>(scene).FirstOrDefault();
            if (!console)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Undo.RegisterCreatedObjectUndo(instance, "Add Geurts developer console");
                console = instance.GetComponentInChildren<QuantumConsole>(true);
                var serialized = new SerializedObject(console);
                serialized.FindProperty("_supportedState").intValue = (int)SupportedState.Always;
                serialized.FindProperty("_interceptDebugLogger").boolValue = true;
                serialized.FindProperty("_interceptWhilstInactive").boolValue = true;
                serialized.ApplyModifiedProperties();
                PrefabUtility.RecordPrefabInstancePropertyModifications(console);
                changed = true;
            }
            var configuration = new SerializedObject(console);
            if (configuration.FindProperty("_interceptDebugLogger").boolValue)
            { configuration.FindProperty("_interceptDebugLogger").boolValue = false; configuration.ApplyModifiedProperties(); changed = true; }
            if (configuration.FindProperty("_supportedState").intValue != (int)SupportedState.Always ||
                configuration.FindProperty("_singletonMode").boolValue || configuration.FindProperty("_activateOnStartup").boolValue || !configuration.FindProperty("_initialiseOnStartup").boolValue)
            {
                Undo.RecordObject(console, "Configure bootstrap-owned Forge console");
                configuration.FindProperty("_supportedState").intValue = (int)SupportedState.Always;
                configuration.FindProperty("_singletonMode").boolValue = false;
                configuration.FindProperty("_activateOnStartup").boolValue = false;
                configuration.FindProperty("_initialiseOnStartup").boolValue = true;
                configuration.ApplyModifiedProperties(); changed = true;
            }
            if (console.KeyConfig == null || console.KeyConfig.ToggleConsoleVisibilityKey.Key != KeyCode.BackQuote)
            {
                const string legacyKeyPath = "Assets/_Generated/GeurtsGameForge/ForgeConsoleKeys.asset";
                string keyPath = File.Exists(legacyKeyPath) || File.Exists(legacyKeyPath + ".meta") || !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(legacyKeyPath))
                    ? legacyKeyPath : "Assets/_Generated/GeurtsGameForge/DATA_God_ConsoleKeys.asset";
                Directory.CreateDirectory("Assets/_Generated/GeurtsGameForge"); AssetDatabase.Refresh();
                var keys = AssetDatabase.LoadAssetAtPath<QuantumKeyConfig>(keyPath);
                if (!keys)
                {
                    if (File.Exists(keyPath) || File.Exists(keyPath + ".meta") || AssetDatabase.LoadMainAssetAtPath(keyPath))
                        throw new InvalidOperationException("The generated console key destination is occupied by unrelated content: " + keyPath);
                    keys = console.KeyConfig ? UnityEngine.Object.Instantiate(console.KeyConfig) : ScriptableObject.CreateInstance<QuantumKeyConfig>();
                    keys.name = "DATA_God_ConsoleKeys";
                    AssetDatabase.CreateAsset(keys, keyPath);
                }
                keys.ToggleConsoleVisibilityKey = KeyCode.BackQuote; keys.ShowConsoleKey = KeyCode.None; keys.HideConsoleKey = KeyCode.None;
                EditorUtility.SetDirty(keys);
                Undo.RecordObject(console, "Assign Forge console keys"); console.KeyConfig = keys; changed = true;
            }
            var bridge = Components<DeveloperConsoleBridge>(scene).FirstOrDefault();
            if (!bridge)
            {
                bridge = Undo.AddComponent<DeveloperConsoleBridge>(console.gameObject);
                changed = true;
            }
            if (new SerializedObject(bridge).FindProperty("_console").objectReferenceValue != console)
            {
                Undo.RecordObject(bridge, "Connect developer console bridge");
                bridge.Configure(console);
                EditorUtility.SetDirty(bridge);
                if (PrefabUtility.IsPartOfPrefabInstance(bridge)) PrefabUtility.RecordPrefabInstancePropertyModifications(bridge);
                changed = true;
            }
            var events = Components<EventSystem>(scene).FirstOrDefault();
            if (!events)
            {
                var instance = new GameObject("CTRL_God_DeveloperConsoleInput", typeof(EventSystem), typeof(InputSystemUIInputModule));
                SceneManager.MoveGameObjectToScene(instance, scene);
                Undo.RegisterCreatedObjectUndo(instance, "Add developer console EventSystem");
                changed = true;
            }
            else if (!events.GetComponent<InputSystemUIInputModule>())
            {
                Undo.AddComponent<InputSystemUIInputModule>(events.gameObject);
                changed = true;
            }
            events = Components<EventSystem>(scene).FirstOrDefault();
            if (events && !events.GetComponent<ForgeEventSystemLifetime>()) { Undo.AddComponent<ForgeEventSystemLifetime>(events.gameObject); changed = true; }
            if (ConfigureConsole != null)
                foreach (Func<QuantumConsole, bool> configure in ConfigureConsole.GetInvocationList()) changed |= configure(console);
            if (changed) { EditorUtility.SetDirty(console); PrefabUtility.RecordPrefabInstancePropertyModifications(console); }
            return changed;
        }
    }
}
