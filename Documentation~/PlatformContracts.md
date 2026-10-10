# Platform contracts

God 0.37.0 adds optional, vendor-neutral platform status, identity and overlay notifications. God does not install or reference Steamworks.NET and starts no native platform session.

## Help

Install a compatible optional platform provider manually to use its services. With no provider, `TryGet<IForgePlatformStatus>` returns false. With a provider in local mode, inspect its cached snapshot for an actionable unconfigured state. Native readiness, connectivity, identity and overlay availability are separate facts.

Use `BrickContext.TryGet<IForgePlatformStatus>` and `IForgePlatformIdentity`, subscribe to `CapabilityChanged` for arrival/removal, and subscribe to `ForgePlatformStatusChanged` or `ForgePlatformOverlayChanged` for observations. Keep consumer registrations owned by the context. Reads never acquire a platform session. Identity identifiers are provider-qualified opaque strings; they do not authenticate a server request.

Overlay notifications do not impose pause, audio, menu or input policy. Explicit consumers may acquire their own `ForgeInputSuspension` lease for selected gameplay maps and must release only that lease. No achievements, cloud, networking or commerce contracts are introduced.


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
  "packageVersion": "0.37.5"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
