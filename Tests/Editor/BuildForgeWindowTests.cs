// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
using System.IO;
using System.Linq;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Tests
{
    public sealed class BuildForgeWindowTests
    {
        /// <summary>Opening the menu displays verified read-only ticks without running any installer or changing scene lists.</summary>
        [UnityTest]
        public IEnumerator OpeningBuildForgeShowsSixStepsWithoutChangingProjectContent()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string[] paths = { Path.Combine(root, ".gitignore"), Path.Combine(root, ".gitattributes"), Path.Combine(root, "AGENTS.md"),
                Path.Combine(root, BuildForgeSetup.BootScenePath), Path.Combine(root, BuildForgeSetup.DevelopmentScenePath),
                Path.Combine(root, BuildForgeGameDesign.ManifestPath) };
            bool designDirectoryExisted = Directory.Exists(Path.Combine(root, "Docs/GameDesign"));
            var before = paths.Select(path => File.Exists(path) ? File.ReadAllBytes(path) : null).ToArray();
            var scenes = EditorBuildSettings.globalScenes.Select(scene => (scene.path, scene.enabled)).ToArray();
            BuildForgeWindow window = null;
            try
            {
                BuildForgeSetup.ShowBuildForge();
                window = Resources.FindObjectsOfTypeAll<BuildForgeWindow>().Single();
                for (int frame = 0; frame < 120 && window.rootVisualElement.Q<Toggle>("step-tick-4") == null; frame++) yield return null;
                Assert.That(BuildForgeStatus.StepCount, Is.EqualTo(6));
                for (int index = 0; index < BuildForgeStatus.StepCount; index++)
                {
                    var tick = window.rootVisualElement.Q<Toggle>("step-tick-" + index);
                    Assert.That(tick, Is.Not.Null, "Every setup step needs a visible tick.");
                    Assert.That(tick.enabledSelf, Is.False, "Completion cannot be set by clicking a checkbox.");
                    Assert.That(window.rootVisualElement.Q<Button>(index == BuildForgeStatus.GameDesignStep ? "import-game-design" : "step-action-" + index), Is.Not.Null);
                }
                Assert.That(window.rootVisualElement.Q<Button>("recheck-setup"), Is.Not.Null);
                Assert.That(window.rootVisualElement.Q<Button>("step-action-5").text, Is.EqualTo("Install FMOD .gitattributes"));
                Assert.That(window.rootVisualElement.Q<Button>("next-step"), Is.Not.Null);
                var import = window.rootVisualElement.Q<Button>("import-game-design");
                Assert.That(import, Is.Not.Null);
                Assert.That(window.rootVisualElement.Q<VisualElement>("setup-step-4").Contains(import), Is.True,
                    "The Game Design import belongs inside its numbered setup card.");
                Assert.That(import.text, Does.Contain("Add Markdown file"));
                var batch = window.rootVisualElement.Q<Button>("import-game-design-batch");
                Assert.That(batch, Is.Not.Null);
                Assert.That(batch.enabledSelf, Is.False, "An empty queue must not start an import.");
                Assert.That(window.rootVisualElement.Q<VisualElement>("game-design-documents"), Is.Not.Null);
                Assert.That(import.tooltip, Does.Contain(import.enabledSelf ? ".md" : "Wait"));
                Assert.That(window.rootVisualElement.Q<Button>("open-game-design"), Is.Not.Null);
                Assert.That(window.rootVisualElement.Q<Label>("step-detail-4").text, Is.Not.Empty);
                yield return null;
                for (int index = 0; index < paths.Length; index++)
                    Assert.That(File.Exists(paths[index]) ? File.ReadAllBytes(paths[index]) : null, Is.EqualTo(before[index]), paths[index]);
                Assert.That(EditorBuildSettings.globalScenes.Select(scene => (scene.path, scene.enabled)), Is.EqualTo(scenes));
                Assert.That(Directory.Exists(Path.Combine(root, "Docs/GameDesign")), Is.EqualTo(designDirectoryExisted));
            }
            finally { if (window) window.Close(); }
        }

        /// <summary>Completed borders track the same verified state as ticks, including invalidation and busy transitions.</summary>
        [UnityTest]
        public IEnumerator CompletedBordersFollowVerifiedTicksAndClearWhileStatusIsPendingOrBusy()
        {
            Assert.That(BuildForgeStatus.ObserverCount, Is.Zero, "Close Forge windows before running isolated window tests.");
            var previousEvaluator = BuildForgeStatus.EvaluateForTests;
            var previousWaitingReason = BuildForgeStatus.WaitingReasonForTests;
            var complete = new bool[BuildForgeStatus.StepCount];
            string waiting = null;
            BuildForgeWindow window = null;
            try
            {
                BuildForgeStatus.EvaluateForTests = () => complete.Select((value, index) =>
                    new BuildForgeStepStatus("Step " + index, value, value ? "Verified" : "Required setup is missing")).ToArray();
                BuildForgeStatus.WaitingReasonForTests = () => waiting;
                BuildForgeWindow.ShowWindow();
                window = Resources.FindObjectsOfTypeAll<BuildForgeWindow>().Single();
                for (int frame = 0; frame < 120 && window.rootVisualElement.Q<Toggle>("step-tick-4") == null; frame++) yield return null;
                BuildForgeStatus.RequestRefresh();
                BuildForgeStatus.Tick();
                AssertStepPresentation(window, complete);

                for (int index = 0; index < complete.Length; index++) complete[index] = true;
                BuildForgeStatus.RequestRefresh();
                BuildForgeStatus.Tick();
                Assert.That(BuildForgeStatus.IsComplete, Is.True);
                AssertStepPresentation(window, complete);

                // A stale result must lose both its border and tick before the next verification can run.
                BuildForgeStatus.RequestRefresh();
                Assert.That(BuildForgeStatus.IsCurrent, Is.False);
                AssertStepPresentation(window, new bool[BuildForgeStatus.StepCount]);
                complete[0] = complete[2] = false;
                BuildForgeStatus.Tick();
                Assert.That(BuildForgeStatus.IsCurrent, Is.True);
                AssertStepPresentation(window, complete);

                int evaluations = BuildForgeStatus.EvaluationCount;
                waiting = "Unity is importing project assets.";
                BuildForgeStatus.Tick();
                Assert.That(BuildForgeStatus.IsCurrent, Is.False);
                Assert.That(BuildForgeStatus.EvaluationCount, Is.EqualTo(evaluations), "Busy status cannot verify the cached result.");
                AssertStepPresentation(window, new bool[BuildForgeStatus.StepCount]);

                waiting = null;
                BuildForgeStatus.Tick();
                Assert.That(BuildForgeStatus.IsCurrent, Is.True);
                AssertStepPresentation(window, complete);
            }
            finally
            {
                if (window) window.Close();
                BuildForgeStatus.EvaluateForTests = previousEvaluator;
                BuildForgeStatus.WaitingReasonForTests = previousWaitingReason;
                BuildForgeStatus.RequestRefresh();
                Assert.That(BuildForgeStatus.ObserverCount, Is.Zero, "Closing the window must release its status subscription.");
            }
        }

        private static void AssertStepPresentation(BuildForgeWindow window, bool[] complete)
        {
            Color verified = ForgeEditorTheme.Green;
            for (int index = 0; index < complete.Length; index++)
            {
                var card = window.rootVisualElement.Q<VisualElement>("setup-step-" + index);
                var tick = window.rootVisualElement.Q<Toggle>("step-tick-" + index);
                Assert.That(card, Is.Not.Null, "Setup card " + index);
                var section = card as Foldout;
                Assert.That(section, Is.Not.Null, "Every setup section must retain a labelled collapsible header.");
                Assert.That(section.text, Does.Contain(!BuildForgeStatus.IsCurrent ? "Not checked" : complete[index] ? "Checked" : "Warning"));
                Assert.That(section.Q<Image>().image, Is.Not.Null);
                bool expanded = section.value; section.SetValueWithoutNotify(false);
                Assert.That(section.text, Is.Not.Empty, "Closed headers retain the verification state.");
                section.SetValueWithoutNotify(expanded);
                Assert.That(tick, Is.Not.Null, "Setup tick " + index);
                Assert.That(tick.value, Is.EqualTo(complete[index]), "Tick for step " + index);
                Assert.That(card.ClassListContains("setup-step-complete"), Is.EqualTo(complete[index]), "Completion styling for step " + index);
                Color expected = complete[index] ? verified : ForgeEditorTheme.Border;
                Assert.That(new[] { card.style.borderTopColor.value, card.style.borderRightColor.value,
                    card.style.borderBottomColor.value, card.style.borderLeftColor.value }, Is.All.EqualTo(expected), "Border colors for step " + index);
                Assert.That(new[] { card.style.borderTopWidth.value, card.style.borderRightWidth.value,
                    card.style.borderBottomWidth.value, card.style.borderLeftWidth.value }, Is.All.EqualTo(2f), "Border space remains stable for step " + index);
            }
        }
    }
}
