// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Dependency behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class DependencyTests
    {
        private string _root;
        private DependencyList _list;
        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp] public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "GeurtsDependencies-" + Guid.NewGuid().ToString("N"));
            _list = new DependencyList(new BrickSettingsStore(_root));
        }
        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        [TearDown] public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        /// <summary>Asserts built Ins Are Present Without Creating Settings using isolated fixture state.</summary>
        [Test] public void BuiltInsArePresentWithoutCreatingSettings()
        {
            Assert.That(_list.Read().Select(item => item.productId), Is.EquivalentTo(new long[] { 89041, 211046 }));
            Assert.That(_list.Read().All(item => item.Required), Is.True);
            Assert.That(Directory.Exists(_root), Is.False);
        }
        /// <summary>Asserts accepts Real Store Links And Product Ids using isolated fixture state.</summary>
        /// <param name="source">Caller-supplied string input selecting the source for this operation.</param>
        [TestCase("89041")]
        [TestCase("https://assetstore.unity.com/packages/tools/utilities/odin-inspector-and-serializer-89041")]
        [TestCase("https://marketplace.unity.com/packages/tools/utilities/odin-inspector-and-serializer-89041?locale=en-US")]
        public void AcceptsRealStoreLinksAndProductIds(string source)
        {
            var dependency = AssetDependency.Create(" Odin ", source, "Sirenix.OdinInspector.Editor.dll");
            Assert.That(dependency.productId, Is.EqualTo(89041)); Assert.That(dependency.name, Is.EqualTo("Odin"));
            Assert.That(dependency.assemblyName, Is.EqualTo("Sirenix.OdinInspector.Editor"));
        }
        /// <summary>Asserts invalid Sources Cannot Enter The List using isolated fixture state.</summary>
        /// <param name="source">Caller-supplied string input selecting the source for this operation.</param>
        [TestCase("https://example.com/tool-89041")]
        [TestCase("https://assetstore.unity.com.evil.example/tool-89041")]
        [TestCase("file:///89041")]
        [TestCase("-1")]
        [TestCase("9223372036854775807")]
        [TestCase("https://assetstore.unity.com/packages/tools")]
        public void InvalidSourcesCannotEnterTheList(string source) => Assert.Throws<ArgumentException>(() => AssetDependency.Create("Tool", source, ""));

        /// <summary>Asserts custom Tracking Survives Reload And Untrack Preserves Other Settings using isolated fixture state.</summary>
        [Test] public void CustomTrackingSurvivesReloadAndUntrackPreservesOtherSettings()
        {
            var store = new BrickSettingsStore(_root);
            store.Save("com.geurts.gameforge.example", new Value { text = "preserve me" });
            string otherPath = Path.Combine(_root, "com.geurts.gameforge.example.json");
            string other = File.ReadAllText(otherPath);
            _list.Add(AssetDependency.Create("Future Tool", "123456", "Vendor.FutureTool"));
            var reloaded = new DependencyList(new BrickSettingsStore(_root));
            Assert.That(reloaded.Read().Single(item => item.productId == 123456).assemblyName, Is.EqualTo("Vendor.FutureTool"));
            reloaded.Remove(123456);
            Assert.That(_list.Read().Length, Is.EqualTo(2)); Assert.That(File.ReadAllText(otherPath), Is.EqualTo(other));
            Assert.That(store.Read(BrickHost.GodId).enabled, Is.True);
        }
        [Serializable] private sealed class Value { public string text; }

        /// <summary>Asserts duplicate Entries And Removal Of Required Tools Are Rejected using isolated fixture state.</summary>
        [Test] public void DuplicateEntriesAndRemovalOfRequiredToolsAreRejected()
        {
            Assert.Throws<ArgumentException>(() => _list.Add(AssetDependency.Create("Duplicate", "89041", "")));
            Assert.Throws<InvalidOperationException>(() => _list.Remove(211046));
            Assert.That(_list.Read().Length, Is.EqualTo(2)); Assert.That(Directory.Exists(_root), Is.False);
        }
        /// <summary>Asserts malformed Settings Are Reported Without Overwriting Them using isolated fixture state.</summary>
        [Test] public void MalformedSettingsAreReportedWithoutOverwritingThem()
        {
            var store = new BrickSettingsStore(_root); Assert.Throws<InvalidDataException>(() => store.Save(BrickHost.GodId, new GodDependencySettings { dependencies = new List<AssetDependency> { null } }));
            Assert.That(Directory.Exists(_root), Is.False);
            Directory.CreateDirectory(_root);
            string path = Path.Combine(_root, BrickHost.GodId + ".json");
            File.WriteAllText(path, JsonUtility.ToJson(new BrickSettingsRecord { id = BrickHost.GodId, json = "{\"dependencies\":[null]}" }));
            string original = File.ReadAllText(path);
            Assert.Throws<InvalidDataException>(() => _list.Read()); Assert.That(File.ReadAllText(path), Is.EqualTo(original));
        }
        /// <summary>Asserts downloaded Does Not Mean Installed Or Purchased using isolated fixture state.</summary>
        [Test] public void DownloadedDoesNotMeanInstalledOrPurchased()
        {
            var status = new DependencyStatus { Downloaded = true, DownloadedVersion = "2.6.7" };
            Assert.That(status.Installed, Is.False); Assert.That(status.Installation, Is.EqualTo("Not installed")); Assert.That(status.CanImport, Is.False);
            status.Ownership = ASSET_OWNERSHIP.PURCHASED; Assert.That(status.CanImport, Is.True);
            status.Downloaded = false; Assert.That(status.CanImport, Is.False);
            status.ImportedAssets = true; Assert.That(status.Installation, Does.Contain("assembly missing"));
        }
        /// <summary>Asserts unknown Failed And Absent Ownership Never Permit Import using isolated fixture state.</summary>
        [Test] public void UnknownFailedAndAbsentOwnershipNeverPermitImport()
        {
            foreach (ASSET_OWNERSHIP ownership in Enum.GetValues(typeof(ASSET_OWNERSHIP)))
            {
                var status = new DependencyStatus { Downloaded = true, Installed = true, Ownership = ownership };
                Assert.That(status.CanImport, Is.EqualTo(ownership == ASSET_OWNERSHIP.PURCHASED), ownership.ToString());
            }
            Assert.That(new DependencyStatus { Ownership = ASSET_OWNERSHIP.UNAVAILABLE }.PurchaseLabel, Does.Not.Contain("Not found"));
        }
        private sealed class Purchases { public object[] list; }
        private sealed class Purchase { public long productId; }
        /// <summary>Asserts ownership Parser Distinguishes Empty Purchase List From Malformed Response using isolated fixture state.</summary>
        [Test] public void OwnershipParserDistinguishesEmptyPurchaseListFromMalformedResponse()
        {
            Assert.That(UnityAssetStoreBridge.PurchasedIds(new Purchases { list = Array.Empty<object>() }), Is.Empty);
            Assert.That(UnityAssetStoreBridge.PurchasedIds(new Purchases { list = new object[] { new Purchase { productId = 89041 } } }), Is.EquivalentTo(new[] { 89041L }));
            Assert.Throws<InvalidDataException>(() => UnityAssetStoreBridge.PurchasedIds(null));
            Assert.Throws<InvalidDataException>(() => UnityAssetStoreBridge.PurchasedIds(new Purchases()));
            Assert.Throws<InvalidDataException>(() => UnityAssetStoreBridge.PurchasedIds(new Purchases { list = new object[] { new object() } }));
        }
        /// <summary>Asserts native Unity Adapter Reads Real Installed Tools And Rejects Unverified Import using isolated fixture state.</summary>
        [Test] public void NativeUnityAdapterReadsRealInstalledToolsAndRejectsUnverifiedImport()
        {
            using (var bridge = new UnityAssetStoreBridge())
            {
                bridge.Refresh();
                foreach (var dependency in _list.Read())
                {
                    var status = bridge.Read(dependency);
                    Assert.That(status.Installed, Is.True, dependency.name);
                    Assert.That(status.Message, Is.Null, "Installed Unity metadata APIs must work in the supported test Editor.");
                    Assert.That(status.Ownership, Is.EqualTo(ASSET_OWNERSHIP.NOT_CHECKED));
                    Assert.Throws<InvalidOperationException>(() => bridge.Import(dependency));
                }
            }
        }
        /// <summary>Asserts native Purchase Queries Include Tracked Ids And Support Hidden Purchases using isolated fixture state.</summary>
        [Test] public void NativePurchaseQueriesIncludeTrackedIdsAndSupportHiddenPurchases()
        {
            using (var bridge = new UnityAssetStoreBridge())
            {
                var ids = new long[] { 89041, 211046 };
                object query = bridge.PurchaseQuery(ids, true);
                Assert.That(((IEnumerable)UnityAssetStoreBridge.Member(query, "productIds")).Cast<long>(), Is.EquivalentTo(ids));
                Assert.That(Convert.ToInt64(UnityAssetStoreBridge.Member(query, "limit")), Is.EqualTo(ids.Length));
                Assert.That(query.ToString(), Does.Contain("hidden").IgnoreCase);
            }
        }
        /// <summary>Asserts real Odin Window Draws Both Dependency Cards At Minimum Width using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator RealOdinWindowDrawsBothDependencyCardsAtMinimumWidth()
        {
            var window = EditorWindow.GetWindow<BrickManagerWindow>(); window.position = new Rect(40, 40, 560, 900); window.Show();
            typeof(BrickManagerWindow).GetField("_expandedDependencies", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(window, true);
            var drawn = new HashSet<long>();
            window.DependencyDrawnForTests = (dependency, status) => { drawn.Add(dependency.productId); Assert.That(status.Installed, Is.True); };
            try
            {
                for (int frame = 0; frame < 40 && drawn.Count < 2; frame++) { window.Repaint(); yield return null; }
                Assert.That(drawn, Is.SupersetOf(new long[] { 89041, 211046 }));
                LogAssert.NoUnexpectedReceived();
            }
            finally { window.Close(); }
        }

        /// <summary>Exercises a restored window with an incomplete style cache, including newly added styles.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator DocumentationCardSurvivesPartiallyRestoredStyles()
        {
            var window = EditorWindow.GetWindow<BrickManagerWindow>();
            window.position = new Rect(40, 40, 560, 900); window.Show();
            typeof(BrickManagerWindow).GetField("_expandedCatalogueEntries", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(window, new List<string> { BrickHost.DocumentationId });
            int draws = 0;
            window.DocumentationContentDrawnForTests = (status, enabled, rect) => draws++;
            try
            {
                for (int frame = 0; frame < 60 && draws == 0; frame++) { window.Repaint(); yield return null; }
                Assert.That(draws, Is.GreaterThan(0), "The God-owned Commandments card must finish drawing before simulating a reload.");
                // A restored window can retain some styles while a newly introduced style is absent.
                foreach (string name in new[] { "_dependency", "_body", "_small", "_card", "_section" })
                {
                    var field = typeof(BrickManagerWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                    field.SetValue(window, null);
                    int previous = draws;
                    for (int frame = 0; frame < 60 && draws == previous; frame++) { window.Repaint(); yield return null; }
                    Assert.That(field.GetValue(window), Is.Not.Null, name + " must be rebuilt even when other styles survived.");
                    Assert.That(draws, Is.GreaterThan(previous), "The complete documentation card must draw after losing " + name);
                    LogAssert.NoUnexpectedReceived();
                }
            }
            finally { window.Close(); }
        }
    }
}
