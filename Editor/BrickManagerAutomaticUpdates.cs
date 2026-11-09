// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    public sealed partial class BrickManagerWindow
    {
        private enum AUTO_UPDATE_STAGE { NONE, CHECK_PACKAGES, WAIT_FOR_PACKAGES, DOCUMENTATION }
        [SerializeField, HideInInspector, Tooltip("The Editor session in which this window began its opening actions; prevents repeating on script reload.")]
        private string _openingSession;
        [SerializeField, HideInInspector, Tooltip("Pending opted-in opening work, retained while package updates reload scripts.")]
        private AUTO_UPDATE_STAGE _automaticUpdateStage;
        [SerializeField, HideInInspector, Tooltip("The specific automatic package group owned by this opening; other user operations are never cancelled by its checkbox.")]
        private string _automaticOperationId;
        [SerializeField, HideInInspector, Tooltip("A catalogue refresh selected for this opening; retained on reload until it starts, and never restarted automatically.")]
        private bool _openingCatalogueRefreshPending;
        [NonSerialized] private bool _autoUpdateEnabled, _autoRefreshCatalogueEnabled, _automaticUpdateRunning;
        [NonSerialized] private double _automaticIdleUntil;
        internal Action<bool, Rect> AutoUpdateToggleDrawnForTests;
        internal Action<bool, Rect> AutoRefreshToggleDrawnForTests;
        internal Func<bool> ConfirmAutoUpdateForTests;
        internal Func<Task> AutomaticDocumentationForTests;

        internal const string AutoUpdateConsent = "Whenever you open Game Forge God from its menu, check and update installed Geurts packages, including God, then check and update documentation content. The separate catalogue-refresh checkbox controls whether the catalogue is refreshed first; otherwise cached catalogue data is used. Restoring the window at Unity startup does not start this work. Unity may reload scripts. Local development packages and compatibility warnings still require manual review.\n\n" +
            "Commandments updates replace these four managed targets:\n" +
            "GeurtsGameForgeCommandments/ (entire folder)\n.github/copilot-instructions.md\n.github/instructions/geurts-unity.instructions.md\n.github/instructions/geurts-game-design.instructions.md\n\n" +
            "Local changes in those targets will be overwritten and lost, with no backup or rollback. Docs/GameDesign/ and every unlisted path remain untouched. Commandments tools are included in God; an older Companion must be transitioned before content updates.\n\n" +
            "This project setting starts on the next opening. Uncheck it to stop future automatic work; an active Unity package request must finish.";

        private void LoadAutomaticUpdateSetting()
        {
            try
            {
                var settings = DependencyList.ForProject();
                _autoUpdateEnabled = settings.AutoUpdateOnOpen;
                _autoRefreshCatalogueEnabled = settings.AutoRefreshCatalogueOnOpen;
            }
            catch (Exception error)
            {
                _autoUpdateEnabled = _autoRefreshCatalogueEnabled = false;
                _controller.ReportActionNotice("Opening options unavailable", error.Message);
            }
        }

        private void DrawAutomaticUpdateSetting()
        {
            bool enabled = EditorGUILayout.ToggleLeft(new GUIContent("Automatically update packages and documentation", "Checks and updates installed bricks and managed documentation when you open God from its menu. Saved for this project; off by default."), _autoUpdateEnabled);
            AutoUpdateToggleDrawnForTests?.Invoke(_autoUpdateEnabled, GUILayoutUtility.GetLastRect());
            if (enabled != _autoUpdateEnabled) Defer(() => SetAutomaticUpdates(enabled));
            bool refresh = EditorGUILayout.ToggleLeft(new GUIContent("Automatically refresh the catalogue", "Refreshes catalogue data when you open God from its menu. Does not install updates. Saved separately for this project; off by default."), _autoRefreshCatalogueEnabled);
            AutoRefreshToggleDrawnForTests?.Invoke(_autoRefreshCatalogueEnabled, GUILayoutUtility.GetLastRect());
            if (refresh != _autoRefreshCatalogueEnabled) Defer(() => SetAutomaticCatalogueRefresh(refresh));
            GUILayout.Label("Applies on the next God menu opening â€¢ Unity startup stays offline", _small);
        }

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

        internal void SetAutomaticUpdates(bool enabled)
        {
            if (enabled && !(ConfirmAutoUpdateForTests?.Invoke() ?? EditorUtility.DisplayDialog("Enable automatic updates?", AutoUpdateConsent, "Enable automatic updates", "Cancel"))) return;
            try
            {
                DependencyList.ForProject().AutoUpdateOnOpen = enabled;
                _autoUpdateEnabled = enabled;
                if (!enabled)
                {
                    if (_automaticUpdateStage == AUTO_UPDATE_STAGE.WAIT_FOR_PACKAGES && PackageOperations.instance.Busy &&
                        PackageOperations.instance.Record.operationId == _automaticOperationId)
                        PackageOperations.instance.CancelRemaining();
                    _automaticUpdateStage = AUTO_UPDATE_STAGE.NONE;
                }
                Repaint();
            }
            catch (Exception error) { _controller.ReportActionNotice("Auto-update setting not saved", error.Message); }
        }

        private const string OpeningSessionKey = "GeurtsGameForge.God.OpenSession";
        private bool IsCurrentOpening => !string.IsNullOrEmpty(_openingSession) &&
            _openingSession == SessionState.GetString(OpeningSessionKey, "");

        // A restored layout is not a new user opening. Resume only this session's already authorized work.
        private void PrepareOpeningResume()
        {
            if (!IsCurrentOpening)
            {
                _automaticUpdateStage = AUTO_UPDATE_STAGE.NONE;
                _automaticOperationId = null;
                _openingCatalogueRefreshPending = false;
                _needsCheck = false;
                return;
            }
            if (!Application.isBatchMode) EditorApplication.delayCall += ResumeOpeningActions;
        }

        private void ResumeOpeningActions()
        {
            if (this != null && IsCurrentOpening) TickAutomaticUpdates();
        }

        private void RunOpeningActions()
        {
            string session = SessionState.GetString(OpeningSessionKey, "");
            if (session.Length == 0) { session = Guid.NewGuid().ToString("N"); SessionState.SetString(OpeningSessionKey, session); }
            if (_openingSession != session)
            {
                _openingSession = session;
                _openingCatalogueRefreshPending = _autoRefreshCatalogueEnabled;
                _automaticUpdateStage = _autoUpdateEnabled ? AUTO_UPDATE_STAGE.CHECK_PACKAGES : AUTO_UPDATE_STAGE.NONE;
            }
            TickAutomaticUpdates();
        }

        private bool AutomaticUpdatesAuthorized() => this != null && _controller != null && !_controller.IsDisposed &&
            _autoUpdateEnabled && DependencyList.ForProject().AutoUpdateOnOpen;

        private bool AutomaticCatalogueRefreshAuthorized() => this != null && _controller != null && !_controller.IsDisposed &&
            _autoRefreshCatalogueEnabled && DependencyList.ForProject().AutoRefreshCatalogueOnOpen;

        private bool TickAutomaticUpdates()
        {
            if (_automaticUpdateRunning) return true;
            if (!_autoUpdateEnabled) _automaticUpdateStage = AUTO_UPDATE_STAGE.NONE;
            if (!_autoRefreshCatalogueEnabled) _openingCatalogueRefreshPending = false;
            if (_automaticUpdateStage == AUTO_UPDATE_STAGE.NONE && !_openingCatalogueRefreshPending) return false;
            if (EditorUtility.scriptCompilationFailed)
            {
                _automaticUpdateStage = AUTO_UPDATE_STAGE.NONE;
                _openingCatalogueRefreshPending = false;
                _controller.ReportActionNotice("Auto-update stopped", "Fix Unity script errors, then reopen God to try automatic updates again.");
                return false;
            }
            if (_controller.Busy || DocumentationBridge.IsBusy)
            { _automaticIdleUntil = EditorApplication.timeSinceStartup + 2; return true; }
            // Allow package registration, compilation and reload notifications to settle before calling a newly updated companion.
            if (_automaticUpdateStage == AUTO_UPDATE_STAGE.WAIT_FOR_PACKAGES && EditorApplication.timeSinceStartup < _automaticIdleUntil) return true;
            _ = RunAutomaticUpdatesAsync();
            return true;
        }

        private async Task RunAutomaticUpdatesAsync()
        {
            _automaticUpdateRunning = true;
            var controller = _controller;
            try
            {
                if (_openingCatalogueRefreshPending)
                {
                    // Record consumption before the request so reload never restarts a catalogue refresh.
                    _openingCatalogueRefreshPending = false;
                    if (AutomaticCatalogueRefreshAuthorized())
                    {
                        await controller.RefreshCatalogue();
                        if (this == null || controller.IsDisposed) return;
                        if (controller.Catalogue.Failed || controller.Catalogue.Cancelled)
                        {
                            _automaticUpdateStage = AUTO_UPDATE_STAGE.NONE;
                            controller.ReportActionNotice("Automatic catalogue refresh failed", controller.Catalogue.Message + " Select Refresh Catalogue to retry.");
                            return;
                        }
                    }
                }
                if (!AutomaticUpdatesAuthorized()) { _automaticUpdateStage = AUTO_UPDATE_STAGE.NONE; return; }
                if (_automaticUpdateStage == AUTO_UPDATE_STAGE.CHECK_PACKAGES)
                {
                    long before = controller.CheckCompletedUtcTicks;
                    await controller.Check(controller.Entries.FindAll(entry => entry.Installed != null));
                    if (!AutomaticUpdatesAuthorized()) return;
                    if (controller.CheckCompletedUtcTicks <= before || controller.CheckFailed)
                    {
                        _automaticUpdateStage = AUTO_UPDATE_STAGE.NONE;
                        controller.ReportActionNotice("Auto-update stopped", "Installed package checks did not complete successfully. Review Details and retry the check; reopen God to try automatic updates again.");
                        return;
                    }
                    // Persist the next stage before Unity can reload scripts. The package queue already owns resumable jobs.
                    _automaticUpdateStage = AUTO_UPDATE_STAGE.WAIT_FOR_PACKAGES;
                    if (controller.UpdateAutomatically(AutomaticUpdatesAuthorized))
                    { _automaticOperationId = PackageOperations.instance.Record.operationId; _automaticIdleUntil = EditorApplication.timeSinceStartup + 2; return; }
                    if (controller.ActionNoticeUtcTicks > 0 && controller.ActionNoticeHeading != "Automatic packages need review")
                    { _automaticUpdateStage = AUTO_UPDATE_STAGE.NONE; return; }
                    _automaticUpdateStage = AUTO_UPDATE_STAGE.DOCUMENTATION;
                }
                if (_automaticUpdateStage == AUTO_UPDATE_STAGE.WAIT_FOR_PACKAGES)
                {
                    if (PackageOperations.instance.Busy) return;
                    if (PackageOperations.instance.Record.operationId != _automaticOperationId)
                    {
                        _automaticUpdateStage = AUTO_UPDATE_STAGE.NONE;
                        controller.ReportActionNotice("Auto-update stopped", "Another package operation replaced this opening's update group. Its result is retained; reopen God to start a fresh automatic update.");
                        return;
                    }
                    if (PackageOperations.instance.Record.state != OPERATION_STATE.SUCCEEDED)
                    {
                        _automaticUpdateStage = AUTO_UPDATE_STAGE.NONE;
                        controller.ReportActionNotice("Auto-update stopped", "Package updates failed or were cancelled. Review Activity and use Retry when ready. Documentation was not changed.");
                        return;
                    }
                    _automaticUpdateStage = AUTO_UPDATE_STAGE.DOCUMENTATION;
                }
                if (_automaticUpdateStage == AUTO_UPDATE_STAGE.DOCUMENTATION)
                {
                    // A content interruption is reported by the companion, never silently retried after reload.
                    _automaticUpdateStage = AUTO_UPDATE_STAGE.NONE;
                    _needsCheck = false;
                    if (!AutomaticUpdatesAuthorized()) return;
                    if (AutomaticDocumentationForTests != null) await AutomaticDocumentationForTests();
                    else await DocumentationBridge.UpdateContentAutomaticallyAsync(AutomaticUpdatesAuthorized);
                    if (AutomaticUpdatesAuthorized())
                    {
                        bool failed = DocumentationBridge.ContentFailed;
                        string review = controller.ActionNoticeHeading == "Automatic packages need review" ? controller.ActionNoticeMessage + "\n" : "";
                        controller.ReportActionNotice(failed || review.Length > 0 ? "Auto-update needs attention" : "Auto-update complete",
                            review + DocumentationBridge.StatusMessage, failed ? CARD_TONE.RED : review.Length > 0 ? CARD_TONE.ORANGE : CARD_TONE.GREEN);
                    }
                }
            }
            catch (Exception error)
            {
                _automaticUpdateStage = AUTO_UPDATE_STAGE.NONE;
                if (!controller.IsDisposed) controller.ReportActionNotice("Auto-update needs attention", error.Message);
            }
            finally { _automaticUpdateRunning = false; if (this != null) Repaint(); }
        }
    }
}
