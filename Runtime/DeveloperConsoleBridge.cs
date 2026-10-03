// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;
using QFSW.QC;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.God
{
    /// <summary>Bootstrap-owned Quantum Console and explicit gameplay input focus coordination. Simulation time continues.</summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class DeveloperConsoleBridge : MonoBehaviour
    {
        [Required, ForgeSection("Developer console"), BoxGroup("Developer console/Values", false), SerializeField, Tooltip("The project's licensed Quantum Console prefab instance.")]
        private QuantumConsole _console;
        [ForgeSection("Gameplay input"), BoxGroup("Gameplay input/Values", false), SerializeField, Tooltip("Additional gameplay action assets paused while the console is open. Active PlayerInput maps are handled automatically.")]
        private InputActionAsset[] _gameplayInput = System.Array.Empty<InputActionAsset>();
        private ForgeInputSuspensionLease _inputLease;
        private static DeveloperConsoleBridge _activeBridge;

        /// <summary>The explicitly configured active Forge console; scene ownership does not use Quantum Console's persistence singleton.</summary>
        public static QuantumConsole CurrentConsole => _activeBridge ? _activeBridge._console : null;

        /// <summary>Assigns a Quantum Console instance during explicit editor setup.</summary>
        public void Configure(QuantumConsole console)
        {
            if (isActiveAndEnabled) OnDisable();
            _console = console;
            if (isActiveAndEnabled) OnEnable();
        }
        private void OnEnable()
        {
            if (!_console) return;
            if (!_activeBridge) _activeBridge = this;
            _console.OnActivate += PauseInput;
            _console.OnDeactivate += ResumeInput;
            Application.logMessageReceivedThreaded += CaptureFallback;
            SceneManager.sceneLoaded += SceneLoaded;
            if (_console.IsActive) PauseInput();
        }
        private void OnDisable()
        {
            if (_activeBridge == this) _activeBridge = null;
            SceneManager.sceneLoaded -= SceneLoaded;
            Application.logMessageReceivedThreaded -= CaptureFallback;
            if (_console) { _console.OnActivate -= PauseInput; _console.OnDeactivate -= ResumeInput; }
            ResumeInput();
        }
        internal static void RestoreLoadedBridges()
        {
            // OnEnable is not repeated when both domain and scene reload are disabled.
            // Rebind existing instances once at the Play boundary without duplicating listeners.
            foreach (var bridge in Object.FindObjectsByType<DeveloperConsoleBridge>())
                if (bridge.isActiveAndEnabled) { bridge.OnDisable(); bridge.OnEnable(); }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetExecutionContext() { _activeBridge = null; }
        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // PlayerInput enables its action map before sceneLoaded. Keep focus across additive startup.
            if (_console && _console.IsActive) PauseInput();
        }
        private void CaptureFallback(string message, string details, LogType type)
        {
            // QC's public async sink is thread-safe. Diagnostics takes over display only while its capture is available.
            if (!ForgeLog.CaptureAvailable) _console.LogToConsoleAsync(message + (type == LogType.Exception ? "\n" + details : ""), type);
        }
        private void PauseInput()
        {
            if (_inputLease == null || _inputLease.IsDisposed) _inputLease = ForgeInputSuspension.Acquire(GameplayMaps());
            else _inputLease.Add(GameplayMaps());
        }
        private IEnumerable<InputActionMap> GameplayMaps()
        {
            foreach (var player in PlayerInput.all) yield return player.currentActionMap;
            foreach (var asset in _gameplayInput)
                if (asset) foreach (var map in asset.actionMaps) yield return map;
        }
        private void ResumeInput()
        {
            try { _inputLease?.Dispose(); }
            finally { _inputLease = null; }
        }
    }
}
