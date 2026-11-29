// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        /// <summary>Verifies the registered fallback command against the read-only zero-argument God inventory method.</summary>
        /// <returns>True if the registered command matches the expected method and metadata.</returns>
        private static bool Verified() => QuantumConsoleProcessor.GetAllCommands().Any(command =>
            command.CommandName == AllowedName && command.ParamCount == 0 && !command.HasParamsArgument &&
            command.MethodData == typeof(BrickHost).GetMethod("ListBricks", BindingFlags.Static | BindingFlags.NonPublic) &&
            command.MethodData.GetCustomAttribute<ForgeCommandAttribute>()?.Cheat == false);
        /// <summary>Permits the verified zero-argument God inventory only when the optional policy provider is unavailable.</summary>
        /// <param name="text">Caller-supplied string input selecting the text for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public string Process(string text)
        {
            if (ForgeDiagnostics.CommandPolicyAvailable) return text;
            if (text.Trim() == AllowedName && Verified()) return text;
            throw new InvalidOperationException("Diagnostics is not running. Only the read-only GeurtsGameForge.ListBricks command is available. Enable Diagnostics for classified commands and session-safe gameplay operations.");
        }
        /// <summary>Shows only the verified read-only fallback command while Diagnostics is unavailable.</summary>
        /// <param name="suggestion">Caller-supplied IQcSuggestion input selecting the suggestion for this operation.</param>
        /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool IsSuggestionPermitted(IQcSuggestion suggestion, SuggestionContext context) =>
            ForgeDiagnostics.CommandPolicyAvailable || (suggestion.PrimarySignature == AllowedName && Verified());
    }
}
