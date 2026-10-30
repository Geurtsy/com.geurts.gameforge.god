# Commandments Editor API 0.41.0
God 0.35.0 owns `Geurts.GameForge.God.Editor.CommandmentsIntegration` in `Geurts.GameForge.God.Editor`. Keep callers in Editor-only assemblies. God has no Companion dependency and runtime assemblies have no Commandments dependency.

Normal use needs no code: God's Commandments view exposes local reading, module control, versions, status and explicit actions. This API is for integrations, including Angels tools, custom Editor tools and optional post-install BigBang capabilities.

| Interface | Behavior |
|---|---|
| `ApiVersion`, `OwnerPackageId` | Supported API and owner identities. |
| `ModuleEnabled`, `SetModuleEnabled(bool)` | Existing project preference; enabling starts no work. |
| `StatusMessage`, `InstalledVersion`, `AvailableVersion`, `Availability`, `Failed`, `Progress`, `IsBusy` | Last observed shared state; reading it starts no check. Progress may be unknown. |
| `SourceInformation` (API 1.3) | Immutable source/local/candidate observations; getter performs no I/O. See identity contract below. |
| `DownloadEstimate` (API 1.3) | Nullable candidate-bound compressed/source-file metadata from explicit Check; getter performs no I/O. |
| `RefreshLocalSourceInformation()` (API 1.3) | Bounded offline local manifest and external successful-Update-record refresh; no writes or remote check. |
| `DownloadProgress` (API 1.2) | Immutable latest archive snapshot: `ReceivedBytes`, nullable `TotalBytes`, `Complete`, nullable `Fraction` and wrapped `SizeLabel`. Reading starts no work. |
| `ActionUnavailableReason`, `ModuleToggleUnavailableReason` | Visible reasons for guards, dependencies and legacy-owner transition. |
| `Changed` | Shared notification; unsubscribe when the caller closes. |
| `CheckForUpdatesAsync()` | Explicit metadata check through the shared service, no content installation. |
| `UpdateCommandments()` / `UpdateDocumentation()` | Same manual action with one cancel-default four-target confirmation before networking. |
| `UpdateCommandmentsAutomaticallyAsync(Func<bool>)` | Retained signature; throws `InvalidOperationException` before evaluating the callback or starting any work. Use the explicit confirmed manual action. |
| `RegisterOperationGuard(Func<string>)` | Return a blocking reason or null; dispose the returned registration when the host ends. |
| `OpenWindow()` / `CreateEmbeddedWindow(Action<string>)` | Standalone or independent hidden view; opening is offline. The embedding host must destroy its owned view and preserve existing windows. |
| `LocalEntryPath`, `ReadLocalDocument(string)` | Offline bounded local reading only inside `GeurtsGameForgeCommandments`; no game-design discovery. |

`CommandmentsSetupIntegration` exposes `IsBusy`, `LoadGitIgnore(projectRoot)`, `LoadCodexGuide(projectRoot)`, `IsCodexGuideInstalled(projectRoot, target)`, `IsGitIgnoreInstalled(projectRoot)`, `InstallGitIgnore(projectRoot)` and `InstallCodexGuide(projectRoot, target)`. These retain separate confirmations and their exact setup boundaries. They are not part of content acquisition.

BigBang keeps its independent assembly and supported menu handoff. Do not add God to BigBang's package/assembly dependencies. Optional future discovery may use `Type.GetType("Geurts.GameForge.God.Editor.CommandmentsIntegration, Geurts.GameForge.God.Editor")` after verification, handle absence/version mismatch visibly, and call only these public surfaces. Angels 0.1.0 supplies the optional tools through these contracts.

For existing Companion callers, retain adapter 0.15.0 while changing assembly references and namespace imports, then remove it through UPM. Never auto-rewrite custom code, AGENTS.md, legacy content or project design. See [migration](CommandmentsMigration.md).

## Help for local foundation API 1.1

InspectLocalFoundation() or InspectLocalFoundation(projectRoot) checks compatible bounded local content independently of module enablement, remote comparison, Copilot routes, guides and GDDs. ReadLocalBytes(relativePath) and its selected-root overload return exact bytes from a regular contained path, with strict UTF-8 validation and a 4 MiB limit. Reads stay offline and grant no mutation authority.

Example: an Editor tool first inspects local foundation, displays its actionable reason, and enables its own reviewed action only when ready. Subscribe to Changed only while the host lives. RegisterOperationGuard supplies a scoped busy reason for a real active operation; release its token on shutdown. No runtime assembly may depend on this API.

IForgeSetupProvider version 1 contributes stable IDs, ownership, prerequisites, local inspection and owner navigation from trusted installed code. God validates graph and package identity, keeps disabled/failed owners visible and blocks affected invalid steps while leaving unrelated ones usable. It offers no Execute All. Legacy CommandmentsSetupIntegration mutations forward to Angels or explain its absence; they no longer have a God-owned project-tool engine.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.god",
  "dependencies": {
    "com.unity.inputsystem": "1.20.0",
    "com.unity.ugui": "2.6.0",
    "com.unity.modules.jsonserialize": "1.0.0",
    "com.unity.modules.unitywebrequest": "1.0.0"
  },
  "packageVersion": "0.41.0"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->

## Confirmed update and comparison-only checks

Confirmed manual updates recheck the current module, licensed tools, external owners, package operations and Unity compile/import/play/build state after acquisition and immediately before replacement. If availability changes, the operation stops before writing; review the visible reason and start a new explicit action when ready. The updater's own installation flag does not block its accepted replacement.

