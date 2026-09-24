// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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

        [BoxGroup("Startup"), SerializeField, Tooltip("Automatically load the initial scene when this bootstrap starts.")]
        private bool _loadOnStart = true;

        [BoxGroup("Startup"), Required, SerializeField, Tooltip("Project-relative path of an enabled build scene. Loaded additively so bootstrap services remain available.")]
        private string _initialScenePath = DefaultScenePath;

        public string InitialScenePath => _initialScenePath;
        public bool LoadOnStart => _loadOnStart;

        private IEnumerator Start()
        {
            if (_startupAttempted) yield break;
            _startupAttempted = true;
            if (TryOptionalStartup()) yield break;
            if (!_loadOnStart) yield break;
            if (string.IsNullOrWhiteSpace(_initialScenePath) || _initialScenePath == gameObject.scene.path)
            {
                GodLog.Warning("Bootstrap requires an initial scene other than its own scene. Check Forge Bootstrap in the Inspector.");
                yield break;
            }

            var scene = SceneManager.GetSceneByPath(_initialScenePath);
            if (!scene.isLoaded)
            {
                if (!Application.CanStreamedLevelBeLoaded(_initialScenePath))
                {
                    GodLog.Warning("Bootstrap cannot load " + _initialScenePath + ". Enable it in the current Build Profile scene list.");
                    yield break;
                }
                // Duplicate bootstrap components join an existing native operation rather than start a second load.
                // Keep the native handle even if an initiating coroutine stops; Unity loading cannot be cancelled.
                if (!_initialLoads.TryGetValue(_initialScenePath, out var operation) || operation.isDone)
                {
                    operation = SceneManager.LoadSceneAsync(_initialScenePath, LoadSceneMode.Additive);
                    if (operation == null) { GodLog.Warning("Bootstrap could not begin loading " + _initialScenePath + "."); yield break; }
                    _initialLoads[_initialScenePath] = operation;
                }
                yield return operation;
                scene = SceneManager.GetSceneByPath(_initialScenePath);
            }
            if (scene.isLoaded) SceneManager.SetActiveScene(scene);
        }

        private bool TryOptionalStartup()
        {
            if (BrickHost.Current == null || !BrickHost.Current.TryGet<IForgeSceneStartup>(out var startup)) return false;
            try { return startup.TryHandleStartup(this); }
            catch (Exception error)
            {
                // A failing provider may have begun an uncancellable native operation. Do not start a competing loader.
                ForgeLog.Error("Scene startup provider failed; bootstrap retained. Correct the provider and retry its startup: " + error.Message,
                    FORGE_AUDIENCE.DEVELOPER, this, "GameForge");
                ForgeLog.Exception(error, this, "GameForge");
                return true;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLoads() { _initialLoads.Clear(); }
    }
}
