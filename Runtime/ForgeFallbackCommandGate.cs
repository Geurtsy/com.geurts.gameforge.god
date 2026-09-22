// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using System.Reflection;
using QFSW.QC;
using UnityEngine.Scripting;

namespace Geurts.GameForge.God
{
    /// <summary>Keeps the absent/stopped Diagnostics console read-only instead of exposing unchecked vendor mutations.</summary>
    [Preserve]
    public sealed class ForgeFallbackCommandGate : IQcPreprocessor, IQcSuggestionFilter
    {
        private const string AllowedName = "GeurtsGameForge.ListBricks";
        public int Priority => int.MinValue;
        private static bool Verified() => QuantumConsoleProcessor.GetAllCommands().Any(command =>
            command.CommandName == AllowedName && command.ParamCount == 0 && !command.HasParamsArgument &&
            command.MethodData == typeof(BrickHost).GetMethod("ListBricks", BindingFlags.Static | BindingFlags.NonPublic) &&
            command.MethodData.GetCustomAttribute<ForgeCommandAttribute>()?.Cheat == false);
        /// <summary>Permits the verified zero-argument God inventory only when the optional policy provider is unavailable.</summary>
        public string Process(string text)
        {
            if (ForgeDiagnostics.CommandPolicyAvailable) return text;
            if (text.Trim() == AllowedName && Verified()) return text;
            throw new InvalidOperationException("Diagnostics is not running. Only the read-only GeurtsGameForge.ListBricks command is available. Enable Diagnostics for classified commands and session-safe gameplay operations.");
        }
        /// <summary>Shows only the verified read-only fallback command while Diagnostics is unavailable.</summary>
        public bool IsSuggestionPermitted(IQcSuggestion suggestion, SuggestionContext context) =>
            ForgeDiagnostics.CommandPolicyAvailable || (suggestion.PrimarySignature == AllowedName && Verified());
    }
}
