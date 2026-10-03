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
                GUILayout.Label(ForgeAuthoringPresentation.Header("Selection", _validation), _theme.Small);
                EditorGUI.BeginChangeCheck();
                try { base.OnInspectorGUI(); }
                finally
                {
                    if (EditorGUI.EndChangeCheck()) _validation.Invalidate();
                }
            }
        }

        protected override void OnDisable()
        {
            _validation?.Dispose(); _validation = null;
            _theme?.Dispose(); _theme = null;
            base.OnDisable();
        }
    }

    [CustomEditor(typeof(ForgeBootstrap)), CanEditMultipleObjects]
    internal sealed class ForgeBootstrapEditor : ForgeThemedEditor
    {
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring() { foreach (var item in targets) yield return GodAuthoringRules.Bootstrap((ForgeBootstrap)item); }
    }

    [CustomEditor(typeof(DeveloperConsoleBridge)), CanEditMultipleObjects]
    internal sealed class DeveloperConsoleBridgeEditor : ForgeThemedEditor
    {
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring() { foreach (var item in targets) yield return GodAuthoringRules.ConsoleBridge((DeveloperConsoleBridge)item); }
    }
}
