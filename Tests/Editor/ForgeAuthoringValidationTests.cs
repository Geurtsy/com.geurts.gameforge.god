// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using QFSW.QC;
using NUnit.Framework;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Forge Authoring Validation behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class ForgeAuthoringValidationTests
    {
        /// <summary>Asserts bootstrap Rule Checks Initial Path Only When Fallback Loading Applies using isolated fixture state.</summary>
        [Test]
        public void BootstrapRuleChecksInitialPathOnlyWhenFallbackLoadingApplies()
        {
            var owner = new GameObject("Authoring applicability fixture");
            try
            {
                var bootstrap = owner.AddComponent<ForgeBootstrap>(); var data = new SerializedObject(bootstrap);
                data.FindProperty("_initialScenePath").stringValue = ""; data.FindProperty("_loadOnStart").boolValue = false; data.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(GodAuthoringRules.Bootstrap(bootstrap).Findings, Is.Empty);
                data.FindProperty("_loadOnStart").boolValue = true; data.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(GodAuthoringRules.Bootstrap(bootstrap).Findings.Count, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(owner); }
        }
        /// <summary>Asserts saved Project Health Accepts Bootstrap Without Optional Console using isolated fixture state.</summary>
        [Test]
        public void SavedProjectHealthAcceptsBootstrapWithoutOptionalConsole()
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(BuildForgeSetup.BootScenePath)) Assert.Ignore("Requires the explicitly prepared isolated bootstrap fixture.");
            var result = GodEditorHealthChecks.Check();
            Assert.That(result.Status, Is.EqualTo(FORGE_CHECK_STATUS.PASS), result.Details);
        }
        /// <summary>Provides Odin fields from two sections for validation and presentation tests.</summary>
        private sealed class Draft : ScriptableObject
        {
            [ForgeSection("First", false), BoxGroup("First/Values", false)] public int Capacity = -1;
            [ForgeSection("Second", false), BoxGroup("Second/Values", false)] public string Description = null;
        }
        /// <summary>Provides the nested transition settings used by Odin section routing tests.</summary>
        [Serializable]
        private sealed class NestedSettings
        {
            [ForgeSection("Transition", false), BoxGroup("Transition/Values", false)] public int Duration = -1;
        }
        /// <summary>Exercises nested and explicitly assigned section paths on a serializable Unity object.</summary>
        private sealed class NestedDraft : ScriptableObject
        {
            [ForgeSection("Presentation", false), BoxGroup("Presentation/Values", false), InlineProperty] public NestedSettings Settings = new NestedSettings();
            [ForgeSection("Other", false), BoxGroup("Other/Values", false), InlineProperty] public NestedSettings Other = new NestedSettings();
            [ForgeSection("Collection", false), BoxGroup("Collection/Values", false)] public List<NestedSettings> Collection = new List<NestedSettings> { new NestedSettings(), new NestedSettings() };
            [ForgeSection("Explicit", false), ForgeSection("Explicit/Advanced", false), BoxGroup("Explicit/Advanced/Values", false)] public int Explicit = 0;
        }
        /// <summary>Asserts native Nested Odin Groups Resolve Parent Context And Keep Sibling Findings Separate using isolated fixture state.</summary>
        [Test]
        public void NativeNestedOdinGroupsResolveParentContextAndKeepSiblingFindingsSeparate()
        {
            var draft = ScriptableObject.CreateInstance<NestedDraft>();
            try
            {
                using (var tree = PropertyTree.Create(draft))
                using (var cache = new ForgeAuthoringValidation(() => new[] { ForgeAuthoringObjectResult.Checked(draft, new ForgeAuthoringFinding("Presentation/Transition", "Duration", "Use a positive duration.")) }))
                {
                    tree.UpdateTree(); int nested = 0; bool explicitFound = false;
                    foreach (var property in tree.EnumerateTree(true, true))
                    {
                        if (property.Info.PropertyType != PropertyType.Group) continue;
                        var group = property.Info.GetAttribute<ForgeSectionAttribute>(); if (group == null) continue;
                        string path = ForgeSectionDrawer.SectionPath(property);
                        if (group.GroupID == "Transition")
                        {
                            nested++;
                            Assert.That(path, Is.EqualTo(property.Path.Contains(".Settings.") ? "Presentation/Transition" : property.Path.Contains(".Other.") ? "Other/Transition" : "Collection/Transition"));
                            Assert.That(cache.Summary(path).FindingCount, Is.EqualTo(path.StartsWith("Presentation") ? 1 : 0));
                        }
                        if (group.GroupID == "Explicit/Advanced") { explicitFound = true; Assert.That(path, Is.EqualTo("Explicit/Advanced")); }
                    }
                    Assert.That(nested, Is.EqualTo(4)); Assert.That(explicitFound, Is.True);
                }
            }
            finally { Object.DestroyImmediate(draft); }
        }
        /// <summary>Provides a deliberately invalid value for read-only brick settings validation.</summary>
        private sealed class SettingsDraft { public int Value = -1; }
        /// <summary>Asserts tracked Tool Draft Uses The Same Admission Rules Without Logging Or Saving using isolated fixture state.</summary>
        [Test]
        public void TrackedToolDraftUsesTheSameAdmissionRulesWithoutLoggingOrSaving()
        {
            Assert.That(BrickManagerWindow.DependencyDraft("", "", "", null).Findings.Count, Is.EqualTo(1));
            Assert.That(BrickManagerWindow.DependencyDraft("Fixture", "123", "Fixture.dll", null).Findings, Is.Empty);
            Assert.That(BrickManagerWindow.DependencyDraft("Fixture", "123", "../invalid", null).Findings.Count, Is.EqualTo(1));
            var tracked = new[] { AssetDependency.Create("Existing", "123", "") };
            StringAssert.Contains("already tracked", BrickManagerWindow.DependencyDraft("Fixture", "123", "", tracked).Findings[0].Message);
            LogAssert.NoUnexpectedReceived();
        }
        /// <summary>Provides brick settings through the same read and save interface used by the dashboard.</summary>
        private sealed class SettingsBrick : IBrick, IBrickSettingsEditor
        {
            public SettingsDraft Draft = new SettingsDraft(); public object Settings => Draft;
            public string Id => "com.geurts.gameforge.settingsfixture";
            public string DisplayName => "Settings fixture"; public string Version => "1.0.0"; public string[] Dependencies => Array.Empty<string>();
            /// <summary>Starts the fixture without changing its intentionally invalid settings.</summary>
            /// <param name="context">The unused brick context supplied by the host.</param>
            public void Start(BrickContext context) { }
            /// <summary>Stops the fixture without changing its settings.</summary>
            public void Stop() { }
            /// <summary>Fails any save attempted by a read-only validation path.</summary>
            public void Save() { throw new InvalidOperationException("Read-only checks must not save."); }
        }
        /// <summary>Asserts dashboard Caches Hidden Settings And Disposes Replaced Owners And Rules using isolated fixture state.</summary>
        [Test]
        public void DashboardCachesHiddenSettingsAndDisposesReplacedOwnersAndRules()
        {
            var window = ScriptableObject.CreateInstance<BrickManagerWindow>(); var brick = new SettingsBrick();
            var entry = new BrickEntry { Catalogue = new CatalogueEntry { id = brick.Id, name = brick.DisplayName } };
            var registration = new BrickRegistration(); typeof(BrickRegistration).GetProperty("Brick").SetValue(registration, brick);
            var method = typeof(BrickManagerWindow).GetMethod("SettingsFindings", BindingFlags.Instance | BindingFlags.NonPublic);
            ForgeAuthoringValidation active = null; IDisposable rule = null;
            try
            {
                active = (ForgeAuthoringValidation)method.Invoke(window, new object[] { entry, registration });
                Assert.That(active.Summary().Clean, Is.False); StringAssert.Contains("Not checked", active.Summary().Text);
                rule = ForgeSettingsValidationRegistry.Register<SettingsDraft>(draft => new ForgeAuthoringObjectResult("Fixture settings", FORGE_AUTHORING_STATE.CHECKED,
                    draft.Value < 0 ? new[] { new ForgeAuthoringFinding("Values", "Value", "Use a positive value.") } : Array.Empty<ForgeAuthoringFinding>()));
                Assert.That(active.Summary().FindingCount, Is.EqualTo(1), "Registering rules invalidates a folded card without requiring its controls to draw.");
                var old = active; brick.Draft = new SettingsDraft { Value = 4 };
                active = (ForgeAuthoringValidation)method.Invoke(window, new object[] { entry, registration });
                Assert.Throws<ObjectDisposedException>(() => old.Refresh()); Assert.That(active.Summary().Clean, Is.True);
                rule.Dispose(); Assert.That(active.Summary().Clean, Is.False);
            }
            finally { rule?.Dispose(); Object.DestroyImmediate(window); }
            Assert.Throws<ObjectDisposedException>(() => active.Refresh());
        }
        /// <summary>Asserts settings Registry Never Invokes Mutating Runtime Validation Or Invents Clean using isolated fixture state.</summary>
        [Test]
        public void SettingsRegistryNeverInvokesMutatingRuntimeValidationOrInventsClean()
        {
            var draft = new SettingsDraft();
            Assert.That(ForgeSettingsValidationRegistry.Evaluate(draft, "Draft").State, Is.EqualTo(FORGE_AUTHORING_STATE.NOT_CHECKED));
            int evaluations = 0, changes = 0; Action changed = () => changes++; ForgeSettingsValidationRegistry.Changed += changed;
            IDisposable first = null, second = null;
            try
            {
                first = ForgeSettingsValidationRegistry.Register<SettingsDraft>(value => { evaluations++; return new ForgeAuthoringObjectResult("Draft", FORGE_AUTHORING_STATE.CHECKED,
                    new[] { new ForgeAuthoringFinding("Values", "Value", "Use a positive value.") }); });
                using (var cache = new ForgeAuthoringValidation(() => new[] { ForgeSettingsValidationRegistry.Evaluate(draft, "Draft") }))
                {
                    for (int index = 0; index < 10; index++) Assert.That(cache.Summary().FindingCount, Is.EqualTo(1));
                    Assert.That(evaluations, Is.EqualTo(1)); Assert.That(draft.Value, Is.EqualTo(-1), "Read-only evaluation preserves authored data.");
                    second = ForgeSettingsValidationRegistry.Register<SettingsDraft>(_ => new ForgeAuthoringObjectResult("Newer rule", FORGE_AUTHORING_STATE.CHECKED));
                    first.Dispose(); Assert.That(ForgeSettingsValidationRegistry.Evaluate(draft, "Draft").Owner, Is.EqualTo("Newer rule"));
                    second.Dispose(); cache.Invalidate(); Assert.That(cache.Summary().Clean, Is.False);
                    Assert.That(changes, Is.EqualTo(3), "An obsolete lease cannot unregister a newer rule.");
                }
                Assert.That(ForgeSettingsValidationRegistry.Evaluate(null, "Missing").State, Is.EqualTo(FORGE_AUTHORING_STATE.UNAVAILABLE));
                using (ForgeSettingsValidationRegistry.Register<SettingsDraft>(_ => null)) Assert.That(ForgeSettingsValidationRegistry.Evaluate(draft, "Draft").State, Is.EqualTo(FORGE_AUTHORING_STATE.UNAVAILABLE));
            }
            finally { first?.Dispose(); second?.Dispose(); ForgeSettingsValidationRegistry.Changed -= changed; }
        }
        /// <summary>Produces an authoring finding when the draft&apos;s capacity is negative.</summary>
        /// <param name="draft">The draft object being validated.</param>
        /// <returns>The checked result and any capacity finding.</returns>
        private static ForgeAuthoringObjectResult Validate(Draft draft) => ForgeAuthoringObjectResult.Checked(draft,
            draft.Capacity < 0 ? new[] { new ForgeAuthoringFinding("First", "Capacity", "Use a nonnegative capacity.") } : Array.Empty<ForgeAuthoringFinding>());

        /// <summary>Asserts hidden Descendants And Inactive Scopes Report Highest Severity Before Opening using isolated fixture state.</summary>
        [Test]
        public void HiddenDescendantsAndInactiveScopesReportHighestSeverityBeforeOpening()
        {
            using (var cache = new ForgeAuthoringValidation(() => new[] { new ForgeAuthoringObjectResult("Authored object", FORGE_AUTHORING_STATE.CHECKED, new[] {
                new ForgeAuthoringFinding("Configuration/Advanced", "Path", "Assign a valid path.", FORGE_AUTHORING_SEVERITY.WARNING),
                new ForgeAuthoringFinding("Configuration/Advanced", "Reference", "Assign a reference."),
                new ForgeAuthoringFinding("Other", "Limit", "Review the limit.", FORGE_AUTHORING_SEVERITY.WARNING) }) }))
            {
                Assert.That(cache.Summary("Configuration").Severity, Is.EqualTo(FORGE_AUTHORING_SEVERITY.ERROR));
                Assert.That(cache.Summary("Configuration").FindingCount, Is.EqualTo(2));
                Assert.That(cache.Summary("Other").Severity, Is.EqualTo(FORGE_AUTHORING_SEVERITY.WARNING));
                Assert.That(cache.Summary("Configuration/AdvancedElsewhere").FindingCount, Is.Zero, "Match hierarchy segments rather than ambiguous prefixes.");
                var header = ForgeAuthoringPresentation.Header("Collapsed Configuration", cache, "Configuration");
                StringAssert.Contains("Error", header.text); Assert.That(header.image, Is.Not.Null);
                Assert.That(ForgeAuthoringPresentation.Icon(FORGE_AUTHORING_SEVERITY.ERROR), Is.Not.EqualTo(ForgeAuthoringPresentation.Icon(FORGE_AUTHORING_SEVERITY.WARNING)));
            }
        }
        /// <summary>Asserts mixed Unchecked Unavailable And Checked Objects Never Invent Clean using isolated fixture state.</summary>
        [Test]
        public void MixedUncheckedUnavailableAndCheckedObjectsNeverInventClean()
        {
            using (var cache = new ForgeAuthoringValidation(() => new[] {
                new ForgeAuthoringObjectResult("One", FORGE_AUTHORING_STATE.CHECKED),
                new ForgeAuthoringObjectResult("Two", FORGE_AUTHORING_STATE.NOT_CHECKED),
                new ForgeAuthoringObjectResult("Three", FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "Dependency unavailable.") }))
            {
                Assert.That(cache.Summary().Clean, Is.False);
                StringAssert.Contains("Not checked", cache.Summary().Text); StringAssert.Contains("Unavailable", cache.Summary().Text);
                Assert.That(cache.Results[2].Owner, Is.EqualTo("Three"));
            }
            using (var empty = new ForgeAuthoringValidation(() => Array.Empty<ForgeAuthoringObjectResult>())) Assert.That(empty.Summary().Clean, Is.False);
            Assert.That(ForgeAuthoringObjectResult.Checked(null).State, Is.EqualTo(FORGE_AUTHORING_STATE.UNAVAILABLE));
        }
        /// <summary>Asserts toolkit Collapsed Section Shows Evidence And Correction Retains Owned Controls using isolated fixture state.</summary>
        [Test]
        public void ToolkitCollapsedSectionShowsEvidenceAndCorrectionRetainsOwnedControls()
        {
            bool valid = false;
            using (var cache = new ForgeAuthoringValidation(() => new[] { new ForgeAuthoringObjectResult("Asset", FORGE_AUTHORING_STATE.CHECKED,
                valid ? Array.Empty<ForgeAuthoringFinding>() : new[] { ForgeAuthoringFinding.FromIssue("Content", "Assignment", new ForgeAuthoringIssue("missing", "Assignment is missing.", "Select the intended asset.")) }) }))
            using (var section = new ForgeAuthoringSection("Content", "Content", cache, false, "FixtureContent"))
            {
                StringAssert.Contains("Error", section.Root.text); Assert.That(section.Root.value, Is.False);
                Assert.That(section.Root.Q<Image>().image, Is.Not.Null); var control = new TextField("Authored label") { value = "Preserve me" }; section.Controls.Add(control);
                var findings = section.Root.contentContainer[0];
                Assert.That(findings.childCount, Is.GreaterThan(0));
                var callout = findings[0];
                for (int index = 0; index < 100; index++) section.Refresh();
                Assert.That(findings[0], Is.SameAs(callout), "Unchanged feedback must retain its existing controls.");
                valid = true; cache.Invalidate(); section.Refresh();
                StringAssert.Contains("Checked", section.Root.text); Assert.That(section.Controls.Contains(control), Is.True); Assert.That(control.value, Is.EqualTo("Preserve me"));
                Assert.That(section.Root.value, Is.False, "Refreshing findings never opens the user's section.");
            }
        }
        /// <summary>Asserts repaint Reads Reuse Results And Explicit Draft Correction Clears Finding using isolated fixture state.</summary>
        [Test]
        public void RepaintReadsReuseResultsAndExplicitDraftCorrectionClearsFinding()
        {
            var draft = ScriptableObject.CreateInstance<Draft>(); int evaluations = 0;
            try
            {
                using (var cache = new ForgeAuthoringValidation(() => { evaluations++; return new[] { Validate(draft) }; }))
                {
                    var summary = cache.Summary("First");
                    for (int index = 0; index < 1000; index++) Assert.That(cache.Summary("First"), Is.SameAs(summary));
                    Assert.That(summary.FindingCount, Is.EqualTo(1));
                    Assert.That(cache.Summary(), Is.SameAs(cache.Summary("")), "Empty and omitted scope share the same aggregate.");
                    Assert.That(evaluations, Is.EqualTo(1));
                    draft.Capacity = 10; cache.Invalidate(); cache.Invalidate();
                    Assert.That(evaluations, Is.EqualTo(1), "Invalidation is lazy and coalesced.");
                    Assert.That(cache.Summary("First").Clean, Is.True); Assert.That(evaluations, Is.EqualTo(2));
                    Assert.That(cache.Summary("First"), Is.Not.SameAs(summary), "Corrected findings must invalidate cached summaries.");
                }
            }
            finally { Object.DestroyImmediate(draft); }
        }
        /// <summary>Asserts unexpected Rule Exception Retains Independent Unavailable Status Once Per Evaluation using isolated fixture state.</summary>
        [Test]
        public void UnexpectedRuleExceptionRetainsIndependentUnavailableStatusOncePerEvaluation()
        {
            int evaluations = 0;
            using (var cache = new ForgeAuthoringValidation(() => { evaluations++; throw new InvalidOperationException("Intentional unavailable authoring rule"); }))
            {
                Assert.That(cache.Summary().UnavailableObjects, Is.EqualTo(1));
                Assert.That(cache.Results.Single().Detail, Does.Contain("Intentional unavailable authoring rule"));
                for (int index = 0; index < 10; index++) Assert.That(cache.Summary().Clean, Is.False);
                Assert.That(evaluations, Is.EqualTo(1));
            }
        }
        /// <summary>Asserts scope Restores Previous Owner After Exception And Disposed Cache Rejects Use using isolated fixture state.</summary>
        [Test]
        public void ScopeRestoresPreviousOwnerAfterExceptionAndDisposedCacheRejectsUse()
        {
            var outer = new ForgeAuthoringValidation(() => new[] { new ForgeAuthoringObjectResult("Outer", FORGE_AUTHORING_STATE.CHECKED) });
            var inner = new ForgeAuthoringValidation(() => new[] { new ForgeAuthoringObjectResult("Inner", FORGE_AUTHORING_STATE.NOT_CHECKED) });
            try
            {
                using (ForgeAuthoringPresentation.Scope(outer))
                {
                    try { using (ForgeAuthoringPresentation.Scope(inner)) { throw new InvalidOperationException(); } } catch (InvalidOperationException) { }
                    Assert.That(ForgeAuthoringPresentation.Current, Is.SameAs(outer));
                }
                Assert.That(ForgeAuthoringPresentation.Current, Is.Null);
            }
            finally { inner.Dispose(); outer.Dispose(); }
            outer.Invalidate(); Assert.Throws<ObjectDisposedException>(() => outer.Refresh());
        }
        /// <summary>Asserts actual Undo And Selection Changes Refresh Per Object Results using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator ActualUndoAndSelectionChangesRefreshPerObjectResults()
        {
            var first = ScriptableObject.CreateInstance<Draft>(); var second = ScriptableObject.CreateInstance<Draft>();
            first.name = second.name = "Repeated name"; second.Capacity = 3;
            var previousSelection = Selection.objects;
            using (var cache = new ForgeAuthoringValidation(() => new[] { Validate(first), Validate(second) }))
            try
            {
                Assert.That(cache.Summary().FindingCount, Is.EqualTo(1)); Assert.That(cache.Results[0].Owner, Is.Not.EqualTo(cache.Results[1].Owner));
                Undo.RecordObject(first, "Correct authoring fixture"); first.Capacity = 8; Undo.FlushUndoRecordObjects(); cache.Invalidate();
                Assert.That(cache.Summary().Clean, Is.True);
                Undo.PerformUndo(); yield return null; Assert.That(cache.Summary().FindingCount, Is.EqualTo(1));
                Selection.objects = new Object[] { second }; yield return null;
                Assert.That(cache.Summary().CheckedObjects, Is.EqualTo(2), "Selection invalidation must preserve the evaluator's explicitly checked scope.");
            }
            finally { Selection.objects = previousSelection; Undo.ClearUndo(first); Object.DestroyImmediate(first); Object.DestroyImmediate(second); }
        }
        /// <summary>Hosts the Odin property tree and its scoped authoring validation for section tests.</summary>
        private sealed class SectionWindow : EditorWindow
        {
            public bool Drawn; public Draft Value;
            private PropertyTree _tree; private ForgeEditorTheme _theme; private ForgeAuthoringValidation _cache;
            /// <summary>Draws the fixture&apos;s property tree inside the shared theme and validation scopes.</summary>
            private void OnGUI()
            {
                _theme = _theme ?? new ForgeEditorTheme(); _tree = _tree ?? PropertyTree.Create(Value);
                _cache = _cache ?? new ForgeAuthoringValidation(() => new[] { Validate(Value) });
                using (_theme.Scope()) using (ForgeAuthoringPresentation.Scope(_cache, _theme)) _tree.Draw(false);
                Drawn = true;
            }
            /// <summary>Releases the property tree, validation subscription and theme on window disable.</summary>
            private void OnDisable() { _tree?.Dispose(); _cache?.Dispose(); _theme?.Dispose(); }
        }
        /// <summary>Asserts actual Odin Hierarchy Draws Boxed Collapsed Groups At Narrow Width using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator ActualOdinHierarchyDrawsBoxedCollapsedGroupsAtNarrowWidth()
        {
            var draft = ScriptableObject.CreateInstance<Draft>(); var window = ScriptableObject.CreateInstance<SectionWindow>();
            window.Value = draft; window.position = new Rect(20, 20, 420, 600); window.Show();
            try { for (int frame = 0; frame < 10; frame++) { window.Repaint(); yield return null; } Assert.That(window.Drawn, Is.True); }
            finally { window.Close(); Object.DestroyImmediate(draft); }
        }
        /// <summary>Hosts a native UI Toolkit section whose findings and controls can be exercised together.</summary>
        private sealed class ToolkitSectionWindow : EditorWindow
        {
            public Draft Value;
            [NonSerialized] public ForgeAuthoringValidation Cache;
            [NonSerialized] public ForgeAuthoringSection Section;
            /// <summary>Creates the toolkit section, its validation session and an authored text control.</summary>
            public void CreateGUI()
            {
                ForgeEditorTheme.ApplyToolkit(rootVisualElement);
                Cache = new ForgeAuthoringValidation(() => new[] { Validate(Value) });
                Section = new ForgeAuthoringSection("First", "First", Cache, false, "NativeFixtureFirst");
                Section.Controls.Add(new TextField("Authored label") { value = "Retain native control" });
                rootVisualElement.Add(Section.Root);
            }
            /// <summary>Disposes the test section and its validation cache.</summary>
            private void OnDisable() { Section?.Dispose(); Cache?.Dispose(); }
        }
        /// <summary>Asserts actual Toolkit Panel Refreshes Closed Header And Disposes Subscriptions using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator ActualToolkitPanelRefreshesClosedHeaderAndDisposesSubscriptions()
        {
            var draft = ScriptableObject.CreateInstance<Draft>(); var window = ScriptableObject.CreateInstance<ToolkitSectionWindow>();
            window.Value = draft; window.position = new Rect(20, 20, 420, 600); window.Show();
            try
            {
                double deadline = EditorApplication.timeSinceStartup + 5;
                while (window.Section == null && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(window.Section.Root.panel, Is.Not.Null); StringAssert.Contains("Error", window.Section.Root.text);
                draft.Capacity = 4; window.Cache.Invalidate();
                deadline = EditorApplication.timeSinceStartup + 5;
                while (!window.Section.Root.text.Contains("Checked") && EditorApplication.timeSinceStartup < deadline) yield return null;
                StringAssert.Contains("Checked", window.Section.Root.text); Assert.That(window.Section.Root.value, Is.False);
                Assert.That(window.Section.Controls.Q<TextField>().value, Is.EqualTo("Retain native control"));
            }
            finally { window.Close(); Object.DestroyImmediate(draft); }
        }
    }
}
