# Geurts Game Forge God

Import the licensed Odin Inspector and Quantum Console assets, install `com.geurts.gameforge.documentation` directly from its real source, then install God through Unity Package Manager. Open **Tools → Geurts Game Forge → Brick Manager**.

God detects installed packages immediately. The catalogue belongs to the authoritative Geurts documentation snapshot and refreshes only on window opening or explicit Refresh. Only real released catalogue entries have Install actions. Unknown update state and local development sources are labelled explicitly.

## Dependencies

The **Dependencies** section tracks Odin Inspector and Quantum Console separately from Geurts bricks. It shows installed/imported state and version (when Unity has recorded one), downloaded-cache state, and ownership in the current Unity account. A cached download does not mean the asset is installed or that the current account owns it.

1. Select **Check My Assets** while signed in to Unity with the account that owns the assets. Only tracked product IDs are queried. Offline, signed-out and unsupported-Editor results remain unverified; they are not treated as proof that an asset was not purchased.
2. Select **Download / Install in My Assets…** to open that product in Unity Package Manager. Complete Unity's download and import flow. When an owned package is already downloaded, **Import downloaded…** opens Unity's import file-selection dialog directly. For an installed tool this action is labelled **Reimport downloaded…**. Review files and select Import, or Cancel. No purchase occurs through Brick Manager.
3. Status refreshes after import or project changes. Use **Refresh installed status** after a download or external change. Downloaded and imported versions can differ. An unknown imported version is labelled explicitly. Imported files with a missing required assembly are reported as a partial import.

Use **Add dependency** for another Asset Store tool: enter a name and product link or numeric ID. An optional assembly name checks that its code is loaded; otherwise tracking uses Unity's imported-asset record. Custom rows are saved with God's project settings and survive package updates. **Untrack** only removes a custom row and leaves imported files untouched. Odin and Quantum Console remain required entries.

For a purchase made directly from a publisher, use **Assets → Import Package → Custom Package** with your licensed download, then refresh. Absence from My Assets does not determine whether a publisher-issued licence is valid.

The manager continues to require Odin Inspector and Quantum Console to compile. For a new project, import those prerequisites before installing God. This section manages dependencies once Brick Manager is running; it is not a separate first-time installer. Unity 6000.3.22f1 is the verified Editor. Unity's internal metadata adapter is isolated; if it becomes unavailable, the public My Assets action remains available with a visible explanation.

Unity's [download and import instructions](https://docs.unity3d.com/6000.3/Documentation/Manual/upm-ui-import.html) describe account acquisition, download and native import choices.

Updates preserve project settings. Disable stops functionality while preserving the installed package and settings. Remove explains the deletion and requires confirmation. Remove mandatory dependents before providers. God remains enabled and can remove itself only after its dependents are gone; its result persists in `Library/GeurtsGameForge/operations.json`.

God's `IBrick`, `[Brick]`, `BrickContext` and per-brick settings store are the integration boundary. Preserve attributed runtime implementations for stripped builds. Optional cooperation uses God-owned contracts, scoped capabilities and events; concrete multi-package integrations belong in separate packages.

Use **Add Developer Console to Scene** explicitly in a test scene to instantiate the installed Quantum Console prefab and input bridge. No third-party prefab is shipped in God. Quantum Console captures God's Unity logs and exposes `GeurtsGameForge.ListBricks` to developers. Release players do not receive console access through this setup.

Verified version and behaviour evidence is maintained in the repository's `Evidence/Requirements.md`; package metadata is a compatibility declaration, not proof that every Unity patch or target has been tested.
