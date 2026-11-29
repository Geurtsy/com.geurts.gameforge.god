# Geurts Game Forge God

Install the published **Geurts Game Forge Compatibility 0.4.0** prerequisite explicitly before this package. Compatibility is independent of God and licensed vendor assemblies. Its `Documentation~/AIUsability.md` owns exact profiles, the pre-compile host route, validation, private source preparation and separately confirmed native API-profile changes. Select prepared private Git source through the vendor's supported import or Unity Package Manager flow; then compile and validate the complete dependency graph. Opening tools never updates packages or rewrites vendor files.


God installs without Commandments Companion. Import the licensed Odin Inspector and Quantum Console assets, then use Unity Package Manager's **Install package from git URL** with the immutable Git source for the current compatible God release selected from the [Commandments catalogue](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/GeurtsTechniques/GeurtsBrickCatalogue.json). Optional FMOD attributes belong to Angels and require compatible Commandments 0.45.1. Develop in a separate source checkout and validate the Git candidate in an isolated project. Open **Tools → Geurts Game Forge → Game Forge God**. For existing saved bootstrap scenes, review the [God 0.31.0 ownership migration](BootstrapOwnership.md) after manually installing the release.

Unity startup and restored windows load cached catalogue data and installed package state only. They do not refresh the catalogue or check for updates, even when automatic updates are enabled. Default God openings also stay offline. Select **Refresh Catalogue** or **Check All for Updates** when ready. The two saved automatic options apply only when you deliberately open God from its menu; it resumes an existing run across script reloads.

## Unity package dependencies

God 0.26.1 automatically resolves Input System 1.20.0, uGUI 2.6.0 (including TextMesh Pro), JSON serialization and Unity web-request modules through its package manifest. No preinstallation by a project template is required. Odin Inspector and Quantum Console must still be imported separately through their licensed distributions. Console setup belongs to Diagnostics and stays explicit; God bootstrap does not change Active Input Handling.

## Help: install Multiplayer dependencies

Install All and Update All review only eligible packages. Already-current, planned and otherwise unavailable cards are excluded from that action. A genuinely changed eligible target still stops before package dispatch; run Check for Updates and review again.

If GitHub limits API access (HTTP 403/429), God verifies each release-qualified tag through noninteractive Git and keeps the reviewed compatible commits. The confirmation marks the latest upstream release as unknown. Moved/missing tags, failed Git access or cancellation stop resolution before installation. No token entry or repeated Retry is required for an API limit.

Select Multiplayer's Install or Update in God. God resolves the newest verified compatible stable FishNet and Steamworks.NET releases, pins their exact commits and verifies the included qualified FishySteamworks source. Review the combined plan once; Unity resolves the entire group before importing scripts. Cancel, source failure, closing God or a stale review starts no package request. Opening God and checking the catalogue do not acquire dependencies.

FishySteamworks is included inside Multiplayer with its supported assembly wrapper and BSD notice; never import a second transport copy. New unqualified upstream releases are reported in the review; the newest verified compatible sources remain selected until a newer Multiplayer release qualifies them. Existing current/newer SDK versions remain installed. An older SDK already prepared in a verified Compatibility-managed folder can be upgraded through this review: the old folder remains intact and only the UPM reference switches. Unknown manual imports, unsupported replacements, downgrades and missing compatibility/licensed prerequisites remain actionable blocks. The normal Unity Git package workflow outside God still needs explicit external dependency preparation. Installation is not evidence of compilation or real Steam service acceptance.

## Install and maintain documentation

1. God 0.29.0 includes the content service. Open **View Commandments** inside God or **Tools > Geurts Game Forge > Commandments**. No Companion is needed for fresh setup.
2. Read local files offline or select the explicit version check. Use **Update Geurts Game Forge Commandments** to acquire/replace content only after the cancel-default confirmation naming its exact four targets.
3. God package updates and Commandments content updates are separate. Update existing Companion installs to passive adapter 0.15.1 in either order with God. Both owners pause content work during the transition. Keep the adapter while custom Editor code still references its assembly; migrate references before removing it.

Package updates leave content, module preferences and saved consent intact. Preserve local managed edits manually before accepting content replacement. AGENTS.md, the legacy documentation folder and Docs/GameDesign remain outside that content action. See [migration](CommandmentsMigration.md) and [Editor API](CommandmentsEditorAPI.md).

