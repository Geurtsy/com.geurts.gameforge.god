// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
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

        [BoxGroup("Startup"), SerializeField, Tooltip("Automatically load the initial scene when this bootstrap starts.")]
        private bool _loadOnStart = true;

        [BoxGroup("Startup"), Required, SerializeField, Tooltip("Project-relative path of an enabled build scene. Loaded additively so bootstrap services remain available.")]
        private string _initialScenePath = DefaultScenePath;

        public string InitialScenePath => _initialScenePath;
        public bool LoadOnStart => _loadOnStart;

        private IEnumerator Start()
        {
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
                // Scene loading belongs to Unity; the coroutine resumes only after activation completes.
                yield return SceneManager.LoadSceneAsync(_initialScenePath, LoadSceneMode.Additive);
                scene = SceneManager.GetSceneByPath(_initialScenePath);
            }
            if (scene.isLoaded) SceneManager.SetActiveScene(scene);
        }
    }
}
