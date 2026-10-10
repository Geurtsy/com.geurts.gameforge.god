// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Linq;
using Geurts.GameForge.God.Tests;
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
        /// <summary>Renders expanded Help and fresh-update instructions at normal and narrow widths through both supported hosts.</summary>
        /// <returns>The isolated Editor coroutine checking visible guidance, navigation and retained owner lifetime.</returns>
        [UnityTest]
        public IEnumerator FreshUpdateGuidanceIsReachableInBothHosts()
        {
            Type ownerType = Type.GetType("Geurts.GameForge.Angels.Editor.AngelsWindow, Geurts.GameForge.Angels.Editor", false);
            var package = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().FirstOrDefault(item => item.name == "com.geurts.gameforge.angels");
            if (ownerType == null || package == null) Assert.Ignore("The optional Angels candidate must be installed for this combined presentation check.");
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
                        var guidance = root.Q<HelpBox>("angels_folder_update_guidance");
                        Assert.That(guidance, Is.Not.Null);
                        Assert.That(guidance.text, Does.Contain("every run").And.Contain("four-target success").And.Contain("offline"));
                        Assert.That(root.Q<Button>("angels_open_commandments"), Is.Not.Null);
                        Assert.That(root.Q<Button>("angels-create-folders"), Is.Not.Null);
                        var help = root.Q<Foldout>("angels-tool-help"); help.value = true;
                        var scroll = guidance.GetFirstAncestorOfType<ScrollView>(); scroll.ScrollTo(help);
                        for (int frame = 0; frame < 5; frame++) { host.Repaint(); yield return null; }
                        Assert.That(help.worldBound.height, Is.GreaterThan(70));
                        BrickPanelTests.AssertBodyHasVisibleContent(host, "Angels folder Help", "folders_" + (embedded ? "embedded" : "standalone") + "_" + width + "_help");
                        help.value = false; scroll.ScrollTo(guidance);
                        for (int frame = 0; frame < 5; frame++) { host.Repaint(); yield return null; }
                        Assert.That(guidance.worldBound.height, Is.GreaterThan(width == 1000 ? 35 : 60));
                        Assert.That(root.Q<Button>("angels_open_commandments").worldBound.yMin, Is.GreaterThanOrEqualTo(guidance.worldBound.yMax));
                        if (embedded) Assert.That(root.Q<Button>("brick_panel_back").worldBound.y, Is.LessThan(40));
                        BrickPanelTests.AssertBodyHasVisibleContent(host, "Angels folder instructions", "folders_" + (embedded ? "embedded" : "standalone") + "_" + width + "_guidance");
                    }
                    if (embedded) god.BackToGod();
                }
                Assert.That(standalone, Is.Not.Null, "God disposes only its independent view.");
                Assert.That(CommandmentsIntegration.IsBusy, Is.False, "Viewing instructions must never dispatch an Update.");
            }
            finally { god.Close(); standalone.Close(); }
        }
    }
}
