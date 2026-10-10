// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Includes retained project defaults in a player without referencing Editor assemblies at runtime.</summary>
    public sealed class BrickBuildSettings : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;
        private const string AssetPath = "Assets/_Generated/GeurtsGameForge/Resources/GeurtsBrickDefaults.json";

        /// <summary>Writes only God's generated resource immediately before the build.</summary>
        /// <param name="report">Caller-supplied BuildReport input selecting the report for this operation.</param>
        public void OnPreprocessBuild(BuildReport report)
        {
            WriteDefaults();
        }

        /// <summary>Exports settings for installed bricks only. Removed packages cannot reappear as player defaults.</summary>
        public static void WriteDefaults()
        {
            var store = new BrickSettingsStore(Path.Combine(CatalogueService.ProjectRoot, "ProjectSettings/GeurtsGameForge"));
            if (BrickHost.Current == null) throw new InvalidOperationException("God's registered owner validation is unavailable. Resolve its Editor lifecycle before exporting module defaults.");
            store.RegisterValidation(BrickHost.GodId, BrickSettingsStore.ValidateJson<GodDependencySettings>);
            foreach (var registration in BrickHost.Current.Registrations)
                if (registration.Brick is IBrickSettingsValidation validation) store.RegisterValidation(registration.Brick.Id, validation.ValidateSettingsJson);
            var bundle = new BrickSettingsBundle { bricks = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages()
                .Where(package => BrickSettingsStore.ValidId(package.name)).Select(package => store.Read(package.name)).ToArray() };
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            File.WriteAllText(AssetPath, JsonUtility.ToJson(bundle, true));
            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceSynchronousImport);
        }

        /// <summary>Removes the generated build resource after the player has consumed it.</summary>
        /// <param name="report">Caller-supplied BuildReport input selecting the report for this operation.</param>
        public void OnPostprocessBuild(BuildReport report) { AssetDatabase.DeleteAsset(AssetPath); }
    }
}
