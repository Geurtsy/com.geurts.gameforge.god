// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using UnityEngine;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>One status palette for update cards and required dependencies.</summary>
    internal static class DashboardColours
    {
        internal static readonly Color Ready = ForgeEditorTheme.Green;
        internal static readonly Color Attention = ForgeEditorTheme.Warning;
        internal static readonly Color Working = ForgeEditorTheme.Green;
        internal static readonly Color Failed = ForgeEditorTheme.Error;
        internal static readonly Color Unknown = ForgeEditorTheme.Muted;
        /// <summary>Creates a faint background tint from the specified accent.</summary>
        /// <param name="accent">The source RGB color.</param>
        /// <returns>The accent with low opacity.</returns>
        internal static Color Tint(Color accent) => new Color(accent.r, accent.g, accent.b, .09f);
    }
}
