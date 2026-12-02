// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Editor
{
    public enum OPERATION_STATE { READY, RUNNING, SUCCEEDED, FAILED, CANCELLED }
    /// <summary>One explicit package operation with its verified owner, version, source and removal intent.</summary>
    [Serializable]
    public sealed class PackageJob
    {
        public string id, name, source, version, commit;
        public bool remove;
        public bool updating;
        public bool compatibilityPreparedSource;

        /// <summary>Detaches an approved package target from its caller's mutable plan.</summary>
        /// <returns>A copy containing all dispatch and verification fields.</returns>
        internal PackageJob Copy() => (PackageJob)MemberwiseClone();
    }
    /// <summary>Persisted progress and outcome metadata for God&apos;s owned package-operation queue.</summary>
    [Serializable]
    public sealed class OperationRecord
    {
        public string operationId;
        public string confirmationPolicy;
        public string confirmationSession;
        public OPERATION_STATE state;
        public List<PackageJob> jobs = new List<PackageJob>();
        public int index;
        public string message = "Ready. Select a package action to begin.";
        public List<string> history = new List<string>();
        public bool dispatched;
        public bool groupedInstalls;
        public long updatedUtcTicks;
    }

    /// <summary>One serialized Unity package request at a time; operation intent and results survive editor reloads.</summary>
    [InitializeOnLoad]
    public sealed class PackageOperations : ScriptableSingleton<PackageOperations>
    {
        [SerializeField, Tooltip("Unity add-operation handle retained across assembly reloads.")]
        private AddRequest _add;
        [SerializeField, Tooltip("Unity removal-operation handle retained across assembly reloads.")]
        private RemoveRequest _remove;
        [SerializeField, Tooltip("Related Git installations resolved in one Unity dependency transaction.")]
        private AddAndRemoveRequest _group;
        [SerializeField, Tooltip("Current package operation and its per-package outcome history.")]
        private OperationRecord _record;
        private bool _reloadLocked;
        internal const string ManualConfirmationPolicy = "explicit_user_action_1";
        internal const string ConfirmationSessionKey = "GeurtsGameForge.God.PackageConfirmedPlan";
        private double _nextDispatch;
        private static string RecordPath => Path.Combine(CatalogueService.ProjectRoot, "Library/GeurtsGameForge/operations.json");
        public OperationRecord Record => _record ?? (_record = Load());
        public bool Busy => Record.state == OPERATION_STATE.RUNNING;
        public static event Action Changed;

        /// <summary>Reconciles retained package status once after the Editor loads this owner.</summary>
        static PackageOperations()
        {
            EditorApplication.delayCall += () => instance.Resume();
        }

        /// <summary>Starts an explicitly confirmed operation group. Cancellation never calls Unity or writes settings.</summary>
        /// <param name="jobs">Caller-supplied IEnumerable&lt;PackageJob&gt; input selecting the jobs for this operation.</param>
        /// <param name="confirmed">True only after a current user action and confirmation of these exact targets; saved consent is insufficient.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool Begin(IEnumerable<PackageJob> jobs, bool confirmed)
        {
            if (Busy) return false;
            if (!confirmed) { _record = new OperationRecord { state = OPERATION_STATE.CANCELLED, message = "Cancelled. Packages and settings are unchanged." }; Persist(); return false; }
            if (BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy || ForgeSetupRegistry.FindOwner<IForgeProjectTools>("com.geurts.gameforge.angels")?.Busy == true) throw new InvalidOperationException("Wait for owning Forge project work to finish before changing packages.");
            if (DocumentationBridge.BlocksPackageOperations)
                throw new InvalidOperationException("Wait for Commandments Companion operations to finish and resolve missing required tools before changing packages.");
            var list = jobs.ToList();
            if (list.Count == 0) return false;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Wait until Unity finishes compiling/importing and exit Play Mode before changing packages.");
            foreach (var job in list)
            {
                if (!ValidJobIdentity(job)) throw new ArgumentException("Invalid job identity.");
                if (job.remove) ValidateRemoval(job.id);
                else ValidateInstall(job, PackageInfo.GetAllRegisteredPackages().FirstOrDefault(item => item.name == job.id));
            }
            _record = new OperationRecord { operationId = Guid.NewGuid().ToString("N"), confirmationPolicy = ManualConfirmationPolicy, confirmationSession = Guid.NewGuid().ToString("N"), jobs = list.Select(job => job.Copy()).ToList(), state = OPERATION_STATE.RUNNING, message = "Preparing " + list.Count + " package operation(s)." };
            RememberConfirmation(Record);
            Persist(); Resume(); return true;
        }

        /// <summary>Resolves explicitly confirmed related Git installs together before script import. Reuses this queue's validation, status and restart verification.</summary>
        /// <param name="jobs">Caller-supplied IEnumerable&lt;PackageJob&gt; input selecting the jobs for this operation.</param>
        /// <param name="confirmed">True only after a current user action and confirmation of these exact targets; saved consent is insufficient.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool BeginTogether(IEnumerable<PackageJob> jobs, bool confirmed)
        {
            if (Busy) return false;
            if (!confirmed) return Begin(Array.Empty<PackageJob>(), false);
            var list = jobs?.ToList() ?? throw new ArgumentNullException(nameof(jobs));
            if (list.Count == 0) return false;
            if (list.Any(job => job == null || job.remove) || list.Select(job => job.id).Distinct(StringComparer.Ordinal).Count() != list.Count)
                throw new ArgumentException("Grouped installations require distinct install jobs; removals use the ordinary queue.");
            if (BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy || ForgeSetupRegistry.FindOwner<IForgeProjectTools>("com.geurts.gameforge.angels")?.Busy == true) throw new InvalidOperationException("Wait for owning Forge project work to finish before changing packages.");
            if (DocumentationBridge.BlocksPackageOperations || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Finish documentation operations and wait for an idle Editor outside Play Mode.");
            foreach (var job in list)
            {
                if (!ValidJobIdentity(job)) throw new ArgumentException("Invalid job identity.");
                ValidateInstall(job, PackageInfo.GetAllRegisteredPackages().FirstOrDefault(item => item.name == job.id));
            }
            _record = new OperationRecord { operationId = Guid.NewGuid().ToString("N"), confirmationPolicy = ManualConfirmationPolicy, confirmationSession = Guid.NewGuid().ToString("N"), jobs = list.Select(job => job.Copy()).ToList(), groupedInstalls = true, state = OPERATION_STATE.RUNNING, message = "Preparing related Git installations in one dependency transaction." };
            RememberConfirmation(Record);
            Persist(); Resume(); return true;
        }

        /// <summary>Retries the failed item and remaining group after the user reconfirms it.</summary>
        /// <param name="confirmed">True only after a current user action and confirmation of these exact targets; saved consent is insufficient.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool Retry(bool confirmed)
        {
            if (Record.state != OPERATION_STATE.FAILED) return false;
            return Record.groupedInstalls ? BeginTogether(Record.jobs, confirmed) : Begin(Record.jobs.Skip(Record.index).ToArray(), confirmed);
        }

        /// <summary>Cancels queued items after the current Unity request; Unity cannot cancel an active Add or Remove.</summary>
        public void CancelRemaining()
        {
            if (!Busy) return;
            if (Record.dispatched)
            {
                if (Record.groupedInstalls) { Record.history.Add("The active grouped Unity request cannot be cancelled. Every requested installation will finish together."); Persist(); return; }
                bool confirmed = VerifyConfirmation(Record);
                if (Record.jobs.Count > Record.index + 1) Record.jobs.RemoveRange(Record.index + 1, Record.jobs.Count - Record.index - 1);
                if (confirmed) RememberConfirmation(Record);
                Record.history.Add("Remaining queued operations cancelled. The active Unity request will finish.");
            }
            else { Record.state = OPERATION_STATE.CANCELLED; Record.message = "Queued package operations cancelled."; RetirePolling(); }
            Persist();
        }

        /// <summary>Checks actual installed dependents and Unity's package-source removal restrictions.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        public static void ValidateRemoval(string id)
        {
            var all = PackageInfo.GetAllRegisteredPackages();
            var dependents = BrickInventory.Dependents(id, all);
            if (dependents.Length > 0) throw new InvalidOperationException("Remove dependent packages first: " + string.Join(", ", dependents));
            var package = all.FirstOrDefault(item => item.name == id);
            if (package == null) throw new InvalidOperationException("This package is no longer installed.");
            if (package.source == PackageSource.Embedded) throw new InvalidOperationException("This embedded package is a source directory. Move its source out of Packages using your development workflow before removing it; God does not delete source code.");
            if (!package.isDirectDependency) throw new InvalidOperationException("This is an indirect dependency. Remove the package requiring it first.");
        }

        /// <summary>Reattaches the active queue and reconciles a previously dispatched request without duplicating it.</summary>
        private void Resume()
        {
            EditorApplication.update -= Poll;
            if (!Busy || StopUnconfirmedPendingWork()) return;
            EditorApplication.update += Poll;
            if (Record.dispatched && _add == null && _remove == null && _group == null)
            {
                // Handles are session-scoped. After an Editor restart verify reality without repeating a mutation.
                try
                {
                    var job = Record.jobs[Record.index];
                    if (Record.groupedInstalls) { if (Record.jobs.All(Matches)) CompleteGroup(); else Fail("Unity restarted before the grouped result was available. Review installed packages and Retry; no duplicate request was started."); }
                    else if (Matches(job)) CompleteItem("Verified the package result from installed state.", VerifyConfirmation(Record));
                    else Fail("Unity restarted before the operation result was available. The installed state does not match the requested result. Review the package and Retry; no duplicate request was started.");
                }
                catch (Exception error) { Fail("Could not finish the package operation after restart: " + error.Message); }
            }
            else { Record.message = "Resuming package operations after Unity reload."; Persist(); }
        }

        /// <summary>Advances one confirmed native package request when the owner and Editor are ready.</summary>
        private void Poll()
        {
            if (!Busy) { EditorApplication.update -= Poll; return; }
            try
            {
                if (Record.groupedInstalls) { PollGroup(); return; }
                var job = Record.jobs[Record.index];
                if (!Record.dispatched)
                {
                    if (EditorApplication.timeSinceStartup < _nextDispatch || !CanDispatch() || StopUnconfirmedPendingWork()) return;
                    string packageId = job.id;
                    string source = job.source;
                    bool removing = job.remove;
                    if (removing) ValidateRemoval(packageId);
                    else ValidateInstall(job, PackageInfo.GetAllRegisteredPackages().FirstOrDefault(item => item.name == job.id));
                    Record.dispatched = true;
                    RememberConfirmation(Record);
                    Record.message = "Package " + (Record.index + 1) + " of " + Record.jobs.Count + ": " +
                        (job.remove ? "Removing " : job.updating ? "Installing update for " : "Installing ") + job.name +
                        (string.IsNullOrEmpty(job.version) ? "" : " " + job.version) +
                        (job.remove ? ". Waiting for Unity Package Manager to confirm removal." :
                        ". Waiting for Unity Package Manager to resolve dependencies and return the requested package. Unity does not report a download percentage.");
                    Persist();
                    if (removing)
                    {
                        // Keep our code alive until Unity confirms removal and the exact settings file is deleted.
                        EditorApplication.LockReloadAssemblies(); _reloadLocked = true;
                        _remove = Client.Remove(packageId);
                    }
                    else _add = Client.Add(source);
                    return;
                }
                Request request = job.remove ? (Request)_remove : _add;
                if (request == null) { Fail("Unity's package operation handle was lost. Review installed state, then Retry."); return; }
                if (!request.IsCompleted) return;
                if (request.Status == StatusCode.Failure) { Fail("Unity could not " + (job.remove ? "remove " : "install ") + job.name + ": " + (request.Error?.message ?? "No error details were returned.")); return; }
                if (!job.remove && (_add.Result == null || _add.Result.name != job.id || (!string.IsNullOrEmpty(job.version) && _add.Result.version != job.version) || (!string.IsNullOrEmpty(job.commit) && _add.Result.git?.hash != job.commit) || _add.Result.source != PackageSource.Git))
                { Fail("Unity resolved a different package, version or commit than requested. Review dependency constraints before Retry. Saved settings have been retained."); return; }
                CompleteItem(job.remove ? "Package removed." : InstalledItemMessage(_add.Result.version, Record.index + 1 < Record.jobs.Count), VerifyConfirmation(Record));
            }
            catch (Exception error) { Fail(error.Message); }
        }

        /// <summary>Dispatches or observes a confirmed related set in one native Unity transaction.</summary>
        private void PollGroup()
        {
            if (!Record.dispatched)
            {
                if (!CanDispatch() || StopUnconfirmedPendingWork()) return;
                var installed = PackageInfo.GetAllRegisteredPackages();
                foreach (var job in Record.jobs) ValidateInstall(job, installed.FirstOrDefault(item => item.name == job.id));
                string[] sources = Record.jobs.Select(job => job.source).ToArray();
                Record.dispatched = true;
                RememberConfirmation(Record);
                Record.message = "Resolving " + Record.jobs.Count + " related Git installations together. Compilation and import are reported separately."; Persist();
                _group = Client.AddAndRemove(sources, Array.Empty<string>());
            }
            if (_group == null || !_group.IsCompleted) return;
            if (_group.Status != StatusCode.Success) { Fail(_group.Error?.message ?? "Unity grouped package request failed."); return; }
            if (!Record.jobs.All(job => Matches(job, _group.Result))) { Fail("Unity returned a grouped result that does not match every requested identity, version and exact Git commit."); return; }
            CompleteGroup();
        }

        /// <summary>Records verified results for the complete native dependency group.</summary>
        private void CompleteGroup()
        {
            foreach (var job in Record.jobs) Record.history.Add(job.name + ": verified " + job.version + " at " + job.commit + ".");
            Record.index = Record.jobs.Count; Record.dispatched = false; _group = null;
            Record.state = OPERATION_STATE.SUCCEEDED; Record.message = "All related Git installations verified. Script compilation and asset import are reported separately."; RetirePolling(); Persist();
        }

        /// <summary>Blocks pending intent without current-session manual confirmation, while allowing an active Unity request to finish.</summary>
        /// <returns>True when pending work was refused and requires a fresh confirmed user action.</returns>
        private bool StopUnconfirmedPendingWork()
        {
            if (Record.dispatched || VerifyConfirmation(Record)) return false;
            Fail("This saved package queue has no current explicit user confirmation. Automatic updates are unavailable. Review installed packages, then choose Update, Update All or Retry and confirm. Pending targets were not changed.");
            return true;
        }

        /// <summary>Checks Unity and Forge ownership immediately before dispatching pending changes.</summary>
        /// <returns>Whether the Editor is ready for the next approved request.</returns>
        private static bool CanDispatch() => !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !BuildPipeline.isBuildingPlayer &&
            !BuildForgeSetup.Busy && !DeveloperConsoleSetup.Busy &&
            ForgeSetupRegistry.FindOwner<IForgeProjectTools>("com.geurts.gameforge.angels")?.Busy != true &&
            !DocumentationBridge.BlocksPackageOperations;

        /// <summary>Retains the exact approved plan and position for this Unity session only.</summary>
        /// <param name="record">The current proven operation and its pending position.</param>
        internal static void RememberConfirmation(OperationRecord record) =>
            SessionState.SetString(ConfirmationSessionKey, ConfirmationJson(record));

        /// <summary>Checks both session ownership and exact pending scope before continuation.</summary>
        /// <param name="record">The retained operation asking to continue.</param>
        /// <returns>Whether its exact plan and position were confirmed in this session.</returns>
        private static bool VerifyConfirmation(OperationRecord record) => record.confirmationPolicy == ManualConfirmationPolicy &&
            !string.IsNullOrEmpty(record.confirmationSession) &&
            string.Equals(SessionState.GetString(ConfirmationSessionKey, ""), ConfirmationJson(record), StringComparison.Ordinal);

        /// <summary>Serializes just the approved identity, position and targets, excluding mutable status messages.</summary>
        /// <param name="record">The package operation whose authority is being checked.</param>
        /// <returns>The exact comparison value for this plan and position.</returns>
        private static string ConfirmationJson(OperationRecord record) => JsonUtility.ToJson(new ConfirmationPlan
        {
            operationId = record.operationId, session = record.confirmationSession,
            index = record.index, grouped = record.groupedInstalls, dispatched = record.dispatched, jobs = record.jobs
        });

        /// <summary>Holds the package review scope retained separately from the disk queue.</summary>
        [Serializable]
        private sealed class ConfirmationPlan
        {
            public string operationId, session;
            public int index;
            public bool grouped, dispatched;
            public List<PackageJob> jobs;
        }

        /// <summary>Stops idle polling and discards confirmation authority after a terminal result.</summary>
        private void RetirePolling()
        {
            EditorApplication.update -= Poll;
            SessionState.EraseString(ConfirmationSessionKey);
        }

        /// <summary>Checks one job against Unity's currently registered packages.</summary>
        /// <param name="job">The exact requested package target.</param>
        /// <returns>Whether Unity has resolved the requested result.</returns>
        private static bool Matches(PackageJob job) => Matches(job, PackageInfo.GetAllRegisteredPackages());

        /// <summary>Checks for absence after removal or the exact version, Git source and commit after installation.</summary>
        /// <param name="job">The approved package target.</param>
        /// <param name="packages">The observed registered or native request results.</param>
        /// <returns>Whether the result matches the approved target.</returns>
        private static bool Matches(PackageJob job, IEnumerable<PackageInfo> packages)
        {
            var installed = packages.FirstOrDefault(item => item.name == job.id);
            if (job.remove) return installed == null;
            return installed != null && !string.IsNullOrEmpty(job.version) && installed.version == job.version &&
                   installed.source == PackageSource.Git && installed.git?.hash == job.commit;
        }

        /// <summary>Admits Forge jobs and the bounded official networking SDK installs; external removals remain excluded.</summary>
        internal static bool ValidJobIdentity(PackageJob job) => job != null &&
            (BrickSettingsStore.ValidId(job.id) || !job.remove && MultiplayerInstallDependencies.IsOfficialSdkTarget(job));

        // Recheck at queue creation and dispatch so stale or reload-persisted jobs cannot downgrade a package.
        /// <summary>Rejects changed, unverified, downgraded or incompatible sources before dispatch.</summary>
        /// <param name="job">The exact approved source and version.</param>
        /// <param name="installed">The actual current installed package, if any.</param>
        internal static void ValidateInstall(PackageJob job, PackageInfo installed)
        {
            if (job == null || !SemanticVersion.TryParse(job.version, out var next) || !UpdateChecker.IsCommit(job.commit))
                throw new InvalidOperationException("A verified Git package version and exact commit are required.");
            if (!ValidJobIdentity(job)) throw new InvalidOperationException("Only Forge packages and the official Multiplayer SDK targets are supported.");
            var source = UpdateChecker.GitSource.Parse(job.source);
            if (!UpdateChecker.IsCommit(source.Revision) || source.Revision != job.commit)
                throw new InvalidOperationException("Install the exact verified Git commit; moving references are not installation targets.");
            if (installed == null) return;
            if (installed.source != PackageSource.Git &&
                !(job.compatibilityPreparedSource && MultiplayerInstallDependencies.CanReplacePreparedSource(job, installed)))
                throw new InvalidOperationException("Only Git installations are supported. Preserve and publish local changes before switching with Unity Package Manager.");
            if (!SemanticVersion.TryParse(installed.version, out var current) || next.CompareTo(current) < 0)
                throw new InvalidOperationException("Downgrades are blocked. Publish a version newer than the installed package before updating.");
        }

        /// <summary>Explains the verified Unity result and any remaining package work.</summary>
        /// <param name="version">The installed package version.</param>
        /// <param name="hasNext">Whether additional approved jobs remain.</param>
        /// <returns>The visible package result message.</returns>
        internal static string InstalledItemMessage(string version, bool hasNext) => "Unity installed " + version +
            (hasNext ? ". Waiting for script import/reload before the next operation." :
            ". All requested package operations are complete. Script compilation and asset import are reported separately.");

        /// <summary>Records an observed result and advances only the still-confirmed plan.</summary>
        /// <param name="message">The verified native or installed-state result.</param>
        /// <param name="confirmed">Whether this exact operation and position still match the approved session plan.</param>
        private void CompleteItem(string message, bool confirmed)
        {
            var job = Record.jobs[Record.index];
            // A historical record can report the native result without authorizing cleanup or another request.
            if (job.remove && confirmed)
            {
                var settings = new BrickSettingsStore(Path.Combine(CatalogueService.ProjectRoot, "ProjectSettings/GeurtsGameForge"));
                settings.Delete(job.id);
                BrickHost.Current?.Unregister(job.id);
                message += " Its saved settings were deleted. Reinstalling starts with defaults.";
            }
            Record.history.Add(job.name + ": " + message);
            Record.index++; Record.dispatched = false; _add = null; _remove = null;
            _nextDispatch = EditorApplication.timeSinceStartup + 2;
            if (Record.index >= Record.jobs.Count)
            {
                Record.state = OPERATION_STATE.SUCCEEDED;
                Record.message = "Completed " + Record.jobs.Count + " package operation(s). " + message;
                RetirePolling();
            }
            else if (confirmed) { RememberConfirmation(Record); Record.message = message; }
            else { Fail("The active request finished. The remaining packages require a new explicit confirmation."); return; }
            Persist(); UnlockReload();
        }

        /// <summary>Retains the actual failure, unlocks reload and ends active queue polling.</summary>
        /// <param name="message">The actionable failure explanation.</param>
        private void Fail(string message)
        {
            Record.state = OPERATION_STATE.FAILED; Record.message = message;
            Record.history.Add(message); Record.dispatched = false; _add = null; _remove = null; _group = null;
            RetirePolling(); Persist(); UnlockReload(); GodLog.Warning(message);
        }
        /// <summary>Releases this queue's assembly reload lock after a native removal.</summary>
        private void UnlockReload() { if (_reloadLocked) { _reloadLocked = false; EditorApplication.UnlockReloadAssemblies(); } }
        /// <summary>Records current queue progress and notifies its owning status consumers.</summary>
        private void Persist()
        {
            Record.updatedUtcTicks = DateTime.UtcNow.Ticks;
            Directory.CreateDirectory(Path.GetDirectoryName(RecordPath));
            File.WriteAllText(RecordPath, JsonUtility.ToJson(Record, true));
            Changed?.Invoke();
        }
        /// <summary>Loads the retained queue or reports unreadable history without dispatching anything.</summary>
        /// <returns>The last readable operation or an initial or failed status.</returns>
        private static OperationRecord Load()
        {
            if (!File.Exists(RecordPath)) return new OperationRecord();
            try { return JsonUtility.FromJson<OperationRecord>(File.ReadAllText(RecordPath)) ?? new OperationRecord(); }
            catch (Exception error) { return new OperationRecord { state = OPERATION_STATE.FAILED, message = "Saved operation status is unreadable: " + error.Message }; }
        }
    }
}
