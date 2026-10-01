# Geurts Game Forge God

God installs without Documentation Companion. Import the licensed Odin Inspector and Quantum Console assets, then use Unity Package Manager's **Install package from git URL** with `https://github.com/Geurtsy/com.geurts.gameforge.god.git#v0.27.0` or the immutable commit source from the authoritative catalogue for a released version. The FMOD attributes step requires the **0.21.0 untagged preview on main** and documentation content **0.28.1**; it is pending native visual acceptance. Develop in a separate source checkout and validate the Git candidate in an isolated project. Open **Tools → Geurts Game Forge → Game Forge God**.

Unity startup and restored windows load cached catalogue data and installed package state only. They do not refresh the catalogue or check for updates, even when automatic updates are enabled. Default God openings also stay offline. Select **Refresh Catalogue** or **Check All for Updates** when ready. The two saved automatic options apply only when you deliberately open God from its menu; it resumes an existing run across script reloads.

## Unity package dependencies

God 0.26.1 automatically resolves Input System 1.20.0, uGUI 2.6.0 (including TextMesh Pro), JSON serialization and Unity web-request modules through its package manifest. No preinstallation by a project template is required. Odin Inspector and Quantum Console must still be imported separately through their licensed distributions. Active Input Handling and console setup remain explicit Build Forge configuration actions.

## Install and maintain documentation

1. In **Game Forge God**, refresh the catalogue and select **Install Package** on **Geurts Game Forge Documentation Companion**. God can fetch this catalogue without a documentation snapshot. Offline failures explain how to retry and retain any useful cached catalogue.
2. Use the documentation-content controls to install or update the real `GeurtsGameForgeDocumentation/` snapshot. The companion presents its existing confirmation before any acquisition or replacement, listing the documentation folder and three AI-route files that will be replaced.
3. Use the card's package **Check for Updates / Update Package** controls to maintain the Unity companion package. Use the separate **Update Geurts Game Forge Documentation** content action to maintain the actual guidance. Updating one does not claim to update the other.

Companion **0.9.0** adds the direct content controls and status used by God. With an older companion, the dashboard explains the missing support and offers **Open Documentation Companion**; update the package when its release is available. The companion remains usable independently of God. Its standalone menu is **Tools → Geurts Game Forge → Documentation Companion**; God 0.26.2 also supports the previous **Documentation** menu route for older packages. Cancelling a content-update confirmation leaves the content unchanged. Project game-design files remain outside that update.

The Activity panel stays pinned at the top as you scroll, with a concise changing stage on the left and a larger 112px forge on the right. Stages include Updating Catalogue, Checking for Updates, Installing Updates, Compiling Scripts and Importing Assets. Expand **Details** for the full operation message, including the current brick, versions and package count when reported. Unity work takes precedence over an older completed package result. Numeric download percentages are not invented.

**Details** and **Recent results** start collapsed when the window opens or scripts reload. Expand either independently to read the full message or previous package outcomes; long expanded content scrolls within the pinned panel. Retry and cancel-remaining actions remain visible outside both foldouts, with their existing confirmation and package-operation rules. The bounded panel leaves space for the dashboard even in a narrow window; there is no duplicate Activity section or furnace in the scrolling body. The forge has clean natural edges without a decorative outline, plays smoke puffs and a gentle bounce only while actual work is active, and rests after work ends. The package includes the GIF and matching frames for Unity playback. If scripts reload before the images finish importing during a package update, the open dashboard automatically loads them when import finishes.

## Collapsible catalogue entries

Select a catalogue entry's heading or arrow to collapse or expand it. Every entry can be folded independently, including installed, available and planned bricks. Closed entries keep their name, installation/lifecycle state and update status visible. Expand them to see their existing details and actions. Every catalogue entry and the Dependencies section start folded. Newly discovered entries also start folded. This window retains your individual catalogue expansion choices through catalogue refreshes, search filtering and script reloads.

## Larger Editor windows

Newly opened Game Forge God, Build Forge and brick Information windows aim for 1000 × 760 Editor points, centered within the main Unity Editor area and reduced when space is limited, subject to each window's supported minimum size. They remain resizable. Reopening a window that is already open preserves its size, position and docking; close and reopen an older small window to apply the new opening size.

## Installed brick menus

God **0.26.0** shows each selected installed brick's primary tools inside God. **Back to God** stays above the scrolling content and restores the dashboard. Catalogue, activity, layout and update controls are hidden while a brick is selected. God's entry shows Build Forge; Documentation Companion **0.13.0** supplies tools without package/content update controls or an opening check. Missing or incompatible providers show Information inside God. Uninstalled packages are hidden from this section; installed disabled and uncatalogued packages remain accessible. Standalone menu windows remain independent.

