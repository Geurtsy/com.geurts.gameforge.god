# Git-only brick delivery validation

God 0.20.0 was validated on Windows with Unity 6000.3.24f1, Odin Inspector 4.0.2.4, Quantum Console 2.6.7, Input System 1.20.0 and Unity Test Framework 1.6.0.

The isolated Editor regression run resolved God directly from Git candidate commit `075a8401e7f6ab5895fc96098d0bce34d0a829d8`: **306 passed, 0 failed, 6 fixture-dependent skips**. The guards reject local/embedded/registry installations, local archives, moving install targets and a 0.17.1 target over installed 0.18.0, including stale Available state. Existing catalogue, queue/reload, automatic-opening, dependency, settings and rendered card checks passed. Subsequent edits document this evidence and clarify installation instructions; they do not change tested production code.

The source retains Audio's `ForgeAudioContracts` and JSON settings save, integrates the unchanged neutral Settings contract files from `deeed47c67503b735ccbfba62765406eedf19cdc`, and retains Pooling's neutral contracts and public scoped event subscription from `4c57791`. These additions create no mandatory optional-brick dependency. This record does not certify the separately preserved Settings, UI, Object Pooling or Scene Loading implementation candidates.

Raw evidence is kept in the integration workspace at `.local/GitOnlyValidation/Evidence/EditorTests.xml` and `EditorTests.log`. The normal/high scaling and complete light/dark visual matrix are unverified; no interactive desktop testing was performed. This package-operation and contract change does not assert new Windows player validation.
