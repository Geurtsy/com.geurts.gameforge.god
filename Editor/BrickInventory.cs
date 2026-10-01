// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.PackageManager;

namespace Geurts.GameForge.God.Editor
{
    public enum UPDATE_STATE { UNKNOWN, CHECKING, UP_TO_DATE, AVAILABLE, LOCAL_DEVELOPMENT, FAILED, VERSION_WARNING, INSTALLED_NEWER }
    /// <summary>Whether a brick is planned, published, or installed in this Unity project.</summary>
    public enum PACKAGE_STATE { PLANNED, AVAILABLE, INSTALLED }

    public sealed class BrickEntry
    {
        public CatalogueEntry Catalogue;
        public PackageInfo Installed;
        public string Id => Catalogue?.id ?? Installed.name;
        public string Name => Catalogue?.name ?? Installed.displayName;
        public string Description => Catalogue?.description ?? Installed.description;
        public string Website => Catalogue?.website ?? "https://github.com/Geurtsy";
        public string AvailableVersion;
        public string TargetSource;
        public string TargetCommit;
        public string CheckedSource;
        public DateTime? LastChecked;
        public UPDATE_STATE UpdateState;
        public string CheckMessage = "Update availability has not been checked.";
        /// <summary>The catalogue state, with actual installation taking precedence over release metadata.</summary>
        public PACKAGE_STATE PackageState => Installed != null ? PACKAGE_STATE.INSTALLED : Catalogue?.released == true ? PACKAGE_STATE.AVAILABLE : PACKAGE_STATE.PLANNED;
        /// <summary>Whether the brick has neither an installation nor a published catalogue release.</summary>
        public bool IsPlanned => PackageState == PACKAGE_STATE.PLANNED;
        public bool IsLocal => Installed != null && (Installed.source == PackageSource.Local || Installed.source == PackageSource.Embedded);
        public bool IsInstallable => Installed == null && Catalogue != null && Catalogue.released && !Catalogue.compatibilityOnly && BrickCatalogue.ValidSource(Catalogue) &&
            UpdateState == UPDATE_STATE.AVAILABLE && !string.IsNullOrEmpty(TargetSource);
        public bool CanUpdate => Installed?.source == PackageSource.Git && !string.IsNullOrEmpty(TargetSource) &&
            SemanticVersion.TryParse(Installed.version, out var current) && SemanticVersion.TryParse(AvailableVersion, out var next) && next.CompareTo(current) >= 0 &&
            (UpdateState == UPDATE_STATE.AVAILABLE || UpdateState == UPDATE_STATE.VERSION_WARNING);
    }

    /// <summary>Combines actual Unity package state with data-only catalogue metadata.</summary>
    public static class BrickInventory
    {
        /// <summary>Includes installed Geurts packages even when they are absent from the catalogue.</summary>
        public static List<BrickEntry> Merge(BrickCatalogue catalogue, IEnumerable<PackageInfo> installed)
        {
            var entries = catalogue.bricks.ToDictionary(item => item.id, item => new BrickEntry { Catalogue = item });
            foreach (var package in installed.Where(item => item.name.StartsWith("com.geurts.gameforge.", StringComparison.Ordinal)))
            {
                if (!entries.TryGetValue(package.name, out var entry)) entries.Add(package.name, entry = new BrickEntry());
                entry.Installed = package;
                if (entry.IsLocal) { entry.UpdateState = UPDATE_STATE.LOCAL_DEVELOPMENT; entry.CheckMessage = "Unsupported local installation. Preserve and publish its changes to Git, then install the verified Git release with Unity Package Manager."; }
            }
            return entries.Values.OrderBy(item => item.Id == BrickHost.GodId ? 0 : 1).ThenBy(item => item.Name).ToList();
        }

        /// <summary>Reports every installed direct dependent, including non-Geurts packages.</summary>
        public static string[] Dependents(string id, IEnumerable<PackageInfo> installed) => installed
            .Where(package => package.name != id && package.dependencies.Any(dependency => dependency.name == id))
            .Select(package => package.displayName).ToArray();

        /// <summary>Orders a user-approved operation set by mandatory dependencies and rejects cycles.</summary>
        public static List<BrickEntry> Order(IEnumerable<BrickEntry> entries)
        {
            var remaining = entries.ToDictionary(item => item.Id);
            var ordered = new List<BrickEntry>();
            while (remaining.Count > 0)
            {
                var next = remaining.Values.FirstOrDefault(item => !(item.Catalogue?.dependencies ?? Array.Empty<CatalogueDependency>()).Any(dependency => remaining.ContainsKey(dependency.id)));
                if (next == null) throw new InvalidOperationException("Catalogue dependencies contain a cycle. Correct the catalogue before installing this group.");
                ordered.Add(next); remaining.Remove(next.Id);
            }
            return ordered;
        }
    }
}
