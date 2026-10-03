// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using UnityEngine;

namespace Geurts.GameForge.God
{
    /// <summary>Preserves the authored bootstrap EventSystem identity and prevents duplicate active Forge EventSystems.</summary>
    public sealed class ForgeEventSystemLifetime : MonoBehaviour
    {
        private static ForgeEventSystemLifetime _instance;
        private void Awake()
        {
            if (_instance && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
        }
        private void OnDestroy() { if (_instance == this) _instance = null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetExecutionContext() { _instance = null; }
    }
}