The Activity panel stays pinned at the top as you scroll, with a concise changing stage on the left and a larger 112px forge on the right. Stages include Updating Catalogue, Checking for Updates, Installing Updates, Compiling Scripts and Importing Assets. Expand **Details** for the full operation message, including the current brick, versions and package count when reported. Unity work takes precedence over an older completed package result. Numeric download percentages are not invented.

**Details** and **Recent results** start collapsed when the window opens or scripts reload. Expand either independently to read the full message or previous package outcomes; long expanded content scrolls within the pinned panel. Retry and cancel-remaining actions remain visible outside both foldouts, with their existing confirmation and package-operation rules. The bounded panel leaves space for the dashboard even in a narrow window; there is no duplicate Activity section or furnace in the scrolling body. The forge has clean natural edges without a decorative outline, plays smoke puffs and a gentle bounce only while actual work is active, and rests after work ends. The package includes the GIF and matching frames for Unity playback. If scripts reload before the images finish importing during a package update, the open dashboard automatically loads them when import finishes.

## Collapsible catalogue entries

Select a catalogue entry's heading or arrow to collapse or expand it. Every entry can be folded independently, including installed, available and planned bricks. Closed entries keep their name, installation/lifecycle state and update status visible. Expand them to see their existing details and actions. Every catalogue entry and the Dependencies section start folded. Newly discovered entries also start folded. This window retains your individual catalogue expansion choices through catalogue refreshes, search filtering and script reloads.

## Larger Editor windows

Newly opened Game Forge God, Build Forge and brick Information windows aim for 1000 × 760 Editor points, centered within the main Unity Editor area and reduced when space is limited, subject to each window's supported minimum size. They remain resizable. Reopening a window that is already open preserves its size, position and docking; close and reopen an older small window to apply the new opening size.

## Installed brick menus

God **0.26.0** shows each selected installed brick's primary tools inside God. **Back to God** stays above the scrolling content and restores the dashboard. Catalogue, activity, layout and update controls are hidden while a brick is selected. God's entry shows Build Forge; God's Commandments view retains content versions, check/update controls and an offline reader. Missing or incompatible providers show Information inside God. Uninstalled packages are hidden from this section; installed disabled and uncatalogued packages remain accessible. Standalone menu windows remain independent.

To provide a primary menu in a new brick, reference `Geurts.GameForge.God.Editor` from its Editor-only assembly and apply `[BrickEditorMenu("com.geurts.gameforge.example")]` to one synchronous static, parameterless `void` method that opens its tools. The attribute is in `Geurts.GameForge.God.Editor` and requires God 0.12.0 or newer. Opening a menu must not install packages or change project content. Existing released bricks are supported without acquiring new dependencies; the passive Companion adapter is only needed for legacy code references.

For an opener on a separate class, God 0.26.0 supports `[BrickEditorMenu("com.geurts.gameforge.example", PanelType = typeof(ExampleWindow))]`. The host constructs an unshown view without invoking the opener, draws existing UI Toolkit or Odin tools and disposes only that view on Back. Mark provider-owned update controls with the `forge-package-management` class to hide them inside God. This view does not change a module's enabled state or stop its running engine.

## Package development

Game Forge God has one package-management interface. Develop in a separate owning source checkout, push the candidate to Git, and use an isolated Git-backed project for validation. Keep the consuming project on its previous published Git release until the newer release and catalogue are verified remotely. Local folders, embedded copies, registry packages and local archives are unsupported brick installation sources. God never overwrites a source folder or updates to an older version.

## Shared Editor theme

God 0.9.0 introduces the shared dark sci-fi theme with green accents for all Forge-owned Editor windows, setup pages, settings and inspectors. The manifest-selected **Editor UI Theme Technique** makes this a strict standard for existing and future bricks. Warnings remain yellow and errors remain red. Disabled actions retain their actual reason and next step. Runtime, player-facing game UI and Unity's global skin are outside this Editor-only theme.

The public theme APIs are in namespace and Editor assembly `Geurts.GameForge.God.Editor`; dependent brick Editor assemblies reference that assembly and require God 0.9.0 or newer for the original theming APIs, or 0.14.0 for the window-opening helper. Do not reference it from runtime assemblies.

