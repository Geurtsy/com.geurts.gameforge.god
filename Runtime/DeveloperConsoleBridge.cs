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
        [Tooltip("Serialized console used by Developer Console Bridge. Retain existing authored identities when changing related settings.")] [Required, ForgeSection("Developer console"), BoxGroup("Developer console/Values", false), SerializeField]
        private QuantumConsole _console;
        [Tooltip("Serialized gameplay input used by Developer Console Bridge. Retain existing authored identities when changing related settings.")] [ForgeSection("Gameplay input"), BoxGroup("Gameplay input/Values", false), SerializeField]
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
        /// <param name="console">Caller-supplied QuantumConsole input selecting the console for this operation.</param>
        public void Configure(QuantumConsole console) { _console = console; BindingsChanged?.Invoke(); }
        /// <summary>Registers one optional presentation accessor. Dispose before its Diagnostics owner stops.</summary>
        /// <param name="provider">Caller-supplied Func&lt;QuantumConsole&gt; input selecting the provider for this operation.</param>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IDisposable RegisterPresentation(Func<QuantumConsole> provider)
        {
            if (provider == null || _provider != null) throw new InvalidOperationException("A console presentation provider is already registered or null.");
            _provider = provider;
            return new ForgeRegistration(() => { if (ReferenceEquals(_provider, provider)) _provider = null; });
        }
        /// <summary>Notifies subscribers that this legacy console binding has become active.</summary>
        private void OnEnable() => BindingsChanged?.Invoke();
        /// <summary>Notifies subscribers that this legacy console binding has become inactive.</summary>
        private void OnDisable() => BindingsChanged?.Invoke();
        /// <summary>Clears the old presentation accessor and observers before Unity starts a new execution context.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetExecutionContext() { _provider = null; BindingsChanged = null; }
    }
}
