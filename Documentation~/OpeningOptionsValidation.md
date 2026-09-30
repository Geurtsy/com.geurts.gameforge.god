# Independent opening options — God 0.19.0

Validated on Windows with Unity 6000.3.24f1, licensed Odin Inspector 4.0.2.4, Quantum Console 2.6.7, Input System 1.20.0 and Test Framework 1.6.0 in the isolated integration fixture.

- The focused God startup, update-policy and catalogue-failure suites passed 86/86 Editor tests with no failures or skips. The four checkbox combinations, default-off persistence, retention of dependency settings, stale versus current catalogue failures, disabling a pending refresh and installed-only checks are covered.
- Catalogue-only refresh does not check package sources or create a package-check timestamp. Its visible result is Catalogue Updated. Automatic updates without automatic refresh verify installed sources using cached catalogue data.
- The native window harness clicks both real checkboxes, drains each deferred setting action outside GUI, verifies independent persistence without immediate work, cancellation of update consent, repeated openings, serialized reload continuation, owned package failure and disabling updates during a controlled catalogue request. Fake transports and package queues isolate this evidence from real installations and documentation replacement.
- Nine native captures cover unchecked/checked states, both options, catalogue-only completion, busy catalogue work, startup restoration, a 1000 × 760 floating window, a 560 × 440 narrow window with scrolled controls, and a 948 × 441 docked window. The final captures were inspected for readable labels, reachable controls, clear operation status and the pinned forge. Shared theme tokens and animation are retained.
- Visual evidence uses the dark host skin at 100% scaling. Light host skin and higher scaling were unavailable and are not claimed as tested. No player build is needed for this Editor-only behavior.
- The existing UI Foundations fixture emits an unrelated obsolete InstanceIDToObject warning; the changed God code compiles without new errors or warnings.

Unity startup and restored windows remain offline regardless of these settings. No consumer package upgrade, live documentation replacement, scene/settings change or restart of the user's Editor was performed. Release publication and consumer installation remain separate.
