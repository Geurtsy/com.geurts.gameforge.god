// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
    /// <summary>Exercises Catalogue Failure behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class CatalogueFailureTests
    {
        private string _root;
        private string _development;
        private const string Good = "{\"schemaVersion\":1,\"bricks\":[]}";
        /// <summary>Runs the explicitly selected wait for editor workflow through its owning service.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnitySetUp] public IEnumerator WaitForEditor() => EditorTestReadiness.WaitForIdle();
        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp] public void SetUp() { _root = Path.Combine(Path.GetTempPath(), "GeurtsCatalogueTests-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_root); _development = SessionState.GetString("GeurtsGod.DevelopmentCatalogue", ""); SessionState.EraseString("GeurtsGod.DevelopmentCatalogue"); }
        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        [TearDown] public void TearDown() { SessionState.SetString("GeurtsGod.DevelopmentCatalogue", _development); Directory.Delete(_root, true); }

        /// <summary>Asserts local Load Never Contacts Network using isolated fixture state.</summary>
        [Test] public void LocalLoadNeverContactsNetwork()
        {
            var cache = Path.Combine(_root, "cache.json"); File.WriteAllText(cache, Good);
            bool contacted = false;
            var service = new CatalogueService(cache, Path.Combine(_root, "local.json"), (url, token) => { contacted = true; return Task.FromResult(Good); });
            service.LoadLocal(); Assert.That(contacted, Is.False); Assert.That(service.Message, Does.Contain("Local catalogue"));
        }

        /// <summary>Accepts the independent Compatibility prerequisite while retaining mandatory God admission for ordinary bricks.</summary>
        [Test] public void CompatibilityCoreIsIndependentWithoutExemptingOrdinaryBricks()
        {
            var entry = new CatalogueEntry { id = "com.geurts.gameforge.compatibility", name = "Geurts Game Forge Compatibility",
                description = "Independent prerequisite", website = "https://github.com/Geurtsy/com.geurts.gameforge.compatibility" };
            var catalogue = new BrickCatalogue { schemaVersion = 1, bricks = new[] { entry } };
            Assert.That(BrickCatalogue.Parse(JsonUtility.ToJson(catalogue)).bricks[0].dependencies, Is.Empty);
            entry.id = "com.geurts.gameforge.example";
            Assert.Throws<InvalidDataException>(() => BrickCatalogue.Parse(JsonUtility.ToJson(catalogue)));
        }

        /// <summary>Times out an uncooperative download, preserves cache bytes and permits a fresh retry without a late write.</summary>
        [Test] public async Task StalledDownloadReleasesBusyAndCannotOverwriteRetry()
        {
            string cache = Path.Combine(_root, "cache.json"); File.WriteAllText(cache, Good);
            var stalled = new TaskCompletionSource<string>();
            bool retry = false;
            var service = new CatalogueService(cache, Path.Combine(_root, "absent.json"), (url, token) => retry ? Task.FromResult(Good) : stalled.Task);
            service.RefreshTimeoutForTests = TimeSpan.FromMilliseconds(20);
            service.LoadLocal();
            await service.Refresh();
            Assert.That(service.Busy, Is.False); Assert.That(service.Failed, Is.True);
            Assert.That(service.Message, Does.Contain("time limit"));
            Assert.That(File.ReadAllText(cache), Is.EqualTo(Good));
            retry = true; await service.Refresh();
            Assert.That(service.Failed, Is.False);
            stalled.SetResult("{\"schemaVersion\":99}"); await Task.Yield();
            Assert.That(service.Failed, Is.False); Assert.That(File.ReadAllText(cache), Is.EqualTo(Good));
        }

        /// <summary>A failing start notification cannot leave the catalogue permanently busy.</summary>
        [Test] public async Task NotificationFailureReleasesBusyAndAllowsRetry()
        {
            bool fail = true;
            var service = new CatalogueService(Path.Combine(_root, "cache.json"), Path.Combine(_root, "absent.json"), (url, token) => Task.FromResult(Good));
            service.Changed += () => { if (service.Busy && fail) { fail = false; throw new InvalidOperationException("Controlled observer failure"); } };
            await service.Refresh();
            Assert.That(service.Busy, Is.False); Assert.That(service.Failed, Is.True);
            await service.Refresh();
            Assert.That(service.Busy, Is.False); Assert.That(service.Failed, Is.False);
        }

        /// <summary>A previous Developer Mode selection cannot divert normal loading or explicit refresh after upgrading.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts offline Refresh Retains Useful Cache And Retry Can Succeed using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts malformed Online Catalogue Cannot Replace Cache using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task MalformedOnlineCatalogueCannotReplaceCache()
        {
            var cache = Path.Combine(_root, "cache.json"); File.WriteAllText(cache, Good);
            var service = new CatalogueService(cache, Path.Combine(_root, "local.json"), (url, token) => Task.FromResult("{\"schemaVersion\":99}"));
            service.LoadLocal(); await service.Refresh(); Assert.That(service.Failed, Is.True); Assert.That(File.ReadAllText(cache), Is.EqualTo(Good));
        }

        /// <summary>Asserts valid Documentation Snapshot Replaces Malformed Cache Status using isolated fixture state.</summary>
        [Test] public void ValidDocumentationSnapshotReplacesMalformedCacheStatus()
        {
            string cache = Path.Combine(_root, "cache.json"), local = Path.Combine(_root, "local.json");
            File.WriteAllText(cache, "{\"schemaVersion\":99}"); File.WriteAllText(local, Good);
            var service = new CatalogueService(cache, local);
            service.LoadLocal();
            Assert.That(service.Failed, Is.False);
            Assert.That(service.Message, Does.Contain("Local catalogue loaded"));
        }

        /// <summary>Asserts compatibility Warning Offers Continue And Cancel Before Any Mutation using isolated fixture state.</summary>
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
