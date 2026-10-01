# God 0.29.0 Commandments validation

Validated with Windows Unity **6000.6.3f1**, licensed Odin Inspector **4.0.2.4** and Quantum Console **2.6.7**, in disposable projects outside the live Unity project. Packages were installed from pushed exact Git commits through native Unity Package Manager.

| Scenario | Result |
|---|---|
| Fresh God without Companion | 482 passed, no failures; the initial suite skipped seven environment/opt-in cases. |
| Final God + passive adapter + BigBang | 580 passed, no failures, six skips: 487 God tests, three adapter tests and 90 BigBang tests passed. |
| Adapter without God or licensed libraries | Three passed, no failures or skips, no compiler warnings. |
| God 0.28.1 / Companion 0.14.1 to new God first | Native UPM update, intermediate compile and both owner guards passed; the final adapter delegates to God. |
| Same baseline to adapter first | Native UPM update and old God initialization/package-operation availability passed before upgrading God. |
| Actual Commandments 0.41.0 Git archive | Acquired a pushed exact candidate, validated schema 3, applied to a disposable project and compared all three AI routes byte for byte with that archive's templates. |
| Embedded Commandments view | Real rendered 1000 × 760 and 560 × 760 views retained versions, status, checks and confirmed-update controls; opening/resizing invoked no network transport. |

The final suite used God `048402879d1a1c86db28e7eb71463d51fd0e7115`, adapter `e0eebffad744485db8adf4e5e7a1ed6e49a013ba`, BigBang `692f486` and the Commandments candidate `1879feeb199f35bb9cbd082ac68bbe63c1c9fa31`. Subsequent release commits add publication documentation and exact catalogue pins; immutable release sources are recorded in each owning release.

Migration fixtures preserved the original Companion window metadata, module preference, schema-3 successful-commit key and saved God consent bytes. Sentinels represented all managed AI routes, unlisted files, the old documentation folder, AGENTS.md and game design. Package updates changed none of them and acquired no content. Menu registrations had no duplicates. The adapter-first regression explicitly initializes the older God's bridge and confirms its package updater is not blocked.

Transferred regressions cover cancellation before network work, closed JSON/path validation, candidate failures before replacement, partial failure reporting, exact four-target replacement, saved-consent cancellation and operation guards, separate guide/Git Ignore boundaries, project-specific preferences and offline restoration. The versioned guide technique accepts 1.1.0 and ownership-only 1.1.1 while requiring matching manifest metadata and the unchanged 1.1.0 payload.

Six existing cases were not executed: two symbolic-link privilege cases, three untitled-scene cases needing a dedicated fixture, and the separate play/bootstrap acceptance case. This release changes no scenes, bootstrap behavior, Angels implementation or Diagnostics/logging contracts. Runtime code changes only the reported God package version. First-party compilation was clean; existing third-party Quantum Console obsolete-API warnings remain outside this change.

Rendered acceptance covers the current dark host at normal and narrow sizes. Light-host skin, physical keyboard navigation and alternate display scaling were not exercised; no broader visual/device certification is claimed. No live Editor, consumer manifest, installed package, project-local documentation or `Docs/GameDesign` was changed.
