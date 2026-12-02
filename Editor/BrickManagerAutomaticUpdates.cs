// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    public sealed partial class BrickManagerWindow
    {
        [SerializeField, HideInInspector, Tooltip("The Editor session in which this window began its catalogue opening action.")]
        private string _openingSession;
        [SerializeField, HideInInspector, Tooltip("A selected catalogue refresh, consumed before starting and never restarted automatically.")]
        private bool _openingCatalogueRefreshPending;
        [NonSerialized] private bool _autoRefreshCatalogueEnabled, _automaticUpdateRunning;
        internal Action<bool, Rect> AutoRefreshToggleDrawnForTests;

        /// <summary>Loads only the read-only catalogue preference; saved update consent has no authority.</summary>
        private void LoadAutomaticUpdateSetting()
        {
            try { _autoRefreshCatalogueEnabled = DependencyList.ForProject().AutoRefreshCatalogueOnOpen; }
            catch (Exception error)
            {
                _autoRefreshCatalogueEnabled = false;
                _controller.ReportActionNotice("Opening options unavailable", error.Message);
            }
        }

        /// <summary>Explains explicit updates and offers the independent catalogue-only opening preference.</summary>
        private void DrawAutomaticUpdateSetting()
        {
            EditorGUILayout.HelpBox("Packages and Commandments update only when you choose Update and confirm. Saved automatic-update preferences no longer authorize updates.", MessageType.Info);
            GUILayout.Space(8);
            bool refresh = EditorGUILayout.ToggleLeft(new GUIContent("Automatically refresh the catalogue", "Refreshes catalogue data when you open God from its menu. Does not check package sources or install updates. Saved separately for this project; off by default."), _autoRefreshCatalogueEnabled);
            AutoRefreshToggleDrawnForTests?.Invoke(_autoRefreshCatalogueEnabled, GUILayoutUtility.GetLastRect());
            if (refresh != _autoRefreshCatalogueEnabled) Defer(() => SetAutomaticCatalogueRefresh(refresh));
            GUILayout.Label("Applies on the next God menu opening • Unity startup stays offline", _small);
        }

        /// <summary>Saves the independent catalogue preference without starting work or changing other settings.</summary>
        /// <param name="enabled">Whether a later deliberate menu opening may refresh catalogue data.</param>
        internal void SetAutomaticCatalogueRefresh(bool enabled)
        {
            try
            {
                DependencyList.ForProject().AutoRefreshCatalogueOnOpen = enabled;
                _autoRefreshCatalogueEnabled = enabled;
                if (!enabled) _openingCatalogueRefreshPending = false;
                Repaint();
            }
            catch (Exception error) { _controller.ReportActionNotice("Catalogue refresh setting not saved", error.Message); }
        }

        private const string OpeningSessionKey = "GeurtsGameForge.God.OpenSession";
        private bool IsCurrentOpening => !string.IsNullOrEmpty(_openingSession) &&
            _openingSession == SessionState.GetString(OpeningSessionKey, "");

        /// <summary>Restores only this session's pending catalogue read; legacy update stages are no longer loaded.</summary>
        private void PrepareOpeningResume()
        {
            if (!IsCurrentOpening)
            {
                _openingCatalogueRefreshPending = false;
                _needsCheck = false;
                return;
            }
            if (!Application.isBatchMode) EditorApplication.delayCall += ResumeOpeningActions;
        }

        /// <summary>Continues a retained catalogue read without checking or changing installed packages.</summary>
        private void ResumeOpeningActions()
        {
            if (this != null && IsCurrentOpening) TickAutomaticUpdates();
        }

        /// <summary>Starts at most one selected catalogue refresh for a deliberate God opening.</summary>
        private void RunOpeningActions()
        {
            string session = SessionState.GetString(OpeningSessionKey, "");
            if (session.Length == 0) { session = Guid.NewGuid().ToString("N"); SessionState.SetString(OpeningSessionKey, session); }
            if (_openingSession != session)
            {
                _openingSession = session;
                _openingCatalogueRefreshPending = _autoRefreshCatalogueEnabled;
            }
            TickAutomaticUpdates();
        }

        /// <summary>Checks the live host lifetime and catalogue-only preference before a read.</summary>
        /// <returns>True while the user-selected catalogue read is still allowed.</returns>
        private bool AutomaticCatalogueRefreshAuthorized() => this != null && _controller != null && !_controller.IsDisposed &&
            _autoRefreshCatalogueEnabled && DependencyList.ForProject().AutoRefreshCatalogueOnOpen;

        /// <summary>Waits for an idle Editor before the selected catalogue read; never schedules update work.</summary>
        /// <returns>Whether this opening has a pending or active catalogue read.</returns>
        private bool TickAutomaticUpdates()
        {
            if (_automaticUpdateRunning) return true;
            if (!_autoRefreshCatalogueEnabled) _openingCatalogueRefreshPending = false;
            if (!_openingCatalogueRefreshPending) return false;
            if (EditorUtility.scriptCompilationFailed)
            {
                _openingCatalogueRefreshPending = false;
                _controller.ReportActionNotice("Catalogue refresh stopped", "Fix Unity script errors, then select Refresh Catalogue.");
                return false;
            }
            if (_controller.Busy || DocumentationBridge.IsBusy) return true;
            _ = RunAutomaticUpdatesAsync();
            return true;
        }

        /// <summary>Consumes the catalogue read once and reports its actual result, without any update continuation.</summary>
        /// <returns>The completion of the catalogue-only read.</returns>
        private async Task RunAutomaticUpdatesAsync()
        {
            _automaticUpdateRunning = true;
            var controller = _controller;
            try
            {
                // Consume before awaiting: a reload cannot restart a request already begun.
                if (!_openingCatalogueRefreshPending) return;
                _openingCatalogueRefreshPending = false;
                if (!AutomaticCatalogueRefreshAuthorized()) return;
                await controller.RefreshCatalogue();
                if (this == null || controller.IsDisposed) return;
                if (controller.Catalogue.Failed || controller.Catalogue.Cancelled)
                    controller.ReportActionNotice("Automatic catalogue refresh failed", controller.Catalogue.Message + " Select Refresh Catalogue to retry.");
            }
            catch (Exception error)
            {
                if (!controller.IsDisposed) controller.ReportActionNotice("Catalogue refresh needs attention", error.Message);
            }
            finally { _automaticUpdateRunning = false; if (this != null) Repaint(); }
        }
    }
}
