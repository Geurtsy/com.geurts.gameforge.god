# Platform contracts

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


## Account-pinned cloud transfers

God 0.45.1 adds optional `IForgeAccountCloudStorage : IForgeCloudStorage`. `ReadForAccountAsync(expectedUserId, fileId, cancellation)` and `WriteForAccountAsync(expectedUserId, fileId, bytes, expected, cancellation)` require an explicit exact account. Providers must compare it with the actual native account before dispatch, including new files with no revision, recheck after asynchronous work and retain uncertain dispatched writes. Empty account selection is invalid. Existing IForgeCloudStorage APIs remain supported, but cannot pin a missing-file creation to a previously selected account; complete-slot integrations must use the new capability.

Save and Load owns optional slot validation, account/copy review and local atomic import. Steam owns the optional implementation. God owns neither transport nor a synchronization policy. Provider absence leaves ordinary local saving usable. These contracts contain no Steamworks types or initialization and introduce no mandatory peer dependency.

## Shared native lifetimes

`IForgeNativeSessionRegistry` is provided by the ordinary God brick lifetime. It contains no vendor SDK types or initialization calls. A module first calls `TryAcquire(providerId, applicationId, out lease)`. If absent, it creates a passive `IForgeNativeSessionSource`, calls `Reserve(ownerId, providerId, applicationId, source)`, initializes its own driver, then calls `lease.Activate()` to verify its cached observed context. Dispose a failed reservation. A pending, stopping or mismatched owner blocks another initializer.

Use `lease.Own(resource)` for callback and transport owners. Borrower disposal closes only that borrower's dependents. Native-owner withdrawal closes every dependent before disposing the source. `lease.Pump(frame)` deduplicates shared callbacks per frame and rejects reentrant dispatch. Account/application changes or pump failures revoke all leases. Shutdown requested inside a pump is deferred until it returns. All operations run on their creating main thread. God shutdown withdraws any remaining providers. `ForgeNativeSessions.RequireRegistry()` resolves the existing bootstrap capability and never creates a second host.

These managed contracts and simulated drivers need no Steam AppID. They do not prove real native Steam startup, overlay, P2P or cross-device acceptance.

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
  "packageVersion": "0.48.19"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
