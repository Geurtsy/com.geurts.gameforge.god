# Geurts Game Forge God

## Editor performance

Reuse immutable validation summaries and callouts across all dependent brick views; cache the shared stylesheet and bound embedded Odin fallback repainting to four times per second. Live status, validation after edits and explicit action checks remain available. Consumer adoption requires a separate explicit Git package update.

See [release capabilities and supported AI usage](Documentation~/AIUsability.md) for operation inputs and [this release validation](Documentation~/AIUsabilityValidation.json) for tested scope. Older fixture counts below are historical evidence and do not certify this release.

**Package:** com.geurts.gameforge.god · **Version:** 0.48.18 · **Unity minimum:** 6000.6.3f1 or newer

God is the required framework brick. It owns package management, lifecycle, shared runtime contracts, the Commandments Editor service and minimal BigBang bootstrap. Optional peers supply their own capabilities and setup recommendations. God has no dependency on Angels or Diagnostics.

## Help

Install your licensed Odin Inspector and Quantum Console first, or use the independent BigBang installer to guide preparation. Install God through Unity Package Manager using the catalogue's immutable Git source. Open **Tools > Geurts Game Forge > Game Forge God**, then **Commandments** to explicitly acquire compatible local guidance.

Open **Build Forge** and select **Set up BigBang bootstrap**. For example, a new project can create the eight approved folders and saved SCN_BigBang/SCN_DevPlayground without Git, a console, GDDs, full project folders or any optional brick. Recommendations show only trusted installed providers and open their owning tools. Missing, disabled or incompatible prerequisites explain the correction; no Execute All or automatic next step exists.

Diagnostics owns optional console implantation and runtime logging capture. ForgeLog remains a shared contract: absent, stopped or faulted capture drops ordinary messages without a Unity fallback. Guard frequently formatted messages with ForgeLog.CaptureAvailable. Meaningful failures are retained in owning status and health data.

Angels owns the seven optional project tools. Legacy God routes explain the missing owner or forward to it. The passive Companion adapter is optional; the content reader remains available independently of module enablement and network access.

## Existing projects and public APIs

Manually update God and Diagnostics together before reviewing retained legacy console scenes. Package updates rewrite no scenes, guides, GDDs or consumer settings. Old bridge/marker GUIDs and serialized references remain compatible. See [integrated setup and migration](Documentation~/IntegratedSetup.md), [bootstrap ownership](Documentation~/BootstrapOwnership.md) and [Commandments Editor API](Documentation~/CommandmentsEditorAPI.md).

Supported Editor integrations use CommandmentsIntegration 1.1, IForgeSetupProvider contract 1 and the shared ForgeEditorTheme. Runtime APIs have no documentation dependency. Optional audio, settings, pooling and scene-loading contracts remain in their existing usage guides.

## Development and installation

The UPM package lives at this repository root. Use the [current Commandments catalogue](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/GeurtsTechniques/GeurtsBrickCatalogue.json) to select the current compatible God release and its immutable commit URL. Unity resolves declared Input System, uGUI/TMP and built-in module dependencies; licensed tools remain separate.

God is reusable across Unity projects. Installation and updates use the shared catalogue's published immutable source, then resolve package paths and settings from the active project. No particular game, developer checkout or local validation server is required. Each project supplies compatible, separately licensed Odin Inspector and Quantum Console; project settings, generated bootstrap assets and Library caches remain local to that project.

Develop and publish in this owning repository. Validate immutable Git candidates in disposable projects; users update consumers manually. Read the consuming project's exact documentation entry and manifest-selected techniques before changes. Preserve historical evidence as historical evidence. See CHANGELOG.md for release history and IntegratedSetup.md for current evidence and limitations.

God keeps the current activity and loading bar pinned above dashboard scrolling. Measured percentages track verified packages, completed package checks, or received download bytes. The bar fills to the same fraction; stages without a known total use a moving indicator. Details and recent results stay collapsed by default. Commandments also keeps its progress visible above its own scroll area.


## Minimum Unity version in 0.39.3

Unity **6000.6.3f1 is the minimum**, with newer Editors accepted. Record the exact Editor and dependency graph actually tested; version eligibility alone does not certify untested Unity releases or native services. BigBang compares complete numeric Editor versions and selects God releases against the current Editor, retaining each selected release's stricter minimum for dispatch and reload checks. Release evidence accepts the minimum or newer tested Editors.

## Historical Editor spacing in 0.39.2

Toolkit surfaces use the canonical spacious rhythm by default: 12-point content insets, 8-point row gaps and 16-point section gaps. At widths below 540 Editor points, labelled text/object/popup fields stack vertically. Existing forge-spacious roots remain supported. Forge-owned Odin fields receive supported PropertySpace presentation without changing serialized values or vendor drawers. Shared inspector Help, section summaries and callouts reserve wrapped text height and bounded icons. Existing windows retain their arrangement. See [Editor layout](Documentation~/EditorLayout.md) and the matching validation receipt.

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
  "packageVersion": "0.48.18"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->

Capability validation rejects incomplete fields, duplicate feature/action links and unsafe source declarations. `ForgeProjectReport.ValidateDeclaredOperations` compares a validated release declaration with `ForgeOperations.Discover(ownerPackageId)` without invoking inspection/execution. Missing/extra actions or changed confirmation flags fail. The package's `EveryInstalledDeclarationMatchesRealOwnerOperations` Editor test checks all installed Forge owners, including independent packages with no actions. Run it with the current catalogue owners in an isolated Git-resolved fixture before publication; this does not prove runtime or native readiness.

Use [practical game integration](Documentation~/GameIntegration.md) for setup, use, failure handling and cleanup.

Private Multiplayer dependency declarations use the existing saved Git credential path at the exact selected commit when public metadata returns 403/404. Other metadata failures and cancellation stop resolution before review or installation.

## AI background package updates

A current explicit AI update request can use [BrickUpdateIntegration](Documentation~/BackgroundUpdates.md) to update selected or all installed Forge packages without a foreground confirmation dialog. The shared planner, dependency/source guards and reload-safe native queue remain authoritative. Started means accepted, not completed; read operation status and check compilation separately. Managed Commandments content keeps its separate confirmation.