- **`ForgeEditorTheme`** owns the shared palette and cached IMGUI/Odin styles. Create and cache one instance inside an active IMGUI draw context for the owning window, use its instance `Scope()` in a `using` block around drawing, then dispose the instance when the window closes or disables. The scope temporarily applies supported shared styles and restores them on exit, including exceptional exit. `IncludeLabelStyles`, `IncludeButtonStyles` and `IncludePanelStyles` register additional supported styles before entering the scope; they do not replace serialized configuration or control behavior.
- **`ForgeEditorTheme.ApplyToolkit(root)`** is the static entry for a Forge-owned UI Toolkit root. It attaches the shared `Editor/ForgeEditorTheme.uss` and scoped root class. Use UI Toolkit for new custom Editor UI and reuse the canonical stylesheet; do not create a second per-brick palette or style unrelated Unity roots.
- **`ForgeEditorTheme.OpenWindow<T>(minimumSize, title)`**, available in God 0.14.0, opens a resizable brick window at the larger initial size above. Call it from the brick's existing menu opener, passing its supported minimum size and optional title. Existing windows keep their layout. A brick using this API must declare God 0.14.0 or newer. The Commandments view reuses God's canonical theme directly.
- **`ForgeThemedEditor`** is the public `OdinEditor` base for Forge-owned custom inspectors. Derive from it when the inspector should preserve Odin's property tree, grouping, validation, serialized fields and multi-object authoring. Its drawing scope and theme resources are owned by the base. If a subclass overrides its drawing or disable callbacks, retain the appropriate base calls so normal Odin drawing and cleanup still occur.

Commandments uses the canonical God theme directly. Its former generated copy is retired; the passive adapter has only a legacy-window handoff notice. BigBang retains its own generated subset and independent parity tooling.

Review actual enabled, disabled, selected, hover, focus and operation states at normal and narrow docked sizes, with light/dark host skins and available display scaling. Source or compilation checks do not certify rendered layout. Release validation is recorded separately from this API guidance.

## Help: catalogue refresh and update checks

Refresh Catalogue downloads and validates catalogue data only. Check for Updates on a card refreshes the catalogue, then checks that package alone; Check All for Updates checks all eligible cards. No check installs packages or replaces Commandments. Review each result before selecting Update and its existing confirmation.

The pinned Activity panel exposes Cancel catalogue/update checks while metadata work is active. Cancellation never cancels or starts a Unity package operation. Catalogue downloads are bounded to 30 seconds, individual package checks to 60 seconds, and a complete request to five minutes. Failed catalogue refreshes retain offline inventory but withdraw unverified update targets and stop before checking stale pins. Retry the catalogue or one package after resolving source access. Late cancelled/timed-out results cannot restore an old update target.

Older God installations may reject the independent Compatibility catalogue entry and retain an old catalogue. Recover through Unity Package Manager: first explicitly install the released Compatibility core, then God, using their exact Git sources from the authoritative catalogue. Wait for resolution and compilation before reopening God and refreshing. Do not add a God dependency to the independent core or edit PackageCache to bypass this failure.

For Editor extensions, BrickManagerController.RefreshCatalogue refreshes catalogue data; RefreshAndCheck with selected entries checks their identities against the refreshed inventory. CanCancelMetadata and CancelMetadata expose the same read-only cancellation used by the window. Dispose the controller when its owner closes.

## Moving an existing installation

God 0.6.4 moved from the `Packages/com.geurts.gameforge.god` subfolder of `Geurtsy/GeurtsGameForge` into its own repository. In **Window → Package Manager → + → Install package from git URL**, enter a published source from the new repository to replace the existing God source. God 0.8.0 removes the older release's Documentation prerequisite. Keep God installed during the switch; do not use Remove, which deletes its saved settings.

The identity remains `com.geurts.gameforge.god`, and the package retains its assembly names and asset GUIDs. Existing scene references, dependent bricks and saved settings continue to use that identity. Historical commit-pinned installation URLs still resolve in the original repository, but old Brick Manager versions restrict catalogue updates to the same repository and package folder, so this first source switch is explicit. For discovery of later releases after the switch, use `#main`; explicit version tags follow their selected release.

All brick installations use immutable Git releases. Develop in a separate source checkout and isolated Git-backed validation project; keep the consumer on its previous release until publication and verification succeed. Local source replacement is unsupported and downgrades are blocked.

