// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using UnityEditor;
using UnityEditor.PackageManager;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Coordinates Edit Mode, Play Mode and script reload without requesting the online catalogue at startup.</summary>
    [InitializeOnLoad]
    internal static class BrickEditorLifecycle
    {
        /// <summary>Registers Editor initialization and shuts the brick host down at Unity lifecycle boundaries.</summary>
        static BrickEditorLifecycle()
        {
            EditorApplication.delayCall += InitializeEditor;
            AssemblyReloadEvents.beforeAssemblyReload += BrickHost.Shutdown;
            EditorApplication.quitting += BrickHost.Shutdown;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode) BrickHost.Shutdown();
                if (state == PlayModeStateChange.EnteredEditMode) InitializeEditor();
            };
            Events.registeredPackages += _ => { if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += InitializeEditor; };
        }
        /// <summary>Starts the brick host when the Editor is outside a Play Mode transition.</summary>
        private static void InitializeEditor() { if (!EditorApplication.isPlayingOrWillChangePlaymode) BrickHost.Initialize(); }
    }
}
