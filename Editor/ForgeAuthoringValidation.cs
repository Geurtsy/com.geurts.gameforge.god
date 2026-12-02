// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Checked means the registered shared rule actually ran; missing evidence never becomes clean.</summary>
    public enum FORGE_AUTHORING_STATE { NOT_CHECKED, CHECKED, UNAVAILABLE }

    /// <summary>Immutable actionable finding returned by an owner's shared validation rules, without logging or mutations.</summary>
    public sealed class ForgeAuthoringFinding
    {
        public string Section { get; }
        public string Field { get; }
        public string Message { get; }
        public FORGE_AUTHORING_SEVERITY Severity { get; }
        public string RuleId { get; }
        public string OwnerPackageId { get; }
        public string Remedy { get; }
        public ForgeTarget Target { get; }
        /// <summary>Creates a compatible source finding with unknown rule and target identity until an owner supplies that evidence.</summary>
        public ForgeAuthoringFinding(string section, string field, string message, FORGE_AUTHORING_SEVERITY severity = FORGE_AUTHORING_SEVERITY.ERROR)
            : this(section, field, message, severity, "", "", null, "") { }
        /// <summary>Records a validation finding with its owner, target and remedy.</summary>
        /// <param name="section">The affected section path.</param>
        /// <param name="field">The affected field path.</param>
        /// <param name="message">The user-facing finding message.</param>
        /// <param name="severity">The finding severity.</param>
        /// <param name="ruleId">The identifier of the emitting rule.</param>
        /// <param name="ownerPackageId">The package that owns the rule.</param>
        /// <param name="target">The object targeted by the finding.</param>
        /// <param name="remedy">The suggested corrective action.</param>
        private ForgeAuthoringFinding(string section, string field, string message, FORGE_AUTHORING_SEVERITY severity,
            string ruleId, string ownerPackageId, ForgeTarget target, string remedy)
        { Section = section ?? ""; Field = field ?? ""; Message = message ?? throw new ArgumentNullException(nameof(message)); Severity = severity; RuleId = ruleId ?? ""; OwnerPackageId = ownerPackageId ?? ""; Target = target ?? ForgeTarget.Capture(null); Remedy = remedy ?? ""; }
        /// <summary>Creates owner-defined machine evidence without changing the legacy constructor signature.</summary>
        /// <param name="section">Caller-supplied string input selecting the section for this operation.</param>
        /// <param name="field">Caller-supplied string input selecting the field for this operation.</param>
        /// <param name="message">Caller-supplied string input selecting the message for this operation.</param>
        /// <param name="severity">Caller-supplied FORGE_AUTHORING_SEVERITY input selecting the severity for this operation.</param>
        /// <param name="ruleId">Caller-supplied string input selecting the rule id for this operation.</param>
        /// <param name="ownerPackageId">Exact package identity of the owner supplying the requested operation.</param>
        /// <param name="target">Caller-supplied ForgeTarget input selecting the target for this operation.</param>
        /// <param name="remedy">Caller-supplied string input selecting the remedy for this operation.</param>
        /// <returns>The ForgeAuthoringFinding result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeAuthoringFinding Detailed(string section, string field, string message, FORGE_AUTHORING_SEVERITY severity = FORGE_AUTHORING_SEVERITY.ERROR,
            string ruleId = "", string ownerPackageId = "", ForgeTarget target = null, string remedy = "") => new ForgeAuthoringFinding(section, field, message, severity, ruleId, ownerPackageId, target, remedy);
        /// <summary>Resolves a known owner's actual object and optional serialized property, keeping other metadata frozen.</summary>
        /// <param name="owner">Caller-supplied Object input selecting the owner for this operation.</param>
        /// <param name="serializedPropertyPath">Caller-supplied string input selecting the serialized property path for this operation.</param>
        /// <returns>The ForgeAuthoringFinding result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAuthoringFinding ForObject(Object owner, string serializedPropertyPath = null) => new ForgeAuthoringFinding(Section, Field, Message, Severity, RuleId, OwnerPackageId, ForgeTarget.Capture(owner, serializedPropertyPath), Remedy);
        /// <summary>Adapts existing public authoring issues without recreating their domain rules or changing their severity.</summary>
        /// <param name="section">Caller-supplied string input selecting the section for this operation.</param>
        /// <param name="field">Caller-supplied string input selecting the field for this operation.</param>
        /// <param name="issue">Caller-supplied ForgeAuthoringIssue input selecting the issue for this operation.</param>
        /// <returns>The ForgeAuthoringFinding result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeAuthoringFinding FromIssue(string section, string field, ForgeAuthoringIssue issue)
        {
            if (issue == null) throw new ArgumentNullException(nameof(issue));
            return Detailed(section, field, issue.Message + (string.IsNullOrEmpty(issue.Action) ? "" : " " + issue.Action), issue.Severity, issue.Code, target: ForgeTarget.Capture(issue.Context), remedy: issue.Action);
        }
    }

    /// <summary>One checked object's result. Names and result collections are frozen so later selection cannot relabel old findings.</summary>
    public sealed class ForgeAuthoringObjectResult
    {
        public string Owner { get; }
        public FORGE_AUTHORING_STATE State { get; }
        public string Detail { get; }
        public ReadOnlyCollection<ForgeAuthoringFinding> Findings { get; }
        public ForgeTarget Target { get; }
        public string OwnerPackageId { get; }
        /// <summary>Copies the scoped source findings and explicit inspection state without implying runtime readiness.</summary>
        public ForgeAuthoringObjectResult(string owner, FORGE_AUTHORING_STATE state, IEnumerable<ForgeAuthoringFinding> findings = null, string detail = null)
            : this(owner, state, findings, detail, null, "") { }
        /// <summary>Copies the scoped source findings and explicit inspection state without implying runtime readiness.</summary>
        public ForgeAuthoringObjectResult(string owner, FORGE_AUTHORING_STATE state, IEnumerable<ForgeAuthoringFinding> findings, string detail, ForgeTarget target, string ownerPackageId)
        { Owner = owner ?? "Selection"; State = state; Detail = detail ?? ""; Findings = Array.AsReadOnly((findings ?? Array.Empty<ForgeAuthoringFinding>()).ToArray()); Target = target ?? ForgeTarget.Capture(null); OwnerPackageId = ownerPackageId ?? ""; }
        /// <summary>Captures the selected Unity object and fills unresolved finding targets while retaining explicit unknown property identity.</summary>
        /// <param name="owner">Caller-supplied Object input selecting the owner for this operation.</param>
        /// <param name="findings">Caller-supplied ForgeAuthoringFinding[] input selecting the findings for this operation.</param>
        /// <returns>The ForgeAuthoringObjectResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeAuthoringObjectResult Checked(Object owner, params ForgeAuthoringFinding[] findings) => owner
            ? new ForgeAuthoringObjectResult(owner.name + " [" + owner.GetEntityId() + "]", FORGE_AUTHORING_STATE.CHECKED, findings.Select(finding => finding.Target.Label == "Missing object" ? finding.ForObject(owner) : finding), "", ForgeTarget.Capture(owner), "")
            : new ForgeAuthoringObjectResult("Missing object", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "The object no longer exists.");
    }

    /// <summary>Highest descendant severity and actual evidence state, also usable by inactive-tab summaries.</summary>
    public sealed class ForgeAuthoringSummary
    {
        public int CheckedObjects { get; }
        public int UnavailableObjects { get; }
        public int UncheckedObjects { get; }
        public int FindingCount { get; }
        public FORGE_AUTHORING_SEVERITY Severity { get; }
        public bool Clean => CheckedObjects > 0 && UnavailableObjects == 0 && UncheckedObjects == 0 && FindingCount == 0;
        public string Text { get; }
        public string SeverityLabel => Severity == FORGE_AUTHORING_SEVERITY.ERROR ? "Error" : Severity == FORGE_AUTHORING_SEVERITY.WARNING ? "Warning" : "Information";
        /// <summary>Aggregates one immutable evaluation and retains its display text for repeated drawing.</summary>
        internal ForgeAuthoringSummary(IReadOnlyList<ForgeAuthoringObjectResult> results, string section)
        {
            foreach (var result in results)
            {
                if (result.State == FORGE_AUTHORING_STATE.CHECKED) CheckedObjects++;
                else if (result.State == FORGE_AUTHORING_STATE.UNAVAILABLE) UnavailableObjects++;
                else UncheckedObjects++;
                foreach (var finding in result.Findings)
                {
                    if (!Includes(section, finding.Section)) continue;
                    FindingCount++;
                    if ((int)finding.Severity > (int)Severity) Severity = finding.Severity;
                }
            }
            string text = FindingCount > 0 ? SeverityLabel + " · " + FindingCount + " finding(s)" : Clean ? "Checked · clear · " + CheckedObjects + " object(s)" : "";
            if (UnavailableObjects > 0) text += (text.Length > 0 ? "; " : "") + "Unavailable · " + UnavailableObjects + " object(s)";
            if (UncheckedObjects > 0 || CheckedObjects + UnavailableObjects == 0) text += (text.Length > 0 ? "; " : "") + "Not checked";
            Text = text;
        }
        /// <summary>Matches a complete scope or its descendants without confusing similar name prefixes.</summary>
        internal static bool Includes(string section, string findingSection) => string.IsNullOrEmpty(section) || section == findingSection || findingSection.StartsWith(section + "/", StringComparison.Ordinal);
    }

    /// <summary>Owner-scoped, lazily refreshed cache. Relevant events invalidate once; redraws reuse results. Dispose with the inspector/window.</summary>
    public sealed class ForgeAuthoringValidation : IDisposable
    {
        private readonly Func<IEnumerable<ForgeAuthoringObjectResult>> _evaluate;
        private readonly Dictionary<string, ForgeAuthoringSummary> _summaries = new Dictionary<string, ForgeAuthoringSummary>(StringComparer.Ordinal);
        private ReadOnlyCollection<ForgeAuthoringObjectResult> _results = Array.AsReadOnly(Array.Empty<ForgeAuthoringObjectResult>());
        private bool _dirty = true, _disposed;
        public event Action Invalidated;
        public IReadOnlyList<ForgeAuthoringObjectResult> Results { get { Refresh(); return _results; } }
        /// <summary>Creates a disposable, cached source evaluator; evaluation reads owner rules without applying repairs.</summary>
        public ForgeAuthoringValidation(Func<IEnumerable<ForgeAuthoringObjectResult>> evaluate)
        {
            _evaluate = evaluate ?? throw new ArgumentNullException(nameof(evaluate));
            Undo.undoRedoPerformed += Invalidate;
            Selection.selectionChanged += Invalidate;
            EditorApplication.projectChanged += Invalidate;
            ObjectChangeEvents.changesPublished += ObjectChanges;
            AssemblyReloadEvents.beforeAssemblyReload += Dispose;
        }
        /// <summary>Invalidates cached findings when Unity reports object changes.</summary>
        /// <param name="stream">The Editor object change notification.</param>
        private void ObjectChanges(ref ObjectChangeEventStream stream) => Invalidate();
        /// <summary>Call after an owned in-memory settings/draft edit as well as serialized-object changes.</summary>
        public void Invalidate() { if (_disposed || _dirty) return; _dirty = true; Invalidated?.Invoke(); }
        /// <summary>Runs before section/tab drawing even when none of its controls have been opened.</summary>
        public void Refresh()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(ForgeAuthoringValidation));
            if (!_dirty) return;
            _dirty = false;
            _summaries.Clear();
            try
            {
                var result = _evaluate();
                _results = Array.AsReadOnly((result ?? new[] { new ForgeAuthoringObjectResult("Selection", FORGE_AUTHORING_STATE.NOT_CHECKED) }).ToArray());
                if (_results.Count == 0) _results = Array.AsReadOnly(new[] { new ForgeAuthoringObjectResult("Selection", FORGE_AUTHORING_STATE.NOT_CHECKED) });
            }
            catch (Exception error)
            {
                _results = Array.AsReadOnly(new[] { new ForgeAuthoringObjectResult("Selection", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: error.Message) });
                // This is an unexpected rule failure, not ordinary invalid data. Report once for this evaluation through the established route.
                if (ForgeLog.CaptureAvailable) ForgeLog.Exception(error, null, "Editor");
            }
        }
        /// <summary>Refreshes invalidated source results and returns the summary for the requested section.</summary>
        /// <param name="section">Caller-supplied string input selecting the section for this operation.</param>
        /// <returns>The ForgeAuthoringSummary result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ForgeAuthoringSummary Summary(string section = null)
        {
            Refresh();
            string key = section ?? "";
            if (!_summaries.TryGetValue(key, out var summary))
            {
                summary = new ForgeAuthoringSummary(_results, key);
                _summaries.Add(key, summary);
            }
            return summary;
        }
        /// <summary>Releases cached validation results and observers when the owning Editor surface closes.</summary>
        public void Dispose()
        {
            if (_disposed) return; _disposed = true;
            _summaries.Clear();
            Undo.undoRedoPerformed -= Invalidate;
            Selection.selectionChanged -= Invalidate;
            EditorApplication.projectChanged -= Invalidate;
            ObjectChangeEvents.changesPublished -= ObjectChanges;
            AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            Invalidated = null; _results = Array.AsReadOnly(Array.Empty<ForgeAuthoringObjectResult>());
        }
    }
}
