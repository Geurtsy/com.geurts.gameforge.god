// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;

namespace Geurts.GameForge.God
{
    /// <summary>Cached native context. Identifiers are opaque; God never calls or initializes a vendor SDK.</summary>
    public sealed class ForgeNativeSessionContext
    {
        public string ProviderId { get; }
        public string ApplicationId { get; }
        public string AccountId { get; }
        public bool Connected { get; }
        /// <summary>Captures independently observed application, account and connection facts.</summary>
        public ForgeNativeSessionContext(string providerId, string applicationId, string accountId, bool connected)
        {
            if (string.IsNullOrWhiteSpace(providerId) || string.IsNullOrWhiteSpace(applicationId) || string.IsNullOrWhiteSpace(accountId))
                throw new ArgumentException("Native provider, application and account identities are required.");
            ProviderId = providerId; ApplicationId = applicationId; AccountId = accountId; Connected = connected;
        }
    }

    /// <summary>Module-owned native driver. Construction is passive; initialization remains in the provider module.</summary>
    public interface IForgeNativeSessionSource : IDisposable
    {
        ForgeNativeSessionContext Context { get; }
        /// <summary>Pumps the already initialized native session and updates its cached context.</summary>
        void Pump();
    }

    /// <summary>Main-thread lifetime arbitration, available through the existing God capability registry.</summary>
    public interface IForgeNativeSessionRegistry
    {
        /// <summary>Borrows an active matching context; a pending or mismatched owner fails visibly.</summary>
        bool TryAcquire(string providerId, string applicationId, out ForgeNativeSessionLease lease);
        /// <summary>Reserves ownership before the module attempts native initialization.</summary>
        ForgeNativeSessionLease Reserve(string ownerId, string providerId, string applicationId, IForgeNativeSessionSource source);
    }

    /// <summary>Resolves the existing God capability without creating another host or initializing any SDK.</summary>
    public static class ForgeNativeSessions
    {
        /// <summary>Requires the retained bootstrap's active managed lifetime registry.</summary>
        public static IForgeNativeSessionRegistry RequireRegistry()
        {
            if (BrickHost.Current != null && BrickHost.Current.TryGet<IForgeNativeSessionRegistry>(out var registry)) return registry;
            throw new InvalidOperationException("Start God in the retained bootstrap before acquiring a native session.");
        }
    }

    /// <summary>One revocable consumer lifetime; releasing a borrower never shuts down its provider.</summary>
    public sealed class ForgeNativeSessionLease : IDisposable
    {
        internal readonly ForgeNativeSessionRegistry Registry;
        internal readonly ForgeNativeSessionRegistry.Entry Entry;
        private readonly List<IDisposable> _dependents = new List<IDisposable>();
        private bool _released;
        public bool IsOwner { get; }
        public bool Available => !_released && Entry.Active;
        public string Reason { get; private set; } = "Native initialization is pending.";
        public ForgeNativeSessionContext Context => Available ? Entry.Context : null;
        public event Action Invalidated;
        /// <summary>Creates a managed lease inside its registry.</summary>
        internal ForgeNativeSessionLease(ForgeNativeSessionRegistry registry, ForgeNativeSessionRegistry.Entry entry, bool owner)
        { Registry = registry; Entry = entry; IsOwner = owner; }
        /// <summary>Publishes successful initialization after the provider verified its real native context.</summary>
        public void Activate() { Registry.Activate(this); Reason = "Native context is available."; }
        /// <summary>Pumps at most once per shared frame token, regardless of the number of consumers.</summary>
        public void Pump(int frame) { Registry.Pump(this, frame); }
        /// <summary>Registers callbacks or transports for disposal before the native driver shuts down.</summary>
        public T Own<T>(T dependent) where T : IDisposable
        {
            if (dependent == null) throw new ArgumentNullException(nameof(dependent));
            Registry.CheckThread();
            if (!Available) throw new InvalidOperationException(Reason);
            _dependents.Add(dependent); return dependent;
        }
        /// <summary>Invalidates first, then closes every dependent despite individual cleanup failures.</summary>
        internal void Close(string reason, List<Exception> failures)
        {
            if (_released) return; _released = true; Reason = reason;
            for (int index = _dependents.Count - 1; index >= 0; index--)
                try { _dependents[index].Dispose(); } catch (Exception error) { failures.Add(error); }
            _dependents.Clear();
            var handlers = Invalidated; Invalidated = null;
            if (handlers != null) foreach (Action handler in handlers.GetInvocationList())
                try { handler(); } catch (Exception error) { failures.Add(error); }
        }
        /// <summary>Releases this borrower, or withdraws all borrowers when this is the native owner.</summary>
        public void Dispose() { Registry.Release(this); }
    }

