// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Installed Brick Menus Window behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class InstalledBrickMenusWindowTests
    {
        /// <summary>Runs the explicitly selected wait for editor workflow through its owning service.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnitySetUp] public IEnumerator WaitForEditor() => EditorTestReadiness.WaitForIdle();

        /// <summary>The real dashboard hides absent packages, wraps long names, defers opening and removes stale rows.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator OnlyInstalledMenusAreVisibleAndOpenAfterGui()
        {
            BrickManagerWindow window = null;
            try
            {
                window = ScriptableObject.CreateInstance<BrickManagerWindow>();
                var refresh = (EditorApplication.CallbackFunction)Delegate.CreateDelegate(typeof(EditorApplication.CallbackFunction), window,
                    typeof(BrickManagerWindow).GetMethod("RefreshOnOpen", BindingFlags.NonPublic | BindingFlags.Instance));
                EditorApplication.delayCall -= refresh;
                var controller = (BrickManagerController)typeof(BrickManagerWindow).GetField("_controller", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window);
                var installed = new BrickEntry
                {
                    Installed = UpdateStatusTests.Package("0.9.1", new string('a', 40)),
                    Catalogue = new CatalogueEntry { id = "com.geurts.gameforge.menu_fixture",
                        name = "Geurts Game Forge Commandments with a deliberately long readable menu name", description = "Installed test brick", released = true }
                };
                typeof(UnityEditor.PackageManager.PackageInfo).GetField("m_Name", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(installed.Installed, "com.geurts.gameforge.menu_fixture");
                var absent = new BrickEntry { Catalogue = new CatalogueEntry { id = "com.geurts.gameforge.absent", name = "Uninstalled brick", description = "Available test brick", released = true } };
                var planned = new BrickEntry { Catalogue = new CatalogueEntry { id = "com.geurts.gameforge.planned", name = "Planned brick", description = "Planned test brick", released = false } };
                controller.Entries.Clear(); controller.Entries.AddRange(new[] { installed, absent, planned });
                // Catalogue search must not hide the installed-menu section.
                typeof(BrickManagerWindow).GetField("_search", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(window, "no catalogue matches");
                var shown = new HashSet<string>();
                int paints = 0;
                Rect button = default, name = default;
                window.BrickMenuDrawnForTests = (entry, label, action) =>
                {
                    shown.Add(entry.Id); name = label; paints++;
                    button = new Rect(GUIUtility.GUIToScreenPoint(action.position) - window.position.position, action.size);
                    Assert.That(label.xMax, Is.LessThanOrEqualTo(action.xMin));
                };
                int opened = 0;
                bool duringGui = false;
                window.OpenBrickMenuForTests = entry => { Assert.That(entry, Is.SameAs(installed)); opened++; duringGui |= Event.current != null; };
                window.Show();
                window.position = new Rect(40, 40, 560, 440);
                double deadline = EditorApplication.timeSinceStartup + 5;
                while (paints < 3 && EditorApplication.timeSinceStartup < deadline) { window.Repaint(); yield return null; }
                Assert.That(paints, Is.GreaterThanOrEqualTo(3), "Wait for layout after restoring the window's saved position.");
                Assert.That(shown, Is.EquivalentTo(new[] { "com.geurts.gameforge.menu_fixture" }));
                Assert.That(name.height, Is.GreaterThan(25), "The long name must wrap beside the button at " + window.position + "; name " + name + "; button " + button);
                Assert.That(button.xMin, Is.GreaterThan(0));
                Assert.That(button.xMax, Is.LessThan(window.position.width));
                deadline = EditorApplication.timeSinceStartup + 5;
                while (button.yMax >= window.position.height - 15 && EditorApplication.timeSinceStartup < deadline)
                {
                    window.SendEvent(new Event { type = EventType.ScrollWheel,
                        // Keep the pointer in the dashboard scroll area beneath any expanded pinned status.
                        mousePosition = new Vector2(window.position.width / 2, window.position.height - 35), delta = new Vector2(0, 3) });
                    window.Repaint(); yield return null;
                }
                Assert.That(button.yMin, Is.GreaterThan(0));
                Assert.That(button.yMax, Is.LessThan(window.position.height));
                window.SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = button.center });
                window.SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = button.center });
                deadline = EditorApplication.timeSinceStartup + 5;
                while (opened == 0 && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(opened, Is.EqualTo(1));
                Assert.That(duringGui, Is.False, "Menu opening must run outside Odin layout.");
                installed.Installed = null;
                shown.Clear();
                for (int frame = 0; frame < 5; frame++) { window.Repaint(); yield return null; }
                Assert.That(shown, Is.Empty, "Removing a package must remove its menu row.");
                LogAssert.NoUnexpectedReceived();
            }
            finally { if (window) window.Close(); }
        }
    }
}
