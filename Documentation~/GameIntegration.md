# Practical game integration

Select the latest compatible released package and its exact immutable Git source from the [current Commandments catalogue](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/GeurtsTechniques/GeurtsBrickCatalogue.json). Install through God or Unity Package Manager, then verify resolved package versions and compilation. Catalogue refresh alone does not install packages. Dependency versions below are minimum requirements, not current installation recommendations.

## Configure and connect

1. Install God from the catalogue and complete its explicitly confirmed bootstrap setup. Keep one ordinary loaded SCN_BigBang with ForgeBootstrap. Configure modules through God; registration, installation and runtime readiness are separate facts.
2. Use the existing BrickHost.Current. For optional peers reference God's shared contract, such as IForgeAudioPlayback, rather than requiring the peer assembly. If the host is absent, retain a visible unavailable status until bootstrap is ready.
3. Construct GameCapabilityConnection<IForgeAudioPlayback> in the game consumer's enable/start boundary. Its callback replaces the consumer's cached reference; null means disable that feature or show its unavailable state. Observe operation results from the provider before reporting success.
4. Dispose the connection when the consumer disables or its scene unloads, clearing the cached reference. Do not call BrickHost.Shutdown from a game consumer or retain a stopped capability. A custom brick should instead use BrickContext.Subscribe/Own so God releases its resources on Stop.

### Follow registry replacement from a scene component

God 0.49.0 introduces `BrickHost.CurrentChanged` for scene consumers that can enable before discovery or outlive a registry. Subscribe in the component's enable callback and immediately read `BrickHost.Current` to handle an already-running registry. In the callback, release the old registry subscriptions and borrowed providers before binding the current registry. A null current value means God finished shutdown. Keep per-registry capability subscriptions to observe providers enabling or stopping within a registry. Unsubscribe from `CurrentChanged` and release the current bindings when the component disables.

God publishes on the Unity main thread after discovery or shutdown finishes. A failing observer leaves subsequent observers running and is recorded in `BrickHost.CurrentObserverFailure` for the latest transition. Registry notifications let consumers remove registry identity polling from their frame callbacks. Preserve callbacks that still perform required frame-bound engine work.

A registry publication delivers the subscribers present at dispatch start in registration order. Subscription changes apply to the next publication, including a nested one. A retained unsubscribe action releases only its own registration and can be called more than once.

The recipe is a code extension for custom game behavior. Normal module enabling and bootstrap authoring stay available without code. Its test uses an isolated real BrickRegistry, verifies absent/available/withdrawn/re-enabled states and checks that disposal prevents later callbacks. No new registry is created in a real game.

### Read registered topics frequently

God 0.50.0 adds `ForgeLog.TopicSnapshot` for frequent topic discovery. Cache or index the returned read-only snapshot. A successful new registration makes a new snapshot available; duplicate labels keep the same snapshot. A retained snapshot keeps its original contents. Use `ForgeLog.Topics` when a caller needs its own mutable array.

### Read diagnostic registrations

Read God’s read-only registration lists on the Unity main thread. Each list preserves registration order and keeps its membership when retained across a registration or disposal. Repeated reads reuse the current list until that kind of registration changes. The descriptors still expose the owning callbacks, which run only through the current health or inspection workflow.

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
        /// <summary>Publishes the provider currently visible in the existing registry.</summary>
        private void Refresh() { _registry.TryGet<T>(out var value); _changed(value); }
        /// <summary>Unsubscribes once and tells the consumer to release its borrowed reference.</summary>
        public void Dispose() { var release = _unsubscribe; if (release == null) return; _unsubscribe = null; release(); _changed(null); }
    }
}
```

### Reproduce the recipe test (maintainers)

Complete the [account-free Steamworks.NET prerequisite](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/GeurtsTechniques/GeurtsSteamIntegrationTechnique.md#package-prerequisite-and-installation) as part of fixture project setup; native Steam remains off.

Use a disposable Unity 6000.6.3f1 project with God, this package's exact catalogue Git pin, licensed Odin Inspector/Quantum Console and Test Framework 1.8.0. Add `com.geurts.gameforge.god` to the disposable manifest's `testables`. In an existing test folder under `Assets/_Project/Scripts/Testing/EditMode/`, import exactly [the recipe source](../Tools~/Examples/GameIntegrationRecipe.cs) and [its test](../Tools~/Examples/GameIntegrationRecipeTests.cs); create `Recipe.asmref` containing `{"reference":"Geurts.GameForge.God.Editor.Tests"}`. This targets the owner's Editor test assembly, with its actual references and player exclusion. Never overwrite existing scripts or import into a shipped assembly.

Run the installed `Unity.exe` with `-batchmode -nographics -disable-audio -projectPath <ShortFixtureRoot> -runTests -testPlatform EditMode -testFilter Geurts.GameForge.Examples.Tests.GodIntegrationRecipeTests.CapabilityLifecycleReleasesBorrowedReferences -testResults <ShortFixtureRoot>/recipe-results.xml -logFile <ShortFixtureRoot>/recipe.log`. Omit `-quit`; require completed exit code 0 and the named non-skipped passing XML case. This recipe needs no separately authored scenes or project marker. Keep logs/temporary storage under the task's short root. Release-only fingerprints, Git pins and limits are in [AIUsabilityValidation.json](AIUsabilityValidation.json).


<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.god",
  "packageVersion": "0.50.7",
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
