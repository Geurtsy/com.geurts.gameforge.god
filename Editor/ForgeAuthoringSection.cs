// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Owned native Toolkit foldout: boxed controls, pre-opening finding summary and lifecycle-safe refresh. Dispose with the host.</summary>
    public sealed class ForgeAuthoringSection : IDisposable
    {
        private readonly ForgeAuthoringValidation _validation;
        private readonly string _title, _section;
        private readonly Image _icon;
        private readonly VisualElement _findings;
        private IVisualElementScheduledItem _scheduled;
        private bool _disposed, _listening;
        private IReadOnlyList<ForgeAuthoringObjectResult> _displayedResults;
        public Foldout Root { get; }
        /// <summary>Add native controls here; findings remain beside their related group without replacing controls on refresh.</summary>
        public VisualElement Controls { get; }
        /// <summary>Creates a foldout over the owner's shared findings without changing authored values.</summary>
        public ForgeAuthoringSection(string title, string section, ForgeAuthoringValidation validation, bool expanded = true, string viewDataKey = null)
        {
            _title = title ?? throw new ArgumentNullException(nameof(title)); _section = section; _validation = validation ?? throw new ArgumentNullException(nameof(validation));
            Root = new Foldout { value = expanded, viewDataKey = viewDataKey, name = string.IsNullOrEmpty(section) ? title : section };
            Root.AddToClassList("forge-card");
            var toggle = Root.Q<Toggle>();
            if (toggle == null) throw new InvalidOperationException("The supported Unity Foldout has no native header Toggle.");
            _icon = new Image(); _icon.style.width = 20; _icon.style.height = 20; _icon.style.marginRight = 6; toggle.Add(_icon);
            var label = toggle.Q<Label>(); if (label != null) { label.style.whiteSpace = WhiteSpace.Normal; label.style.flexShrink = 1; }
            _findings = new VisualElement(); Controls = new VisualElement(); Root.Add(_findings); Root.Add(Controls);
            Controls.AddToClassList("forge-content");
            Root.RegisterCallback<AttachToPanelEvent>(Attached); Root.RegisterCallback<DetachFromPanelEvent>(Detached);
            Refresh();
        }
        /// <summary>Restores owned observation and refreshes findings when the view attaches.</summary>
        private void Attached(AttachToPanelEvent evt)
        {
            if (_disposed || evt.target != Root) return;
            if (!_listening) { _validation.Invalidated += ScheduleRefresh; _listening = true; }
            Refresh();
        }
        /// <summary>Stops this section's callbacks when its root leaves the panel.</summary>
        private void Detached(DetachFromPanelEvent evt) { if (evt.target == Root) StopListening(); }
        /// <summary>Releases the invalidation listener and any deferred refresh.</summary>
        private void StopListening()
        {
            if (_listening) { _validation.Invalidated -= ScheduleRefresh; _listening = false; }
            _scheduled?.Pause(); _scheduled = null;
        }
        /// <summary>Coalesces invalidations into one panel-scheduled refresh.</summary>
        private void ScheduleRefresh()
        {
            if (_disposed || _scheduled != null) return;
            _scheduled = Root.schedule.Execute(() => { _scheduled = null; if (!_disposed) Refresh(); });
        }
        /// <summary>Refreshes even when collapsed, using the owner's shared cached rules rather than reading drawn controls.</summary>
        public void Refresh()
        {
            if (_disposed) return;
            var results = _validation.Results;
            // Results are immutable until invalidated. Keep existing callouts and their UI state
            // when another host poll or attach asks to display the same evaluated snapshot.
            if (ReferenceEquals(_displayedResults, results)) return;
            _displayedResults = results;
            var summary = _validation.Summary(_section); Root.text = _title + " — " + summary.Text; _icon.image = ForgeAuthoringPresentation.Icon(summary.Severity);
            _findings.Clear();
            foreach (var result in results)
            {
                if (result.State != FORGE_AUTHORING_STATE.CHECKED) _findings.Add(ForgeAuthoringPresentation.Callout(result.Owner,
                    (result.State == FORGE_AUTHORING_STATE.UNAVAILABLE ? "Unavailable. " : "Not checked. ") + result.Detail, FORGE_AUTHORING_SEVERITY.INFORMATION));
                foreach (var finding in result.Findings)
                    if (ForgeAuthoringSummary.Includes(_section, finding.Section)) _findings.Add(ForgeAuthoringPresentation.Callout(result.Owner + (finding.Field.Length > 0 ? " / " + finding.Field : ""), finding.Message, finding.Severity));
            }
        }
        /// <summary>Releases this owner&apos;s subscriptions, views and disposable resources; repeated cleanup retains unrelated state.</summary>
        public void Dispose()
        {
            if (_disposed) return; _disposed = true; StopListening();
            _displayedResults = null;
            Root.UnregisterCallback<AttachToPanelEvent>(Attached); Root.UnregisterCallback<DetachFromPanelEvent>(Detached);
        }
    }
}
