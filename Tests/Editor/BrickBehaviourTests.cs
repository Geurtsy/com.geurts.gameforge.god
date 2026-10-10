// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Brick Behaviour behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class BrickBehaviourTests
    {
        private string _directory;
        private BrickSettingsStore _settings;
        private BrickRegistry _registry;
        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp] public void SetUp() { _directory = Path.Combine(Path.GetTempPath(), "GeurtsGodTests-" + Guid.NewGuid().ToString("N")); _settings = new BrickSettingsStore(_directory); _registry = new BrickRegistry(_settings); }
        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        [TearDown] public void TearDown() { _registry.Dispose(); if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
        /// <summary>Exercises Value behavior with isolated inputs and owned fixture cleanup.</summary>
        [Serializable] public sealed class Value { public string message = "fresh default"; }
        private sealed class TestBrick : IBrick
        {
            public string Id { get; set; } = "com.geurts.gameforge.test";
            public string DisplayName => "Geurts Game Forge Test";
            public string Version => "1.0.0";
            public string[] Dependencies { get; set; } = Array.Empty<string>();
            public int starts, stops, events;
            public bool fail;
            public Action<BrickContext> onStart;
            public BrickContext context;
            public void Start(BrickContext value) { context = value; starts++; onStart?.Invoke(value); if (fail) throw new InvalidOperationException("Controlled startup failure"); }
            public void Stop() { stops++; context = null; }
        }

        /// <summary>Asserts duplicate Registration Does Not Start Second Instance using isolated fixture state.</summary>
        [Test] public void DuplicateRegistrationDoesNotStartSecondInstance()
        { var a = new TestBrick(); var b = new TestBrick(); Assert.That(_registry.Register(a), Is.True); Assert.That(_registry.Register(b), Is.False); Assert.That(a.starts, Is.EqualTo(1)); Assert.That(b.starts, Is.Zero); }

        /// <summary>Asserts disable Stops Functionality And Preserves Saved Data using isolated fixture state.</summary>
        [Test] public void DisableStopsFunctionalityAndPreservesSavedData()
        {
            var brick = new TestBrick(); _registry.Register(brick); _settings.Save(brick.Id, new Value { message = "retained" });
            _registry.SetEnabled(brick.Id, false);
            Assert.That(brick.context, Is.Null); Assert.That(brick.stops, Is.EqualTo(1)); Assert.That(_settings.Load<Value>(brick.Id).message, Is.EqualTo("retained"));
            _registry.SetEnabled(brick.Id, true); Assert.That(brick.starts, Is.EqualTo(2)); Assert.That(_settings.Load<Value>(brick.Id).message, Is.EqualTo("retained"));
        }

        /// <summary>Asserts new Registry Respects Disabled State Across Reload using isolated fixture state.</summary>
        [Test] public void NewRegistryRespectsDisabledStateAcrossReload()
        { var brick = new TestBrick(); _registry.Register(brick); _registry.SetEnabled(brick.Id, false); _registry.Dispose(); using (var reloaded = new BrickRegistry(new BrickSettingsStore(_directory))) { var second = new TestBrick(); reloaded.Register(second); Assert.That(second.starts, Is.Zero); Assert.That(reloaded.Find(second.Id).Status, Is.EqualTo(BRICK_STATUS.DISABLED)); } }

        /// <summary>Asserts dependencies Start In Order And Suspend With Provider using isolated fixture state.</summary>
        [Test] public void DependenciesStartInOrderAndSuspendWithProvider()
        {
            var consumer = new TestBrick { Id = "com.geurts.gameforge.consumer", Dependencies = new[] { "com.geurts.gameforge.provider" } };
            var provider = new TestBrick { Id = "com.geurts.gameforge.provider" };
            _registry.Register(consumer); Assert.That(consumer.starts, Is.Zero); _registry.Register(provider); Assert.That(consumer.starts, Is.EqualTo(1));
            _registry.SetEnabled(provider.Id, false); Assert.That(consumer.context, Is.Null); Assert.That(_settings.Read(consumer.Id).enabled, Is.True);
            _registry.SetEnabled(provider.Id, true); Assert.That(consumer.starts, Is.EqualTo(2));
        }

        /// <summary>Asserts god Cannot Be Disabled using isolated fixture state.</summary>
        [Test] public void GodCannotBeDisabled()
        { Assert.Throws<InvalidOperationException>(() => _registry.SetEnabled(BrickHost.GodId, false)); Assert.That(_settings.Read(BrickHost.GodId).enabled, Is.True); }

        /// <summary>Asserts startup Failure Cleans Resources And Can Be Retried using isolated fixture state.</summary>
        [Test] public void StartupFailureCleansResourcesAndCanBeRetried()
        {
            var brick = new TestBrick { fail = true, onStart = context => context.Provide<string>("owned") };
            _registry.Register(brick); Assert.That(_registry.Find(brick.Id).Status, Is.EqualTo(BRICK_STATUS.FAILED)); Assert.That(_registry.TryGet<string>(out _), Is.False);
            brick.fail = false; _registry.Retry(brick.Id); Assert.That(_registry.Find(brick.Id).Status, Is.EqualTo(BRICK_STATUS.RUNNING));
        }

        /// <summary>Asserts optional Capability And Events Disappear When Provider Stops using isolated fixture state.</summary>
        [Test] public void OptionalCapabilityAndEventsDisappearWhenProviderStops()
        {
            var brick = new TestBrick(); brick.onStart = context => { context.Provide<string>("capability"); context.Subscribe<int>(number => brick.events += number); };
            _registry.Register(brick); Assert.That(_registry.TryGet<string>(out var value), Is.True); Assert.That(value, Is.EqualTo("capability"));
            var sender = new TestBrick { Id = "com.geurts.gameforge.sender" }; _registry.Register(sender); sender.context.Publish(2); Assert.That(brick.events, Is.EqualTo(2));
            _registry.SetEnabled(brick.Id, false); sender.context.Publish(3); Assert.That(brick.events, Is.EqualTo(2)); Assert.That(_registry.TryGet<string>(out _), Is.False);
        }

        /// <summary>Asserts removing Settings Deletes Only Its Own File And Reinstall Uses Defaults using isolated fixture state.</summary>
        [Test] public void RemovingSettingsDeletesOnlyItsOwnFileAndReinstallUsesDefaults()
        {
            const string own = "com.geurts.gameforge.one", other = "com.geurts.gameforge.other";
            _settings.Save(own, new Value { message = "custom" }); _settings.Save(other, new Value { message = "untouched" });
            _settings.Delete(own); Assert.That(_settings.Load<Value>(own).message, Is.EqualTo("fresh default")); Assert.That(_settings.Load<Value>(other).message, Is.EqualTo("untouched"));
        }

        /// <summary>Asserts removal With No Settings Directory Is Successful using isolated fixture state.</summary>
        [Test] public void RemovalWithNoSettingsDirectoryIsSuccessful()
        { Assert.DoesNotThrow(() => _settings.Delete("com.geurts.gameforge.fresh")); Assert.That(Directory.Exists(_directory), Is.False); }

        /// <summary>Asserts replacing Implementation Preserves Settings using isolated fixture state.</summary>
        [Test] public void ReplacingImplementationPreservesSettings()
        { var old = new TestBrick(); _registry.Register(old); _settings.Save(old.Id, new Value { message = "before update" }); _registry.Unregister(old.Id); _registry.Register(new TestBrick()); Assert.That(_settings.Load<Value>(old.Id).message, Is.EqualTo("before update")); }

        /// <summary>Asserts settings Reject Traversal using isolated fixture state.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        [TestCase("../outside")]
        [TestCase("com.geurts.gameforge.../outside")]
        [TestCase("C:/outside")]
        public void SettingsRejectTraversal(string id) { Assert.Throws<ArgumentException>(() => _settings.Delete(id)); }

        /// <summary>Asserts player Defaults Respect Saved Enabled And Data Values using isolated fixture state.</summary>
        [Test] public void PlayerDefaultsRespectSavedEnabledAndDataValues()
        { var defaults = new BrickSettingsBundle { bricks = new[] { new BrickSettingsRecord { id = "com.geurts.gameforge.test", enabled = false, json = "{\"message\":\"from project\"}" } } }; var player = new BrickSettingsStore(_directory, defaults); Assert.That(player.Read("com.geurts.gameforge.test").enabled, Is.False); Assert.That(player.Load<Value>("com.geurts.gameforge.test").message, Is.EqualTo("from project")); }

        /// <summary>Asserts cancelled Removal Does Not Change Settings Or Start Package Request using isolated fixture state.</summary>
        [Test] public void CancelledRemovalDoesNotChangeSettingsOrStartPackageRequest()
        { const string id = "com.geurts.gameforge.test"; _settings.Save(id, new Value { message = "retained" }); Assert.That(PackageOperations.instance.Begin(new[] { new PackageJob { id = id, remove = true } }, false), Is.False); Assert.That(PackageOperations.instance.Busy, Is.False); Assert.That(_settings.Load<Value>(id).message, Is.EqualTo("retained")); }

        /// <summary>Asserts versions Use Semantic Precedence using isolated fixture state.</summary>
        /// <param name="a">Caller-supplied string input selecting the a for this operation.</param>
        /// <param name="b">Caller-supplied string input selecting the b for this operation.</param>
        /// <param name="order">Caller-supplied int input selecting the order for this operation.</param>
        [TestCase("1.0.0-alpha.2", "1.0.0-alpha.10", -1)]
        [TestCase("1.0.0-beta", "1.0.0", -1)]
        [TestCase("2.0.0", "1.9.9", 1)]
        [TestCase("1.0.0+build1", "1.0.0+build2", 0)]
        public void VersionsUseSemanticPrecedence(string a, string b, int order)
        { Assert.That(SemanticVersion.TryParse(a, out var av), Is.True); Assert.That(SemanticVersion.TryParse(b, out var bv), Is.True); Assert.That(Math.Sign(av.CompareTo(bv)), Is.EqualTo(order)); }

        /// <summary>Asserts catalogue Rejects Duplicate Identities using isolated fixture state.</summary>
        [Test] public void CatalogueRejectsDuplicateIdentities()
        { var item = new CatalogueEntry { id = BrickHost.GodId, name = "Geurts Game Forge God", description = "Foundation", website = "https://github.com/Geurtsy", dependencies = new[] { new CatalogueDependency { id = BrickHost.DocumentationId } } }; Assert.Throws<InvalidDataException>(() => BrickCatalogue.Parse(JsonUtility.ToJson(new BrickCatalogue { schemaVersion = 1, bricks = new[] { item, item } }))); }

        /// <summary>Asserts catalogue Does Not Make Unreleased Packages Installable using isolated fixture state.</summary>
        [Test] public void CatalogueDoesNotMakeUnreleasedPackagesInstallable()
        { var catalogue = new BrickCatalogue { schemaVersion = 1, bricks = new[] { new CatalogueEntry { id = BrickHost.GodId, name = "Geurts Game Forge God", description = "Foundation", website = "https://github.com/Geurtsy", dependencies = new[] { new CatalogueDependency { id = BrickHost.DocumentationId } } } } }; var entries = BrickInventory.Merge(BrickCatalogue.Parse(JsonUtility.ToJson(catalogue)), Array.Empty<UnityEditor.PackageManager.PackageInfo>()); Assert.That(entries.Single().IsInstallable, Is.False); }

        /// <summary>Asserts bulk Operations Order God Before Consumer using isolated fixture state.</summary>
        [Test] public void BulkOperationsOrderGodBeforeConsumer()
        { var god = new BrickEntry { Catalogue = new CatalogueEntry { id = BrickHost.GodId } }; var consumer = new BrickEntry { Catalogue = new CatalogueEntry { id = "com.geurts.gameforge.consumer", dependencies = new[] { new CatalogueDependency { id = BrickHost.GodId } } } }; Assert.That(BrickInventory.Order(new[] { consumer, god })[0], Is.SameAs(god)); }

        /// <summary>Asserts bulk Dependency Cycle Reports Useful Failure using isolated fixture state.</summary>
        [Test] public void BulkDependencyCycleReportsUsefulFailure()
        { var one = new BrickEntry { Catalogue = new CatalogueEntry { id = "com.geurts.gameforge.one", dependencies = new[] { new CatalogueDependency { id = "com.geurts.gameforge.two" } } } }; var two = new BrickEntry { Catalogue = new CatalogueEntry { id = "com.geurts.gameforge.two", dependencies = new[] { new CatalogueDependency { id = "com.geurts.gameforge.one" } } } }; Assert.Throws<InvalidOperationException>(() => BrickInventory.Order(new[] { one, two })); }
    }
}
