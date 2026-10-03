# Shared Editor authoring presentation — 0.32.0 candidate

This API is being validated on the `compliance-editor-findings` source branch. It is **not a published God API** until its owner release and catalogue reference are verified. It addresses Commandments Appearance 0.1.0 and reuses the canonical `ForgeEditorTheme`; it does not certify remaining owner surfaces or native appearance environments.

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

## Acceptance boundary

Native compilation and the initial nine cache/Odin/Undo/theme checks passed against candidate `cf039a42772129e94731d30d8a992caa99bae3b4`. Expanded Toolkit and saved-health regressions remain pending. Full appearance acceptance requires the actual normal/narrow, floating/docked, light/dark, normal/high-scale matrix, keyboard focus, long findings and busy/failure controls. Background checks do not establish physical input or complete rendered UI acceptance. Other brick adoption remains a separate phase of the compliance plan; BigBang retains its independent dependency exemption.