    /// <summary>Vendor-neutral ownership and callback ordering. It owns no platform-specific initialization code.</summary>
    public sealed class ForgeNativeSessionRegistry : IForgeNativeSessionRegistry, IDisposable
    {
        /// <summary>One provider reservation and its revocable dependents.</summary>
        internal sealed class Entry
        {
            internal string Owner, Provider, Application;
            internal IForgeNativeSessionSource Source;
            internal ForgeNativeSessionContext Context;
            internal readonly List<ForgeNativeSessionLease> Leases = new List<ForgeNativeSessionLease>();
            internal bool Active, Closing, Pumping, HasFrame;
            internal int Frame;
        }
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly int _thread = Thread.CurrentThread.ManagedThreadId;
        private bool _disposed;
        /// <summary>Rejects cross-thread SDK lifetime operations before they reach a provider.</summary>
        internal void CheckThread()
        { if (_thread != Thread.CurrentThread.ManagedThreadId) throw new InvalidOperationException("Native session operations require their owning main thread."); }
        /// <summary>Borrows only a fully activated context with the exact requested application identity.</summary>
        public bool TryAcquire(string providerId, string applicationId, out ForgeNativeSessionLease lease)
        {
            CheckThread(); if (_disposed) throw new ObjectDisposedException(nameof(ForgeNativeSessionRegistry));
            lease = null;
            if (!_entries.TryGetValue(providerId, out var entry)) return false;
            if (!entry.Active || entry.Application != applicationId) throw new InvalidOperationException("The native provider is pending, stopping, or belongs to another application.");
            lease = new ForgeNativeSessionLease(this, entry, false); entry.Leases.Add(lease); return true;
        }
        /// <summary>Claims a provider before module initialization, preventing reentrant or duplicate initialization.</summary>
        public ForgeNativeSessionLease Reserve(string ownerId, string providerId, string applicationId, IForgeNativeSessionSource source)
        {
            CheckThread(); if (_disposed) throw new ObjectDisposedException(nameof(ForgeNativeSessionRegistry));
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (string.IsNullOrWhiteSpace(ownerId) || string.IsNullOrWhiteSpace(providerId) || string.IsNullOrWhiteSpace(applicationId)) throw new ArgumentException("Owner, provider and application identities are required.");
            if (_entries.ContainsKey(providerId)) throw new InvalidOperationException("A native owner already reserved this provider.");
            var entry = new Entry { Owner = ownerId, Provider = providerId, Application = applicationId, Source = source };
            var lease = new ForgeNativeSessionLease(this, entry, true); entry.Leases.Add(lease); _entries.Add(providerId, entry); return lease;
        }
        /// <summary>Verifies the module's observed identity before making its session shareable.</summary>
        internal void Activate(ForgeNativeSessionLease lease)
        {
            CheckThread(); var entry = lease.Entry;
            if (!lease.IsOwner || entry.Closing || entry.Active || !_entries.ContainsKey(entry.Provider)) throw new InvalidOperationException("Only a pending native owner can activate its reservation.");
            var context = entry.Source.Context;
            if (context == null || context.ProviderId != entry.Provider || context.ApplicationId != entry.Application) throw new InvalidOperationException("The initialized native context differs from its reservation.");
            entry.Context = context; entry.Active = true;
        }
        /// <summary>Serializes shared pumps and invalidates all consumers if the driver fails or its identity changes.</summary>
        internal void Pump(ForgeNativeSessionLease lease, int frame)
        {
            CheckThread(); var entry = lease.Entry;
            if (!lease.Available) throw new InvalidOperationException(lease.Reason);
            if (entry.Pumping || entry.HasFrame && entry.Frame == frame) return;
            entry.Frame = frame; entry.HasFrame = true; entry.Pumping = true;
            List<Exception> failures = null;
            try
            {
                entry.Source.Pump();
                if (!entry.Closing)
                {
                    var next = entry.Source.Context;
                    if (next == null || next.ProviderId != entry.Provider || next.ApplicationId != entry.Application || next.AccountId != entry.Context.AccountId)
                        Close(entry, "The native application or account changed; reconnect explicitly.", failures ??= new List<Exception>());
                    else entry.Context = next;
                }
            }
            catch (Exception error) { (failures ??= new List<Exception>()).Add(error); Close(entry, "The native callback pump failed.", failures); }
            finally { entry.Pumping = false; if (entry.Closing) Finish(entry, failures ??= new List<Exception>()); }
            if (failures?.Count > 0) throw new AggregateException("Native session pump or cleanup failed.", failures);
            if (!lease.Available) throw new InvalidOperationException(lease.Reason);
        }
        /// <summary>Releases only one borrower, or withdraws the owner's complete dependent set.</summary>
        internal void Release(ForgeNativeSessionLease lease)
        {
            CheckThread(); var failures = new List<Exception>(); var entry = lease.Entry;
            if (lease.IsOwner) Close(entry, "The native owner stopped; reconnect explicitly.", failures);
            else { lease.Close("This consumer released its native lease.", failures); entry.Leases.Remove(lease); }
            if (failures.Count > 0) throw new AggregateException("Native lease cleanup failed.", failures);
        }
        /// <summary>Closes consumers in reverse order before disposing the native source.</summary>
        private void Close(Entry entry, string reason, List<Exception> failures)
        {
            if (entry.Closing) return; entry.Closing = true; entry.Active = false; entry.Context = null;
            var leases = entry.Leases.ToArray();
            for (int index = leases.Length - 1; index >= 0; index--) leases[index].Close(reason, failures);
            entry.Leases.Clear();
            if (!entry.Pumping) Finish(entry, failures);
        }
        /// <summary>Defers SDK shutdown until an in-flight callback pump has returned.</summary>
        private void Finish(Entry entry, List<Exception> failures)
        {
            var source = entry.Source; entry.Source = null;
            try { source?.Dispose(); } catch (Exception error) { failures.Add(error); }
            finally { _entries.Remove(entry.Provider); }
        }
        /// <summary>Withdraws every provider before the God capability disappears.</summary>
        public void Dispose()
        {
            CheckThread(); if (_disposed) return; _disposed = true;
            var failures = new List<Exception>(); var entries = new List<Entry>(_entries.Values);
            for (int index = entries.Count - 1; index >= 0; index--) Close(entries[index], "God stopped its native-session registry.", failures);
            if (failures.Count > 0) throw new AggregateException("Native registry cleanup failed.", failures);
        }
    }
}
