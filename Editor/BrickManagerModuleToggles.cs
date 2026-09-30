// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    public sealed partial class BrickManagerWindow
    {
        internal Action<BrickEntry, bool, bool, string, Rect> ModuleToggleDrawnForTests;

        private void DrawModuleToggle(BrickEntry entry)
        {
            try
            {
                bool current = _controller.ModuleEnabled(entry);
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
