// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Geurts.GameForge.Documentation;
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
            Assert.That(BuildForgeStatus.CompletedCount, Is.EqualTo(3));
            Assert.That(BuildForgeStatus.NextStep, Is.EqualTo(2));
            Assert.That(BuildForgeStatus.Steps[2].Detail, Does.Contain("removed"));

            int beforeRepair = notifications;
            failingStep = -1;
            BuildForgeStatus.RequestRefresh();
            BuildForgeStatus.Tick();
            Assert.That(BuildForgeStatus.IsComplete, Is.True);
            Assert.That(notifications, Is.GreaterThan(beforeRepair));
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
            string directory = Path.Combine(Path.GetTempPath(), "ForgeGuidePolling" + Guid.NewGuid().ToString("N"));
            string target = Path.Combine(directory, "AGENTS.md");
            byte[] payload = BuildForgeIntegration.LoadCodexGuide(BuildForgeStatus.ProjectRoot);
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

        /// <summary>Brick Manager guides an incomplete project to the same read-only checklist and both windows show its repaired state.</summary>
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
                Assert.That(drawnReady, Is.False, "Brick Manager must visibly report incomplete setup.");
                Assert.That(drawnDetail, Does.Contain("Bootstrap"));

                manager.OpenForgeSetup();
                for (int frame = 0; frame < 120 && !setup; frame++)
                {
                    setup = Resources.FindObjectsOfTypeAll<BuildForgeWindow>().FirstOrDefault();
                    yield return null;
                }
                Assert.That(setup, Is.Not.Null, "The guidance action should open Build Forge rather than run an installer.");
                for (int frame = 0; frame < 120 && setup.rootVisualElement.Q<Toggle>("step-tick-3") == null; frame++) yield return null;
                BuildForgeStatus.Tick();
                yield return null;
                Assert.That(setup.rootVisualElement.Q<Toggle>("step-tick-3").value, Is.False);

                complete = true;
                BuildForgeStatus.RequestRefresh();
                BuildForgeStatus.Tick();
                for (int frame = 0; frame < 120 && drawnReady != true; frame++) { manager.Repaint(); yield return null; }
                Assert.That(drawnReady, Is.True, "Brick Manager should reflect a successfully rechecked setup without reopening.");
                Assert.That(BuildForgeStatus.IsComplete, Is.True);
                for (int index = 0; index < BuildForgeStatus.StepCount; index++)
                    Assert.That(setup.rootVisualElement.Q<Toggle>("step-tick-" + index).value, Is.True);
                for (int index = 0; index < paths.Length; index++)
                    Assert.That(File.Exists(paths[index]) ? File.ReadAllBytes(paths[index]) : null, Is.EqualTo(before[index]), paths[index]);
                Assert.That(EditorBuildSettings.globalScenes.Select(scene => (scene.path, scene.enabled)), Is.EqualTo(buildScenes));
            }
            finally
            {
                if (setup) setup.Close();
                if (manager) { manager.ForgeStatusDrawnForTests = null; manager.Close(); }
            }
        }

        private IDisposable Observe(Action changed = null)
        {
            var subscription = BuildForgeStatus.Subscribe(changed ?? (() => { }));
            _subscriptions.Add(subscription);
            return subscription;
        }

        private static BuildForgeStepStatus[] Steps(int incomplete = -1, string detail = "Setup step needs attention.") =>
            new[] { "Install .gitignore", "Install Codex guide", "Create project folders", "Set up bootstrap scenes" }
                .Select((name, index) => new BuildForgeStepStatus(name, index != incomplete,
                    index == incomplete ? detail : "Verified.")).ToArray();
    }
}
