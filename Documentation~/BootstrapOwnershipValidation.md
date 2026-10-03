# God 0.31.0 bootstrap ownership validation

The compliance baseline is Commandments 0.44.0 at `d671759caf8fc68ced37a0484fe4bb2c4a467ccd`, including Technical 0.17.0. Validation used an isolated Windows Unity **6000.6.3f1** project, licensed Odin **4.0.2.4**, Quantum Console **2.6.7**, Input System **1.20.0**, uGUI **2.6.0** and Test Framework **1.8.0**. Vendor source was not changed or redistributed. No live consumer package, scene, settings or documentation was updated.

## Exact source and results

God was installed through native UPM from pushed immutable Git commits. The compiled Runtime/Editor trees remained identical to `d552a59befd8873865ad626ffed8e12eacbeb733` throughout these runs. Later commits add regression coverage, ignored validation harnesses and current guidance.

| Evidence | Installed candidate | Result |
|---|---|---|
| Full ordered Editor suite, including real exact-commit Commandments archive acquisition and user-content preservation | `372e5116de08e976851ac3e4c0162b8e09f62ef9` | 494 selected: **492 passed, 0 failed, 2 skipped** |
| Expanded bootstrap, registry, startup cooperation and repeated Play suite | `f5746700375a93cc677746b5291664b99fea4951` | **32 passed, 0 failed, 0 skipped** |
| Windows x64 Mono, Low stripping | `0bd167ea181164eb0f8a492430ee12b616a2681b` | Build succeeded, **0 errors / 1 warning**; player **14/14 passed**, exit **0** |
| Windows x64 IL2CPP, High stripping | `0bd167ea181164eb0f8a492430ee12b616a2681b` | Build succeeded, **0 errors / 16 warnings**; player **14/14 passed**, exit **0** |

Actual native Build Forge setup generated and saved the bootstrap and development scenes. The added fixture covers repeated Play with domain reload disabled and with both domain and scene reload disabled. Assertions verify one running God, one authored console/EventSystem in the ordinary bootstrap scene, the scene-owned console accessor and disabled vendor singleton. Creating a host while content is active still selects bootstrap; a missing enabled bootstrap fails before creating objects.

Both real player backends verify additive initial content, ordinary retained bootstrap, explicit gameplay-map suspension/restoration through real Quantum Console activation, content-local reclamation on native unload, retained service/console ownership, caller-owned teardown and write-free missing-owner rejection. Each player has its own validation company/product identity and persistent-data directory. Programmatic activation is not physical keyboard acceptance.

## Runner limits and retained failures

The two skipped `ReparsePointsCannotRedirectImport` cases could not create Windows symbolic links (privilege error **1314**). They are unverified; no global security setting was changed.

Default-order broad runs reproduced four expected-log matcher failures in `SceneStartupCooperationTests`, although the exact native messages were present and independent threaded callback assertions received them once. A supported `orderedTestListFile` selected **all 494 cases**, putting those five startup tests first, and passed without exclusions, removed assertions, ignored unexpected logs or vendor/framework patches. The default-order interaction remains a runner limitation, not a claimed fix. The first stalled run, a graphics-disabled diagnostic run and every failed attempt are retained separately. A transient guidance-window assertion in one partitioned run passed in the complete ordered run.

Raw evidence is retained in the programme-owned `C:\gf\cmp\p\Evidence` directory: `GodTestsV7.xml`, `FocusedTestsV2.xml`, corresponding logs, `full-suite-order.txt`, native setup report, and each backend's build report, player log and `probe.json`. Player executable SHA-256 identities are Mono `96b492cb271111251fe42b8646e65370a1b7b566773a1e35b34c3f2d1ae70873` and IL2CPP `46e56c95ed56a47bcac9baa7dc7ea450aba0ce0998f6ad48db31680fc1d223a1`.

## Remaining acceptance and installation

Physical keyboard/device behavior and the complete normal/narrow, floating/docked, light/dark and normal/high-scale appearance matrix are **unverified**. Verify those in an isolated licensed project by opening the God/Build Forge workflows, reviewing the explicit bootstrap migration, entering Play, opening/closing the configured console, checking gameplay focus and repeating scene transitions and Play. Source and automated geometry checks do not certify those visual environments.

This foundation does not certify remaining brick appearance gaps, older dependent-brick host implementations or FMOD's vendor-managed lifetime. Consumers remain on their existing installed releases until the user manually installs published updates and explicitly reviews the saved bootstrap configuration.
