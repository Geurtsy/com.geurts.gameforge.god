# Commandments in God

God 0.29.0 includes the complete Commandments Editor service and offline reader. Open **Tools > Geurts Game Forge > Commandments** or **View Commandments** in God. Content acquisition keeps its separate four-target confirmation. Existing Companion users update to the passive 0.15.1 adapter in either order. See [migration and ownership](Documentation~/CommandmentsMigration.md) and the [public Editor API](Documentation~/CommandmentsEditorAPI.md).

# Geurts Game Forge God

**Package:** `com.geurts.gameforge.god` · **Version:** 0.34.0 · **Unity:** 6000.6.3f1

God provides Build Forge project setup, the Game Forge God dashboard, shared brick lifecycle, settings, logging contracts and optional cooperation between bricks. Its shared dark sci-fi Editor theme uses green accents across windows and Forge-owned inspectors. This is its standalone Unity package repository. The package lives at the repository root.

God preserves the optional backend-neutral [Audio contracts](Documentation~/AudioContracts.md) and JSON payload save API, adds the previously isolated neutral Settings and [Object Pooling contracts](Documentation~/ObjectPoolingContracts.md), and requires Git-backed installations with downgrade protection. God does not require Audio, Settings, Object Pooling or FMOD. See the [validation record](Documentation~/GitOnlyValidation.md) for tested scope and remaining visual environments.

God 0.26.2 names the optional tool package **Geurts Game Forge Commandments Companion**, while installed project guidance remains **Geurts Game Forge Commandments**. Its renamed menu and embedded tools work alongside older companions through the unchanged public API and a fixed legacy menu fallback. God retains the neutral optional pool participant contracts added in 0.24.0 and the sixth Build Forge step using documentation content 0.29.0 or newer.

God 0.27.0 adds `PackageOperations.BeginTogether(jobs, confirmed)` for explicitly authorized related Git installations. It uses the same queue, exact commit/version checks and restart verification as ordinary package operations, resolving the group in one Unity `AddAndRemove` transaction. Grouped removals are deliberately unsupported. UPM completion and subsequent import/compilation remain separately reported. God contains no audio backend installer or native playback logic.

God 0.30.0 adds optional Settings catalogue and Editor authoring contracts. `ForgeSettingsAuthoring` reports installed-version, enabled-preference and Editor-API eligibility without starting a brick. `IForgeSettingsMenuAuthoring` is implemented by the optional UI package; God has no dependency on either peer.

God 0.31.0 keeps its console and EventSystem in the retained ordinary bootstrap scene, initializes runtime bricks after the first scene loads, and provides explicit bootstrap host ownership. Existing saved scenes need the explicit console configuration migration after manual installation; see [bootstrap ownership and validation](Documentation~/BootstrapOwnership.md). Optional bricks publish their own host migrations separately.

God 0.32.0 adds shared Editor finding caches, boxed collapsible Odin and Toolkit sections, explicit evidence/severity presentation and aligned console health rules. See [the shared API and scoped validation](Documentation~/AuthoringValidation.md). The full rendered appearance and physical input matrix remains unverified.

God 0.33.1 added supported build-time preservation of current attributed brick roots, retained in 0.33.3, so installed packages without direct gameplay references remain available to the existing player registry. It neither creates another initializer nor changes authored content. See [automatic discovery evidence](Documentation~/PlayerDiscoveryValidation.md).

## Installation

God 0.33.0 resolves nested section finding paths and binds its settings dashboard to optional read-only owner rules, with Not checked for absent rules. Setup, metadata, guidance and licensed-tool content use collapsible boxed headers with explicit state/severity icons. Native confirmation consent and critical outcomes/actions remain reachable. See [the adoption record](Documentation~/EditorAdoptionValidation.md): 508/0/2 Editor cases and 34/34 in each Windows backend; full rendered appearance remains unverified.

Import your licensed **Odin Inspector** and **Quantum Console** assets first. God installs without the Commandments Companion or a documentation snapshot. In **Window → Package Manager → + → Install package from git URL**, use the standalone source below. For a fixed release, use the immutable commit source from the authoritative catalogue.

God 0.26.1 declares **Input System 1.20.0**, **uGUI 2.6.0** (which includes TextMesh Pro), and the built-in **JSON serialization** and **Unity web-request** modules. Unity Package Manager resolves them automatically; project templates do not need to provide them first. Odin Inspector and Quantum Console remain separately licensed imports. Installing these packages does not change Active Input Handling or create a developer console; use the explicit Build Forge setup actions for configuration.

