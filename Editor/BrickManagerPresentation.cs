// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;

namespace Geurts.GameForge.God.Editor
{
    public sealed partial class BrickManagerWindow
    {
        private readonly Dictionary<string, ModuleDisplay> _moduleDisplays = new Dictionary<string, ModuleDisplay>();
        private readonly DashboardSummary _dashboardSummary = new DashboardSummary();
        private BrickRegistry _dashboardRegistry;
        private BrickManagerController _displayController;
        private List<BrickEntry> _menuSource;
        private BrickEntry[] _installedMenuEntries;
        private int _menuSourceCount, _editorState = -1;

        /// <summary>Retains a read-only module preference or its failure until its inputs change.</summary>
        internal readonly struct ModuleDisplay
        {
            internal readonly bool Enabled;
            internal readonly string Error;

            /// <summary>Stores observed state without interpreting failures as fresh defaults.</summary>
            internal ModuleDisplay(bool enabled, string error) { Enabled = enabled; Error = error; }
        }

        /// <summary>Reuses dashboard labels while the observed package and lifecycle counts remain stable.</summary>
        internal sealed class DashboardSummary
        {
            private (int Installed, int Available, int Planned) _inventory = (-1, -1, -1);
            private int _running = -1;

            internal string Inventory { get; private set; }
            internal string Lifecycle { get; private set; }
            internal bool HasLocalPackages { get; private set; }

            /// <summary>Reads current rows once and rebuilds only the labels whose counts changed.</summary>
            /// <param name="entries">The dashboard's current package inventory.</param>
            /// <param name="registrations">Current runtime registrations, when a host is present.</param>
            internal void Refresh(List<BrickEntry> entries, IReadOnlyCollection<BrickRegistration> registrations)
            {
                int installed = 0, available = 0, planned = 0;
                bool hasLocalPackages = false;
                foreach (var entry in entries)
                {
                    switch (entry.PackageState)
                    {
                        case PACKAGE_STATE.INSTALLED:
                            installed++;
                            hasLocalPackages |= entry.IsLocal;
                            break;
                        case PACKAGE_STATE.AVAILABLE:
                            available++;
                            break;
                        case PACKAGE_STATE.PLANNED:
                            planned++;
                            break;
                    }
                }

                HasLocalPackages = hasLocalPackages;
                if (_inventory != (installed, available, planned))
                {
                    _inventory = (installed, available, planned);
                    Inventory = installed + " INSTALLED     ·     " + available + " AVAILABLE     ·     " + planned + " PLANNED";
                }

                int running = 0;
                if (registrations != null)
                    foreach (var registration in registrations)
                        if (registration.Status == BRICK_STATUS.RUNNING) running++;
                if (_running != running)
                {
                    _running = running;
                    Lifecycle = running + " RUNNING     ·     UNITY " + UnityEngine.Application.unityVersion;
                }
            }
        }

        /// <summary>Owns the formatted tail of the latest operation history for one dashboard.</summary>
        internal sealed class ActivityHistory
        {
            private const int MaximumEntries = 8;
            private string[] _entries = Array.Empty<string>();

            internal int Count => _entries.Length;
            internal string Text { get; private set; } = "";
            internal string Title { get; private set; } = "";

            /// <summary>Refreshes the recent results when their visible text or order changes.</summary>
            /// <param name="history">Current operation history, which may be missing in a retained record.</param>
            internal void Update(IReadOnlyList<string> history)
            {
                int total = history?.Count ?? 0;
                int count = Math.Min(total, MaximumEntries);
                int start = total - count;
                if (Matches(history, start, count)) return;

                if (count != Count)
                {
                    _entries = count == 0 ? Array.Empty<string>() : new string[count];
                    Title = count == 0 ? "" : "Recent results (" + count + ")";
                }
                if (count == 0)
                {
                    Text = "";
                    return;
                }

                var text = new StringBuilder();
                for (int index = 0; index < count; index++)
                {
                    string entry = history[start + index];
                    _entries[index] = entry;
                    if (index > 0) text.Append('\n');
                    text.Append("• ").Append(entry);
                }
                Text = text.ToString();
            }

