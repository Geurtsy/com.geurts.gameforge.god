// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using UnityEditor;
using UnityEditor.PackageManager;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Coordinates Edit Mode, Play Mode and script reload without requesting the online catalogue at startup.</summary>
    [InitializeOnLoad]
    internal static class BrickEditorLifecycle
    {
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
        private static void InitializeEditor() { if (!EditorApplication.isPlayingOrWillChangePlaymode) BrickHost.Initialize(); }
    }
}
