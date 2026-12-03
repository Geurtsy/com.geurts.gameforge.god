# Bootstrap ownership — God 0.48.22
## Help

Create bootstrap through God's Build Forge after compatible local Commandments are available. It uses the eight-path bootstrap profile, creates or repairs saved SCN_BigBang and SCN_DevPlayground and preserves other build entries, authored scene content, loaded/active scenes and explicit play-start settings. Re-running setup only saves global and overriding Build Profile scene lists that need repair. A correct profile's unrelated unsaved settings stay pending. A console is optional and owned by Diagnostics.

Runtime first-party hosts remain in an ordinary loaded bootstrap scene. Content loads additively and must not unload bootstrap. ForgeBootstrap.RequireOwnershipScene resolves that retained scene; CreateRuntimeHost places an owning brick's root there. Each brick cleans its own root on Stop, including partial startup. No shared DontDestroyOnLoad path is introduced.

Diagnostics reads retained DeveloperConsoleBridge references without automatic serialized writes. Its explicit console implant may add the new Diagnostics bridge, panel and Input System integration while preserving the legacy component. ForgeEventSystemLifetime is now a passive compatibility marker and deletes no objects. Review conflicting authored consoles or EventSystems manually.

DeveloperConsoleBridge.CurrentConsole is a compatibility accessor supplied by enabled Diagnostics. Missing Diagnostics yields no presentation owner. QuantumConsole.Instance remains vendor-owned and requires the vendor singleton; scene-owned integrations use the compatibility accessor or the Diagnostics bridge. Do not patch licensed vendor sources.

Update God and Diagnostics manually as a compatible pair, save intended scene changes and use Diagnostics Console Setup for console migration. Package updates alone apply no scene migration.

## Validation

See [build scene-list validation](Validation/BuildSceneLists.json) for the native setup rerun and allocation measurements and [release validation](AIUsabilityValidation.json) for scope and limits. IntegratedSetup.md and BootstrapOwnershipValidation.md record historical checks. Physical keyboard, full desktop appearance and vendor FMOD lifetime remain separately unverified.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.god",
  "dependencies": {
    "com.unity.inputsystem": "1.20.0",
    "com.unity.ugui": "2.6.0",
    "com.unity.modules.jsonserialize": "1.0.0",
    "com.unity.modules.unitywebrequest": "1.0.0",
    "com.geurts.gameforge.compatibility": "0.4.0"
  },
  "packageVersion": "0.48.22"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
