# God Editor adoption — 0.33.0

God 0.33.0 corrects demonstrated shared presentation and tool-surface gaps against Commandments 0.44.4 (`1169af89c27ff92745f257d2d074c8795a9218f5`). Appearance remains draft 0.1.0. This package release establishes the scope below; it does not certify the entire framework or complete rendered appearance matrix. Users install published updates manually.

## Behavior and scope

Nested Odin sections resolve their actual parent section through the native property hierarchy. A nested `Transition` group under `Presentation` matches `Presentation/Transition` findings. Sibling objects and collection members retain their owning context; qualified child paths do not repeat the parent. Value-field attributes do not create extra logical sections. Asset fields, GUIDs, identifiers and public contracts remain preserved.

`ForgeSettingsValidationRegistry.Register<T>` accepts an owner's read-only Editor rules for the exact settings type and returns a disposable registration. Retain the lease for the owner's Editor lifetime and dispose it on teardown/assembly reload. A replaced lease cannot remove a newer provider. The dashboard caches results before opening catalogue/details cards, binds that same cache around its Odin settings tree, invalidates after edits/provider changes, and disposes replaced owners and trees. Other clients must invalidate their own caches on registry changes where applicable. Missing rules show **Not checked**; missing settings/results show **Unavailable**. God never calls a potentially mutating runtime `Validate()` merely to display findings. Ordinary authoring checks neither save nor log. Deliberate settings edits retain their existing Save behavior.

Build Forge's six boxed collapsible headers retain read-only completion state, with distinct text/icons for checked completion, setup needed and pending verification. Collapsing preserves ticks, controls and project content. Metadata, Commandments and licensed-tool views gain collapsible content and evidence/severity headers. Setup/content outcomes, critical actions and draft cancellation remain reachable outside the relevant folded content. Metadata/content version matches do not certify authoring or local integrity. God tool requirements are labelled as God's requirements; BigBang dependency exemption is preserved.

Tracked-tool drafts reuse `AssetDependency.Create` admission rules and the actual tracked list, cached independently of expansion. Invalid drafts explain corrections before Save, without purchase/import/saving or routine Console output. Native modal utilities use the canonical initial size while retaining visible exact replacement warnings, separate action buttons, Cancel focus, and Enter/Escape declining. Required consent stays expanded.

## Exact validation

Final tested candidate: `0a6438092bb11561319097ce9f8cb468ab0c70e3`. Native TestRunnerApi discovery found **510** current God cases. Every discovered case was selected: **508 passed, 0 failed, 2 unavailable** Windows symlink fixtures (privilege 1314). Discovery ran at preceding `a5827a5`; the final delta changes no test identities and extends collection assertions plus folded-guidance presentation. Exact Commandments 0.44.4 acquisition passed. Earlier focused `ae55f92` passed 16/16 and remains retained.

Coverage includes native nested objects/collections/qualified paths, registry absence/replacement/disposal, folded-dashboard cache replacement, read-only tool drafts, Odin/Toolkit/Undo lifecycle, setup header state, offline reader, native exact-target consent/focus and existing lifecycle/package/bootstrap/cooperation suites. Original assertions and every discovered case were retained. The previously documented expected-log runner interaction uses the existing exception/startup-first order without vendor/cache patches.

Final Windows Mono Low and IL2CPP High builds succeeded with 0 errors and respectively 13/16 reported warnings. Each background player passed **34/34** actual startup, public API, scene replacement, optional services, console, pool and restart/cleanup checks, exiting **0**. Both report God 0.33.0, Diagnostics 0.8.0, Pooling 0.6.0 and Scene Loading 0.5.0. The only Runtime delta from God 0.32.0 is the displayed package version; algorithms remain unchanged. Exact checks, pins and application-code hashes are in [the evidence record](EditorAdoptionValidationEvidence.json). Generic Unity launcher hashes do not establish application identity.

Raw evidence and prior attempts remain in the marked programme-owned fixture. A rejected combined fixture-edit/launch command was split into guarded preparation and a separate background launch; no rejected action executed. No live consumer, installed package, open Editor, dirty scene or user setting was modified.

## Remaining acceptance

Full normal/narrow, floating/docked, light/dark, normal/high-scale rendered layout, long-label/finding wrapping, scrolling, keyboard focus and physical device acceptance remain unverified. Human path: open each God tool, collapse/reopen content, use invalid tracked-tool/settings values, correct and Undo, replace providers, and verify closed headers and reachable status/Cancel controls. Inspect native modal targets with Cancel, Enter and deliberate acceptance using a disposable project. Repeat across the supported matrix while preserving values and other Unity/vendor styles.

Remaining bricks must adopt their own shared rules; absent registration is not compliance success. BigBang remains dependency-exempt. FMOD lifetime compatibility, other owners and final integrated acceptance remain separate programme work.
