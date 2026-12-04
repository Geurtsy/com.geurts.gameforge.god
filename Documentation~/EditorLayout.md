# God Editor layout

**Version:** 0.50.5
## Help

Toolkit surfaces use the canonical spacious rhythm by default: 12-point content insets, 8-point row gaps and 16-point section gaps. At widths below 540 Editor points, labelled text/object/popup fields stack vertically. Existing forge-spacious roots remain supported. Forge-owned Odin fields receive supported PropertySpace presentation without changing serialized values or vendor drawers. Shared inspector Help, section summaries and callouts reserve wrapped text height and bounded icons. Existing windows retain their arrangement.

The temporary drawing scope also handles high-DPI background textures and native event/list surfaces so their Forge labels stay readable in light and dark host skins. It restores the host's textures, colours, borders and Odin box geometry when drawing finishes or a drawer throws. Native input fields retain their matching host text and background.

Resize or dock the window normally. Expand Help or a step to read its local instructions, and scroll to the related action. Long explanations increase content height rather than covering the next control. Text remains selectable. Opening and changing section expansion does not acquire packages, update content or alter authored values.

Roots already marked with the Forge theme also respond to width changes. Reapplying the theme preserves one stylesheet and the edited values while fields switch between narrow and wide layouts.

Compatibility failures show a short action summary. Complete findings remain selectable in the collapsed **Compatibility details** section, with a bounded scroll area when expanded. Recheck refreshes the report; successful admission removes stale findings. No prerequisite guard is weakened.

Folded catalogue cards retain package and lifecycle status. Expanded cards show the current update eligibility and its reason. The dashboard reads the current package inventory and running registrations once per draw. Its summary labels are reused until their counts change. The Activity panel reuses the formatted last eight results until those results change. Package controls reuse version comparisons until the installed or available version changes. Update actions still check the current source, target, and package state.

## Validation

The release's [current evidence](AIUsabilityValidation.json) records the exact candidate sources, selected Editor checks and remaining limits. The [dashboard preparation evidence](Validation/DashboardPreparation.json) records the measured card and history workload. Prior releases remain historical. The current catalogue selects published installation sources; consumer adoption remains manual.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.god",
  "packageVersion": "0.50.5",
  "dependencies": {
    "com.unity.inputsystem": "1.20.0",
    "com.unity.ugui": "2.6.0",
    "com.unity.modules.jsonserialize": "1.0.0",
    "com.unity.modules.unitywebrequest": "1.0.0",
    "com.geurts.gameforge.compatibility": "0.4.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->

Information panels tolerate temporarily unavailable installed/catalogue metadata during reload. Empty metadata is not installation or readiness evidence.
