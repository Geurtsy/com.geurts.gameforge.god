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

    /// <summary>Combined installed, registered and catalogued owner state used by God&apos;s Editor presentation.</summary>
    public sealed class BrickEntry
    {
        public CatalogueEntry Catalogue;
        public PackageInfo Installed;
        public string Id => Catalogue?.id ?? Installed?.name ?? string.Empty;
        public string Name => Catalogue?.name ?? Installed?.displayName ?? Id;
        public string Description => Catalogue?.description ?? Installed?.description ?? string.Empty;
        public string Website => Catalogue?.website ?? "https://github.com/Geurtsy";
        public string AvailableVersion;
        public string TargetSource;
        public string TargetCommit;
        public string CheckedSource;
        public DateTime? LastChecked;
        public UPDATE_STATE UpdateState;
        public string CheckMessage = "Update availability has not been checked.";
        private string _searchName, _searchDescription, _searchText;
        private VersionComparison _versionComparison;

        /// <summary>Matches a query against the current name and description using the dashboard's case-insensitive search.</summary>
        internal bool MatchesCatalogueSearch(string query)
        {
            if (string.IsNullOrEmpty(query)) return true;
            string name = Name;
            string description = Description;
            if (_searchName != name || _searchDescription != description)
            {
                _searchText = name + " " + description;
                _searchName = name;
                _searchDescription = description;
            }
            return _searchText.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>The catalogue state, with actual installation taking precedence over release metadata.</summary>
        public PACKAGE_STATE PackageState => Installed != null ? PACKAGE_STATE.INSTALLED : Catalogue?.released == true ? PACKAGE_STATE.AVAILABLE : PACKAGE_STATE.PLANNED;
        /// <summary>Whether the brick has neither an installation nor a published catalogue release.</summary>
        public bool IsPlanned => PackageState == PACKAGE_STATE.PLANNED;
        public bool IsLocal => Installed != null && (Installed.source == PackageSource.Local || Installed.source == PackageSource.Embedded);
        public bool IsInstallable => Installed == null && Catalogue != null && Catalogue.released && !Catalogue.compatibilityOnly && BrickCatalogue.ValidSource(Catalogue) &&
            UpdateState == UPDATE_STATE.AVAILABLE && !string.IsNullOrEmpty(TargetSource);
        public bool CanUpdate => Installed?.source == PackageSource.Git && !string.IsNullOrEmpty(TargetSource) &&
            (UpdateState == UPDATE_STATE.AVAILABLE || UpdateState == UPDATE_STATE.VERSION_WARNING) && AvailableVersionComparison >= 0;

        /// <summary>Compares the available release with the installed version, or returns null for an invalid or missing version.</summary>
        internal int? AvailableVersionComparison
        {
            get
            {
                string installed = Installed?.version;
                string available = AvailableVersion;
                var comparison = _versionComparison;
                if (comparison == null || comparison.Installed != installed || comparison.Available != available)
                    _versionComparison = comparison = new VersionComparison(installed, available);
                return comparison.Order;
            }
        }

        /// <summary>Retains the result for the exact version strings used by the card and toolbar.</summary>
        private sealed class VersionComparison
        {
            internal readonly string Installed;
            internal readonly string Available;
            internal readonly int? Order;

            /// <summary>Reuses the package's semantic version rules for an observed pair of version strings.</summary>
            /// <param name="installed">The observed installed package version.</param>
            /// <param name="available">The observed available release version.</param>
            internal VersionComparison(string installed, string available)
            {
                Installed = installed;
                Available = available;
                if (SemanticVersion.TryParse(installed, out var current) && SemanticVersion.TryParse(available, out var next))
                    Order = next.CompareTo(current);
            }
        }
    }

    /// <summary>Combines actual Unity package state with data-only catalogue metadata.</summary>
    public static class BrickInventory
    {
        /// <summary>Includes installed Geurts packages even when they are absent from the catalogue.</summary>
        /// <param name="catalogue">Caller-supplied BrickCatalogue input selecting the catalogue for this operation.</param>
        /// <param name="installed">Caller-supplied IEnumerable&lt;PackageInfo&gt; input selecting the installed for this operation.</param>
        /// <returns>The List&lt;BrickEntry&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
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
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        /// <param name="installed">Caller-supplied IEnumerable&lt;PackageInfo&gt; input selecting the installed for this operation.</param>
        /// <returns>The string[] result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string[] Dependents(string id, IEnumerable<PackageInfo> installed) => installed
            .Where(package => package.name != id && package.dependencies?.Any(dependency => dependency.name == id) == true)
            .Select(package => package.displayName).ToArray();

        /// <summary>Orders a user-approved operation set by mandatory dependencies and rejects cycles.</summary>
        /// <param name="entries">Caller-supplied IEnumerable&lt;BrickEntry&gt; input selecting the entries for this operation.</param>
        /// <returns>The List&lt;BrickEntry&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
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
