// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    public sealed partial class BrickManagerWindow
    {
        internal Action<BrickEntry, bool, bool, string, Rect> ModuleToggleDrawnForTests;

        /// <summary>Displays the module state and applies changes through the dashboard controller when allowed.</summary>
        /// <param name="entry">The installed brick represented by this control.</param>
        private void DrawModuleToggle(BrickEntry entry)
        {
            try
            {
                var display = ReadModuleDisplay(entry);
                if (display.Error != null) { Notice("Module toggle unavailable: " + display.Error, _amber); return; }
                bool current = display.Enabled;
                string reason = _controller.ModuleToggleUnavailableReason(entry);
                bool next;
                using (new EditorGUI.DisabledScope(reason != null))
                    next = EditorGUILayout.ToggleLeft(new GUIContent("Module enabled", "Turn this module on or off without removing its package or settings."), current);
                Rect rect = GUILayoutUtility.GetLastRect();
                if (Event.current.type == EventType.Repaint) ModuleToggleDrawnForTests?.Invoke(entry, current, reason == null, reason, rect);
                if (next != current) Defer(() => { _controller.Toggle(entry, next); ClearSettingsTrees(); Repaint(); });
                if (reason != null) GUILayout.Label(reason, _small);
                else if (!current) GUILayout.Label("Off · package and settings retained", _small);
            }
            catch (Exception error) { Notice("Module toggle unavailable: " + error.Message, _amber); }
        }
    }
}
