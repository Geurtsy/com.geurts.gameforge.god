// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using UnityEditor;

namespace Geurts.GameForge.God.Editor
{
    public sealed partial class BrickManagerWindow
    {
        private readonly Dictionary<string, ModuleDisplay> _moduleDisplays = new Dictionary<string, ModuleDisplay>();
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
        }
    }
}
