// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Shared section, finding and adjacent tab-summary presentation. It never changes authored values.</summary>
    public static class ForgeAuthoringPresentation
    {
        [ThreadStatic] private static ForgeAuthoringValidation _current;
        public static ForgeAuthoringValidation Current => _current;
        /// <summary>Binds an owning inspector/property tree to its cached findings for this draw only.</summary>
        /// <param name="validation">Caller-supplied ForgeAuthoringValidation input selecting the validation for this operation.</param>
        /// <param name="theme">Caller-supplied ForgeEditorTheme input selecting the theme for this operation.</param>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IDisposable Scope(ForgeAuthoringValidation validation, ForgeEditorTheme theme = null) => new ValidationScope(validation, theme);
        /// <summary>Carries the previous authoring validation and theme state through a nested presentation scope.</summary>
        private sealed class ValidationScope : IDisposable
        {
            private readonly ForgeAuthoringValidation _previous;
            private readonly ForgeEditorTheme _previousTheme;
            private bool _disposed;
            /// <summary>Refreshes the active validation and installs it with the current section theme.</summary>
            /// <param name="current">The validation session for the current draw.</param>
            /// <param name="theme">The theme selected for the current draw.</param>
            public ValidationScope(ForgeAuthoringValidation current, ForgeEditorTheme theme) { _previous = _current; _previousTheme = ForgeSectionTheme.Current; current?.Refresh(); _current = current; ForgeSectionTheme.Current = theme; }
            /// <summary>Restores the previous authoring validation and theme state once.</summary>
            public void Dispose() { if (_disposed) return; _disposed = true; _current = _previous; ForgeSectionTheme.Current = _previousTheme; }
        }
        /// <summary>Resolves the selected asset icon for Editor presentation without changing the asset.</summary>
        /// <param name="severity">Caller-supplied FORGE_AUTHORING_SEVERITY input selecting the severity for this operation.</param>
        /// <returns>The Texture result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static Texture Icon(FORGE_AUTHORING_SEVERITY severity) => EditorGUIUtility.IconContent(severity == FORGE_AUTHORING_SEVERITY.ERROR ? "console.erroricon.sml" : severity == FORGE_AUTHORING_SEVERITY.WARNING ? "console.warnicon.sml" : "console.infoicon.sml").image;

        /// <summary>Reserves the complete wrapped heading height while keeping a severity icon at its native readable size.</summary>
        /// <param name="heading">Visible text, tooltip and optional severity icon.</param>
        /// <param name="style">The owner's cached wrapping text style.</param>
        public static void DrawSummary(GUIContent heading, GUIStyle style)
        {
            if (heading == null) throw new ArgumentNullException(nameof(heading));
            if (style == null) throw new ArgumentNullException(nameof(style));
            using (new EditorGUILayout.HorizontalScope())
            {
                var iconRect = GUILayoutUtility.GetRect(16, 16, GUILayout.Width(16), GUILayout.Height(16));
                if (heading.image != null && Event.current.type == EventType.Repaint)
                    GUI.DrawTexture(iconRect, heading.image, ScaleMode.ScaleToFit);
                GUILayout.Space(ForgeEditorTheme.RowGap);
                GUILayout.Label(new GUIContent(heading.text, heading.tooltip), style, GUILayout.ExpandWidth(true));
            }
        }

        /// <summary>Creates an owned foldout style with reserved arrow/icon space and height determined by wrapped text.</summary>
        /// <param name="source">The host's themed foldout style. It is never modified.</param>
        /// <returns>A cached style owned by the calling drawer.</returns>
        public static GUIStyle CreateFoldoutStyle(GUIStyle source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return new GUIStyle(source)
            {
                wordWrap = true, fixedHeight = 0, fixedWidth = 0, imagePosition = ImagePosition.TextOnly,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(36, source.padding.right, 3, 3)
            };
        }

        /// <summary>Draws a collapsible section with a bounded severity icon independent of the text layout.</summary>
        /// <param name="expanded">Current expansion state.</param>
        /// <param name="heading">Full evidence text and optional severity icon.</param>
        /// <param name="style">A cached style created through CreateFoldoutStyle.</param>
        /// <returns>The expansion state after native mouse or keyboard interaction.</returns>
        public static bool DrawFoldout(bool expanded, GUIContent heading, GUIStyle style)
        {
            if (heading == null) throw new ArgumentNullException(nameof(heading));
            if (style == null) throw new ArgumentNullException(nameof(style));
            // Large native icon dimensions must never participate in the text's wrapping calculation.
            var text = new GUIContent(heading.text, heading.tooltip);
            var rect = GUILayoutUtility.GetRect(text, style, GUILayout.ExpandWidth(true));
            // Native Foldout paints within labelWidth even when its layout rect spans the full section.
            // Match paint and measurement widths without changing the following property's label layout.
            float previousLabelWidth = EditorGUIUtility.labelWidth;
            int previousIndent = EditorGUI.indentLevel;
            bool previousHierarchyMode = EditorGUIUtility.hierarchyMode;
            bool result;
            try
            {
                EditorGUIUtility.hierarchyMode = false;
                EditorGUIUtility.labelWidth = Mathf.Max(1, rect.width - style.margin.horizontal);
                EditorGUI.indentLevel = 0;
                result = EditorGUI.Foldout(rect, expanded, text, true, style);
            }
            finally { EditorGUIUtility.hierarchyMode = previousHierarchyMode; EditorGUIUtility.labelWidth = previousLabelWidth; EditorGUI.indentLevel = previousIndent; }
            if (heading.image != null && Event.current.type == EventType.Repaint)
                GUI.DrawTexture(new Rect(rect.x + 16, rect.y + 3, 16, 16), heading.image, ScaleMode.ScaleToFit);
            return result;
        }
        /// <summary>Selects the shared authoring accent colour for the current validation state.</summary>
        /// <param name="severity">Caller-supplied FORGE_AUTHORING_SEVERITY input selecting the severity for this operation.</param>
        /// <returns>The Color result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static Color Accent(FORGE_AUTHORING_SEVERITY severity) => severity == FORGE_AUTHORING_SEVERITY.ERROR ? ForgeEditorTheme.Error : severity == FORGE_AUTHORING_SEVERITY.WARNING ? ForgeEditorTheme.Warning : ForgeEditorTheme.Muted;
        /// <summary>Header combines explicit evidence/severity text with a distinct icon, including when collapsed or inactive.</summary>
        /// <param name="title">Caller-supplied string input selecting the title for this operation.</param>
        /// <param name="validation">Caller-supplied ForgeAuthoringValidation input selecting the validation for this operation.</param>
        /// <param name="section">Caller-supplied string input selecting the section for this operation.</param>
        /// <returns>The GUIContent result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static GUIContent Header(string title, ForgeAuthoringValidation validation, string section = null)
        {
            var summary = validation?.Summary(section);
            string text = title + " — " + (summary?.Text ?? "Not checked");
            return new GUIContent(text, Icon(summary?.Severity ?? FORGE_AUTHORING_SEVERITY.INFORMATION));
        }
        /// <summary>Renders actionable per-object findings. Section filtering includes descendants without consulting control expansion.</summary>
        /// <param name="theme">Caller-supplied ForgeEditorTheme input selecting the theme for this operation.</param>
        /// <param name="validation">Caller-supplied ForgeAuthoringValidation input selecting the validation for this operation.</param>
        /// <param name="section">Caller-supplied string input selecting the section for this operation.</param>
        public static void DrawFindings(ForgeEditorTheme theme, ForgeAuthoringValidation validation, string section = null)
        {
            if (validation == null) { theme.Notice("Not checked", "No shared authoring rules are registered for this scope.", ForgeEditorTheme.Muted); return; }
            foreach (var result in validation.Results)
            {
                if (result.State != FORGE_AUTHORING_STATE.CHECKED)
                    theme.Notice(result.Owner + " · " + (result.State == FORGE_AUTHORING_STATE.UNAVAILABLE ? "Unavailable" : "Not checked"), result.Detail, ForgeEditorTheme.Muted);
                foreach (var finding in result.Findings)
                {
                    if (!ForgeAuthoringSummary.Includes(section, finding.Section)) continue;
                    string context = result.Owner + (finding.Field.Length > 0 ? " / " + finding.Field : "");
                    theme.Notice(SeverityLabel(finding.Severity) + " · " + context, finding.Message, Accent(finding.Severity));
                }
            }
        }
        /// <summary>Returns the human-readable label for a structured finding severity.</summary>
        /// <param name="severity">Caller-supplied FORGE_AUTHORING_SEVERITY input selecting the severity for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string SeverityLabel(FORGE_AUTHORING_SEVERITY severity) => severity == FORGE_AUTHORING_SEVERITY.ERROR ? "Error" : severity == FORGE_AUTHORING_SEVERITY.WARNING ? "Warning" : "Information";
        /// <summary>Retains existing severity labels while giving ordinary legacy notices an explicit readable level.</summary>
        /// <param name="title">Caller-supplied string input selecting the title for this operation.</param>
        /// <param name="severity">Caller-supplied FORGE_AUTHORING_SEVERITY input selecting the severity for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string NoticeTitle(string title, FORGE_AUTHORING_SEVERITY severity)
        {
            string level = SeverityLabel(severity); title = title ?? "";
            return title.StartsWith(level, StringComparison.Ordinal) ? title : level + " · " + title;
        }
        /// <summary>Creates a native Toolkit callout using the canonical theme and severity icon; caller owns refresh and navigation.</summary>
        /// <param name="title">Caller-supplied string input selecting the title for this operation.</param>
        /// <param name="message">Caller-supplied string input selecting the message for this operation.</param>
        /// <param name="severity">Caller-supplied FORGE_AUTHORING_SEVERITY input selecting the severity for this operation.</param>
        /// <returns>The VisualElement result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static VisualElement Callout(string title, string message, FORGE_AUTHORING_SEVERITY severity)
        {
            var card = new VisualElement(); card.AddToClassList("forge-card");
            var heading = new VisualElement(); heading.style.flexDirection = FlexDirection.Row;
            var icon = new Image { image = Icon(severity) }; icon.style.width = 20; icon.style.height = 20; icon.style.flexShrink = 0; icon.style.marginRight = ForgeEditorTheme.RowGap; heading.Add(icon);
            var label = new Label(SeverityLabel(severity) + " · " + title); label.style.whiteSpace = WhiteSpace.Normal; label.style.flexShrink = 1; label.style.minWidth = 0; label.style.color = Accent(severity); heading.Add(label);
            heading.style.marginBottom = ForgeEditorTheme.RowGap;
            card.Add(heading); var body = new Label(message); body.style.whiteSpace = WhiteSpace.Normal; body.style.flexShrink = 0; card.Add(body); return card;
        }
    }

    /// <summary>Supported Odin custom grouping keeps headers visible and stores expansion in Odin's Editor context.</summary>
    public sealed class ForgeSectionDrawer : OdinGroupDrawer<ForgeSectionAttribute>
    {
        private GUIStyle _header;
        /// <summary>Resolves nested object groups against their actual parent sections, without treating value-field attributes as extra groups.</summary>
        /// <param name="property">Caller-supplied InspectorProperty input selecting the property for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string SectionPath(InspectorProperty property)
        {
            if (property == null) throw new ArgumentNullException(nameof(property));
            string path = property.Info.GetAttribute<ForgeSectionAttribute>()?.GroupID ?? "";
            var parent = property.Parent;
            while (parent != null)
            {
                if (parent.Info.PropertyType == PropertyType.Group && parent.Info.GetAttribute<ForgeSectionAttribute>() != null)
                {
                    string prefix = SectionPath(parent);
                    if (path == prefix || path.StartsWith(prefix + "/", StringComparison.Ordinal)) return path;
                    return prefix.Length == 0 ? path : prefix + "/" + path;
                }
                parent = parent.Parent;
            }
            return path;
        }
        /// <summary>Draws an Odin section with its persisted expansion choice, property content and inline findings.</summary>
        /// <param name="label">The Odin label supplied for the property.</param>
        protected override void DrawPropertyLayout(GUIContent label)
        {
            var expanded = Property.Context.GetPersistent(this, "ForgeSectionExpanded", Attribute.Expanded);
            string path = SectionPath(Property);
            string title = path.Substring(path.LastIndexOf('/') + 1);
            using (new EditorGUILayout.VerticalScope(ForgeSectionTheme.Current?.Card ?? EditorStyles.helpBox))
            {
                _header = _header ?? ForgeAuthoringPresentation.CreateFoldoutStyle(ForgeSectionTheme.Current?.Foldout ?? EditorStyles.foldout);
                var heading = ForgeAuthoringPresentation.Header(title, ForgeAuthoringPresentation.Current, path);
                expanded.Value = ForgeAuthoringPresentation.DrawFoldout(expanded.Value, heading, _header);
                if (!expanded.Value) return;
                GUILayout.Space(ForgeEditorTheme.RowGap);
                var theme = ForgeSectionTheme.Current;
                if (theme != null) ForgeAuthoringPresentation.DrawFindings(theme, ForgeAuthoringPresentation.Current, path);
                for (int index = 0; index < Property.Children.Count; index++)
                {
                    if (index > 0) GUILayout.Space(ForgeEditorTheme.RowGap);
                    Property.Children[index].Draw();
                }
            }
        }
    }

    /// <summary>Shares the already-owned theme with custom Odin groups; no textures are created per property or repaint.</summary>
    internal static class ForgeSectionTheme
    {
        [ThreadStatic] internal static ForgeEditorTheme Current;
    }
}
