# Commandments Editor API 0.50.1

Confirmed updates compare the installed guide and managed route bytes using bounded buffers. The installer checks for newer root-guide edits before replacement and verifies the result before recording the installed commit.
God 0.35.0 owns `Geurts.GameForge.God.Editor.CommandmentsIntegration` in `Geurts.GameForge.God.Editor`. Keep callers in Editor-only assemblies. God has no Companion dependency and runtime assemblies have no Commandments dependency.

Normal use needs no code: God's Commandments view exposes local reading, module control, versions, status and explicit actions. This API is for integrations, including Angels tools, custom Editor tools and optional post-install BigBang capabilities.

| Interface | Behavior |
|---|---|
| `ApiVersion`, `OwnerPackageId` | Current API version 1.3.0 and the God owner identity. |
| `ModuleEnabled`, `SetModuleEnabled(bool)` | Existing project preference; enabling starts no work. |
| `StatusMessage`, `InstalledVersion`, `AvailableVersion`, `Availability`, `Failed`, `Progress`, `IsBusy` | Last observed shared state; reading it starts no check. Progress may be unknown. |
| `DownloadProgress` (API 1.2) | Immutable latest archive snapshot: `ReceivedBytes`, nullable `TotalBytes`, `Complete`, nullable `Fraction` and wrapped `SizeLabel`. Reading starts no work. |
| `ActionUnavailableReason`, `ModuleToggleUnavailableReason` | Visible reasons for guards, dependencies and legacy-owner transition. |
| `Changed` | Shared notification; unsubscribe when the caller closes. |
| `CheckForUpdatesAsync()` | Explicit metadata check through the shared service, including bounded size metadata for the exact candidate. Does not acquire the archive or replace content. |
| `UpdateCommandments()` / `UpdateDocumentation()` | Same manual action with one cancel-default confirmation identifying the managed targets for the selected schema before networking. |
| `UpdateCommandmentsAutomaticallyAsync(Func<bool>)` | Retained compatibility entry point. Throws an explicit Update requirement before evaluating the callback or starting any work. |
| `RegisterOperationGuard(Func<string>)` | Return a blocking reason or null; dispose the returned registration when the host ends. |
| `OpenWindow()` / `CreateEmbeddedWindow(Action<string>)` | Standalone or independent hidden view; opening is offline. The embedding host must destroy its owned view and preserve existing windows. |
| `LocalEntryPath`, `ReadLocalDocument(string)` | Offline bounded local reading only inside `GeurtsGameForgeCommandments`; no game-design discovery. |

`CommandmentsSetupIntegration` exposes `IsBusy`, `LoadGitIgnore(projectRoot)`, `LoadCodexGuide(projectRoot)`, `IsCodexGuideInstalled(projectRoot, target)`, `IsGitIgnoreInstalled(projectRoot)`, `InstallGitIgnore(projectRoot)` and `InstallCodexGuide(projectRoot, target)`. These retain separate confirmations and their exact setup boundaries. They are not part of content acquisition.

BigBang keeps its independent assembly and supported menu handoff. Do not add God to BigBang's package/assembly dependencies. Optional future discovery may use `Type.GetType("Geurts.GameForge.God.Editor.CommandmentsIntegration, Geurts.GameForge.God.Editor")` after verification, handle absence/version mismatch visibly, and call only these public surfaces. Angels 0.1.0 supplies the optional tools through these contracts.

For existing Companion callers, retain adapter 0.15.0 while changing assembly references and namespace imports, then remove it through UPM. Never auto-rewrite custom code, legacy content or project design. Confirmed schema-4 content installation preserves root AGENTS.md outside its managed block. See [migration](CommandmentsMigration.md).

## Help for local foundation API 1.1

`InspectLocalFoundation()` checks compatible local content for the current project independently of module enablement, remote comparison, Copilot routes, guides and GDDs. `ReadLocalBytes(relativePath)` and `ReadLocalBytes(projectRoot, relativePath)` return exact caller-owned bytes from a regular contained file up to 4 MiB. `ReadLocalDocument(relativePath)` decodes text with BOM detection. Reads stay offline and grant no mutation authority. See [local reader validation](Validation/CommandmentsLocalRead.json).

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
    "com.unity.modules.unitywebrequest": "1.0.0",
    "com.geurts.gameforge.compatibility": "0.4.0"
  },
  "packageVersion": "0.50.1"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->

## Confirmed update and comparison-only checks

