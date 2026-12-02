// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Independent per-project preference; no God dependency or managed-documentation write.</summary>
    internal static class DocumentationModule
    {
        internal static string PreferenceKey => KeyForProject(Path.GetDirectoryName(Application.dataPath));
        /// <summary>Builds a project-specific Commandments preference key from the normalized root.</summary>
        /// <param name="root">The Unity project root.</param>
        /// <returns>The EditorPrefs key for this project.</returns>
        internal static string KeyForProject(string root) => "GeurtsGameForge.Documentation.ModuleEnabled." +
            Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToUpperInvariant();
        internal static bool Enabled => EditorPrefs.GetBool(PreferenceKey, true);
        internal static event Action Changed;
        /// <summary>Persists the module preference and notifies status listeners.</summary>
        /// <param name="enabled">Whether the module should be enabled.</param>
        internal static void SetEnabled(bool enabled)
        {
            EditorPrefs.SetBool(PreferenceKey, enabled);
            Changed?.Invoke();
        }
    }
}
