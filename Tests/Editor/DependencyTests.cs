// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
    public sealed class DependencyTests
    {
        private string _root;
        private DependencyList _list;
        [SetUp] public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "GeurtsDependencies-" + Guid.NewGuid().ToString("N"));
            _list = new DependencyList(new BrickSettingsStore(_root));
        }
        [TearDown] public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        [Test] public void BuiltInsArePresentWithoutCreatingSettings()
        {
            Assert.That(_list.Read().Select(item => item.productId), Is.EquivalentTo(new long[] { 89041, 211046 }));
            Assert.That(_list.Read().All(item => item.Required), Is.True);
            Assert.That(Directory.Exists(_root), Is.False);
        }
        [TestCase("89041")]
        [TestCase("https://assetstore.unity.com/packages/tools/utilities/odin-inspector-and-serializer-89041")]
        [TestCase("https://marketplace.unity.com/packages/tools/utilities/odin-inspector-and-serializer-89041?locale=en-US")]
        public void AcceptsRealStoreLinksAndProductIds(string source)
        {
            var dependency = AssetDependency.Create(" Odin ", source, "Sirenix.OdinInspector.Editor.dll");
            Assert.That(dependency.productId, Is.EqualTo(89041)); Assert.That(dependency.name, Is.EqualTo("Odin"));
            Assert.That(dependency.assemblyName, Is.EqualTo("Sirenix.OdinInspector.Editor"));
        }
        [TestCase("https://example.com/tool-89041")]
        [TestCase("https://assetstore.unity.com.evil.example/tool-89041")]
        [TestCase("file:///89041")]
        [TestCase("-1")]
        [TestCase("9223372036854775807")]
        [TestCase("https://assetstore.unity.com/packages/tools")]
        public void InvalidSourcesCannotEnterTheList(string source) => Assert.Throws<ArgumentException>(() => AssetDependency.Create("Tool", source, ""));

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

        [Test] public void DuplicateEntriesAndRemovalOfRequiredToolsAreRejected()
        {
            Assert.Throws<ArgumentException>(() => _list.Add(AssetDependency.Create("Duplicate", "89041", "")));
            Assert.Throws<InvalidOperationException>(() => _list.Remove(211046));
            Assert.That(_list.Read().Length, Is.EqualTo(2)); Assert.That(Directory.Exists(_root), Is.False);
        }
        [Test] public void MalformedSettingsAreReportedWithoutOverwritingThem()
        {
            var store = new BrickSettingsStore(_root); store.Save(BrickHost.GodId, new GodDependencySettings { dependencies = new List<AssetDependency> { null } });
            string path = Path.Combine(_root, BrickHost.GodId + ".json"), original = File.ReadAllText(path);
            Assert.Throws<InvalidDataException>(() => _list.Read()); Assert.That(File.ReadAllText(path), Is.EqualTo(original));
        }
        [Test] public void DownloadedDoesNotMeanInstalledOrPurchased()
        {
            var status = new DependencyStatus { Downloaded = true, DownloadedVersion = "2.6.7" };
            Assert.That(status.Installed, Is.False); Assert.That(status.Installation, Is.EqualTo("Not installed")); Assert.That(status.CanImport, Is.False);
            status.Ownership = ASSET_OWNERSHIP.PURCHASED; Assert.That(status.CanImport, Is.True);
            status.Downloaded = false; Assert.That(status.CanImport, Is.False);
            status.ImportedAssets = true; Assert.That(status.Installation, Does.Contain("assembly missing"));
        }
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
        [Test] public void OwnershipParserDistinguishesEmptyPurchaseListFromMalformedResponse()
        {
            Assert.That(UnityAssetStoreBridge.PurchasedIds(new Purchases { list = Array.Empty<object>() }), Is.Empty);
            Assert.That(UnityAssetStoreBridge.PurchasedIds(new Purchases { list = new object[] { new Purchase { productId = 89041 } } }), Is.EquivalentTo(new[] { 89041L }));
            Assert.Throws<InvalidDataException>(() => UnityAssetStoreBridge.PurchasedIds(null));
            Assert.Throws<InvalidDataException>(() => UnityAssetStoreBridge.PurchasedIds(new Purchases()));
            Assert.Throws<InvalidDataException>(() => UnityAssetStoreBridge.PurchasedIds(new Purchases { list = new object[] { new object() } }));
        }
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
        [UnityTest] public IEnumerator DocumentationCardSurvivesPartiallyRestoredStyles()
        {
            var window = EditorWindow.GetWindow<BrickManagerWindow>();
            window.position = new Rect(40, 40, 560, 900); window.Show();
            typeof(BrickManagerWindow).GetField("_expandedCatalogueEntries", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(window, new List<string> { BrickHost.DocumentationId });
            int draws = 0;
            window.UpdateButtonDrawnForTests = (entry, rect) => { if (entry.Id == BrickHost.DocumentationId) draws++; };
            try
            {
                for (int frame = 0; frame < 60 && draws == 0; frame++) { window.Repaint(); yield return null; }
                Assert.That(draws, Is.GreaterThan(0), "The installed documentation card must finish drawing before simulating a reload.");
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
