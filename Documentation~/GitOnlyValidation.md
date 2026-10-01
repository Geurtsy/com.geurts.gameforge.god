# Git-only brick delivery validation

## God 0.24.0 optional pool participants

Unity 6000.6.3f1 resolved God `c379785cc90797eb52c638d45f9cc8041644ef5b`, Object Pooling 0.4.0 `7114c0725e6361ef7e8c6dc0519167dc8f512bfc` and Audio 0.5.0 `a67c0caae9ea4c69655a7a64611c8ac10c3f1bcd` from Git. The combined background Editor/Play suite passed 98 tests with zero failures/skips, including neutral-only pool participants, legacy interfaces, setup and prefab migration, Audio native VCA checks and carried-forward God layout regressions. The child-component FMOD ownership probe passed 121 checks in Editor Play and a Windows x64 IL2CPP High-stripping player; the build succeeded with zero errors and 601 warnings. Atomic UPM migration passed exact Git/version readback and retained open scene state and brick settings.

God exposes the shared lifecycle/completion contracts without referencing Audio, Object Pooling or FMOD. The current upstream 0.23.0 layout work is retained. Later edits to these tested candidates are documentation only. Evidence is retained at `.local/AudioPooling/Evidence` in the integration workspace. These automated API and ownership checks do not certify new rendered Audio UI, desktop input, listening or device handling.

## Historical God 0.20.0 delivery checks

God 0.20.0 was validated on Windows with Unity 6000.3.24f1, Odin Inspector 4.0.2.4, Quantum Console 2.6.7, Input System 1.20.0 and Unity Test Framework 1.6.0.

The isolated Editor regression run resolved God directly from Git candidate commit `075a8401e7f6ab5895fc96098d0bce34d0a829d8`: **306 passed, 0 failed, 6 fixture-dependent skips**. The guards reject local/embedded/registry installations, local archives, moving install targets and a 0.17.1 target over installed 0.18.0, including stale Available state. Existing catalogue, queue/reload, automatic-opening, dependency, settings and rendered card checks passed. Subsequent edits document this evidence and clarify installation instructions; they do not change tested production code.

The source retains Audio's `ForgeAudioContracts` and JSON settings save, integrates the unchanged neutral Settings contract files from `deeed47c67503b735ccbfba62765406eedf19cdc`, and retains Pooling's neutral contracts and public scoped event subscription from `4c57791`. These additions create no mandatory optional-brick dependency. This record does not certify the separately preserved Settings, UI, Object Pooling or Scene Loading implementation candidates.

Raw evidence is kept in the integration workspace at `.local/GitOnlyValidation/Evidence/EditorTests.xml` and `EditorTests.log`. The normal/high scaling and complete light/dark visual matrix are unverified; no interactive desktop testing was performed. This package-operation and contract change does not assert new Windows player validation.

## God 0.27.0 grouped installation acceptance

The existing queue's reusable BeginTogether extension passed source/input rejection tests and a fresh real Unity 6000.6.3f1 AddAndRemove migration at `e24ecba170d0d502458ab05db03754a3b968c763`. Core Audio 0.5.0 was replaced with 0.6.0 and optional FMOD 0.1.0 in one Git dependency transaction. Exact package revisions, compiled optional types and all original authored asset/settings bytes and references were verified; the process exited 0. The ordinary Begin queue also completed Audio's explicit optional integration action and preserved Unity selection. Final absent/present suites passed 27/51 tests with existing LocalPackageUpdateTests included, zero failures/skips. Evidence lives in the marked `.local/AudioBackends/ValidationMigration3` and `ValidationInstall` fixtures. UPM success, subsequent import/compilation and native visual acceptance remain distinct. No Audio backend logic or second installer was added to God.
