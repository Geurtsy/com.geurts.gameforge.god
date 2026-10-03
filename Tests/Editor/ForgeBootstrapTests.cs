// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
using System;
using System.IO;
using System.Linq;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using QFSW.QC;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Geurts.GameForge.God.Tests
{
    public sealed class ForgeBootstrapTests
    {
        /// <summary>Exercises the generated bootstrap and real console twice without domain reload, including an already loaded target.</summary>
        [UnityTest, Category("BuildForgeIntegration")]
        public IEnumerator BootstrapLoadsInitialSceneOnceAndRetainsServicesAcrossRepeatedPlay()
            => VerifyBootstrap(EnterPlayModeOptions.DisableDomainReload);

        /// <summary>Existing scene objects reconnect their service and input listeners when neither domain nor scene reload runs.</summary>
        [UnityTest, Category("BuildForgeIntegration")]
        public IEnumerator BootstrapRetainsServicesWhenBothReloadsAreDisabled()
            => VerifyBootstrap(EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload);

        private IEnumerator VerifyBootstrap(EnterPlayModeOptions options)
        {
            if (!File.Exists(Path.Combine(Application.dataPath, "../BuildForgeValidation.marker")) || !File.Exists(BuildForgeSetup.BootScenePath))
                Assert.Ignore("Run BuildForgeValidation.Setup in an isolated project first. This integration test uses its real generated scenes and console.");
            var previousStart = EditorSceneManager.playModeStartScene;
            bool previousEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            var previousOptions = EditorSettings.enterPlayModeOptions;
            try
            {
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(BuildForgeSetup.BootScenePath);
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = options;
                for (int pass = 0; pass < 2; pass++)
                {
                    yield return new EnterPlayMode();
                    double deadline = Time.realtimeSinceStartupAsDouble + 15;
                    while (SceneManager.GetActiveScene().path != ForgeBootstrap.DefaultScenePath && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                    Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(ForgeBootstrap.DefaultScenePath));
                    var boot = SceneManager.GetSceneByPath(BuildForgeSetup.BootScenePath);
                    Assert.That(boot.isLoaded, Is.True);
                    Assert.That(Object.FindObjectsByType<ForgeBootstrap>().Length, Is.EqualTo(1));
                    var consoles = Object.FindObjectsByType<QuantumConsole>();
                    Assert.That(consoles.Length, Is.EqualTo(1));
                    Assert.That(consoles[0].gameObject.scene, Is.EqualTo(boot), "The console belongs to the retained ordinary bootstrap scene.");
                    Assert.That(DeveloperConsoleBridge.CurrentConsole, Is.SameAs(consoles[0]));
                    Assert.That(QuantumConsole.Instance, Is.Null, "Vendor persistence singleton must remain disabled.");
                    var events = Object.FindObjectsByType<ForgeEventSystemLifetime>();
                    Assert.That(events.Length, Is.EqualTo(1));
                    Assert.That(events[0].gameObject.scene, Is.EqualTo(boot));
                    Assert.That(ForgeBootstrap.RequireOwnershipScene(), Is.EqualTo(boot));
                    var host = ForgeBootstrap.CreateRuntimeHost("CTRL_GameForge_OwnershipProbe");
                    Assert.That(host.scene, Is.EqualTo(boot), "An active content scene must not receive application-wide hosts.");
                    Object.Destroy(host);
                    var bootstrapOwner = Object.FindAnyObjectByType<ForgeBootstrap>();
                    bootstrapOwner.enabled = false;
                    int objectsBefore = Object.FindObjectsByType<Transform>().Length;
                    Assert.Throws<InvalidOperationException>(() => ForgeBootstrap.CreateRuntimeHost("CTRL_GameForge_RejectedProbe"));
                    Assert.That(Object.FindObjectsByType<Transform>().Length, Is.EqualTo(objectsBefore), "A missing owner must fail before creating a root.");
                    bootstrapOwner.enabled = true;
                    consoles[0].Activate();
                    Assert.That(consoles[0].IsActive, Is.True);
                    consoles[0].Deactivate();
                    var second = new GameObject("Already loaded scene check", typeof(ForgeBootstrap));
                    SceneManager.MoveGameObjectToScene(second, boot);
                    yield return null;
                    yield return null;
                    Assert.That(Enumerable.Range(0, SceneManager.sceneCount).Count(index => SceneManager.GetSceneAt(index).path == ForgeBootstrap.DefaultScenePath), Is.EqualTo(1));
                    Object.Destroy(second);
                    yield return new ExitPlayMode();
                }
            }
            finally
            {
                EditorSceneManager.playModeStartScene = previousStart;
                EditorSettings.enterPlayModeOptions = previousOptions;
                EditorSettings.enterPlayModeOptionsEnabled = previousEnabled;
            }
        }

        /// <summary>Runtime placement cannot create authoring objects outside Play Mode.</summary>
        [Test]
        public void RuntimeHostCreationRejectsEditModeWithoutMutation()
        {
            Assert.That(Application.isPlaying, Is.False);
            int before = Object.FindObjectsByType<Transform>().Length;
            Assert.Throws<InvalidOperationException>(() => ForgeBootstrap.CreateRuntimeHost("CTRL_GameForge_RejectedProbe"));
            Assert.That(Object.FindObjectsByType<Transform>().Length, Is.EqualTo(before));
        }
    }
}
