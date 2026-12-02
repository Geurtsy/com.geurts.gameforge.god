// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Reusable theme wrapper that preserves Odin serialization, validation and native inspector interactions.</summary>
    public abstract class ForgeThemedEditor : OdinEditor
    {
        private ForgeEditorTheme _theme;
        private ForgeAuthoringValidation _validation;
        private bool _helpExpanded;
        private GUIStyle _helpStyle;
        /// <summary>Local purpose, prerequisites, no-code usage, settings, examples, troubleshooting and extension guidance supplied by the owning inspector.</summary>
        protected virtual string Help => null;
        /// <summary>Whether the owning source fields may be edited; local Help and inspection remain available.</summary>
        protected virtual bool AllowEditing => true;

        /// <summary>Override with all selected objects' shared rule results, independently of group/tab expansion.</summary>
        protected virtual IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring()
        {
            foreach (var item in targets) yield return new ForgeAuthoringObjectResult(item ? item.name : "Missing object", FORGE_AUTHORING_STATE.NOT_CHECKED,
                detail: "This inspector has not registered shared authoring rules.");
        }

        /// <summary>Draws this Forge-owned inspector using the common theme without replacing Odin's property tree.</summary>
        public override void OnInspectorGUI()
        {
            _theme = _theme ?? new ForgeEditorTheme();
            if (_validation == null) { _validation = new ForgeAuthoringValidation(EvaluateAuthoring); _validation.Invalidated += Repaint; }
            using (_theme.Scope())
            using (ForgeAuthoringPresentation.Scope(_validation, _theme))
            using (new EditorGUILayout.VerticalScope(_theme.Card))
            {
                GUILayout.Label("GEURTS  /  GAME FORGE", _theme.Eyebrow);
                GUILayout.Space(ForgeEditorTheme.RowGap);
                ForgeAuthoringPresentation.DrawSummary(ForgeAuthoringPresentation.Header("Selection", _validation), _theme.Small);
                GUILayout.Space(ForgeEditorTheme.RowGap);
                if (!string.IsNullOrWhiteSpace(Help))
                {
                    _helpStyle = _helpStyle ?? ForgeAuthoringPresentation.CreateFoldoutStyle(_theme.Foldout);
                    _helpExpanded = ForgeAuthoringPresentation.DrawFoldout(_helpExpanded, new GUIContent("Help"), _helpStyle);
                    GUILayout.Space(ForgeEditorTheme.RowGap);
                    if (_helpExpanded) { GUILayout.Label(Help, _theme.Body); GUILayout.Space(ForgeEditorTheme.SectionGap); }
                }
                EditorGUI.BeginChangeCheck();
                try { using (new EditorGUI.DisabledScope(!AllowEditing)) base.OnInspectorGUI(); }
                finally
                {
                    if (EditorGUI.EndChangeCheck()) _validation.Invalidate();
                }
            }
        }

        /// <summary>Releases cached validation and theme resources before disabling the Odin editor.</summary>
        protected override void OnDisable()
        {
            _validation?.Dispose(); _validation = null;
            _theme?.Dispose(); _theme = null;
            _helpStyle = null;
            base.OnDisable();
        }
    }

    /// <summary>Adds shared Help and authoring validation to retained bootstrap components.</summary>
    [CustomEditor(typeof(ForgeBootstrap)), CanEditMultipleObjects]
    internal sealed class ForgeBootstrapEditor : ForgeThemedEditor
    {
        protected override string Help => "Purpose: retain shared services in the ordinary SCN_BigBang scene and load the initial content scene additively.\n\nPrerequisites and setup: install God and its supported licensed libraries, validate local Commandments, then use Build Forge → Create project setup. Keep SCN_BigBang first in the Windows Build Profile and the selected content scene enabled.\n\nSettings and example: Load On Start controls automatic startup; Initial Scene Path selects the content scene. For example, retain SCN_BigBang and load SCN_DevPlayground. Save scene edits explicitly.\n\nProblems: an empty, self-referencing or disabled initial scene fails with Startup Failure and the authoring findings above. Keep one unambiguous loaded bootstrap.\n\nExtensions: InitialScenePath and LoadOnStart expose authored values; RequireOwnershipScene and CreateRuntimeHost let providers use the same retained scene. The creating owner must destroy its hosts when stopped.";
        /// <summary>Validates each selected retained bootstrap component independently.</summary>
        /// <returns>The current bootstrap authoring results.</returns>
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring() { foreach (var item in targets) yield return GodAuthoringRules.Bootstrap((ForgeBootstrap)item); }
    }

    /// <summary>Applies shared authoring validation to selected developer console bridge components.</summary>
    [CustomEditor(typeof(DeveloperConsoleBridge)), CanEditMultipleObjects]
    internal sealed class DeveloperConsoleBridgeEditor : ForgeThemedEditor
    {
        /// <summary>Validates each selected developer console bridge independently.</summary>
        /// <returns>The current bridge authoring results.</returns>
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring() { foreach (var item in targets) yield return GodAuthoringRules.ConsoleBridge((DeveloperConsoleBridge)item); }
    }
}
