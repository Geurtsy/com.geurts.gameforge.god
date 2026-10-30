# Optional Audio contracts

> Candidate 0.40.0: publication and installation are blocked pending current source acceptance. See [the current validation record](AIUsabilityValidation.json). Earlier release results retained in this guide do not certify the candidate.

These neutral optional contracts were introduced in God 0.18.0. Current release identity and package dependencies are declared below.

God declares `IForgeAudioPlayback`, `IForgeAudioPreferences`, request/result values and readiness/category/save-state enums. They contain no FMOD or Audio assembly references. Installing God alone does not start audio or require an Audio provider.

Consumers resolve capabilities through `BrickContext.TryGet` or the active `BrickRegistry.TryGet`, then refresh when the registry/capability changes. Absence is normal. All audio capability calls are main-thread operations. The zero/default `ForgeAudioResult` rejects with AudioUnavailable; only Accepted means admission, never audible output.

`ForgeAudioRequest` has an ordinal sound identifier, an optional fixed Unity world position and an optional correlation string. It exposes no native event handle or file path. `IForgeAudioPlayback.PlayOneShot` is the small shared facade. Rich loops, owners, queues and bank preparation belong to the provider package.

Preferences expose normalized category volume, independent mute, reset, flush and separate save-state/change notifications. Master, Music, Sound Effects, Ambience, Interface and Dialogue are the stable categories. Unsupported values and unavailable providers return structured failure. Reset removes provider-owned player overrides rather than changing project defaults.

`BrickSettingsStore.SaveJson(id, json)` is for an already validated JSON object payload. The caller owns its schema and unknown-field preservation; God deliberately acquires no JSON-library dependency. The method reads the latest record to retain its enabled flag, writes and flushes an owned temporary file, then atomically replaces the destination. A malformed existing envelope or denied replacement is reported without intentionally truncating the original. Existing typed `Save<T>` behavior is unchanged.

Audio 0.2.0 uses this API for ordinary player preference data. Shared project defaults and player overrides are separate objects inside the Audio payload. Publication and complete Unity/player validation are pending; see the consuming Audio package's validation record.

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
