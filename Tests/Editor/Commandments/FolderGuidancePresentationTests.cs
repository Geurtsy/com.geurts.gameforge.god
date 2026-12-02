// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor.Commandments.Tests
{
    /// <summary>Checks the optional folder owner's guidance in native standalone and God-owned views without desktop input.</summary>
    internal sealed class FolderGuidancePresentationTests
    {
        /// <summary>Checks that expanded Help and fresh-update controls are reachable at both supported widths and hosts.</summary>
        /// <returns>The isolated Editor coroutine checking visible guidance, navigation and retained owner lifetime.</returns>
        [UnityTest]
        public IEnumerator FreshUpdateGuidanceIsReachableInBothHosts()
        {
            var (ownerType, package) = CurrentAngels();
            var standalone = (EditorWindow)ScriptableObject.CreateInstance(ownerType);
            var god = ScriptableObject.CreateInstance<BrickManagerWindow>();
            try
            {
                standalone.ShowUtility(); god.ShowUtility();
                foreach (bool embedded in new[] { false, true })
                {
                    if (embedded) god.OpenBrickPanel(new BrickEntry { Installed = package });
                    EditorWindow host = embedded ? god : standalone;
                    foreach (int width in new[] { 1000, 560 })
                    {
                        host.position = new Rect(40, 40, width, 900);
                        for (int frame = 0; frame < 15; frame++) { host.Repaint(); yield return null; }
                        var root = host.rootVisualElement;
                        var guidance = AssertFolderActions(root);
                        var help = root.Q<Foldout>("angels-tool-help"); help.value = true;
                        var scroll = guidance.GetFirstAncestorOfType<ScrollView>(); scroll.ScrollTo(help);
                        for (int frame = 0; frame < 5; frame++) { host.Repaint(); yield return null; }
                        Assert.That(help.worldBound.height, Is.GreaterThan(70));
                        help.value = false; scroll.ScrollTo(guidance);
                        for (int frame = 0; frame < 5; frame++) { host.Repaint(); yield return null; }
                        Assert.That(guidance.worldBound.height, Is.GreaterThan(width == 1000 ? 35 : 60));
                        Assert.That(root.Q<Button>("angels_open_commandments").worldBound.yMin, Is.GreaterThanOrEqualTo(guidance.worldBound.yMax));
                        if (embedded) Assert.That(root.Q<Button>("brick_panel_back").worldBound.y, Is.LessThan(40));
                    }
                    if (embedded) god.BackToGod();
                }
                Assert.That(standalone, Is.Not.Null, "God disposes only its independent view.");
                Assert.That(CommandmentsIntegration.IsBusy, Is.False, "Viewing instructions must never dispatch an Update.");
            }
            finally { god.Close(); standalone.Close(); }
        }

        /// <summary>Checks required folder instructions and actions with standalone and embedded control trees offline.</summary>
        [Test]
        public void FreshUpdateGuidanceIncludesAllScopedTargets()
        {
            var (ownerType, package) = CurrentAngels();
            var standalone = (EditorWindow)ScriptableObject.CreateInstance(ownerType);
            var god = ScriptableObject.CreateInstance<BrickManagerWindow>();
            try
            {
                ownerType.GetMethod("CreateGUI").Invoke(standalone, null);
                AssertFolderActions(standalone.rootVisualElement);
                god.OpenBrickPanel(new BrickEntry { Installed = package });
                AssertFolderActions(god.rootVisualElement);
                god.BackToGod();
                Assert.That(standalone != null, Is.True);
                Assert.That(CommandmentsIntegration.IsBusy, Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(god); UnityEngine.Object.DestroyImmediate(standalone); }
        }

        /// <summary>Resolves the optional Angels package and window capable of presenting current folder guidance.</summary>
        /// <returns>The owner window type and registered package.</returns>
        private static (Type Window, UnityEditor.PackageManager.PackageInfo Package) CurrentAngels()
        {
            Type ownerType = Type.GetType("Geurts.GameForge.Angels.Editor.AngelsWindow, Geurts.GameForge.Angels.Editor", false);
            var package = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages()
                .FirstOrDefault(item => item.name == "com.geurts.gameforge.angels");
            if (ownerType == null || package == null || !Version.TryParse(package.version, out Version version) || version < new Version(0, 12, 13))
                Assert.Ignore("Angels 0.12.13 or newer is required to check its current folder guidance.");
            return (ownerType, package);
        }

        /// <summary>Checks the approved content prerequisite and the actions available in the Angels folder tool.</summary>
        /// <param name="root">The standalone or embedded control tree.</param>
        /// <returns>The folder guidance callout used in subsequent interaction checks.</returns>
        private static HelpBox AssertFolderActions(VisualElement root)
        {
            var guidance = root.Q<HelpBox>("angels_folder_update_guidance");
            Assert.That(guidance, Is.Not.Null);
            Assert.That(guidance.text, Does.Contain("every run").And.Contain("fresh confirmation")
                .And.Contain("managed documentation, three Copilot files and portable root route").And.Contain("offline"));
            Assert.That(root.Q<Button>("angels_open_commandments"), Is.Not.Null);
            Assert.That(root.Q<Button>("angels-create-folders"), Is.Not.Null);
            Assert.That(root.Q<Foldout>("angels-tool-help"), Is.Not.Null);
            return guidance;
        }
    }
}
