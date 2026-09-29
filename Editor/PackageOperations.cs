// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
    [Serializable]
    public sealed class PackageJob
    {
        public string id, name, source, version, commit, localPath, overwritePath;
        public bool remove;
        public bool updating;
    }
    [Serializable]
    public sealed class OperationRecord
    {
        public string operationId;
        public OPERATION_STATE state;
        public List<PackageJob> jobs = new List<PackageJob>();
        public int index;
        public string message = "Ready. Select a package action to begin.";
        public List<string> history = new List<string>();
        public bool dispatched;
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
        [SerializeField, Tooltip("Current package operation and its per-package outcome history.")]
        private OperationRecord _record;
        private bool _reloadLocked;
        private double _nextDispatch;
        private static string RecordPath => Path.Combine(CatalogueService.ProjectRoot, "Library/GeurtsGameForge/operations.json");
        public OperationRecord Record => _record ?? (_record = Load());
        public bool Busy => Record.state == OPERATION_STATE.RUNNING;
        public static event Action Changed;

        static PackageOperations()
        {
            EditorApplication.delayCall += () => instance.Resume();
        }

        /// <summary>Starts an explicitly confirmed operation group. Cancellation never calls Unity or writes settings.</summary>
        public bool Begin(IEnumerable<PackageJob> jobs, bool confirmed)
        {
            if (Busy) return false;
            if (!confirmed) { _record = new OperationRecord { state = OPERATION_STATE.CANCELLED, message = "Cancelled. Packages and settings are unchanged." }; Persist(); return false; }
            if (DocumentationBridge.BlocksPackageOperations)
                throw new InvalidOperationException("Wait for Documentation operations to finish and resolve missing required tools before changing packages.");
            var list = jobs.ToList();
            if (list.Count == 0) return false;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Wait until Unity finishes compiling/importing and exit Play Mode before changing packages.");
            foreach (var job in list)
            {
                if (!BrickSettingsStore.ValidId(job.id)) throw new ArgumentException("Invalid job identity.");
                if (job.remove) ValidateRemoval(job.id);
                else if (string.IsNullOrWhiteSpace(job.source)) throw new ArgumentException("An installable source is required.");
            }
            _record = new OperationRecord { operationId = Guid.NewGuid().ToString("N"), jobs = list, state = OPERATION_STATE.RUNNING, message = "Preparing " + list.Count + " package operation(s)." };
            Persist(); Resume(); return true;
        }

        /// <summary>Retries the failed item and remaining group after the user reconfirms it.</summary>
        public bool Retry(bool confirmed)
        {
            if (Record.state != OPERATION_STATE.FAILED) return false;
            return Begin(Record.jobs.Skip(Record.index).ToArray(), confirmed);
        }

        /// <summary>Cancels queued items after the current Unity request; Unity cannot cancel an active Add or Remove.</summary>
        public void CancelRemaining()
        {
            if (!Busy) return;
            if (Record.dispatched)
            {
                if (Record.jobs.Count > Record.index + 1) Record.jobs.RemoveRange(Record.index + 1, Record.jobs.Count - Record.index - 1);
                Record.history.Add("Remaining queued operations cancelled. The active Unity request will finish.");
            }
            else { Record.state = OPERATION_STATE.CANCELLED; Record.message = "Queued package operations cancelled."; }
            Persist();
        }

        /// <summary>Checks actual installed dependents and Unity's package-source removal restrictions.</summary>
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

        private void Resume()
        {
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
            if (!Busy) return;
            if (Record.dispatched && _add == null && _remove == null)
            {
                // Handles are session-scoped. After an Editor restart verify reality without repeating a mutation.
                var job = Record.jobs[Record.index];
                try
                {
                    if (Matches(job)) CompleteItem("Verified the package result after Unity restarted.");
                    else Fail("Unity restarted before the operation result was available. The installed state does not match the requested result. Review the package and Retry; no duplicate request was started.");
                }
                catch (Exception error) { Fail("Could not finish the package operation after restart: " + error.Message); }
            }
            else { Record.message = "Resuming package operations after Unity reload."; Persist(); }
        }

        private void Poll()
        {
            if (!Busy) return;
            try
            {
                var job = Record.jobs[Record.index];
                if (!Record.dispatched)
                {
                    if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                    if (EditorApplication.timeSinceStartup < _nextDispatch) return;
                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                    if (job.remove) ValidateRemoval(job.id);
                    if (!string.IsNullOrEmpty(job.overwritePath)) LocalPackageOverwrite.ValidateTarget(job.overwritePath, job.id);
                    Record.dispatched = true;
                    Record.message = "Package " + (Record.index + 1) + " of " + Record.jobs.Count + ": " +
                        (job.remove ? "Removing " : job.updating ? "Installing update for " : "Installing ") + job.name +
                        (string.IsNullOrEmpty(job.version) ? "" : " " + job.version) +
                        (job.remove ? ". Waiting for Unity Package Manager to confirm removal." :
                        ". Waiting for Unity Package Manager to resolve dependencies and return the requested package. Unity does not report a download percentage.");
                    Persist();
                    if (job.remove)
                    {
                        // Keep our code alive until Unity confirms removal and the exact settings file is deleted.
                        EditorApplication.LockReloadAssemblies(); _reloadLocked = true;
                        _remove = Client.Remove(job.id);
                    }
                    else _add = Client.Add(job.source);
                    return;
                }
                Request request = job.remove ? (Request)_remove : _add;
                if (request == null) { Fail("Unity's package operation handle was lost. Review installed state, then Retry."); return; }
                if (!request.IsCompleted) return;
                if (request.Status == StatusCode.Failure) { Fail("Unity could not " + (job.remove ? "remove " : "install ") + job.name + ": " + (request.Error?.message ?? "No error details were returned.")); return; }
                if (!job.remove && (_add.Result == null || _add.Result.name != job.id || (!string.IsNullOrEmpty(job.version) && _add.Result.version != job.version) || (!string.IsNullOrEmpty(job.commit) && _add.Result.git?.hash != job.commit) || !LocalSourceMatches(job, _add.Result)))
                { Fail("Unity resolved a different package, version or commit than requested. Review dependency constraints before Retry. Saved settings have been retained."); return; }
                CompleteItem(job.remove ? "Package removed." : InstalledItemMessage(_add.Result.version, Record.index + 1 < Record.jobs.Count));
            }
            catch (Exception error) { Fail(error.Message); }
        }

        private static bool Matches(PackageJob job)
        {
            var installed = PackageInfo.GetAllRegisteredPackages().FirstOrDefault(item => item.name == job.id);
            if (job.remove) return installed == null;
            return installed != null && !string.IsNullOrEmpty(job.version) && installed.version == job.version &&
                   (string.IsNullOrEmpty(job.localPath) ? (string.IsNullOrEmpty(job.commit) ? installed.packageId == job.id + "@" + job.source : installed.git?.hash == job.commit) : LocalSourceMatches(job, installed));
        }

        internal static bool LocalSourceMatches(PackageJob job, PackageInfo installed) => string.IsNullOrEmpty(job.localPath) ||
            ((installed.source == PackageSource.Local || installed.source == PackageSource.Embedded) &&
             string.Equals(Path.GetFullPath(job.localPath).TrimEnd('/', '\\'), Path.GetFullPath(installed.resolvedPath).TrimEnd('/', '\\'),
                 Application.platform == RuntimePlatform.WindowsEditor ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));

        internal static string InstalledItemMessage(string version, bool hasNext) => "Unity installed " + version +
            (hasNext ? ". Waiting for script import/reload before the next operation." :
            ". All requested package operations are complete. Script compilation and asset import are reported separately.");

        private void CompleteItem(string message)
        {
            var job = Record.jobs[Record.index];
            if (!string.IsNullOrEmpty(job.overwritePath))
            {
                var installed = PackageInfo.GetAllRegisteredPackages().FirstOrDefault(item => item.name == job.id);
                string source = _add?.Result?.resolvedPath ?? installed?.resolvedPath;
                Record.message = "Overwriting local changes in " + job.overwritePath + " with verified published version " + job.version + ".";
                Persist();
                LocalPackageOverwrite.Apply(source, job.overwritePath, job.id, job.version);
                message += " Local changes were overwritten in " + job.overwritePath + ".";
            }
            if (job.remove)
            {
                var settings = new BrickSettingsStore(Path.Combine(CatalogueService.ProjectRoot, "ProjectSettings/GeurtsGameForge"));
                settings.Delete(job.id);
                BrickHost.Current?.Unregister(job.id);
                message += " Its saved settings were deleted. Reinstalling starts with defaults.";
            }
            Record.history.Add(job.name + ": " + message);
            Record.index++; Record.dispatched = false; _add = null; _remove = null;
            _nextDispatch = EditorApplication.timeSinceStartup + 2;
            if (Record.index >= Record.jobs.Count) { Record.state = OPERATION_STATE.SUCCEEDED; Record.message = "Completed " + Record.jobs.Count + " package operation(s). " + message; }
            else Record.message = message;
            Persist(); UnlockReload();
        }

        private void Fail(string message)
        {
            if (Record.index < Record.jobs.Count && !string.IsNullOrEmpty(Record.jobs[Record.index].overwritePath))
                message += " The local source overwrite may be incomplete. Review " + Record.jobs[Record.index].overwritePath + ". No backup was made.";
            Record.state = OPERATION_STATE.FAILED; Record.message = message;
            Record.history.Add(message); Record.dispatched = false; _add = null; _remove = null;
            Persist(); UnlockReload(); GodLog.Warning(message);
        }
        private void UnlockReload() { if (_reloadLocked) { _reloadLocked = false; EditorApplication.UnlockReloadAssemblies(); } }
        private void Persist()
        {
            Record.updatedUtcTicks = DateTime.UtcNow.Ticks;
            Directory.CreateDirectory(Path.GetDirectoryName(RecordPath));
            File.WriteAllText(RecordPath, JsonUtility.ToJson(Record, true));
            Changed?.Invoke();
        }
        private static OperationRecord Load()
        {
            if (!File.Exists(RecordPath)) return new OperationRecord();
            try { return JsonUtility.FromJson<OperationRecord>(File.ReadAllText(RecordPath)) ?? new OperationRecord(); }
            catch (Exception error) { return new OperationRecord { state = OPERATION_STATE.FAILED, message = "Saved operation status is unreadable: " + error.Message }; }
        }
    }
}