To provide a primary menu in a new brick, reference `Geurts.GameForge.God.Editor` from its Editor-only assembly and apply `[BrickEditorMenu("com.geurts.gameforge.example")]` to one synchronous static, parameterless `void` method that opens its tools. The attribute is in `Geurts.GameForge.God.Editor` and requires God 0.12.0 or newer. Opening a menu must not install packages or change project content. Existing released bricks are supported without acquiring new dependencies; the independent Documentation Companion stays optional.

For an opener on a separate class, God 0.26.0 supports `[BrickEditorMenu("com.geurts.gameforge.example", PanelType = typeof(ExampleWindow))]`. The host constructs an unshown view without invoking the opener, draws existing UI Toolkit or Odin tools and disposes only that view on Back. Mark provider-owned update controls with the `forge-package-management` class to hide them inside God. This view does not change a module's enabled state or stop its running engine.

## Package development

Game Forge God has one package-management interface. Develop in a separate owning source checkout, push the candidate to Git, and use an isolated Git-backed project for validation. Keep the consuming project on its previous published Git release until the newer release and catalogue are verified remotely. Local folders, embedded copies, registry packages and local archives are unsupported brick installation sources. God never overwrites a source folder or updates to an older version.

## Shared Editor theme

God 0.9.0 introduces the shared dark sci-fi theme with green accents for all Forge-owned Editor windows, setup pages, settings and inspectors. The manifest-selected **Editor UI Theme Technique** makes this a strict standard for existing and future bricks. Warnings remain yellow and errors remain red. Disabled actions retain their actual reason and next step. Runtime, player-facing game UI and Unity's global skin are outside this Editor-only theme.

The public theme APIs are in namespace and Editor assembly `Geurts.GameForge.God.Editor`; dependent brick Editor assemblies reference that assembly and require God 0.9.0 or newer for the original theming APIs, or 0.14.0 for the window-opening helper. Do not reference it from runtime assemblies.

- **`ForgeEditorTheme`** owns the shared palette and cached IMGUI/Odin styles. Create and cache one instance inside an active IMGUI draw context for the owning window, use its instance `Scope()` in a `using` block around drawing, then dispose the instance when the window closes or disables. The scope temporarily applies supported shared styles and restores them on exit, including exceptional exit. `IncludeLabelStyles`, `IncludeButtonStyles` and `IncludePanelStyles` register additional supported styles before entering the scope; they do not replace serialized configuration or control behavior.
- **`ForgeEditorTheme.ApplyToolkit(root)`** is the static entry for a Forge-owned UI Toolkit root. It attaches the shared `Editor/ForgeEditorTheme.uss` and scoped root class. Use UI Toolkit for new custom Editor UI and reuse the canonical stylesheet; do not create a second per-brick palette or style unrelated Unity roots.
- **`ForgeEditorTheme.OpenWindow<T>(minimumSize, title)`**, available in God 0.14.0, opens a resizable brick window at the larger initial size above. Call it from the brick's existing menu opener, passing its supported minimum size and optional title. Existing windows keep their layout. A brick using this API must declare God 0.14.0 or newer. The independent Documentation companion uses the generated `DocumentationEditorTheme` equivalent without a God dependency.
- **`ForgeThemedEditor`** is the public `OdinEditor` base for Forge-owned custom inspectors. Derive from it when the inspector should preserve Odin's property tree, grouping, validation, serialized fields and multi-object authoring. Its drawing scope and theme resources are owned by the base. If a subclass overrides its drawing or disable callbacks, retain the appropriate base calls so normal Odin drawing and cleanup still occur.

The independent optional Documentation Companion carries a generated, namespaced copy of the canonical theme and identical USS, without a God or other Unity Package Manager package dependency. It retains its separately installed licensed Odin Inspector and Quantum Console assemblies; theming adds no new dependency. Maintainers generate that copy with God's `Tools~/SyncEditorTheme.ps1 -DocumentationPackagePath <companion-source-checkout>` and verify it with the same command plus `-Check`. These are explicit source-maintenance commands, never Unity-open or documentation-content Update work. Change the God source first and regenerate; do not hand-edit the companion copy.

Review actual enabled, disabled, selected, hover, focus and operation states at normal and narrow docked sizes, with light/dark host skins and available display scaling. Source or compilation checks do not certify rendered layout. Release validation is recorded separately from this API guidance.