After the current explicit action and confirmation, the manual update rechecks the current module, licensed tools, external owners, package operations and Unity compile/import/play/build state after acquisition and immediately before replacement. If availability changes, the operation stops before writing; review the visible reason and start a new explicit action when ready. The updater's own installation flag does not block its accepted replacement.

An explicit metadata check reads remote main and the external last-successfully-installed commit only. It does not open the installed documentation manifest or any AI route. Matching commits mean the source has not advanced; local integrity is unverified. Missing/different recorded commits offer Update. Unavailable remote head remains Unknown. Remote version text is optional display metadata and does not override a valid commit comparison. Deliberate local/offline content reads remain separate APIs. Git discovery consumes the complete advertisement, checks each packet length as four hexadecimal characters and validates strict UTF-8. Only the selected main commit is decoded to a string. See [Git discovery qualification](Validation/CommandmentsGitAdvertisement.json).

Update outcomes use the registered Commandments topic through God's capture-only ForgeLog. Absent or failed capture emits no Unity fallback; status and manual warning/failure dialogs remain independently available.

## Help for download size and progress

An explicit Check associates the authoritative repository, exact candidate commit and observed version with one bounded ZIP header request. When the server omits a usable length, a verified complete Git tree may provide uncompressed source-file bytes. The estimates use separate labels, and installed disk size remains unknown. Startup, passive checks, Update and transfer observers make no added size request. The confirmed Update resolves main again and clears old candidate metadata before streaming.

Both the compact God card and standalone/embedded Commandments view show the actual compressed archive size. A supplied positive response length enables a measured percentage. When GitHub omits it, show received bytes and an animated activity bar; the exact total becomes known at the end of that one download. During transfer, the observer makes no size probe or second archive request. Length mismatches fail before extraction.

Subscribe to Changed and read DownloadProgress alongside StatusMessage, Progress, IsBusy and Failed. The snapshot remains available through extraction, validation and the final outcome. A new check or started update clears it. Complete describes only the archive transfer; validation and replacement of the reviewed targets may still fail. Later stages use their own status and indeterminate bar, rather than retaining the download percentage. A download total is compressed archive bytes, not installed documentation size or a local-integrity certificate. The snapshot is in-memory only and adds no project file or preference.

## Explicit package registry support

God 0.42.0 provides `CommandmentsPackageRegistry.Read(projectRoot)` for the explicitly selected local Commandments copy. It accepts the historical manifest inventory or the exact schema-1 declaration and JSON data used by documentation 0.67.0. Unsupported, missing, conflicting or malformed declared data fails without fallback, network access or writes. `GetVersion(relativePath)` returns only a registered document version. `SourcePaths` identifies the manifest and, when selected, registry bytes that review fingerprints must capture. Shape validation decodes keys before checking duplicates and checks string syntax before value deserialization. See [JSON validation evidence](Validation/CommandmentsJsonShape.json).

```csharp
var index = Geurts.GameForge.God.Editor.CommandmentsPackageRegistry.Read(projectRoot);
string version = index.GetVersion("GeurtsTechniques/GeurtsAgentTechnique.md");
```

`GetSelectedMetadataJson(selectedPaths)` projects only already selected document records and conditional-section metadata. It never classifies tasks, grants section omissions or substitutes metadata for reading rule prose. Catch `InvalidDataException`/`IOException` at the calling review boundary and request a complete compatible documentation copy; preserve existing user files on failure. Angels 0.10.0 uses this shared reader for setup and naming context.

## Single documentation entry compatibility

Commandments 0.68.0 uses `AGENTS.md` as its sole startup authority. The shared package reader selects that entry and its schema-1 registry; malformed new entries fail without legacy fallback. Historical complete packages retain their supported Markdown and JSON inventories. Reading and checking remain local/offline; source publication installs nothing. Package/content updates require their existing explicit actions and confirmations.

## Project-root agent routing

God 0.46.0 accepts the schema-4 content contract. The same cancel-default Commandments confirmation installs the portable managed block in project-root AGENTS.md, routing to `./GeurtsGameForgeCommandments/AGENTS.md`. This covers ordinary game-design conversations and development. Existing UTF-8 BOM, newlines and instructions outside the block are preserved. Conflicting guides fail before managed content is replaced; concurrent root edits are retained and reported as installation failure. All five targets must verify before success. Schema-3 archives retain their original four-target authority. No Angels installation or separate guide action is needed for schema-4 onboarding. The optional Angels selected-folder action remains independent.
