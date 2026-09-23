// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Tests
{
    public sealed class ForgeEditorThemeTests
    {
        private sealed class ScopeWindow : EditorWindow
        {
            internal bool Drawn, NestedPreserved, SkinRestored, LabelRestored, ButtonRestored, BorderRestored;
            private ForgeEditorTheme _theme;
            private void OnGUI()
            {
                _theme = _theme ?? new ForgeEditorTheme();
                var skin = GUI.skin; var label = EditorStyles.label.normal.textColor;
                var button = EditorStyles.miniButton.normal.background;
                var liveBorder = EditorStyles.miniButton.border;
                var border = new RectOffset(liveBorder.left, liveBorder.right, liveBorder.top, liveBorder.bottom);
                try
                {
                    using (_theme.Scope())
                    {
                        using (_theme.Scope()) GUILayout.Label("Nested Forge inspector");
                        NestedPreserved = GUI.skin != skin && EditorStyles.label.normal.textColor == ForgeEditorTheme.Text;
                        throw new InvalidOperationException("Intentional drawer exit");
                    }
                }
                catch (InvalidOperationException) { }
                SkinRestored = GUI.skin == skin;
                LabelRestored = EditorStyles.label.normal.textColor == label;
                ButtonRestored = EditorStyles.miniButton.normal.background == button;
                BorderRestored = EditorStyles.miniButton.border.left == border.left && EditorStyles.miniButton.border.right == border.right &&
                    EditorStyles.miniButton.border.top == border.top && EditorStyles.miniButton.border.bottom == border.bottom;
                Drawn = true;
            }
            private void OnDisable() { _theme?.Dispose(); _theme = null; }
        }

        [UnityTest]
        public IEnumerator ThemeRestoresSharedStateAfterNestedDrawerThrows()
        {
            var window = ScriptableObject.CreateInstance<ScopeWindow>(); window.Show();
            try
            {
                for (int frame = 0; frame < 12 && !window.Drawn; frame++) { window.Repaint(); yield return null; }
                Assert.That(window.Drawn, Is.True, "Exercise the actual IMGUI context.");
                Assert.That(window.NestedPreserved, Is.True);
                Assert.That(window.SkinRestored && window.LabelRestored && window.ButtonRestored && window.BorderRestored, Is.True,
                    "Other Unity/vendor windows must retain their original skin and cached style states.");
            }
            finally { window.Close(); }
        }

        [Test]
        public void ToolkitThemeLoadsOnceAndOnlyOnOwnedSubtree()
        {
            var unityRoot = new VisualElement(); var forgeRoot = new VisualElement(); unityRoot.Add(forgeRoot);
            ForgeEditorTheme.ApplyToolkit(forgeRoot); ForgeEditorTheme.ApplyToolkit(forgeRoot);
            Assert.That(forgeRoot.styleSheets.count, Is.EqualTo(1), "The imported USS must resolve through its package path.");
            Assert.That(forgeRoot.ClassListContains(ForgeEditorTheme.RootClass), Is.True);
            Assert.That(unityRoot.styleSheets.count, Is.Zero);
            Assert.That(unityRoot.ClassListContains(ForgeEditorTheme.RootClass), Is.False);
        }
    }
}
