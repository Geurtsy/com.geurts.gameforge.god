# AI usability implementation plan

Status: implementation plan, not validation evidence. Approved scope: the five A choices in the AI usability review. Baseline: Commandments 0.46.0 at f03c79beeb2c5b3b9a95a285bd41b5c76a8cd590, 7 October 2026. The completed documentation reading-efficiency work is retained.

## Outcomes and acceptance criteria

1. **Portable, explicit Codex onboarding.** Angels offers an explicit project-root AGENTS.md action. The managed instruction block uses a project-relative Commandments route, survives moving the project, and preserves user-authored instructions. Inspection distinguishes missing documentation, missing routing, compatible routing, conflict and unsupported content. Cancellation, concurrent edits, linked paths and invalid encodings cause no replacement. Documentation Update retains its existing closed set of destinations and never installs this guide.
2. **Consistent supported operations.** God supplies additive Editor contracts for operation discovery, read-only inspection and explicit execution. Each installed owner advertises supported operation IDs and maps them to its existing services. Results distinguish success, cancellation, failure, partial completion, blocked and unavailable; include the owner, actual targets, detail and verification state. Unknown actions and unavailable providers are never reported as successful. Existing public APIs, Undo behavior, owner lifecycle and confirmations remain available.
3. **Precise findings and a unified report.** Shared findings gain stable owner-defined rule IDs, owning package, persistent object identity when available, asset/scene path, exact serialized property path, severity and remedy. Unresolved fields and unsaved objects explicitly retain unknown identity. An explicit read-only report aggregates installed owner inspections, local foundation readiness, declared capabilities and actual provider availability. A failing provider does not suppress other owners. Reading a report does not run deep health checks, scan game-design files, install packages or repair assets.
4. **Documentation release gate.** A reusable owner-repository check validates package identity/version/dependencies against release capability data and the current guide, required source/API examples and local links. Historical evidence is explicitly classified rather than rewritten as current evidence. CI runs the same gate. Supported examples compile in the isolated Unity fixture. Negative tests prove that stale versions, unsupported operations and broken claims fail the gate.
5. **Per-release capability declarations.** Every released Forge package carries a versioned machine-readable declaration of implemented and planned features, maturity, prerequisites, supported operations and validation scope. God combines declarations with the actual installed package version and discovered owner code. Declarations do not establish live readiness by themselves. Save and Load remains an informational starter; planned gameplay persistence is unavailable.

## Ownership and compatibility

God owns the shared Editor contracts, object targeting, operation dispatch and report composition. Angels owns guide installation and project maintenance. Diagnostics owns its console/capture operations and reports. Settings, Scene Loading, Audio, UI Foundations and Object Pooling own their domain checks and authoring actions. Save and Load advertises only its implemented starter behavior. Independent BigBang and the passive legacy adapter publish metadata without acquiring a dependency on God. Generic rules and the immutable release catalogue belong in the authoritative Commandments repository.

The implementation is additive. Existing method signatures and serialized fields are retained. Missing optional peers remain optional. Operations call the same owner services as existing Editor actions, recheck prerequisites at execution and retain required dialogs. No runtime connector, AI service or new vendor dependency is introduced. New programmatic surfaces are Editor-only.

## Work sequence

1. Fetch each owning repository; create short isolated worktrees from current main; record the release baseline. Prepare a separate Unity 6000.6.3f1 fixture from existing disposable validation assets and licensed integrations. Preserve the live consumer and unrelated worktrees.
2. Implement and test God's immutable operation/inspection/target contracts, provider discovery, safe failure aggregation, installed-version checks and JSON report. Extend existing authoring findings compatibly. Document the supported API with a compile-checked example.
3. Implement Angels' preserving portable guide renderer/installer and status inspection. Reuse atomic replacement, regular-path validation, source/target drift checks and cancel-default confirmation. Add regression tests for existing content, repeat installation, relocation, malformed blocks, missing sources, cancellation and drift.
4. Add owner adapters for the advertised inspection and authoring operations. Translate owner validation at its source to stable IDs and known property paths; retain unknown where a finding spans fields or lacks a persistent object. Add capability declarations to all packages, with honest prerequisites and planned-feature status. Correct current guide/version/dependency inconsistencies.
5. Add and integrate the documentation/capability release gate and its negative fixtures. Update Commandments' agent technique, generic automation contract/rules and manifest without changing the documentation updater's closed destination set or the completed 0.46 reading controls.
6. Commit and push candidate branches, resolve candidates through Git in the disposable fixture, compile the documented examples and run relevant Editor suites. Inspect JSON report output for owner isolation, partial/unknown states, exact targets and feature/provider mismatches. Run Commandments' full validator and automation suite. Record real evidence and remaining physical/UI/player limits.
7. Publish God first, then dependent packages; merge validated changes to main and push without force. Publish immutable release tags and release archives as applicable. Update the Commandments catalogue to verified immutable package commits and publish Commandments last. Re-fetch and verify every published identity/version/pin. Preserve unrelated upstream changes throughout.

## Planned release cohort

| Owner | Baseline | Intended release |
|---|---|---|
| God | 0.34.0 | 0.35.0 |
| Angels | 0.1.0 | 0.2.0 |
| Diagnostics | 0.10.0 | 0.11.0 |
| Object Pooling | 0.7.2 | 0.8.0 |
| Settings | 0.6.0 | 0.7.0 |
| Scene Loading | 0.6.1 | 0.7.0 |
| UI Foundations | 0.12.1 | 0.13.0 |
| Audio | 0.8.3 | 0.9.0 |
| Save and Load | 0.3.0 | 0.3.1 |
| BigBang | 0.5.0 | 0.5.1 |
| Passive compatibility adapter | 0.15.1 | 0.15.2 |
| Commandments | 0.46.0 | 0.47.0 |

Versions are checked again against upstream before publication. Adopting owners declare the new minimum God version. Existing immutable historical releases remain unchanged.

## Validation and delivery boundaries

Meaningful regression tests cover dispatch exceptions, duplicate providers, cancelled actions, partial completion, unresolved targets, exact serialized paths, malformed/mismatched declarations and starter capabilities. Guide tests use temporary directories and injected confirmation callbacks; they never write a user's real AGENTS.md. Integration tests exercise actual registered owners and compile supported examples with published candidate packages. Static validation checks XML summaries, package metadata, required dependency boundaries, source line endings and Windows path limits.

The live Unity project, installed package/cache content, manifest, lockfile, scenes, settings, local Commandments and Docs/GameDesign are outside the delivery target. Consumers update manually. No interactive desktop test is implied; any unperformed rendered UI, physical-input, vendor-device or player behavior is stated as unverified. The final delivery records tests, committed/main/pushed status, release pins and any concrete blocker.
