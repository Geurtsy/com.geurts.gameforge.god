// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using QFSW.QC;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Build Forge Untitled Scene behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class BuildForgeUntitledSceneTests
    {
        /// <summary>Builds both scenes and reruns while a fresh 2D scene stays untitled and clean.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest, Category("BuildForgeIntegration")]
        public IEnumerator FreshUntitledSceneRemainsOpenAndUnsaved() => BuildWithUntitledScene(false, EditorBehaviorMode.Mode2D);

        /// <summary>Preserves authored objects and unsaved edits in an untitled scene during setup and reruns.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest, Category("BuildForgeIntegration")]
        public IEnumerator EditedUntitledSceneRetainsItsContentsAndDirtyState() => BuildWithUntitledScene(true, EditorBehaviorMode.Mode2D);

        /// <summary>Uses the 3D development template while leaving the untitled scene untouched.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest, Category("BuildForgeIntegration")]
        public IEnumerator UntitledSceneSupportsThreeDimensionalProjects() => BuildWithUntitledScene(false, EditorBehaviorMode.Mode3D);

        /// <summary>Repairs only the profile that needs new scene entries and preserves pending edits in a correct profile.</summary>
        /// <returns>The isolated Editor test routine for both profile states.</returns>
        [UnityTest, Category("BuildForgeIntegration")]
        public IEnumerator ReadyBuildProfileKeepsUnsavedChangesWhileAnotherIsRepaired()
        {
            if (!File.Exists(Path.Combine(Application.dataPath, "../BuildForgeValidation.marker")))
                Assert.Ignore("Run only in the isolated Build Forge validation project.");
            yield return EditorTestReadiness.WaitForIdle();

            const string testingFolder = "Assets/_Project/Testing";
            string folderName = "BuildProfileTest" + Guid.NewGuid().ToString("N");
            string folderPath = testingFolder + "/" + folderName;
            string readyPath = folderPath + "/DATA_BuildProfileReady.asset";
            string repairPath = folderPath + "/DATA_BuildProfileRepair.asset";
            Assert.That(AssetDatabase.CreateFolder(testingFolder, folderName), Is.Not.Empty);
            try
            {
                var ready = ScriptableObject.CreateInstance<BuildProfile>();
                AssetDatabase.CreateAsset(ready, readyPath);
                ready.overrideGlobalScenes = true;
                ready.scenes = BuildForgeSetup.WithRequiredScenes(Array.Empty<EditorBuildSettingsScene>());
                EditorUtility.SetDirty(ready);
                AssetDatabase.SaveAssetIfDirty(ready);
                byte[] readyBytes = File.ReadAllBytes(readyPath);

                var repair = ScriptableObject.CreateInstance<BuildProfile>();
                AssetDatabase.CreateAsset(repair, repairPath);
                repair.overrideGlobalScenes = true;
                repair.scenes = Array.Empty<EditorBuildSettingsScene>();
                EditorUtility.SetDirty(repair);
                AssetDatabase.SaveAssetIfDirty(repair);
                byte[] repairBytes = File.ReadAllBytes(repairPath);

                yield return EditorTestReadiness.WaitForIdle();
                Assert.That(BuildForgeSetup.HasRequiredScenes(ready.scenes), Is.True);
                Assert.That(BuildForgeSetup.HasRequiredScenes(repair.scenes), Is.False);
                Assert.That(BuildForgeSetup.HasRequiredScenes(EditorBuildSettings.globalScenes), Is.True);
                string[] pendingDefines = { "PENDING_FORGE_TEST_DEFINE" };
                ready.scriptingDefines = pendingDefines;
                EditorUtility.SetDirty(ready);
                Assert.That(EditorUtility.IsDirty(ready), Is.True);

                var setup = BuildForgeSetup.SetupScenesAsync();
                Assert.That(setup.IsCompleted, Is.True);
                Assert.That(setup.IsFaulted, Is.False, setup.Exception?.ToString());
                Assert.That(EditorUtility.IsDirty(ready), Is.True, "Setup must preserve the unrelated unsaved profile edit.");
                Assert.That(ready.scriptingDefines, Is.EqualTo(pendingDefines));
                Assert.That(File.ReadAllBytes(readyPath), Is.EqualTo(readyBytes));
                Assert.That(BuildForgeSetup.HasRequiredScenes(repair.scenes), Is.True);
                Assert.That(File.ReadAllBytes(repairPath), Is.Not.EqualTo(repairBytes), "Setup should persist the repaired scene list.");
                Assert.That(setup.Result, Does.Contain("The global scene list was already correct."));
                Assert.That(setup.Result, Does.Contain("Scene lists changed in 1 of 2 overriding Build Profiles."));
                Assert.That(BuildForgeSetup.ScenesComplete(out string detail), Is.True, detail);
            }
            finally { AssetDatabase.DeleteAsset(folderPath); }
        }

        /// <summary>Exercises explicit Build Forge setup beside a controlled untitled scene, then restores the fixture.</summary>
        /// <param name="dirty">Whether to author and retain an unsaved scene edit.</param>
        /// <param name="mode">Unity's default behavior mode for the new development scene.</param>
        /// <returns>The Editor test routine, including the checks after each setup pass.</returns>
        private static IEnumerator BuildWithUntitledScene(bool dirty, EditorBehaviorMode mode)
        {
            if (!File.Exists(Path.Combine(Application.dataPath, "../BuildForgeValidation.marker")))
                Assert.Ignore("Run only in the isolated Build Forge validation project.");
            yield return EditorTestReadiness.WaitForIdle();
            var previousSetup = EditorSceneManager.GetSceneManagerSetup();
            var previousMode = EditorSettings.defaultBehaviorMode;
            var previousStart = EditorSceneManager.playModeStartScene;
            var previousBuildScenes = EditorBuildSettings.globalScenes;
            var previousSelection = Selection.objects;
            var profiles = AssetDatabase.FindAssets("t:BuildProfile", new[] { "Assets" })
                .Select(id => AssetDatabase.LoadAssetAtPath<BuildProfile>(AssetDatabase.GUIDToAssetPath(id)))
                .Where(profile => profile && profile.overrideGlobalScenes)
                .Select(profile => (profile, scenes: profile.scenes)).ToArray();
            string fixture = "Assets/_Project/Testing/UntitledSceneTest" + Guid.NewGuid().ToString("N");
            string bootOriginal = fixture + "/OriginalBoot.unity";
            string developmentOriginal = fixture + "/OriginalDevelopment.unity";
            bool bootMoved = false, developmentMoved = false;
            Assert.That(AssetDatabase.IsValidFolder("Assets/_Project/Testing"), Is.True, "Run BuildForgeValidation.Setup first.");
            AssetDatabase.CreateFolder("Assets/_Project/Testing", Path.GetFileName(fixture));
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Assert.That(AssetDatabase.MoveAsset(BuildForgeSetup.BootScenePath, bootOriginal), Is.Empty);
                bootMoved = true;
                Assert.That(AssetDatabase.MoveAsset(BuildForgeSetup.DevelopmentScenePath, developmentOriginal), Is.Empty);
                developmentMoved = true;
                EditorSettings.defaultBehaviorMode = mode;
                var original = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                if (dirty)
                {
                    var authored = new GameObject("Unsaved user work");
                    authored.transform.position = new Vector3(7, 8, 9);
                    EditorSceneManager.MarkSceneDirty(original);
                }
                var roots = original.GetRootGameObjects();
                var rootIds = roots.Select(item => item.GetEntityId()).ToArray();
                var positions = roots.Select(item => item.transform.position).ToArray();
                var rootStates = roots.Select(item => EditorJsonUtility.ToJson(item)).ToArray();
                // Selecting an uninspected camera makes URP's inspector add camera data during import.
                // Use a stable selection so the fixture measures mutations from Build Forge itself.
                UnityEngine.Object selected = dirty ? roots.Last() : AssetDatabase.LoadAssetAtPath<SceneAsset>(bootOriginal);
                Selection.activeObject = selected;
                Assert.That(original.path, Is.Empty);
                Assert.That(original.isDirty, Is.EqualTo(dirty));
                yield return EditorTestReadiness.WaitForIdle();
                // God creates only its documented bootstrap folders during the explicit scene step.
                Assert.That(File.Exists(BuildForgeSetup.BootScenePath), Is.False, "The folder step must not create scenes.");
                Assert.That(File.Exists(BuildForgeSetup.DevelopmentScenePath), Is.False, "The folder step must not create scenes.");

                Assert.That(BuildForgeSetup.ScenesComplete(out _), Is.False);
                byte[] bootBytes = null, developmentBytes = null;
                for (int pass = 0; pass < 2; pass++)
                {
                    yield return EditorTestReadiness.WaitForIdle();
                    Task<string> setup = pass == 0 ? BuildForgeSetup.SetupScenesAsync() : BuildForgeSetup.BuildAsync();
                    double deadline = EditorApplication.timeSinceStartup + 60;
                    while (!setup.IsCompleted && EditorApplication.timeSinceStartup < deadline) yield return null;
                    Assert.That(setup.IsCompleted, Is.True, "Build Forge did not finish.");
                    Assert.That(setup.IsFaulted, Is.False, setup.Exception?.ToString());
                    Assert.That(setup.IsCanceled, Is.False);
                    Assert.That(setup.Result, Does.Contain(pass == 0 ? "Created 2 scenes" : "Created 0 scenes"));
                    Assert.That(BuildForgeSetup.Busy, Is.False);
                    var beforeStatusBoot = File.ReadAllBytes(BuildForgeSetup.BootScenePath);
                    var beforeStatusDevelopment = File.ReadAllBytes(BuildForgeSetup.DevelopmentScenePath);
                    Assert.That(BuildForgeSetup.ScenesComplete(out string sceneDetail), Is.True, sceneDetail);
                    Assert.That(File.ReadAllBytes(BuildForgeSetup.BootScenePath), Is.EqualTo(beforeStatusBoot), "Completion checks must not write scenes.");
                    Assert.That(File.ReadAllBytes(BuildForgeSetup.DevelopmentScenePath), Is.EqualTo(beforeStatusDevelopment));
                    Assert.That(original.isLoaded, Is.True);
                    Assert.That(original.path, Is.Empty, "The user's scene must never be saved by setup.");
                    Assert.That(original.isDirty, Is.EqualTo(dirty));
                    Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(original));
                    Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
                    Assert.That(original.GetRootGameObjects().Select(item => item.GetEntityId()), Is.EqualTo(rootIds));
                    Assert.That(roots.Select(item => item.transform.position), Is.EqualTo(positions));
                    Assert.That(roots.Select(item => EditorJsonUtility.ToJson(item)), Is.EqualTo(rootStates));
                    Assert.That(Selection.activeObject, Is.EqualTo(selected));
                    if (pass == 0)
                    {
                        bootBytes = File.ReadAllBytes(BuildForgeSetup.BootScenePath);
                        developmentBytes = File.ReadAllBytes(BuildForgeSetup.DevelopmentScenePath);
                    }
                    else
                    {
                        Assert.That(File.ReadAllBytes(BuildForgeSetup.BootScenePath), Is.EqualTo(bootBytes));
                        Assert.That(File.ReadAllBytes(BuildForgeSetup.DevelopmentScenePath), Is.EqualTo(developmentBytes));
                    }
                }
                var boot = EditorSceneManager.OpenScene(BuildForgeSetup.BootScenePath, OpenSceneMode.Additive);
                Assert.That(DeveloperConsoleSetup.Components<ForgeBootstrap>(boot).Length, Is.EqualTo(1));
                Assert.That(DeveloperConsoleSetup.Components<QuantumConsole>(boot).Length, Is.Zero, "Bootstrap does not implant an optional console.");
                Assert.That(DeveloperConsoleSetup.Components<DeveloperConsoleBridge>(boot).Length, Is.Zero);
                var development = EditorSceneManager.OpenScene(BuildForgeSetup.DevelopmentScenePath, OpenSceneMode.Additive);
                Assert.That(DeveloperConsoleSetup.Components<Camera>(development).Single().orthographic, Is.EqualTo(mode == EditorBehaviorMode.Mode2D));
                Assert.That(DeveloperConsoleSetup.Components<Light>(development).Length, Is.EqualTo(mode == EditorBehaviorMode.Mode2D ? 0 : 1));
                var requiredPaths = new[] { BuildForgeSetup.BootScenePath, BuildForgeSetup.DevelopmentScenePath };
                Assert.That(EditorBuildSettings.globalScenes.Take(2).Select(scene => scene.path), Is.EqualTo(requiredPaths));
                Assert.That(EditorBuildSettings.globalScenes.Take(2).All(scene => scene.enabled), Is.True);
                foreach (var item in profiles)
                {
                    Assert.That(item.profile.scenes.Take(2).Select(scene => scene.path), Is.EqualTo(requiredPaths));
                    Assert.That(item.profile.scenes.Take(2).All(scene => scene.enabled), Is.True);
                }
            }
            finally
            {
                // Only the marked private fixture's generated scenes are discarded; original assets are restored.
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (bootMoved)
                {
                    AssetDatabase.DeleteAsset(BuildForgeSetup.BootScenePath);
                    Assert.That(AssetDatabase.MoveAsset(bootOriginal, BuildForgeSetup.BootScenePath), Is.Empty);
                }
                if (developmentMoved)
                {
                    AssetDatabase.DeleteAsset(BuildForgeSetup.DevelopmentScenePath);
                    Assert.That(AssetDatabase.MoveAsset(developmentOriginal, BuildForgeSetup.DevelopmentScenePath), Is.Empty);
                }
                AssetDatabase.DeleteAsset(fixture);
                EditorBuildSettings.globalScenes = previousBuildScenes;
                foreach (var item in profiles)
                {
                    item.profile.scenes = item.scenes;
                    EditorUtility.SetDirty(item.profile);
                    AssetDatabase.SaveAssetIfDirty(item.profile);
                }
                EditorSettings.defaultBehaviorMode = previousMode;
                EditorSceneManager.playModeStartScene = previousStart;
                if (previousSetup.Length > 0 && previousSetup.All(scene => !string.IsNullOrEmpty(scene.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                Selection.objects = previousSelection;
            }
        }
    }
}
