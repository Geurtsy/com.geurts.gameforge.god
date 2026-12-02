// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Shared measured or indeterminate progress presentation for God-owned Editor views.</summary>
    internal sealed class ForgeProgressBar : VisualElement
    {
        internal const float Height = 34;
        private readonly Label _stage, _percentage;
        private readonly VisualElement _track, _fill;
        private IVisualElementScheduledItem _animation;
        private float? _fraction;
        private bool _working;

        /// <summary>Builds the shared progress element and owns its panel-dependent animation callbacks.</summary>
        internal ForgeProgressBar()
        {
            name = "forge_progress";
            style.flexShrink = 0;
            style.paddingLeft = style.paddingRight = 16;
            style.paddingTop = style.paddingBottom = 10;
            style.backgroundColor = ForgeEditorTheme.Panel;
            var header = new VisualElement(); header.style.flexDirection = FlexDirection.Row;
            _stage = new Label { name = "progress_stage" };
            _stage.style.flexGrow = 1; _stage.style.flexShrink = 1;
            _stage.style.whiteSpace = WhiteSpace.Normal; _stage.style.color = ForgeEditorTheme.Text;
            _percentage = new Label { name = "progress_percentage" };
            _percentage.style.minWidth = 64; _percentage.style.unityTextAlign = TextAnchor.MiddleRight;
            _percentage.style.color = ForgeEditorTheme.Text;
            header.Add(_stage); header.Add(_percentage); Add(header);
            _track = new VisualElement { name = "progress_track" };
            _track.style.height = 10; _track.style.marginTop = 5;
            _track.style.backgroundColor = ForgeEditorTheme.Border;
            _track.style.overflow = Overflow.Hidden;
            _fill = new VisualElement { name = "progress_fill" };
            _fill.style.position = Position.Absolute; _fill.style.top = _fill.style.bottom = 1;
            _track.Add(_fill); Add(_track);
            RegisterCallback<AttachToPanelEvent>(_ => UpdateAnimation());
            RegisterCallback<DetachFromPanelEvent>(_ => _animation?.Pause());
            SetProgress(null, "Ready", false, ForgeEditorTheme.Green);
        }

        /// <summary>Applies the latest stage, fill, label and animation state.</summary>
        /// <param name="fraction">Measured progress, or null when unavailable.</param>
        /// <param name="stage">Current work or outcome text.</param>
        /// <param name="working">Whether an active stage may animate.</param>
        /// <param name="color">Semantic fill color.</param>
        internal void SetProgress(float? fraction, string stage, bool working, Color color)
        {
            _fraction = Normalize(fraction); _working = working;
            _stage.text = stage ?? ""; _percentage.text = Percentage(_fraction, working);
            tooltip = _fraction.HasValue ? stage + " · " + _percentage.text :
                working ? stage + " · Percentage unavailable for this stage." : stage;
            _fill.style.backgroundColor = color;
            UpdateFill(); UpdateAnimation();
        }

        /// <summary>Schedules motion only for an attached and active indeterminate bar.</summary>
        private void UpdateAnimation()
        {
            if (panel != null && _working && !_fraction.HasValue)
            {
                if (_animation == null) _animation = schedule.Execute(UpdateFill).Every(100);
                else _animation.Resume();
            }
            else _animation?.Pause();
        }

        /// <summary>Places the measured fill or the moving segment inside the progress track.</summary>
        private void UpdateFill()
        {
            float width = _fraction ?? (_working ? .24f : 0);
            float left = !_fraction.HasValue && _working ? Mathf.PingPong((float)EditorApplication.timeSinceStartup * .55f, 1) * (1 - width) : 0;
            _fill.style.left = Length.Percent(left * 100);
            _fill.style.width = Length.Percent(width * 100);
        }

        /// <summary>Clamps finite nonnegative measurements to the display range.</summary>
        /// <param name="fraction">Owner-supplied measurement.</param>
        /// <returns>The usable fraction or null for indeterminate input.</returns>
        internal static float? Normalize(float? fraction) => !fraction.HasValue || float.IsNaN(fraction.Value) || float.IsInfinity(fraction.Value) || fraction < 0
            ? (float?)null : Mathf.Clamp01(fraction.Value);
        /// <summary>Formats either the measured percentage or the available activity state.</summary>
        /// <param name="fraction">Owner-supplied measurement.</param>
        /// <param name="working">Whether an indeterminate operation is active.</param>
        /// <returns>The visible value label.</returns>
        internal static string Percentage(float? fraction, bool working)
        {
            var measured = Normalize(fraction);
            return measured.HasValue ? Mathf.FloorToInt(measured.Value * 100) + "%" : working ? "Working" : "—";
        }

        /// <summary>Maps the current documentation message to the concise progress label.</summary>
        /// <param name="message">Latest message from the Commandments service.</param>
        /// <returns>The readable current stage.</returns>
        internal static string DocumentationStage(string message)
        {
            if (message?.StartsWith("Downloaded archive", StringComparison.OrdinalIgnoreCase) == true) return "Archive download complete";
            if (message?.StartsWith("Extracting", StringComparison.OrdinalIgnoreCase) == true) return "Extracting documentation";
            if (message?.StartsWith("Validating", StringComparison.OrdinalIgnoreCase) == true) return "Validating documentation";
            if (message?.StartsWith("Replacing", StringComparison.OrdinalIgnoreCase) == true) return "Installing documentation";
            if (message?.StartsWith("Resolving", StringComparison.OrdinalIgnoreCase) == true ||
                message?.StartsWith("Reading", StringComparison.OrdinalIgnoreCase) == true ||
                message?.StartsWith("Connecting", StringComparison.OrdinalIgnoreCase) == true) return "Checking documentation";
            if (message?.StartsWith("Downloading", StringComparison.OrdinalIgnoreCase) == true) return "Documentation download";
            return "Preparing documentation";
        }

        /// <summary>Computes the IMGUI fill for the same measured or indeterminate state as the Toolkit bar.</summary>
        /// <param name="track">Available progress track rectangle.</param>
        /// <param name="fraction">Measured progress, when supplied.</param>
        /// <param name="working">Whether an indeterminate stage is active.</param>
        /// <param name="time">Editor time used for the moving segment.</param>
        /// <returns>The fill rectangle contained within the track.</returns>
        internal static Rect FillRect(Rect track, float? fraction, bool working, double time)
        {
            var measured = Normalize(fraction);
            float width = track.width * (measured ?? (working ? .24f : 0));
            float left = !measured.HasValue && working ? Mathf.PingPong((float)time * .55f, 1) * (track.width - width) : 0;
            return new Rect(track.x + left, track.y, width, track.height);
        }

        /// <summary>Draws the shared IMGUI stage, percentage or activity state and fill inside its reserved rectangle.</summary>
        /// <param name="rect">Allocated progress region.</param>
        /// <param name="fraction">Measured progress, when supplied.</param>
        /// <param name="stage">Text identifying the operation stage.</param>
        /// <param name="working">Whether the operation is active.</param>
        /// <param name="color">Semantic fill color.</param>
        /// <param name="textStyle">Existing shared Editor text style.</param>
        internal static void Draw(Rect rect, float? fraction, string stage, bool working, Color color, GUIStyle textStyle)
        {
            const float valueWidth = 66;
            string value = Percentage(fraction, working);
            var labelRect = new Rect(rect.x, rect.y, Mathf.Max(0, rect.width - valueWidth - 6), 18);
            GUI.Label(labelRect, new GUIContent(stage, stage), textStyle);
            var valueContent = new GUIContent(value, Normalize(fraction).HasValue ? stage + " · " + value : "Percentage unavailable for this stage.");
            float measuredWidth = Mathf.Min(valueWidth, textStyle.CalcSize(valueContent).x);
            GUI.Label(new Rect(rect.xMax - measuredWidth, rect.y, measuredWidth, 18), valueContent, textStyle);
            var track = new Rect(rect.x, rect.y + 23, rect.width, 10);
            EditorGUI.DrawRect(track, ForgeEditorTheme.Border);
            track = new Rect(track.x + 1, track.y + 1, Mathf.Max(0, track.width - 2), track.height - 2);
            EditorGUI.DrawRect(FillRect(track, fraction, working, EditorApplication.timeSinceStartup), color);
        }
    }
}
