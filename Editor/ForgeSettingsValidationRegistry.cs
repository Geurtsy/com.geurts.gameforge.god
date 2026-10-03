// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Optional owner-provided read-only settings rules. Never invokes a runtime Validate method that may normalize or mutate settings.</summary>
    public static class ForgeSettingsValidationRegistry
    {
        private static readonly Dictionary<Type, Func<object, ForgeAuthoringObjectResult>> Rules = new Dictionary<Type, Func<object, ForgeAuthoringObjectResult>>();
        public static event Action Changed;
        /// <summary>Registers the exact settings type; retain/dispose the lease with the owner's Editor lifetime. A replaced lease cannot remove the newer rule.</summary>
        public static IDisposable Register<T>(Func<T, ForgeAuthoringObjectResult> evaluate) where T : class
        {
            if (evaluate == null) throw new ArgumentNullException(nameof(evaluate));
            Func<object, ForgeAuthoringObjectResult> rule = value => evaluate((T)value);
            Rules[typeof(T)] = rule; Changed?.Invoke();
            return new Registration(typeof(T), rule);
        }
        /// <summary>Reports absent rules explicitly; the owning cache handles unexpected evaluator exceptions.</summary>
        public static ForgeAuthoringObjectResult Evaluate(object settings, string owner)
        {
            if (settings == null) return new ForgeAuthoringObjectResult(owner, FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "Settings are unavailable.");
            if (!Rules.TryGetValue(settings.GetType(), out var rule)) return new ForgeAuthoringObjectResult(owner, FORGE_AUTHORING_STATE.NOT_CHECKED,
                detail: "This settings owner has not registered read-only authoring rules.");
            return rule(settings) ?? new ForgeAuthoringObjectResult(owner, FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "The settings rule returned no result.");
        }
        private sealed class Registration : IDisposable
        {
            private readonly Type _type; private readonly Func<object, ForgeAuthoringObjectResult> _rule; private bool _disposed;
            public Registration(Type type, Func<object, ForgeAuthoringObjectResult> rule) { _type = type; _rule = rule; }
            public void Dispose()
            {
                if (_disposed) return; _disposed = true;
                if (!Rules.TryGetValue(_type, out var current) || current != _rule) return;
                Rules.Remove(_type); Changed?.Invoke();
            }
        }
    }
}
