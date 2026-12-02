# Optional Audio contracts

These neutral optional contracts were introduced in God 0.18.0. Current release identity and package dependencies are declared below.

God declares `IForgeAudioPlayback`, `IForgeAudioPreferences`, request/result values and readiness/category/save-state enums. They contain no FMOD or Audio assembly references. Installing God alone does not start audio or require an Audio provider.

Consumers resolve capabilities through `BrickContext.TryGet` or the active `BrickRegistry.TryGet`, then refresh when the registry/capability changes. Absence is normal. All audio capability calls are main-thread operations. The zero/default `ForgeAudioResult` rejects with AudioUnavailable; only Accepted means admission, never audible output.

`ForgeAudioRequest` has an ordinal sound identifier, an optional fixed Unity world position and an optional correlation string. It exposes no native event handle or file path. `IForgeAudioPlayback.PlayOneShot` is the small shared facade. Rich loops, owners, queues and bank preparation belong to the provider package.

Preferences expose normalized category volume, independent mute, reset, flush and separate save-state/change notifications. Master, Music, Sound Effects, Ambience, Interface and Dialogue are the stable categories. Unsupported values and unavailable providers return structured failure. Reset removes provider-owned player overrides rather than changing project defaults.

`BrickSettingsStore.SaveJson(id, json)` accepts a reviewed JSON object. God uses the schema remembered by the store when one is available, retains the latest enabled preference, and preserves unknown saved fields when they can be merged safely. Before replacing the file, God flushes an owned temporary file and checks that the saved data still matches the value it read. See [brick settings persistence Help](SettingsAuthoring.md#brick-settings-persistence-help) for validation and save failures.

Audio 0.2.0 uses this API for ordinary player preference data. Shared project defaults and player overrides are separate objects inside the Audio payload. Publication and complete Unity/player validation are pending; see the consuming Audio package's validation record.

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
  "packageVersion": "0.48.15"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
