// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Geurts.GameForge.God
{
    /// <summary>Coordinates dependency-ordered starts, reverse-ordered stops, and scoped optional cooperation.</summary>
    public sealed class BrickRegistry : IDisposable
    {
        private readonly Dictionary<string, BrickRegistration> _bricks = new Dictionary<string, BrickRegistration>();
        private readonly Dictionary<Type, (string owner, object value)> _capabilities = new Dictionary<Type, (string, object)>();
        private readonly Dictionary<Type, EventListeners> _listeners = new Dictionary<Type, EventListeners>();
        public BrickSettingsStore Settings { get; }
        public IReadOnlyCollection<BrickRegistration> Registrations => _bricks.Values;
        public event Action Changed;
        public string ObserverFailure { get; private set; }

        /// <summary>Identifies one subscription independently of any equal callback registered elsewhere.</summary>
        private sealed class EventSubscription
        {
            internal readonly Delegate Listener;

            /// <summary>Retains the callback for one owned subscription.</summary>
            /// <param name="listener">The listener captured when subscribing.</param>
            internal EventSubscription(Delegate listener) { Listener = listener; }
        }

        /// <summary>Owns a replaceable snapshot for one event contract. An unsubscribe action retains only this listener group.</summary>
        private sealed class EventListeners
        {
            internal EventSubscription[] Snapshot { get; private set; } = Array.Empty<EventSubscription>();

            /// <summary>Appends one registration without changing any in-flight snapshot.</summary>
            /// <param name="listener">The callback to receive future publications.</param>
            /// <returns>An action that releases just this registration.</returns>
            internal Action Add(Delegate listener)
            {
                var subscription = new EventSubscription(listener);
                var next = new EventSubscription[Snapshot.Length + 1];
                Array.Copy(Snapshot, next, Snapshot.Length);
                next[Snapshot.Length] = subscription;
                Snapshot = next;
                return () => Remove(subscription);
            }

            /// <summary>Releases a registration once and keeps retained snapshots valid during dispatch.</summary>
            /// <param name="subscription">The exact registration owned by the unsubscribe action.</param>
            private void Remove(EventSubscription subscription)
            {
                var current = Snapshot;
                int index = Array.IndexOf(current, subscription);
                if (index < 0) return;
                if (current.Length == 1)
                {
                    Snapshot = Array.Empty<EventSubscription>();
                    return;
                }

                var next = new EventSubscription[current.Length - 1];
                Array.Copy(current, 0, next, 0, index);
                Array.Copy(current, index + 1, next, index, current.Length - index - 1);
                Snapshot = next;
            }
        }

        /// <summary>Creates an independent lifecycle coordinator with an explicit settings store.</summary>
        public BrickRegistry(BrickSettingsStore settings) { Settings = settings; }

        /// <summary>Registers one implementation per identity. Duplicate registration leaves the existing instance intact.</summary>
        /// <param name="brick">Caller-supplied IBrick input selecting the brick for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool Register(IBrick brick)
        {
            if (brick == null || !BrickSettingsStore.ValidId(brick.Id)) throw new ArgumentException("Invalid brick identity.");
            if (_bricks.ContainsKey(brick.Id)) return false;
            if (brick is IBrickSettingsValidation validation) Settings.RegisterValidation(brick.Id, validation.ValidateSettingsJson);
            _bricks.Add(brick.Id, new BrickRegistration { Brick = brick, Status = BRICK_STATUS.WAITING_FOR_DEPENDENCY });
            Reconcile();
            return true;
        }

        /// <summary>Stops and unregisters a brick and suspends consumers that require it.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        public void Unregister(string id)
        {
            if (!_bricks.TryGetValue(id, out var item)) return;
            StopDependents(id);
            Stop(item);
            _bricks.Remove(id);
            Settings.RemoveValidation(id);
            Reconcile();
        }

        /// <summary>Returns registration state when the package has supplied an implementation.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        /// <returns>The BrickRegistration result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public BrickRegistration Find(string id) => _bricks.TryGetValue(id, out var item) ? item : null;

        /// <summary>Persists a toggle and performs real startup or shutdown with dependency coordination.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        /// <param name="enabled">Requested enabled preference; provider startup and cleanup retain the owning lifecycle checks.</param>
        public void SetEnabled(string id, bool enabled)
        {
            Settings.SetEnabled(id, enabled);
            Reconcile();
        }

        /// <summary>Retries failed startup explicitly after the underlying issue has been corrected.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        public void Retry(string id)
        {
            if (_bricks.TryGetValue(id, out var item) && item.Status == BRICK_STATUS.FAILED)
                item.Status = BRICK_STATUS.WAITING_FOR_DEPENDENCY;
            Reconcile();
        }

        /// <summary>Applies retained enabled states and starts only when mandatory providers are running.</summary>
        public void Reconcile()
        {
            foreach (var item in _bricks.Values.ToArray())
            {
                try
                {
                    if (item.Brick.Id != BrickHost.GodId && !Settings.Read(item.Brick.Id).enabled)
                    {
                        StopDependents(item.Brick.Id);
                        Stop(item);
                        item.Status = BRICK_STATUS.DISABLED;
                        item.Message = "Disabled; settings retained." + (item.ShutdownFailure == null ? "" : " " + item.ShutdownFailure);
                    }
                    else if (item.Status == BRICK_STATUS.DISABLED) item.Status = BRICK_STATUS.WAITING_FOR_DEPENDENCY;
                }
                catch (Exception error)
                {
                    // Consumers release borrowed services before their provider and its old context stop.
                    // A retry must never replace a still-owned context after configuration admission fails.
                    StopDependents(item.Brick.Id);
                    Stop(item);
                    item.Status = BRICK_STATUS.FAILED;
                    item.Message = error.Message + (item.ShutdownFailure == null ? "" : " " + item.ShutdownFailure);
                }
            }
            for (int pass = 0; pass < _bricks.Count; pass++)
            {
                bool started = false;
                foreach (var item in _bricks.Values.ToArray())
                {
                    if (item.Status != BRICK_STATUS.WAITING_FOR_DEPENDENCY) continue;
                    var missing = (item.Brick.Dependencies ?? Array.Empty<string>()).Where(id => Find(id)?.Status != BRICK_STATUS.RUNNING).ToArray();
                    if (missing.Length > 0) { item.Message = "Waiting for enabled dependencies: " + string.Join(", ", missing); continue; }
                    item.Context = new BrickContext(this, item.Brick.Id);
                    try { item.Brick.Start(item.Context); item.ShutdownFailure = null; item.Status = BRICK_STATUS.RUNNING; item.Message = "Running"; started = true; }
                    catch (Exception error)
                    {
                        Stop(item);
                        item.Status = BRICK_STATUS.FAILED;
                        item.Message = "Startup failed: " + error.Message + (item.ShutdownFailure == null ? "" : " " + item.ShutdownFailure);
                        GodLog.Warning(item.Message);
                    }
                }
                if (!started) break;
            }
            if (Changed != null) foreach (Action observer in Changed.GetInvocationList())
                try { observer(); } catch (Exception error) { ObserverFailure = "Lifecycle observer failed: " + error.Message; GodLog.Warning(ObserverFailure); }
        }

        /// <summary>Stops consumers of a provider after recursively stopping their own consumers.</summary>
        /// <param name="id">The provider whose dependents must stop.</param>
        /// <param name="visited">Shared traversal state that prevents cyclic expansion.</param>
        private void StopDependents(string id, HashSet<string> visited = null)
        {
            visited = visited ?? new HashSet<string>();
            if (!visited.Add(id)) return;
            foreach (var item in _bricks.Values.ToArray())
                if ((item.Brick.Dependencies ?? Array.Empty<string>()).Contains(id))
                { StopDependents(item.Brick.Id, visited); Stop(item); }
        }

        /// <summary>Stops one active brick and releases its context even when shutdown fails.</summary>
        /// <param name="item">The registration whose owned lifecycle is ending.</param>
        private static void Stop(BrickRegistration item)
        {
            if (item.Context == null) return;
            try { item.Brick.Stop(); }
            catch (Exception error) { item.ShutdownFailure = "Shutdown failed for " + item.Brick.Id + ": " + error.Message; GodLog.Warning(item.ShutdownFailure); }
            finally
            {
                try { item.Context.Dispose(); }
                catch (Exception error) { item.ShutdownFailure = (item.ShutdownFailure == null ? "" : item.ShutdownFailure + " ") + "Owned cleanup failed: " + error.GetBaseException().Message; GodLog.Warning(item.ShutdownFailure); }
                finally { item.Context = null; item.Status = BRICK_STATUS.WAITING_FOR_DEPENDENCY; }
            }
        }

        /// <summary>Stops all bricks and clears registrations and subscriptions.</summary>
        public void Dispose()
        {
            foreach (var item in _bricks.Values.ToArray()) { StopDependents(item.Brick.Id); Stop(item); }
            foreach (string id in _bricks.Keys) Settings.RemoveValidation(id);
            _bricks.Clear(); _capabilities.Clear(); _listeners.Clear(); Changed = null;
        }

        /// <summary>Registers a single provider and announces that its contract is available.</summary>
        /// <param name="owner">Package identity that can later withdraw the provider.</param>
        /// <param name="value">The non-null contract implementation.</param>
        /// <typeparam name="T">The capability contract to publish.</typeparam>
        internal void Provide<T>(string owner, T value) where T : class
        {
            if (value == null || _capabilities.ContainsKey(typeof(T))) throw new InvalidOperationException("Capability already provided or null: " + typeof(T).Name);
            _capabilities.Add(typeof(T), (owner, value));
            Publish(new CapabilityChanged(typeof(T), true));
        }
        /// <summary>Withdraws a capability and notifies observers when the requesting owner matches.</summary>
        /// <param name="owner">The package identity claiming ownership of the current registration.</param>
        /// <typeparam name="T">The capability contract to withdraw.</typeparam>
        internal void RemoveCapability<T>(string owner)
        {
            if (_capabilities.TryGetValue(typeof(T), out var entry) && entry.owner == owner)
            { _capabilities.Remove(typeof(T)); Publish(new CapabilityChanged(typeof(T), false)); }
        }
        /// <summary>Resolves an optional running provider without a package reference.</summary>
        /// <param name="value">The T value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <typeparam name="T">Type of the owned value or target required by this operation.</typeparam>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool TryGet<T>(out T value) where T : class
        { value = _capabilities.TryGetValue(typeof(T), out var entry) ? entry.value as T : null; return value != null; }
        /// <summary>Observes shared events until the caller releases the returned unsubscribe action.</summary>
        /// <param name="listener">Main-thread event consumer.</param>
        /// <returns>An idempotent unsubscribe action owned by the caller.</returns>
        /// <typeparam name="T">Type of the owned value or target required by this operation.</typeparam>
        public Action Subscribe<T>(Action<T> listener)
        {
            if (!_listeners.TryGetValue(typeof(T), out var group)) _listeners.Add(typeof(T), group = new EventListeners());
            return group.Add(listener);
        }

        /// <summary>Dispatches to a listener snapshot and records failures without interrupting other listeners.</summary>
        /// <param name="message">The event value to deliver.</param>
        /// <typeparam name="T">The subscribed event contract.</typeparam>
        internal void Publish<T>(T message)
        {
            if (!_listeners.TryGetValue(typeof(T), out var group)) return;
            foreach (var subscription in group.Snapshot)
                try { ((Action<T>)subscription.Listener)(message); } catch (Exception error) { ObserverFailure = "Brick event listener failed: " + error.Message; GodLog.Warning(ObserverFailure); }
        }
    }
}
