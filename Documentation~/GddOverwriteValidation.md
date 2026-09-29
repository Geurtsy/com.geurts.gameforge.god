# Confirmed game design overwrite — God 0.17.0

Validated on Windows with Unity 6000.3.24f1, Odin Inspector 4.0.2.4, Quantum Console 2.6.7, Input System 1.20.0 and Test Framework 1.6.0. Existing licensed dependencies were reused in an isolated project. No runtime behavior changed; no player build is claimed.

- 87 focused EditMode tests passed, zero failed. Two existing symbolic-link tests were skipped because Windows could not create their fixtures (privilege error 1314).
- Covered confirmed overwrite, exact source-byte preservation, unchanged manifest/primary, identical-content reuse, write-free cancellation of a mixed new/existing batch, ambiguous selections, source/destination/manifest drift during consent, newly appearing destinations, read-only changes and accurate partial-write failure reporting.
- Exercised the actual modal warning through native pointer/keyboard input. Cancel was initially focused. Cancel, Enter, Escape and closing the warning preserved existing content, created no new batch document and retained queued selections. A fresh warning appeared on every retry. Only the explicit Overwrite documents click allowed the selected overwrite and new-file import.
- Inspected the real warning at 620 × 450 and 540 × 360. The warning displayed the exact overwrite target and project root, explained loss of edits without backup or rollback, and kept both buttons visible. Main-window rendering and subsequent document status were checked at 1000 × 760 and 580 × 620.
- Dark skin at 100% scaling was available. Light skin, high-DPI and a genuinely docked main window remain unverified. Unity emitted focus-queue warnings during injected modal input; every consent and preservation assertion completed successfully. No new compiler errors were introduced.
- Documentation 0.26.0 passed its package validator and all 220 automation tests. The final catalogue pin was rechecked after publishing God.
- The live project's 32 recorded scene/package/settings files retained their hashes. No release was installed into the live project, and no user Editor process was stopped or restarted.

Repeat the package's BuildForgeGameDesignTests, BuildForgeStatusTests and BuildForgeWindowTests in a licensed Unity 6000.3 project with God enabled in testables. Local integration evidence is under `.local/bf/Evidence/`: `GddOverwriteFinalTests.xml`, `GddOverwriteVisualEvidence.txt`, `MultiGddOverwriteWarning0.png`, `MultiGddOverwriteWarningNarrow.png`, `GddOverwriteDocsFull.json` and `GddOverwriteLiveBaseline.json`. The synthetic projects and UI harness are not shipped in God.
