# Practical game integration

Select the latest compatible released package and its exact immutable Git source from the [current Commandments catalogue](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/GeurtsTechniques/GeurtsBrickCatalogue.json). Install through God or Unity Package Manager, then verify resolved package versions and compilation. Catalogue refresh alone does not install packages. Dependency versions below are minimum requirements, not current installation recommendations.

## Configure and connect

1. Install God from the catalogue and complete its explicitly confirmed bootstrap setup. Keep one ordinary loaded SCN_BigBang with ForgeBootstrap. Configure modules through God; registration, installation and runtime readiness are separate facts.
2. Use the existing BrickHost.Current. For optional peers reference God's shared contract, such as IForgeAudioPlayback, rather than requiring the peer assembly. If the host is absent, retain a visible unavailable status until bootstrap is ready.
3. Construct GameCapabilityConnection<IForgeAudioPlayback> in the game consumer's enable/start boundary. Its callback replaces the consumer's cached reference; null means disable that feature or show its unavailable state. Observe operation results from the provider before reporting success.
4. Dispose the connection when the consumer disables or its scene unloads, clearing the cached reference. Do not call BrickHost.Shutdown from a game consumer or retain a stopped capability. A custom brick should instead use BrickContext.Subscribe/Own so God releases its resources on Stop.

The recipe is a code extension for custom game behavior. Normal module enabling and bootstrap authoring stay available without code. Its test uses an isolated real BrickRegistry, verifies absent/available/withdrawn/re-enabled states and checks that disposal prevents later callbacks. No new registry is created in a real game.

## Checked source and fixture

This standalone example is outside normal package import. For a deliberate custom extension, adapt the source into the game's existing Scripts location, with the owning package assembly reference. For Editor-only workflows use its Editor subfolder. Create only missing folder-template paths; reuse existing ones and keep foreseeable absolute/generated paths below 260 characters. No example installs optional peers, rewrites scenes or invents game policy. Test source belongs only in a disposable test assembly, never in shipped game code.

<!-- GEURTS-EXAMPLE: Tools~/Examples/GameIntegrationRecipe.cs -->
```csharp
// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
namespace Geurts.GameForge.Examples
{
    /// <summary>Tracks one optional capability supplied by the existing God host until this consumer releases it.</summary>
    /// <typeparam name="T">Optional capability contract borrowed from the existing bootstrap-owned registry.</typeparam>
    public sealed class GameCapabilityConnection<T> : IDisposable where T : class
    {
        private readonly BrickRegistry _registry;
        private readonly Action<T> _changed;
        private Action _unsubscribe;
        /// <summary>Publishes the current provider, including null when unavailable, then observes replacements.</summary>
        /// <param name="registry">Existing BrickHost.Current; this connection does not initialize or own God.</param>
        /// <param name="changed">Main-thread callback that replaces the consumer's capability reference.</param>
        public GameCapabilityConnection(BrickRegistry registry, Action<T> changed)
        {
            this._registry = registry ?? throw new ArgumentNullException(nameof(registry));
            this._changed = changed ?? throw new ArgumentNullException(nameof(changed));
            _unsubscribe = registry.Subscribe<CapabilityChanged>(message => { if (message.Contract == typeof(T)) Refresh(); });
            try { Refresh(); } catch { _unsubscribe(); _unsubscribe = null; throw; }
        }
        private void Refresh() { _registry.TryGet<T>(out var value); _changed(value); }
        /// <summary>Unsubscribes once and tells the consumer to release its borrowed reference.</summary>
        public void Dispose() { var release = _unsubscribe; if (release == null) return; _unsubscribe = null; release(); _changed(null); }
    }
}
```

The paired [recipe test](../Tools~/Examples/GameIntegrationRecipeTests.cs) is imported with the same owner test assembly in a disposable Unity 6000.6.3f1 project. Its exact executable case is `Geurts.GameForge.Examples.Tests.GodIntegrationRecipeTests.CapabilityLifecycleReleasesBorrowedReferences`. Release validation records candidate Git pins, compiled source fingerprint, test results and acceptance limits in [AIUsabilityValidation.json](AIUsabilityValidation.json). Read that evidence when validating a release, not as mandatory onboarding.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.god",
  "packageVersion": "0.39.4",
  "dependencies": {
    "com.unity.inputsystem": "1.20.0",
    "com.unity.ugui": "2.6.0",
    "com.unity.modules.jsonserialize": "1.0.0",
    "com.unity.modules.unitywebrequest": "1.0.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
