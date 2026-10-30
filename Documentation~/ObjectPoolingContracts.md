# Optional object pooling contracts — God 0.40.0

> Candidate 0.40.0: publication and installation are blocked pending current source acceptance. See [the current validation record](AIUsabilityValidation.json). Earlier release results retained in this guide do not certify the candidate.
God declares `IForgeObjectPooling`, `IForgePoolScenePreparation`, immutable `ForgePoolLease`, structured `ForgePoolResult`, requests/snapshots and `IForgePoolLifetimeController`. These are optional cooperation boundaries; God does not implement prefab pooling and does not reference its package.

God 0.24.0 also declares `IForgePoolLifecycle`, `IForgePoolCompletionSource` and `FORGE_POOL_COMPLETION_STATE`. Optional bricks can participate in initialization, prepare, spawn, return and dispose without referencing the Object Pooling assembly. Completion distinguishes waiting, running, paused, completed and failed; only completed is natural completion. Unknown or retired leases fail. Object Pooling 0.4.0 supports these contracts alongside its existing pool-local interfaces. Audio 0.5.0 owns the optional FMOD participant and explicit setup, requiring an active provider and an exact captured lease before playback.

Resolve the capability from the current `BrickContext` or registry. Treat providers as lifetime-scoped. `BrickRegistry.Subscribe<T>` returns an unsubscribe action; dispose it when the listener owner disables, and react to `CapabilityChanged` rather than retaining a stopped provider. Existing context-owned subscriptions remain compatible.

Call GameObject/scene operations on the main thread. Capture an exact lease for delayed return and adapter callbacks; old epochs/generations must never affect a new use. Accepted returns invalidate gameplay access before deferred physical reuse. External-lifetime integration is local acquire/commit/abort and allow/defer/deny; it does not create networking identities or replication.

Scene Loading may discover `IForgePoolScenePreparation` on active behaviours. Required preparation must fail when unavailable and await real completion. Unload cooperation closes admission first; reopening after a confirmed settled failure creates a fresh scene-local lifetime, never resurrecting old leases.

See the owning packages' validation records for exact Git revisions, automated Editor/Play/player evidence and remaining visual or listening checks. Source checkouts are authoring workspaces; consumers install published immutable Git releases in dependency order.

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
