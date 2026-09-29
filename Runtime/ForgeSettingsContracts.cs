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
        /// <returns>Validated immutable setting metadata.</returns>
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
        /// <param name="id">Stable owner-qualified identity.</param>
        /// <param name="owner">Provider identity responsible for this value.</param>
        /// <param name="label">Human-readable label.</param>
        /// <param name="description">Explanation presented to the author or player.</param>
        /// <param name="defaultValue">Explicit authored default; never captured from runtime implicitly.</param>
        /// <param name="category">Reusable authored category, or null to use inline presentation.</param>
        /// <param name="minimum">Inclusive supported minimum.</param>
        /// <param name="maximum">Inclusive supported maximum.</param>
        /// <param name="step">Permitted numeric increment; zero allows any finite in-range value.</param>
        /// <param name="choices">Stable supported choice identities.</param>
        /// <param name="timing">Explicit activation boundary.</param>
        /// <param name="group">Linked transaction identity, or empty for an independent value.</param>
        /// <param name="dependencies">Prerequisite setting identities.</param>
        /// <param name="displayRisky">Whether acceptance requires confirmed display readback.</param>
        /// <param name="exposed">Whether generated menus include this definition.</param>
        /// <param name="hideUnavailable">Whether generated menus hide unavailable values.</param>
        /// <param name="presetEligible">Whether custom presets may include this value.</param>
        /// <param name="units">Display suffix for numeric values.</param>
        /// <param name="order">Position within the category.</param>
        /// <param name="version">Saved-value contract version.</param>
        /// <param name="searchTerms">Additional searchable presentation terms.</param>
        /// <param name="uiHint">Supported control representation hint.</param>
        /// <param name="categoryLabel">Human-readable category label.</param>
        /// <param name="categoryOrder">Ordering of the category.</param>
        /// <param name="developerOnly">Whether ordinary player builds hide this control.</param>
        /// <param name="maximumLength">Maximum accepted text length.</param>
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
        /// <param name="id">Stable owner-qualified identity.</param>
        /// <returns>The valid id result described above.</returns>
        public static bool ValidId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 256 && id.Contains(".") && !id.Contains("..") && id.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-');
        /// <summary>Returns a readable local constraint error, or null. Never clamps or changes another setting.</summary>
        /// <param name="value">Typed candidate value.</param>
        /// <returns>An actionable reason or conflict, or null when the candidate is supported.</returns>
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
        /// <param name="definition">Immutable metadata governing the value.</param>
        /// <param name="committed">The last accepted desired value.</param>
        /// <param name="effective">Actual readback from the effect owner, or null when unknown.</param>
        /// <param name="pending">Unapplied proposal, or null when there is no draft.</param>
        /// <param name="persisted">Last known saved desired value, or null when unknown.</param>
        /// <param name="followsDefault">Whether committed desired state follows the authored Default.</param>
        /// <param name="pendingDefault">Whether the pending proposal follows Default.</param>
        /// <param name="persistedDefault">Whether the saved value follows Default.</param>
        /// <param name="available">Whether the real effect provider is currently available.</param>
        /// <param name="deferred">Whether the accepted value still awaits its activation boundary.</param>
        /// <param name="message">Actionable state or request explanation.</param>
        /// <param name="revision">Service revision associated with this operation.</param>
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
        /// <param name="settings">Explicit setting registrations owned by the provider.</param>
        /// <param name="reason">Actionable explanation for the conflict.</param>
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
        /// <param name="operationId">Unique identity of this operation.</param>
        /// <param name="outcomes">Per-setting success or failure details.</param>
        /// <param name="conflicts">Unresolved validation conflicts with their participating identities.</param>
        /// <param name="saved">Whether accepted desired state was successfully persisted.</param>
        /// <param name="error">Actionable failure detail, or empty when successful.</param>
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
        /// <param name="kind">Closed rule or request operation.</param>
        /// <param name="revision">Service revision associated with this operation.</param>
        /// <param name="message">Actionable state or request explanation.</param>
        /// <param name="settings">Explicit setting registrations owned by the provider.</param>
        /// <param name="deadline">Absolute unscaled real-time deadline for a bounded decision.</param>
        public ForgeSettingsRequest(FORGE_SETTINGS_REQUEST kind, long revision, string message, IEnumerable<string> settings = null, double deadline = 0)
        { Kind = kind; Revision = revision; Message = message; Settings = Array.AsReadOnly((settings ?? Array.Empty<string>()).ToArray()); Deadline = deadline; }
    }
    /// <summary>Optional UI-owned presentation; cancellation and teardown must complete conservatively.</summary>
    public interface IForgeSettingsPresenter
    {
        bool Ready { get; }
        /// <summary>Shows one request through the owner's existing navigation and focus facilities.</summary>
        /// <param name="request">Immutable revision-bound request requiring a decision.</param>
        /// <param name="cancellation">Cancellation requested by the operation owner.</param>
        /// <returns>An awaitable result completing after the documented operation.</returns>
        Task<FORGE_SETTINGS_CHOICE> PresentAsync(ForgeSettingsRequest request, CancellationToken cancellation);
    }
    /// <summary>Actual effect owner. Calls occur on the main thread; cancellation must stop late mutations before completion.</summary>
    public interface IForgeSettingAdapter
    {
        bool CanRestore { get; }
        /// <summary>Returns null when supported, otherwise a concrete capability explanation; performs no mutation.</summary>
        /// <param name="definition">Immutable metadata governing the value.</param>
        /// <returns>An actionable reason or conflict, or null when the candidate is supported.</returns>
        string UnavailableReason(ForgeSettingDescriptor definition);
        /// <summary>Checks a complete projected configuration without effects.</summary>
        /// <param name="definition">Immutable metadata governing the value.</param>
        /// <param name="value">Typed candidate value.</param>
        /// <param name="projected">Complete projected configuration used for validation.</param>
        /// <returns>An actionable reason or conflict, or null when the candidate is supported.</returns>
        string Preflight(ForgeSettingDescriptor definition, ForgeSettingValue value, IReadOnlyDictionary<string, ForgeSettingValue> projected);
        /// <summary>Declares supported activation boundaries.</summary>
        /// <param name="timing">Explicit activation boundary.</param>
        /// <returns>The supports result described above.</returns>
        bool Supports(FORGE_SETTING_TIMING timing);
        /// <summary>Captures actual effective state; null means unknown, never guessed.</summary>
        /// <returns>The observed effective owner value.</returns>
        ForgeSettingValue Read();
        /// <summary>Applies a value and returns only after real readback is possible.</summary>
        /// <param name="value">Typed candidate value.</param>
        /// <param name="cancellation">Cancellation requested by the operation owner.</param>
        /// <returns>An awaitable result completing after the documented operation.</returns>
        Task ApplyAsync(ForgeSettingValue value, CancellationToken cancellation);
        /// <summary>Restores a captured effective value and returns only after readback is possible.</summary>
        /// <param name="captured">Previously observed effective value to restore.</param>
        /// <param name="cancellation">Cancellation requested by the operation owner.</param>
        /// <returns>An awaitable result completing after the documented operation.</returns>
        Task RestoreAsync(ForgeSettingValue captured, CancellationToken cancellation);
    }
    /// <summary>Optional temporary owner policy required to keep a risky confirmation and restoration responsive.</summary>
    public interface IForgeSettingTrial
    {
        /// <summary>Acquires a reversible trial policy; disposal restores the previous policy after Keep or completed restoration.</summary>
        /// <returns>The begin trial result described above.</returns>
        IDisposable BeginTrial();
    }
    /// <summary>One coherent owner operation for a linked set whose individual fields cannot safely apply independently.</summary>
    public interface IForgeSettingsGroup
    {
        /// <summary>Applies the complete typed group proposal and returns after actual readback is available.</summary>
        /// <param name="values">Complete typed candidate values keyed by stable setting identity.</param>
        /// <param name="cancellation">Cancellation requested by the operation owner.</param>
        /// <returns>An awaitable result completing after the documented operation.</returns>
        Task ApplyAsync(IReadOnlyDictionary<string, ForgeSettingValue> values, CancellationToken cancellation);
        /// <summary>Restores the complete observed group snapshot.</summary>
        /// <param name="values">Complete typed candidate values keyed by stable setting identity.</param>
        /// <param name="cancellation">Cancellation requested by the operation owner.</param>
        /// <returns>An awaitable result completing after the documented operation.</returns>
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
        /// <param name="definition">Immutable metadata governing the value.</param>
        /// <param name="adapter">Registered effect adapter key.</param>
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
        /// <param name="provider">Provider to connect without requiring the optional service.</param>
        /// <returns>An owned token that removes only this registration when disposed.</returns>
        IDisposable Register(IForgeSettingsProvider provider);
    }
    /// <summary>Optional game-owned success boundaries for deferred settings. No scene event is inferred automatically.</summary>
    public interface IForgeSettingsActivation
    {
        /// <summary>Activates deferred next-scene or next-run values after the owning lifecycle succeeds.</summary>
        /// <param name="timing">Explicit activation boundary.</param>
        /// <param name="cancellation">Cancellation requested by the operation owner.</param>
        /// <returns>An awaitable result completing after the documented operation.</returns>
        Task ActivateAsync(FORGE_SETTING_TIMING timing, CancellationToken cancellation = default);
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
        /// <param name="id">Stable owner-qualified identity.</param>
        void DismissRequest(Guid id);
        /// <summary>Reads an immutable state snapshot, including unavailable retained definitions.</summary>
        /// <returns>The snapshot result described above.</returns>
        IReadOnlyList<ForgeSettingState> Snapshot();
        /// <summary>Stages an edit without applying it; returns a local validation error or null.</summary>
        /// <param name="id">Stable owner-qualified identity.</param>
        /// <param name="value">Typed candidate value.</param>
        /// <returns>The stage result described above.</returns>
        string Stage(string id, ForgeSettingValue value);
        /// <summary>Stages default-following provenance without applying it.</summary>
        /// <param name="id">Stable owner-qualified identity.</param>
        /// <returns>The reset result described above.</returns>
        string Reset(string id);
        /// <summary>Discards only pending proposals; committed deferred values remain.</summary>
        void Cancel();
        /// <summary>Validates the complete desired-plus-pending configuration without effects.</summary>
        /// <returns>An actionable reason or conflict, or null when the candidate is supported.</returns>
        IReadOnlyList<ForgeSettingsConflict> Validate();
        /// <summary>Applies a frozen proposal, retaining failures and persisting only accepted changes.</summary>
        /// <param name="cancellation">Cancellation requested by the operation owner.</param>
        /// <returns>An awaitable result completing after the documented operation.</returns>
        Task<ForgeSettingsResult> ApplyAsync(CancellationToken cancellation = default);
        /// <summary>Retries persistence without reapplying successful effects.</summary>
        /// <param name="cancellation">Cancellation requested by the operation owner.</param>
        /// <returns>An awaitable result completing after the documented operation.</returns>
        Task<bool> RetrySaveAsync(CancellationToken cancellation = default);
        /// <summary>Attaches a presenter for its owner's lifetime; disposal cancels owned requests.</summary>
        /// <param name="presenter">Optional caller-owned presentation capability.</param>
        /// <returns>An owned token that removes only this registration when disposed.</returns>
        IDisposable AttachPresenter(IForgeSettingsPresenter presenter);
    }
}
