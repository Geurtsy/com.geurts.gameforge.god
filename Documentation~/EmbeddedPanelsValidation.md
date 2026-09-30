# Embedded brick panels - God 0.26.0

Validated in isolated Git-backed projects with Unity 6000.6.3f1 and the separately licensed Odin Inspector and Quantum Console. The all-brick fixture additionally includes licensed FMOD Unity for the current Audio release. The live consumer and its running Editor were not changed.

- Core God and Documentation suite: 491 passed, no failures; six existing checks require special bootstrap/untitled-scene/reparse fixtures and were skipped.
- Independent Documentation 0.13.0 without God: 154 passed.
- Focused installed-panel/menu/checklist/module suite in the all-brick fixture: 30 passed. Real rendering assertions reject a blank panel body, alongside provider discovery, installed identity, fixed Back, scrolling and deferred-navigation cleanup.
- Actual graphics-enabled Editor captures cover all nine installed primary panels at 1000 x 760 and 560 x 760 points: God/Build Forge, Documentation, Diagnostics, Settings, Scene Loading, Save and Load, Audio, UI Foundations and Object Pooling. The host was dark at 1x scaling. Documentation's update action rectangle is absent; the dashboard is hidden while a brick is selected.
- A standalone window remains independent when its separate embedded view is closed. Back restores the dashboard; view cleanup does not change brick enabled state or stop shared engines.
- Canonical God/independent Documentation theme parity passed; documentation source validation and 234 automation checks passed.

Light host skin, high display scaling, manual hover/focus acceptance and live engine interaction were not tested. Existing package-specific runtime, content-authoring and listening acceptance gates remain unchanged. Background Editor captures are rendered evidence, not manual desktop testing.

The host initializes Odin's target editors with its native wrapper once, then draws those same editors in the owned viewport. This preserves the existing property tree and custom DrawEditors implementation while avoiding native window clipping. Scrolling belongs to the owned viewport; its repaint and initialization schedules stop on disposal.

Publish through owning package repositories and the authoritative catalogue. Users update installed packages and documentation manually; this release does not change the consuming project manifest or installed documentation.
