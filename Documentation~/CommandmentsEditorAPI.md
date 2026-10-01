# Commandments Editor API 1.0.0

God 0.29.0 owns `Geurts.GameForge.God.Editor.CommandmentsIntegration` in `Geurts.GameForge.God.Editor`. Keep callers in Editor-only assemblies. God has no Companion dependency and runtime assemblies have no Commandments dependency.

Normal use needs no code: God's Commandments view exposes local reading, module control, versions, status and explicit actions. This API is for integrations, including future Angels work, custom Editor tools and optional post-install BigBang capabilities.

| Interface | Behavior |
|---|---|
| `ApiVersion`, `OwnerPackageId` | Supported API and owner identities. |
| `ModuleEnabled`, `SetModuleEnabled(bool)` | Existing project preference; enabling starts no work. |
| `StatusMessage`, `InstalledVersion`, `AvailableVersion`, `Availability`, `Failed`, `Progress`, `IsBusy` | Last observed shared state; reading it starts no check. Progress may be unknown. |
| `ActionUnavailableReason`, `ModuleToggleUnavailableReason` | Visible reasons for guards, dependencies and legacy-owner transition. |
| `Changed` | Shared notification; unsubscribe when the caller closes. |
| `CheckForUpdatesAsync()` | Explicit metadata check through the shared service, no content installation. |
| `UpdateCommandments()` / `UpdateDocumentation()` | Same manual action with one cancel-default four-target confirmation before networking. |
| `UpdateCommandmentsAutomaticallyAsync(Func<bool>)` | Reserved for God's saved schema-3, deliberate-opening workflow. A true callback alone is not new user consent. |
| `RegisterOperationGuard(Func<string>)` | Return a blocking reason or null; dispose the returned registration when the host ends. |
| `OpenWindow()` / `CreateEmbeddedWindow(Action<string>)` | Standalone or independent hidden view; opening is offline. The embedding host must destroy its owned view and preserve existing windows. |
| `LocalEntryPath`, `ReadLocalDocument(string)` | Offline bounded local reading only inside `GeurtsGameForgeCommandments`; no game-design discovery. |

`CommandmentsSetupIntegration` exposes `IsBusy`, `LoadGitIgnore(projectRoot)`, `LoadCodexGuide(projectRoot)`, `IsCodexGuideInstalled(projectRoot, target)`, `IsGitIgnoreInstalled(projectRoot)`, `InstallGitIgnore(projectRoot)` and `InstallCodexGuide(projectRoot, target)`. These retain separate confirmations and their exact setup boundaries. They are not part of content acquisition.

BigBang keeps its independent assembly and supported menu handoff. Do not add God to BigBang's package/assembly dependencies. Optional future discovery may use `Type.GetType("Geurts.GameForge.God.Editor.CommandmentsIntegration, Geurts.GameForge.God.Editor")` after verification, handle absence/version mismatch visibly, and call only these public surfaces. Angels implementation is outside this release.

For existing Companion callers, retain adapter 0.15.0 while changing assembly references and namespace imports, then remove it through UPM. Never auto-rewrite custom code, AGENTS.md, legacy content or project design. See [migration](CommandmentsMigration.md).
