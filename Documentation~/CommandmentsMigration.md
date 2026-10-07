# Commandments ownership migration

God 0.29.0 takes ownership of the Commandments Editor service. The authoritative content remains in `Geurtsy/GeurtsGameForge_Commandments` and remains readable with ordinary Markdown tools without God.

## Source map

Implementation starts from Commandments `f4b8e99cffc6116d25b74724cf9659e3cfb2b118` (0.40.1), Companion `cf07fdffb63e61b5c151b2e42745e179f1bf7c8c` (0.14.1), God `0aade4123361066dec8b0438af453354963462a0` (0.28.1), and BigBang `9bb6b7ed718ae9febd6cf1c28f1f6d35bfefca7c` (0.2.2). Their remotes use the renamed Commandments identities. The required installed entry and manifest were read separately at version 0.36.4; that consumer snapshot is not modified. This requested ownership change supersedes the earlier independent-Companion architecture.

| Existing surface | God-owned destination or transition |
|---|---|
| Companion controller, transport, archive/contract validation, installer, status models | `Editor/Commandments/`, inside God's existing Editor assembly; one controller and acquisition pipeline. |
| `DocumentationIntegration`, canonical `CommandmentsIntegration`, `BuildForgeIntegration` | Supported God Editor APIs; optional Companion adapter retains the original public namespaces and assembly for existing callers. |
| Companion dashboard and confirmation windows | God Commandments view and the same cancel-default confirmation; shared `ForgeEditorTheme`. |
| Companion package self-updater and vendor-import controller | Retired; God's existing package and dependency management remain the only owners. |
| Codex guide and approved Git ignore helpers | God Editor helpers, retaining their separate confirmations and exact write boundaries. Folder, attributes, game-design and scene setup remain their existing God operations. |
| Companion package-manager extension, menus and status commands | No registrations in the compatibility adapter. God supplies the supported view and retained aliases only when an old implementation is absent. |
| God bridge, content card, embedded views, opening updates and setup callers | Route to God's service directly, independent of Companion installation. |
| Editor preference module key and schema-3 successful-commit key | Retain exact keys and project scoping. No automatic preference reset or deletion. |
| God `commandments_schema_3` saved consent | Retain exact token and deliberate-menu-opening restriction; schema-2 consent remains insufficient. |
| Schema-3 content contract and three AI route templates | Same source, destination, mappings, destructive targets and consent. Ownership prose changes; no expanded mutation authority. |
| Catalogue | God is the normal Commandments owner; Companion is an existing-installation compatibility adapter, excluded from fresh bulk installation. |
| Angels / BigBang | Document and test the public Editor API; BigBang handoff points to God. No Angels implementation or runtime documentation contracts. |

## Existing installations

Update God to 0.29.0 or newer and the installed Companion to adapter 0.15.0 or newer through their immutable Git releases. Either package may be updated first: an adapter with older God reports the missing supported owner, and new God with an older Companion blocks competing content operations until transition is complete. Package updates alone never acquire or replace Commandments or AI routes.

The adapter retains package ID `com.geurts.gameforge.documentation`, assembly `Geurts.GameForge.Documentation.Editor`, public integration names and the legacy window script identity. It has no updater, network transport, automatic work or menu registrations. It forwards calls to God and can be removed through Unity Package Manager when no project Editor assembly references it. Migrate code references to `Geurts.GameForge.God.Editor.CommandmentsIntegration` and God's Editor assembly first. Do not remove an assembly still referenced by custom Editor code.

God's implementation uses its own namespace and new implementation script GUIDs so even an older installed Companion cannot collide with its types or imported assets. Existing God metadata and the adapter's retained public assembly/window metadata keep their original GUIDs. No scene, prefab or user asset migration is required.

The first manual content update still shows the exact four-target confirmation. Local edits in `GeurtsGameForgeCommandments/` or its three managed AI routes must be preserved manually before approving replacement. `GeurtsGameForgeDocumentation/`, `AGENTS.md`, `Docs/GameDesign/` and every unlisted path are outside that action. Reinstall a user-selected Codex guide separately only when its existing route needs changing; package migration never overwrites it.

## Fresh setup

Install the licensed prerequisites and God, directly or through BigBang. Open God's Commandments view, check explicitly if desired, and select **Update Geurts Game Forge Commandments**. Accepting its cancel-default confirmation acquires one exact authoritative commit and replaces only the documented four targets. Companion is not required. Opening/restoring views remains offline; package installation is not content installation.

## Validation scope

Validate God alone, God plus the adapter, both update orders from Companion 0.14.1, preserved preferences/consent, single menu and updater ownership, public API forwarding, cancelled/failed/successful content acquisition, exact route bytes and unrelated-content preservation in isolated fixtures. Keep runtime assemblies, Angels, scenes and Diagnostics/logging implementation unchanged. Record final release evidence separately after these checks complete.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.god",
  "packageVersion": "0.35.0",
  "dependencies": {
    "com.unity.inputsystem": "1.20.0",
    "com.unity.ugui": "2.6.0",
    "com.unity.modules.jsonserialize": "1.0.0",
    "com.unity.modules.unitywebrequest": "1.0.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
