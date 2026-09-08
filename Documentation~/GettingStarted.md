# Geurts Game Forge God

Import the licensed Odin Inspector and Quantum Console assets, install `com.geurts.gameforge.documentation` directly from its real source, then install God through Unity Package Manager. Open **Tools → Geurts Game Forge → Brick Manager**.

God detects installed packages immediately. The catalogue belongs to the authoritative Geurts documentation snapshot and refreshes only on window opening or explicit Refresh. Only real released catalogue entries have Install actions. Unknown update state and local development sources are labelled explicitly.

Updates preserve project settings. Disable stops functionality while preserving the installed package and settings. Remove explains the deletion and requires confirmation. Remove mandatory dependents before providers. God remains enabled and can remove itself only after its dependents are gone; its result persists in `Library/GeurtsGameForge/operations.json`.

God's `IBrick`, `[Brick]`, `BrickContext` and per-brick settings store are the integration boundary. Preserve attributed runtime implementations for stripped builds. Optional cooperation uses God-owned contracts, scoped capabilities and events; concrete multi-package integrations belong in separate packages.

Use **Add Developer Console to Scene** explicitly in a test scene to instantiate the installed Quantum Console prefab and input bridge. No third-party prefab is shipped in God. Quantum Console captures God's Unity logs and exposes `GeurtsGameForge.ListBricks` to developers. Release players do not receive console access through this setup.

Verified version and behaviour evidence is maintained in the repository's `Evidence/Requirements.md`; package metadata is a compatibility declaration, not proof that every Unity patch or target has been tested.