After switching to the standalone repository, select **Refresh Catalogue** and then **Update All** for catalogue-managed updates. Commit-pinned installations discover new releases within that repository through the published catalogue; explicit version tags keep following their selected tag. God also includes verified required dependency upgrades in the same confirmation when an installed dependency is too old.

When **Update** is disabled, read the **Update unavailable** notice on the brick card or hover over the button. It explains the current reason, such as an unverified local source, an embedded package, a failed check, no newer release, Play Mode or ongoing Unity work, and gives an applicable next step. **Update All** displays its own explanation when unavailable. Notices clear automatically when updates become available.

Each card shows **Catalogue release** separately from **Available from source**. A catalogue entry advertises a release; God verifies its package identity and version before offering Update. If verification fails, the advertised version stays visible while source availability remains unknown and Update stays unavailable. Private repositories require saved Git credentials accessible to Unity; a catalogue refresh alone does not establish that access.

If Unity becomes busy between refreshing the catalogue and checking packages, God retains the check briefly and resumes when it can proceed. Repeated checks share that pending work. Closing the window cancels it. A wait that cannot finish reports its reason and a retry step. An Update click that becomes blocked before its deferred action runs reports **Update not started**; it never schedules an installation for later. The warning remains after the blocker and automatic checks finish. Select Update again when the reported blocker has cleared. God rechecks the exact confirmed source before starting; changed or unverified targets require another check and confirmation.

## Help: Build Forge

Acquire compatible local Commandments through God first. Select **Tools > Geurts Game Forge > Build Forge** to inspect foundation and saved bootstrap. Local readiness is separate from remote availability, module enablement, AI routes, guide and GDD state. Opening applies no changes.

**Set up BigBang bootstrap** is its only mandatory project step. It uses the eight-path bootstrap profile, creates or repairs SCN_BigBang and SCN_DevPlayground at the required saved paths, and puts them first and second in effective global/Build Profile scene lists. Other entries, authored scene objects, loaded/active scenes, selection, dirty/untitled scenes and existing explicit play-start settings are preserved. Save dirty target scenes before repair. Runtime ownership remains an ordinary retained bootstrap scene.

Example: a new project acquires Commandments and creates bootstrap without full project folders, Git, a guide, design documents, FMOD or a console. Recommendations come only from trusted installed owners. God opens the owning tool; disabled, incompatible and failed states explain the next step. There is no Execute All or automatic continuation.

Install optional Angels 0.1.0 for full create-only folders, selected asset review/moves, local Git inspection/init, approved ignore rules, an explicitly selected existing-folder guide, selected GDD import/primary and applicable FMOD attributes. GDD selection/import stays entirely in Angels and does not affect bootstrap readiness. Its supported Editor APIs replace God's former project-tool engines; legacy God calls forward or explain the absent owner.

Enable optional Diagnostics 0.10.0 and open **Diagnostics Console Setup** for the console. Missing TMP resources use its separate confirmed prerequisite action. Existing incomplete resources require native vendor review. Its explicit implant targets saved SCN_BigBang, preserves other scenes and input references, and reports conflicts or partial changes for review. No console or TMP import is part of God bootstrap.

See [integrated migration and current validation](IntegratedSetup.md), [bootstrap ownership](BootstrapOwnership.md) and the authoritative Commandments 0.45.1 manual transition guide. Historical six-step setup records describe earlier releases only.

## Scene startup, input and network cooperation

All APIs below live in runtime namespace `Geurts.GameForge.God` and first appear in 0.10.0. God still has no dependency on a scene-loading brick or networking package.

**Startup.** A scene-loading brick publishes `IForgeSceneStartup` with `context.Provide<IForgeSceneStartup>(provider)`. `ForgeBootstrap.Start` calls `TryHandleStartup(this)` before consulting its legacy **Load On Start** toggle. Return `true` synchronously to own startup, then handle asynchronous completion, failure and recovery inside the provider. A provider must tolerate another bootstrap calling it and must not schedule duplicate startup work. Return `false` without starting a load to retain legacy behavior. Missing, stopped or disabled providers are withdrawn by God and legacy startup remains available. A provider exception is retained in StartupFailure and captured when available, and stops that bootstrap's legacy fallback, because the provider may already have begun an uncancellable Unity load. Correct/retry through the provider's recovery UI; God never claims to cancel that operation.

