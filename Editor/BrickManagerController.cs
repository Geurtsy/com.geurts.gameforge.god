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
        public bool Busy => Checking || Catalogue.Busy || PackageOperations.instance.Busy || DocumentationBridge.BlocksPackageOperations || EditorApplication.isCompiling || EditorApplication.isUpdating;
        // Keep the visible explanation and the update controls on the same availability policy.
        internal string UpdateDisabledReason(BrickEntry entry) => UpdateBusyReason ?? UpdateDisabledReason(entry, DeveloperModeSettings.instance.Enabled);

        internal string UpdateAllDisabledReason => UpdateBusyReason ??
            (Entries.Any(item => UpdateDisabledReason(item, DeveloperModeSettings.instance.Enabled) == null) ? null :
                Entries.Any(item => item.Installed != null) ? "None of the installed bricks can be updated. See each brick's Update unavailable message below." :
                "No bricks are installed. Install a brick before updating it.");

        private string UpdateBusyReason
        {
            get
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return "Exit Play Mode before updating bricks.";
                if (EditorApplication.isCompiling) return "Unity is compiling scripts. Wait for compilation to finish.";
                if (EditorApplication.isUpdating) return "Unity is importing assets. Wait for the import to finish.";
                if (PackageOperations.instance.Busy) return "A package operation is in progress. Wait for it to finish; see Activity for details.";
                if (DocumentationBridge.BlocksPackageOperations) return "Documentation is busy or needs required tools. Wait for its operation to finish and resolve any missing tools.";
                if (Catalogue.Busy) return "The catalogue is refreshing. Wait for the refresh to finish.";
                if (Checking) return "Update checks are in progress. Wait for all checks to finish.";
                return null;
            }
        }

        internal static string UpdateDisabledReason(BrickEntry entry, bool developerMode)
        {
            if (entry.CanUpdate || (!developerMode && DeveloperModeSettings.CanUsePublished(entry))) return null;
            if (entry.Installed == null) return "This brick is not installed. Install it before updating it.";
            if (entry.UpdateState == UPDATE_STATE.CHECKING) return "This brick is being checked for updates. Wait for the check to finish.";
            if (entry.IsLocal)
            {
                if (entry.Installed.source == PackageSource.Embedded)
                    return "This brick is embedded in the project's Packages folder. Move its source out of Packages using your development workflow before switching to a published release.";
                if (developerMode)
                    return "Developer Mode is enabled and this brick uses a local source folder. Turn off Developer Mode to allow updates to a verified published release.";
                if (entry.Catalogue?.released != true)
                    return "This local brick has no published catalogue release. Maintain its source folder until a release is available.";
                if (entry.Catalogue.developmentOnly)
                    return "This brick only has a local test release. Refresh Catalogue to check for a published release.";
            }
            switch (entry.UpdateState)
            {
                case UPDATE_STATE.FAILED:
                    return entry.CheckMessage + " Select Retry update check to try again.";
                case UPDATE_STATE.UP_TO_DATE:
                    return "This brick already matches the checked source. No update is needed.";
                case UPDATE_STATE.INSTALLED_NEWER:
                    return "The installed version or revision is newer than the checked source. No update is needed.";
                case UPDATE_STATE.UNKNOWN:
                    return entry.CheckMessage + " Select Check for Updates to verify availability; use Unity Package Manager if the source is unsupported.";
                default:
                    return "No verified update source is available for this brick. Select Check for Updates to verify a release.";
            }
        }
        public event Action Changed;
        /// <summary>User confirmation provider; defaults to the real editor dialog.</summary>
        public Func<string, string, string, string, bool> Confirm { get; set; } = EditorUtility.DisplayDialog;
        internal Func<PackageInfo[]> InstalledPackagesForTests;

        /// <summary>Loads cached data and current registered Unity packages immediately.</summary>
        public BrickManagerController() { DeveloperModeSettings.instance.Initialize(PackageInfo.GetAllRegisteredPackages()); Catalogue.LoadLocal(); Catalogue.Changed += Rebuild; Rebuild(); }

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
                foreach (var entry in selected)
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

        internal void SetDeveloperMode(bool enabled)
        {
            if (Busy || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                var settings = DeveloperModeSettings.instance;
                var jobs = enabled ? Entries.Where(item => item.Installed != null && !item.IsLocal && settings.SourceFor(item.Id) != null)
                    .Select(item => DeveloperModeSettings.LocalJob(item, settings.SourceFor(item.Id))).ToArray() : Array.Empty<PackageJob>();
                if (jobs.Length > 0 && !Confirm("Enable Developer Mode — Geurts Game Forge developers only",
                    "Switch Unity to these remembered local source folders?\n\n" + string.Join("\n", jobs.Select(job => job.name + " " + job.version + "\n" + job.localPath)) +
                    "\n\nSaved settings are retained. Unity will recompile the local packages.", "Use local sources", "Cancel")) return;
                settings.SetEnabled(enabled);
                if (jobs.Length > 0) PackageOperations.instance.Begin(jobs, true);
                if (!enabled) { Catalogue.LoadLocal(); Rebuild(); }
                Message = enabled ? "Developer Mode enabled for Geurts Game Forge package development. Use Local Source on a card to select another checkout." :
                    "Developer Mode disabled. Choose Update to overwrite a local package with its published version. A warning lists the source folder and local changes that will be lost.";
            }
            catch (Exception error) { Message = error.Message; }
            Changed?.Invoke();
        }

        internal void UseLocalSource(BrickEntry entry, string folder)
        {
            if (!DeveloperModeSettings.instance.Enabled || Busy || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                var job = DeveloperModeSettings.LocalJob(entry, folder);
                if (!Confirm("Use local package source", entry.Name + " " + job.version + "\n" + job.localPath +
                    "\n\nFor Geurts Game Forge developers only. Unity will use this source folder. Saved settings are retained.", "Use local source", "Cancel")) return;
                DeveloperModeSettings.instance.Remember(entry.Id, job.localPath);
                PackageOperations.instance.Begin(new[] { job }, true);
            }
            catch (Exception error) { Message = error.Message; }
            Changed?.Invoke();
        }

        /// <summary>Builds and confirms an install/update group, including missing mandatory catalogue dependencies.</summary>
        public void InstallOrUpdate(IEnumerable<BrickEntry> selected, bool updating)
        {
            if (Busy || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                var chosen = selected.Where(item => updating ? UpdateDisabledReason(item) == null : item.IsInstallable).ToDictionary(item => item.Id);
                string[] dependencyWarnings = AddDependencies(chosen);
                var ordered = BrickInventory.Order(chosen.Values);
                if (ordered.Count == 0) { Message = "No actionable packages. Check for updates first."; Changed?.Invoke(); return; }
                string tools = ToolProblem();
                if (tools != null) { Message = tools; Changed?.Invoke(); return; }
                string warnings = string.Join("\n", dependencyWarnings.Concat(ordered.Select(item => Compatibility(item, true, ordered))).Where(text => text.Length > 0));
                string details = string.Join("\n", ordered.Select(item => item.Name + ": " + (item.Installed?.version ?? "not installed") + " → " + (item.AvailableVersion ?? item.Catalogue.version)));
                var overwrites = ordered.Where(item => item.IsLocal).ToArray();
                foreach (var entry in overwrites) LocalPackageOverwrite.ValidateTarget(entry.Installed.resolvedPath, entry.Id);
                if (overwrites.Length > 0) warnings += "\n\nWARNING: This will overwrite local changes. All local edits and extra files in these package source folders will be lost, with no backup:\n" +
                    string.Join("\n", overwrites.Select(item => item.Installed.resolvedPath)) + "\n\nUnity will use the published packages. Git repository metadata and files outside these package folders are retained. A published version may be older than your local version.";
                bool confirmed = Confirm(updating ? "Update Geurts Game Forge packages" : "Install Geurts Game Forge packages",
                    details + "\n\n" + warnings + "\nUnity may download dependencies and reload scripts. Existing settings are retained.", overwrites.Length > 0 ? "Overwrite local changes" : warnings.Length > 0 ? "Continue" : updating ? "Update" : "Install", "Cancel");
                if (confirmed) foreach (var entry in overwrites) DeveloperModeSettings.instance.Remember(entry.Id, entry.Installed.resolvedPath);
                PackageOperations.instance.Begin(ordered.Select(item => new PackageJob { id = item.Id, name = item.Name, source = item.TargetSource ?? item.Catalogue.source, version = item.AvailableVersion ?? item.Catalogue.version, commit = item.TargetCommit, overwritePath = item.IsLocal ? item.Installed.resolvedPath : null }), confirmed);
            }
            catch (Exception error) { Message = error.Message; Changed?.Invoke(); }
        }

        private string[] AddDependencies(Dictionary<string, BrickEntry> selected) =>
            AddDependencies(selected, Entries, InstalledPackagesForTests != null ? InstalledPackagesForTests() : PackageInfo.GetAllRegisteredPackages());

        // Plan only verified dependency changes; the caller presents the complete group in its one confirmation.
        internal static string[] AddDependencies(Dictionary<string, BrickEntry> selected, IEnumerable<BrickEntry> entries, IEnumerable<PackageInfo> installedPackages)
        {
            var available = entries.ToArray();
            var installed = installedPackages.ToDictionary(package => package.name);
            var warnings = new List<string>();
            for (int pass = 0; pass < available.Length; pass++)
            {
                bool added = false;
                foreach (var item in selected.Values.ToArray())
                    foreach (var dependency in item.Catalogue?.dependencies ?? Array.Empty<CatalogueDependency>())
                    {
                        bool hasMinimum = SemanticVersion.TryParse(dependency.minimumVersion, out var minimum);
                        if (selected.TryGetValue(dependency.id, out var planned))
                        {
                            if (hasMinimum && (!SemanticVersion.TryParse(planned.AvailableVersion, out var plannedVersion) || plannedVersion.CompareTo(minimum) < 0))
                                warnings.Add(DependencyWarning(dependency, "The selected target " + (planned.AvailableVersion ?? "version is unknown") + " does not satisfy this minimum."));
                            else if (!hasMinimum && !string.IsNullOrEmpty(dependency.minimumVersion))
                                warnings.Add(DependencyWarning(dependency, "The required version cannot be verified; the explicitly selected source is unchanged."));
                            continue;
                        }
                        var candidate = available.FirstOrDefault(entry => entry.Id == dependency.id);
                        if (!installed.TryGetValue(dependency.id, out var current))
                        {
                            if (candidate?.IsInstallable != true) throw new InvalidOperationException("Required package " + dependency.id + " has no installable release in this catalogue. Install its real source through Unity Package Manager first.");
                            selected.Add(candidate.Id, candidate); added = true;
                            continue;
                        }
                        if (string.IsNullOrEmpty(dependency.minimumVersion)) continue;
                        if (!hasMinimum || !SemanticVersion.TryParse(current.version, out var currentVersion))
                        {
                            warnings.Add(DependencyWarning(dependency, "The installed or required version cannot be verified; its source is unchanged."));
                            continue;
                        }
                        if (currentVersion.CompareTo(minimum) >= 0) continue;
                        if ((current.source == PackageSource.Git || current.source == PackageSource.Registry) &&
                            candidate != null && !candidate.IsLocal && candidate.CanUpdate &&
                            SemanticVersion.TryParse(candidate.AvailableVersion, out var nextVersion) && nextVersion.CompareTo(minimum) >= 0)
                        {
                            selected.Add(candidate.Id, candidate); added = true;
                            continue;
                        }
                        string reason = current.source == PackageSource.Local || current.source == PackageSource.Embedded
                            ? "Its local or embedded source is preserved; changing that source requires an explicit package action."
                            : current.source != PackageSource.Git && current.source != PackageSource.Registry
                            ? "Its installed source cannot be updated automatically; choose its dependency update explicitly through Unity Package Manager."
                            : "No verified actionable update meeting this minimum is available. Check for updates or use Unity Package Manager.";
                        warnings.Add(DependencyWarning(dependency, "Installed " + current.version + ". " + reason));
                    }
                if (!added) break;
            }
            return warnings.Distinct().ToArray();
        }

        private static string DependencyWarning(CatalogueDependency dependency, string reason) => dependency.id +
            " requires at least " + dependency.minimumVersion + ". " + reason +
            " Update this dependency first. Continuing can leave compilation errors; choose Cancel to resolve it before proceeding.";

        /// <summary>Requires confirmation naming both the package and its settings before removing either.</summary>
        public void Remove(BrickEntry entry)
        {
            if (Busy || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                PackageOperations.ValidateRemoval(entry.Id);
                bool confirmed = Confirm("Remove " + entry.Name,
                    "Remove " + entry.Name + " and permanently delete its own saved settings?\n\nReinstalling will use fresh defaults. Other project files and shared third-party tools are retained." + (entry.Id == BrickHost.GodId ? "\n\nThe Game Forge God will close when God is removed. Its removal result is recorded in Library/GeurtsGameForge/operations.json." : ""), "Remove package and settings", "Cancel");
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

        // Keep status local to God so older Documentation packages remain compatible.
        private static readonly bool _odinAvailable = HasToolType("Sirenix.OdinInspector.Editor", "Sirenix.OdinInspector.Editor.OdinEditorWindow") &&
            HasToolType("Sirenix.OdinInspector.Editor", "Sirenix.OdinInspector.Editor.PropertyTree");
        private static readonly bool _quantumAvailable = HasToolType("QFSW.QC", "QFSW.QC.QuantumConsole") &&
            HasToolType("QFSW.QC", "QFSW.QC.QuantumConsoleProcessor");

        internal static (string Message, Color Background) ToolStatus(string tool)
        {
            Color waiting = new Color(.46f, .32f, .08f);
            Color unavailable = new Color(.52f, .16f, .16f);
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return ("Checking — Unity is compiling or importing", waiting);
            if (EditorUtility.scriptCompilationFailed)
                return ("Unavailable — fix Unity script errors", unavailable);
            bool available;
            switch (tool)
            {
                case "Odin Inspector": available = _odinAvailable; break;
                case "Quantum Console": available = _quantumAvailable; break;
                default: return ("Not verified", waiting);
            }
            return available ? ("Installed and ready", new Color(.12f, .38f, .20f))
                : ("Missing or unavailable", unavailable);
        }

        private static bool HasToolType(string assemblyName, string typeName) =>
            AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetName().Name == assemblyName &&
                assembly.GetType(typeName, false) != null);

        /// <summary>Explains version concerns without treating compatibility alone as an automatic block.</summary>
        public static string Compatibility(BrickEntry entry, bool includeUpdateWarning = true)
            => Compatibility(entry, includeUpdateWarning, null);

        internal static string Compatibility(BrickEntry entry, bool includeUpdateWarning, IReadOnlyCollection<BrickEntry> plannedUpdates)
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
                // The dependency planner already compares installed and queued versions for the confirmation.
                // Standalone card messages still describe today's installed dependency below.
                if (plannedUpdates != null) continue;
                var installed = PackageInfo.GetAllRegisteredPackages().FirstOrDefault(item => item.name == dependency.id);
                if (installed != null && SemanticVersion.TryParse(installed.version, out var version) && SemanticVersion.TryParse(dependency.minimumVersion, out var required) && version.CompareTo(required) < 0)
                    warnings.Add(dependency.id + " requires at least " + dependency.minimumVersion + "; installed " + installed.version + ". Unity must resolve this dependency before compilation can succeed.");
            }
            return string.Join("\n", warnings);
        }
    }
}
