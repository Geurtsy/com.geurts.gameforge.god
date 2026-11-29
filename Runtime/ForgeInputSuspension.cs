// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Geurts.GameForge.God
{
    /// <summary>Shared ownership of explicitly selected gameplay input maps. Call only on Unity's main thread.</summary>
    public static class ForgeInputSuspension
    {
        /// <summary>Tracks the first owner's enabled state and the number of live leases for a suspended map.</summary>
        private sealed class MapState
        {
            internal int Owners;
            internal bool RestoreEnabled;
        }

        private static readonly Dictionary<InputActionMap, MapState> _maps = new Dictionary<InputActionMap, MapState>();
        private static readonly HashSet<ForgeInputSuspensionLease> _leases = new HashSet<ForgeInputSuspensionLease>();
        private static bool _listening;
        /// <summary>Retained restoration failure, independently visible when logging is unavailable.</summary>
        public static string RestorationFailure { get; private set; }

        /// <summary>Suspends selected maps until every overlapping lease releases them. UI and unrelated maps are untouched.</summary>
        /// <param name="maps">Gameplay maps to suspend, including maps already suspended by another owner.</param>
        /// <returns>An owned lease; dispose when the transition/console closes or its brick stops.</returns>
        public static ForgeInputSuspensionLease Acquire(IEnumerable<InputActionMap> maps)
        {
            if (maps == null) throw new ArgumentNullException(nameof(maps));
            var lease = new ForgeInputSuspensionLease();
            _leases.Add(lease);
            try { lease.Add(maps); }
            catch { lease.Dispose(); throw; }
            return lease;
        }

        /// <summary>Adds a map owner, remembers the initial enabled state, and disables the map.</summary>
        /// <param name="map">The gameplay map added by a lease.</param>
        internal static void Add(InputActionMap map)
        {
            if (!_maps.TryGetValue(map, out var state))
            {
                state = new MapState { RestoreEnabled = map.enabled };
                _maps.Add(map, state);
            }
            state.Owners++;
            if (!_listening)
            {
                InputSystem.onActionChange += ActionChanged;
                _listening = true;
            }
            map.Disable();
        }

        /// <summary>Releases a map owner and restores the original enabled state when the last lease leaves.</summary>
        /// <param name="map">The gameplay map this owner is releasing.</param>
        internal static void Release(InputActionMap map)
        {
            if (!_maps.TryGetValue(map, out var state) || --state.Owners > 0) return;
            _maps.Remove(map);
            if (_maps.Count == 0) StopListening();
            if (state.RestoreEnabled) map.Enable();
        }

        /// <summary>Retains restoration errors for inspection when logging is unavailable.</summary>
        /// <param name="failures">The errors raised while restoring owned maps.</param>
        internal static void RecordRestorationFailure(List<Exception> failures) { RestorationFailure = string.Join("; ", failures.ConvertAll(item => item.Message)); }
        /// <summary>Removes a released lease from the next execution-context reset.</summary>
        /// <param name="lease">The lease whose disposal completed.</param>
        internal static void Forget(ForgeInputSuspensionLease lease) { _leases.Remove(lease); }

        /// <summary>Re-disables suspended gameplay maps that are enabled during an active lease.</summary>
        /// <param name="subject">The input map or action whose state changed.</param>
        /// <param name="change">The Input System notification type.</param>
        private static void ActionChanged(object subject, InputActionChange change)
        {
            // OnEnable in a newly activated scene or a later PlayerInput switch must not defeat another owner's lease.
            if (change != InputActionChange.ActionMapEnabled && change != InputActionChange.ActionEnabled) return;
            var map = subject as InputActionMap ?? (subject as InputAction)?.actionMap;
            if (map != null && _maps.ContainsKey(map)) map.Disable();
        }

        /// <summary>Removes the shared input listener when it is attached.</summary>
        private static void StopListening()
        {
            if (!_listening) return;
            InputSystem.onActionChange -= ActionChanged;
            _listening = false;
        }

        /// <summary>Invalidates previous leases and attempts to restore the maps owned by the previous execution context.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            RestorationFailure = null;
            // Invalidate tokens retained across a no-domain-reload session before restoring the previous map state.
            foreach (var lease in _leases) lease.Invalidate();
            _leases.Clear();
            StopListening();
            var previous = new List<KeyValuePair<InputActionMap, MapState>>(_maps);
            _maps.Clear();
            foreach (var entry in previous)
                if (entry.Value.RestoreEnabled)
                    try { entry.Key.Enable(); }
                    catch (Exception error) { RestorationFailure = "Gameplay input restoration failed: " + error.Message; if (ForgeLog.CaptureAvailable) ForgeLog.Exception(error, null, "GameForge"); }
        }
    }

    /// <summary>A single owner's gameplay-input suspension. Retain the lease and dispose it on every exit path.</summary>
    public sealed class ForgeInputSuspensionLease : IDisposable
    {
        private readonly HashSet<InputActionMap> _maps = new HashSet<InputActionMap>();
        private bool _disposed;
        /// <summary>Creates an empty lease before the shared registry begins attaching maps.</summary>
        internal ForgeInputSuspensionLease() { }

        /// <summary>Whether this lease has been released or invalidated at a Play Mode boundary.</summary>
        public bool IsDisposed => _disposed;

        /// <summary>Adds newly loaded gameplay maps to this lease, ignoring nulls and duplicate entries.</summary>
        /// <param name="maps">Explicit gameplay maps; adding an already disabled shared map still owns a suspension.</param>
        public void Add(IEnumerable<InputActionMap> maps)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(ForgeInputSuspensionLease));
            if (maps == null) throw new ArgumentNullException(nameof(maps));
            foreach (var map in maps)
                if (map != null && _maps.Add(map)) ForgeInputSuspension.Add(map);
            Refresh();
        }

        /// <summary>Reasserts the suspension of this lease's maps, without changing their original restoration state.</summary>
        public void Refresh()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(ForgeInputSuspensionLease));
            foreach (var map in _maps) if (map.enabled) map.Disable();
        }

        /// <summary>Releases this owner's maps once. Only the last owner restores maps enabled before their first suspension.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            List<Exception> failures = null;
            try
            {
                foreach (var map in _maps)
                    try { ForgeInputSuspension.Release(map); }
                    catch (Exception error)
                    {
                        if (failures == null) failures = new List<Exception>();
                        failures.Add(error);
                    }
            }
            finally { _maps.Clear(); ForgeInputSuspension.Forget(this); }
            if (failures != null) { ForgeInputSuspension.RecordRestorationFailure(failures); throw new AggregateException("Some suspended gameplay maps could not be restored.", failures); }
        }

        /// <summary>Marks this lease released and drops map references while shared reset handles restoration.</summary>
        internal void Invalidate() { _disposed = true; _maps.Clear(); }
    }
}
