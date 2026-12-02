# AI background brick updates

Release 0.48.17. Editor API `Geurts.GameForge.God.Editor.BrickUpdateIntegration` 1.0.0, assembly `Geurts.GameForge.God.Editor`. God owns updates for every installed Forge package: ordinary bricks, God itself, Compatibility, BigBang and the installed passive adapter. Peer sources need no duplicate updater or package bump.

## Help

Use this API when the current user asks an AI system to update selected bricks or all installed bricks in the background. The caller must already have an authorized way to execute supported Editor APIs on Unity's main thread; this release adds no connector, model, remote listener or scheduled updater. Normal no-code use remains God's individual Update and Update All controls.

Set `confirmed` only for that current request, acknowledging mandatory dependency changes and possible script reload. It replaces the package confirmation dialog for this one bounded request. Never derive it from a saved setting, startup, timer, ordinary project work or a metadata check. False authorization performs no remote checks or package changes.

Await `UpdateAllAsync(bool confirmed, CancellationToken cancellationToken = default)` for all installed Forge packages, or `UpdateAsync(IEnumerable<string> packageIds, bool confirmed, CancellationToken cancellationToken = default)` for a nonempty distinct selection. Do not block Unity's main thread. The shared controller refreshes catalogue metadata once, checks the selected installed packages and resolves required dependencies, including Multiplayer's official SDK group. Current/newer packages require no update. A missing requested brick, failed/unavailable check, unsupported source, downgrade, stale target, unmet prerequisite, compatibility warning or conflicting operation stops dispatch with a reason. Review warnings through the normal manual workflow. Optional uninstalled bricks are not installed by this API; required dependencies may be added by the existing planner.

The returned `BrickUpdateReceipt` exposes `Started`, `OperationId` and `Detail`. Started means queue acceptance, never completed installation. Retain OperationId in the calling AI host or its authorized task state before reload. Only the exact plan confirmed in the current Editor session can continue after a script reload. After an Editor restart, undispatched targets require a new explicit request. `ReadStatus(string operationId)` returns a detached `OperationRecord` snapshot from the same persisted queue used by the dashboard; it performs no remote request. RUNNING is pending. Only SUCCEEDED establishes that Unity's installed identities/versions/commits matched the bounded plan. FAILED/CANCELLED retain actual outcomes and history; no rollback or automatic retry is implied. Null means that identity is unavailable or another operation replaced the latest retained record; it is never success. The queue retains one current record, not an unlimited per-request archive.

Package intent/results persist in `Library/GeurtsGameForge/operations.json` across script reload, including self-update. Settings remain in their existing per-brick files. Missing native handles after Editor restart use the existing verification/failure rules rather than blindly dispatching the same request. Check compiler logs separately: successful installation does not certify compilation or gameplay. Cancellation stops preparation; after dispatch use the existing `PackageOperations.instance.CancelRemaining()` on Unity's main thread to stop undispatched queue work. Unity cannot cancel an active request, including an active grouped transaction.

This path creates no window, popup or credential prompt and does not take keyboard/mouse control. It does not replace managed Commandments content or AI routes. Those keep their separate owning confirmation and exact target boundary. It never overwrites local/embedded source folders, edits game content or enables a disabled module.

## Verification

The focused tests in `UpdateStatusTests.Background*` exercise authorization, explicit selection, fresh checks, failure/cancellation, guarded dispatch and detached status using controlled metadata/native-dispatch adapters. `MultiplayerDependencyTests.BackgroundMultiplayerUsesResolvedGroupedTransaction` exercises real dependency planning with controlled official metadata. Run these through Unity Test Framework EditMode in a disposable Git-resolved project with God testable, licensed tools and prepared compatible dependencies. Read [current evidence](AIUsabilityValidation.json) for actual executed results and remaining native-installation limits. These tests do not establish a live AI connector or consumer installation.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.god",
  "packageVersion": "0.48.17",
  "dependencies": {
    "com.unity.inputsystem": "1.20.0",
    "com.unity.ugui": "2.6.0",
    "com.unity.modules.jsonserialize": "1.0.0",
    "com.unity.modules.unitywebrequest": "1.0.0",
    "com.geurts.gameforge.compatibility": "0.4.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
