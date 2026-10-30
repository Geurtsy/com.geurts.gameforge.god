# God 0.41.0 release acceptance investigation

God 0.41.0 remains an unpublished candidate. The affected Editor suite passes, but the required public dependency, zero-warning IL2CPP and complete native interaction gates are not satisfied. [Current validation](../../AIUsabilityValidation.json) binds the final run to tested source `b599ba6dc3fc52deaceb5ecc089179a8398cfbb2` and normalized C# fingerprint `122fd396c3fe8033520271f03c978c045d0c38a7223f883812e9b1983db969b1`. Later evidence-only changes do not change that fingerprint.

## Completed validation

- **241 selected Unity EditMode tests passed; zero failed or skipped**, in one Unity 6000.6.3f1 background-graphics run. C# compilation retained `-warnaserror+` and reported zero compiler warnings or errors. This is the affected selection, not the complete repository inventory.
- **30 release-gate regression tests passed.** The static release gate passes; the full gate must continue to reject pending acceptance.
- **38 actual native render captures** cover standalone and embedded source information at 560/1000 pixels, compressed/source/unavailable size states, transfer/validation/failure states, settings at 560/800/1100 pixels, and both confirmation surfaces. Eight representative images were visually inspected and are published under [NativeViews](NativeViews). Wrapped source identities, size/scope labels and controls remain readable; the confirmation shows all four managed targets and the Cancel focus style.
- The earlier failed attempts are retained. One obsolete view-label assertion and two assumptions about fixture state were corrected in test code. A metadata check must preserve the independently observed local version and previous successful-install record; it must not invent an installation from remote candidate metadata. No product C# implementation changed during these acceptance fixes.
- Frozen private profile manifest, patch and applicator identities were reverified. All 214 Quantum Console C# files in both new fixtures match the previous frozen fixture, including the same eight private compatibility changes. No additional vendor edits were made.

[Validation.json](Validation.json) retains each attempt and raw-log digests. [CompilerEvidence.json](CompilerEvidence.json) distinguishes C# diagnostics from Unity licensing/service messages. Raw logs, licensed assets, private patch and players remain private. Previous evidence folders are unchanged.

## IL2CPP blocker investigated

The fresh vendor-only disposable fixture uses Unity **6000.6.3f1 / 45d8eee7de74**, bundled **uGUI 2.6.0 / Unity.TextMeshPro**, Windows x86-64, IL2CPP Release and High stripping. A supported `OptimizeSize` code-generation experiment still produced a Unity build summary of **Succeeded, zero errors, three warnings**. The unchanged strict harness therefore exited unsuccessfully. The generated build configuration confirms full generic sharing; the temporary code-generation setting was restored afterward.

The three diagnostics name `TMP_TextParsingUtilities::.cctor()`, `TextMeshPro::GenerateTextMesh()` and `TextMeshProUGUI::GenerateTextMesh()`. Each reports a large method moved to its own C++ file. These match Unity's open [UUM-145600](https://issuetracker.unity.com/issues/22645/textmeshpro-warnings-are-thrown-after-building-ar-mobile-vr-and-mixed-reality-projects). The report has no resolution notes and includes the 6.6 branch. A warm-cache rerun is not evidence of a fix because the upstream report itself notes that repeated builds can stop reproducing the diagnostics.

Official release notes for **6000.6.4f1 through 6000.6.7f1** were reviewed. No concrete fix for these diagnostics was identified. The latest returned 6.6 patch was 6000.6.7f1, released October 21, 2026. Those newer patches were researched, not installed or tested. This does not establish that all configurations or future patches will fail. The exact diagnostics, source identities, build settings, patch-review references and evidence hashes are in [Il2CppInvestigation.json](Il2CppInvestigation.json).

## Remaining publication requirements

| Requirement | Current result | Required next evidence |
| --- | --- | --- |
| Supported public dependency profile | Unresolved. Official Quantum Console listing remains 2.6.7; the frozen derivative is approved only for disposable private tests. | Vendor-supported compatible code or an explicitly authorized distributable compatibility profile, followed by required acceptance on that exact profile. |
| Clean zero-warning IL2CPP build | Failed again with the three bundled TMP warnings in the supported size-oriented experiment. | A concrete supported remedy and a clean required build with zero warnings; then required player checks on the release candidate. |
| Native visual and interaction matrix | Background native rendering and selected structural/focus checks pass. The live fixture window remained minimized after the helper detected user input; interaction stopped without changing theme/scaling preferences. | Light/dark host themes, normal/high scaling, floating/docked interaction and focus checks. |

Guidance for this investigation was read from authoritative documentation **0.64.1**, commit `f1bcddff203d60583d38bc2bd896f499b2078f16`. Its remote main, immutable release and tag were verified; **111 local source checks and 599 automation assertions passed**, with zero failures. Source metadata test measurements intentionally remain bound to historical documentation **0.63.2**, `ce2e7c066fbb8dfd7df47be7f6728f14df6e0397`; the 2,201,748-byte / 86-file observation is not a measurement of latest documentation.

Adapter 0.16.0 and existing central documentation remain independently owned. This investigation does not publish God, update its central catalogue pin, install into Dreadvault or another live consumer, or run a game integration queue. Native desktop preferences were not changed.
