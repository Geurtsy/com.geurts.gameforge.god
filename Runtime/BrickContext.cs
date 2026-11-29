// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;

namespace Geurts.GameForge.God
{
    /// <summary>Scoped services; capabilities and subscriptions are automatically released on shutdown.</summary>
    public sealed class BrickContext : IDisposable
    {
        private readonly BrickRegistry _registry;
        private readonly List<Action> _cleanup = new List<Action>();
        public string Owner { get; }
        public BrickSettingsStore Settings => _registry.Settings;
        /// <summary>Creates a context that owns one brick's registrations and subscriptions.</summary>
        /// <param name="registry">The registry supplying shared services.</param>
        /// <param name="owner">The package identity owning this lifetime.</param>
        internal BrickContext(BrickRegistry registry, string owner) { _registry = registry; Owner = owner; }

        /// <summary>Publishes a shared contract implementation for optional consumers.</summary>
        /// <param name="capability">Caller-supplied T input selecting the capability for this operation.</param>
        /// <typeparam name="T">Type of the owned value or target required by this operation.</typeparam>
        public void Provide<T>(T capability) where T : class
        {
            _registry.Provide(Owner, capability);
            _cleanup.Add(() => _registry.RemoveCapability<T>(Owner));
        }

        /// <summary>Finds an optional capability without requiring its provider package.</summary>
        /// <param name="capability">Caller-supplied T input selecting the capability for this operation.</param>
        /// <typeparam name="T">Type of the owned value or target required by this operation.</typeparam>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool TryGet<T>(out T capability) where T : class => _registry.TryGet(out capability);

        /// <summary>Subscribes until this brick stops.</summary>
        /// <param name="listener">Caller-supplied Action&lt;T&gt; input selecting the listener for this operation.</param>
        /// <typeparam name="T">Type of the owned value or target required by this operation.</typeparam>
        public void Subscribe<T>(Action<T> listener) { _cleanup.Add(_registry.Subscribe(listener)); }

        /// <summary>Publishes an event through God's shared contracts.</summary>
        /// <param name="message">Caller-supplied T input selecting the message for this operation.</param>
        /// <typeparam name="T">Type of the owned value or target required by this operation.</typeparam>
        public void Publish<T>(T message) { _registry.Publish(message); }

        /// <summary>Releases an owned registration automatically when the brick stops.</summary>
        /// <param name="registration">Caller-supplied IDisposable input selecting the registration for this operation.</param>
        public void Own(IDisposable registration) { if (registration == null) throw new ArgumentNullException(nameof(registration)); _cleanup.Add(registration.Dispose); }

        /// <summary>Releases registered capabilities and subscriptions.</summary>
        public void Dispose()
        {
            System.Collections.Generic.List<Exception> failures = null;
            for (int i = _cleanup.Count - 1; i >= 0; i--)
                try { _cleanup[i](); } catch (Exception error) { (failures ??= new System.Collections.Generic.List<Exception>()).Add(error); }
            _cleanup.Clear();
            if (failures != null) throw new AggregateException("Owned registration cleanup failed for " + Owner, failures);
        }
    }

    public readonly struct CapabilityChanged
    {
        public readonly Type Contract;
        public readonly bool Available;
        /// <summary>Describes a capability becoming available or unavailable.</summary>
        public CapabilityChanged(Type contract, bool available) { Contract = contract; Available = available; }
    }
}
