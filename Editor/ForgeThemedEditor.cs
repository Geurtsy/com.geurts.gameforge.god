// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Reusable theme wrapper that preserves Odin serialization, validation and native inspector interactions.</summary>
    public abstract class ForgeThemedEditor : OdinEditor
    {
        private ForgeEditorTheme _theme;

        /// <summary>Draws this Forge-owned inspector using the common theme without replacing Odin's property tree.</summary>
        public override void OnInspectorGUI()
        {
            _theme = _theme ?? new ForgeEditorTheme();
            using (_theme.Scope())
            using (new EditorGUILayout.VerticalScope(_theme.Card))
            {
                GUILayout.Label("GEURTS  /  GAME FORGE", _theme.Eyebrow);
                base.OnInspectorGUI();
            }
        }

        protected override void OnDisable()
        {
            _theme?.Dispose(); _theme = null;
            base.OnDisable();
        }
    }

    [CustomEditor(typeof(ForgeBootstrap)), CanEditMultipleObjects]
    internal sealed class ForgeBootstrapEditor : ForgeThemedEditor { }

    [CustomEditor(typeof(DeveloperConsoleBridge)), CanEditMultipleObjects]
    internal sealed class DeveloperConsoleBridgeEditor : ForgeThemedEditor { }
}
