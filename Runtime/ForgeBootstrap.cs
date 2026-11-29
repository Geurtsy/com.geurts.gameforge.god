// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.God
{
    /// <summary>Loads the initial project scene while retaining bootstrap services and the developer console.</summary>
    [DisallowMultipleComponent]
    public sealed class ForgeBootstrap : MonoBehaviour
    {
        public const string DefaultScenePath = "Assets/_Project/Scenes/Test/SCN_DevPlayground.unity";
        private static readonly Dictionary<string, AsyncOperation> _initialLoads = new Dictionary<string, AsyncOperation>(StringComparer.Ordinal);
        private bool _startupAttempted;

        [ForgeSection("Startup"), BoxGroup("Startup/Values", false), SerializeField, Tooltip("Automatically load the initial scene when this bootstrap starts.")]
        private bool _loadOnStart = true;

        [ForgeSection("Startup"), BoxGroup("Startup/Values", false), SerializeField, Tooltip("Project-relative path of an enabled build scene. Loaded additively so bootstrap services remain available.")]
        private string _initialScenePath = DefaultScenePath;

        public string InitialScenePath => _initialScenePath;
        public bool LoadOnStart => _loadOnStart;
        /// <summary>Retained startup failure, readable without an available logging provider.</summary>
        public string StartupFailure { get; private set; }

        /// <summary>Finds the explicitly authored, loaded bootstrap scene that owns application-wide service objects.</summary>
        /// <returns>The ordinary SCN_BigBang scene, or the single loaded scene containing an enabled Forge Bootstrap.</returns>
        /// <exception cref="InvalidOperationException">No unambiguous loaded bootstrap is available.</exception>
        public static Scene RequireOwnershipScene()
        {
            Scene primary = default;
            Scene sole = default;
            int primaryCount = 0, count = 0;
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene scene = SceneManager.GetSceneAt(index);
                if (!scene.isLoaded) continue;
                bool owns = false;
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (ForgeBootstrap bootstrap in root.GetComponentsInChildren<ForgeBootstrap>(true))
                        if (bootstrap.isActiveAndEnabled) owns = true;
                if (!owns) continue;
                sole = scene; count++;
                if (scene.name == "SCN_BigBang") { primary = scene; primaryCount++; }
            }
            if (primaryCount == 1) return primary;
            if (primaryCount == 0 && count == 1) return sole;
            throw new InvalidOperationException(count == 0
                ? "A loaded bootstrap with an enabled Forge Bootstrap is required. Enter Play from SCN_BigBang before starting persistent services."
                : "Bootstrap ownership is ambiguous. Keep one primary SCN_BigBang scene loaded before starting persistent services.");
        }

        /// <summary>Creates a service root in the known ordinary bootstrap scene, even when content is currently active.</summary>
        /// <param name="name">The final role-based name of the new service root.</param>
        /// <returns>A bootstrap-owned root whose creating brick must destroy it when stopped.</returns>
        /// <exception cref="InvalidOperationException">Play Mode or an unambiguous loaded bootstrap is unavailable.</exception>
        public static GameObject CreateRuntimeHost(string name)
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Runtime hosts require Play Mode; use an explicit isolated preview scene for Editor previews.");
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A service root name is required.", nameof(name));
            Scene scene = RequireOwnershipScene();
            var host = new GameObject(name);
            try { SceneManager.MoveGameObjectToScene(host, scene); return host; }
            catch { Destroy(host); throw; }
        }

        /// <summary>Offers startup to the optional scene provider, then loads and activates the configured scene when God owns startup.</summary>
        /// <returns>The native additive scene operation when a load is needed.</returns>
        private IEnumerator Start()
        {
            if (_startupAttempted) yield break;
            _startupAttempted = true;
            if (TryOptionalStartup()) yield break;
            if (!_loadOnStart) yield break;
            if (string.IsNullOrWhiteSpace(_initialScenePath) || _initialScenePath == gameObject.scene.path)
            {
                Fail("Bootstrap requires an initial scene other than its own scene. Check Forge Bootstrap in the Inspector.");
                yield break;
            }

            var scene = SceneManager.GetSceneByPath(_initialScenePath);
            if (!scene.isLoaded)
            {
                if (!Application.CanStreamedLevelBeLoaded(_initialScenePath))
                {
                    Fail("Bootstrap cannot load " + _initialScenePath + ". Enable it in the current Build Profile scene list.");
                    yield break;
                }
                // Duplicate bootstrap components join an existing native operation rather than start a second load.
                // Keep the native handle even if an initiating coroutine stops; Unity loading cannot be cancelled.
                if (!_initialLoads.TryGetValue(_initialScenePath, out var operation) || operation.isDone)
                {
                    operation = SceneManager.LoadSceneAsync(_initialScenePath, LoadSceneMode.Additive);
                    if (operation == null) { Fail("Bootstrap could not begin loading " + _initialScenePath + "."); yield break; }
                    _initialLoads[_initialScenePath] = operation;
                }
                yield return operation;
                scene = SceneManager.GetSceneByPath(_initialScenePath);
            }
            if (scene.isLoaded) SceneManager.SetActiveScene(scene);
        }

        /// <summary>Lets the selected startup provider claim the load and prevents a competing load after a provider failure.</summary>
        /// <returns>True if the provider handled startup or failed after taking control.</returns>
        private bool TryOptionalStartup()
        {
            if (BrickHost.Current == null || !BrickHost.Current.TryGet<IForgeSceneStartup>(out var startup)) return false;
            try { return startup.TryHandleStartup(this); }
            catch (Exception error)
            {
                StartupFailure = "Scene startup provider failed; bootstrap retained. Correct the provider and retry its startup: " + error.Message;
                // A failing provider may have begun an uncancellable native operation. Do not start a competing loader.
                if (ForgeLog.CaptureAvailable) ForgeLog.Exception(error, this, "GameForge");
                return true;
            }
        }

        /// <summary>Retains an actionable startup failure and forwards a warning to available Diagnostics.</summary>
        /// <param name="message">The startup problem and any corrective action.</param>
        private void Fail(string message) { StartupFailure = message; GodLog.Warning(message); }

        /// <summary>Clears previous-context load handles before new bootstrap scenes start.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLoads() { _initialLoads.Clear(); }
    }
}