## Moving an existing installation

God 0.6.4 moved from the `Packages/com.geurts.gameforge.god` subfolder of `Geurtsy/GeurtsGameForge` into its own repository. In **Window → Package Manager → + → Install package from git URL**, enter a published source from the new repository to replace the existing God source. God 0.8.0 removes the older release's Documentation prerequisite. Keep God installed during the switch; do not use Remove, which deletes its saved settings.

The identity remains `com.geurts.gameforge.god`, and the package retains its assembly names and asset GUIDs. Existing scene references, dependent bricks and saved settings continue to use that identity. Historical commit-pinned installation URLs still resolve in the original repository, but old Brick Manager versions restrict catalogue updates to the same repository and package folder, so this first source switch is explicit. For discovery of later releases after the switch, use `#main`; explicit version tags follow their selected release.

All brick installations use immutable Git releases. Develop in a separate source checkout and isolated Git-backed validation project; keep the consumer on its previous release until publication and verification succeed. Local source replacement is unsupported and downgrades are blocked.

After switching to the standalone repository, select **Refresh Catalogue** and then **Update All** for catalogue-managed updates. Commit-pinned installations discover new releases within that repository through the published catalogue; explicit version tags keep following their selected tag. God also includes verified required dependency upgrades in the same confirmation when an installed dependency is too old.

When **Update** is disabled, read the **Update unavailable** notice on the brick card or hover over the button. It explains the current reason, such as an unverified local source, an embedded package, a failed check, no newer release, Play Mode or ongoing Unity work, and gives an applicable next step. **Update All** displays its own explanation when unavailable. Notices clear automatically when updates become available.

Each card shows **Catalogue release** separately from **Available from source**. A catalogue entry advertises a release; God verifies its package identity and version before offering Update. If verification fails, the advertised version stays visible while source availability remains unknown and Update stays unavailable. Private repositories require saved Git credentials accessible to Unity; a catalogue refresh alone does not establish that access.

If Unity becomes busy between refreshing the catalogue and checking packages, God retains the check briefly and resumes when it can proceed. Repeated checks share that pending work. Closing the window cancels it. A wait that cannot finish reports its reason and a retry step. An Update click that becomes blocked before its deferred action runs reports **Update not started**; it never schedules an installation for later. The warning remains after the blocker and automatic checks finish. Select Update again when the reported blocker has cleared. God rechecks the exact confirmed source before starting; changed or unverified targets require another check and confirmation.

## Build Forge

The complete Build Forge workflow uses the optional Documentation Companion and the real documentation snapshot. Install them from Game Forge God when ready to set up the project; missing prerequisites appear as actionable explanations. The companion's setup API is available from **0.8.1**, while **0.9.0** enables content updates directly inside God. Documentation content **0.18.0** describes the God-first installation flow. Select **Tools → Geurts Game Forge → Build Forge**, or **Build Forge** in Game Forge God. Opening the window checks status; setup starts only when you select a step. Setup requires Edit Mode and the installed licensed Odin Inspector and Quantum Console assets.

1. **Install .gitignore** installs the approved documentation template if the file is missing. A file with the approved contents is already complete, including Windows or Unix line endings; verification preserves the original bytes and timestamp. A different existing file is preserved and remains unticked for manual review.
2. **Install Codex guide** lets you choose an existing folder, then confirms the exact `AGENTS.md` destination and documentation entry point before replacing that guide. Cancel leaves the guide unchanged. The selected folder is remembered for this project.
3. **Create project folders** creates the missing folders from the documented structure, preserving existing contents.
4. **Set up bootstrap scenes** creates or completes the scene baseline and its console after the folder step.
5. **Game Design Context** imports a Markdown Game Design Document and verifies it as the primary source of context about the game. A valid primary document is required for setup completion.

6. **Install FMOD .gitattributes** creates a project-root file or appends the approved LF rules for `Assets/Plugins/FMOD/**/*.bundle` and `Assets/Plugins/FMOD/**/Info.plist`. Requires Documentation **0.28.1 or later**. All existing bytes are retained. The step is complete when the approved pair is the final two noncomment rules; an already complete file is neither rewritten nor duplicated on rerun. Earlier copies may be repeated to supersede later root overrides. Relocated FMOD paths and higher-precedence nested/Git-private attributes need manual review. No vendor content or Git tracking state is changed.

See the [FMOD installer validation record](FmodGitAttributesValidation.md) for repeatable checks and pending visual acceptance.