An explicit metadata check reads remote main and the external last-successfully-installed commit only. It does not open the installed documentation manifest or any AI route. Matching commits mean the source has not advanced; local integrity is unverified. Missing/different recorded commits offer Update. Unavailable remote head remains Unknown. Remote version text is optional display metadata and does not override a valid commit comparison. Deliberate local/offline content reads remain separate APIs.

Update outcomes use the registered Commandments topic through God's capture-only ForgeLog. Absent or failed capture emits no Unity fallback; status and manual warning/failure dialogs remain independently available.

## Help for download size and progress

Both the compact God card and standalone/embedded Commandments view show the actual compressed archive size. A supplied positive response length enables a measured percentage. When GitHub omits it, show received bytes and an animated activity bar; the exact total becomes known at the end of that one download. The actual Update transfer adds no size probe or second archive request. An earlier explicit Check may request the separate metadata described below; no range request is used. Length mismatches fail before extraction.

Subscribe to Changed and read DownloadProgress alongside StatusMessage, Progress, IsBusy and Failed. The snapshot remains available through extraction, validation and the final outcome. A new check or started update clears it. Complete describes only the archive transfer; validation and four-target replacement may still fail. Later stages use their own status and indeterminate bar, rather than retaining the download percentage. A download total is compressed archive bytes, not installed documentation size or a local-integrity certificate. The snapshot is in-memory only and adds no project file or preference.


## Source identity and pre-download metadata (Editor API 1.3)

`SourceInformation` returns `CommandmentsSourceInformation`: `RepositoryUrl`, `Branch`, `LocalDirectory`, `LocalVersion`, nullable UTC `LocalObservedAtUtc`, `LastSuccessfulUpdateCommit`, `AvailableVersion`, `AvailableCommit` and nullable UTC `ObservedAtUtc`. The first three describe the service source and managed destination, not proof of local Git provenance. The local manifest is observed separately on view creation or explicit offline refresh. The successful-Update record is comparison history, never an attestation of mutable files. A remote Check never overwrites the local declared version with the remote version. Candidate time describes an observation, not continuing freshness. God/package/game versions remain separate.

`DownloadEstimate` returns `CommandmentsDownloadEstimate` after explicit Check: `Commit`, `Version`, nullable `CompressedBytes`, `CheckedAtUtc`, `UnavailableReason`, nullable `SourceFileBytes`, nullable `SourceFileCount`, `SourceTree`, `SourceUnavailableReason`, `SizeLabel` and `SourceSizeLabel`. Null sizes mean unavailable, never zero. Starting a check/update discards the old candidate estimate; failed checks clear it. All snapshots remain in memory. The standalone/embedded view, God card and existing confirmation use the same wording. Confirmation performs no metadata request and retains Cancel as default; Update resolves main again after acceptance, so it may acquire a different candidate.

Explicit Check retains bounded Git reference discovery and exact-commit manifest display metadata, then attempts one fixed exact-commit codeload ZIP HEAD with a 10-second timeout and no response-body read. A positive length is accepted only from a direct HTTP 200 ZIP representation without content encoding or range headers. Redirects are not followed. This estimates compressed network bytes only; GitHub may regenerate ZIP compression or omit the length entirely.

When no reliable compressed length is available, a separate 20-second total budget permits two official GitHub REST GETs: `git/commits/{commit}` (128 KiB limit) verifies the selected commit and root tree, then `git/trees/{treeSha}?recursive=1` (2 MiB, 10,000 entries maximum) supplies the complete tree. It must identify that exact tree and explicitly report `truncated:false`. Each regular blob needs a nonnegative size, valid identity and unique contained path, with all parent directories represented. No pagination, retries, repository storage-size statistic, compression ratio, archive GET, range request or disk-space prediction is used for this estimate.

To verify archive scope, at most eight tracked `.gitattributes` blobs are read by exact blob SHA (32 KiB decoded / 64 KiB response each), checking declared length and Git blob SHA-1. Only comments and simple text/eol attributes are accepted. Export exclusions/substitution, filters including LFS, macros and unsupported attributes refuse the sum. Symlinks, submodules, `.gitmodules`, `.lfsconfig`, incomplete/mismatched/oversized metadata or API failures also produce unavailable plus a reason. This is a conservative supported subset, not a general archive-attribute interpreter. At most 11 size-metadata requests occur (one HEAD, two tree/commit GETs, eight attribute GETs); the ordinary case with one attributes file uses four, in addition to the existing reference and version requests.

`SourceFileBytes` sums regular files across the full repository archive scope, including history, tools and embedded immutable ZIPs as stored, not recursively expanded. It is labelled **approximate uncompressed source file size**, separate from download size, installed disk allocation and temporary-space requirements. Optional size/version failures do not invalidate a successful commit comparison. Caller cancellation propagates. The four replacement targets, manual-only action authority, separate Codex guide authority and existing download byte progress remain unchanged.

Publication is explicitly **Unknown** because this bounded check does not obtain matching release evidence. A manifest version alone never implies Released or Pending. Installed/extracted disk size and temporary-space requirements are explicitly **Unknown**; source-file bytes do not supply either measurement. These labels implement the final documentation 0.64.0 display requirements without adding requests or changing the observed candidate.

The GitHub [tree API](https://docs.github.com/en/rest/git/trees) describes blob byte sizes and truncation. Its [archive documentation](https://docs.github.com/en/repositories/working-with-files/using-files/downloading-source-code-archives) and [LFS archive settings](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/managing-repository-settings/managing-git-lfs-objects-in-archives-of-your-repository) explain why scope must be verified and why source bytes cannot be presented as a compressed download prediction.
