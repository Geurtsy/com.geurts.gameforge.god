// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Module Toggle behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class ModuleToggleTests
    {
        private string _root;
        private BrickRegistry _registry;
        private BrickManagerController _controller;
        private Module _module;
        private BrickEntry _entry;
        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp] public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "GeurtsModuleToggle-" + Guid.NewGuid().ToString("N"));
            _module = new Module();
            _registry = new BrickRegistry(new BrickSettingsStore(_root));
            _registry.Register(_module);
            _controller = new BrickManagerController(new CatalogueService(Path.Combine(_root, "cache"), Path.Combine(_root, "missing")), () => Array.Empty<UnityEditor.PackageManager.PackageInfo>());
            _controller.ModuleRegistryForTests = () => _registry;
            _controller.ExternalBusyReasonForTests = () => null;
            _entry = Entry(_module.Id);
        }
        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        [TearDown] public void TearDown()
        {
            _controller.Dispose(); _registry.Dispose();
            if (Directory.Exists(_root))
            {
                Assert.That(Path.GetFullPath(_root).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase), Is.True);
                Directory.Delete(_root, true);
            }
        }
        /// <summary>Provides a toggleable brick that records lifecycle calls and exposes one owned capability.</summary>
        private sealed class Module : IBrick
        {
            public string Id => "com.geurts.gameforge.toggle-test";
            public string DisplayName => "Test module";
            public string Version => "1.0.0";
            public string[] Dependencies => Array.Empty<string>();
            public int Starts, Stops;
            /// <summary>Counts startup and publishes the fixture&apos;s capability through the brick context.</summary>
            /// <param name="context">The owning context for the capability.</param>
            public void Start(BrickContext context) { Starts++; context.Provide<string>("owned capability"); }
            /// <summary>Counts the fixture&apos;s shutdown callbacks.</summary>
            public void Stop() { Stops++; }
        }
        /// <summary>Builds an installed catalogue entry for the module switch fixture.</summary>
        /// <param name="id">The brick identity represented by the entry.</param>
        /// <returns>The configured module entry.</returns>
        private static BrickEntry Entry(string id) => new BrickEntry
        {
            Installed = UpdateStatusTests.Package("1.0.0", new string('a', 40)),
            Catalogue = new CatalogueEntry { id = id, name = "Test module", released = true, version = "1.0.0" }
        };
        /// <summary>Asserts checkbox Action Stops And Resumes With Settings Retained using isolated fixture state.</summary>
        [Test] public void CheckboxActionStopsAndResumesWithSettingsRetained()
        {
            _registry.Settings.SaveJson(_module.Id, "{\"value\":42}");
            _controller.Toggle(_entry, false);
            Assert.That(_controller.ModuleEnabled(_entry), Is.False);
            Assert.That(_module.Stops, Is.EqualTo(1));
            Assert.That(_registry.TryGet<string>(out _), Is.False);
            Assert.That(_registry.Settings.Read(_module.Id).json, Is.EqualTo("{\"value\":42}"));
            _controller.Toggle(_entry, true);
            Assert.That(_registry.TryGet<string>(out _), Is.True);
            Assert.That(_registry.Settings.Read(_module.Id).json, Is.EqualTo("{\"value\":42}"));
            Assert.That(_controller.ActionNoticeHeading, Is.EqualTo("Module enabled"));
        }
        /// <summary>Asserts busy Operation And Core Cannot Be Disabled using isolated fixture state.</summary>
        [Test] public void BusyOperationAndCoreCannotBeDisabled()
        {
            _controller.ExternalBusyReasonForTests = () => "in progress";
            _controller.Toggle(_entry, false);
            Assert.That(_module.Stops, Is.Zero);
            Assert.That(_controller.ModuleEnabled(_entry), Is.True);
            _controller.ExternalBusyReasonForTests = () => null;
            _controller.Toggle(Entry(BrickHost.GodId), false);
            Assert.That(_registry.Settings.Read(BrickHost.GodId).enabled, Is.True);
            Assert.That(_controller.ActionNoticeMessage, Does.Contain("God stays on"));
        }
        /// <summary>Asserts absent Or Unregistered Module Has An Explanation using isolated fixture state.</summary>
        [Test] public void AbsentOrUnregisteredModuleHasAnExplanation()
        {
            var absent = Entry(_module.Id); absent.Installed = null;
            Assert.That(_controller.ModuleToggleUnavailableReason(absent), Does.Contain("Install"));
            Assert.That(_controller.ModuleToggleUnavailableReason(Entry("com.geurts.gameforge.unknown")), Does.Contain("No module lifecycle"));
        }
        /// <summary>Repeated presentation reads avoid disk validation, but lifecycle changes and errors invalidate retained state.</summary>
        [Test] public void PresentationReusesSettingsAndInvalidatesLifecycleAndFailures()
        {
            var window = ScriptableObject.CreateInstance<BrickManagerWindow>();
            var field = typeof(BrickManagerWindow).GetField("_controller", BindingFlags.Instance | BindingFlags.NonPublic);
            ((BrickManagerController)field.GetValue(window)).Dispose(); field.SetValue(window, _controller);
            string path = Path.Combine(_root, _module.Id + ".json");
            try
            {
                _registry.Settings.SaveJson(_module.Id, "{\"description\":\"" + new string('x', 16384) + "\"}");
                int validations = 0;
                _registry.Settings.RegisterValidation(_module.Id, value => validations++);
                var timer = System.Diagnostics.Stopwatch.StartNew();
                for (int index = 0; index < 200; index++) Assert.That(_controller.ModuleEnabled(_entry), Is.True);
                long directTicks = timer.ElapsedTicks;
                Assert.That(validations, Is.EqualTo(200));
                validations = 0; timer.Restart();
                for (int index = 0; index < 200; index++) Assert.That(window.ReadModuleDisplay(_entry).Enabled, Is.True);
                long retainedTicks = timer.ElapsedTicks;
                Assert.That(validations, Is.EqualTo(1), "The menu and catalogue must share one validated settings read.");
                TestContext.WriteLine("200 module preference reads: direct=" + directTicks + "; retained=" + retainedTicks +
                    " stopwatch ticks; frequency=" + System.Diagnostics.Stopwatch.Frequency);
                _registry.SetEnabled(_module.Id, false);
                Assert.That(window.ReadModuleDisplay(_entry).Enabled, Is.False, "Lifecycle changes must invalidate the displayed preference.");
                File.WriteAllText(path, "broken"); window.DashboardChanged();
                Assert.That(window.ReadModuleDisplay(_entry).Error, Does.Contain("Settings were retained unchanged"));
                Assert.That(File.ReadAllText(path), Is.EqualTo("broken"), "Drawing must never repair damaged settings.");
                Assert.That(window.ReadModuleDisplay(_entry).Error, Is.Not.Null);
                File.Delete(path); window.DashboardChanged();
                Assert.That(window.ReadModuleDisplay(_entry).Error, Is.Null);
                Assert.That(window.ReadModuleDisplay(_entry).Enabled, Is.True);
                window.EditorStateChanged();
                for (int index = 0; index < 200; index++) Assert.That(window.EditorStateChanged(), Is.False,
                    "An unchanged idle Unity state must not request repeated dashboard repaints.");
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        /// <summary>Asserts folded Catalogue And Installed Menu Both Expose The Checkbox using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator FoldedCatalogueAndInstalledMenuBothExposeTheCheckbox()
        {
            var window = ScriptableObject.CreateInstance<BrickManagerWindow>();
            var field = typeof(BrickManagerWindow).GetField("_controller", BindingFlags.Instance | BindingFlags.NonPublic);
            ((BrickManagerController)field.GetValue(window)).Dispose(); field.SetValue(window, _controller);
            _controller.Entries.Clear(); _controller.Entries.Add(_entry);
            try
            {
                window.Show(); window.position = new Rect(40, 40, 560, 1000);
                int drawn = 0;
                window.ModuleToggleDrawnForTests = (entry, enabled, available, reason, rect) =>
                {
                    Assert.That(entry, Is.SameAs(_entry)); Assert.That(enabled && available, Is.True);
                    Assert.That(rect.width, Is.GreaterThan(100)); drawn++;
                };
                for (int frame = 0; frame < 30 && drawn < 2; frame++) { window.Repaint(); yield return null; }
                Assert.That(drawn, Is.GreaterThanOrEqualTo(2), "The menu row and collapsed card must both expose the control.");
                Assert.That((System.Collections.Generic.List<string>)typeof(BrickManagerWindow).GetField("_expandedCatalogueEntries", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window), Is.Empty);
            }
            finally { window.Close(); }
        }
    }
}
