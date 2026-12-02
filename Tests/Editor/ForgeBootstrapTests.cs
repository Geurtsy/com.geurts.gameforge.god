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
    /// <summary>Exercises Forge Bootstrap behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class ForgeBootstrapTests
    {
        /// <summary>Exercises God's generated bootstrap independently of the optional scene-startup provider twice without domain reload, including an already loaded target.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest, Category("BuildForgeIntegration")]
        public IEnumerator BootstrapLoadsInitialSceneOnceAndRetainsServicesAcrossRepeatedPlay()
            => VerifyBootstrap(EnterPlayModeOptions.DisableDomainReload);

        /// <summary>Existing scene objects reconnect their service and input listeners when neither domain nor scene reload runs.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest, Category("BuildForgeIntegration")]
        public IEnumerator BootstrapRetainsServicesWhenBothReloadsAreDisabled()
            => VerifyBootstrap(EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload);

        /// <summary>Checks retained bootstrap behavior in the generated fixture across the selected Play Mode transition.</summary>
        /// <param name="options">The domain and scene reload options to use.</param>
        /// <returns>The sequence of Editor and Play Mode steps for the integration test.</returns>
        private IEnumerator VerifyBootstrap(EnterPlayModeOptions options)
        {
            if (!File.Exists(Path.Combine(Application.dataPath, "../BuildForgeValidation.marker")) || !File.Exists(BuildForgeSetup.BootScenePath))
                Assert.Ignore("Run BuildForgeValidation.Setup in an isolated project first. This integration test uses its real generated bootstrap scenes.");
            var preview = EditorSceneManager.OpenPreviewScene(BuildForgeSetup.BootScenePath);
            string expectedInitial;
            try { expectedInitial = preview.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ForgeBootstrap>(true)).Single().InitialScenePath; }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            BrickHost.Initialize();
            const string startupOwner = "com.geurts.gameforge.sceneloading";
            bool startupInstalled = BrickHost.Current.Find(startupOwner) != null;
            bool startupEnabled = startupInstalled && BrickHost.Current.Settings.Read(startupOwner).enabled;
            if (startupInstalled) BrickHost.Current.SetEnabled(startupOwner, false);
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
                    yield return new EnterPlayMode(expectDomainReload: false);
                    double deadline = Time.realtimeSinceStartupAsDouble + 15;
                    while (SceneManager.GetActiveScene().path != expectedInitial && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                    Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(expectedInitial));
                    var boot = SceneManager.GetSceneByPath(BuildForgeSetup.BootScenePath);
                    Assert.That(boot.isLoaded, Is.True);
                    Assert.That(Object.FindObjectsByType<ForgeBootstrap>().Length, Is.EqualTo(1));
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
                    var second = new GameObject("Already loaded scene check"); second.SetActive(false);
                    var duplicate = second.AddComponent<ForgeBootstrap>(); var configuration = new SerializedObject(duplicate);
                    configuration.FindProperty("_initialScenePath").stringValue = expectedInitial; configuration.ApplyModifiedPropertiesWithoutUndo();
                    SceneManager.MoveGameObjectToScene(second, boot); second.SetActive(true);
                    yield return null;
                    yield return null;
                    Assert.That(Enumerable.Range(0, SceneManager.sceneCount).Count(index => SceneManager.GetSceneAt(index).path == expectedInitial), Is.EqualTo(1));
                    Object.Destroy(second);
                    yield return new ExitPlayMode();
                }
            }
            finally
            {
                if (startupInstalled && BrickHost.Current != null) BrickHost.Current.SetEnabled(startupOwner, startupEnabled);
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
