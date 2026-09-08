// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Project-local developer preferences and remembered source folders; never included in player settings.</summary>
    [FilePath("UserSettings/GeurtsGameForgeDeveloperMode.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class DeveloperModeSettings : ScriptableSingleton<DeveloperModeSettings>
    {
        [Serializable] private sealed class LocalSource { public string id, path; }
        [Serializable] private sealed class Manifest { public string name, version; }
        [SerializeField, Tooltip("Whether this project's developer preference has been initialized.")]
        private bool _initialized;
        [SerializeField, Tooltip("Enables tools intended only for developers of Geurts Game Forge packages.")]
        private bool _enabled;
        [SerializeField, Tooltip("Source folders explicitly used for package development on this computer.")]
        private List<LocalSource> _sources = new List<LocalSource>();
        internal bool Enabled => _enabled;

        internal void Initialize(IEnumerable<PackageInfo> packages)
        {
            var local = packages.Where(item => item.name.StartsWith("com.geurts.gameforge.", StringComparison.Ordinal) &&
                (item.source == UnityEditor.PackageManager.PackageSource.Local || item.source == UnityEditor.PackageManager.PackageSource.Embedded)).ToArray();
            bool changed = false;
            foreach (var package in local)
                if (Directory.Exists(package.resolvedPath)) changed |= Remember(package.name, package.resolvedPath);
            if (!_initialized) { _enabled = local.Length > 0; _initialized = true; changed = true; }
            if (changed) Save(true);
        }

        internal void SetEnabled(bool enabled)
        {
            _initialized = true; _enabled = enabled;
            if (!enabled) SessionState.EraseString("GeurtsGod.DevelopmentCatalogue");
            Save(true);
        }

        internal string SourceFor(string id) => _sources.FirstOrDefault(item => item.id == id)?.path;

        internal bool Remember(string id, string path)
        {
            path = Path.GetFullPath(path);
            var source = _sources.FirstOrDefault(item => item.id == id);
            if (source?.path == path) return false;
            if (source == null) _sources.Add(new LocalSource { id = id, path = path }); else source.path = path;
            Save(true);
            return true;
        }

        internal static PackageJob LocalJob(BrickEntry entry, string folder)
        {
            string path = Path.GetFullPath(folder);
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Path.Combine(path, "package.json")));
            if (manifest?.name != entry.Id || !SemanticVersion.TryParse(manifest.version, out _))
                throw new InvalidDataException("Select the source folder containing package.json for " + entry.Id + " with a valid version.");
            return new PackageJob { id = entry.Id, name = entry.Name, source = "file:" + path.Replace('\\', '/'), version = manifest.version, localPath = path };
        }

        internal static bool CanUsePublished(BrickEntry entry) => entry.IsLocal && entry.Installed.source != UnityEditor.PackageManager.PackageSource.Embedded &&
            entry.Catalogue?.released == true && entry.Catalogue.developmentOnly == false && entry.UpdateState == UPDATE_STATE.LOCAL_DEVELOPMENT &&
            !string.IsNullOrEmpty(entry.TargetSource) && !string.IsNullOrEmpty(entry.AvailableVersion);
    }
}
