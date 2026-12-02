// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Reflection;
using UnityEditor;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Loads the supplied Unity layout through Unity's guarded layout loader.</summary>
    internal static class ForgeEditorLayout
    {
        internal const string AssetPath = "Packages/com.geurts.gameforge.god/Editor/Layouts/GeurtsGameForgeLayout.wlt";
        internal static MethodInfo Loader => typeof(EditorWindow).Assembly.GetType("UnityEditor.WindowLayout")?
            .GetMethod("TryLoadWindowLayout", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                null, new[] { typeof(string), typeof(bool), typeof(bool), typeof(bool), typeof(bool) }, null);

        /// <summary>Loads and applies the Editor layout shipped inside the installed package.</summary>
        internal static void Apply()
        {
            // Resolve the package asset, never a developer's Desktop or a consumer's source checkout.
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AssetPath);
            string path = package == null ? null : Path.Combine(package.resolvedPath, "Editor/Layouts/GeurtsGameForgeLayout.wlt");
            if (path == null || !File.Exists(path)) throw new FileNotFoundException("The packaged Forge layout is missing. Reinstall Game Forge God.");
            var loader = Loader;
            if (loader == null) throw new NotSupportedException("This Unity version does not provide the supported layout loader.");
            // Keep the user's main host window/monitor position. Unity checks whether windows may close.
            if (!(bool)loader.Invoke(null, new object[] { path, false, false, true, true }))
                throw new InvalidOperationException("Unity could not apply the Forge layout. Keep your current layout and try again when the Editor is idle.");
        }
    }
}
