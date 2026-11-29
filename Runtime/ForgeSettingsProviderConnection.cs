// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;

namespace Geurts.GameForge.God
{
    /// <summary>Connects an optional provider in either startup order using God's existing capability notifications.</summary>
    public sealed class ForgeSettingsProviderConnection : IDisposable
    {
        private readonly BrickContext _context;
        private readonly IForgeSettingsProvider _provider;
        private IDisposable _registration;
        private bool _disposed;
        /// <summary>Owns a connection until the brick stops. Registration does not execute adapters.</summary>
        /// <param name="context">Provider's God lifecycle context.</param>
        /// <param name="provider">Stable owner and immutable descriptor registrations.</param>
        public ForgeSettingsProviderConnection(BrickContext context, IForgeSettingsProvider provider)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
            context.Subscribe<CapabilityChanged>(OnCapabilityChanged);
            context.Own(this);
            Connect();
        }
        /// <summary>Releases the prior registry registration before connecting to a newly available registry.</summary>
        /// <param name="change">The capability notification identifying the registry and its availability.</param>
        private void OnCapabilityChanged(CapabilityChanged change)
        {
            if (_disposed || change.Contract != typeof(IForgeSettingsProviderRegistry)) return;
            _registration?.Dispose(); _registration = null;
            if (change.Available) Connect();
        }
        /// <summary>Registers this provider if a compatible registry exists and the connection is still active.</summary>
        private void Connect()
        {
            if (!_disposed && _registration == null && _context.TryGet<IForgeSettingsProviderRegistry>(out var registry))
                _registration = registry.Register(_provider);
        }
        /// <summary>Withdraws only this owner's registrations, idempotently.</summary>
        public void Dispose()
        { if (_disposed) return; _disposed = true; var registration = _registration; _registration = null; registration?.Dispose(); }
    }
}