Use **Run step** to advance to the next incomplete step, or use an individual step's button. Each step gains a tick and green border only after verifying its actual files or saved scenes; reopening the window and **Recheck** refresh the result. Incomplete or failed steps keep an explanation and can be retried. Documentation updates are available in Game Forge God and the independent Documentation Companion window.

### Import the game's design documents

In step **5. Game Design Context**, use **Add Markdown file…** repeatedly, or drag several `.md` files onto the card. Review the queue and use **Remove from queue** for unwanted selections. Choose the primary for the first batch, then select **Import selected documents**. Later batches preserve the existing primary. Cancelling the file picker or merely queuing files changes no project content.

Build Forge preserves the exact source bytes, reuses safe existing documents in place, and registers imported paths in `Docs/GameDesign/GameDesignManifest.md`. It checks the entire batch first. When selected content differs from an existing project file, a warning lists the exact overwrite targets. **Cancel** is the default and leaves the entire batch unchanged. **Overwrite documents** replaces those files, losing their previous contents and local edits without a backup or rollback. Identical files are reused without a warning. Two different selected files targeting one destination remain a conflict; rename one before importing. Manual manifest notes, encoding, managed table rows and unlisted documents remain intact. Changes made while the warning is open abort the import before any batch write. A later failure lists earlier copies or overwrites retained for repair. Failed or cancelled batches stay in the queue.

The imported-document list provides **Open document** and **Make primary**. Changing primary retains every earlier import. Missing or invalid documents remain visible with a repair explanation. A missing primary clears the setup tick; restoring it or explicitly choosing another valid primary repairs the selection. Supporting documents do not acquire invented authority or classification from import.

See the [overwrite validation record](GddOverwriteValidation.md) and [original import validation](MultiDocumentImportValidation.md) for checks and remaining visual environments.

Use documentation **0.26.0 or later** for multi-document routing. The primary supplies the main game context alongside relevant supporting documents. **GeurtsGameForgeDocumentation continues to supply technical design and implementation guidance**. Import does not convert Word/PDF files, scan unrelated design files, alter scenes, or run documentation updates.

Game Forge God shows **Forge ready** only while all six checks are current and complete. Otherwise its setup card shows progress and the next step that needs attention, with **Build Forge — complete setup** opening the checklist. Both windows share the selected guide location, primary game document and verification result. Scene, build-list and project changes refresh status; exact setup-file metadata, the game-design manifest and selected document, and folder existence are checked every two seconds while either window is open. Deleting, restoring, replacing or invalidating the selected document or its manifest refreshes step 5 automatically. Play Mode, compilation, imports and package operations pause verification and withdraw a stale ready state. Closing both windows stops monitoring. Use **Recheck** to request a full verification immediately.

Build Forge creates missing directories from the documentation's `full-project-structure` profile (currently 67 folders, including Boot, Frontend, Gameplay, Test and Sandbox). It creates and enables these scenes in the global scene list and every existing Build Profile scene override:

| Index | Scene asset | Initial contents |
| --- | --- | --- |
| 0 | `Assets/_Project/Scenes/Boot/SCN_BigBang.unity` | Forge Bootstrap, Quantum Console, its input bridge and an Input System EventSystem. |
| 1 | `Assets/_Project/Scenes/Test/SCN_DevPlayground.unity` | Unity's default camera and light. |

When `SCN_BigBang` starts, **Forge Bootstrap** first offers startup to a running optional `IForgeSceneStartup` provider. Without one, or if it declines, the legacy loader loads DevPlayground additively and makes it the active scene. BigBang stays loaded, keeping its console and services available. Change **Initial Scene Path** or **Load On Start** in the bootstrap's Inspector to customize legacy startup. The target must be enabled in the effective Build Profile scene list. An already loaded target is reused, and concurrent legacy bootstraps join one native load of the same path.

Build Forge also selects BigBang as the Play Mode entry scene when no entry override exists. Press Play to exercise the boot flow. A deliberately configured existing Play Mode entry remains intact; change or clear that override to exercise BigBang if it points elsewhere. Other scene assets stay in their existing locations, and additional enabled build scenes follow at index 2 or later.

The console uses the installed SRP prefab when a render pipeline is configured. Tilde/backquote opens it in all supported builds, including release. Active `PlayerInput` maps pause while the console has focus; simulation continues. Assign extra action assets on **Developer Console Bridge** when needed. The console and EventSystem persist across scene unloads; destination scenes must not add a competing EventSystem.

