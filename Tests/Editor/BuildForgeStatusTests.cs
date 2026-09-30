// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Tests
{
    public sealed class BuildForgeStatusTests
    {
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private Func<BuildForgeStepStatus[]> _previousEvaluator;
        private Func<string> _previousWaitingReason;
        private string _previousRoot;
        private string _previousGuide;
        private string _guidePreference;
        private bool _hadGuidePreference;
        private string _previousGuidePreference;
        private bool _configured;

        [SetUp]
        public void SetUp()
        {
            Assert.That(BuildForgeStatus.ObserverCount, Is.Zero, "Close Forge windows before running isolated status tests; previous tests must dispose their observers.");
            _previousEvaluator = BuildForgeStatus.EvaluateForTests;
            _previousWaitingReason = BuildForgeStatus.WaitingReasonForTests;
            _previousRoot = BuildForgeStatus.ProjectRootForTests;
            _previousGuide = BuildForgeStatus.GuideTarget;
            _guidePreference = "GeurtsGameForge.BuildForge.CodexTarget." + Hash128.Compute(BuildForgeStatus.ProjectRoot);
            _hadGuidePreference = EditorPrefs.HasKey(_guidePreference);
            _previousGuidePreference = EditorPrefs.GetString(_guidePreference, "");
            BuildForgeStatus.EvaluateForTests = () => Steps();
            BuildForgeStatus.WaitingReasonForTests = () => null;
            _configured = true;
        }

        [TearDown]
        public void TearDown()
        {
            if (!_configured) return;
            foreach (var subscription in _subscriptions) subscription.Dispose();
            _subscriptions.Clear();
            BuildForgeStatus.EvaluateForTests = _previousEvaluator;
            BuildForgeStatus.WaitingReasonForTests = _previousWaitingReason;
            BuildForgeStatus.ProjectRootForTests = _previousRoot;
            BuildForgeStatus.SetGuideTarget(_previousGuide);
            if (_hadGuidePreference) EditorPrefs.SetString(_guidePreference, _previousGuidePreference);
            else EditorPrefs.DeleteKey(_guidePreference);
            BuildForgeStatus.RequestRefresh();
            _configured = false;
            Assert.That(BuildForgeStatus.ObserverCount, Is.Zero, "Status monitoring must stop after its last window or observer closes.");
        }

        /// <summary>An unavailable Editor defers verification and cannot display an unchecked project as ready.</summary>
        [Test]
        public void PendingStatusWaitsForIdleBeforeItCanReportComplete()
        {
            int evaluations = 0;
            string waiting = "Unity is importing project assets.";
            BuildForgeStatus.WaitingReasonForTests = () => waiting;
            BuildForgeStatus.EvaluateForTests = () => { evaluations++; return Steps(); };
            Observe();

            Assert.That(BuildForgeStatus.IsCurrent, Is.False);
            Assert.That(BuildForgeStatus.IsComplete, Is.False);
            BuildForgeStatus.Tick();
            Assert.That(evaluations, Is.Zero);
            Assert.That(BuildForgeStatus.WaitingReason, Does.Contain("importing"));

            waiting = null;
            BuildForgeStatus.Tick();
            Assert.That(evaluations, Is.EqualTo(1));
            Assert.That(BuildForgeStatus.IsCurrent, Is.True);
            Assert.That(BuildForgeStatus.IsComplete, Is.True);
            Assert.That(BuildForgeStatus.CompletedCount, Is.EqualTo(BuildForgeStatus.StepCount));
            Assert.That(BuildForgeStatus.NextStep, Is.EqualTo(-1));
        }

        /// <summary>Changes withdraw a cached success immediately and show the first failing setup step after rechecking.</summary>
        [Test]
        public void InvalidationWithdrawsSuccessAndTracksFailureAndRepair()
        {
            int failingStep = -1;
            int notifications = 0;
            BuildForgeStatus.EvaluateForTests = () => Steps(failingStep, "A required folder was removed.");
            Observe(() => notifications++);
            BuildForgeStatus.Tick();
            Assert.That(BuildForgeStatus.IsComplete, Is.True);

            failingStep = 2;
            BuildForgeStatus.RequestRefresh();
            Assert.That(BuildForgeStatus.IsCurrent, Is.False);
            Assert.That(BuildForgeStatus.IsComplete, Is.False, "A previously successful check is not evidence about changed files.");
            BuildForgeStatus.Tick();
            Assert.That(BuildForgeStatus.IsCurrent, Is.True);
            Assert.That(BuildForgeStatus.IsComplete, Is.False);
            Assert.That(BuildForgeStatus.CompletedCount, Is.EqualTo(BuildForgeStatus.StepCount - 1));
            Assert.That(BuildForgeStatus.NextStep, Is.EqualTo(2));
            Assert.That(BuildForgeStatus.Steps[2].Detail, Does.Contain("removed"));

            int beforeRepair = notifications;
            failingStep = -1;
            BuildForgeStatus.RequestRefresh();
            BuildForgeStatus.Tick();
            Assert.That(BuildForgeStatus.IsComplete, Is.True);
            Assert.That(notifications, Is.GreaterThan(beforeRepair));
        }

        /// <summary>The existing four steps cannot report setup complete until primary game context is verified.</summary>
        [Test]
        public void GameDesignContextIsTheRequiredFifthStep()
        {
            bool imported = false;
            BuildForgeStatus.EvaluateForTests = () => Steps(imported ? -1 : BuildForgeStatus.GameDesignStep, "Import a Markdown Game Design Document.");
            Observe();
            BuildForgeStatus.Tick();
            Assert.That(BuildForgeStatus.StepCount, Is.EqualTo(6));
            Assert.That(BuildForgeStatus.IsComplete, Is.False);
            Assert.That(BuildForgeStatus.CompletedCount, Is.EqualTo(5));
            Assert.That(BuildForgeStatus.NextStep, Is.EqualTo(4));
            Assert.That(BuildForgeStatus.Steps[4].Name, Is.EqualTo("Game Design Context"));
            Assert.That(BuildForgeStatus.ProgressText, Is.EqualTo("5 of 6 steps complete"));

            imported = true;
            BuildForgeStatus.RequestRefresh();
            Assert.That(BuildForgeStatus.IsComplete, Is.False, "Import still requires fresh shared verification.");
            BuildForgeStatus.Tick();
            Assert.That(BuildForgeStatus.IsComplete, Is.True);
            Assert.That(BuildForgeStatus.CompletedCount, Is.EqualTo(6));
            Assert.That(BuildForgeStatus.NextStep, Is.EqualTo(-1));
            Assert.That(BuildForgeStatus.ProgressText, Does.Contain("6 of 6 steps verified"));
        }

        /// <summary>Exact-path polling shares import, source removal, invalid-text and repair evidence between observers.</summary>
        [UnityTest]
        public IEnumerator GameDesignSourceChangesRefreshSharedStatusAutomatically()
        {
            string fixture = CreateGameDesignFixture(out string root, out string source);
            IDisposable first = null, second = null;
            int firstNotifications = 0, secondNotifications = 0;
            try
            {
                UseGameDesignFixture(root);
                first = Observe(() => firstNotifications++);
                second = Observe(() => secondNotifications++);
                BuildForgeStatus.Tick();
                Assert.That(BuildForgeStatus.CompletedCount, Is.EqualTo(BuildForgeStatus.StepCount - 1));
                Assert.That(BuildForgeStatus.PrimaryGameDesignPath, Is.Null);
                Assert.That(Directory.Exists(Path.Combine(root, "Docs")), Is.False, "Opening status observers must not scaffold game documents.");

                string relative = BuildForgeGameDesign.Import(root, source);
                yield return WaitForGameDesign(true, relative);
                Assert.That(BuildForgeStatus.IsComplete, Is.True);
                Assert.That(firstNotifications, Is.GreaterThan(1));
                Assert.That(secondNotifications, Is.EqualTo(firstNotifications), "Both Forge windows must receive the same verified result.");
                first.Dispose();
                int stoppedNotifications = firstNotifications;

                string selected = Path.Combine(root, relative);
                File.Delete(selected);
                yield return WaitForGameDesign(false, relative);
                Assert.That(BuildForgeStatus.CompletedCount, Is.EqualTo(BuildForgeStatus.StepCount - 1));
                Assert.That(BuildForgeStatus.NextStep, Is.EqualTo(4));
                Assert.That(BuildForgeStatus.Steps[4].Detail, Does.Contain("missing"));
                File.Copy(source, selected);
                yield return WaitForGameDesign(true, relative);

                File.WriteAllBytes(selected, new byte[] { 0, 255, 0 });
                yield return WaitForGameDesign(false, relative);
                Assert.That(BuildForgeStatus.Steps[4].Detail, Does.Contain("attention"));
                File.WriteAllBytes(selected, File.ReadAllBytes(source));
                yield return WaitForGameDesign(true, relative);
                Assert.That(BuildForgeStatus.IsComplete, Is.True);
                Assert.That(firstNotifications, Is.EqualTo(stoppedNotifications), "Closing one window must release only that window's observer.");
            }
            finally
            {
                first?.Dispose(); second?.Dispose();
                BuildForgeStatus.ProjectRootForTests = _previousRoot;
                Directory.Delete(fixture, true);
            }
        }

        /// <summary>Manifest selection, invalidation, removal and restoration all update the shared fifth-step result.</summary>
        [UnityTest]
        public IEnumerator GameDesignManifestChangesRefreshPrimarySelectionAutomatically()
        {
            string fixture = CreateGameDesignFixture(out string root, out string source);
            IDisposable observer = null;
            try
            {
                string first = BuildForgeGameDesign.Import(root, source);
                UseGameDesignFixture(root);
                observer = Observe();
                BuildForgeStatus.Tick();
                Assert.That(BuildForgeStatus.PrimaryGameDesignPath, Is.EqualTo(first));
                string nextSource = Path.Combine(fixture, "Second.md");
                File.WriteAllText(nextSource, "# Second design\n", new UTF8Encoding(false));
                string second = BuildForgeGameDesign.Import(root, nextSource);
                yield return WaitForGameDesign(true, second);

                string manifest = Path.Combine(root, BuildForgeGameDesign.ManifestPath);
                byte[] validManifest = File.ReadAllBytes(manifest);
                File.WriteAllBytes(manifest, new byte[] { 0, 255, 0 });
                yield return WaitForGameDesign(false, null);
                Assert.That(BuildForgeStatus.IsComplete, Is.False);
                File.WriteAllBytes(manifest, validManifest);
                yield return WaitForGameDesign(true, second);
                File.Delete(manifest);
                yield return WaitForGameDesign(false, null);
                Assert.That(File.Exists(manifest), Is.False, "Verification must not recreate a deleted manifest.");
                File.WriteAllBytes(manifest, validManifest);
                yield return WaitForGameDesign(true, second);
                Assert.That(BuildForgeStatus.IsComplete, Is.True);
                Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(validManifest));
            }
            finally
            {
                observer?.Dispose();
                BuildForgeStatus.ProjectRootForTests = _previousRoot;
                Directory.Delete(fixture, true);
            }
        }

        /// <summary>A hidden selected file keeps its safe watch path on first open and through later visibility changes.</summary>
        [UnityTest]
        public IEnumerator HiddenPrimaryFileRecoversOnFirstOpenAndAfterVisibilityChanges()
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) Assert.Ignore("Windows Hidden file attributes are required for this regression.");
            string fixture = CreateGameDesignFixture(out string root, out string source);
            IDisposable observer = null;
            string selected = null;
            try
            {
                string relative = BuildForgeGameDesign.Import(root, source);
                selected = Path.Combine(root, relative);
                SetHidden(selected, true);
                UseGameDesignFixture(root);
                observer = Observe();
                BuildForgeStatus.Tick();
                Assert.That(BuildForgeStatus.Steps[BuildForgeStatus.GameDesignStep].Complete, Is.False);
                Assert.That(BuildForgeStatus.PrimaryGameDesignPath, Is.EqualTo(relative), "A canonical pointer must remain watchable even when hidden before opening.");

                SetHidden(selected, false);
                yield return WaitForGameDesign(true, relative);
                SetHidden(selected, true);
                yield return WaitForGameDesign(false, relative);
                Assert.That(BuildForgeStatus.Steps[BuildForgeStatus.GameDesignStep].Detail, Does.Contain("Unhide"));
                SetHidden(selected, false);
                yield return WaitForGameDesign(true, relative);
            }
            finally
            {
                observer?.Dispose();
                if (selected != null && File.Exists(selected)) SetHidden(selected, false);
                BuildForgeStatus.ProjectRootForTests = _previousRoot;
                Directory.Delete(fixture, true);
            }
        }

        /// <summary>A new selected source under a hidden parent remains watched and recovers without touching its own file.</summary>
        [UnityTest]
        public IEnumerator HiddenPrimaryParentRecoversAfterSelectionAndLaterVisibilityChanges()
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) Assert.Ignore("Windows Hidden directory attributes are required for this regression.");
            string fixture = CreateGameDesignFixture(out string root, out string source);
            IDisposable observer = null;
            string parent = Path.Combine(root, "Docs/GameDesign/Narrative");
            try
            {
                BuildForgeGameDesign.Import(root, source);
                UseGameDesignFixture(root);
                observer = Observe();
                BuildForgeStatus.Tick();
                Assert.That(BuildForgeStatus.IsComplete, Is.True);
                Directory.CreateDirectory(parent);
                string selected = Path.Combine(parent, "Second.md");
                File.Copy(source, selected);
                string relative = BuildForgeGameDesign.Import(root, selected);
                DateTime originalWriteTime = File.GetLastWriteTimeUtc(selected);
                SetHidden(parent, true);
                yield return WaitForGameDesign(false, relative);
                SetHidden(parent, false);
                yield return WaitForGameDesign(true, relative);
                SetHidden(parent, true);
                yield return WaitForGameDesign(false, relative);
                SetHidden(parent, false);
                yield return WaitForGameDesign(true, relative);
                Assert.That(File.GetLastWriteTimeUtc(selected), Is.EqualTo(originalWriteTime), "Only parent attributes changed; source metadata cannot detect this repair.");
            }
            finally
            {
                observer?.Dispose();
                if (Directory.Exists(parent)) SetHidden(parent, false);
                BuildForgeStatus.ProjectRootForTests = _previousRoot;
                Directory.Delete(fixture, true);
            }
        }

        /// <summary>Malformed and escaping references cannot become paths consumed by the shared metadata watcher.</summary>
        [TestCase("Docs/GameDesign/../../outside.md")]
        [TestCase("Docs/GameDesign/nested\\outside.md")]
        [TestCase("C:/outside.md")]
        public void UnsafePrimaryReferencesNeverBecomeWatchPaths(string unsafePath)
        {
            string fixture = CreateGameDesignFixture(out string root, out string source);
            IDisposable observer = null;
            try
            {
                string relative = BuildForgeGameDesign.Import(root, source);
                string manifest = Path.Combine(root, BuildForgeGameDesign.ManifestPath);
                File.WriteAllText(manifest, File.ReadAllText(manifest).Replace(relative, unsafePath), new UTF8Encoding(false));
                UseGameDesignFixture(root);
                observer = Observe();
                BuildForgeStatus.Tick();
                Assert.That(BuildForgeStatus.PrimaryGameDesignPath, Is.Null);
                Assert.That(BuildForgeStatus.Steps[BuildForgeStatus.GameDesignStep].Complete, Is.False);
                Assert.That(BuildForgeStatus.Steps[BuildForgeStatus.GameDesignStep].Detail, Does.Contain("attention"));
            }
            finally
            {
                observer?.Dispose();
                BuildForgeStatus.ProjectRootForTests = _previousRoot;
                Directory.Delete(fixture, true);
            }
        }

        /// <summary>Starting work invalidates previously ready status, and returning to idle obtains fresh evidence.</summary>
        [Test]
        public void PreviouslyReadyStatusBecomesUnverifiedWhileEditorIsBusy()
        {
            string waiting = null;
            int evaluations = 0;
            BuildForgeStatus.WaitingReasonForTests = () => waiting;
            BuildForgeStatus.EvaluateForTests = () => { evaluations++; return Steps(); };
            Observe();
            BuildForgeStatus.Tick();
            Assert.That(BuildForgeStatus.IsComplete, Is.True);

            waiting = "Build Forge is working.";
            BuildForgeStatus.Tick();
            Assert.That(BuildForgeStatus.IsCurrent, Is.False);
            Assert.That(BuildForgeStatus.IsComplete, Is.False);
            Assert.That(BuildForgeStatus.WaitingReason, Is.EqualTo(waiting));
            Assert.That(evaluations, Is.EqualTo(1));

            waiting = null;
            BuildForgeStatus.Tick();
            Assert.That(evaluations, Is.EqualTo(2));
            Assert.That(BuildForgeStatus.IsComplete, Is.True);
        }

        /// <summary>Two consumers share one evaluation, and releasing one consumer leaves the other monitoring correctly.</summary>
        [Test]
        public void ObserversShareEvaluationsAndLastDisposalStopsChecks()
        {
            int evaluations = 0, firstNotifications = 0, secondNotifications = 0;
            BuildForgeStatus.EvaluateForTests = () => { evaluations++; return Steps(); };
            var first = Observe(() => firstNotifications++);
            var second = Observe(() => secondNotifications++);
            Assert.That(BuildForgeStatus.ObserverCount, Is.EqualTo(2));
            BuildForgeStatus.Tick();
            Assert.That(evaluations, Is.EqualTo(1));
            for (int tick = 0; tick < 20; tick++) BuildForgeStatus.Tick();
            Assert.That(evaluations, Is.EqualTo(1), "Ordinary editor updates must not repeatedly open scenes or scan project assets.");

            first.Dispose();
            int firstAfterDisposal = firstNotifications;
            int secondBeforeRefresh = secondNotifications;
            for (int request = 0; request < 5; request++) BuildForgeStatus.RequestRefresh();
            BuildForgeStatus.Tick();
            Assert.That(evaluations, Is.EqualTo(2), "Invalidations from both windows must coalesce into one check.");
            Assert.That(BuildForgeStatus.ObserverCount, Is.EqualTo(1));
            Assert.That(firstNotifications, Is.EqualTo(firstAfterDisposal));
            Assert.That(secondNotifications, Is.GreaterThan(secondBeforeRefresh));

            second.Dispose();
            first.Dispose();
            Assert.That(BuildForgeStatus.ObserverCount, Is.Zero);
            BuildForgeStatus.RequestRefresh();
            BuildForgeStatus.Tick();
            Assert.That(evaluations, Is.EqualTo(2), "A closed dashboard must not continue inspecting project scenes.");
        }

        /// <summary>A failed read never retains a ready state and can recover on an explicit retry.</summary>
        [Test]
        public void FailedEvaluationWithdrawsSuccessAndCanRecover()
        {
            Observe();
            BuildForgeStatus.Tick();
            Assert.That(BuildForgeStatus.IsComplete, Is.True);
            BuildForgeStatus.EvaluateForTests = () => throw new IOException("Setup source could not be read.");
            BuildForgeStatus.RequestRefresh();
            Assert.DoesNotThrow(BuildForgeStatus.Tick);
            Assert.That(BuildForgeStatus.IsComplete, Is.False);
            string explanation = BuildForgeStatus.WaitingReason + " " + string.Join(" ", BuildForgeStatus.Steps.Select(step => step.Detail));
            Assert.That(explanation, Does.Contain("could not be read"));

            BuildForgeStatus.EvaluateForTests = () => Steps();
            BuildForgeStatus.RequestRefresh();
            BuildForgeStatus.Tick();
            Assert.That(BuildForgeStatus.IsComplete, Is.True);
        }

        /// <summary>The user-selected guide location is shared and retained across window lifetimes without installing anything.</summary>
        [Test]
        public void SelectedGuideIsSharedAndSurvivesObserverReopening()
        {
            string selected = Path.Combine(Path.GetTempPath(), "AGENTS.md");
            string evaluatedTarget = null;
            BuildForgeStatus.EvaluateForTests = () => { evaluatedTarget = BuildForgeStatus.GuideTarget; return Steps(); };
            var first = Observe();
            BuildForgeStatus.Tick();

            BuildForgeStatus.SetGuideTarget(selected);
            Assert.That(BuildForgeStatus.GuideTarget, Is.EqualTo(selected));
            Assert.That(EditorPrefs.GetString(_guidePreference), Is.EqualTo(selected));
            Assert.That(BuildForgeStatus.IsComplete, Is.False);
            BuildForgeStatus.Tick();
            Assert.That(evaluatedTarget, Is.EqualTo(selected));

            first.Dispose();
            Observe();
            Assert.That(BuildForgeStatus.IsCurrent, Is.False, "A reopened window needs current evidence rather than a persisted success flag.");
            BuildForgeStatus.Tick();
            Assert.That(evaluatedTarget, Is.EqualTo(selected));
            Assert.That(BuildForgeStatus.GuideTarget, Is.EqualTo(selected));
        }

        /// <summary>External guide creation and deletion are detected by real exact-path polling without a Unity import or manual refresh.</summary>
        [UnityTest]
        public IEnumerator ExternalGuideCreationAndDeletionRefreshAutomatically()
        {
            if (!DocumentationBridge.IsInstalled) Assert.Ignore("The optional Documentation companion is not installed.");
            string directory = Path.Combine(Path.GetTempPath(), "ForgeGuidePolling" + Guid.NewGuid().ToString("N"));
            string target = Path.Combine(directory, "AGENTS.md");
            byte[] payload = DocumentationBridge.LoadCodexGuide(BuildForgeStatus.ProjectRoot);
            Assert.That(Directory.Exists(directory), Is.False);
            Directory.CreateDirectory(directory);
            IDisposable observer = null;
            try
            {
                BuildForgeStatus.EvaluateForTests = null;
                BuildForgeStatus.WaitingReasonForTests = null;
                BuildForgeStatus.SetGuideTarget(target);
                observer = Observe();
                BuildForgeStatus.Tick();
                double deadline = EditorApplication.timeSinceStartup + 10;
                while (!BuildForgeStatus.IsCurrent && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(BuildForgeStatus.IsCurrent, Is.True, BuildForgeStatus.WaitingReason);
                Assert.That(BuildForgeStatus.Steps[1].Complete, Is.False, "The selected external guide is initially missing.");

                int beforeCreation = BuildForgeStatus.EvaluationCount;
                using (var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write)) stream.Write(payload, 0, payload.Length);
                // The service polls every two seconds; allow one extra second for the Editor to schedule and finish validation.
                deadline = EditorApplication.timeSinceStartup + 3;
                while ((!BuildForgeStatus.IsCurrent || !BuildForgeStatus.Steps[1].Complete) && EditorApplication.timeSinceStartup < deadline)
                    yield return null;
                Assert.That(BuildForgeStatus.IsCurrent, Is.True, BuildForgeStatus.WaitingReason);
                Assert.That(BuildForgeStatus.Steps[1].Complete, Is.True, BuildForgeStatus.Steps[1].Detail);
                Assert.That(BuildForgeStatus.EvaluationCount, Is.GreaterThan(beforeCreation), "External file creation must trigger a real recheck.");

                int beforeDeletion = BuildForgeStatus.EvaluationCount;
                File.Delete(target);
                deadline = EditorApplication.timeSinceStartup + 3;
                while ((!BuildForgeStatus.IsCurrent || BuildForgeStatus.Steps[1].Complete) && EditorApplication.timeSinceStartup < deadline)
                    yield return null;
                Assert.That(BuildForgeStatus.IsCurrent, Is.True, BuildForgeStatus.WaitingReason);
                Assert.That(BuildForgeStatus.Steps[1].Complete, Is.False, "Deleting the external guide must withdraw its verified tick automatically.");
                Assert.That(BuildForgeStatus.EvaluationCount, Is.GreaterThan(beforeDeletion), "External file deletion must trigger a real recheck.");
                Assert.That(BuildForgeStatus.GuideTarget, Is.EqualTo(target), "Drift must not silently select a different guide.");
            }
            finally
            {
                observer?.Dispose();
                if (File.Exists(target)) File.Delete(target);
                Directory.Delete(directory);
            }
        }

        /// <summary>Game Forge God guides an incomplete project to the same read-only checklist and both windows show its repaired state.</summary>
        [UnityTest]
        public IEnumerator BrickManagerGuidanceOpensSharedChecklistWithoutRunningSetup()
        {
            bool complete = false;
            BuildForgeStatus.EvaluateForTests = () => Steps(complete ? -1 : 3, "Bootstrap scene setup needs attention.");
            string[] paths = { Path.Combine(BuildForgeStatus.ProjectRoot, ".gitignore"), Path.Combine(BuildForgeStatus.ProjectRoot, "AGENTS.md"),
                Path.Combine(BuildForgeStatus.ProjectRoot, BuildForgeSetup.BootScenePath), Path.Combine(BuildForgeStatus.ProjectRoot, BuildForgeSetup.DevelopmentScenePath) };
            var before = paths.Select(path => File.Exists(path) ? File.ReadAllBytes(path) : null).ToArray();
            var buildScenes = EditorBuildSettings.globalScenes.Select(scene => (scene.path, scene.enabled)).ToArray();
            BrickManagerWindow manager = null;
            BuildForgeWindow setup = null;
            bool? drawnReady = null;
            string drawnDetail = null;
            try
            {
                manager = EditorWindow.GetWindow<BrickManagerWindow>();
                manager.position = new Rect(30, 30, 720, 900);
                manager.ForgeStatusDrawnForTests = (heading, detail, ready, rect) => { drawnReady = ready; drawnDetail = detail; };
                manager.Show();
                BuildForgeStatus.RequestRefresh();
                BuildForgeStatus.Tick();
                for (int frame = 0; frame < 120 && (drawnReady != false || drawnDetail == null || !drawnDetail.Contains("Bootstrap")); frame++)
                { manager.Repaint(); yield return null; }
                Assert.That(drawnReady, Is.False, "Game Forge God must visibly report incomplete setup.");
                Assert.That(drawnDetail, Does.Contain("Bootstrap"));

                manager.OpenForgeSetup();
                for (int frame = 0; frame < 120 && !setup; frame++)
                {
                    setup = manager.EmbeddedWindowForTests as BuildForgeWindow;
                    yield return null;
                }
                Assert.That(setup, Is.Not.Null, "The guidance action should embed Build Forge rather than run an installer.");
                Assert.That(manager.ViewingBrickPanel, Is.True);
                for (int frame = 0; frame < 120 && setup.rootVisualElement.Q<Toggle>("step-tick-3") == null; frame++) yield return null;
                BuildForgeStatus.Tick();
                yield return null;
                Assert.That(setup.rootVisualElement.Q<Toggle>("step-tick-3").value, Is.False);

                complete = true;
                BuildForgeStatus.RequestRefresh();
                BuildForgeStatus.Tick();
                Assert.That(BuildForgeStatus.IsComplete, Is.True);
                for (int index = 0; index < BuildForgeStatus.StepCount; index++)
                    Assert.That(setup.rootVisualElement.Q<Toggle>("step-tick-" + index).value, Is.True);
                manager.BackToGod();
                for (int frame = 0; frame < 120 && drawnReady != true; frame++) { manager.Repaint(); yield return null; }
                Assert.That(drawnReady, Is.True, "Returning to God should show the newly verified setup state.");
                for (int index = 0; index < paths.Length; index++)
                    Assert.That(File.Exists(paths[index]) ? File.ReadAllBytes(paths[index]) : null, Is.EqualTo(before[index]), paths[index]);
                Assert.That(EditorBuildSettings.globalScenes.Select(scene => (scene.path, scene.enabled)), Is.EqualTo(buildScenes));
            }
            finally
            {
                if (manager) { manager.ForgeStatusDrawnForTests = null; manager.Close(); }
            }
        }

        private IDisposable Observe(Action changed = null)
        {
            var subscription = BuildForgeStatus.Subscribe(changed ?? (() => { }));
            _subscriptions.Add(subscription);
            return subscription;
        }

        private static string CreateGameDesignFixture(out string root, out string source)
        {
            string fixture = Path.Combine(Path.GetTempPath(), "ForgeGameDesignStatus-" + Guid.NewGuid().ToString("N"));
            root = Path.Combine(fixture, "Project");
            foreach (string folder in new[] { "Assets", "Packages", "ProjectSettings" }) Directory.CreateDirectory(Path.Combine(root, folder));
            string template = Path.Combine(root, "GeurtsGameForgeDocumentation/Tools/AIAgentInstructionTemplates/GameDesign/GameDesignManifest.md");
            Directory.CreateDirectory(Path.GetDirectoryName(template));
            File.WriteAllText(template, "# Project Game Design Manifest\n\n" +
                "<!-- GEURTS-GDD-MANIFEST-BEGIN version=\"0.7.0\" -->\n" +
                "| ID | Path | Purpose | Status | Version | Authority | Tags | SHA256 |\n" +
                "|---|---|---|---|---|---|---|---|\n" +
                "<!-- GEURTS-GDD-MANIFEST-END -->\n", new UTF8Encoding(false));
            source = Path.Combine(fixture, "Design.md");
            File.WriteAllText(source, "# Player-authored design\n", new UTF8Encoding(false));
            return fixture;
        }

        private static void UseGameDesignFixture(string root)
        {
            BuildForgeStatus.ProjectRootForTests = root;
            BuildForgeStatus.EvaluateForTests = () =>
            {
                var result = Steps();
                result[BuildForgeStatus.GameDesignStep] = BuildForgeStatus.EvaluateGameDesign(root);
                return result;
            };
        }

        private static void SetHidden(string path, bool hidden)
        {
            FileAttributes attributes = File.GetAttributes(path);
            File.SetAttributes(path, hidden ? attributes | FileAttributes.Hidden : attributes & ~FileAttributes.Hidden);
        }

        private static IEnumerator WaitForGameDesign(bool complete, string path)
        {
            double deadline = EditorApplication.timeSinceStartup + 4;
            while ((!BuildForgeStatus.IsCurrent || BuildForgeStatus.Steps[BuildForgeStatus.GameDesignStep].Complete != complete ||
                    BuildForgeStatus.PrimaryGameDesignPath != path) && EditorApplication.timeSinceStartup < deadline) yield return null;
            Assert.That(BuildForgeStatus.IsCurrent, Is.True, BuildForgeStatus.WaitingReason);
            Assert.That(BuildForgeStatus.Steps[BuildForgeStatus.GameDesignStep].Complete, Is.EqualTo(complete), BuildForgeStatus.Steps[BuildForgeStatus.GameDesignStep].Detail);
            Assert.That(BuildForgeStatus.PrimaryGameDesignPath, Is.EqualTo(path));
        }

        private static BuildForgeStepStatus[] Steps(int incomplete = -1, string detail = "Setup step needs attention.") =>
            new[] { "Install .gitignore", "Install Codex guide", "Create project folders", "Set up bootstrap scenes", "Game Design Context", "FMOD .gitattributes" }
                .Select((name, index) => new BuildForgeStepStatus(name, index != incomplete,
                    index == incomplete ? detail : "Verified.")).ToArray();
    }
}
