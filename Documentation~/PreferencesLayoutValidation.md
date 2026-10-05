# Diagnostics preferences layout validation

God **0.33.4** and Diagnostics **0.9.3** fix the repeated oversized status icons, overlapping wrapped headers and crowded preference labels. Diagnostics requires God **0.33.4** for the shared foldout helper. The redundant outer preferences card is removed; native Odin sections, validation, theme ownership, preference storage and runtime controls remain intact.

Windows Unity **6000.6.3f1**, licensed Odin **4.0.2.4** and Quantum Console **2.6.7** compiled immutable Git candidates in the marked isolated `C:/gf/dpref/p` fixture. Editor **92/92** passed (Diagnostics 74; God authoring/theme 18), exit 0. The header regression measures native wrapped text and following-control bounds at 480/1000 pixels with a synthetic 256px icon. The real Diagnostics window draws all five sections at both widths and checks preference row geometry and multiline inspection content. These geometry checks do not establish rendered pixel acceptance.

The API-driven God embedded probe **12/12** passed at 480/1000 pixels: independent property trees/caches, usable preference rows, visible real warning text/icon on an inactive tab, no automatic health run, pinned Back navigation, disposal, and preservation of the independent standalone window. The probe reacquires the current owner cache after normal startup service rebinding. All early attempts, exact tested commits and raw artifact hashes are recorded in [evidence](PreferencesLayoutValidationEvidence.json). Later documentation-only commits retain the tested production and test trees.

Both consumers stayed on their installed Git versions. Recorded manifests, locks, build settings and scene hashes remained unchanged. No live Unity installation, unrelated scene save, vendor edit, desktop focus or injected physical input occurred. Install the published God update before Diagnostics, using the authoritative catalogue.

Full rendered appearance, light/dark, DPI, docked/floating and physical input acceptance remain unverified. No new player/runtime acceptance is claimed for this Editor layout patch; older player/naming reports retain their original versions.
