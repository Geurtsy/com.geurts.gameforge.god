// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using UnityEngine;

namespace Geurts.GameForge.God
{
    /// <summary>Retains the console's explicitly configured EventSystem across Single scene loads.</summary>
    public sealed class ForgeEventSystemLifetime : MonoBehaviour
    {
        private static ForgeEventSystemLifetime _instance;
        private void Awake()
        {
            if (_instance && _instance != this) { Destroy(gameObject); return; }
            _instance = this; DontDestroyOnLoad(gameObject);
        }
        private void OnDestroy() { if (_instance == this) _instance = null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetExecutionContext() { _instance = null; }
    }
}
