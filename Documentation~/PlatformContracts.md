# Platform contracts

> Candidate 0.40.0: publication and installation are blocked pending current source acceptance. See [the current validation record](AIUsabilityValidation.json). Earlier release results retained in this guide do not certify the candidate.

## Optional presence, client utilities and account-bound cloud

`IForgeAccountCloudStorage` extends the existing byte-storage contract with `GetCloudAccount`, `ReadForAccountAsync` and `WriteForAccountAsync`. The caller supplies the explicitly approved provider/user identity even for a create-only write with no remote revision. Providers reject account changes before dispatch and retain the original write's uncertainty after dispatch. Identity discovery itself must not transfer save data. Games must opt in separately; discovery is not consent.

`IForgeRichPresence.Publish` takes a bounded authored field collection and returns a caller-owned `ForgePresencePublication`. Dispose its lease on the owning Unity thread when the publishing control stops. Release only this publication's unchanged fields; preserve external writers and another account. Publication does not certify remote display, localization setup or gameplay join behavior.

`IForgePlatformClient` exposes read-only application/language/build/subscription observations, a bounded friends snapshot, explicit content-installed checks, named overlay pages and screenshot requests. Providers retain local observation/dispatch outcomes; the contract does not imply secure authentication, commerce, messages, installation or completed screenshot uploads.

All three are optional neutral capabilities. Steam implements them in its existing bootstrap-owned session; Save and Load may consume account-bound cloud without referencing the Steam package. Borrow/withdraw them through the normal God lifecycle. No peer may create a second native Steam owner when a provider is absent. Local gameplay remains usable with unavailable optional services.

God 0.37.0 adds optional, vendor-neutral platform status, identity and overlay notifications. God does not install or reference Steamworks.NET and starts no native platform session.

## Help

Install a compatible optional platform provider manually to use its services. With no provider, `TryGet<IForgePlatformStatus>` returns false. With a provider in local mode, inspect its cached snapshot for an actionable unconfigured state. Native readiness, connectivity, identity and overlay availability are separate facts.

Use `BrickContext.TryGet<IForgePlatformStatus>` and `IForgePlatformIdentity`, subscribe to `CapabilityChanged` for arrival/removal, and subscribe to `ForgePlatformStatusChanged` or `ForgePlatformOverlayChanged` for observations. Keep consumer registrations owned by the context. Reads never acquire a platform session. Identity identifiers are provider-qualified opaque strings; they do not authenticate a server request.

Overlay notifications do not impose pause, audio, menu or input policy. Explicit consumers may acquire their own `ForgeInputSuspension` lease for selected gameplay maps and must release only that lease.

## Optional achievements and cloud storage

God 0.39.0 adds `IForgeAchievements` and `IForgeCloudStorage` as optional shared contracts. God has no implementation, Steam SDK dependency, automatic synchronization or account requirement. Use `BrickContext.TryGet` and context-owned `CapabilityChanged` subscriptions to borrow a provider while it is available; a game without that provider continues locally.

Achievement and typed stat setters return `LOCAL_CHANGE` when a provider accepts its cache mutation. A separate explicit `CommitAsync` can return `SUCCEEDED` only when the provider observes its storage acknowledgement. Unknown writes retain `MayHaveCommitted`; cancellation or timeout cannot imply that native side effects were undone. Published API names and stat types remain provider-owned.

Cloud reads carry defensive byte copies and a provider/account/file-qualified `ForgeCloudRevision` with timestamp, length and actual content checksum. `WriteAsync` defaults to create-only. An explicit replacement requires the reviewed current cache revision; a provider must reject changed content, another account or a mismatched scope. This is a cache review, not a cross-device atomic transaction. Provider cache write acknowledgement uses `LOCAL_CHANGE`; server synchronization requires separate evidence.

Call these APIs explicitly on the owning Unity main thread. Local Save and Load remains its own storage owner. God settings are configuration and are never game save data. Games choose their data schema, restore validation, conflict UI and account policy; the optional cloud contract does not scan local files, apply gameplay, merge accounts or upload settings.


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
