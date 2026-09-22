// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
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

namespace Geurts.GameForge.God.Tests
{
    public sealed class ForgeBootstrapTests
    {
        /// <summary>Exercises the generated bootstrap and real console twice without domain reload, including an already loaded target.</summary>
        [UnityTest, Category("BuildForgeIntegration")]
        public IEnumerator BootstrapLoadsInitialSceneOnceAndRetainsServicesAcrossRepeatedPlay()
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
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                for (int pass = 0; pass < 2; pass++)
                {
                    yield return new EnterPlayMode();
                    double deadline = Time.realtimeSinceStartupAsDouble + 15;
                    while (SceneManager.GetActiveScene().path != ForgeBootstrap.DefaultScenePath && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                    Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(ForgeBootstrap.DefaultScenePath));
                    var boot = SceneManager.GetSceneByPath(BuildForgeSetup.BootScenePath);
                    Assert.That(boot.isLoaded, Is.True);
                    Assert.That(Object.FindObjectsByType<ForgeBootstrap>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                    var consoles = Object.FindObjectsByType<QuantumConsole>(FindObjectsSortMode.None);
                    Assert.That(consoles.Length, Is.EqualTo(1));
                    Assert.That(consoles[0].gameObject.scene.name, Is.EqualTo("DontDestroyOnLoad"), "Console lifetime is now independent of the bootstrap scene.");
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
    }
}
