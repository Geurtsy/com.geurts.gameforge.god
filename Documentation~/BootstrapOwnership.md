# Bootstrap scene ownership — God 0.31.0 candidate

Commandments 0.44.0 (d671759caf8fc68ced37a0484fe4bb2c4a467ccd), Technical 0.17.0, requires application-wide first-party objects to remain in an ordinary loaded bootstrap scene. God initializes its one runtime registry after the first scene loads, before scene Start callbacks. Content loads additively; replacing content must not unload bootstrap. Scene Loading remains optional.

## Existing projects

Package updates do not rewrite scenes, prefabs or settings. Review the saved SCN_BigBang scene after manually installing the release. On its licensed Quantum Console, turn **Singleton Mode off** using the supported vendor Inspector, or explicitly run **Build Forge → bootstrap scene setup** to apply the supported configuration with Undo. Keep its console, bridge and EventSystem in that retained scene. Save intended changes yourself. Do not use Single-mode content transitions. The existing ForgeEventSystemLifetime script GUID and DeveloperConsoleBridge assignments are preserved.

The vendor's QuantumConsole.Instance is only populated by its persistence singleton. Scene-owned integrations use **DeveloperConsoleBridge.CurrentConsole** instead. Existing external callers of QuantumConsole.Instance must migrate explicitly; God does not patch licensed vendor source or user scripts. Old optional bricks still using DDOL require their separately published migrations before whole-framework persistence compliance can be claimed.

## Supported runtime API

`ForgeBootstrap.RequireOwnershipScene()` resolves a loaded ordinary SCN_BigBang containing an enabled Forge Bootstrap. An isolated/temporary bootstrap with a different filename is supported when it is the sole loaded scene containing an enabled Forge Bootstrap. Multiple candidates without one unambiguous primary are rejected. It does not assume the active content scene owns services and creates nothing on failure.

`ForgeBootstrap.CreateRuntimeHost("CTRL_GameForge_ExampleService")` requires Play Mode and a resolved bootstrap before creating a root. The calling brick retains and destroys its root on Stop, including failed partial startup. This is scene placement, not another lifecycle initializer. Explicit isolated Editor previews continue to own their separate preview scenes.

The bridge reconnects its existing listeners at each Play boundary, including when domain and scene reload are disabled, and releases its input suspension lease on disable. Console focus still leaves simulation time running. `DeveloperConsoleBridge.CurrentConsole` exposes the explicitly configured active Forge console without enabling vendor singleton persistence.

## Validation status

Candidate source changes are under validation. No new Windows Editor/player or native appearance acceptance is claimed yet. Repeat the generated-bootstrap integration fixture and bootstrap ownership probes in an isolated Windows Unity 6000.6.3f1 project with licensed Odin Inspector and Quantum Console. Verify content-active creation, retained console/EventSystem, actual input suspension/restoration, repeated Play/reload, service teardown and both Windows player backends. Existing package appearance gaps remain in the compliance audit.