If TMP settings are missing in a fresh project, setup waits for Unity to import **TMP Essential Resources** from the installed Unity UI package. An existing but incomplete `Assets/TextMesh Pro` folder requires reviewing the normal TMP import workflow before setup; Build Forge does not overwrite those assets automatically.

Rerunning adds only missing folders, scenes and bootstrap components, and repairs the two required scene-list entries. Existing scene contents, console configuration and startup choices remain intact. Build Forge creates its scenes from packaged Unity templates and preserves any open untitled scene, including unsaved edits, without asking you to save or discard it. The development template follows the project's 2D or 3D Editor mode. Save a dirty BigBang or DevPlayground scene before running; unsaved changes in other named scenes are preserved. Resolve duplicate bootstrap/console/EventSystem components, conflicting files or read-only targets when reported. If an import or save fails, already created folders remain and unsaved scene changes stay available for inspection; correct the reported problem and rerun.

## Scene startup, input and network cooperation

All APIs below live in runtime namespace `Geurts.GameForge.God` and first appear in 0.10.0. God still has no dependency on a scene-loading brick or networking package.

**Startup.** A scene-loading brick publishes `IForgeSceneStartup` with `context.Provide<IForgeSceneStartup>(provider)`. `ForgeBootstrap.Start` calls `TryHandleStartup(this)` before consulting its legacy **Load On Start** toggle. Return `true` synchronously to own startup, then handle asynchronous completion, failure and recovery inside the provider. A provider must tolerate another bootstrap calling it and must not schedule duplicate startup work. Return `false` without starting a load to retain legacy behavior. Missing, stopped or disabled providers are withdrawn by God and legacy startup remains available. A provider exception is logged and stops that bootstrap's legacy fallback, because the provider may already have begun an uncancellable Unity load. Correct/retry through the provider's recovery UI; God never claims to cancel that operation.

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

1. Select **Check My Assets** while signed in to Unity with the account that owns the assets. Only tracked product IDs are queried. Offline, signed-out and unsupported-Editor results remain unverified; they are not treated as proof that an asset was not purchased.
2. Select **Download / Install in My Assets…** to open that product in Unity Package Manager. Complete Unity's download and import flow. When an owned package is already downloaded, **Import downloaded…** opens Unity's import file-selection dialog directly. For an installed tool this action is labelled **Reimport downloaded…**. Review files and select Import, or Cancel. No purchase occurs through Game Forge God.
3. Status refreshes after import or project changes. Use **Refresh installed status** after a download or external change. Downloaded and imported versions can differ. An unknown imported version is labelled explicitly. Imported files with a missing required assembly are reported as a partial import.

Use **Add dependency** for another Asset Store tool: enter a name and product link or numeric ID. An optional assembly name checks that its code is loaded; otherwise tracking uses Unity's imported-asset record. Custom rows are saved with God's project settings and survive package updates. **Untrack** only removes a custom row and leaves imported files untouched. Odin and Quantum Console remain required entries.

For a purchase made directly from a publisher, use **Assets → Import Package → Custom Package** with your licensed download, then refresh. Absence from My Assets does not determine whether a publisher-issued licence is valid.

The manager continues to require Odin Inspector and Quantum Console to compile. For a new project, import those prerequisites before installing God. This section manages dependencies once Game Forge God is running; it is not a separate first-time installer. Unity 6000.3.22f1 is the verified Editor. Unity's internal metadata adapter is isolated; if it becomes unavailable, the public My Assets action remains available with a visible explanation.

Unity's [download and import instructions](https://docs.unity3d.com/6000.3/Documentation/Manual/upm-ui-import.html) describe account acquisition, download and native import choices.

Updates preserve project settings. Disable stops functionality while preserving the installed package and settings. Remove explains the deletion and requires confirmation. Remove mandatory dependents before providers. God remains enabled and can remove itself only after its dependents are gone; its result persists in `Library/GeurtsGameForge/operations.json`.

God's `IBrick`, `[Brick]`, `BrickContext` and per-brick settings store are the integration boundary. Preserve attributed runtime implementations for stripped builds. Optional cooperation uses God-owned contracts, scoped capabilities and events; concrete multi-package integrations belong in separate packages.

For a scene outside the Build Forge boot flow, open **Build Forge → Other setup tools → Add developer console to active scene** to instantiate the installed Quantum Console prefab and input bridge. It checks the selected scene for duplicates and imports missing TMP resources in a fresh project. The separate console, .gitignore and Codex-guide menu entries have moved into Build Forge. Without God, the Documentation companion retains its two installers in its own dashboard. No third-party prefab is shipped in God. Quantum Console remains available in players and God preserves input focus while it is open. God falls back to Unity logging when the optional Diagnostics package is absent.

