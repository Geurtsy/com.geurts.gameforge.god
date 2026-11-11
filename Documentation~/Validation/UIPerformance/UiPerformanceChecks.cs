// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using Geurts.GameForge.Audio.Editor;
using Geurts.GameForge.ObjectPooling;
using Geurts.GameForge.ObjectPooling.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

/// <summary>Nonvisual checks for shared feedback reuse and owner invalidation; never shows a window or starts playback.</summary>
public sealed class UiPerformanceChecks
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    /// <summary>Returns one private view field for isolated lifecycle verification.</summary>
    private static object Field(object owner, string name) => owner.GetType().GetField(name, PrivateInstance).GetValue(owner);
    /// <summary>Invokes a read-only view refresh without dispatching a user operation.</summary>
    private static void Call(object owner, string name) => owner.GetType().GetMethod(name, PrivateInstance).Invoke(owner, null);

    /// <summary>Measures steady summary allocations separately from assertions and retains correction semantics.</summary>
    [Test]
    public void SharedSummaryReusesAllocationFreeSnapshotUntilInvalidated()
    {
        bool valid = false; int evaluations = 0;
        using (var cache = new ForgeAuthoringValidation(() =>
        {
            evaluations++;
            return new[] { new ForgeAuthoringObjectResult("Fixture", FORGE_AUTHORING_STATE.CHECKED,
                valid ? Array.Empty<ForgeAuthoringFinding>() : new[] { new ForgeAuthoringFinding("Settings/Nested", "Value", "Choose a value.") }) };
        }))
        {
            var initial = cache.Summary("Settings");
            for (int index = 0; index < 100; index++) cache.Summary("Settings");
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int index = 0; index < 10000; index++) cache.Summary("Settings");
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.Zero);
            Assert.That(evaluations, Is.EqualTo(1));
            Assert.That(initial.FindingCount, Is.EqualTo(1));
            valid = true; cache.Invalidate();
            Assert.That(cache.Summary("Settings").Clean, Is.True);
            Assert.That(cache.Summary("Settings"), Is.Not.SameAs(initial));
            File.WriteAllText("C:/gf-uiperf-e/summary-allocation.json", "{\"queries\":10000,\"allocatedBytes\":" + allocated + ",\"evaluationsBeforeCorrection\":1}");
        }
    }

    /// <summary>Checks idle tab refreshes retain navigation and actual invalidation refreshes it again.</summary>
    [Test]
    public void AudioNavigationRefreshesOnlyAfterFindingsOrTabChanges()
    {
        var window = ScriptableObject.CreateInstance<AudioWindow>();
        try
        {
            window.CreateGUI(); Call(window, "RefreshTabs");
            Assert.That(Field(window, "_navigationDirty"), Is.False);
            var tab = window.rootVisualElement.Q<Button>("audio_tab_0");
            Assert.That(tab, Is.Not.Null); string text = tab.text;
            for (int index = 0; index < 100; index++) Call(window, "RefreshTabs");
            Assert.That(tab.text, Is.EqualTo(text));
            Call(window, "Invalidate"); Assert.That(Field(window, "_navigationDirty"), Is.True);
            Call(window, "RefreshTabs"); Assert.That(Field(window, "_navigationDirty"), Is.False);
        }
        finally { Object.DestroyImmediate(window); }
    }

    /// <summary>Checks search retains the inventory and explicit source changes refresh it without moving assets.</summary>
    [Test]
    public void PoolBrowserRetainsSearchInventoryAndRefreshesCreatedRemovedAssets()
    {
        const string folder = "Assets/__UiPerformanceFixture";
        Assert.That(AssetDatabase.IsValidFolder(folder), Is.False);
        AssetDatabase.CreateFolder("Assets", "__UiPerformanceFixture");
        var window = ScriptableObject.CreateInstance<ObjectPoolingWindow>();
        try
        {
            var definition = ObjectPoolAuthoring.Draft();
            definition.hideFlags = HideFlags.None;
            AssetDatabase.CreateAsset(definition, folder + "/DATA_ObjectPooling_Fixture.asset");
            window.CreateGUI();
            var values = (IList)Field(window, "_definitions"); int initial = values.Count;
            Assert.That(initial, Is.GreaterThanOrEqualTo(1));
            typeof(ObjectPoolingWindow).GetField("_search", PrivateInstance).SetValue(window, "no_such_pool");
            for (int index = 0; index < 100; index++) Call(window, "RefreshList");
            Assert.That(Field(window, "_definitions"), Is.SameAs(values));
            Assert.That(Field(window, "_definitionsDirty"), Is.False);
            Assert.That(values.Count, Is.EqualTo(initial));
            var added = ObjectPoolAuthoring.Draft(); added.hideFlags = HideFlags.None;
            AssetDatabase.CreateAsset(added, folder + "/DATA_ObjectPooling_Added.asset");
            Call(window, "DefinitionsChanged"); Assert.That(values.Count, Is.EqualTo(initial + 1));
            AssetDatabase.DeleteAsset(folder + "/DATA_ObjectPooling_Added.asset");
            Call(window, "DefinitionsChanged"); Assert.That(values.Count, Is.EqualTo(initial));
        }
        finally { Object.DestroyImmediate(window); AssetDatabase.DeleteAsset(folder); }
    }
}
