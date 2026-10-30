# Optional Settings authoring contracts — God 0.40.0

> Candidate 0.40.0: publication and installation are blocked pending current source acceptance. See [the current validation record](AIUsabilityValidation.json). Earlier release results retained in this guide do not certify the candidate.
God supplies the neutral contract used by Settings 0.5.0 and UI Foundations 0.11.0. Neither optional package is a dependency of God. The runtime `IForgeSettingsCatalogue.DescribeSettings()` selects metadata for a menu; it does not create a service, activate effects or replace the global Settings draft.

Editor callers use `ForgeSettingsAuthoring.ModuleIssue(id, minimumVersion)` to read package compatibility and the explicit saved enabled preference. A missing package, disabled module, incompatible version or unknown/malformed preference returns a stable issue code, explanation and corrective action. This is authoring eligibility, not evidence that a live runtime provider is ready. `MutationIssue()` blocks changes while Unity imports, compiles or transitions into Play Mode.

`MenuEligibility(out IForgeSettingsMenuAuthoring bridge)` additionally verifies the compatible UI-owned API (version 1). It returns no bridge on failure and never installs, enables or starts a package. Always check it again immediately before committing a reviewed operation.

The bridge exposes `HostType`, `MenuType`, `AppearanceType`, `MenuFor`, `AppearanceFor` and `Controls` for selection without a concrete optional-peer assembly reference. Supply explicit host, menu, screen/control or action, catalogue, appearance and destination in `ForgeSettingsMenuRequest`. `Inspect` returns named proposed changes and issues; `Commit` revalidates the review fingerprint and returns separate Created, Reused, Changed and Issues collections. Callers must surface conflicts rather than silently replace routes. An explicit `ReplaceSelectedRoute` applies only to the reviewed selection.

`CreatePreview` accepts an already isolated settings service and creates one independently disposable visual tree. The caller owns the session and its window lifetime. It must never pass a live gameplay service as a pretend isolated preview. God provides no second settings engine or preview lifecycle.

God-only, Settings-only and UI-only fixtures compiled in Unity 6000.6.3f1. Shared eligibility tests cover installed/absent/disabled/incompatible/unknown combinations, and the cooperating packages exercise review/commit, Undo, failure cleanup, preview disposal and real Windows Mono/IL2CPP players. Exact sources and evidence are recorded in the [Settings 0.5.0 acceptance report](https://github.com/Geurtsy/com.geurts.gameforge.settings/blob/v0.5.0/Documentation~/SettingsUXValidation.md). Native visual/input acceptance remains explicitly unverified.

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
  "packageVersion": "0.40.0"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