            /// <summary>Checks the displayed tail directly without allocating a copy on unchanged passes.</summary>
            /// <param name="history">Latest operation history, including any replaced entries.</param>
            /// <param name="start">First visible history index.</param>
            /// <param name="count">Number of visible results.</param>
            /// <returns>True when the visible tail has the same values in the same order.</returns>
            private bool Matches(IReadOnlyList<string> history, int start, int count)
            {
                if (Count != count) return false;
                for (int index = 0; index < count; index++)
                    if (_entries[index] != history[start + index]) return false;
                return true;
            }
        }

        /// <summary>Reads settings once per invalidation, shared by menu and catalogue drawing.</summary>
        /// <param name="entry">Installed module whose preference is displayed.</param>
        /// <returns>The retained preference or actionable read failure.</returns>
        internal ModuleDisplay ReadModuleDisplay(BrickEntry entry)
        {
            ObserveDashboardRegistry();
            if (_displayController != _controller)
            {
                _displayController = _controller;
                _moduleDisplays.Clear();
            }
            if (!_moduleDisplays.TryGetValue(entry.Id, out var display))
            {
                try { display = new ModuleDisplay(_controller.ModuleEnabled(entry), null); }
                catch (Exception error) { display = new ModuleDisplay(false, error.Message); }
                _moduleDisplays.Add(entry.Id, display);
            }
            return display;
        }

        /// <summary>Invalidates presentation after actual state changes; action guards still read live state.</summary>
        internal void DashboardChanged()
        {
            _moduleDisplays.Clear();
            _menuSource = null;
            Repaint();
        }

        /// <summary>Tracks lifecycle changes and registry replacement without reading settings during each draw.</summary>
        private void ObserveDashboardRegistry()
        {
            var registry = _controller?.ModuleRegistry;
            if (ReferenceEquals(registry, _dashboardRegistry)) return;
            if (_dashboardRegistry != null) _dashboardRegistry.Changed -= DashboardChanged;
            _dashboardRegistry = registry;
            if (_dashboardRegistry != null) _dashboardRegistry.Changed += DashboardChanged;
            DashboardChanged();
        }

        /// <summary>Reuses sorted installed rows until the controller's package list changes.</summary>
        /// <returns>Installed menu entries in their established order.</returns>
        private BrickEntry[] InstalledMenuEntries()
        {
            if (!ReferenceEquals(_menuSource, _controller.Entries) || _menuSourceCount != _controller.Entries.Count)
            {
                _menuSource = _controller.Entries;
                _menuSourceCount = _menuSource.Count;
                _installedMenuEntries = BrickEditorMenus.Installed(_menuSource);
            }
            return _installedMenuEntries;
        }

        /// <summary>Detects polled Unity transitions; unchanged idle state requests no repaint.</summary>
        /// <returns>Whether controls or activity may need a new layout.</returns>
        internal bool EditorStateChanged()
        {
            int state = (EditorApplication.isCompiling ? 1 : 0) | (EditorApplication.isUpdating ? 2 : 0) |
                (EditorApplication.isPlayingOrWillChangePlaymode ? 4 : 0) | (EditorUtility.scriptCompilationFailed ? 8 : 0) |
                (BuildPipeline.isBuildingPlayer ? 16 : 0) | (_controller.Busy ? 32 : 0) |
                (DocumentationBridge.IsBusy ? 64 : 0);
            if (state == _editorState) return false;
            _editorState = state;
            return true;
        }

        /// <summary>Releases owned subscriptions and snapshots when the window closes or reloads.</summary>
        private void DisposeDashboardPresentation()
        {
            if (_dashboardRegistry != null) _dashboardRegistry.Changed -= DashboardChanged;
            _dashboardRegistry = null;
            _displayController = null;
            _editorState = -1;
            _moduleDisplays.Clear();
            _menuSource = null;
            _installedMenuEntries = null;
            _displayedHistory.Update(null);
        }
    }
}