**Input.** Call `ForgeInputSuspension.Acquire(gameplayMaps)` on Unity's main thread and keep its `ForgeInputSuspensionLease`. Pass explicit gameplay maps, preserving UI, error controls and unrelated input. `lease.Add(newMaps)` extends the same ownership when scenes activate; `Refresh()` reasserts its suspension. Add maps even if another owner already disabled them. The final lease restores only maps enabled before the first suspension. Individual action/map re-enabling cannot bypass a tracked suspension. `Dispose()` is idempotent; use `finally`, component disable cleanup or `context.Own(lease)` so every exit releases ownership. The existing console bridge uses these leases and adds newly loaded scene maps while focused. This suspends input only; it does not pause simulation. A subsystem reset invalidates previous-session leases, restores their input state and clears subscriptions for repeated Play sessions with domain reload disabled.

```csharp
using (var input = ForgeInputSuspension.Acquire(gameplayMaps))
{
    // Perform owned work. Add arriving gameplay maps when scene activation completes.
    input.Add(arrivingGameplayMaps);
}
```

**Network adapter boundary.** A future selected-network integration publishes `IForgeSceneNetworkCoordinator` through its `BrickContext`. `ForgeSceneRequest` distinguishes `LOCAL` from `SHARED` intent and `REPLACE`, `ADD` or `REMOVE`; immutable scene paths and a designated main scene carry shared destination state without local UI settings. Shared changes require authority-issued `ForgeSceneTicket` values with a unique operation ID, session identity and positive monotonic revision. Creating a ticket is not evidence of authority. The real adapter must authenticate and validate requests/tickets, reject stale and conflicting messages, resolve disconnect/failure policy and maintain player membership. Its callbacks and task completions return on Unity's main thread.

`RequestChangeAsync` returns the same accepted ticket distributed through `ChangeAuthorized`, so consumers must deduplicate both routes. After local scene activation and asynchronous setup, report the exact ticket through `ReportReadyAsync` and await `WaitForPlayersReadyAsync` before revealing gameplay. Failed setup/disconnects cannot silently count as ready. `GetSessionSnapshotAsync` returns committed gameplay scene paths/main scene and a newer pending ticket for joining an existing session; the adapter registers the joining player in the applicable barrier and reconciles snapshot/event races. `ReportSnapshotReadyAsync` acknowledges the state actually prepared and admits a joining player only after the adapter revalidates that snapshot's session/revision, including when no shared change is pending. Cancellation tokens cancel the caller's waits; they do not assert that Unity loading or distributed work was cancelled.

God supplies these contracts and data validation only. A concrete adapter, network runtime integration, authoritative validation and end-to-end multiplayer testing remain dependent on a future networking-framework choice.

## Dependencies

The **Dependencies** section tracks Odin Inspector and Quantum Console separately from Geurts bricks. It shows installed/imported state and version (when Unity has recorded one), downloaded-cache state, and ownership in the current Unity account. A cached download does not mean the asset is installed or that the current account owns it.

1. Select **Check My Assets** while signed in to Unity with the account that owns the assets. Only tracked product IDs are queried. Offline, signed-out and unsupported-Editor results remain unverified; they are not treated as proof that an asset was not purchased. The dashboard watches the timeout only while a normal or hidden ownership request is active. Closing or replacing the check retires its callbacks; a late reply cannot update the current ownership rows. The [maintainer check](Validation/AssetStoreOwnershipTimeout.json) records callback ownership and local refresh cost.
2. Select **Download / Install in My Assets…** to open that product in Unity Package Manager. Complete Unity's download and import flow. When an owned package is already downloaded, **Import downloaded…** opens Unity's import file-selection dialog directly. For an installed tool this action is labelled **Reimport downloaded…**. Review files and select Import, or Cancel. No purchase occurs through Game Forge God.
3. Status refreshes after import or project changes. Use **Refresh installed status** after a download or external change. Downloaded and imported versions can differ. An unknown imported version is labelled explicitly. Imported files with a missing required assembly are reported as a partial import.

