// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Geurts.GameForge.God.Editor
{
    [Serializable]
    internal sealed class AssetDependency
    {
        public string name, assemblyName;
        public long productId;
        public bool Required => productId == 89041 || productId == 211046;

        internal static AssetDependency Create(string name, string product, string assembly)
        {
            string value = (product ?? "").Trim();
            if (Uri.TryCreate(value, UriKind.Absolute, out var url))
            {
                if (url.Scheme != "https" || (url.Host != "assetstore.unity.com" && url.Host != "marketplace.unity.com"))
                    throw new ArgumentException("Use a Unity Asset Store product link or its numeric product ID.");
                value = Regex.Match(url.AbsolutePath.TrimEnd('/'), @"(?:-|/)(\d+)$").Groups[1].Value;
            }
            if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 120)
                throw new ArgumentException("Enter a dependency name (up to 120 characters).");
            if (!long.TryParse(value, out long id) || id <= 0 || id > int.MaxValue)
                throw new ArgumentException("Enter a valid Asset Store product ID or product link.");
            assembly = (assembly ?? "").Trim();
            if (assembly.Length > 160 || (assembly.Length > 0 && !Regex.IsMatch(assembly, @"^[A-Za-z0-9_.-]+$")))
                throw new ArgumentException("Use an assembly name without a path or .dll extension, or leave it blank.");
            if (assembly.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) assembly = assembly.Substring(0, assembly.Length - 4);
            return new AssetDependency { name = name.Trim(), productId = id, assemblyName = assembly };
        }
    }

    [Serializable]
    internal sealed class GodDependencySettings : IValidatedBrickSettings
    {
        public List<AssetDependency> dependencies = new List<AssetDependency>();
        public bool autoUpdateOnOpen;
        public string automaticUpdateTargetConsent;
        public bool autoRefreshCatalogueOnOpen;
        public bool applyEditorLayoutOnOpen = true;
        /// <summary>Checks saved dependency rows without acquiring libraries or changing project settings.</summary>
        /// <returns>An invalid row reason, or null for supported dependency metadata.</returns>
        public string ValidateSettings()
        {
            if (dependencies == null) return "God's dependency collection cannot be null.";
            foreach (var row in dependencies)
            {
                if (row == null) return "God's dependency list contains an empty entry.";
                try { AssetDependency.Create(row.name, row.productId.ToString(), row.assemblyName); }
                catch (ArgumentException error) { return error.Message; }
            }
            return null;
        }
    }

    /// <summary>Extensible project-owned tracking; removing a row never removes licensed assets.</summary>
    internal sealed class DependencyList
    {
        private readonly BrickSettingsStore _store;
        internal DependencyList(BrickSettingsStore store) { _store = store; }
        internal static DependencyList ForProject() => new DependencyList(new BrickSettingsStore(Path.Combine(CatalogueService.ProjectRoot, "ProjectSettings/GeurtsGameForge")));
        internal bool AutoUpdateOnOpen
        {
            get { var settings = Load(); return settings.autoUpdateOnOpen && settings.automaticUpdateTargetConsent == "commandments_schema_3"; }
            set { var settings = Load(); settings.autoUpdateOnOpen = value; settings.automaticUpdateTargetConsent = value ? "commandments_schema_3" : null; _store.Save(BrickHost.GodId, settings); }
        }
        internal bool AutoRefreshCatalogueOnOpen
        {
            get => Load().autoRefreshCatalogueOnOpen;
            set { var settings = Load(); settings.autoRefreshCatalogueOnOpen = value; _store.Save(BrickHost.GodId, settings); }
        }
        internal bool ApplyEditorLayoutOnOpen
        {
            get => Load().applyEditorLayoutOnOpen;
            set { var settings = Load(); settings.applyEditorLayoutOnOpen = value; _store.Save(BrickHost.GodId, settings); }
        }
        private GodDependencySettings Load()
        {
            var settings = _store.Load<GodDependencySettings>(BrickHost.GodId);
            if (settings.dependencies == null) throw new InvalidDataException("God's saved dependency list is malformed. Inspect the God settings file.");
            return settings;
        }
        internal AssetDependency[] Read()
        {
            var builtIns = new[] {
                AssetDependency.Create("Odin Inspector", "89041", "Sirenix.OdinInspector.Editor"),
                AssetDependency.Create("Quantum Console", "211046", "QFSW.QC") };
            var custom = Load().dependencies;
            if (custom.Any(item => item == null)) throw new InvalidDataException("God's dependency list contains an empty entry.");
            try
            {
                return builtIns.Concat(custom.Select(item => AssetDependency.Create(item.name, item.productId.ToString(), item.assemblyName)))
                    .GroupBy(item => item.productId).Select(group => group.First()).ToArray();
            }
            catch (ArgumentException error) { throw new InvalidDataException("God's saved dependency list contains an invalid entry. " + error.Message, error); }
        }
        internal void Add(AssetDependency dependency)
        {
            dependency = AssetDependency.Create(dependency.name, dependency.productId.ToString(), dependency.assemblyName);
            if (Read().Any(item => item.productId == dependency.productId)) throw new ArgumentException("This dependency is already tracked.");
            var settings = Load(); settings.dependencies.Add(dependency); _store.Save(BrickHost.GodId, settings);
        }
        internal void Remove(long productId)
        {
            if (productId == 89041 || productId == 211046) throw new InvalidOperationException("God's required tools remain in the list.");
            var settings = Load(); settings.dependencies.RemoveAll(item => item.productId == productId); _store.Save(BrickHost.GodId, settings);
        }
    }

    internal enum ASSET_OWNERSHIP { NOT_CHECKED, CHECKING, PURCHASED, NOT_IN_MY_ASSETS, SIGN_IN_REQUIRED, UNAVAILABLE }

    internal sealed class DependencyStatus
    {
        internal bool Installed, ImportedAssets;
        internal string InstalledVersion, DownloadedVersion, Message;
        internal ASSET_OWNERSHIP Ownership;
        internal bool Downloaded;
        internal string Installation => Installed ? "Installed" : ImportedAssets ? "Partially imported Â· assembly missing" : "Not installed";
        internal string PurchaseLabel => Ownership == ASSET_OWNERSHIP.PURCHASED ? "Purchased Â· in My Assets" :
            Ownership == ASSET_OWNERSHIP.NOT_IN_MY_ASSETS ? "Not found in My Assets" :
            Ownership == ASSET_OWNERSHIP.SIGN_IN_REQUIRED ? "Sign in to Unity to check ownership" :
            Ownership == ASSET_OWNERSHIP.CHECKING ? "Checking My Assetsâ€¦" :
            Ownership == ASSET_OWNERSHIP.UNAVAILABLE ? "Ownership check unavailable" : "Ownership not checked";
        internal bool CanImport => Downloaded && Ownership == ASSET_OWNERSHIP.PURCHASED;
    }
}
