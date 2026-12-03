// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Versioned declaration shipped by an owner; declarations alone never prove live readiness.</summary>
    [Serializable]
    public sealed class ForgeCapabilityDeclaration
    {
        public string schemaVersion, packageId, packageVersion, maturity;
        public ForgeCapabilityFeature[] features;
        public ForgeCapabilityOperation[] operations;
        public ForgeCapabilityPrerequisite[] prerequisites;
        public ForgeCapabilityValidation validation;
    }
    /// <summary>Implemented/planned scope and the provider needed to use it.</summary>
    [Serializable]
    public sealed class ForgeCapabilityFeature
    {
        public string id, description, maturity, provider;
        public bool implemented;
        public string[] operations, validation;
    }
    /// <summary>Declared supported operation, cross-checked against installed provider code.</summary>
    [Serializable]
    public sealed class ForgeCapabilityOperation { public string id, description, source, symbol; public bool confirmationRequired; }
    /// <summary>Declared prerequisite; unobservable licensed integrations remain explicitly unknown.</summary>
    [Serializable]
    public sealed class ForgeCapabilityPrerequisite { public string id, kind, minimumVersion, detail; public bool required; }

    /// <summary>Declared validation scope and explicit unverified surfaces, kept separate from live readiness.</summary>
    [Serializable]
    public sealed class ForgeCapabilityValidation { public string unityVersion, scope; public string[] unverified; }

    /// <summary>Frozen JSON snapshot of local installed evidence. Capture never runs deep checks or owner mutations.</summary>
    public sealed class ForgeProjectReport
    {
        public const string SchemaVersion = "1.0.0";
        public string Json { get; }
        /// <summary>Serializes a completed report snapshot before returning it to callers.</summary>
        /// <param name="data">Collected package, owner and foundation observations.</param>
        private ForgeProjectReport(ReportData data) { Json = JsonUtility.ToJson(data, true); }
        /// <summary>Inspects owned project assets and loaded scenes, or only explicitly supplied targets. Unopened scenes, runtime behavior and GDD are outside this report.</summary>
        /// <param name="targets">Explicit inspection targets. Null selects owned project assets and loaded scenes.</param>
        /// <returns>The frozen JSON report with package, provider and target observations.</returns>
        public static ForgeProjectReport Capture(IEnumerable<Object> targets = null)
        {
            var selection = targets?.ToArray();
            var data = new ReportData { schemaVersion = SchemaVersion, capturedUtc = DateTime.UtcNow.ToString("O"), scope = selection == null ? "Owned project assets and loaded scenes. Unopened scenes and runtime behavior are not checked." : "Explicit targets only. Other assets, unopened scenes and runtime behavior are not checked." };
            try { var readiness = CommandmentsIntegration.InspectLocalFoundation(); data.foundation = new FoundationData { ready = readiness.Ready, version = readiness.Version, detail = readiness.Reason }; }
            catch (Exception error) { data.foundation = new FoundationData { ready = false, detail = error.GetBaseException().Message }; }
            var providers = ForgeOperations.Providers.ToArray();
            data.discoveryIssues = ForgeOperations.Issues.ToArray();
            var registered = PackageInfo.GetAllRegisteredPackages();
            var registry = BrickHost.Current;
            // Report Forge owners while resolving their prerequisites against the complete snapshot.
            var installed = registered.ToLookup(package => package.name, StringComparer.Ordinal);
            data.packages = registered
                .Where(package => package.name.StartsWith("com.geurts.gameforge.", StringComparison.Ordinal))
                .OrderBy(package => package.name, StringComparer.Ordinal)
                .Select(package => InspectPackage(package, providers, installed, registry?.Find(package.name)))
                .ToArray();
            data.owners = providers.Select(provider => InspectOwner(provider, selection)).ToArray();
            return new ForgeProjectReport(data);
        }
        /// <summary>Exports a report only after an explicit menu action and destination selection.</summary>
        [MenuItem("Tools/Geurts Game Forge/Export Read-only Project Report")]
        public static void Export()
        {
            string path = EditorUtility.SaveFilePanel("Export read-only Forge report", "", "ForgeProjectReport.json", "json");
            if (string.IsNullOrEmpty(path)) return;
            var report = Capture(); File.WriteAllText(path, report.Json, new UTF8Encoding(false));
        }
        /// <summary>Collects an owner's results and retains partial evidence if inspection fails.</summary>
        /// <param name="provider">Owner supplying read-only inspection.</param>
        /// <param name="selection">Explicit targets or null for the owner's default inspection scope.</param>
        /// <returns>Owner state, inspected objects and any inspection failure.</returns>
        internal static OwnerData InspectOwner(IForgeAutomationProvider provider, IEnumerable<Object> selection)
        {
            var data = new OwnerData { ownerPackageId = provider.OwnerPackageId, state = "not_checked", detail = "No targets matched this owner's supported inspection scope.", objects = Array.Empty<ObjectData>() };
            var results = new List<ObjectData>();
            try
            {
                foreach (var result in provider.Inspect(selection) ?? Array.Empty<ForgeAuthoringObjectResult>())
                {
                    if (result == null) throw new InvalidOperationException("The owner returned a null object result.");
                    results.Add(new ObjectData { label = result.Owner, state = result.State.ToString(), detail = result.Detail, target = result.Target,
                        findings = result.Findings.Select(finding => new FindingData { ownerPackageId = string.IsNullOrEmpty(finding.OwnerPackageId) ? provider.OwnerPackageId : finding.OwnerPackageId,
                            ruleId = finding.RuleId, ruleState = string.IsNullOrEmpty(finding.RuleId) ? "unknown" : "resolved", section = finding.Section, field = finding.Field, message = finding.Message, remedy = finding.Remedy, severity = finding.Severity.ToString(), target = finding.Target }).ToArray() });
                }
                data.state = results.Count == 0 || results.All(value => value.state == FORGE_AUTHORING_STATE.NOT_CHECKED.ToString()) ? "not_checked" : results.All(value => value.state == FORGE_AUTHORING_STATE.UNAVAILABLE.ToString()) ? "unavailable" : results.Any(value => value.state != FORGE_AUTHORING_STATE.CHECKED.ToString()) ? "partial" : "checked";
                if (results.Count > 0) data.detail = "Owner rules ran for the listed objects only. Checked does not mean finding-free or runtime-ready.";
            }
            catch (Exception error) { data.state = results.Count == 0 ? "unavailable" : "partial"; data.detail = error.GetBaseException().Message; }
            data.objects = results.ToArray(); return data;
        }
        /// <summary>Matches the local capability declaration to one installed Forge package and its available providers.</summary>
        /// <param name="package">Forge package to report.</param>
        /// <param name="providers">Discovered automation providers for this capture.</param>
        /// <param name="installed">Complete registered package snapshot indexed by exact package ID.</param>
        /// <param name="registration">The observed brick registration for this package, if present.</param>
        /// <returns>Package metadata and locally observable prerequisite, provider and feature states.</returns>
        internal static PackageData InspectPackage(PackageInfo package, IForgeAutomationProvider[] providers, ILookup<string, PackageInfo> installed, BrickRegistration registration)
        {
            var data = new PackageData { packageId = package.name, installedVersion = package.version, declarationState = "unknown", providerState = providers.Any(provider => provider.OwnerPackageId == package.name) ? "available" : "unavailable", runtimeState = registration?.Status.ToString() ?? "not_observed", features = Array.Empty<FeatureData>(), prerequisites = Array.Empty<PrerequisiteData>(), operations = Array.Empty<OperationData>() };
            try
            {
                string path = ForgeProjectPaths.RequireRegularTarget(package.resolvedPath, "ForgeCapabilities.json", false);
                var file = new FileInfo(path); if (!file.Exists || file.Length > 1024 * 1024) throw new InvalidDataException("Capability declaration missing or exceeds 1 MiB.");
                var declaration = JsonUtility.FromJson<ForgeCapabilityDeclaration>(File.ReadAllText(path, new UTF8Encoding(false, true)));
                ValidateDeclaration(declaration, package.name, package.version);
                data.declarationState = "matched"; data.maturity = declaration.maturity;
                var operations = ForgeOperations.Discover(package.name);
                data.operations = declaration.operations.Select(value => new OperationData { id = value.id, confirmationRequired = value.confirmationRequired,
                    state = operations.Any(operation => operation.Id == value.id && operation.ConfirmationRequired == value.confirmationRequired) ? "available" : "unavailable" }).ToArray();
                data.prerequisites = declaration.prerequisites.Select(value => new PrerequisiteData { id = value.id, required = value.required, detail = value.detail,
                    state = value.kind == "package" ? PackagePrerequisite(value, installed) : "not_observed" }).ToArray();
                bool missing = data.prerequisites.Any(value => value.required && value.state == "unavailable");
                bool unknown = data.prerequisites.Any(value => value.required && value.state == "not_observed");
                data.features = declaration.features.Select(value => new FeatureData { id = value.id, implemented = value.implemented, maturity = value.maturity, validation = value.validation,
                    state = !value.implemented ? "planned" : missing ? "blocked" : value.operations.Any(id => !data.operations.Any(operation => operation.id == id && operation.state == "available")) ? "unavailable" : value.provider == "editor" ? data.providerState == "available" ? unknown ? "provider_available_prerequisites_unknown" : "provider_available" : "unavailable" : value.provider == "runtime" ? data.runtimeState == BRICK_STATUS.RUNNING.ToString() ? "owner_running_feature_not_exercised" : "not_observed" : "declared_only" }).ToArray();
                data.detail = "Declaration matches the installed release. Provider availability and lifecycle are separate observations; prerequisites and feature execution may remain unverified.";
                if (registration != null)
                {
                    string registeredVersion = registration.Brick.Version;
                    if (!string.Equals(registeredVersion, package.version, StringComparison.Ordinal))
                    {
                        string reportedVersion = string.IsNullOrWhiteSpace(registeredVersion) ? "<empty>" : registeredVersion;
                        data.detail += $" Registered brick reports {reportedVersion}. Unity resolved {package.version}. Verify the installed brick source.";
                    }
                }
            }
            catch (Exception error) { data.detail = error.GetBaseException().Message; }
            return data;
        }
        /// <summary>Checks the registered version of a declared Unity package prerequisite.</summary>
        /// <param name="prerequisite">Required package ID and minimum version from the declaration.</param>
        /// <param name="installed">Complete registered package snapshot indexed by exact package ID.</param>
        /// <returns>Available, unavailable or unobserved when a version cannot be compared.</returns>
        private static string PackagePrerequisite(ForgeCapabilityPrerequisite prerequisite, ILookup<string, PackageInfo> installed)
        {
            var match = installed[prerequisite.id].SingleOrDefault();
            if (match == null) return "unavailable";
            if (!SemanticVersion.TryParse(match.version, out var actual) ||
                !SemanticVersion.TryParse(prerequisite.minimumVersion, out var minimum)) return "not_observed";
            return actual.CompareTo(minimum) >= 0 ? "available" : "unavailable";
        }
        /// <summary>Rejects malformed or mismatched release claims before they can be treated as evidence.</summary>
        /// <param name="declaration">The parsed local release declaration.</param>
        /// <param name="packageId">The exact installed owning package identity.</param>
        /// <param name="packageVersion">The exact installed version whose claims are being checked.</param>
        public static void ValidateDeclaration(ForgeCapabilityDeclaration declaration, string packageId, string packageVersion)
        {
            if (declaration == null || declaration.schemaVersion != "1.0.0" || string.IsNullOrWhiteSpace(declaration.packageId) || string.IsNullOrWhiteSpace(declaration.packageVersion) || declaration.packageId != packageId || declaration.packageVersion != packageVersion || string.IsNullOrWhiteSpace(declaration.maturity) || declaration.features == null || declaration.operations == null || declaration.prerequisites == null ||
                declaration.validation == null || string.IsNullOrWhiteSpace(declaration.validation.unityVersion) || string.IsNullOrWhiteSpace(declaration.validation.scope) || declaration.validation.unverified == null || declaration.validation.unverified.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException("Capability schema, package identity or installed version mismatch.");
            bool ValidId(string id) => System.Text.RegularExpressions.Regex.IsMatch(id ?? "", "^[a-z][a-z0-9]*(?:_[a-z0-9]+)*$");
            bool ValidSource(string source) => System.Text.RegularExpressions.Regex.IsMatch(source ?? "", @"^[A-Za-z0-9_.~/]+\.cs$") && !source.Split('/').Any(part => part == "" || part == "." || part == "..");
            if (declaration.operations.Any(value => value == null || !ValidId(value.id) || string.IsNullOrWhiteSpace(value.description) || string.IsNullOrWhiteSpace(value.symbol) || !ValidSource(value.source)) || declaration.operations.GroupBy(value => value.id).Any(group => group.Count() != 1) ||
                declaration.features.Any(value => value == null || !ValidId(value.id) || string.IsNullOrWhiteSpace(value.description) || string.IsNullOrWhiteSpace(value.maturity) || value.operations == null || value.validation == null || value.validation.Length == 0 || value.validation.Any(string.IsNullOrWhiteSpace) || !new[] { "editor", "runtime", "none" }.Contains(value.provider) || !value.implemented && value.operations.Length > 0 || value.operations.Distinct(StringComparer.Ordinal).Count() != value.operations.Length || value.operations.Any(id => !declaration.operations.Any(operation => operation.id == id))) || declaration.features.GroupBy(value => value.id).Any(group => group.Count() != 1) ||
                declaration.prerequisites.Any(value => value == null || string.IsNullOrWhiteSpace(value.id) || string.IsNullOrWhiteSpace(value.kind) || string.IsNullOrWhiteSpace(value.detail) || value.minimumVersion == null) || declaration.prerequisites.GroupBy(value => value.id).Any(group => group.Count() != 1))
                throw new InvalidDataException("Capability features, prerequisites or operation references are invalid.");
        }

        /// <summary>Checks a validated declaration against the owner's discovered Editor actions without inspecting targets or executing actions.</summary>
        /// <param name="declaration">Release metadata already checked against its installed package identity and version.</param>
        /// <param name="operations">Actions discovered for that same owning package through ForgeOperations.Discover.</param>
        public static void ValidateDeclaredOperations(ForgeCapabilityDeclaration declaration, IEnumerable<ForgeOperation> operations)
        {
            if (declaration == null) throw new ArgumentNullException(nameof(declaration));
            ValidateDeclaration(declaration, declaration.packageId, declaration.packageVersion);
            var actual = (operations ?? throw new ArgumentNullException(nameof(operations))).ToArray();
            if (actual.Any(value => value == null) || actual.Select(value => value.Id).Distinct(StringComparer.Ordinal).Count() != actual.Length ||
                !new HashSet<string>(actual.Select(value => value.Id), StringComparer.Ordinal).SetEquals(declaration.operations.Select(value => value.id)))
                throw new InvalidDataException("Declared and discovered Editor action IDs differ for " + declaration.packageId + ".");
            foreach (var operation in actual)
                if (operation.ConfirmationRequired != declaration.operations.Single(value => value.id == operation.Id).confirmationRequired)
                    throw new InvalidDataException("Declared Editor confirmation differs for " + declaration.packageId + "/" + operation.Id + ".");
        }
        /// <summary>Collects the serialized report schema, scope and observation sections.</summary>
        [Serializable] private sealed class ReportData { public string schemaVersion, capturedUtc, scope; public FoundationData foundation; public string[] discoveryIssues; public PackageData[] packages; public OwnerData[] owners; }
        /// <summary>Records local Commandments readiness and the evidence behind that assessment.</summary>
        [Serializable] private sealed class FoundationData { public bool ready; public string version, detail; }
        /// <summary>Records a provider's inspection scope, result state and inspected objects.</summary>
        [Serializable] internal sealed class OwnerData { public string ownerPackageId, state, detail; public ObjectData[] objects; }
        /// <summary>Links an inspected target to its owner result and findings.</summary>
        [Serializable] internal sealed class ObjectData { public string label, state, detail; public ForgeTarget target; public FindingData[] findings; }
        /// <summary>Supplies a finding's rule identity, target and remediation details.</summary>
        [Serializable] internal sealed class FindingData { public string ownerPackageId, ruleId, ruleState, section, field, message, remedy, severity; public ForgeTarget target; }
        /// <summary>Records installed release metadata and separately observed lifecycle and capability states.</summary>
        [Serializable] internal sealed class PackageData { public string packageId, installedVersion, declarationState, providerState, runtimeState, maturity, detail; public FeatureData[] features; public PrerequisiteData[] prerequisites; public OperationData[] operations; }
        /// <summary>Records a feature's declared implementation and available provider evidence.</summary>
        [Serializable] internal sealed class FeatureData { public string id, maturity, state; public bool implemented; public string[] validation; }
        /// <summary>Records whether a declared dependency could be observed and satisfied.</summary>
        [Serializable] internal sealed class PrerequisiteData { public string id, state, detail; public bool required; }
        /// <summary>Records whether the declared action and confirmation policy match a discovered operation.</summary>
        [Serializable] internal sealed class OperationData { public string id, state; public bool confirmationRequired; }
    }
}
