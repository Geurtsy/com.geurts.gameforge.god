# Optional Settings authoring contracts — God 0.48.22
God supplies the neutral contract used by Settings 0.5.0 and UI Foundations 0.11.0. Neither optional package is a dependency of God. The runtime `IForgeSettingsCatalogue.DescribeSettings()` selects metadata for a menu; it does not create a service, activate effects or replace the global Settings draft.

Editor callers use `ForgeSettingsAuthoring.ModuleIssue(id, minimumVersion)` to read package compatibility and the explicit saved enabled preference. A missing package, disabled module, incompatible version or unknown/malformed preference returns a stable issue code, explanation and corrective action. This is authoring eligibility, not evidence that a live runtime provider is ready. `MutationIssue()` blocks changes while Unity imports, compiles or transitions into Play Mode.

`MenuEligibility(out IForgeSettingsMenuAuthoring bridge)` additionally verifies the compatible UI-owned API (version 1). It returns no bridge on failure and never installs, enables or starts a package. Always check it again immediately before committing a reviewed operation.

The optional two-output `MenuEligibility(out bridge, out setupIssue)` overload observes setup and menu availability in one pass. The setup issue covers the foundation and Settings module. The returned menu issue can also report optional UI availability. Use the shared observation to refresh controls and findings. Call the live guard again immediately before a mutation.

The bridge exposes `HostType`, `MenuType`, `AppearanceType`, `MenuFor`, `AppearanceFor` and `Controls` for selection without a concrete optional-peer assembly reference. Supply explicit host, menu, screen/control or action, catalogue, appearance and destination in `ForgeSettingsMenuRequest`. `Inspect` returns named proposed changes and issues; `Commit` revalidates the review fingerprint and returns separate Created, Reused, Changed and Issues collections. Callers must surface conflicts rather than silently replace routes. An explicit `ReplaceSelectedRoute` applies only to the reviewed selection.

`CreatePreview` accepts an already isolated settings service and creates one independently disposable visual tree. The caller owns the session and its window lifetime. It must never pass a live gameplay service as a pretend isolated preview. God provides no second settings engine or preview lifecycle.

God-only, Settings-only and UI-only fixtures compiled in Unity 6000.6.3f1. Shared eligibility tests cover installed/absent/disabled/incompatible/unknown combinations, and the cooperating packages exercise review/commit, Undo, failure cleanup, preview disposal and real Windows Mono/IL2CPP players. Exact sources and evidence are recorded in the [Settings 0.5.0 acceptance report](https://github.com/Geurtsy/com.geurts.gameforge.settings/blob/v0.5.0/Documentation~/SettingsUXValidation.md). Native visual/input acceptance remains explicitly unverified.

## Brick settings persistence Help

Use `BrickContext.Settings` from the current brick's lifecycle context. Pass the brick's package ID and its serializable payload type. For example, when `T` is your brick's payload type, call `Load<T>(Id)` and use `Save(Id, value)` after reviewing and changing that value. Loading applies saved or build-exported fields to a new value and keeps constructor defaults for absent fields.

Implement `IValidatedBrickSettings` for typed value checks. Its method returns a reason for unsupported data, or null when the value is valid. Use `RegisterValidation` for a raw payload check that throws on invalid values. Keep validation free of service startup, file edits, and repair.

God preserves the enabled preference and merges fields unknown to the current owner when their original association can be retained. A malformed file, a conflicting concurrent save, or an unsafe merge returns a diagnostic with the file path. Inspect the saved file or reload and review its current values before retrying.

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
  "packageVersion": "0.48.22"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
