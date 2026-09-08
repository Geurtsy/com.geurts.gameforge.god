// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Shared action policy for cards and bulk controls, with user decisions made before any mutation.</summary>
    public sealed class BrickManagerController
    {
        public CatalogueService Catalogue { get; } = new CatalogueService();
        public List<BrickEntry> Entries { get; private set; } = new List<BrickEntry>();
        public bool Checking { get; private set; }
        public string Message { get; private set; }
        public bool Busy => Checking || Catalogue.Busy || PackageOperations.instance.Busy || EditorApplication.isCompiling || EditorApplication.isUpdating;
        public event Action Changed;
        /// <summary>User confirmation provider; defaults to the real editor dialog.</summary>
        public Func<string, string, string, string, bool> Confirm { get; set; } = EditorUtility.DisplayDialog;

        /// <summary>Loads cached data and current registered Unity packages immediately.</summary>
        public BrickManagerController() { Catalogue.LoadLocal(); Catalogue.Changed += Rebuild; Rebuild(); }

        /// <summary>Refreshes installed state without discarding successful update checks for unchanged packages.</summary>
        public void Rebuild()
        {
            var old = Entries.ToDictionary(item => item.Id);
            Entries = BrickInventory.Merge(Catalogue.Catalogue, PackageInfo.GetAllRegisteredPackages());
            for (int index = 0; index < Entries.Count; index++)
            {
                var entry = Entries[index];
                if (!old.TryGetValue(entry.Id, out var previous) || previous.Installed?.packageId != entry.Installed?.packageId ||
                    previous.Installed?.version != entry.Installed?.version || previous.Installed?.git?.hash != entry.Installed?.git?.hash ||
                    previous.Catalogue?.source != entry.Catalogue?.source || previous.Catalogue?.version != entry.Catalogue?.version) continue;
                // Keep the object used by an in-flight check attached to its visible card.
                previous.Catalogue = entry.Catalogue; previous.Installed = entry.Installed;
                Entries[index] = previous;
            }
            Changed?.Invoke();
        }

        /// <summary>Refreshes catalogue data and checks every card on opening or explicit refresh.</summary>
        public async Task RefreshAndCheck()
        {
            if (Busy) return;
            await Catalogue.Refresh();
            await Check(Entries);
        }

        /// <summary>Serializes individual or bulk metadata checks, including God's source.</summary>
        public async Task Check(IEnumerable<BrickEntry> entries)
        {
            if (Busy) return;
            Checking = true;
            try
            {
                var selected = entries.Where(item => !item.IsPlanned).ToArray();
                foreach (var entry in selected.Where(item => !item.IsLocal))
                { entry.UpdateState = UPDATE_STATE.CHECKING; entry.CheckMessage = "Queued for an update check…"; }
                Changed?.Invoke();
                for (int index = 0; index < selected.Length; index++)
                {
                    Message = "Checking " + (index + 1) + " of " + selected.Length + ": " + selected[index].Name + "…";
                    await UpdateChecker.CheckConfigured(selected[index], () => Changed?.Invoke());
                }
                Message = "Update checks completed. Each card shows its result.";
            }
            finally { Checking = false; Changed?.Invoke(); }
        }

        /// <summary>Builds and confirms an install/update group, including missing mandatory catalogue dependencies.</summary>
        public void InstallOrUpdate(IEnumerable<BrickEntry> selected, bool updating)
        {
            if (Busy || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                var chosen = selected.Where(item => updating ? item.CanUpdate : item.IsInstallable).ToDictionary(item => item.Id);
                AddDependencies(chosen);
                var ordered = BrickInventory.Order(chosen.Values);
                if (ordered.Count == 0) { Message = "No actionable packages. Check for updates first."; Changed?.Invoke(); return; }
                string tools = ToolProblem();
                if (tools != null) { Message = tools; Changed?.Invoke(); return; }
                string warnings = string.Join("\n", ordered.Select(item => Compatibility(item)).Where(text => text.Length > 0));
                string details = string.Join("\n", ordered.Select(item => item.Name + ": " + (item.Installed?.version ?? "not installed") + " → " + (item.AvailableVersion ?? item.Catalogue.version)));
                bool confirmed = Confirm(updating ? "Update Geurts Game Forge packages" : "Install Geurts Game Forge packages",
                    details + "\n\n" + warnings + "\nUnity may download dependencies and reload scripts. Existing settings are retained.", warnings.Length > 0 ? "Continue" : updating ? "Update" : "Install", "Cancel");
                PackageOperations.instance.Begin(ordered.Select(item => new PackageJob { id = item.Id, name = item.Name, source = item.TargetSource ?? item.Catalogue.source, version = item.AvailableVersion ?? item.Catalogue.version, commit = item.TargetCommit }), confirmed);
            }
            catch (Exception error) { Message = error.Message; Changed?.Invoke(); }
        }

        private void AddDependencies(Dictionary<string, BrickEntry> selected)
        {
            for (int pass = 0; pass < Entries.Count; pass++)
            {
                bool added = false;
                foreach (var item in selected.Values.ToArray())
                    foreach (var dependency in item.Catalogue?.dependencies ?? Array.Empty<CatalogueDependency>())
                    {
                        if (selected.ContainsKey(dependency.id) || PackageInfo.GetAllRegisteredPackages().Any(package => package.name == dependency.id)) continue;
                        var candidate = Entries.FirstOrDefault(entry => entry.Id == dependency.id);
                        if (candidate?.IsInstallable != true) throw new InvalidOperationException("Required package " + dependency.id + " has no installable release in this catalogue. Install its real source through Unity Package Manager first.");
                        selected.Add(candidate.Id, candidate); added = true;
                    }
                if (!added) return;
            }
        }

        /// <summary>Requires confirmation naming both the package and its settings before removing either.</summary>
        public void Remove(BrickEntry entry)
        {
            if (Busy || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                PackageOperations.ValidateRemoval(entry.Id);
                bool confirmed = Confirm("Remove " + entry.Name,
                    "Remove " + entry.Name + " and permanently delete its own saved settings?\n\nReinstalling will use fresh defaults. Other project files and shared third-party tools are retained." + (entry.Id == BrickHost.GodId ? "\n\nThe Brick Manager will close when God is removed. Its removal result is recorded in Library/GeurtsGameForge/operations.json." : ""), "Remove package and settings", "Cancel");
                PackageOperations.instance.Begin(new[] { new PackageJob { id = entry.Id, name = entry.Name, remove = true } }, confirmed);
            }
            catch (Exception error) { Message = error.Message; Changed?.Invoke(); }
        }

        /// <summary>Stops or starts a registered brick without uninstalling it.</summary>
        public void Toggle(BrickEntry entry, bool enabled)
        {
            try { BrickHost.Current.SetEnabled(entry.Id, enabled); Message = entry.Name + (enabled ? " enabled." : " disabled; settings retained."); }
            catch (Exception error) { Message = error.Message; }
            Changed?.Invoke();
        }

        /// <summary>Returns a plain-language explanation for required tools that Unity cannot resolve from package.json.</summary>
        public static string ToolProblem()
        {
            bool odin = AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetName().Name == "Sirenix.OdinInspector.Editor");
            bool quantum = AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetName().Name == "QFSW.QC");
            return odin && quantum ? null : "Required tools are missing: " + (!odin ? "Odin Inspector. " : "") + (!quantum ? "Quantum Console. " : "") + "Import your licensed tools before installing or compiling Geurts packages. These commercial assets are installed separately.";
        }

        /// <summary>Explains version concerns without treating compatibility alone as an automatic block.</summary>
        public static string Compatibility(BrickEntry entry, bool includeUpdateWarning = true)
        {
            var warnings = new List<string>();
            if (includeUpdateWarning && entry.UpdateState == UPDATE_STATE.VERSION_WARNING) warnings.Add(entry.CheckMessage);
            string unity = Application.unityVersion;
            string majorMinor = string.Join(".", unity.Split('.').Take(2));
            if (Version.TryParse(majorMinor, out var current))
            {
                if (Version.TryParse(entry.Catalogue?.minimumUnity, out var minimum) && current < minimum) warnings.Add("Unity " + unity + " is below the declared minimum " + minimum + ". Compilation is not guaranteed.");
                if (Version.TryParse(entry.Catalogue?.maximumUnity, out var maximum) && current > maximum) warnings.Add("Unity " + unity + " is newer than the verified range ending at " + maximum + ".");
            }
            foreach (var dependency in entry.Catalogue?.dependencies ?? Array.Empty<CatalogueDependency>())
            {
                var installed = PackageInfo.GetAllRegisteredPackages().FirstOrDefault(item => item.name == dependency.id);
                if (installed != null && SemanticVersion.TryParse(installed.version, out var version) && SemanticVersion.TryParse(dependency.minimumVersion, out var required) && version.CompareTo(required) < 0)
                    warnings.Add(dependency.id + " requires at least " + dependency.minimumVersion + "; installed " + installed.version + ". Unity must resolve this dependency before compilation can succeed.");
            }
            return string.Join("\n", warnings);
        }
    }
}
