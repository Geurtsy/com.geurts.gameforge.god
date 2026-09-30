// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    public sealed partial class BrickManagerWindow
    {
        private static bool _applyingEditorLayout;
        internal Action ApplyEditorLayoutForTests;
        internal Func<bool> ApplyEditorLayoutOnOpenForTests;
        internal Action<Rect, Rect, bool> EditorLayoutControlsDrawnForTests;

        private void DrawEditorLayoutControls()
        {
            using (new EditorGUILayout.VerticalScope(_frame))
            {
                Rect buttonRect;
                string blocked = EditorLayoutBlockedReason();
                using (new EditorGUI.DisabledScope(blocked != null))
                    if (GUILayout.Button(new GUIContent("Apply Forge layout", blocked ?? "Arrange the Editor using the supplied Forge layout."), GUILayout.Height(28)))
                        Defer(() => ApplyEditorLayout(false));
                buttonRect = GUILayoutUtility.GetLastRect();
                try
                {
                    var settings = DependencyList.ForProject();
                    bool current = settings.ApplyEditorLayoutOnOpen;
                    bool enabled = EditorGUILayout.ToggleLeft(new GUIContent("Apply layout when God opens", "On by default. Applies when you open God from its menu, when the Editor is idle. Restoring a window or reloading scripts does not apply it."), current);
                    if (Event.current.type == EventType.Repaint)
                        EditorLayoutControlsDrawnForTests?.Invoke(buttonRect, GUILayoutUtility.GetLastRect(), current);
                    if (enabled != current) Defer(() => settings.ApplyEditorLayoutOnOpen = enabled);
                }
                catch (Exception error) { EditorGUILayout.HelpBox("Layout setting unavailable: " + error.Message, MessageType.Warning); }
                if (blocked != null) GUILayout.Label(blocked, _small);
            }
        }

        private void RunLayoutOpening()
        {
            if (this == null || _applyingEditorLayout) return;
            try
            {
                if (ApplyEditorLayoutOnOpenForTests?.Invoke() ?? DependencyList.ForProject().ApplyEditorLayoutOnOpen)
                {
                    ApplyEditorLayout(true);
                    return;
                }
            }
            catch (Exception error) { _controller.ReportActionNotice("Layout setting unavailable", error.Message); }
            RunOpeningActions();
        }

        internal static string EditorLayoutBlockedReason()
        {
            if (_applyingEditorLayout) return "The Forge layout is being applied.";
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Exit Play Mode before applying the layout.";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer)
                return "Wait for Unity to finish compiling, importing or building.";
            if (PackageOperations.instance.Busy || DocumentationBridge.IsBusy || BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy ||
                Resources.FindObjectsOfTypeAll<BrickManagerWindow>().Any(window => window._automaticUpdateRunning || window._controller?.Busy == true))
                return "Wait for the current Forge operation to finish, then apply the layout.";
            return null;
        }

        private void ApplyEditorLayout(bool opening)
        {
            string blocked = EditorLayoutBlockedReason();
            if (blocked != null)
            {
                _controller.ReportActionNotice("Layout not applied", blocked);
                if (opening) RunOpeningActions();
                return;
            }
            // Saved layouts contain window fields from another session. Transfer only our current opening state.
            string session = _openingSession, operation = _automaticOperationId;
            var stage = _automaticUpdateStage;
            bool refresh = _openingCatalogueRefreshPending, check = _needsCheck;
            _applyingEditorLayout = true;
            Exception failure = null;
            try
            {
                if (ApplyEditorLayoutForTests != null) ApplyEditorLayoutForTests();
                else ForgeEditorLayout.Apply();
            }
            catch (Exception error) { failure = error.GetBaseException(); }
            finally { _applyingEditorLayout = false; }
            var windows = Resources.FindObjectsOfTypeAll<BrickManagerWindow>();
            var target = windows.FirstOrDefault(window => window == this) ?? windows.FirstOrDefault();
            if (target == null) target = ForgeEditorTheme.OpenWindow<BrickManagerWindow>(new Vector2(560, 440));
            target._openingSession = session;
            target._automaticOperationId = operation;
            target._automaticUpdateStage = stage;
            target._openingCatalogueRefreshPending = refresh;
            target._needsCheck = check;
            target._controller.ReportActionNotice(failure == null ? "Forge layout applied" : "Layout not applied",
                failure == null ? "Editor panels now use the saved Forge layout." : failure.Message);
            // Continue opted-in work on the restored window without applying the layout again.
            if (opening) target.Defer(target.RunOpeningActions);
        }
    }
}
