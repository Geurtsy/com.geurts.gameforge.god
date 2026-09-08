// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using QFSW.QC;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Explicitly instantiates the installed commercial prefab; no vendor assets are bundled with God.</summary>
    public static class DeveloperConsoleSetup
    {
        /// <summary>Adds a developer-only Quantum Console and EventSystem to the open scene with Undo support.</summary>
        [MenuItem("Tools/Geurts Game Forge/Add Developer Console to Scene")]
        public static void AddToScene()
        {
            if (!Resources.Load<TMPro.TMP_Settings>("TMP Settings"))
                throw new InvalidOperationException("Import TextMesh Pro Essential Resources first: Window > TextMeshPro > Import TMP Essential Resources. No scene objects were added.");
            if (UnityEngine.Object.FindAnyObjectByType<QuantumConsole>(FindObjectsInactive.Include))
                throw new InvalidOperationException("A Quantum Console already exists in the open scene. Configure that instance instead of adding a duplicate.");
            bool srp = GraphicsSettings.currentRenderPipeline != null;
            string expected = srp ? "Quantum Console (SRP).prefab" : "Quantum Console.prefab";
            string path = AssetDatabase.FindAssets("Quantum Console t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(item => item.EndsWith("/" + expected, StringComparison.Ordinal));
            if (path == null) throw new InvalidOperationException("Import Quantum Console's " + expected + " prefab through your licensed distribution first.");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            Undo.RegisterCreatedObjectUndo(instance, "Add Geurts developer console");
            var console = instance.GetComponentInChildren<QuantumConsole>(true);
            var serialized = new SerializedObject(console);
            serialized.FindProperty("_supportedState").intValue = (int)SupportedState.Development;
            serialized.FindProperty("_interceptDebugLogger").boolValue = true;
            serialized.FindProperty("_interceptWhilstInactive").boolValue = true;
            serialized.ApplyModifiedProperties();
            var bridge = Undo.AddComponent<DeveloperConsoleBridge>(instance);
            bridge.Configure(console);
            EditorUtility.SetDirty(bridge);
            PrefabUtility.RecordPrefabInstancePropertyModifications(console);
            if (!UnityEngine.Object.FindAnyObjectByType<EventSystem>())
            {
                var events = new GameObject("Developer Console EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                Undo.RegisterCreatedObjectUndo(events, "Add developer console EventSystem");
            }
            Selection.activeGameObject = instance;
        }
    }
}
