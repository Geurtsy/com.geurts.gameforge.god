# Optional object pooling contracts — God 0.16.0

God declares `IForgeObjectPooling`, `IForgePoolScenePreparation`, immutable `ForgePoolLease`, structured `ForgePoolResult`, requests/snapshots and `IForgePoolLifetimeController`. These are optional cooperation boundaries; God does not implement prefab pooling and does not reference its package.

Resolve the capability from the current `BrickContext` or registry. Treat providers as lifetime-scoped. `BrickRegistry.Subscribe<T>` returns an unsubscribe action; dispose it when the listener owner disables, and react to `CapabilityChanged` rather than retaining a stopped provider. Existing context-owned subscriptions remain compatible.

Call GameObject/scene operations on the main thread. Capture an exact lease for delayed return and adapter callbacks; old epochs/generations must never affect a new use. Accepted returns invalidate gameplay access before deferred physical reuse. External-lifetime integration is local acquire/commit/abort and allow/defer/deny; it does not create networking identities or replication.

Scene Loading may discover `IForgePoolScenePreparation` on active behaviours. Required preparation must fail when unavailable and await real completion. Unload cooperation closes admission first; reopening after a confirmed settled failure creates a fresh scene-local lifetime, never resurrecting old leases.

Validated with local Object Pooling 0.2.0 and Scene Loading 0.2.0 in Unity 6000.3.24f1. See their validation report for Editor/Play/player evidence and incomplete release gates. This source update is unpublished; package consumers must install the matching development source explicitly until releases are published in dependency order.
