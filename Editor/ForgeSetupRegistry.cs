// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.PackageManager;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Editor
{
    public enum FORGE_SETUP_STATUS { UNKNOWN, AVAILABLE, IN_PROGRESS, READY, NEEDS_ACTION, BLOCKED, DISABLED, FAILED, NOT_APPLICABLE }

    /// <summary>Read-only owner assessment. READY describes this step, never an entire optional package or project.</summary>
    public sealed class ForgeSetupAssessment
    {
        public FORGE_SETUP_STATUS Status { get; }
        public string Detail { get; }
        /// <summary>Creates a scoped step result.</summary>
        public ForgeSetupAssessment(FORGE_SETUP_STATUS status, string detail) { Status = status; Detail = detail ?? ""; }
    }

    /// <summary>Trusted installed-code contribution. Opening its owner never executes the operation itself.</summary>
    public sealed class ForgeSetupStep
    {
        public string Id { get; }
        public string OwnerPackageId { get; }
        public string Label { get; }
        public int Order { get; }
        public bool RequiresCommandments { get; }
        public IReadOnlyList<string> Dependencies { get; }
        public Func<ForgeSetupAssessment> Inspect { get; }
        public Action OpenOwner { get; }
        /// <summary>Describes one local recommendation using stable lower_snake_case identity and explicit dependencies.</summary>
        public ForgeSetupStep(string id, string ownerPackageId, string label, int order, bool requiresCommandments,
            IEnumerable<string> dependencies, Func<ForgeSetupAssessment> inspect, Action openOwner)
        {
            Id = id; OwnerPackageId = ownerPackageId; Label = label; Order = order; RequiresCommandments = requiresCommandments;
            Dependencies = Array.AsReadOnly((dependencies ?? Array.Empty<string>()).ToArray()); Inspect = inspect; OpenOwner = openOwner;
        }
    }

    /// <summary>Implemented by one public parameterless provider per optional installed owner. No remote catalogue data is executed.</summary>
    public interface IForgeSetupProvider
    {
        string OwnerPackageId { get; }
        int ContractVersion { get; }
        /// <summary>Describes this owner's current setup steps without executing their actions.</summary>
        /// <returns>The IEnumerable&lt;ForgeSetupStep&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        IEnumerable<ForgeSetupStep> GetSteps();
    }

    /// <summary>Supported optional console owner used only by deprecated God entry points.</summary>
    public interface IForgeConsoleSetup
    {
        /// <summary>Inspects the supplied configuration through the owner&apos;s shared rules without committing authoring changes.</summary>
        /// <param name="console">Caller-supplied QFSW.QC.QuantumConsole input selecting the console for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        string InspectConfiguration(QFSW.QC.QuantumConsole console);
        bool Busy { get; }
        /// <summary>Opens the existing owner tool through its registered route without installing or enabling a package.</summary>
        void OpenOwner();
    }

    /// <summary>Supported optional project-tools owner. God compatibility methods delegate rather than retaining installers.</summary>
    public interface IForgeProjectTools
    {
        bool Busy { get; }
        /// <summary>Reads the selected Git-ignore template without writing project files.</summary>
        /// <param name="projectRoot">Caller-supplied string input selecting the project root for this operation.</param>
        /// <returns>The byte[] result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        byte[] LoadGitIgnore(string projectRoot);
        /// <summary>Reads the selected agent-guide template without changing project instructions.</summary>
        /// <param name="projectRoot">Caller-supplied string input selecting the project root for this operation.</param>
        /// <returns>The byte[] result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        byte[] LoadCodexGuide(string projectRoot);
        /// <summary>Inspects whether the project has the expected Git-ignore policy without installing it.</summary>
        /// <param name="projectRoot">Caller-supplied string input selecting the project root for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        bool IsGitIgnoreInstalled(string projectRoot);
        /// <summary>Inspects whether the project has the expected agent guide without writing instructions.</summary>
        /// <param name="projectRoot">Caller-supplied string input selecting the project root for this operation.</param>
        /// <param name="target">Caller-supplied string input selecting the target for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        bool IsCodexGuideInstalled(string projectRoot, string target);
        /// <summary>Explicitly installs the reviewed project Git-ignore policy through the owning guarded action.</summary>
        /// <param name="projectRoot">Caller-supplied string input selecting the project root for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        bool InstallGitIgnore(string projectRoot);
        /// <summary>Explicitly installs the reviewed project agent guide through the owning guarded action.</summary>
        /// <param name="projectRoot">Caller-supplied string input selecting the project root for this operation.</param>
        /// <param name="target">Caller-supplied string input selecting the target for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        bool InstallCodexGuide(string projectRoot, string target);
        /// <summary>Creates only the reviewed first-party project folders through the shared setup guard.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        string CreateFolders();
    }

    /// <summary>Explicit discovery from installed package assemblies. Subscribers own refresh lifetime; no startup scans or network calls.</summary>
    public static class ForgeSetupRegistry
    {
        private static readonly List<IForgeSetupProvider> _providers = new List<IForgeSetupProvider>();
        private static readonly List<string> _issues = new List<string>();
        private static bool _discovered;
        /// <summary>Invalidates cached setup contributor discovery on package registration changes.</summary>
        static ForgeSetupRegistry() { Events.registeredPackages += _ => { _discovered = false; }; }
        public static IReadOnlyList<string> Issues => _issues.AsReadOnly();

        /// <summary>Returns the already-discovered single owner, discovering local package code on first explicit use.</summary>
        /// <param name="packageId">Caller-supplied string input selecting the package id for this operation.</param>
        /// <typeparam name="T">Type of the owned value or target required by this operation.</typeparam>
        /// <returns>The T result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static T FindOwner<T>(string packageId) where T : class
        {
            EnsureDiscovered();
            return _providers.SingleOrDefault(item => item.OwnerPackageId == packageId) as T;
        }
        /// <summary>Rebuilds local contributions after an explicit refresh or package/domain change. Performs no content operations.</summary>
        public static void Refresh()
        {
            _providers.Clear(); _issues.Clear(); _discovered = true;
            foreach (Type type in TypeCache.GetTypesDerivedFrom<IForgeSetupProvider>().OrderBy(item => item.FullName, StringComparer.Ordinal))
            {
                if (type.IsAbstract || !type.IsPublic || type.GetConstructor(Type.EmptyTypes) == null) continue;
                var package = PackageInfo.FindForAssembly(type.Assembly);
                if (package == null) continue;
                try
                {
                    var provider = (IForgeSetupProvider)Activator.CreateInstance(type);
                    if (provider.ContractVersion != 1 || provider.OwnerPackageId != package.name || _providers.Any(item => item.OwnerPackageId == package.name))
                        throw new InvalidOperationException("Incompatible, mismatched or duplicate provider for " + package.name + ".");
                    _providers.Add(provider);
                }
                catch (Exception error) { _issues.Add(type.FullName + ": " + error.GetBaseException().Message); }
            }
        }
        /// <summary>Refreshes setup contributor discovery when the registry is stale.</summary>
        private static void EnsureDiscovered() { if (!_discovered) Refresh(); }

        /// <summary>Collects and validates the installed recommendation graph. Invalid contributions remain visible as issues.</summary>
        /// <returns>The IReadOnlyList&lt;ForgeSetupStep&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IReadOnlyList<ForgeSetupStep> ReadSteps()
        {
            EnsureDiscovered();
            var steps = new List<ForgeSetupStep> { new ForgeSetupStep("god_bootstrap", BrickHost.GodId, "BigBang bootstrap", 0, true, null,
                () => BuildForgeSetup.InspectBootstrap(), BuildForgeSetup.ShowBuildForge) };
            foreach (var provider in _providers)
                try
                {
                    var contribution = (provider.GetSteps() ?? Array.Empty<ForgeSetupStep>()).ToArray();
                    foreach (var step in contribution)
                    {
                        if (step == null || !Regex.IsMatch(step.Id ?? "", "^[a-z][a-z0-9]*(?:_[a-z0-9]+)*$") ||
                            step.OwnerPackageId != provider.OwnerPackageId || string.IsNullOrWhiteSpace(step.Label) || step.Inspect == null || step.OpenOwner == null)
                            throw new InvalidOperationException("Invalid recommendation descriptor.");
                        var owner = provider.OwnerPackageId; var opener = step.OpenOwner;
                        contribution[Array.IndexOf(contribution, step)] = new ForgeSetupStep(step.Id, step.OwnerPackageId, step.Label, step.Order, step.RequiresCommandments, step.Dependencies,
                            step.Inspect, () => { if (PackageInfo.FindForAssembly(provider.GetType().Assembly)?.name != owner) throw new InvalidOperationException("The owning package changed. Refresh installed recommendations."); opener(); });
                    }
                    steps.AddRange(contribution);
                }
                catch (Exception error) { AddIssue(provider.OwnerPackageId + ": " + error.GetBaseException().Message); }
            foreach (string issue in ValidateGraph(steps)) AddIssue(issue);
            return OrderSteps(steps);
        }
        /// <summary>Orders admissible recommendations after their prerequisites with stable owner and ID ordering.</summary>
        /// <param name="steps">The setup recommendations to order.</param>
        /// <returns>The valid recommendations in execution order.</returns>
        internal static IReadOnlyList<ForgeSetupStep> OrderSteps(IReadOnlyList<ForgeSetupStep> steps)
        {
            var invalid = InvalidStepIds(steps);
            var pending = steps.OrderBy(item => item.Order).ThenBy(item => item.OwnerPackageId, StringComparer.Ordinal).ThenBy(item => item.Id, StringComparer.Ordinal).ToList();
            var ordered = new List<ForgeSetupStep>(); var done = new HashSet<string>();
            while (pending.Count != 0)
            {
                var next = pending.FirstOrDefault(item => !invalid.Contains(item.Id) && item.Dependencies.All(done.Contains)) ?? pending.First();
                pending.Remove(next); ordered.Add(next); done.Add(next.Id);
            }
            return ordered;
        }
        /// <summary>Records a setup discovery problem once.</summary>
        /// <param name="issue">The issue description to retain.</param>
        private static void AddIssue(string issue) { if (!_issues.Contains(issue)) _issues.Add(issue); }

        /// <summary>Assesses one step with graph, foundation and owner lifecycle gates before asking the owning provider.</summary>
        /// <param name="step">Caller-supplied ForgeSetupStep input selecting the step for this operation.</param>
        /// <param name="steps">Caller-supplied IReadOnlyList&lt;ForgeSetupStep&gt; input selecting the steps for this operation.</param>
        /// <param name="foundation">Caller-supplied CommandmentsReadiness input selecting the foundation for this operation.</param>
        /// <returns>The ForgeSetupAssessment result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeSetupAssessment Inspect(ForgeSetupStep step, IReadOnlyList<ForgeSetupStep> steps, CommandmentsReadiness foundation)
        {
            if (InvalidStepIds(steps).Contains(step.Id)) return new ForgeSetupAssessment(FORGE_SETUP_STATUS.BLOCKED,
                "This owner's recommendation has an invalid identity/dependency graph. " + string.Join(" ", ValidateGraph(steps)));
            if (step.RequiresCommandments && !foundation.Ready) return new ForgeSetupAssessment(FORGE_SETUP_STATUS.BLOCKED, foundation.Reason);
            if (step.OwnerPackageId != BrickHost.GodId)
            {
                var registration = BrickHost.Current?.Find(step.OwnerPackageId);
                if (registration == null || registration.Status != BRICK_STATUS.RUNNING)
                    return new ForgeSetupAssessment(registration?.Status == BRICK_STATUS.DISABLED ? FORGE_SETUP_STATUS.DISABLED : registration?.Status == BRICK_STATUS.FAILED ? FORGE_SETUP_STATUS.FAILED : FORGE_SETUP_STATUS.BLOCKED,
                        registration?.Message ?? "Owner lifecycle is unavailable. Open God to review this installed package.");
            }
            foreach (string dependency in step.Dependencies)
            {
                var result = Inspect(steps.Single(item => item.Id == dependency), steps, foundation);
                if (result.Status != FORGE_SETUP_STATUS.READY && result.Status != FORGE_SETUP_STATUS.NOT_APPLICABLE)
                    return new ForgeSetupAssessment(FORGE_SETUP_STATUS.BLOCKED, "Complete " + dependency + " first. " + result.Detail);
            }
            try { return step.Inspect() ?? new ForgeSetupAssessment(FORGE_SETUP_STATUS.UNKNOWN, "Owner supplied no assessment."); }
            catch (Exception error) { return new ForgeSetupAssessment(FORGE_SETUP_STATUS.FAILED, error.GetBaseException().Message); }
        }
        /// <summary>Identifies setup steps with duplicate identities, cycles or invalid dependencies.</summary>
        /// <param name="steps">The steps and prerequisites to inspect.</param>
        /// <returns>The step identities excluded from ordering.</returns>
        private static HashSet<string> InvalidStepIds(IReadOnlyList<ForgeSetupStep> steps)
        {
            var invalid = new HashSet<string>(steps.GroupBy(item => item.Id).Where(item => item.Count() > 1).Select(item => item.Key));
            var byId = steps.GroupBy(item => item.Id).ToDictionary(item => item.Key, item => item.First());
            var chain = new List<string>(); var visited = new HashSet<string>();
            void Visit(string id)
            {
                int cycle = chain.IndexOf(id);
                if (cycle >= 0) { foreach (string member in chain.Skip(cycle)) invalid.Add(member); return; }
                if (!visited.Add(id)) return;
                chain.Add(id);
                foreach (string dependency in byId[id].Dependencies)
                    if (!byId.ContainsKey(dependency)) invalid.Add(id); else Visit(dependency);
                chain.RemoveAt(chain.Count - 1);
            }
            foreach (string id in byId.Keys) Visit(id);
            for (int pass = 0; pass < steps.Count; pass++)
                foreach (var step in steps) if (step.Dependencies.Any(invalid.Contains)) invalid.Add(step.Id);
            return invalid;
        }
        /// <summary>Checks setup recommendations for nulls, duplicates and invalid prerequisite relationships.</summary>
        /// <param name="steps">The setup steps in the graph.</param>
        /// <returns>The reported graph problems.</returns>
        internal static IReadOnlyList<string> ValidateGraph(IReadOnlyList<ForgeSetupStep> steps)
        {
            var issues = new List<string>();
            if (steps.Any(item => item == null)) { issues.Add("Recommendation graph contains a null step."); return issues; }
            foreach (var group in steps.GroupBy(item => item.Id).Where(item => item.Count() > 1)) issues.Add("Duplicate step identity: " + group.Key);
            if (issues.Count != 0) return issues;
            var byId = steps.ToDictionary(item => item.Id, StringComparer.Ordinal);
            var visiting = new HashSet<string>(); var complete = new HashSet<string>();
            void Visit(ForgeSetupStep step)
            {
                if (complete.Contains(step.Id)) return;
                if (!visiting.Add(step.Id)) { issues.Add("Recommendation dependency cycle: " + step.Id); return; }
                foreach (string dependency in step.Dependencies)
                    if (!byId.TryGetValue(dependency, out var target)) issues.Add("Missing recommendation dependency: " + step.Id + " requires " + dependency);
                    else Visit(target);
                visiting.Remove(step.Id); complete.Add(step.Id);
            }
            foreach (var step in steps) Visit(step);
            return issues.Distinct().ToArray();
        }
    }
}
