# Shared Editor authoring presentation — 0.32.0

God 0.32.0 provides this shared Editor API. It addresses Commandments Appearance 0.1.0 and reuses the canonical `ForgeEditorTheme`. It does not certify remaining owner surfaces or the full native appearance matrix. See [exact evidence](AuthoringValidationEvidence.json) and the acceptance boundary below. Users install published updates manually.

## Owned rule results

`ForgeAuthoringFinding` carries a hierarchical section path, field context, corrective message and Information/Warning/Error severity. `ForgeAuthoringObjectResult` freezes one object's name/context, checked state and findings. Return Checked only after running the relevant shared authoring rules for that object. Return Not checked or Unavailable when the scope was not evaluated; an empty evaluator result stays Not checked. Backend/device validation is separate from authoring rules and must not be implied by a clean authoring result.

`ForgeAuthoringValidation` evaluates lazily before summaries or fields are drawn and caches the complete owner rule results regardless of expansion. `Summary("Configuration")` includes that section and descendants, excluding similarly named sibling paths. It exposes the highest severity, finding count, checked scope and missing evidence. Partial multi-object evidence cannot become clean; object names include instance identity when using `ForgeAuthoringObjectResult.Checked`.

The cache invalidates after Undo/Redo, selection, project and Unity object changes and disposes before assembly reload. Owners must also call `Invalidate()` after relevant in-memory settings/draft changes, external context changes or their supported authoring operations. Dispose with the owning inspector/window. This is a presentation cache, not a project scanner or a replacement for shared validation rules. Avoid expensive full-project work in a rule unless its actual scope requires it.

Ordinary rule failures return findings without logging or changing data. An unexpected evaluator exception becomes Unavailable and goes through ForgeLog once for that evaluation; repeated redraw does not repeat the exception. The established logging/capture route is preserved.

## Odin and Toolkit integration

`ForgeThemedEditor.EvaluateAuthoring()` is the protected owner hook. Implement it for every selected object using the same rule functions as public authoring operations and focused checks. The base draws the selection evidence summary and binds the cached results around Odin drawing, while preserving Odin serialization and Undo. Inspectors without a rule hook explicitly report Not checked.

`ForgeSection("Configuration")` provides a labelled, boxed, collapsible Odin group with severity text and a distinct icon in its visible header. Distinct child paths such as `BoxGroup("Configuration/Values", false)` retain ordinary Odin grouping; never combine two different group types at the same path. Expansion uses Odin's persistent Editor property context, never asset fields. The owner supplies findings whose section paths match its groups.

For an existing window's property tree, draw it inside `ForgeAuthoringPresentation.Scope(cache, ownedTheme)` and the theme's normal scope. `Header(title, cache, section)` produces the same text/icon summary for a collapsed section or a clearly associated inactive-tab summary. `DrawFindings` shows actionable owner/field messages when expanded. `Callout` creates a native Toolkit severity notice using shared styling and icons. Toolkit owners remain responsible for refreshing their summaries and inline messages when invalidated, preserving host navigation and disposing callbacks/resources.

God's bootstrap and console bridge adopt these groups and `GodAuthoringRules`. Console configuration is shared with the explicit saved-project health check; routine inline evaluation never opens a scene, fixes a vendor option or starts a service. Existing values and GUIDs remain unchanged.

`ForgeAuthoringSection` supplies the native Toolkit equivalent: add controls to `Controls`, attach its boxed `Root` foldout under the already-themed Forge subtree, and give it a stable Editor `viewDataKey` when appropriate. The header and findings update from cached shared rules even while collapsed; refresh preserves owned controls, values and expansion. Its panel subscriptions and scheduled refresh are removed on detach/disposal. Dispose the section before its owning validation cache. Inactive-tab summary navigation remains the window owner's responsibility. `ForgeAuthoringFinding.FromIssue` adapts the existing public `ForgeAuthoringIssue` severity and corrective action without recreating Settings/UI domain rules.

## Validation and acceptance boundary

Final candidate `6e65f2902d72d5f820c66ac8c8986d56ad49f9ad` compiled and passed every native-discovered God case: 506 selected, 504 passed, 0 failed, 2 Windows symlink cases unavailable (privilege 1314). This includes all eleven new foundation regressions, actual Odin groups and an attached Toolkit panel, closed-header refresh/control preservation, cache/exception/Undo/selection/mixed-evidence behavior, saved-project console health and fallback-loading applicability. The previously omitted both-reloads-disabled lifecycle case is present in this final complete run. Exact Commandments 0.44.2 archive acquisition passed at `9ed66063617ce996074c5cc127e83419f14a63cb`.

Three dependent Editor suites passed 259/0/1 against `a3dffa6`, the preceding production foundation. The final delta makes presentation attributes Editor-only and removes an unconditional bootstrap Required attribute to align applicability, with one covered regression. Published Diagnostics 0.8.0, Object Pooling 0.5.0 and Scene Loading 0.5.0 exact revisions remained fixed in the fixture.

Final Windows Mono Low and IL2CPP High builds succeeded with 0 errors and respectively 1 incremental/16 reported warnings. Both players passed 34/34 startup, public API, content replacement, pooling, console and service restart/cleanup checks and exited 0. Exact checks, packages and changed application code hashes are in the evidence JSON; Unity's generic launcher hash does not establish application identity.

All earlier failed attempts remain outside this source package in the isolated evidence folder. The broad runner's late expected-log matcher interaction was handled by ordering affected exception/startup cases first, retaining original expectations and every discovered case. Toolkit scheduling uses a bounded native-time wait. No vendor/cache patch or source assertion bypass was used.

Full appearance acceptance remains unverified: actual normal/narrow, floating/docked, light/dark, normal/high-scale layouts; keyboard focus; long findings; enabled/disabled/busy/failure controls. Human path: inspect a bootstrap with fallback loading both off/on and a bridge with deliberately missing/misconfigured console/input references; collapse/reopen each group, correct with serialized editing, Undo/Redo, switch multi-object selection, and verify text/icons, scrolling/focus and preserved values across that matrix. Owner Toolkit windows additionally need inactive-tab summaries and reachable cancellation/failure controls. Background native checks do not establish physical input or complete rendered acceptance.

Remaining God tools and other brick adoption remain separate programme phases. Inspectors without owner rules correctly show Not checked. BigBang retains its independent dependency exemption. This release supplies scoped validated shared behavior; it does not certify whole-framework appearance or vendor FMOD lifetime compliance.
