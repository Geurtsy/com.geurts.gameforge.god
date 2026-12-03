// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
namespace Geurts.GameForge.Examples
{
    /// <summary>Tracks one optional capability supplied by the existing God host until this consumer releases it.</summary>
    /// <typeparam name="T">Optional capability contract borrowed from the existing bootstrap-owned registry.</typeparam>
    public sealed class GameCapabilityConnection<T> : IDisposable where T : class
    {
        private readonly BrickRegistry _registry;
        private readonly Action<T> _changed;
        private Action _unsubscribe;
        /// <summary>Publishes the current provider, including null when unavailable, then observes replacements.</summary>
        /// <param name="registry">Existing BrickHost.Current; this connection does not initialize or own God.</param>
        /// <param name="changed">Main-thread callback that replaces the consumer's capability reference.</param>
        public GameCapabilityConnection(BrickRegistry registry, Action<T> changed)
        {
            this._registry = registry ?? throw new ArgumentNullException(nameof(registry));
            this._changed = changed ?? throw new ArgumentNullException(nameof(changed));
            _unsubscribe = registry.Subscribe<CapabilityChanged>(message => { if (message.Contract == typeof(T)) Refresh(); });
            try { Refresh(); } catch { _unsubscribe(); _unsubscribe = null; throw; }
        }
        /// <summary>Publishes the provider currently visible in the existing registry.</summary>
        private void Refresh() { _registry.TryGet<T>(out var value); _changed(value); }
        /// <summary>Unsubscribes once and tells the consumer to release its borrowed reference.</summary>
        public void Dispose() { var release = _unsubscribe; if (release == null) return; _unsubscribe = null; release(); _changed(null); }
    }
}