The standalone Git installation uses:

```text
https://github.com/Geurtsy/com.geurts.gameforge.god.git#v0.34.0
```

Git must be available to Unity and authenticated for repositories that require it. No `?path=` argument is required. Use the authoritative catalogue's immutable source for a specific published release.

Open **Tools → Geurts Game Forge → Game Forge God** and select **View Commandments**, or open **Tools → Geurts Game Forge → Commandments** directly. Its manual content update retains the four-target confirmation. God package updates do not acquire content. See [Getting Started](Documentation~/GettingStarted.md) and [migration](Documentation~/CommandmentsMigration.md).

## Existing projects

If God is installed from `Geurtsy/GeurtsGameForge.git?path=/Packages/com.geurts.gameforge.god`, add the new Git URL above through Unity Package Manager. This replaces the source for the same package identity. Do not remove God first. Existing settings, assembly identities, asset GUIDs and dependent-brick references are retained.

Older Brick Manager versions restrict catalogue updates to the same repository and package folder, so switching repositories is a one-time explicit operation. Old commit-pinned URLs remain available in the original repository's history. Its `main` branch no longer hosts the package.

## Development

God **0.26.0** opens installed brick panels inside its own window. **Back to God** stays at the top while the brick scrolls; returning restores the catalogue view. Catalogue, activity and update controls are hidden while a brick is displayed. Standalone brick menu windows remain available and independent. God's own Commandments panel retains the full content version/check/update controls and opens offline.

God 0.10.0 adds optional scene-startup and network-scene cooperation contracts plus shared gameplay-input suspension leases. The Quantum Console and a scene transition can hold separate leases without releasing each other's focus. [Cooperation APIs](Documentation~/GettingStarted.md#scene-startup-input-and-network-cooperation) describes startup fallback, cleanup and the future networking adapter boundary.

Develop in this owning repository, push an exact candidate commit, and resolve that immutable Git source in an isolated validation project. Keep the consuming Unity project on its existing published version until the user updates manually. The package includes its Editor tests; the existing integration project, validation runners and historical evidence remain in [GeurtsGameForge](https://github.com/Geurtsy/GeurtsGameForge).

God 0.9.0 introduces two public Editor APIs in `Geurts.GameForge.God.Editor`: `ForgeEditorTheme` supplies shared colors, cached IMGUI/Odin styles, temporary drawing scopes and `ApplyToolkit(root)` for the shared USS; `ForgeThemedEditor` is the reusable Odin inspector base that preserves its property tree and serialized authoring behavior. Dependent bricks reuse these APIs instead of copying themes. See [Shared Editor theme](Documentation~/GettingStarted.md#shared-editor-theme) for ownership and lifecycle details. Runtime and game-authored UI are outside this Editor-only standard.

Read the consuming project's `GeurtsGameForgeCommandments/AI_READ_FIRST.md` and its manifest-selected techniques before changing God. Every released update must advance the package version and changelog. [Authoritative guidance and the release catalogue](https://github.com/Geurtsy/GeurtsGameForge_Commandments) are maintained separately.

The package history was extracted from `Geurtsy/GeurtsGameForge` at commit `3d0a2d2fa38c8de74b436144ec711c3002f85081`. The extraction retained all 19 package-history commits and the original package tree before the 0.6.4 release edits.

See [CHANGELOG.md](CHANGELOG.md) for release history.

New controlled creation follows the current Naming registry; existing assets, scene objects, prefab identities and displayed labels stay preserved. See [0.33.2 naming and preservation evidence](Documentation~/NamingPreservationValidation.md) for exact source, native workflow and Windows evidence. Historical authoring records retain their originally tested revisions.

God 0.33.3 corrects the primary role for new console input coordination to `UI_God_DeveloperConsoleInput`. Existing scene names remain intact. See [current role validation](Documentation~/ConsoleInputRoleValidation.md) for fresh native and Windows checks; the earlier record retains its original revision.

God 0.34.0 fixes wrapped authoring section headers: status icons stay compact and complete validation text reserves its own height.

See [preferences layout validation](Documentation~/PreferencesLayoutValidation.md) for current Editor geometry and embedded checks, exact sources and remaining rendered/physical limits.
