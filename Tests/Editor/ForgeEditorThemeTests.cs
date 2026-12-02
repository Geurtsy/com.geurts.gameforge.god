// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Forge Editor Theme behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class ForgeEditorThemeTests
    {
        /// <summary>Hosts a native toolkit callout and controls for theme layout assertions.</summary>
        private sealed class ToolkitLayoutWindow : EditorWindow
        {
            internal TextField Field;
            internal Button Following;
            internal VisualElement Notice;
            internal bool Preclassified;
            /// <summary>Builds the toolkit fixture with the shared theme, scroll container and representative controls.</summary>
            public void CreateGUI()
            {
                if (Preclassified) rootVisualElement.AddToClassList(ForgeEditorTheme.RootClass);
                ForgeEditorTheme.ApplyToolkit(rootVisualElement);
                var scroll = new ScrollView(); scroll.AddToClassList("forge-scroll"); rootVisualElement.Add(scroll);
                Notice = ForgeAuthoringPresentation.Callout("Configuration needs attention before continuing", string.Join(" ", new string[] {
                    "This complete instruction must remain above the editable field even at narrow widths.",
                    "Multiple wrapped lines and the severity icon must reserve their full height.",
                    "Correct the authored value and repeat the explicit check when ready." }), FORGE_AUTHORING_SEVERITY.WARNING);
                scroll.Add(Notice);
                Field = new TextField("A descriptive configuration label") { value = "Retained authoring value" }; scroll.Add(Field);
                Following = new Button { text = "The next action stays separate from the field" }; scroll.Add(Following);
            }
        }

        /// <summary>Verifies preclassified roots reflow in both directions after repeated theme attachment.</summary>
        /// <returns>The rendered Editor validation routine.</returns>
        [UnityTest]
        public IEnumerator PreclassifiedRootReflowsAndPreservesValuesAfterRepeatedThemeAttachment()
        {
            var window = ScriptableObject.CreateInstance<ToolkitLayoutWindow>();
            window.Preclassified = true;
            window.Show();
            try
            {
                ForgeEditorTheme.ApplyToolkit(window.rootVisualElement);
                foreach (float width in new[] { 1000f, 360f, 1000f })
                {
                    window.position = new Rect(40, 40, width, 700);
                    for (int frame = 0; frame < 8; frame++) yield return null;
                    var input = window.Field.Q(className: "unity-text-field__input");
                    Assert.That(window.Field.value, Is.EqualTo("Retained authoring value"));
                    Assert.That(window.Following.worldBound.yMin, Is.GreaterThanOrEqualTo(window.Field.worldBound.yMax + 7));
                    if (width < ForgeEditorTheme.CompactWidth)
                        Assert.That(window.Field.labelElement.worldBound.yMax, Is.LessThanOrEqualTo(input.worldBound.yMin - 7));
                    else
                        Assert.That(input.worldBound.yMin, Is.LessThan(window.Field.labelElement.worldBound.yMax), "Wide rows must recover their horizontal layout.");
                    LogAssert.NoUnexpectedReceived();
                }
            }
            finally { window.Close(); }
        }

        /// <summary>Exercises narrow and wide native Toolkit layout, complete callouts and field reflow without changing values.</summary>
        /// <returns>The rendered Editor validation routine.</returns>
        [UnityTest]
        public IEnumerator WrappedCalloutAndCompactFieldRemainSeparateAndRetainValues()
        {
            var window = ScriptableObject.CreateInstance<ToolkitLayoutWindow>(); window.Show();
            try
            {
                foreach (float width in new[] { 360f, 1000f, 360f })
                {
                    window.position = new Rect(40, 40, width, 700);
                    for (int frame = 0; frame < 8; frame++) yield return null;
                    Assert.That(window.Field.value, Is.EqualTo("Retained authoring value"));
                    Assert.That(window.Field.worldBound.yMin, Is.GreaterThanOrEqualTo(window.Notice.worldBound.yMax + 15));
                    Assert.That(window.Following.worldBound.yMin, Is.GreaterThanOrEqualTo(window.Field.worldBound.yMax + 7));
                    var input = window.Field.Q(className: "unity-text-field__input");
                    if (width < ForgeEditorTheme.CompactWidth)
                        Assert.That(window.Field.labelElement.worldBound.yMax, Is.LessThanOrEqualTo(input.worldBound.yMin - 7));
                    else
                        Assert.That(input.worldBound.yMin, Is.LessThan(window.Field.labelElement.worldBound.yMax), "Wide rows keep their native horizontal layout.");
                    LogAssert.NoUnexpectedReceived();
                }
            }
            finally { window.Close(); }
        }

        /// <summary>Verifies shared Odin spacing preserves explicit larger gaps and excludes native and vendor members.</summary>
        [Test]
        public void OdinSpacingPreservesExistingAttributesAndOnlyTouchesForgeMembers()
        {
            var processor = new ForgeAuthoringSpacing();
            var member = typeof(ForgeBootstrap).GetField("_loadOnStart", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(member, Is.Not.Null);
            var existing = new PropertySpaceAttribute(5, 2);
            var attributes = new List<Attribute> { existing };
            processor.ProcessChildMemberAttributes(null, member, attributes);
            var spacing = (PropertySpaceAttribute)attributes[0];
            Assert.That(spacing.SpaceBefore, Is.EqualTo(5)); Assert.That(spacing.SpaceAfter, Is.EqualTo(8));
            Assert.That(existing.SpaceAfter, Is.EqualTo(2), "Do not mutate an attribute cached by another drawer.");
            var larger = new PropertySpaceAttribute(5, 24); attributes[0] = larger;
            processor.ProcessChildMemberAttributes(null, member, attributes); Assert.That(attributes[0], Is.SameAs(larger));
            Assert.That(processor.CanProcessChildMemberAttributes(null, typeof(Vector3).GetField("x")), Is.False);
            Assert.That(processor.CanProcessChildMemberAttributes(null, typeof(PropertySpaceAttribute).GetField("SpaceAfter")), Is.False);
            var owner = new GameObject("GO_Forge_SpacingProbe") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                using (var tree = Sirenix.OdinInspector.Editor.PropertyTree.Create(owner.AddComponent<ForgeBootstrap>()))
                {
                    var registered = Sirenix.OdinInspector.Editor.DefaultOdinAttributeProcessorLocator.Instance.GetChildProcessors(tree.RootProperty, member);
                    Assert.That(registered.Any(item => item is ForgeAuthoringSpacing), Is.True, "The real Odin property tree must discover the shared spacing adapter.");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(owner); }
        }
        /// <summary>Exercises a shared IMGUI foldout with a large icon and neighboring field.</summary>
        private sealed class FoldoutLayoutWindow : EditorWindow
        {
            internal bool Drawn, SourcePreserved, FieldLayoutPreserved;
            internal Rect Header, Following;
            internal float RequiredHeight;
            private GUIStyle _style;
            private Texture2D _largeIcon;
            private const string Heading = "Performance overlay — Warning · check configuration\nA long actionable explanation must remain fully visible when this section is collapsed, including its final words.";
            /// <summary>Draws the foldout fixture and records layout metrics and original style properties.</summary>
            private void OnGUI()
            {
                _largeIcon = _largeIcon ?? new Texture2D(256, 256);
                if (_style == null)
                {
                    var source = new GUIStyle(EditorStyles.foldout) { fixedHeight = 22, wordWrap = false };
                    int padding = source.padding.left;
                    _style = ForgeAuthoringPresentation.CreateFoldoutStyle(source);
                    SourcePreserved = source.fixedHeight == 22 && !source.wordWrap && source.padding.left == padding;
                }
                float previousLabelWidth = EditorGUIUtility.labelWidth; int previousIndent = EditorGUI.indentLevel; bool previousHierarchyMode = EditorGUIUtility.hierarchyMode;
                try
                {
                    EditorGUIUtility.hierarchyMode = true; EditorGUIUtility.labelWidth = 80; EditorGUI.indentLevel = 2;
                    ForgeAuthoringPresentation.DrawFoldout(false, new GUIContent(Heading, _largeIcon), _style);
                    FieldLayoutPreserved = EditorGUIUtility.labelWidth == 80 && EditorGUI.indentLevel == 2 && EditorGUIUtility.hierarchyMode;
                }
                finally { EditorGUIUtility.hierarchyMode = previousHierarchyMode; EditorGUIUtility.labelWidth = previousLabelWidth; EditorGUI.indentLevel = previousIndent; }
                if (Event.current.type == EventType.Repaint)
                {
                    Header = GUILayoutUtility.GetLastRect();
                    RequiredHeight = _style.CalcHeight(new GUIContent(Heading), Header.width);
                }
                GUILayout.Button("Following control", GUILayout.Height(24));
                if (Event.current.type == EventType.Repaint) { Following = GUILayoutUtility.GetLastRect(); Drawn = true; }
            }
            /// <summary>Destroys the temporary icon owned by the foldout fixture.</summary>
            private void OnDisable() { if (_largeIcon) DestroyImmediate(_largeIcon); }
        }

        /// <summary>Asserts collapsed Foldout Reserves Wrapped Text Height Without Using Icon Dimensions using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator CollapsedFoldoutReservesWrappedTextHeightWithoutUsingIconDimensions()
        {
            var window = ScriptableObject.CreateInstance<FoldoutLayoutWindow>(); window.Show();
            try
            {
                foreach (float width in new[] { 480f, 1000f })
                {
                    window.position = new Rect(40, 40, width, 500); window.Drawn = false;
                    for (int frame = 0; frame < 15 && !window.Drawn; frame++) { window.Repaint(); yield return null; }
                    Assert.That(window.Drawn, Is.True);
                    Assert.That(window.SourcePreserved, Is.True, "Do not alter the host's cached foldout style.");
                    Assert.That(window.FieldLayoutPreserved, Is.True, "The full-width header must restore the following property's label width and indentation.");
                    Assert.That(window.Header.height, Is.GreaterThanOrEqualTo(window.RequiredHeight - 1));
                    Assert.That(window.Header.height, Is.LessThan(200), "A 256px icon must not inflate the header.");
                    Assert.That(window.Following.yMin, Is.GreaterThanOrEqualTo(window.Header.yMax), "Wrapped findings cannot overlap the next control.");
                }
            }
            finally { window.Close(); }
        }

        /// <summary>Observes which shared IMGUI settings are scoped and restored after nested theme use.</summary>
        private sealed class ScopeWindow : EditorWindow
        {
            internal bool Drawn, NestedPreserved, SkinRestored, LabelRestored, ButtonRestored, BorderRestored, PanelRestored, BoxSpacingApplied, BoxSpacingRestored, ScaledBackgroundApplied, ScaledBackgroundRestored, ListSurfaceApplied, ListSurfaceRestored;
            private ForgeEditorTheme _theme;
            private Texture2D _scaledProbe;
            /// <summary>Activates nested theme scopes and records the state of shared styles before and after disposal.</summary>
            private void OnGUI()
            {
                _theme = _theme ?? new ForgeEditorTheme();
                var skin = GUI.skin; var label = EditorStyles.label.normal.textColor;
                var button = EditorStyles.miniButton.normal.background;
                var panel = EditorStyles.toolbar.normal.background; var panelText = EditorStyles.toolbar.normal.textColor;
                var listStyle = UnityEditorInternal.ReorderableList.defaultBehaviours.boxBackground;
                var listBackground = listStyle.normal.background;
                var liveBorder = EditorStyles.miniButton.border;
                var border = new RectOffset(liveBorder.left, liveBorder.right, liveBorder.top, liveBorder.bottom);
                var box = Sirenix.Utilities.Editor.SirenixGUIStyles.BoxContainer;
                _scaledProbe = _scaledProbe ?? new Texture2D(10, 10) { hideFlags = HideFlags.HideAndDontSave };
                var originalScaled = box.normal.scaledBackgrounds;
                var injectedScaled = new[] { _scaledProbe }; box.normal.scaledBackgrounds = injectedScaled;
                int boxLeft = box.padding.left, boxBottom = box.margin.bottom;
                try
                {
                    using (_theme.Scope())
                    {
                        using (_theme.Scope()) GUILayout.Label("Nested Forge inspector");
                        NestedPreserved = GUI.skin != skin && EditorStyles.label.normal.textColor == ForgeEditorTheme.Text;
                        BoxSpacingApplied = box.padding.left >= 12 && box.padding.top >= 12 && box.margin.bottom >= 16;
                        ScaledBackgroundApplied = box.normal.scaledBackgrounds.Length == 0;
                        ListSurfaceApplied = listStyle.normal.background == _theme.Card.normal.background;
                        throw new InvalidOperationException("Intentional drawer exit");
                    }
                }
                catch (InvalidOperationException) { }
                SkinRestored = GUI.skin == skin;
                LabelRestored = EditorStyles.label.normal.textColor == label;
                ButtonRestored = EditorStyles.miniButton.normal.background == button;
                PanelRestored = EditorStyles.toolbar.normal.background == panel && EditorStyles.toolbar.normal.textColor == panelText;
                BorderRestored = EditorStyles.miniButton.border.left == border.left && EditorStyles.miniButton.border.right == border.right &&
                    EditorStyles.miniButton.border.top == border.top && EditorStyles.miniButton.border.bottom == border.bottom;
                BoxSpacingRestored = box.padding.left == boxLeft && box.margin.bottom == boxBottom;
                ScaledBackgroundRestored = box.normal.scaledBackgrounds.SequenceEqual(injectedScaled);
                box.normal.scaledBackgrounds = originalScaled;
                ListSurfaceRestored = listStyle.normal.background == listBackground;
                Drawn = true;
            }
            /// <summary>Releases the theme and temporary texture used to check style restoration.</summary>
            private void OnDisable() { _theme?.Dispose(); _theme = null; if (_scaledProbe) DestroyImmediate(_scaledProbe); }
        }

        /// <summary>Asserts theme Restores Shared State After Nested Drawer Throws using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator ThemeRestoresSharedStateAfterNestedDrawerThrows()
        {
            var window = ScriptableObject.CreateInstance<ScopeWindow>(); window.Show();
            try
            {
                for (int frame = 0; frame < 12 && !window.Drawn; frame++) { window.Repaint(); yield return null; }
                Assert.That(window.Drawn, Is.True, "Exercise the actual IMGUI context.");
                Assert.That(window.NestedPreserved, Is.True);
                Assert.That(window.BoxSpacingApplied && window.BoxSpacingRestored, Is.True, "Supported Odin box geometry is spacious inside Forge and restored after a drawer throws.");
                Assert.That(window.ScaledBackgroundApplied && window.ScaledBackgroundRestored, Is.True, "High-DPI host textures are cleared inside Forge and restored after a drawer throws.");
                Assert.That(window.ListSurfaceApplied && window.ListSurfaceRestored, Is.True, "Native event/list surfaces match their Forge labels while scoped and preserve their host state afterward.");
                Assert.That(window.SkinRestored && window.LabelRestored && window.ButtonRestored && window.BorderRestored && window.PanelRestored, Is.True,
                    "Other Unity/vendor windows must retain their original skin and cached style states.");
            }
            finally { window.Close(); }
        }

        /// <summary>Asserts toolkit Theme Loads Once And Only On Owned Subtree using isolated fixture state.</summary>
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
