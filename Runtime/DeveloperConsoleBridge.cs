// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using QFSW.QC;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Geurts.GameForge.God
{
    /// <summary>Passive serialized compatibility record for existing scenes. Diagnostics owns console operation and input focus.
    /// The original script GUID, type and field names are retained; this component subscribes to no logging or console events.</summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class DeveloperConsoleBridge : MonoBehaviour
    {
        [Required, ForgeSection("Developer console"), BoxGroup("Developer console/Values", false), SerializeField]
        private QuantumConsole _console;
        [ForgeSection("Gameplay input"), BoxGroup("Gameplay input/Values", false), SerializeField]
        private InputActionAsset[] _gameplayInput = Array.Empty<InputActionAsset>();
        private static Func<QuantumConsole> _provider;
        /// <summary>Legacy accessor delegates to the available Diagnostics presentation owner, otherwise returns null.</summary>
        public static QuantumConsole CurrentConsole => _provider?.Invoke();
        /// <summary>Existing authored console reference, retained for Diagnostics migration and runtime compatibility.</summary>
        public QuantumConsole ConfiguredConsole => _console;
        /// <summary>Existing authored gameplay action assets, retained without changing serialized references.</summary>
        public InputActionAsset[] GameplayInput => (InputActionAsset[])(_gameplayInput ?? Array.Empty<InputActionAsset>()).Clone();
        /// <summary>Reports lifecycle/configuration changes without supplying any console implementation.</summary>
        public static event Action BindingsChanged;
        /// <summary>Assigns the legacy reference; an installed Diagnostics owner can rebind explicitly.</summary>
        public void Configure(QuantumConsole console) { _console = console; BindingsChanged?.Invoke(); }
        /// <summary>Registers one optional presentation accessor. Dispose before its Diagnostics owner stops.</summary>
        public static IDisposable RegisterPresentation(Func<QuantumConsole> provider)
        {
            if (provider == null || _provider != null) throw new InvalidOperationException("A console presentation provider is already registered or null.");
            _provider = provider;
            return new ForgeRegistration(() => { if (ReferenceEquals(_provider, provider)) _provider = null; });
        }
        private void OnEnable() => BindingsChanged?.Invoke();
        private void OnDisable() => BindingsChanged?.Invoke();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetExecutionContext() { _provider = null; BindingsChanged = null; }
    }
}
