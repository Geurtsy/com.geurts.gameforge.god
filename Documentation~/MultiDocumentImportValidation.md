# Multiple game design imports — 0.16.0 validation

Validated on Windows with Unity 6000.3.24f1, Odin Inspector 4.0.2.4, Quantum Console 2.6.7, Input System 1.20.0 and Test Framework 1.6.0. Existing licensed dependencies were reused in an isolated Unity project. This is an Editor-only change; no player build is required or claimed.

## Behavior and preservation

- 105 focused EditMode tests passed; no failures. Two pre-existing symbolic-link tests were skipped because Windows could not create their fixtures (privilege error 1314).
- Covers multiple imports, explicit initial primary, retaining primary on further imports, choosing another primary, restoring missing supporting files, repairing missing/hidden primary selection, batch conflicts before writes, repeated imports, UTF-8/UTF-16 byte preservation, invalid and ambiguous routing, existing setup status, read-only opening and activity/optional-documentation regressions.
- The real Build Forge window was rendered at 1000 × 760 and 580 × 620. Native button input imported two documents, added another batch, and selected a different primary. Long paths wrapped; missing supporting files stayed visible with repair text and unavailable actions. Reopening retained registration.
- Pending-file restoration used only the owned queue field; a real script reload during a pending import was not simulated. Opening/queuing did not write project content. Native OS file-picker and Explorer drag gestures were not automated; the queue and import controls were exercised.
- Dark skin at 100% scaling was inspected. A dock request produced a floating window in this isolated layout, so actual docked, light-skin and high-DPI rendering remain unverified.
- Generic documentation 0.25.0 passed 58 package checks and 220 automation tests, including preservation of the imported-document section during manifest maintenance in every supported encoding.
- The 32 recorded live scene/package/settings files retained their hashes. Validation used synthetic game documents, did not control the user's running editors, and did not install the release into the live project.

## Repeatable checks

Run the package's `BuildForgeGameDesignTests`, `BuildForgeStatusTests`, `BuildForgeWindowTests`, `BuildForgeTests`, `ForgeActivityStatusTests` and `OptionalDocumentationTests` as EditMode tests in a licensed Unity 6000.3 project with God listed in `testables`. Existing unrelated UI Foundations source reported an obsolete InstanceIDToObject warning; no new compiler errors were introduced.

Local evidence was retained in the integration checkout under `.local/bf/Evidence/`: `MultiGddFinalTests.xml`, `MultiGddVisualEvidence.txt`, `MultiGddQueueNormal.png`, `MultiGddNarrowDocuments.png`, `MultiGddMissingSupporting.png`, `MultiGddDocsFull.json` and `MultiGddLiveBaseline.json`. The validation harness and synthetic projects are not shipped in God.
