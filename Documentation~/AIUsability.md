# AI usability in Geurts Game Forge God

Release 0.50.7. `ForgeCapabilities.json` is this release's machine-readable declaration. Read installed package metadata and discovered owner providers separately; declaration alone never proves readiness. Planned features remain unavailable. Consumers update from Git through an explicit manual or current user-authorized AI request.

Use `ForgeOperations.Discover(packageId)` for supported operations, `Inspect(request)` for read-only admission, and `Execute(request)` or awaited `ExecuteAsync(request)` for an explicitly requested action. Existing owner APIs remain supported. Mutations retain owner lifecycle/preflight and required confirmation; draft payloads are explicit owner types. Outcomes distinguish success, cancellation, failure, partial completion, blocked and unavailable. Verification is separate.

`ForgeProjectReport.Capture()` in God reads owned assets and loaded scenes. Pass an explicit target collection to restrict scope. It never opens other scenes, runs deep checks, repairs assets or reads game-design files. Object/property identity remains unknown when it cannot be resolved. Metadata/owner-running observations do not certify runtime behavior. The package section lists Forge owners and checks their declared Unity package prerequisites against the complete installed registry using semantic versions. For a matched declaration, the package detail shows both versions whenever the registered brick and Unity's installed package record disagree. Inspect the installed source for a stale version declaration. Licensed dependencies retain their separate evidence boundary. See [project report prerequisite evidence](Validation/ProjectReportPrerequisites.json).

## Read only for the task

After the current Commandments entry and manifest, select the row matching the task. Follow additional links only when that work needs them. Release evidence and history are optional during game integration.

| Task | Minimum package reading |
|---|---|
| AI background package updates | [Supported API and Help](BackgroundUpdates.md) |
| Set up God and maintain packages | [Read this section](GettingStarted.md) |
| Use the retained bootstrap | [Read this section](GameIntegration.md) |
| Use Commandments Editor APIs | [Read this section](CommandmentsEditorAPI.md) |
| Extend platform services | [Read this section](PlatformContracts.md) |
| Persist a brick's own settings | [Brick settings persistence Help](SettingsAuthoring.md#brick-settings-persistence-help) |
| Validate this owner (maintainers) | [Release gate](../Tools~/Validate-Release.ps1) and [recorded evidence](AIUsabilityValidation.json) |

## Supported operations

- `inspect_sources`: Read-only supported owner source rules. No deep/runtime checks.
- `setup_bootstrap`: Create/repair the retained bootstrap through God's existing scoped setup.

## Operation inputs

Omit `targets` for an owner-wide source inspection. An explicitly empty collection checks no objects. `Inspect` reports admission or source findings; only a separate execution request may change state. Every argument is a string in the request dictionary. Typed payloads remain caller-owned. An inspection result with findings is not a clean-health claim.

| Operation | Explicit input | Dispatch |
|---|---|---|
| `setup_bootstrap` | No arguments or targets. Uses the active project and existing saved setup preflight. | ExecuteAsync |

The [owner adapter](../Editor/ForgeAutomationProvider.cs) defines the supported payload types and delegates to the existing owner services. Check `Status`, `Verification`, `Findings` and actual `Targets`; unknown verification never implies rollback. Read-only project reports do not execute any of these actions.

## Compile-checked example

The source below is copied into the isolated Unity Editor fixture and compiled before release.

<!-- GEURTS-EXAMPLE: Tools~/Examples/AutomationExample.cs -->
```csharp
// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God.Editor;
using UnityEngine;

/// <summary>Supported read-only automation example. Call explicitly from Editor code.</summary>
public static class ForgeAutomationExample
{
    /// <summary>Returns exact owner source findings for one explicit object, without executing mutations.</summary>
    /// <param name="selected">Caller-supplied Object input selecting the selected for this operation.</param>
    /// <returns>The ForgeOperationResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
    public static ForgeOperationResult Inspect(Object selected)
    {
        var request = new ForgeOperationRequest("com.geurts.gameforge.god", "inspect_sources", new[] { selected });
        return ForgeOperations.Inspect(request);
    }
}
```

## Release validation

Installed brick menu discovery indexes the fixed local compatibility paths once per Editor domain. Existing menus retain their validation and information fallback behavior. See [menu discovery evidence](Validation/BrickMenuDiscovery.json).

Catalogue and package metadata decode only the bytes received by the bounded reader. The shared decoder uses the existing UTF-8 behavior and the existing 256 KiB response limit. See [metadata decode evidence](Validation/MetadataBufferDecode.json).

Run `Tools~/Validate-Release.ps1 -RequireUnityEvidence` before publication. The check rejects stale identity/version/dependencies, unsupported operation claims, unclassified documentation, broken local links and source fingerprints that do not match Unity evidence. `ReleaseDocumentation.json` identifies current guides and historical records. See `AIUsabilityValidation.json` for actual results and limits; a plan is not validation evidence.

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
  "packageVersion": "0.50.7"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->

Capability validation rejects incomplete fields, duplicate feature/action links and unsafe source declarations. `ForgeProjectReport.ValidateDeclaredOperations` compares a validated release declaration with `ForgeOperations.Discover(ownerPackageId)` without invoking inspection/execution. Missing/extra actions or changed confirmation flags fail. The package's `EveryInstalledDeclarationMatchesRealOwnerOperations` Editor test checks all installed Forge owners, including independent packages with no actions. Run it with the current catalogue owners in an isolated Git-resolved fixture before publication; this does not prove runtime or native readiness.

## Supported module settings

If a running module's settings become unreadable, God stops its mandatory consumers before stopping the module and withdrawing its owned capabilities and subscriptions. The module remains failed with the exact settings error and any cleanup failures; unrelated valid modules keep running. Repair the retained file using the owner instructions below, then select Retry. Retry starts a fresh context and resumes waiting consumers; it never silently resets the file.

This release supports God's legacy `{id, enabled, json}` envelope and optional integer `formatVersion: 1` markers in the envelope or object payload. Malformed JSON, wrong identities, unsupported versions and incompatible known field types/values block configuration-dependent use or writes with the exact file and reason. No automatic migration/reset occurs. Supported unknown members are retained; edits to collections containing unknown element fields are blocked when safe identity retention cannot be established. Older packages may discard newer fields, so use the owning newer package for those files.

Supported payload: GodDependencySettings: dependencies (validated product identity/name/assembly rows), autoUpdateOnOpen, automaticUpdateTargetConsent, autoRefreshCatalogueOnOpen and applyEditorLayoutOnOpen.

The Editor file is `ProjectSettings/GeurtsGameForge/com.geurts.gameforge.god.json`; distributed-player overrides stay in their separate persistent-data directory. For manual repair, stop the affected module and close Unity, inspect only this owner's file and the fields above, optionally preserve your own copy outside the managed directory, then repair supported values or deliberately remove that exact file to request defaults. Removing it loses only this module's configuration. Reopen Unity and verify the module before enabling/saving. Other module files and gameplay saves are unaffected.

Continue to the [checked practical integration](GameIntegration.md) when implementing game behavior; source inspection alone is not a successful integration.

## Single documentation entry compatibility

Commandments 0.68.0 uses `AGENTS.md` as its sole startup authority. The shared package reader selects that entry and its schema-1 registry; malformed new entries fail without legacy fallback. Historical complete packages retain their supported Markdown and JSON inventories. Reading and checking remain local/offline; source publication installs nothing. Package/content updates require their existing explicit actions and confirmations.
