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
    /// <summary>Exercises Build Forge Window behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class BuildForgeWindowTests
    {
        /// <summary>Asserts setup Borders And Info Boxes Follow Verified State At Normal Narrow And Embedded Sizes using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator SetupBordersAndInfoBoxesFollowVerifiedStateAtNormalNarrowAndEmbeddedSizes()
        {
            Assert.That(BuildForgeStatus.ObserverCount, Is.Zero);
            var evaluate = BuildForgeStatus.EvaluateForTests;
            var foundation = BuildForgeStatus.EvaluateFoundationForTests;
            var waiting = BuildForgeStatus.WaitingReasonForTests;
            bool ready = false; string pause = "Unity is importing. Wait for local verification.";
            BuildForgeStatus.EvaluateForTests = () => new[] { new BuildForgeStepStatus("BigBang bootstrap", ready, ready ? "Saved bootstrap is verified." : "Required bootstrap is missing.") };
            BuildForgeStatus.EvaluateFoundationForTests = () => new CommandmentsReadiness(ready, null, ready ? "Compatible local Commandments are verified." : "Local Commandments are missing.");
            BuildForgeStatus.WaitingReasonForTests = () => pause;
            BuildForgeWindow window = null; BrickManagerWindow god = null;
            try
            {
                window = ScriptableObject.CreateInstance<BuildForgeWindow>(); window.Show(); window.position = new Rect(40, 40, 1000, 760);
                for (int frame = 0; frame < 15; frame++) { window.Repaint(); yield return null; }
                BuildForgeStatus.Tick();
                AssertSetupState(window.rootVisualElement, Color.Lerp(ForgeEditorTheme.Error, ForgeEditorTheme.Warning, 0.5f), "waiting", false);
                BrickPanelTests.AssertBodyHasVisibleContent(window, "Build Forge waiting", "normal-waiting");
                pause = null; BuildForgeStatus.Tick();
                for (int frame = 0; frame < 4; frame++) yield return null;
                AssertSetupState(window.rootVisualElement, ForgeEditorTheme.Error, "Action required", false);
                Assert.That(window.rootVisualElement.Q<HelpBox>("setup-step-0-status").text, Does.Contain("Open Commandments"));
                BrickPanelTests.AssertBodyHasVisibleContent(window, "Build Forge action required", "normal-action-required");
                ready = true; BuildForgeStatus.RequestRefresh();
                AssertSetupState(window.rootVisualElement, Color.Lerp(ForgeEditorTheme.Error, ForgeEditorTheme.Warning, 0.5f), "waiting", false);
                BuildForgeStatus.Tick();
                for (int frame = 0; frame < 4; frame++) yield return null;
                AssertSetupState(window.rootVisualElement, ForgeEditorTheme.Green, "Verified ready", true);
                BrickPanelTests.AssertBodyHasVisibleContent(window, "Build Forge ready", "normal-ready");
                window.position = new Rect(40, 40, 520, 760);
                for (int frame = 0; frame < 6; frame++) yield return null;
                var box = window.rootVisualElement.Q<HelpBox>("foundation-status-status");
                var card = window.rootVisualElement.Q<VisualElement>("foundation-status");
                Assert.That(box.worldBound.width, Is.GreaterThan(300));
                Assert.That(box.worldBound.xMax, Is.LessThanOrEqualTo(card.worldBound.xMax));
                var help = window.rootVisualElement.Q<Foldout>("build-forge-help"); help.value = true;
                for (int frame = 0; frame < 6; frame++) yield return null;
                var helpText = help.contentContainer.Q<Label>();
                float textHeight = helpText.MeasureTextSize(helpText.text, helpText.resolvedStyle.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;
                Assert.That(helpText.resolvedStyle.height, Is.GreaterThanOrEqualTo(textHeight - 1));
                Assert.That(card.worldBound.yMin, Is.GreaterThanOrEqualTo(help.worldBound.yMax + ForgeEditorTheme.SectionGap - 1), "Expanded Help retains a section gap before the next workflow.");
                help.value = false;
                for (int frame = 0; frame < 3; frame++) yield return null;
                BrickPanelTests.AssertBodyHasVisibleContent(window, "Build Forge narrow", "narrow-ready");
                var scroll = window.rootVisualElement.Q<ScrollView>("forge-scroll");
                scroll.ScrollTo(window.rootVisualElement.Q<Button>("refresh-catalogue"));
                for (int frame = 0; frame < 4; frame++) yield return null;
                Assert.That(window.rootVisualElement.Q<Button>("refresh-catalogue").worldBound.Overlaps(scroll.worldBound), Is.True);
                BrickPanelTests.AssertBodyHasVisibleContent(window, "Build Forge lower actions", "narrow-scrolled");

                god = ScriptableObject.CreateInstance<BrickManagerWindow>(); god.PanelTypeForTests = entry => typeof(BuildForgeWindow);
                god.Show(); god.position = new Rect(40, 40, 520, 760);
                var package = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Single(item => item.name == BrickHost.GodId);
                god.OpenBrickPanel(new BrickEntry { Installed = package }); BuildForgeStatus.Tick();
                for (int frame = 0; frame < 12; frame++) { god.Repaint(); yield return null; }
                Assert.That(god.EmbeddedWindowForTests, Is.Not.SameAs(window));
                AssertSetupState(god.rootVisualElement, ForgeEditorTheme.Green, "Verified ready", true);
                var back = god.rootVisualElement.Q<Button>("brick_panel_back"); float backY = back.worldBound.y;
                BrickPanelTests.AssertBodyHasVisibleContent(god, "Build Forge embedded", "embedded-ready");
                god.rootVisualElement.Q<ScrollView>("forge-scroll").ScrollTo(god.rootVisualElement.Q<Button>("refresh-catalogue"));
                for (int frame = 0; frame < 4; frame++) yield return null;
                Assert.That(back.worldBound.y, Is.EqualTo(backY));
                god.BackToGod(); Assert.That(window != null, Is.True, "Back disposes only God's owned view.");
            }
            finally
            {
                if (god) god.Close(); if (window) window.Close();
                BuildForgeStatus.EvaluateForTests = evaluate; BuildForgeStatus.EvaluateFoundationForTests = foundation;
                BuildForgeStatus.WaitingReasonForTests = waiting;
            }
            Assert.That(BuildForgeStatus.ObserverCount, Is.Zero);
        }
        private static void AssertSetupState(VisualElement root, Color color, string caption, bool verified)
        {
            foreach (string id in new[] { "foundation-status", "setup-step-0" })
            {
                var card = root.Q<VisualElement>(id); var box = root.Q<HelpBox>(id + "-status");
                Assert.That(card.style.borderLeftColor.value, Is.EqualTo(color));
                Assert.That(card.style.borderRightColor.value, Is.EqualTo(color));
                Assert.That(box.style.borderLeftColor.value, Is.EqualTo(color));
                Assert.That(box.text, Does.Contain(caption));
                Assert.That(box.messageType, Is.EqualTo(HelpBoxMessageType.Info), "Verified readiness uses informational severity.");
            }
            Assert.That(root.Q<Toggle>("step-tick-0").value, Is.EqualTo(verified));
            if (!verified) Assert.That(root.Q<Button>("step-action-0").enabledSelf, Is.False);
        }

        /// <summary>Asserts opening Shows Scoped Foundation And Bootstrap Without Mutation using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator OpeningShowsScopedFoundationAndBootstrapWithoutMutation()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string[] paths = { ".gitignore", ".gitattributes", "AGENTS.md", BuildForgeSetup.BootScenePath, BuildForgeSetup.DevelopmentScenePath, "Docs/GameDesign/GameDesignManifest.md" };
            var before = paths.Select(path => File.Exists(Path.Combine(root, path)) ? File.ReadAllBytes(Path.Combine(root, path)) : null).ToArray();
            var scenes = EditorBuildSettings.globalScenes.Select(scene => (scene.path, scene.enabled)).ToArray();
            BuildForgeWindow window = null;
            try
            {
                BuildForgeWindow.ShowWindow(); window = Resources.FindObjectsOfTypeAll<BuildForgeWindow>().Single();
                for (int i = 0; i < 120 && window.rootVisualElement.Q<Toggle>("step-tick-0") == null; i++) yield return null;
                var tick = window.rootVisualElement.Q<Toggle>("step-tick-0"); Assert.That(tick, Is.Not.Null); Assert.That(tick.enabledSelf, Is.False);
                Assert.That(window.rootVisualElement.Q<VisualElement>("foundation-status"), Is.Not.Null);
                Assert.That(window.rootVisualElement.Q<Button>("refresh-catalogue"), Is.Not.Null);
                Assert.That(window.rootVisualElement.Q<Button>("import-game-design"), Is.Null);
                Assert.That(window.rootVisualElement.Q<Button>("implant-console"), Is.Null);
                for (int i = 0; i < paths.Length; i++) Assert.That(File.Exists(Path.Combine(root, paths[i])) ? File.ReadAllBytes(Path.Combine(root, paths[i])) : null, Is.EqualTo(before[i]), paths[i]);
                Assert.That(EditorBuildSettings.globalScenes.Select(scene => (scene.path, scene.enabled)), Is.EqualTo(scenes));
            }
            finally { if (window) window.Close(); }
        }
    }
}
