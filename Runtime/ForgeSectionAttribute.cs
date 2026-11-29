// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Sirenix.OdinInspector;

namespace Geurts.GameForge.God
{
    /// <summary>Editor presentation group with a labelled, boxed foldout and shared finding summary. Expansion is Editor state, never game data.</summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    public sealed class ForgeSectionAttribute : PropertyGroupAttribute
    {
        /// <summary>Whether a newly inspected group initially opens; persistent Editor context takes precedence.</summary>
        public bool Expanded { get; }
        /// <summary>Creates a supported Odin group. Distinct child BoxGroup paths can retain more detailed grouping.</summary>
        public ForgeSectionAttribute(string group, bool expanded = true, float order = 0) : base(group, order) { Expanded = expanded; }
        /// <summary>Leaves the expansion value on this declaration intact when Odin combines group attributes.</summary>
        /// <param name="other">The other group declaration supplied by Odin.</param>
        protected override void CombineValuesWith(PropertyGroupAttribute other) { }
    }
}