Use **Add dependency** for another Asset Store tool: enter a name and product link or numeric ID. An optional assembly name checks that its code is loaded; otherwise tracking uses Unity's imported-asset record. Custom rows are saved with God's project settings and survive package updates. **Untrack** only removes a custom row and leaves imported files untouched. Odin and Quantum Console remain required entries.

For a purchase made directly from a publisher, use **Assets → Import Package → Custom Package** with your licensed download, then refresh. Absence from My Assets does not determine whether a publisher-issued licence is valid.

The manager continues to require Odin Inspector and Quantum Console to compile. For a new project, import those prerequisites before installing God. This section manages dependencies once Game Forge God is running; it is not a separate first-time installer. The minimum Editor version is Unity 6000.6.3f1; newer Editors are allowed. Keep reusable APIs compatible with the minimum and record the exact Editor tested. Older dependency-manager validation used Unity 6000.3.22f1; that historical result does not establish current visual acceptance. Unity's internal metadata adapter is isolated; if it becomes unavailable, the public My Assets action remains available with a visible explanation.

Unity's [download and import instructions](https://docs.unity3d.com/6000.6/Documentation/Manual/upm-ui-import.html) describe account acquisition, download and native import choices.

Updates preserve project settings. Disable stops functionality while preserving the installed package and settings. Remove explains the deletion and requires confirmation. Remove mandatory dependents before providers. God remains enabled and can remove itself only after its dependents are gone; its result persists in `Library/GeurtsGameForge/operations.json`.

God's `IBrick`, `[Brick]`, `BrickContext` and per-brick settings store are the integration boundary. Preserve attributed runtime implementations for stripped builds. Optional cooperation uses God-owned contracts, scoped capabilities and events; concrete multi-package integrations belong in separate packages.

Diagnostics owns console implantation into the saved retained bootstrap, presentation and input focus. God retains passive legacy bridge/marker identities for scene compatibility. ForgeLog is an optional capture contract: absent or faulted Diagnostics drops ordinary Forge messages without a Unity mirror or fallback. Important failures remain independently visible in owning status/health. Native Unity/vendor output retains its own route. God's verified read-only command-policy fallback is a separate security boundary.

### Automatic updates on opening God

Enable **Automatically update packages and documentation** to save this project preference (off by default). Confirm the one-time explanation of package updates and the four documentation targets: `GeurtsGameForgeCommandments/`, `.github/copilot-instructions.md`, `.github/instructions/geurts-unity.instructions.md`, and `.github/instructions/geurts-game-design.instructions.md`. Local edits there are lost, without backup or rollback. Other paths, including `Docs/GameDesign/`, remain outside this operation.

The separate **Automatically refresh the catalogue** checkbox is also off by default and saved for this project. It refreshes catalogue data only; it does not check package sources or install anything. Both settings apply on the next deliberate God menu opening, never at Unity startup or when toggled. Existing update consent is retained; the new catalogue option starts off.

All brick installations use immutable Git releases. Develop in a separate source checkout and isolated Git-backed validation project; keep the consumer on its previous release until publication and verification succeed. Local source replacement is unsupported and downgrades are blocked.

The package queue survives script reloads; the same opening does not start another automatic run. Closing and reopening God through its menu begins a fresh run. Restoring it after restarting Unity stays offline, even with the option enabled. Turning automatic updates off prevents future update work and any documentation replacement that has not started; an active Unity package request must finish. Disabling catalogue refresh stops a queued refresh without disabling automatic updates; an already started read may finish. A selected catalogue refresh failure stops the combined opening run and remains visible for manual retry. Manual Refresh and Check for Updates remain checks only, and manual Update retains its confirmation.

## Publish before updating the consumer

Keep the consuming project on its previous Git release while developing features in the owning source repository. Push the candidate to Git for isolated validation, merge validated work to remote main, publish a higher immutable version and update the authoritative catalogue. Verify the remote identity/version/commit before updating the consumer through Unity Package Manager. Confirm its actual Git source, version and commit after resolution. A local-only commit, catalogue edit or package.json bump is not delivery. Never overwrite source folders or downgrade to an older catalogue entry.

God 0.20.0 retains the Audio contracts and JSON settings save introduced by the Audio 0.18.0 candidate, adds the separately developed neutral Settings contracts and Object Pooling contracts, and preserves subsequent God features. Settings and pooling implementation candidates are preserved on remote branches; their publication and installation require their own validation.

