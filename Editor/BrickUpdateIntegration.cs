// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Reports whether a background request was accepted; queue acceptance does not certify installation or compilation.</summary>
    public sealed class BrickUpdateReceipt
    {
        public bool Started { get; }
        public string OperationId { get; }
        public string Detail { get; }

        /// <summary>Freezes the accepted queue identity and preparation outcome for the caller.</summary>
        internal BrickUpdateReceipt(bool started, string operationId, string detail)
        { Started = started; OperationId = operationId ?? ""; Detail = detail; }
    }

    /// <summary>AI-facing background package updates for every installed Forge brick through God's existing planner and native queue.</summary>
    /// <remarks>Call on Unity's main thread. Help: Documentation~/BackgroundUpdates.md. No window, model, timer or startup updater is created.</remarks>
    public static class BrickUpdateIntegration
    {
        public const string ApiVersion = "1.0.0";
        private static bool _preparing;
        internal static Func<BrickManagerController> ControllerForTests = null;
        internal static Func<OperationRecord> RecordForTests = null;

        /// <summary>Checks and requests updates for all currently installed Forge packages, including God and independent tools.</summary>
        /// <param name="confirmed">Acknowledges the current user's explicit update-all request and possible script reload, never saved automatic consent.</param>
        /// <param name="cancellationToken">Stops preparation or undispatched work; an active Unity request cannot be cancelled.</param>
        /// <returns>A submission receipt. Read its operation status after reload before reporting installation success.</returns>
        public static Task<BrickUpdateReceipt> UpdateAllAsync(bool confirmed, CancellationToken cancellationToken = default)
            => RequestAsync(null, confirmed, cancellationToken);

        /// <summary>Checks and requests updates only for the explicitly supplied installed package identities and mandatory dependencies.</summary>
        /// <param name="packageIds">Nonempty distinct installed Forge identities; missing identities block the entire request.</param>
        /// <param name="confirmed">Acknowledges this current explicit user request, including mandatory dependencies and possible script reload.</param>
        /// <param name="cancellationToken">Stops preparation before native dispatch; active Unity work must finish.</param>
        /// <returns>A submission receipt; rejected requests contain a reason and no accepted operation identity.</returns>
        public static Task<BrickUpdateReceipt> UpdateAsync(IEnumerable<string> packageIds, bool confirmed,
            CancellationToken cancellationToken = default)
        {
            if (packageIds == null) throw new ArgumentNullException(nameof(packageIds));
            return RequestAsync(packageIds.ToArray(), confirmed, cancellationToken);
        }

        /// <summary>Copies the exact current persistent queue record without permitting callers to edit live operation state.</summary>
        /// <param name="operationId">The accepted receipt identity retained by the caller across script reload.</param>
        /// <returns>A detached status snapshot, or null when the requested operation is no longer the current retained record. Never interpret null as success.</returns>
        public static OperationRecord ReadStatus(string operationId)
        {
            if (string.IsNullOrEmpty(operationId)) return null;
            var record = RecordForTests != null ? RecordForTests() : PackageOperations.instance.Record;
            return record.operationId == operationId ? JsonUtility.FromJson<OperationRecord>(JsonUtility.ToJson(record)) : null;
        }

        /// <summary>Owns one bounded metadata/preparation request, then hands the frozen transaction to the reload-safe native queue.</summary>
        private static async Task<BrickUpdateReceipt> RequestAsync(string[] packageIds, bool confirmed, CancellationToken cancellationToken)
        {
            if (!confirmed) return new BrickUpdateReceipt(false, null, "No current update authorization. No checks or package changes started.");
            if (cancellationToken.IsCancellationRequested) return new BrickUpdateReceipt(false, null, "Cancelled before preparation.");
            if (_preparing) return new BrickUpdateReceipt(false, null, "Another background update request is preparing. Wait for its result.");
            if (packageIds != null && (packageIds.Length == 0 || packageIds.Any(string.IsNullOrWhiteSpace) ||
                packageIds.Distinct(StringComparer.Ordinal).Count() != packageIds.Length))
                return new BrickUpdateReceipt(false, null, "Supply distinct nonempty installed package identities; no implicit update-all scope is inferred.");
            _preparing = true;
            try
            {
                using var controller = ControllerForTests?.Invoke() ?? new BrickManagerController();
                using var cancellation = cancellationToken.Register(controller.CancelMetadata);
                var installed = controller.Entries.Where(item => item.Installed != null).ToArray();
                string[] requested = packageIds ?? installed.Select(item => item.Id).ToArray();
                if (requested.Any(id => !installed.Any(item => item.Id == id)))
                    return new BrickUpdateReceipt(false, null, "A requested Forge package is not installed. This API updates existing bricks; it does not install optional bricks.");
                if (requested.Length == 0) return new BrickUpdateReceipt(false, null, "No Forge packages are installed.");
                // Refresh exactly once; stale catalogue pins or failed individual checks never authorize dispatch.
                await controller.RefreshAndCheck(installed.Where(item => requested.Contains(item.Id)));
                if (cancellationToken.IsCancellationRequested) return new BrickUpdateReceipt(false, null, "Cancelled before package dispatch.");
                if (controller.Catalogue.Failed || controller.Catalogue.Cancelled || controller.CheckFailed || controller.CheckUnavailable)
                    return new BrickUpdateReceipt(false, null, controller.Message ?? "Package checks did not complete.");
                var selected = controller.Entries.Where(item => requested.Contains(item.Id) && item.Installed != null).ToArray();
                if (selected.Length != requested.Length) return new BrickUpdateReceipt(false, null, "Installed packages changed during preparation. Submit a new request.");
                var blocked = selected.Where(item => !item.CanUpdate && item.UpdateState != UPDATE_STATE.UP_TO_DATE &&
                    item.UpdateState != UPDATE_STATE.INSTALLED_NEWER).ToArray();
                if (blocked.Length > 0) return new BrickUpdateReceipt(false, null, string.Join("\n", blocked.Select(item => item.Id + ": " + BrickManagerController.PackageUpdateDisabledReason(item))));
                var targets = selected.Where(item => item.CanUpdate).ToArray();
                if (targets.Length == 0) return new BrickUpdateReceipt(false, null, "No update is needed for the checked packages. Compilation was not checked.");
                bool started = await controller.UpdateInBackgroundAsync(targets, true, cancellationToken);
                var record = RecordForTests != null ? RecordForTests() : PackageOperations.instance.Record;
                return new BrickUpdateReceipt(started, started ? record.operationId : null,
                    started ? "Update submitted. Read the persistent operation status before reporting installation success; compilation is separate." : controller.Message ?? "Update was not started.");
            }
            catch (OperationCanceledException) { return new BrickUpdateReceipt(false, null, "Background update preparation was cancelled. No retry was started."); }
            catch (Exception error) { return new BrickUpdateReceipt(false, null, "Background update preparation failed: " + error.Message); }
            finally { _preparing = false; }
        }
    }
}
