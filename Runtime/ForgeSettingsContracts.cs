// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Geurts.GameForge.God
{
    /// <summary>Optional authoring reference shared without a mandatory dependency on the Settings implementation.</summary>
    public interface IForgeSettingReference
    {
        string Id { get; }
        /// <summary>Returns immutable metadata without reading or applying runtime state.</summary>
        ForgeSettingDescriptor Describe();
    }
    /// <summary>Neutral immutable authoring metadata; owner adapters alone implement effects.</summary>
    public sealed class ForgeSettingDescriptor
    {
        public string Id { get; }
        public string Owner { get; }
        public string Label { get; }
        public string Description { get; }
        public string Category { get; }
        public string Group { get; }
        public string Units { get; }
        public int Version { get; }
        public int Order { get; }
        public ForgeSettingValue Default { get; }
        public FORGE_SETTING_TIMING Timing { get; }
        public double Minimum { get; }
        public double Maximum { get; }
        public double Step { get; }
        public IReadOnlyList<string> Choices { get; }
        public IReadOnlyList<string> Dependencies { get; }
        public bool DisplayRisky { get; }
        public bool Exposed { get; }
        public bool HideUnavailable { get; }
        public bool PresetEligible { get; }
        public string SearchTerms { get; }
        public string UiHint { get; }
        public string CategoryLabel { get; }
        public int CategoryOrder { get; }
        public bool DeveloperOnly { get; }
        public int MaximumLength { get; }

        /// <summary>Creates a validated snapshot, defensively copying collection inputs. Registration has no effects.</summary>
        public ForgeSettingDescriptor(string id, string owner, string label, string description, ForgeSettingValue defaultValue,
            string category = "General", double minimum = double.MinValue, double maximum = double.MaxValue, double step = 0,
            IEnumerable<string> choices = null, FORGE_SETTING_TIMING timing = FORGE_SETTING_TIMING.AFTER_APPLY,
            string group = "", IEnumerable<string> dependencies = null, bool displayRisky = false, bool exposed = true,
            bool hideUnavailable = false, bool presetEligible = true, string units = "", int order = 0, int version = 1,
            string searchTerms = "", string uiHint = "", string categoryLabel = null, int categoryOrder = 0, bool developerOnly = false, int maximumLength = 32768)
        {
            if (!ValidId(id) || !ValidId(owner)) throw new ArgumentException("Stable owner-qualified setting and provider identities are required.");
            if (string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(description)) throw new ArgumentException("Label and description are required.");
            if (version < 1 || double.IsNaN(minimum) || double.IsNaN(maximum) || minimum > maximum || double.IsNaN(step) || double.IsInfinity(step) || step < 0)
                throw new ArgumentException("Invalid definition version or numeric constraints.");
            Id = id; Owner = owner; Label = label; Description = description; Default = defaultValue ?? throw new ArgumentNullException(nameof(defaultValue));
            Category = category ?? "General"; Group = group ?? ""; Timing = timing; Minimum = minimum; Maximum = maximum; Step = step;
            Choices = Array.AsReadOnly((choices ?? Array.Empty<string>()).ToArray());
            Dependencies = Array.AsReadOnly((dependencies ?? Array.Empty<string>()).ToArray());
            if (Choices.Any(string.IsNullOrWhiteSpace) || Choices.Distinct(StringComparer.Ordinal).Count() != Choices.Count) throw new ArgumentException("Choice IDs must be distinct and nonblank.");
            if (Dependencies.Any(value => !ValidId(value)) || Dependencies.Contains(id)) throw new ArgumentException("Invalid dependency identity.");
            DisplayRisky = displayRisky; Exposed = exposed; HideUnavailable = hideUnavailable; PresetEligible = presetEligible; Units = units ?? ""; Order = order; Version = version;
            if (maximumLength < 1 || maximumLength > 32768) throw new ArgumentException("Maximum string length must be between 1 and 32768.");
            SearchTerms = searchTerms ?? ""; UiHint = uiHint ?? ""; CategoryLabel = categoryLabel ?? Category; CategoryOrder = categoryOrder; DeveloperOnly = developerOnly; MaximumLength = maximumLength;
            string error = Validate(defaultValue); if (error != null) throw new ArgumentException("Invalid default for " + id + ": " + error);
        }
        /// <summary>Checks a bounded stable identifier without treating it as a filesystem path.</summary>
        public static bool ValidId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 256 && id.Contains(".") && !id.Contains("..") && id.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-');
        /// <summary>Returns a readable local constraint error, or null. Never clamps or changes another setting.</summary>
        public string Validate(ForgeSettingValue value)
        {
            if (value == null || value.Type != Default.Type || value.Codec != Default.Codec) return "Value type does not match " + Label + ".";
            if (value.Type == FORGE_SETTING_TYPE.STRING && value.Text.Length > MaximumLength) return Label + " exceeds its maximum text length.";
            if (value.Type == FORGE_SETTING_TYPE.CHOICE && !Choices.Contains(value.Text)) return "Select an available stable choice for " + Label + ".";
            if (value.Type == FORGE_SETTING_TYPE.FLOAT || value.Type == FORGE_SETTING_TYPE.INTEGER)
            {
                double number = value.AsNumber();
                if (number < Minimum || number > Maximum) return Label + " must be between " + Minimum + " and " + Maximum + ".";
                if (Step > 0 && Math.Abs((number - Minimum) / Step - Math.Round((number - Minimum) / Step)) > 0.000001) return Label + " must use the authored step size.";
            }
            return null;
        }
    }

    /// <summary>Immutable state with independent desired, effective, pending and durable facets.</summary>
    public sealed class ForgeSettingState
    {
        public ForgeSettingDescriptor Definition { get; }
        public ForgeSettingValue Committed { get; }
        public ForgeSettingValue Effective { get; }
        public ForgeSettingValue Pending { get; }
        public ForgeSettingValue Persisted { get; }
        public bool FollowsDefault { get; }
        public bool PendingDefault { get; }
        public bool PersistedDefault { get; }
        public bool Available { get; }
        public bool Deferred { get; }
        public string Message { get; }
        public long Revision { get; }
        public ForgeSettingValue DisplayValue => Pending ?? Committed;
        public bool IsSaved => Persisted != null && Persisted.Equals(Committed) && PersistedDefault == FollowsDefault;
        /// <summary>Captures the current facets without exposing mutable service internals.</summary>
        public ForgeSettingState(ForgeSettingDescriptor definition, ForgeSettingValue committed, ForgeSettingValue effective,
            ForgeSettingValue pending, ForgeSettingValue persisted, bool followsDefault, bool pendingDefault, bool persistedDefault,
            bool available, bool deferred, string message, long revision)
        { Definition = definition; Committed = committed; Effective = effective; Pending = pending; Persisted = persisted; FollowsDefault = followsDefault; PendingDefault = pendingDefault; PersistedDefault = persistedDefault; Available = available; Deferred = deferred; Message = message ?? ""; Revision = revision; }
    }
    /// <summary>Constraint failure with every participating setting, suitable for editable conflict views.</summary>
    public sealed class ForgeSettingsConflict
    {
        public IReadOnlyList<string> Settings { get; }
        public string Reason { get; }
        /// <summary>Captures conflict membership and its explanation.</summary>
        public ForgeSettingsConflict(IEnumerable<string> settings, string reason) { Settings = Array.AsReadOnly(settings.ToArray()); Reason = reason; }
    }
    /// <summary>Immutable operation outcome; failed edits and unsaved successes are separate facts.</summary>
    public sealed class ForgeSettingsResult
    {
        public Guid OperationId { get; }
        public IReadOnlyDictionary<string, string> Outcomes { get; }
        public IReadOnlyList<ForgeSettingsConflict> Conflicts { get; }
        public bool Saved { get; }
        public string Error { get; }
        /// <summary>Captures the real outcome without claiming that one Boolean describes every setting.</summary>
        public ForgeSettingsResult(Guid operationId, IDictionary<string, string> outcomes, IEnumerable<ForgeSettingsConflict> conflicts, bool saved, string error = "")
        { OperationId = operationId; Outcomes = new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(outcomes)); Conflicts = Array.AsReadOnly(conflicts.ToArray()); Saved = saved; Error = error ?? ""; }
    }
    /// <summary>Typed requests retain a revision so stale answers cannot authorize newer work.</summary>
    public enum FORGE_SETTINGS_REQUEST { CONFLICT, ERROR, DISPLAY_CONFIRMATION, EXTERNAL_CHANGE, RECOVERY, DIRTY_EXIT }
    /// <summary>Explicit choices; dismissal always maps to CANCEL or REVERT.</summary>
    public enum FORGE_SETTINGS_CHOICE { CANCEL, KEEP, REVERT, APPLY, DISCARD, REVIEW, RETRY, RESET, RESTORE }
    /// <summary>Immutable presentation request. Deadline uses the service's monotonic clock.</summary>
    public sealed class ForgeSettingsRequest
    {
        public Guid Id { get; } = Guid.NewGuid();
        public FORGE_SETTINGS_REQUEST Kind { get; }
        public long Revision { get; }
        public string Message { get; }
        public double Deadline { get; }
        public IReadOnlyList<string> Settings { get; }
        /// <summary>Creates a structured request, without displaying a UI or assuming consent.</summary>
        public ForgeSettingsRequest(FORGE_SETTINGS_REQUEST kind, long revision, string message, IEnumerable<string> settings = null, double deadline = 0)
        { Kind = kind; Revision = revision; Message = message; Settings = Array.AsReadOnly((settings ?? Array.Empty<string>()).ToArray()); Deadline = deadline; }
    }
    /// <summary>Optional UI-owned presentation; cancellation and teardown must complete conservatively.</summary>
    public interface IForgeSettingsPresenter
    {
        bool Ready { get; }
        /// <summary>Shows one request through the owner's existing navigation and focus facilities.</summary>
        Task<FORGE_SETTINGS_CHOICE> PresentAsync(ForgeSettingsRequest request, CancellationToken cancellation);
    }
    /// <summary>Actual effect owner. Calls occur on the main thread; cancellation must stop late mutations before completion.</summary>
    public interface IForgeSettingAdapter
    {
        bool CanRestore { get; }
        /// <summary>Returns null when supported, otherwise a concrete capability explanation; performs no mutation.</summary>
        string UnavailableReason(ForgeSettingDescriptor definition);
        /// <summary>Checks a complete projected configuration without effects.</summary>
        string Preflight(ForgeSettingDescriptor definition, ForgeSettingValue value, IReadOnlyDictionary<string, ForgeSettingValue> projected);
        /// <summary>Declares supported activation boundaries.</summary>
        bool Supports(FORGE_SETTING_TIMING timing);
        /// <summary>Captures actual effective state; null means unknown, never guessed.</summary>
        ForgeSettingValue Read();
        /// <summary>Applies a value and returns only after real readback is possible.</summary>
        Task ApplyAsync(ForgeSettingValue value, CancellationToken cancellation);
        /// <summary>Restores a captured effective value and returns only after readback is possible.</summary>
        Task RestoreAsync(ForgeSettingValue captured, CancellationToken cancellation);
    }
    /// <summary>Optional temporary owner policy required to keep a risky confirmation and restoration responsive.</summary>
    public interface IForgeSettingTrial
    {
        /// <summary>Acquires a reversible trial policy; disposal restores the previous policy after Keep or completed restoration.</summary>
        IDisposable BeginTrial();
    }
    /// <summary>One coherent owner operation for a linked set whose individual fields cannot safely apply independently.</summary>
    public interface IForgeSettingsGroup
    {
        /// <summary>Applies the complete typed group proposal and returns after actual readback is available.</summary>
        Task ApplyAsync(IReadOnlyDictionary<string, ForgeSettingValue> values, CancellationToken cancellation);
        /// <summary>Restores the complete observed group snapshot.</summary>
        Task RestoreAsync(IReadOnlyDictionary<string, ForgeSettingValue> values, CancellationToken cancellation);
    }
    /// <summary>Identifies adapters requiring a single shared operation for their linked group.</summary>
    public interface IForgeSettingGroupMember
    {
        IForgeSettingsGroup Coordinator { get; }
    }
    /// <summary>A registration pairs neutral metadata with the actual owner's effect adapter.</summary>
    public sealed class ForgeSettingRegistration
    {
        public ForgeSettingDescriptor Definition { get; }
        public IForgeSettingAdapter Adapter { get; }
        /// <summary>Creates an inert pair; this never reads or applies an effect.</summary>
        public ForgeSettingRegistration(ForgeSettingDescriptor definition, IForgeSettingAdapter adapter)
        { Definition = definition ?? throw new ArgumentNullException(nameof(definition)); Adapter = adapter ?? throw new ArgumentNullException(nameof(adapter)); }
    }
    /// <summary>Many providers register through one registry; each token owns only its registrations.</summary>
    public interface IForgeSettingsProvider
    {
        string Owner { get; }
        IReadOnlyList<ForgeSettingRegistration> Settings { get; }
    }
    /// <summary>Optional provider registration, independent of the concrete Settings package.</summary>
    public interface IForgeSettingsProviderRegistry
    {
        /// <summary>Atomically registers a provider; disposal withdraws its adapters but retains inert values.</summary>
        IDisposable Register(IForgeSettingsProvider provider);
    }
    /// <summary>Neutral transaction surface for game and UI owners. Mutations are main-thread confined.</summary>
    public interface IForgeSettingsService
    {
        bool IsBusy { get; }
        bool HasPending { get; }
        long Revision { get; }
        double Now { get; }
        event Action Changed;
        IReadOnlyList<ForgeSettingsRequest> Requests { get; }
        /// <summary>Acknowledges one displayed request without authorizing file replacement or effects.</summary>
        void DismissRequest(Guid id);
        /// <summary>Reads an immutable state snapshot, including unavailable retained definitions.</summary>
        IReadOnlyList<ForgeSettingState> Snapshot();
        /// <summary>Stages an edit without applying it; returns a local validation error or null.</summary>
        string Stage(string id, ForgeSettingValue value);
        /// <summary>Stages default-following provenance without applying it.</summary>
        string Reset(string id);
        /// <summary>Discards only pending proposals; committed deferred values remain.</summary>
        void Cancel();
        /// <summary>Validates the complete desired-plus-pending configuration without effects.</summary>
        IReadOnlyList<ForgeSettingsConflict> Validate();
        /// <summary>Applies a frozen proposal, retaining failures and persisting only accepted changes.</summary>
        Task<ForgeSettingsResult> ApplyAsync(CancellationToken cancellation = default);
        /// <summary>Retries persistence without reapplying successful effects.</summary>
        Task<bool> RetrySaveAsync(CancellationToken cancellation = default);
        /// <summary>Attaches a presenter for its owner's lifetime; disposal cancels owned requests.</summary>
        IDisposable AttachPresenter(IForgeSettingsPresenter presenter);
    }
}