## Editor layout

At the top of God, **Apply Forge layout** restores the packaged Geurts Game Forge Editor arrangement. **Apply layout when God opens** is on by default and is saved per project, independently of update and catalogue options. Turn it off to retain your arrangement on future menu openings; the button remains available. Unity startup and script reload do not apply the layout. Active Forge work, Play Mode, imports, compilation and builds block layout changes; use the button again when idle. The main Editor window stays on its current monitor. Applying a layout changes panel arrangement, not scene contents or project settings.

## Module switches

The Module enabled checkbox is visible for each installed package in Installed Brick Menus and in its catalogue card, even when the card is folded. Uncheck it to stop the module while retaining its package and settings. Recheck it to restart using the retained settings. Required consumers wait while their provider is off. God stays on as the core manager. Active operations and Play Mode block changes with an explanation. Missing lifecycle registrations require repairing compilation/registration. God's Commandments module switch retains that existing project preference to pause new checks, content updates and setup helpers. Local reading and package updates remain available.

## Related package installations

For related optional integrations, explicit Editor automation may call `PackageOperations.BeginTogether(IEnumerable<PackageJob>, bool confirmed)` with distinct install jobs at exact immutable Git commits and verified versions. Do not submit removals or moving tags. The shared queue blocks busy/importing/compiling/Play states, validates downgrade boundaries and verifies every requested package. Read its operation record, then validate compilation and assets separately. Audio documents its coordinated core/FMOD migration; backend setup belongs to Audio.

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
  "packageVersion": "0.48.9"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->

## Loading progress

The pinned Activity bar stays visible while the dashboard scrolls. Its label identifies the measured total: packages verified, packages checked, or download bytes received. A download reaching 100% completes only that download; validation, installation and Unity compilation/import remain separate stages. Unknown totals show a moving indicator instead of an invented percentage. Failed or cancelled queues retain their verified fraction and error or warning status. Commandments uses the same display above its scrolling tools.

Git update checks use a short, project/repository-scoped cache under the operating system temporary directory. Before cache creation and every Git command, God checks the 259-character absolute path limit with space reserved for generated pack/index files, lock names and Credential Manager startup files. Oversized or linked locations are blocked with an explanation. Git uses empty templates and cache-local temporary output, with automatic maintenance disabled. Existing project caches are left in place; no project or package identity is renamed and no global Git setting changes. Availability remains unknown when a check fails; retry explicitly after resolving the reported issue.

### Build Forge setup states

Build Forge uses BigBang-style bordered cards and boxed explanations: red for required action or failure, orange for checking/waiting or active work, and green for verified readiness. Each box states its meaning in text; green readiness uses informational severity. Pending local verification withdraws prior ready ticks. The bootstrap action explains missing Commandments before it can run. Optional recommendations describe only their owning tool and do not affect foundation readiness. The same presentation appears in standalone Build Forge and its owned view inside God. Opening either view stays offline and starts no setup operation. Both views share one local status check while open. It rechecks the exact watched paths when their metadata changes.

## Dashboard performance

Module checkboxes share a window-owned validated preference snapshot instead of rereading settings during each menu/card draw. Lifecycle/controller/project changes and window focus invalidate it; failures remain visible until refreshed. Deferred actions still use the existing live guards and settings services. Installed menu ordering is cached until the package list changes. Unity transitions and real operations refresh status; an unchanged idle dashboard does not request continuous repaints. The hidden furnace does not animate while a brick panel is open.

Expanded package details and compatibility warnings use the registered package inventory. Package registration and catalogue changes refresh these notices. Mutation actions still check current package state. Catalogue search reuses each card's searchable text while its name and description are unchanged.

The dashboard queues its local prerequisite check on opening, when registered packages or native compiler inputs change, or after Recheck compatibility. It runs when Unity is idle. A pending check withdraws the previous findings. Drawing reads the cached result, and package actions independently recheck current sources and required tools.

## AI background package updates

A current explicit AI update request can use [BrickUpdateIntegration](BackgroundUpdates.md) to update selected or all installed Forge packages without a foreground confirmation dialog. The shared planner, dependency/source guards and reload-safe native queue remain authoritative. Started means accepted, not completed; read operation status and check compilation separately. Managed Commandments content keeps its separate confirmation.
