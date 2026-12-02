// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Shared action policy for cards and bulk controls, with user decisions made before any mutation.</summary>
    public sealed class BrickManagerController : IDisposable
    {
        public CatalogueService Catalogue { get; }
        public List<BrickEntry> Entries { get; private set; } = new List<BrickEntry>();
        public bool Checking { get; private set; }
        internal int CheckCompletedCount { get; private set; }
        internal int CheckTotalCount { get; private set; }
        public string Message { get; private set; }
        internal long CheckCompletedUtcTicks { get; private set; }
        internal string CheckResultMessage { get; private set; }
        internal bool CheckFailed { get; private set; }
        internal bool CheckUnavailable { get; private set; }
        public bool Busy => _preparingInstall || PendingMetadata || Checking || Catalogue.Busy || ExternalBusyReason != null;
        private bool _preparingInstall;
        internal Func<string, CancellationToken, string, Task<string>> DependencyReadForTests;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly HashSet<string> _requestedIds = new HashSet<string>();
        private readonly Dictionary<string, string> _dependentsNotices = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _compatibilityNotices = new Dictionary<string, string>(StringComparer.Ordinal);
        private Task _metadataTask;
        private CancellationTokenSource _metadataCancellation;
        private bool _metadataUserCancelled;
        private bool _disposed, _checkRequested, _checkAllRequested, _refreshRequested, _refreshPerformed;
        internal bool PendingMetadata => _metadataTask != null && !_metadataTask.IsCompleted;
        internal bool IsDisposed => _disposed;
        internal string MetadataWaitReason { get; private set; }
        internal string ActionNoticeHeading { get; private set; }
        internal string ActionNoticeMessage { get; private set; }
        internal long ActionNoticeUtcTicks { get; private set; }
        internal CARD_TONE ActionNoticeTone { get; private set; } = CARD_TONE.ORANGE;
        internal Func<BrickEntry, Action, CancellationToken, Task> CheckForTests;
        internal Func<string> ExternalBusyReasonForTests;
        internal Func<CancellationToken, Task> IdleDelayForTests;
        internal Func<IEnumerable<PackageJob>, bool, bool> BeginForTests;
        internal Func<string> RequiredToolProblemForTests = null;
        internal TimeSpan MetadataIdleTimeoutForTests = TimeSpan.FromSeconds(30);
        internal TimeSpan PackageCheckTimeoutForTests = TimeSpan.FromSeconds(60);
        /// <summary>Whether this window owns a cancellable read-only catalogue or update request.</summary>
        public bool CanCancelMetadata => PendingMetadata && _metadataCancellation != null;
        // Keep the visible explanation and the update controls on the same availability policy.
        /// <summary>Returns the current window or package reason that disables a card update.</summary>
        internal string UpdateDisabledReason(BrickEntry entry) => UpdateBusyReason ?? PackageUpdateDisabledReason(entry);

        internal string UpdateAllDisabledReason => UpdateBusyReason ??
            (Entries.Any(item => PackageUpdateDisabledReason(item) == null) ? null :
                Entries.Any(item => item.Installed != null) ? "None of the installed bricks can be updated. See each brick's Update unavailable message below." :
                "No bricks are installed. Install a brick before updating it.");

        private string UpdateBusyReason
        {
            get
            {
                if (_disposed) return "The God window has closed. Open it again before changing packages.";
                if (_preparingInstall) return "Resolving Multiplayer dependencies. Wait for the installation review.";
                string external = ExternalBusyReason;
                if (external != null) return external;
                if (Catalogue.Busy) return "The catalogue is refreshing. Wait for the refresh to finish.";
                if (Checking) return "Update checks are in progress. Wait for all checks to finish.";
                if (PendingMetadata) return MetadataWaitReason ?? "Update checks are pending. Wait for the check result.";
                return null;
            }
        }

        // Excludes this controller's pending task so an idle wait cannot block itself.
        private string ExternalBusyReason
        {
            get
            {
                if (ExternalBusyReasonForTests != null) return ExternalBusyReasonForTests();
                if (EditorApplication.isPlayingOrWillChangePlaymode) return "Exit Play Mode before changing or checking bricks.";
                if (EditorApplication.isCompiling) return "Unity is compiling scripts. Wait for compilation to finish.";
                if (EditorApplication.isUpdating) return "Unity is importing assets. Wait for the import to finish.";
                if (PackageOperations.instance.Busy) return "A package operation is in progress. Wait for it to finish; see Activity for details.";
                if (DocumentationBridge.BlocksPackageOperations) return "Commandments Companion is busy or needs required tools. Wait for its operation to finish and resolve any missing tools.";
                return null;
            }
        }

        /// <summary>Explains why installed source, version or availability makes a package ineligible for update.</summary>
        internal static string PackageUpdateDisabledReason(BrickEntry entry)
        {
            if (entry.Installed == null) return "This brick is not installed. Install it before updating it.";
            if (entry.Installed.source != PackageSource.Git)
                return "Only Git installations are supported. Preserve and publish existing source changes to Git, then install the verified Git release with Unity Package Manager.";
            if (SemanticVersion.TryParse(entry.Installed.version, out var current) && SemanticVersion.TryParse(entry.AvailableVersion, out var next) && next.CompareTo(current) < 0)
                return "The installed version is newer than the Git release. Downgrades are blocked; publish a newer version before updating.";
            if (entry.CanUpdate) return null;
            if (entry.UpdateState == UPDATE_STATE.CHECKING) return "This brick is being checked for updates. Wait for the check to finish.";
            switch (entry.UpdateState)
            {
                case UPDATE_STATE.FAILED:
                    return entry.CheckMessage + " Select Retry update check to try again.";
                case UPDATE_STATE.UP_TO_DATE:
                    return "This brick already matches the checked source. No update is needed.";
                case UPDATE_STATE.INSTALLED_NEWER:
                    return "The installed version or revision is newer than the checked source. No update is needed.";
                case UPDATE_STATE.UNKNOWN:
                    return entry.CheckMessage + " Select Check for Updates to verify availability; use Unity Package Manager if the source is unsupported.";
                default:
                    return "No verified update source is available for this brick. Select Check for Updates to verify a release.";
            }
        }

        public event Action Changed;
        /// <summary>User confirmation provider; defaults to the real editor dialog.</summary>
        public Func<string, string, string, string, bool> Confirm { get; set; } = EditorUtility.DisplayDialog;
        internal Func<PackageInfo[]> InstalledPackagesForTests;

        /// <summary>Loads cached data and current registered Unity packages immediately.</summary>
        public BrickManagerController() : this(new CatalogueService()) { }

        /// <summary>Starts with the selected catalogue and package reader, then subscribes to catalogue changes.</summary>
        internal BrickManagerController(CatalogueService catalogue, Func<PackageInfo[]> installedPackages = null)
        {
            Catalogue = catalogue ?? throw new ArgumentNullException(nameof(catalogue));
            InstalledPackagesForTests = installedPackages;
            Catalogue.LoadLocal(); Catalogue.Changed += Rebuild; Rebuild();
        }

        /// <summary>Refreshes the inventory and its display notices while retaining checks for unchanged packages.</summary>
        public void Rebuild()
        {
            if (_disposed) return;
            var old = Entries.ToDictionary(item => item.Id);
            var installed = InstalledPackagesForTests != null ? InstalledPackagesForTests() : PackageInfo.GetAllRegisteredPackages();
            Entries = BrickInventory.Merge(Catalogue.Catalogue, installed);
            _dependentsNotices.Clear();
            _compatibilityNotices.Clear();
            for (int index = 0; index < Entries.Count; index++)
            {
                var entry = Entries[index];
                // Format the display notice from the same snapshot as the card before announcing a change.
                if (entry.Installed != null)
                {
                    var dependents = BrickInventory.Dependents(entry.Id, installed);
                    if (dependents.Length > 0)
                        _dependentsNotices.Add(entry.Id, "Required by: " + string.Join(", ", dependents) + ". Remove these first to remove this package.");
                }
                string compatibility = Compatibility(entry, false, null, installed);
                if (compatibility.Length > 0) _compatibilityNotices.Add(entry.Id, compatibility);
                if (!old.TryGetValue(entry.Id, out var previous) || previous.Installed?.packageId != entry.Installed?.packageId ||
                    previous.Installed?.version != entry.Installed?.version || previous.Installed?.git?.hash != entry.Installed?.git?.hash ||
                    previous.Catalogue?.source != entry.Catalogue?.source || previous.Catalogue?.version != entry.Catalogue?.version) continue;
                // Keep the object used by an in-flight check attached to its visible card.
                previous.Catalogue = entry.Catalogue; previous.Installed = entry.Installed;
                Entries[index] = previous;
            }
            Changed?.Invoke();
        }

        /// <summary>Returns the cached removal notice for a brick, or null when no direct dependents are installed.</summary>
        internal string GetDependentsNotice(string id) => _dependentsNotices.TryGetValue(id, out var notice) ? notice : null;

        /// <summary>Returns the compatibility warning from the current inventory or an empty string when none applies.</summary>
        internal string GetCompatibilityNotice(string id) => _compatibilityNotices.TryGetValue(id, out var notice) ? notice : string.Empty;

        /// <summary>Refreshes catalogue data and checks every card after an explicit request or opted-in opening.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task RefreshAndCheck() => RequestMetadata(true, true, Array.Empty<string>());

        /// <summary>Refreshes release pins and checks only the requested package identities against the current inventory.</summary>
        /// <param name="entries">Current cards whose stable package identities should be checked after refreshing.</param>
        /// <returns>The owned metadata request; no package operation is started.</returns>
        public Task RefreshAndCheck(IEnumerable<BrickEntry> entries)
            => RequestMetadata(true, false, entries.Where(item => !item.IsPlanned).Select(item => item.Id).ToArray());

        /// <summary>Cancels this window's read-only request without cancelling or changing a Unity package operation.</summary>
        public void CancelMetadata()
        {
            if (!CanCancelMetadata) return;
            _metadataUserCancelled = true;
            _metadataCancellation.Cancel();
        }

        /// <summary>Refreshes catalogue data alone without checking package sources or installing anything.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task RefreshCatalogue() => RequestMetadata(true, false, Array.Empty<string>(), check: false);

        // Package registration notifications refresh verification without dismissing an earlier rejected user action.
        /// <summary>Requests a check of changed packages after a package operation.</summary>
        internal Task CheckAfterPackageChange() => RequestMetadata(false, true, Array.Empty<string>(), false);

        /// <summary>Serializes individual or bulk metadata checks, including God's source.</summary>
        /// <param name="entries">Caller-supplied IEnumerable&lt;BrickEntry&gt; input selecting the entries for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task Check(IEnumerable<BrickEntry> entries)
        {
            if (_disposed) return Task.CompletedTask;
            try
            {
                return RequestMetadata(false, ReferenceEquals(entries, Entries), entries.Where(item => !item.IsPlanned).Select(item => item.Id).ToArray());
            }
            catch (Exception error)
            {
                ReportCheckFailure(error);
                return Task.FromException(error);
            }
        }

        /// <summary>Coalesces explicit metadata requests under one bounded, cancellable owner.</summary>
        private Task RequestMetadata(bool refresh, bool all, IEnumerable<string> ids, bool clearNotice = true, bool check = true)
        {
            if (_disposed) return Task.CompletedTask;
            bool pending = PendingMetadata;
            if (!pending)
            {
                CheckCompletedCount = CheckTotalCount = 0;
                CheckFailed = CheckUnavailable = false;
                _requestedIds.Clear(); _checkRequested = _checkAllRequested = _refreshRequested = _refreshPerformed = false;
            }
            if (clearNotice) ClearActionNotice();
            _checkRequested |= check;
            _checkAllRequested |= all;
            _refreshRequested |= refresh && !_refreshPerformed;
            foreach (string id in ids) _requestedIds.Add(id);
            if (pending) return _metadataTask;
            // Publish task ownership before callbacks can request another check.
            var completion = new TaskCompletionSource<bool>();
            _metadataTask = completion.Task;
            _metadataUserCancelled = false;
            _metadataCancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            _metadataCancellation.CancelAfter(TimeSpan.FromMinutes(5));
            _ = RunMetadata(completion, _metadataCancellation);
            return completion.Task;
        }

        /// <summary>Refreshes authoritative pins before bounded source checks and releases ownership on every outcome.</summary>
        private async Task RunMetadata(TaskCompletionSource<bool> completion, CancellationTokenSource requestCancellation)
        {
            CancellationToken cancellation = requestCancellation.Token;
            var checkedEntries = new HashSet<BrickEntry>();
            BrickEntry activeEntry = null;
            Exception failure = null;
            try
            {
                while (true)
                {
                    await WaitForMetadataIdle(cancellation);
                    if (_refreshRequested)
                    {
                        _refreshRequested = false; _refreshPerformed = true;
                        await Catalogue.Refresh(cancellation);
                        cancellation.ThrowIfCancellationRequested();
                        if (Catalogue.Failed || Catalogue.Cancelled)
                        {
                            // Cached cards remain useful inventory, but cannot verify this failed refresh.
                            foreach (var item in Entries.Where(item => !item.IsPlanned))
                                InvalidateAvailability(item, UPDATE_STATE.UNKNOWN, "Catalogue refresh did not succeed. Refresh Catalogue before checking this release.");
                            CheckFailed = Catalogue.Failed; CheckUnavailable = true;
                            ReportActionNotice("Catalogue Refresh Failed", Catalogue.Message, Catalogue.Failed ? CARD_TONE.RED : CARD_TONE.ORANGE);
                            return;
                        }
                        // A compilation/import may have begun while the catalogue was downloading.
                        continue;
                    }
                    // Resolve current cards after waiting; catalogue reloads can replace their objects.
                    var entry = Entries.FirstOrDefault(item => !item.IsPlanned &&
                        (_checkAllRequested || _requestedIds.Contains(item.Id)) && !checkedEntries.Contains(item));
                    if (entry == null) break;
                    activeEntry = entry;
                    Checking = true;
                    entry.UpdateState = UPDATE_STATE.CHECKING; entry.CheckMessage = "Preparing the update check…";
                    BrickEntry checkingEntry = entry;
                    void PublishStage()
                    {
                        if (_disposed || cancellation.IsCancellationRequested || !ReferenceEquals(activeEntry, checkingEntry) || !Entries.Contains(checkingEntry)) return;
                        CheckCompletedCount = checkedEntries.Count;
                        CheckTotalCount = checkedEntries.Count + Entries.Count(item => !item.IsPlanned &&
                            (_checkAllRequested || _requestedIds.Contains(item.Id)) && !checkedEntries.Contains(item));
                        Message = entry.Name + " · installed " + (entry.Installed?.version ?? "not installed") +
                            (string.IsNullOrEmpty(entry.AvailableVersion) ? "" : " · available " + entry.AvailableVersion) + "\n" + entry.CheckMessage;
                        Changed?.Invoke();
                    }
                    PublishStage();
                    cancellation.ThrowIfCancellationRequested();
                    using (var checkCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
                    {
                        try
                        {
                            Task check = CheckForTests != null ? CheckForTests(entry, PublishStage, checkCancellation.Token) :
                                UpdateChecker.CheckConfigured(entry, PublishStage, checkCancellation.Token);
                            await CatalogueService.AwaitMetadata(check, PackageCheckTimeoutForTests, cancellation);
                        }
                        catch (TimeoutException)
                        {
                            checkCancellation.Cancel();
                            // Retire the mutable card so an uncooperative late check cannot restore stale targets.
                            entry = RetireCheck(entry, UPDATE_STATE.FAILED, "Update check timed out. Retry this package when its source is reachable.");
                        }
                        finally { checkCancellation.Cancel(); }
                    }
                    cancellation.ThrowIfCancellationRequested();
                    checkedEntries.Add(entry);
                    CheckCompletedCount = checkedEntries.Count;
                    PublishStage();
                    Checking = false;
                    activeEntry = null;
                }
                if (_checkRequested)
                {
                    var selected = Entries.Where(checkedEntries.Contains).ToArray();
                    int failed = selected.Count(entry => entry.UpdateState == UPDATE_STATE.FAILED);
                    int unavailable = selected.Count(entry => entry.UpdateState == UPDATE_STATE.UNKNOWN ||
                        entry.UpdateState == UPDATE_STATE.LOCAL_DEVELOPMENT && string.IsNullOrEmpty(entry.AvailableVersion));
                    int review = selected.Count(entry => entry.UpdateState == UPDATE_STATE.VERSION_WARNING);
                    CheckFailed = failed > 0; CheckUnavailable = unavailable > 0 || review > 0;
                    Message = "Checked " + selected.Length + " package(s): " + selected.Count(entry => entry.CanUpdate) +
                        " update(s) available, " + selected.Count(entry => entry.IsInstallable) + " ready to install, " +
                        selected.Count(entry => entry.UpdateState == UPDATE_STATE.UP_TO_DATE || entry.UpdateState == UPDATE_STATE.INSTALLED_NEWER) +
                        " current or newer, " + failed + " failed, " + unavailable + " unavailable, " + review +
                        " needing version review. Each card shows its result.";
                    CheckResultMessage = Message;
                    CheckCompletedUtcTicks = DateTime.UtcNow.Ticks;
                }
                else Message = Catalogue.Message;
                if (ActionNoticeUtcTicks > 0) Message = ActionNoticeMessage;
            }
            catch (OperationCanceledException)
            {
                if (activeEntry != null) RetireCheck(activeEntry, UPDATE_STATE.UNKNOWN, "Update check cancelled. Availability is unknown; check again.");
                CheckUnavailable = true;
                bool timedOut = !_disposed && !_metadataUserCancelled;
                ReportActionNotice(timedOut ? "Update Check Timed Out" : "Update Check Cancelled",
                    timedOut ? "The catalogue/update request exceeded five minutes. Retry a selected package or refresh the catalogue." :
                    "The catalogue/update request was cancelled. No package operation was started. Select Refresh Catalogue or check again.");
            }
            catch (TimeoutException error)
            {
                ReportActionNotice("Update Check Not Started", "Update check timed out: " + error.Message + " Select Check for Updates again when ready.");
            }
            catch (Exception error)
            {
                if (activeEntry != null) RetireCheck(activeEntry, UPDATE_STATE.FAILED, "Update check failed: " + error.Message + " Retry this package.");
                ReportCheckFailure(error);
                failure = error;
            }
            finally
            {
                Checking = false; MetadataWaitReason = null;
                if (ReferenceEquals(_metadataCancellation, requestCancellation)) _metadataCancellation = null;
                requestCancellation.Dispose();
                if (failure != null) completion.TrySetException(failure); else completion.TrySetResult(true);
                if (!_disposed) Changed?.Invoke();
            }
        }

        /// <summary>Withdraws unverified install targets while retaining the installed package and catalogue identity.</summary>
        private static void InvalidateAvailability(BrickEntry entry, UPDATE_STATE state, string message)
        {
            entry.AvailableVersion = entry.TargetSource = entry.TargetCommit = entry.CheckedSource = null;
            entry.UpdateState = state; entry.CheckMessage = message; entry.LastChecked = DateTime.Now;
        }

        /// <summary>Replaces an abandoned card so late transport completion cannot change the visible inventory or its update target.</summary>
        private BrickEntry RetireCheck(BrickEntry entry, UPDATE_STATE state, string message)
        {
            int index = Entries.IndexOf(entry);
            if (index < 0) return entry;
            var replacement = new BrickEntry { Catalogue = entry.Catalogue, Installed = entry.Installed };
            InvalidateAvailability(replacement, state, message);
            Entries[index] = replacement;
            return replacement;
        }

        /// <summary>Waits for Unity and package operations to release the metadata reader, with cancellation and a bounded deadline.</summary>
        private async Task WaitForMetadataIdle(CancellationToken cancellation)
        {
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                cancellation.ThrowIfCancellationRequested();
                string reason = ExternalBusyReason ?? (Catalogue.Busy ? "The catalogue is refreshing. Wait for the refresh to finish." : null);
                if (reason == null) { MetadataWaitReason = null; return; }
                if (elapsed.Elapsed >= MetadataIdleTimeoutForTests) throw new TimeoutException(reason);
                if (MetadataWaitReason != reason)
                {
                    MetadataWaitReason = reason;
                    Message = "Update checks waiting: " + reason + " The check will resume automatically when ready.";
                    Changed?.Invoke();
                }
                await (IdleDelayForTests != null ? IdleDelayForTests(cancellation) : Task.Delay(100, cancellation));
            }
        }

        /// <summary>Publishes an unverified check result with retry guidance.</summary>
        private void ReportCheckFailure(Exception error)
        {
            if (_disposed) return;
            CheckFailed = true; CheckUnavailable = false;
            CheckResultMessage = Message = "Update checks could not complete: " + error.Message +
                " Previous availability does not verify this attempt. Retry the update check.";
            CheckCompletedUtcTicks = DateTime.UtcNow.Ticks;
            Changed?.Invoke();
        }

        /// <summary>Records a package action outcome and publishes it to active dashboard listeners.</summary>
        internal void ReportActionNotice(string heading, string message, CARD_TONE tone = CARD_TONE.ORANGE)
        {
            ActionNoticeTone = tone;
            ActionNoticeHeading = heading; ActionNoticeMessage = Message = message; ActionNoticeUtcTicks = DateTime.UtcNow.Ticks;
            if (!_disposed) Changed?.Invoke();
        }

        /// <summary>Clears the action's notice and its matching top-level message.</summary>
        private void ClearActionNotice()
        {
            if (Message == ActionNoticeMessage) Message = null;
            ActionNoticeHeading = ActionNoticeMessage = null; ActionNoticeUtcTicks = 0;
        }

        /// <summary>Cancels this window's metadata work and releases its subscriptions; no package action is queued.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Catalogue.Changed -= Rebuild;
            Changed = null;
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        /// <summary>Selects eligible cards for the requested action, then reviews their exact package group and mandatory dependencies.</summary>
        /// <param name="selected">Caller-supplied IEnumerable&lt;BrickEntry&gt; input selecting the selected for this operation.</param>
        /// <param name="updating">Caller-supplied bool input selecting the updating for this operation.</param>
        public void InstallOrUpdate(IEnumerable<BrickEntry> selected, bool updating)
        {
            // Bulk controls include current and unavailable cards; freeze only this action's eligible targets.
            var selection = selected.Where(item => updating ? PackageUpdateDisabledReason(item) == null : item.IsInstallable).ToArray();
            if (selection.Any(MultiplayerInstallDependencies.Applies)) _ = InstallWithDependencies(selection, updating);
            else TryInstallOrUpdate(selection, updating, null);
        }

        /// <summary>Resolves external releases for an explicit Multiplayer action, then reviews one frozen package transaction.</summary>
        /// <param name="selected">Current eligible package cards frozen before dependency resolution.</param>
        /// <param name="updating">Whether the selected packages are being updated rather than initially installed.</param>
        /// <param name="backgroundAuthorization">Current AI request authorization, or null for the normal manual confirmation.</param>
        /// <param name="cancellationToken">Cancels this invocation's dependency preparation before dispatch.</param>
        /// <returns>Whether the native queue accepted the complete verified package group.</returns>
        internal async Task<bool> InstallWithDependencies(BrickEntry[] selected, bool updating,
            Func<bool> backgroundAuthorization = null, CancellationToken cancellationToken = default)
        {
            if (UpdateBusyReason != null) { ReportActionNotice("Install Not Started", UpdateBusyReason); return false; }
            _preparingInstall = true;
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token, cancellationToken);
            cancellation.CancelAfter(TimeSpan.FromMinutes(2));
            try
            {
                var multiplayer = selected.Single(MultiplayerInstallDependencies.Applies);
                var targets = selected.Select(item => new ConfirmedTarget(item)).ToArray();
                var installed = InstalledPackagesForTests != null ? InstalledPackagesForTests() : PackageInfo.GetAllRegisteredPackages();
                if (InstalledPackagesForTests == null) MultiplayerInstallDependencies.CheckExistingImports(installed);
                var plan = await MultiplayerInstallDependencies.Resolve(multiplayer, installed,
                    DependencyReadForTests ?? CatalogueService.ReadMetadata,
                    stage => { Message = stage; Changed?.Invoke(); }, cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                if (targets.Any(target => !target.Matches(Entries.FirstOrDefault(item => item.Id == target.Id))))
                    throw new InvalidOperationException("The selected package changed while resolving dependencies. Check for Updates and review again.");
                _preparingInstall = false;
                return TryInstallOrUpdate(selected, updating, backgroundAuthorization, plan);
            }
            catch (OperationCanceledException)
            {
                if (!_disposed) ReportActionNotice("Install Not Started", "Multiplayer dependency resolution was cancelled or timed out. No package request was started; select the action again to retry.");
            }
            catch (Exception error)
            {
                if (!_disposed) ReportActionNotice("Install Not Started", "Multiplayer dependency resolution failed: " + error.Message);
            }
            finally { _preparingInstall = false; if (!_disposed) Changed?.Invoke(); }
            return false;
        }

        /// <summary>Dispatches a currently authorized AI update without displaying or focusing a window.</summary>
        /// <param name="selected">Checked installed cards belonging to this controller; an empty selection changes nothing.</param>
        /// <param name="confirmed">True only for the current user's explicit package-update request, never a saved preference.</param>
        /// <param name="cancellationToken">Cancels preparation before dispatch; an active native request must finish.</param>
        /// <returns>True only when the existing persistent package queue accepted the frozen transaction, not when installation finishes.</param>
        public async Task<bool> UpdateInBackgroundAsync(IEnumerable<BrickEntry> selected, bool confirmed,
            CancellationToken cancellationToken = default)
        {
            if (!confirmed || cancellationToken.IsCancellationRequested || _disposed) return false;
            var targets = selected?.ToArray() ?? throw new ArgumentNullException(nameof(selected));
            if (targets.Length == 0) return false;
            // Do not silently shrink an explicitly requested transaction or accept detached/stale cards.
            if (targets.Any(item => item == null || !Entries.Contains(item) || PackageUpdateDisabledReason(item) != null) ||
                targets.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != targets.Length)
            {
                ReportActionNotice("Background update not started", "Every selected card must have a current verified Git update. Refresh and check the requested packages again.");
                return false;
            }
            bool Authorized() => !cancellationToken.IsCancellationRequested;
            return targets.Any(MultiplayerInstallDependencies.Applies)
                ? await InstallWithDependencies(targets, true, Authorized, cancellationToken)
                : TryInstallOrUpdate(targets, true, Authorized);
        }

        /// <summary>Refuses legacy automatic package callers without evaluating their callbacks.</summary>
        /// <param name="stillAuthorized">The retained compatibility callback, which is never invoked.</param>
        /// <returns>False after reporting the explicit Update requirement.</returns>
        internal bool UpdateAutomatically(Func<bool> stillAuthorized)
        {
            ReportActionNotice("Automatic updates unavailable", CommandmentsIntegration.AutomaticUpdateUnavailableReason);
            return false;
        }

        /// <summary>Plans and reviews verified package targets, then rechecks their identity and admission before dispatch.</summary>
        /// <param name="selected">The cards selected by the current invocation.</param>
        /// <param name="updating">Whether this is an update of installed packages.</param>
        /// <param name="backgroundAuthorization">The current AI invocation's confirmation guard, or null for the manual dialog.</param>
        /// <param name="externalDependencies">The verified external dependency plan for the selected package.</param>
        /// <returns>Whether the native queue accepted the confirmed plan.</returns>
        private bool TryInstallOrUpdate(IEnumerable<BrickEntry> selected, bool updating, Func<bool> backgroundAuthorization,
            MultiplayerInstallDependencies.Plan externalDependencies = null)
        {
            if (_disposed) return false;
            string action = updating ? "Update" : "Install";
            string blocked = UpdateBusyReason;
            if (blocked != null)
            { ReportActionNotice(action + " Not Started", action + " not started: " + blocked + " Select " + action + " again when ready."); return false; }
            try
            {
                var selectedIds = new HashSet<string>(selected.Select(item => item.Id));
                var chosen = Entries.Where(item => selectedIds.Contains(item.Id) &&
                    (updating ? UpdateDisabledReason(item) == null : item.IsInstallable)).ToDictionary(item => item.Id);
                string[] dependencyWarnings = AddDependencies(chosen);
                var ordered = BrickInventory.Order(chosen.Values);
                if (ordered.Count == 0)
                { ReportActionNotice(action + " Not Started", action + " not started: no selected package has a verified actionable source. Check for Updates, then select the package action again."); return false; }
                if (ordered.Any(MultiplayerInstallDependencies.Applies) && externalDependencies == null)
                    throw new InvalidOperationException("Select the manual Multiplayer Install or Update action to resolve and review its latest dependencies.");
                externalDependencies?.Validate(InstalledPackagesForTests != null ? InstalledPackagesForTests() : PackageInfo.GetAllRegisteredPackages());
                // Core owns recovery and has no vendor dependency. A mixed/dependent batch still needs full admission.
                bool requiresDependentAdmission = ordered.Any(item => item.Id != "com.geurts.gameforge.compatibility");
                string tools = requiresDependentAdmission ? RequiredToolProblemForTests != null ? RequiredToolProblemForTests() : ToolProblem() : null;
                if (tools != null) { ReportActionNotice(action + " Not Started", action + " not started: " + tools); return false; }
                if (ordered.Any(item => string.IsNullOrEmpty(item.TargetSource) || string.IsNullOrEmpty(item.AvailableVersion)))
                { ReportActionNotice(action + " Not Started", action + " not started: the selected source is no longer verified. Check for Updates, then select the action again."); return false; }
                var targets = ordered.Select(item => new ConfirmedTarget(item)).ToArray();
                string warnings = string.Join("\n", dependencyWarnings.Concat(ordered.Select(item => Compatibility(item, true, ordered))).Where(text => text.Length > 0));
                string details = string.Join("\n", ordered.Select(item => item.Name + ": " + (item.Installed?.version ?? "not installed") + " → " + (item.AvailableVersion ?? item.Catalogue.version)));
                if (externalDependencies != null) details += "\n\nMultiplayer dependencies (newest verified compatible stable releases):\n" + externalDependencies.Summary;
                if (backgroundAuthorization != null && (warnings.Length > 0 || ordered.Any(item => item.UpdateState == UPDATE_STATE.VERSION_WARNING)))
                {
                    ReportActionNotice("Background packages need review", "Use Update All to review compatibility differences before updating.\n" + warnings);
                    return false;
                }
                bool confirmed = backgroundAuthorization != null ? backgroundAuthorization() : Confirm(updating ? "Update Geurts Game Forge packages" : "Install Geurts Game Forge packages",
                    details + "\n\n" + warnings + "\nUnity may download dependencies and reload scripts. Existing settings are retained.", warnings.Length > 0 ? "Continue" : updating ? "Update" : "Install", "Cancel");
                if (_disposed) return false;
                // Confirmation may yield control to other Editor work. Never defer a mutation past this gate.
                blocked = UpdateBusyReason;
                if (confirmed && blocked != null)
                { ReportActionNotice(action + " Not Started", action + " not started: " + blocked + " Select " + action + " again when ready."); return false; }
                if (confirmed && targets.Any(target => !target.Matches(Entries.FirstOrDefault(item => item.Id == target.Id))))
                { ReportActionNotice(action + " Not Started", action + " not started: package availability or the confirmed source changed while confirmation was open. Check for Updates and review the action again."); return false; }
                if (confirmed && requiresDependentAdmission)
                {
                    string currentTools = RequiredToolProblemForTests != null ? RequiredToolProblemForTests() : ToolProblem();
                    if (currentTools != null)
                    { ReportActionNotice(action + " Not Started", action + " not started: required compatibility changed during review. " + currentTools + " Review the current prerequisites before trying again."); return false; }
                }
                ClearActionNotice();
                if (confirmed) externalDependencies?.Validate(InstalledPackagesForTests != null ? InstalledPackagesForTests() : PackageInfo.GetAllRegisteredPackages());
                if (confirmed && externalDependencies != null && InstalledPackagesForTests == null)
                    MultiplayerInstallDependencies.CheckExistingImports(PackageInfo.GetAllRegisteredPackages());
                if (confirmed && backgroundAuthorization != null && !backgroundAuthorization()) return false;
                var jobs = (externalDependencies?.Jobs ?? Array.Empty<PackageJob>()).Concat(targets.Select(target => target.Job)).ToArray();
                bool grouped = externalDependencies != null;
                bool started = BeginForTests != null ? BeginForTests(jobs, confirmed) : grouped ?
                    PackageOperations.instance.BeginTogether(jobs, confirmed) : PackageOperations.instance.Begin(jobs, confirmed);
                if (confirmed && !started)
                    ReportActionNotice(action + " Not Started", action + " not started: " + (UpdateBusyReason ?? "Unity did not accept the package operation.") + " Select " + action + " again when ready.");
                return confirmed && started;
            }
            catch (Exception error) { ReportActionNotice(action + " Not Started", action + " not started: " + error.Message); return false; }
        }

        // Snapshot exactly what the dialog describes; never fall back to unchecked catalogue data afterwards.
        /// <summary>Retains the exact installed and verified target state used by package review.</summary>
        private sealed class ConfirmedTarget
        {
            internal readonly string Id;
            internal readonly PackageJob Job;
            private readonly BrickEntry _entry;
            private readonly UPDATE_STATE _state;
            private readonly string _installedId, _installedVersion, _installedCommit;

            /// <summary>Captures the reviewed target and prepares its matching package job.</summary>
            internal ConfirmedTarget(BrickEntry entry)
            {
                _entry = entry; Id = entry.Id; _state = entry.UpdateState;
                _installedId = entry.Installed?.packageId; _installedVersion = entry.Installed?.version; _installedCommit = entry.Installed?.git?.hash;
                Job = new PackageJob { id = Id, name = entry.Name, source = entry.TargetSource, version = entry.AvailableVersion,
                    commit = entry.TargetCommit, updating = entry.Installed != null };
            }

            /// <summary>Checks that the current card still represents the reviewed installed and target revisions.</summary>
            internal bool Matches(BrickEntry current) => ReferenceEquals(current, _entry) && current.UpdateState == _state &&
                (current.Installed != null ? PackageUpdateDisabledReason(current) == null : current.IsInstallable) &&
                current.TargetSource == Job.source && current.AvailableVersion == Job.version && current.TargetCommit == Job.commit &&
                current.Installed?.packageId == _installedId && current.Installed?.version == _installedVersion && current.Installed?.git?.hash == _installedCommit;
        }

        /// <summary>Resolves required changes against the current registered package inventory.</summary>
        private string[] AddDependencies(Dictionary<string, BrickEntry> selected) =>
            AddDependencies(selected, Entries, InstalledPackagesForTests != null ? InstalledPackagesForTests() : PackageInfo.GetAllRegisteredPackages());

        // Plan only verified dependency changes; the caller presents the complete group in its one confirmation.
        /// <summary>Adds verified dependency jobs in bounded passes and returns minimum-version warnings for unresolved constraints.</summary>
        internal static string[] AddDependencies(Dictionary<string, BrickEntry> selected, IEnumerable<BrickEntry> entries, IEnumerable<PackageInfo> installedPackages)
        {
            var available = entries.ToArray();
            var installed = installedPackages.ToDictionary(package => package.name);
            var warnings = new List<string>();
            for (int pass = 0; pass < available.Length; pass++)
            {
                bool added = false;
                foreach (var item in selected.Values.ToArray())
                    foreach (var dependency in item.Catalogue?.dependencies ?? Array.Empty<CatalogueDependency>())
                    {
                        bool hasMinimum = SemanticVersion.TryParse(dependency.minimumVersion, out var minimum);
                        if (selected.TryGetValue(dependency.id, out var planned))
                        {
                            if (hasMinimum && (!SemanticVersion.TryParse(planned.AvailableVersion, out var plannedVersion) || plannedVersion.CompareTo(minimum) < 0))
                                warnings.Add(DependencyWarning(dependency, "The selected target " + (planned.AvailableVersion ?? "version is unknown") + " does not satisfy this minimum."));
                            else if (!hasMinimum && !string.IsNullOrEmpty(dependency.minimumVersion))
                                warnings.Add(DependencyWarning(dependency, "The required version cannot be verified; the explicitly selected source is unchanged."));
                            continue;
                        }
                        var candidate = available.FirstOrDefault(entry => entry.Id == dependency.id);
                        if (!installed.TryGetValue(dependency.id, out var current))
                        {
                            if (candidate?.IsInstallable != true) throw new InvalidOperationException("Required package " + dependency.id + " has no installable release in this catalogue. Install its real source through Unity Package Manager first.");
                            selected.Add(candidate.Id, candidate); added = true;
                            continue;
                        }
                        if (string.IsNullOrEmpty(dependency.minimumVersion)) continue;
                        if (!hasMinimum || !SemanticVersion.TryParse(current.version, out var currentVersion))
                        {
                            warnings.Add(DependencyWarning(dependency, "The installed or required version cannot be verified; its source is unchanged."));
                            continue;
                        }
                        if (currentVersion.CompareTo(minimum) >= 0) continue;
                        if ((current.source == PackageSource.Git || current.source == PackageSource.Registry) &&
                            candidate != null && !candidate.IsLocal && candidate.CanUpdate &&
                            SemanticVersion.TryParse(candidate.AvailableVersion, out var nextVersion) && nextVersion.CompareTo(minimum) >= 0)
                        {
                            selected.Add(candidate.Id, candidate); added = true;
                            continue;
                        }
                        string reason = current.source == PackageSource.Local || current.source == PackageSource.Embedded
                            ? "Its local or embedded source is preserved; changing that source requires an explicit package action."
                            : current.source != PackageSource.Git && current.source != PackageSource.Registry
                            ? "Its installed source cannot be updated automatically; choose its dependency update explicitly through Unity Package Manager."
                            : "No verified actionable update meeting this minimum is available. Check for updates or use Unity Package Manager.";
                        warnings.Add(DependencyWarning(dependency, "Installed " + current.version + ". " + reason));
                    }
                if (!added) break;
            }
            return warnings.Distinct().ToArray();
        }

        /// <summary>Formats the required dependency version, the unresolved reason and the remedy.</summary>
        private static string DependencyWarning(CatalogueDependency dependency, string reason) => dependency.id +
            " requires at least " + dependency.minimumVersion + ". " + reason +
            " Update this dependency first. Continuing can leave compilation errors; choose Cancel to resolve it before proceeding.";

        /// <summary>Requires confirmation naming both the package and its settings before removing either.</summary>
        /// <param name="entry">Caller-supplied BrickEntry input selecting the entry for this operation.</param>
        public void Remove(BrickEntry entry)
        {
            if (_disposed || Busy || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                PackageOperations.ValidateRemoval(entry.Id);
                bool confirmed = Confirm("Remove " + entry.Name,
                    "Remove " + entry.Name + " and permanently delete its own saved settings?\n\nReinstalling will use fresh defaults. Other project files and shared third-party tools are retained." + (entry.Id == BrickHost.GodId ? "\n\nThe Game Forge God will close when God is removed. Its removal result is recorded in Library/GeurtsGameForge/operations.json." : ""), "Remove package and settings", "Cancel");
                PackageOperations.instance.Begin(new[] { new PackageJob { id = entry.Id, name = entry.Name, remove = true } }, confirmed);
            }
            catch (Exception error) { Message = error.Message; Changed?.Invoke(); }
        }

        /// <summary>Stops or starts a registered brick without uninstalling it.</summary>
        /// <param name="entry">Caller-supplied BrickEntry input selecting the entry for this operation.</param>
        /// <param name="enabled">Requested enabled preference; provider startup and cleanup retain the owning lifecycle checks.</param>
        public void Toggle(BrickEntry entry, bool enabled)
        {
            try
            {
                string reason = ModuleToggleUnavailableReason(entry);
                if (reason != null) { ReportActionNotice("Module not changed", reason); return; }
                if (entry.Id == BrickHost.DocumentationId) DocumentationBridge.SetModuleEnabled(enabled);
                else ModuleRegistry.SetEnabled(entry.Id, enabled);
                var registration = ModuleRegistry?.Find(entry.Id);
                if (enabled && registration?.Status == BRICK_STATUS.FAILED)
                    ReportActionNotice("Module startup failed", registration.Message, CARD_TONE.RED);
                else ReportActionNotice(enabled ? "Module enabled" : "Module disabled",
                    entry.Name + (enabled ? " enabled with its retained settings." : " stopped; its package and settings are retained."), CARD_TONE.GREEN);
            }
            catch (Exception error) { ReportActionNotice("Module not changed", error.Message, CARD_TONE.RED); }
        }

        internal Func<BrickRegistry> ModuleRegistryForTests;
        internal BrickRegistry ModuleRegistry => ModuleRegistryForTests?.Invoke() ?? BrickHost.Current;
        /// <summary>Reads an installed module's enabled state from its owning preferences.</summary>
        internal bool ModuleEnabled(BrickEntry entry) => entry.Id == BrickHost.GodId ||
            (entry.Id == BrickHost.DocumentationId ? DocumentationBridge.ModuleEnabled :
                ModuleRegistry?.Settings.Read(entry.Id).enabled ?? true);

        // The checkbox and deferred action use the same policy; never stop an in-flight operation.
        /// <summary>Explains current lifecycle, tool or operation constraints that block a module toggle.</summary>
        internal string ModuleToggleUnavailableReason(BrickEntry entry)
        {
            if (entry?.Installed == null) return "Install this package before enabling its module.";
            if (entry.Id == BrickHost.GodId) return "God stays on to manage the other modules.";
            if (_disposed) return "Open Game Forge God again before changing modules.";
            if (Busy || BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy || BuildPipeline.isBuildingPlayer)
                return "Wait for the current operation to finish and exit Play Mode before changing modules.";
            if (entry.Id == BrickHost.DocumentationId)
                return !DocumentationBridge.SupportsModuleToggle ? "Update the Commandments Companion package to 0.12.0 or later to switch its module on or off." :
                    DocumentationBridge.ModuleToggleUnavailableReason;
            return ModuleRegistry?.Find(entry.Id) == null ? "No module lifecycle is registered. Resolve compilation or registration errors first." : null;
        }

        /// <summary>Rechecks current dependency sources, compiler settings and required tools before a package action.</summary>
        /// <returns>An actionable prerequisite reason, or null when the required local checks pass.</returns>
        public static string ToolProblem()
        {
            var report = Geurts.GameForge.Compatibility.Editor.CompatibilityPreflight.InspectInstalledPrerequisites();
            string problem = CacheCompatibilityStatus(report.Admitted, report.Findings);
            if (problem != null) return problem;
            bool odin = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Any(assembly => assembly.GetName().Name == "Sirenix.OdinInspector.Editor");
            bool quantum = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Any(assembly => assembly.GetName().Name == "QFSW.QC");
            _compatibilityProblem = odin && quantum ? null : "Required tools are missing: " + (!odin ? "Odin Inspector. " : "") + (!quantum ? "Quantum Console. " : "") + "Import your licensed tools before installing or compiling Geurts packages. These commercial assets are installed separately.";
            return _compatibilityProblem;
        }

        private static bool _compatibilityChecked;
        private static string _compatibilityProblem;

        internal static bool ToolCheckPending => !_compatibilityChecked;
        internal static string CachedToolProblem => _compatibilityProblem;

        /// <summary>Withdraws the previous observation and queues a fresh local prerequisite check.</summary>
        internal static void RequestToolCheck()
        {
            _compatibilityChecked = false;
            _compatibilityProblem = CompatibilityDetails = null;
        }

        /// <summary>Services one queued prerequisite check when the dashboard observes an idle Editor.</summary>
        internal static bool RefreshToolCheck(bool editorIdle)
        {
            if (!editorIdle || !ToolCheckPending) return false;
            ToolProblem();
            return true;
        }

        /// <summary>Retains the complete findings separately from the bounded dashboard and action explanation.</summary>
        internal static string CompatibilityDetails { get; private set; }

        /// <summary>Caches one inspection without expanding every dependency finding into the main dashboard.</summary>
        internal static string CacheCompatibilityStatus(bool admitted, string[] findings)
        {
            CompatibilityDetails = admitted ? null : string.Join("\n\n", findings ?? Array.Empty<string>());
            _compatibilityProblem = admitted ? null : "Compatibility needs action. Review compiler settings and installed dependency sources in Compatibility.";
            _compatibilityChecked = true;
            return _compatibilityProblem;
        }

        // Keep status local to God so older Commandments Companion packages remain compatible.
        private static readonly bool _odinAvailable = HasToolType("Sirenix.OdinInspector.Editor", "Sirenix.OdinInspector.Editor.OdinEditorWindow") &&
            HasToolType("Sirenix.OdinInspector.Editor", "Sirenix.OdinInspector.Editor.PropertyTree");
        private static readonly bool _quantumAvailable = HasToolType("QFSW.QC", "QFSW.QC.QuantumConsole") &&
            HasToolType("QFSW.QC", "QFSW.QC.QuantumConsoleProcessor");

        /// <summary>Reports required tool availability in the current Unity assembly and compilation context.</summary>
        internal static (string Message, Color Background) ToolStatus(string tool)
        {
            Color waiting = ForgeEditorTheme.Warning;
            Color unavailable = ForgeEditorTheme.Error;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return ("Checking — Unity is compiling or importing", waiting);
            if (EditorUtility.scriptCompilationFailed)
                return ("Unavailable — fix Unity script errors", unavailable);
            bool available;
            switch (tool)
            {
                case "Odin Inspector": available = _odinAvailable; break;
                case "Quantum Console": available = _quantumAvailable; break;
                default: return ("Not verified", waiting);
            }
            return available ? ("Installed and ready", ForgeEditorTheme.Green)
                : ("Missing or unavailable", unavailable);
        }

        /// <summary>Checks the named tool type only in assemblies loaded in Unity's current context.</summary>
        /// <param name="assemblyName">Exact installed tool assembly name.</param>
        /// <param name="typeName">Fully qualified tool type required by the existing integration.</param>
        /// <returns>Whether the current tool assembly contains the required type.</returns>
        private static bool HasToolType(string assemblyName, string typeName) =>
            UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Any(assembly => assembly.GetName().Name == assemblyName &&
                assembly.GetType(typeName, false) != null);

        /// <summary>Explains version concerns without treating compatibility alone as an automatic block.</summary>
        /// <param name="entry">Caller-supplied BrickEntry input selecting the entry for this operation.</param>
        /// <param name="includeUpdateWarning">Caller-supplied bool input selecting the include update warning for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string Compatibility(BrickEntry entry, bool includeUpdateWarning = true)
            => Compatibility(entry, includeUpdateWarning, null);

        /// <summary>Formats Unity and dependency warnings using an optional inventory snapshot or the current package registry.</summary>
        internal static string Compatibility(BrickEntry entry, bool includeUpdateWarning, IReadOnlyCollection<BrickEntry> plannedUpdates,
            PackageInfo[] installedPackages = null)
        {
            var warnings = new List<string>();
            if (includeUpdateWarning && entry.UpdateState == UPDATE_STATE.VERSION_WARNING) warnings.Add(entry.CheckMessage);
            string unity = Application.unityVersion;
            string majorMinor = string.Join(".", unity.Split('.').Take(2));
            if (Version.TryParse(majorMinor, out var current))
            {
                if (Version.TryParse(entry.Catalogue?.minimumUnity, out var minimum) && current < minimum) warnings.Add("Unity " + unity + " is below the declared minimum " + minimum + ". Compilation is not guaranteed.");
                if (Version.TryParse(entry.Catalogue?.maximumUnity, out var maximum) && current > maximum) warnings.Add("Unity " + unity + " is newer than the verified range ending at " + maximum + ".");
            }
            foreach (var dependency in entry.Catalogue?.dependencies ?? Array.Empty<CatalogueDependency>())
            {
                // The dependency planner already compares installed and queued versions for the confirmation.
                // Standalone card messages still describe today's installed dependency below.
                if (plannedUpdates != null) continue;
                installedPackages ??= PackageInfo.GetAllRegisteredPackages();
                var installed = installedPackages.FirstOrDefault(item => item.name == dependency.id);
                if (installed != null && SemanticVersion.TryParse(installed.version, out var version) && SemanticVersion.TryParse(dependency.minimumVersion, out var required) && version.CompareTo(required) < 0)
                    warnings.Add(dependency.id + " requires at least " + dependency.minimumVersion + "; installed " + installed.version + ". Unity must resolve this dependency before compilation can succeed.");
            }
            return string.Join("\n", warnings);
        }
    }
}