Build Forge's prior setup/player evidence remains in [the integration repository](https://github.com/Geurtsy/GeurtsGameForge/tree/main/Evidence). God 0.5.0 adds shared ForgeLog, diagnostics/session/network contracts, on-demand health checks and scoped ownership. Optional Diagnostics 0.3.0 supplies the full console and Odin view; God alone retains Unity/QC logs and only its verified read-only inventory command. Package metadata is a compatibility declaration, not proof that every Unity patch or target has been tested.

### Automatic updates on opening God

Enable **Automatically update packages and documentation** to save this project preference (off by default). Confirm the one-time explanation of package updates and the four documentation targets: `GeurtsGameForgeDocumentation/`, `.github/copilot-instructions.md`, `.github/instructions/geurts-unity.instructions.md`, and `.github/instructions/geurts-game-design.instructions.md`. Local edits there are lost, without backup or rollback. Other paths, including `Docs/GameDesign/`, remain outside this operation.

The separate **Automatically refresh the catalogue** checkbox is also off by default and saved for this project. It refreshes catalogue data only; it does not check package sources or install anything. Both settings apply on the next deliberate God menu opening, never at Unity startup or when toggled. Existing update consent is retained; the new catalogue option starts off.

All brick installations use immutable Git releases. Develop in a separate source checkout and isolated Git-backed validation project; keep the consumer on its previous release until publication and verification succeed. Local source replacement is unsupported and downgrades are blocked.

The package queue survives script reloads; the same opening does not start another automatic run. Closing and reopening God through its menu begins a fresh run. Restoring it after restarting Unity stays offline, even with the option enabled. Turning automatic updates off prevents future update work and any documentation replacement that has not started; an active Unity package request must finish. Disabling catalogue refresh stops a queued refresh without disabling automatic updates; an already started read may finish. A selected catalogue refresh failure stops the combined opening run and remains visible for manual retry. Manual Refresh and Check for Updates remain checks only, and manual Update retains its confirmation.

## Publish before updating the consumer

Keep the consuming project on its previous Git release while developing features in the owning source repository. Push the candidate to Git for isolated validation, merge validated work to remote main, publish a higher immutable version and update the authoritative catalogue. Verify the remote identity/version/commit before updating the consumer through Unity Package Manager. Confirm its actual Git source, version and commit after resolution. A local-only commit, catalogue edit or package.json bump is not delivery. Never overwrite source folders or downgrade to an older catalogue entry.

God 0.20.0 retains the Audio contracts and JSON settings save introduced by the Audio 0.18.0 candidate, adds the separately developed neutral Settings contracts and Object Pooling contracts, and preserves subsequent God features. Settings and pooling implementation candidates are preserved on remote branches; their publication and installation require their own validation.

## Editor layout

At the top of God, **Apply Forge layout** restores the packaged Geurts Game Forge Editor arrangement. **Apply layout when God opens** is on by default and is saved per project, independently of update and catalogue options. Turn it off to retain your arrangement on future menu openings; the button remains available. Unity startup and script reload do not apply the layout. Active Forge work, Play Mode, imports, compilation and builds block layout changes; use the button again when idle. The main Editor window stays on its current monitor. Applying a layout changes panel arrangement, not scene contents or project settings.

## Module switches

The Module enabled checkbox is visible for each installed package in Installed Brick Menus and in its catalogue card, even when the card is folded. Uncheck it to stop the module while retaining its package and settings. Recheck it to restart using the retained settings. Required consumers wait while their provider is off. God stays on as the core manager. Active operations and Play Mode block changes with an explanation. Missing lifecycle registrations require repairing compilation/registration. Documentation Companion 0.12.0 or later supports its independent preference to pause checks, content updates and setup tools. Its window remains available, and its package can still be updated through God.

## Related package installations

For related optional integrations, explicit Editor automation may call `PackageOperations.BeginTogether(IEnumerable<PackageJob>, bool confirmed)` with distinct install jobs at exact immutable Git commits and verified versions. Do not submit removals or moving tags. The shared queue blocks busy/importing/compiling/Play states, validates downgrade boundaries and verifies every requested package. Read its operation record, then validate compilation and assets separately. Audio documents its coordinated core/FMOD migration; backend setup belongs to Audio.
