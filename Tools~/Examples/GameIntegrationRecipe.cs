// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
namespace Geurts.GameForge.Examples
{
    /// <summary>Tracks one optional capability supplied by the existing God host until this consumer releases it.</summary>
    public sealed class GameCapabilityConnection<T> : IDisposable where T : class
    {
        private readonly BrickRegistry registry;
        private readonly Action<T> changed;
        private Action unsubscribe;
        /// <summary>Publishes the current provider, including null when unavailable, then observes replacements.</summary>
        /// <param name="registry">Existing BrickHost.Current; this connection does not initialize or own God.</param>
        /// <param name="changed">Main-thread callback that replaces the consumer's capability reference.</param>
        public GameCapabilityConnection(BrickRegistry registry, Action<T> changed)
        {
            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
            this.changed = changed ?? throw new ArgumentNullException(nameof(changed));
            unsubscribe = registry.Subscribe<CapabilityChanged>(message => { if (message.Contract == typeof(T)) Refresh(); });
            try { Refresh(); } catch { unsubscribe(); unsubscribe = null; throw; }
        }
        private void Refresh() { registry.TryGet<T>(out var value); changed(value); }
        /// <summary>Unsubscribes once and tells the consumer to release its borrowed reference.</summary>
        public void Dispose() { var release = unsubscribe; if (release == null) return; unsubscribe = null; release(); changed(null); }
    }
}
