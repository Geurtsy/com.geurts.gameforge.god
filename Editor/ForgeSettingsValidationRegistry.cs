// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Optional owner-provided read-only settings rules. Never invokes a runtime Validate method that may normalize or mutate settings.</summary>
    public static class ForgeSettingsValidationRegistry
    {
        private static readonly Dictionary<Type, Func<object, ForgeAuthoringObjectResult>> _rules = new Dictionary<Type, Func<object, ForgeAuthoringObjectResult>>();
        public static event Action Changed;
        /// <summary>Registers the exact settings type; retain/dispose the lease with the owner's Editor lifetime. A replaced lease cannot remove the newer rule.</summary>
        /// <param name="evaluate">Caller-supplied Func&lt;T, ForgeAuthoringObjectResult&gt; input selecting the evaluate for this operation.</param>
        /// <typeparam name="T">Type of the owned value or target required by this operation.</typeparam>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IDisposable Register<T>(Func<T, ForgeAuthoringObjectResult> evaluate) where T : class
        {
            if (evaluate == null) throw new ArgumentNullException(nameof(evaluate));
            Func<object, ForgeAuthoringObjectResult> rule = value => evaluate((T)value);
            _rules[typeof(T)] = rule; Changed?.Invoke();
            return new Registration(typeof(T), rule);
        }
        /// <summary>Reports absent rules explicitly; the owning cache handles unexpected evaluator exceptions.</summary>
        /// <param name="settings">Caller-supplied object input selecting the settings for this operation.</param>
        /// <param name="owner">Caller-supplied string input selecting the owner for this operation.</param>
        /// <returns>The ForgeAuthoringObjectResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeAuthoringObjectResult Evaluate(object settings, string owner)
        {
            if (settings == null) return new ForgeAuthoringObjectResult(owner, FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "Settings are unavailable.");
            if (!_rules.TryGetValue(settings.GetType(), out var rule)) return new ForgeAuthoringObjectResult(owner, FORGE_AUTHORING_STATE.NOT_CHECKED,
                detail: "This settings owner has not registered read-only authoring rules.");
            return rule(settings) ?? new ForgeAuthoringObjectResult(owner, FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "The settings rule returned no result.");
        }
        /// <summary>Owns one settings validation registration and removes it only while it remains current.</summary>
        private sealed class Registration : IDisposable
        {
            private readonly Type _type; private readonly Func<object, ForgeAuthoringObjectResult> _rule; private bool _disposed;
            /// <summary>Binds a disposable registration to its exact settings type and rule instance.</summary>
            /// <param name="type">The settings type covered by the rule.</param>
            /// <param name="rule">The registered validation callback.</param>
            public Registration(Type type, Func<object, ForgeAuthoringObjectResult> rule) { _type = type; _rule = rule; }
            /// <summary>Removes the owned rule if it is still current and notifies listeners.</summary>
            public void Dispose()
            {
                if (_disposed) return; _disposed = true;
                if (!_rules.TryGetValue(_type, out var current) || current != _rule) return;
                _rules.Remove(_type); Changed?.Invoke();
            }
        }
    }
}
