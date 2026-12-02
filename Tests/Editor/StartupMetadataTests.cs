// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Startup Metadata behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class StartupMetadataTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string SessionKey = "GeurtsGameForge.God.OpenSession";

        /// <summary>Restored windows and package registration stay offline, even with saved automatic consent.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator RestoredWindowAndDefaultOpeningDoNotCheckRemotely()
        {
            string previousSession = SessionState.GetString(SessionKey, "");
            string root = Path.Combine(Path.GetTempPath(), "GeurtsStartup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            BrickManagerWindow window = null;
            int reads = 0, checks = 0;
            try
            {
                SessionState.EraseString(SessionKey);
                window = ScriptableObject.CreateInstance<BrickManagerWindow>();
                ((BrickManagerController)Get(window, "_controller")).Dispose();
                var catalogue = new CatalogueService(Path.Combine(root, "cache.json"), Path.Combine(root, "missing.json"),
                    (url, token) => { reads++; return Task.FromResult("{\"schemaVersion\":1,\"bricks\":[]}"); });
                var controller = new BrickManagerController(catalogue, () => new[] { UpdateStatusTests.Package("0.17.0", new string('a', 40)) });
                controller.ExternalBusyReasonForTests = () => null;
                controller.CheckForTests = (entry, changed, token) => { checks++; entry.UpdateState = UPDATE_STATE.UP_TO_DATE; return Task.CompletedTask; };
                Set(window, "_controller", controller);
                // Layout loading replaces windows; this test owns an injected metadata controller.
                window.ApplyEditorLayoutOnOpenForTests = () => false;
                foreach (bool enabled in new[] { false, true })
                {
                    EditorJsonUtility.FromJsonOverwrite("{\"_automaticUpdateStage\":1,\"_automaticOperationId\":\"legacy\"}", window);
                    Set(window, "_autoRefreshCatalogueEnabled", enabled);
                    Set(window, "_openingCatalogueRefreshPending", true);
                    Set(window, "_openingSession", "a-previous-editor-session");
                    Invoke(window, "PrepareOpeningResume");
                    Invoke(window, "PackagesChanged", new object[] { null });
                    for (int frame = 0; frame < 5; frame++) yield return null;
                    Assert.That(Get(window, "_openingCatalogueRefreshPending"), Is.False);
                    Assert.That(reads + checks, Is.Zero);
                    Assert.That(SessionState.GetString(SessionKey, ""), Is.Empty);
                }
                // A default explicit opening also stays cached; the manual control remains functional.
                Set(window, "_autoRefreshCatalogueEnabled", false);
                Invoke(window, "RunLayoutOpening");
                for (int frame = 0; frame < 3; frame++) yield return null;
                Assert.That(reads + checks, Is.Zero);
                Task refresh = controller.RefreshAndCheck();
                while (!refresh.IsCompleted) yield return null;
                Assert.That(refresh.IsFaulted, Is.False);
                Assert.That(reads, Is.EqualTo(1));
                Assert.That(checks, Is.EqualTo(1));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (window != null) UnityEngine.Object.DestroyImmediate(window);
                SessionState.SetString(SessionKey, previousSession);
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        /// <summary>A same-session reload discards legacy update stages without losing a separately selected catalogue read.</summary>
        [Test]
        public void SameSessionReloadDiscardsLegacyUpdateStage()
        {
            string previous = SessionState.GetString(SessionKey, "");
            BrickManagerWindow window = null;
            try
            {
                window = ScriptableObject.CreateInstance<BrickManagerWindow>();
                SessionState.SetString(SessionKey, "current-session");
                Set(window, "_openingSession", "current-session");
                EditorJsonUtility.FromJsonOverwrite("{\"_automaticUpdateStage\":2,\"_automaticOperationId\":\"owned-group\"}", window);
                Invoke(window, "PrepareOpeningResume");
                Invoke(window, "ResumeOpeningActions");
                Assert.That(EditorJsonUtility.ToJson(window), Does.Not.Contain("_automaticUpdateStage").And.Not.Contain("_automaticOperationId"));
            }
            finally { if (window != null) UnityEngine.Object.DestroyImmediate(window); SessionState.SetString(SessionKey, previous); }
        }

        /// <summary>Every combination controls only its own work, and a completed opening is not repeated.</summary>
        /// <param name="update">Caller-supplied bool input selecting the update for this operation.</param>
        /// <param name="refresh">Caller-supplied bool input selecting the refresh for this operation.</param>
        [TestCase(false, false)] [TestCase(false, true)] [TestCase(true, false)] [TestCase(true, true)]
        public void OpeningOptionsAreIndependent(bool update, bool refresh)
        {
            using (var fixture = new OpeningFixture())
            {
                fixture.SaveLegacyConsent(update);
                fixture.Window.SetAutomaticCatalogueRefresh(refresh);
                Assert.That(fixture.Reads + fixture.Checks, Is.Zero, "Toggling must not start work.");
                Invoke(fixture.Window, "RunOpeningActions");
                Assert.That(fixture.Reads, Is.EqualTo(refresh ? 1 : 0));
                Assert.That(fixture.Checks, Is.Zero, "Saved consent cannot initiate package checks or updates.");
                Invoke(fixture.Window, "RunOpeningActions");
                Assert.That(fixture.Reads, Is.EqualTo(refresh ? 1 : 0));
            }
        }

        /// <summary>A failed selected refresh stops the combined run; an old failure does not block an independent checked update.</summary>
        /// <param name="refresh">Caller-supplied bool input selecting the refresh for this operation.</param>
        [TestCase(false)] [TestCase(true)]
        public void CatalogueFailureRespectsTheSelectedOption(bool refresh)
        {
            using (var fixture = new OpeningFixture())
            {
                fixture.FailRefresh = true;
                fixture.Catalogue.Refresh().GetAwaiter().GetResult();
                fixture.Reads = 0;
                fixture.SaveLegacyConsent(true);
                fixture.Window.SetAutomaticCatalogueRefresh(refresh);
                Invoke(fixture.Window, "RunOpeningActions");
                Assert.That(fixture.Reads, Is.EqualTo(refresh ? 1 : 0));
                Assert.That(fixture.Checks, Is.Zero);
                if (refresh) Assert.That(fixture.Controller.ActionNoticeHeading, Does.Contain("failed"));
            }
        }

        /// <summary>Disabling a pending refresh stops that read and cannot uncover saved automatic update work.</summary>
        [Test]
        public void DisablingPendingCatalogueRefreshStartsNoUpdates()
        {
            using (var fixture = new OpeningFixture())
            {
                fixture.SaveLegacyConsent(true);
                fixture.Window.SetAutomaticCatalogueRefresh(true);
                fixture.Controller.ExternalBusyReasonForTests = () => "Controlled busy state";
                Invoke(fixture.Window, "RunOpeningActions");
                Assert.That(Get(fixture.Window, "_openingCatalogueRefreshPending"), Is.True);
                fixture.Window.SetAutomaticCatalogueRefresh(false);
                fixture.Controller.ExternalBusyReasonForTests = () => null;
                Invoke(fixture.Window, "TickAutomaticUpdates");
                Assert.That(fixture.Reads, Is.Zero);
                Assert.That(fixture.Checks, Is.Zero);
            }
        }

        /// <summary>Exercises the real opening handlers on an isolated, hidden EditorWindow.</summary>
        private sealed class OpeningFixture : IDisposable
        {
            private readonly string _root = Path.Combine(Path.GetTempPath(), "GeurtsOpening-" + Guid.NewGuid().ToString("N"));
            private readonly string _settingsPath = Path.Combine(CatalogueService.ProjectRoot, "ProjectSettings/GeurtsGameForge/" + BrickHost.GodId + ".json");
            private readonly byte[] _settings;
            private readonly string _session = SessionState.GetString(SessionKey, "");
            internal readonly BrickManagerWindow Window;
            internal readonly BrickManagerController Controller;
            internal readonly CatalogueService Catalogue;
            internal int Reads, Checks;
            internal bool FailRefresh;

            /// <summary>Creates a fixture window and injects deterministic catalogue and package read counters.</summary>
            internal OpeningFixture()
            {
                _settings = File.Exists(_settingsPath) ? File.ReadAllBytes(_settingsPath) : null;
                Directory.CreateDirectory(_root);
                SessionState.EraseString(SessionKey);
                string json = JsonUtility.ToJson(new BrickCatalogue { schemaVersion = 1, bricks = new[] {
                    new CatalogueEntry { id = "com.geurts.gameforge.documentation", name = "Geurts Game Forge Commandments fixture", description = "Uninstalled test entry",
                        website = "https://github.com/Geurtsy/com.geurts.gameforge.commandments", version = "0.10.1", released = true,
                        sourceKind = "git", source = "https://github.com/Geurtsy/com.geurts.gameforge.commandments.git#" + new string('a', 40) } } });
                string cache = Path.Combine(_root, "cache.json"); File.WriteAllText(cache, json);
                Catalogue = new CatalogueService(cache, Path.Combine(_root, "absent.json"), (url, token) =>
                { Reads++; return FailRefresh ? Task.FromException<string>(new IOException("Controlled catalogue outage")) : Task.FromResult(json); });
                var installed = UpdateStatusTests.Package("0.18.0", new string('a', 40));
                typeof(UnityEditor.PackageManager.PackageInfo).GetField("m_Name", Private).SetValue(installed, BrickHost.GodId);
                Controller = new BrickManagerController(Catalogue, () => new[] { installed });
                Controller.ExternalBusyReasonForTests = () => null;
                Controller.CheckForTests = (entry, changed, token) =>
                { Checks++; Assert.That(entry.Installed, Is.Not.Null); entry.UpdateState = UPDATE_STATE.UP_TO_DATE; return Task.CompletedTask; };
                Controller.BeginForTests = (jobs, confirmed) => throw new Exception("Current fixture packages need no mutation.");
                Window = ScriptableObject.CreateInstance<BrickManagerWindow>();
                ((BrickManagerController)Get(Window, "_controller")).Dispose(); Set(Window, "_controller", Controller);
            }

            /// <summary>Writes the historical schema-3 preference to prove it no longer authorizes opening work.</summary>
            /// <param name="enabled">The previously saved automatic update preference.</param>
            internal void SaveLegacyConsent(bool enabled)
            {
                var store = new BrickSettingsStore(Path.GetDirectoryName(_settingsPath));
                store.Save(BrickHost.GodId, new GodDependencySettings { autoUpdateOnOpen = enabled, automaticUpdateTargetConsent = "commandments_schema_3" });
                Invoke(Window, "LoadAutomaticUpdateSetting");
            }

            /// <summary>Restores settings and destroys only the owned fixture window.</summary>
            public void Dispose()
            {
                UnityEngine.Object.DestroyImmediate(Window);
                SessionState.SetString(SessionKey, _session);
                if (_settings != null) File.WriteAllBytes(_settingsPath, _settings); else if (File.Exists(_settingsPath)) File.Delete(_settingsPath);
                Directory.Delete(_root, true);
            }
        }

        /// <summary>Reads one private field of the owned test window.</summary>
        /// <param name="target">The fixture window.</param>
        /// <param name="name">The field to inspect.</param>
        /// <returns>The current field value.</returns>
        private static object Get(object target, string name) => typeof(BrickManagerWindow).GetField(name, Private).GetValue(target);
        /// <summary>Sets one private field on the owned test window.</summary>
        /// <param name="target">The fixture window.</param>
        /// <param name="name">The field to set.</param>
        /// <param name="value">The fixture field value.</param>
        private static void Set(object target, string name, object value) => typeof(BrickManagerWindow).GetField(name, Private).SetValue(target, value);
        /// <summary>Invokes one production opening or lifecycle handler on the hidden fixture.</summary>
        /// <param name="target">The fixture window.</param>
        /// <param name="name">The handler to invoke.</param>
        /// <param name="arguments">The exact handler arguments, if any.</param>
        private static void Invoke(object target, string name, object[] arguments = null) => typeof(BrickManagerWindow).GetMethod(name, Private).Invoke(target, arguments);
    }
}
