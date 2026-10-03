// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Geurts.GameForge.God.Tests
{
    public sealed class ForgeAuthoringValidationTests
    {
        private sealed class Draft : ScriptableObject
        {
            [ForgeSection("First", false), BoxGroup("First/Values", false)] public int Capacity = -1;
            [ForgeSection("Second", false), BoxGroup("Second/Values", false)] public string Description;
        }
        private static ForgeAuthoringObjectResult Validate(Draft draft) => ForgeAuthoringObjectResult.Checked(draft,
            draft.Capacity < 0 ? new[] { new ForgeAuthoringFinding("First", "Capacity", "Use a nonnegative capacity.") } : Array.Empty<ForgeAuthoringFinding>());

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
        }
        [Test]
        public void RepaintReadsReuseResultsAndExplicitDraftCorrectionClearsFinding()
        {
            var draft = ScriptableObject.CreateInstance<Draft>(); int evaluations = 0;
            try
            {
                using (var cache = new ForgeAuthoringValidation(() => { evaluations++; return new[] { Validate(draft) }; }))
                {
                    for (int index = 0; index < 20; index++) Assert.That(cache.Summary("First").FindingCount, Is.EqualTo(1));
                    Assert.That(evaluations, Is.EqualTo(1));
                    draft.Capacity = 10; cache.Invalidate(); cache.Invalidate();
                    Assert.That(evaluations, Is.EqualTo(1), "Invalidation is lazy and coalesced.");
                    Assert.That(cache.Summary("First").Clean, Is.True); Assert.That(evaluations, Is.EqualTo(2));
                }
            }
            finally { Object.DestroyImmediate(draft); }
        }
        [Test]
        public void UnexpectedRuleExceptionRemainsUnavailableAndLogsOncePerEvaluation()
        {
            int evaluations = 0;
            using (var cache = new ForgeAuthoringValidation(() => { evaluations++; throw new InvalidOperationException("Intentional unavailable authoring rule"); }))
            {
                LogAssert.Expect(LogType.Exception, "InvalidOperationException: Intentional unavailable authoring rule");
                Assert.That(cache.Summary().UnavailableObjects, Is.EqualTo(1));
                for (int index = 0; index < 10; index++) Assert.That(cache.Summary().Clean, Is.False);
                Assert.That(evaluations, Is.EqualTo(1));
            }
        }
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
        private sealed class SectionWindow : EditorWindow
        {
            public bool Drawn; public Draft Value;
            private PropertyTree _tree; private ForgeEditorTheme _theme; private ForgeAuthoringValidation _cache;
            private void OnGUI()
            {
                _theme = _theme ?? new ForgeEditorTheme(); _tree = _tree ?? PropertyTree.Create(Value);
                _cache = _cache ?? new ForgeAuthoringValidation(() => new[] { Validate(Value) });
                using (_theme.Scope()) using (ForgeAuthoringPresentation.Scope(_cache, _theme)) _tree.Draw(false);
                Drawn = true;
            }
            private void OnDisable() { _tree?.Dispose(); _cache?.Dispose(); _theme?.Dispose(); }
        }
        [UnityTest]
        public IEnumerator ActualOdinHierarchyDrawsBoxedCollapsedGroupsAtNarrowWidth()
        {
            var draft = ScriptableObject.CreateInstance<Draft>(); var window = ScriptableObject.CreateInstance<SectionWindow>();
            window.Value = draft; window.position = new Rect(20, 20, 420, 600); window.Show();
            try { for (int frame = 0; frame < 10; frame++) { window.Repaint(); yield return null; } Assert.That(window.Drawn, Is.True); }
            finally { window.Close(); Object.DestroyImmediate(draft); }
        }
    }
}
