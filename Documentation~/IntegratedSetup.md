# Integrated Forge setup

**Owning release:** God 0.35.0. **Environment:** Windows x64, Unity 6000.6.3f1.

The compatible cohort is God 0.35.0, Diagnostics 0.10.0, Angels 0.1.0, BigBang 0.5.0 and Commandments 0.45.0. Optional Object Pooling 0.7.2 and UI Foundations 0.12.1 guard frequent logging work; Scene Loading 0.6.1 retains cleanup/cancellation failures without capture. The unchanged passive compatibility adapter 0.15.1 is optional.

## Help and manual migration

Use the authoritative [manual transition guide](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/v0.45.0/Migrations/v0.45.0.md) and the released immutable catalogue URLs. Existing Diagnostics installations should update God and Diagnostics as the documented compatible pair. New projects can begin with independent BigBang, prepare licensed Odin Inspector and Quantum Console, install God, and explicitly acquire compatible Commandments.

God supplies local foundation/bootstrap and trusted owner navigation. Diagnostics offers separate TMP-resource and saved-bootstrap-console actions. Angels owns seven independent project-maintenance tools. BigBang discovers God's public foundation API after installation and explains upgrades for older God sources.

Package installation, enabling, opening windows and content updates do not perform scene, guide, GDD, Git or asset migration. Consumers remain manually updated.

## Validation record

- Final combined Editor suite: 1069/1076 passed, zero failed, 7 explicitly skipped.
- God-only focused runtime/editor contract checks: 279/279; startup metadata: 9/9. Absent-provider routing checks run separately from attached Diagnostics.
- Independent BigBang: 113/113 with stale ODIN_INSPECTOR and no God/vendor assemblies.
- Settings/UI authoring cooperation: 122/122; actual licensed-console/UI Play Mode: 53/53.
- Real temporary Git initialization: 3/3; focused GUID-preserving asset moves and partial/drift handling: 5/5.
- Native Windows Mono and IL2CPP High-stripping players: zero build errors and 24/24 runtime checks each. Ownership, capture exactly once, no Unity fallback, overlapping input leases, Diagnostics shutdown/rebinding and zero warmed absent-provider facade allocations were verified.

Exact candidates, raw-result hashes, skipped cases, player pins and source-parity scope are in [IntegratedSetupEvidence.json](IntegratedSetupEvidence.json). These counts overlap and must not be added as unique checks. The final release adds evidence/documentation only to those frozen functional sources; runtime trees match the built player revisions. Historical reports retain their original scope.

## Limits

Scripted canvas and headless player checks do not certify the full desktop docking/skin/DPI matrix, physical keyboard/device behavior, audio listening or licensed FMOD lifetime. Windows symbolic-link cases were unavailable because this host lacks the required privilege. Other vendor product-version combinations were not certified; licensed fixtures remain private. Player warnings are classified in the evidence record. No live consumer, installed package, scene, guide or design document was changed.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.god",
  "packageVersion": "0.35.0",
  "dependencies": {
    "com.unity.inputsystem": "1.20.0",
    "com.unity.ugui": "2.6.0",
    "com.unity.modules.jsonserialize": "1.0.0",
    "com.unity.modules.unitywebrequest": "1.0.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
