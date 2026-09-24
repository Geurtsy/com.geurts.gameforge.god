// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;
using QFSW.QC;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.God
{
    /// <summary>Persistent Quantum Console and explicit gameplay input focus coordination. Simulation time continues.</summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class DeveloperConsoleBridge : MonoBehaviour
    {
        [Required, BoxGroup("Developer console"), SerializeField, Tooltip("The project's licensed Quantum Console prefab instance.")]
        private QuantumConsole _console;
        [BoxGroup("Gameplay input"), SerializeField, Tooltip("Additional gameplay action assets paused while the console is open. Active PlayerInput maps are handled automatically.")]
        private InputActionAsset[] _gameplayInput = System.Array.Empty<InputActionAsset>();
        private ForgeInputSuspensionLease _inputLease;

        /// <summary>Assigns a Quantum Console instance during explicit editor setup.</summary>
        public void Configure(QuantumConsole console)
        {
            if (isActiveAndEnabled) OnDisable();
            _console = console;
            if (isActiveAndEnabled) OnEnable();
        }
        private void Awake() { if (_console) DontDestroyOnLoad(_console.transform.root.gameObject); }
        private void OnEnable()
        {
            if (!_console) return;
            _console.OnActivate += PauseInput;
            _console.OnDeactivate += ResumeInput;
            Application.logMessageReceivedThreaded += CaptureFallback;
            SceneManager.sceneLoaded += SceneLoaded;
            if (_console.IsActive) PauseInput();
        }
        private void OnDisable()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            Application.logMessageReceivedThreaded -= CaptureFallback;
            if (_console) { _console.OnActivate -= PauseInput; _console.OnDeactivate -= ResumeInput; }
            ResumeInput();
        }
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
