// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    public sealed class CatalogueFailureTests
    {
        private string _root;
        private string _development;
        private const string Good = "{\"schemaVersion\":1,\"bricks\":[]}";
        [UnitySetUp] public IEnumerator WaitForEditor() => EditorTestReadiness.WaitForIdle();
        [SetUp] public void SetUp() { _root = Path.Combine(Path.GetTempPath(), "GeurtsCatalogueTests-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_root); _development = SessionState.GetString("GeurtsGod.DevelopmentCatalogue", ""); SessionState.EraseString("GeurtsGod.DevelopmentCatalogue"); }
        [TearDown] public void TearDown() { SessionState.SetString("GeurtsGod.DevelopmentCatalogue", _development); Directory.Delete(_root, true); }

        [Test] public void LocalLoadNeverContactsNetwork()
        {
            var cache = Path.Combine(_root, "cache.json"); File.WriteAllText(cache, Good);
            bool contacted = false;
            var service = new CatalogueService(cache, Path.Combine(_root, "local.json"), (url, token) => { contacted = true; return Task.FromResult(Good); });
            service.LoadLocal(); Assert.That(contacted, Is.False); Assert.That(service.Message, Does.Contain("Local catalogue"));
        }

        /// <summary>A previous Developer Mode selection cannot divert normal loading or explicit refresh after upgrading.</summary>
        [Test] public async Task LegacyDevelopmentSelectionCannotOverrideTheCatalogue()
        {
            string cache = Path.Combine(_root, "cache.json"), legacy = Path.Combine(_root, "legacy.json");
            File.WriteAllText(cache, Good);
            File.WriteAllText(legacy, "invalid catalogue that must never be loaded");
            SessionState.SetString("GeurtsGod.DevelopmentCatalogue", legacy);
            int requests = 0;
            var service = new CatalogueService(cache, Path.Combine(_root, "local.json"), (url, token) =>
            {
                Assert.That(url, Is.EqualTo(CatalogueService.RemoteUrl));
                requests++;
                return Task.FromResult(Good);
            });
            service.LoadLocal();
            Assert.That(service.Failed, Is.False);
            Assert.That(requests, Is.Zero);
            await service.Refresh();
            Assert.That(requests, Is.EqualTo(1));
            Assert.That(service.Failed, Is.False);
            Assert.That(File.ReadAllText(legacy), Is.EqualTo("invalid catalogue that must never be loaded"));
        }

        [Test] public async Task OfflineRefreshRetainsUsefulCacheAndRetryCanSucceed()
        {
            var cache = Path.Combine(_root, "cache.json"); File.WriteAllText(cache, Good);
            bool offline = true;
            var service = new CatalogueService(cache, Path.Combine(_root, "local.json"), (url, token) => offline ? Task.FromException<string>(new IOException("Offline test")) : Task.FromResult(Good));
            service.LoadLocal(); var before = service.Catalogue;
            await service.Refresh(); Assert.That(service.Failed, Is.True); Assert.That(service.Catalogue, Is.SameAs(before)); Assert.That(File.ReadAllText(cache), Is.EqualTo(Good));
            offline = false; await service.Refresh(); Assert.That(service.Failed, Is.False); Assert.That(service.Message, Does.Contain("refreshed"));
        }

        /// <summary>Existing validation callers can load fixtures without creating a persistent catalogue override.</summary>
        [Test] public async Task ExplicitValidationLoadDoesNotRedirectLaterRefresh()
        {
            string cache = Path.Combine(_root, "cache.json"), fixture = Path.Combine(_root, "fixture.json");
            File.WriteAllText(cache, Good); File.WriteAllText(fixture, Good);
            int requests = 0;
            var service = new CatalogueService(cache, Path.Combine(_root, "local.json"), (url, token) =>
            { Assert.That(url, Is.EqualTo(CatalogueService.RemoteUrl)); requests++; return Task.FromResult(Good); });
            service.LoadDevelopment(fixture);
            Assert.That(service.Message, Does.Contain("Local validation catalogue"));
            Assert.That(SessionState.GetString("GeurtsGod.DevelopmentCatalogue", ""), Is.Empty);
            Assert.That(requests, Is.Zero);
            File.Delete(fixture);
            await service.Refresh();
            Assert.That(requests, Is.EqualTo(1));
            Assert.That(service.Failed, Is.False, "Refresh must use the standard remote even after a fixture was removed.");
        }

        [Test] public async Task MalformedOnlineCatalogueCannotReplaceCache()
        {
            var cache = Path.Combine(_root, "cache.json"); File.WriteAllText(cache, Good);
            var service = new CatalogueService(cache, Path.Combine(_root, "local.json"), (url, token) => Task.FromResult("{\"schemaVersion\":99}"));
            service.LoadLocal(); await service.Refresh(); Assert.That(service.Failed, Is.True); Assert.That(File.ReadAllText(cache), Is.EqualTo(Good));
        }

        [Test] public void ValidDocumentationSnapshotReplacesMalformedCacheStatus()
        {
            string cache = Path.Combine(_root, "cache.json"), local = Path.Combine(_root, "local.json");
            File.WriteAllText(cache, "{\"schemaVersion\":99}"); File.WriteAllText(local, Good);
            var service = new CatalogueService(cache, local);
            service.LoadLocal();
            Assert.That(service.Failed, Is.False);
            Assert.That(service.Message, Does.Contain("Local catalogue loaded"));
        }

        [Test] public void CompatibilityWarningOffersContinueAndCancelBeforeAnyMutation()
        {
            var controller = new BrickManagerController();
            var entry = new BrickEntry { Catalogue = new CatalogueEntry { id = "com.geurts.gameforge.test", name = "Geurts Game Forge Test", released = true, version = "1.0.0", minimumUnity = "9999.1", sourceKind = "git", source = "https://github.com/Geurtsy/GeurtsGameForge.git#test" } };
            bool asked = false;
            entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.TargetSource = entry.Catalogue.source; entry.AvailableVersion = entry.Catalogue.version;
            controller.Entries.Add(entry);
            controller.Confirm = (title, message, yes, no) => { asked = true; Assert.That(message, Does.Contain("below the declared minimum")); Assert.That(yes, Is.EqualTo("Continue")); Assert.That(no, Is.EqualTo("Cancel")); return false; };
            controller.InstallOrUpdate(new[] { entry }, false);
            Assert.That(asked, Is.True); Assert.That(PackageOperations.instance.Record.state, Is.EqualTo(OPERATION_STATE.CANCELLED)); Assert.That(PackageOperations.instance.Busy, Is.False);
        }
    }
}
