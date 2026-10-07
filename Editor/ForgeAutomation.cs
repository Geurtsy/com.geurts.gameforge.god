// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using Object = UnityEngine.Object;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Outcome of an explicit owner operation; partial completion never implies rollback.</summary>
    public enum FORGE_OPERATION_STATUS { SUCCEEDED, CANCELLED, FAILED, PARTIAL, BLOCKED, UNAVAILABLE }
    /// <summary>Whether the owner actually checked the resulting state.</summary>
    public enum FORGE_VERIFICATION { UNKNOWN, VERIFIED, NOT_APPLICABLE }

    /// <summary>Frozen object/file identity. Empty identity or property paths explicitly mean unknown.</summary>
    [Serializable]
    public sealed class ForgeTarget
    {
        [SerializeField] private string label, path, globalObjectId, propertyPath, identityState, propertyState;
        public string Label => label;
        public string Path => path;
        public string GlobalObjectId => globalObjectId;
        public string PropertyPath => propertyPath;
        public string IdentityState => identityState;
        public string PropertyState => propertyState;
        private ForgeTarget() { }
        /// <summary>Captures a persistent identity only for a saved asset/scene; validates a supplied serialized path.</summary>
        public static ForgeTarget Capture(Object value, string serializedPropertyPath = null)
        {
            var target = new ForgeTarget { label = value ? value.name : "Missing object", path = "", globalObjectId = "", propertyPath = "", identityState = "unknown", propertyState = "unknown" };
            if (!value) return target;
            target.path = AssetDatabase.GetAssetPath(value) ?? "";
            if (!EditorUtility.IsPersistent(value) && value is Component component) target.path = component.gameObject.scene.path;
            else if (!EditorUtility.IsPersistent(value) && value is GameObject gameObject) target.path = gameObject.scene.path;
            if (!string.IsNullOrEmpty(target.path))
            {
                var id = UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(value);
                if (id.identifierType != 0 && id.targetObjectId != 0) { target.globalObjectId = id.ToString(); target.identityState = "resolved"; }
            }
            if (!string.IsNullOrEmpty(serializedPropertyPath))
            {
                using (var data = new SerializedObject(value))
                    if (data.FindProperty(serializedPropertyPath) != null) { target.propertyPath = serializedPropertyPath; target.propertyState = "resolved"; }
            }
            return target;
        }
        /// <summary>Identifies an explicit regular file destination without pretending it is a Unity object.</summary>
        public static ForgeTarget File(string filePath) => new ForgeTarget { label = System.IO.Path.GetFileName(filePath ?? ""), path = filePath ?? "", globalObjectId = "", propertyPath = "", identityState = string.IsNullOrEmpty(filePath) ? "unknown" : "file_path", propertyState = "not_applicable" };
    }

    /// <summary>Explicit operation input; object and argument collections are copied before owner code runs.</summary>
    public sealed class ForgeOperationRequest
    {
        public string OwnerPackageId { get; }
        public string OperationId { get; }
        public ReadOnlyCollection<Object> Targets { get; }
        /// <summary>Distinguishes omitted scope from an explicitly empty selection.</summary>
        public bool HasExplicitTargets { get; }
        public IReadOnlyDictionary<string, string> Arguments { get; }
        public object Payload { get; }
        /// <summary>Copies the explicit target and argument collections while retaining the caller-owned typed payload for later dispatch.</summary>
        public ForgeOperationRequest(string ownerPackageId, string operationId, IEnumerable<Object> targets = null, IDictionary<string, string> arguments = null, object payload = null)
        {
            OwnerPackageId = ownerPackageId ?? ""; OperationId = operationId ?? "";
            HasExplicitTargets = targets != null;
            Targets = Array.AsReadOnly((targets ?? Array.Empty<Object>()).ToArray());
            Arguments = new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(arguments ?? new Dictionary<string, string>(), StringComparer.Ordinal));
            Payload = payload;
        }
        /// <summary>Returns an explicit argument or the caller's documented default.</summary>
        public string Argument(string name, string fallback = "") => Arguments.TryGetValue(name, out string value) ? value : fallback;
        /// <summary>Requires exactly one live target of the requested owner type.</summary>
        public T RequireTarget<T>() where T : Object => Targets.Count == 1 && Targets[0] is T value && value ? value : throw new ArgumentException("Select exactly one " + typeof(T).Name + ".");
        /// <summary>Requires the owner's documented typed draft/review payload; no implicit draft is created.</summary>
        public T RequirePayload<T>() where T : class => Payload as T ?? throw new ArgumentException("Supply an explicit " + typeof(T).Name + " payload.");
    }

    /// <summary>Immutable structured outcome with actual targets and a separate verification state.</summary>
    [Serializable]
    public sealed class ForgeOperationResult
    {
        [SerializeField] private string ownerPackageId, operationId, detail;
        [SerializeField] private string status, verification;
        [SerializeField] private ForgeTarget[] targets;
        private readonly ReadOnlyCollection<ForgeAuthoringFinding> findings;
        public string OwnerPackageId => ownerPackageId;
        public string OperationId => operationId;
        public string Detail => detail;
        public FORGE_OPERATION_STATUS Status => (FORGE_OPERATION_STATUS)Enum.Parse(typeof(FORGE_OPERATION_STATUS), status, true);
        public FORGE_VERIFICATION Verification => (FORGE_VERIFICATION)Enum.Parse(typeof(FORGE_VERIFICATION), verification, true);
        public IReadOnlyList<ForgeTarget> Targets => Array.AsReadOnly(targets);
        public IReadOnlyList<ForgeAuthoringFinding> Findings => findings;
        /// <summary>Freezes an owner outcome, actual target identities and findings with an independent verification state.</summary>
        public ForgeOperationResult(string owner, string operation, FORGE_OPERATION_STATUS outcome, string message, IEnumerable<ForgeTarget> actualTargets = null, FORGE_VERIFICATION checkedState = FORGE_VERIFICATION.UNKNOWN, IEnumerable<ForgeAuthoringFinding> findings = null)
        { ownerPackageId = owner ?? ""; operationId = operation ?? ""; status = outcome.ToString().ToLowerInvariant(); detail = message ?? ""; targets = (actualTargets ?? Array.Empty<ForgeTarget>()).ToArray(); verification = checkedState.ToString().ToLowerInvariant(); this.findings = Array.AsReadOnly((findings ?? Array.Empty<ForgeAuthoringFinding>()).ToArray()); }
        /// <summary>Builds an outcome for the explicitly requested targets.</summary>
        public static ForgeOperationResult For(ForgeOperationRequest request, FORGE_OPERATION_STATUS status, string detail, FORGE_VERIFICATION verification = FORGE_VERIFICATION.UNKNOWN) =>
            new ForgeOperationResult(request.OwnerPackageId, request.OperationId, status, detail, request.Targets.Select(value => ForgeTarget.Capture(value)), verification);
        /// <summary>Preserves owner-reported changes when authoring returned both changes and errors.</summary>
        public static ForgeOperationResult FromAuthoring(ForgeOperationRequest request, ForgeAuthoringResult result)
        {
            if (result == null) return For(request, FORGE_OPERATION_STATUS.FAILED, "The owner returned no authoring result.");
            var changed = result.Created.Concat(result.Changed).Where(value => value).Distinct().ToArray();
            var actual = changed.Concat(result.Reused).Where(value => value).Distinct().ToArray();
            bool errors = !result.Succeeded;
            return new ForgeOperationResult(request.OwnerPackageId, request.OperationId, errors ? changed.Length > 0 ? FORGE_OPERATION_STATUS.PARTIAL : FORGE_OPERATION_STATUS.FAILED : FORGE_OPERATION_STATUS.SUCCEEDED,
                string.Join("\n", result.Issues.Select(issue => issue.ToString())), actual.Select(value => ForgeTarget.Capture(value)), FORGE_VERIFICATION.UNKNOWN, result.Issues.Select(issue => ForgeAuthoringFinding.FromIssue("Authoring", issue.Code, issue)));
        }
        /// <summary>Serializes this frozen outcome with the versioned contract wrapper.</summary>
        public string ToJson() => JsonUtility.ToJson(new OperationJson { schemaVersion = ForgeOperations.ApiVersion, result = this,
            findings = findings.Select(value => new ForgeProjectReport.FindingData { ownerPackageId = string.IsNullOrEmpty(value.OwnerPackageId) ? ownerPackageId : value.OwnerPackageId, ruleId = value.RuleId, ruleState = string.IsNullOrEmpty(value.RuleId) ? "unknown" : "resolved", section = value.Section, field = value.Field, message = value.Message, remedy = value.Remedy, severity = value.Severity.ToString(), target = value.Target }).ToArray() }, true);
        [Serializable] private sealed class OperationJson { public string schemaVersion; public ForgeOperationResult result; public ForgeProjectReport.FindingData[] findings; }
    }

    /// <summary>Supported owner operation; inspection is read-only and execution retains the owner's consent rules.</summary>
    public sealed class ForgeOperation
    {
        public string Id { get; }
        public string Description { get; }
        public bool ConfirmationRequired { get; }
        public bool MutatesProject { get; }
        public Func<ForgeOperationRequest, ForgeOperationResult> Inspect { get; }
        public Func<ForgeOperationRequest, ForgeOperationResult> Execute { get; }
        public Func<ForgeOperationRequest, Task<ForgeOperationResult>> ExecuteAsync { get; }
        /// <summary>Declares read-only admission and explicit synchronous execution, including the owner consent and mutation requirements.</summary>
        public ForgeOperation(string id, string description, Func<ForgeOperationRequest, ForgeOperationResult> inspect, Func<ForgeOperationRequest, ForgeOperationResult> execute, bool confirmationRequired = false, bool mutatesProject = true)
        { Id = id; Description = description; Inspect = inspect; Execute = execute; ConfirmationRequired = confirmationRequired; MutatesProject = mutatesProject; }
        /// <summary>Describes an asynchronous owner operation without blocking Unity's main thread.</summary>
        public ForgeOperation(string id, string description, Func<ForgeOperationRequest, ForgeOperationResult> inspect, Func<ForgeOperationRequest, Task<ForgeOperationResult>> executeAsync, bool confirmationRequired = false, bool mutatesProject = true)
        { Id = id; Description = description; Inspect = inspect; ExecuteAsync = executeAsync; ConfirmationRequired = confirmationRequired; MutatesProject = mutatesProject; }
    }

    /// <summary>Installed owner contribution. Construction/discovery must perform no project work.</summary>
    public interface IForgeAutomationProvider
    {
        int ContractVersion { get; }
        string OwnerPackageId { get; }
        /// <summary>Describes supported owner operations without inspecting or changing project content.</summary>
        IEnumerable<ForgeOperation> Operations();
        /// <summary>Null targets means owned project assets and loaded scenes; explicit targets mean only that selection.</summary>
        IEnumerable<ForgeAuthoringObjectResult> Inspect(IEnumerable<Object> targets);
    }

    /// <summary>Shared read-only scanning and operation adapters for installed owners.</summary>
    public static class ForgeAutomationUtility
    {
        /// <summary>Reads assets of an owner type and loaded scene objects. Unopened scenes are outside this scope.</summary>
        public static IEnumerable<T> Targets<T>(IEnumerable<Object> selection) where T : Object
        {
            if (selection != null) return selection.OfType<T>().Where(value => value).Distinct().ToArray();
            IEnumerable<T> assets;
            if (typeof(Component).IsAssignableFrom(typeof(T)))
                assets = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(value => value).SelectMany(value => value.GetComponentsInChildren(typeof(T), true)).OfType<T>();
            else assets = AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<T>).Where(value => value);
            var loaded = Resources.FindObjectsOfTypeAll<T>().Where(value => value && (EditorUtility.IsPersistent(value) && AssetDatabase.GetAssetPath(value).StartsWith("Assets/", StringComparison.Ordinal) || value is Component component && component.gameObject.scene.isLoaded && !UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(component.gameObject.scene) || value is GameObject gameObject && gameObject.scene.isLoaded && !UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene)));
            return assets.Concat(loaded).Distinct().ToArray();
        }
        /// <summary>Read-only operation inspection without invoking its mutation callback.</summary>
        public static ForgeOperationResult Available(ForgeOperationRequest request, string detail) => ForgeOperationResult.For(request, FORGE_OPERATION_STATUS.SUCCEEDED, detail, FORGE_VERIFICATION.NOT_APPLICABLE);
        /// <summary>Wraps an owner mutation; exceptions remain unknown about rollback.</summary>
        public static ForgeOperationResult Author(ForgeOperationRequest request, Func<Object[]> action, Func<bool> verify = null)
        {
            var issue = ForgeSettingsAuthoring.MutationIssue();
            if (issue != null) return ForgeOperationResult.For(request, FORGE_OPERATION_STATUS.BLOCKED, issue.ToString());
            var changed = action() ?? Array.Empty<Object>();
            return new ForgeOperationResult(request.OwnerPackageId, request.OperationId, FORGE_OPERATION_STATUS.SUCCEEDED, "Owner operation completed. Unsaved assets/scenes retain the owner's normal save behavior.", changed.Select(value => ForgeTarget.Capture(value)), verify != null && verify() ? FORGE_VERIFICATION.VERIFIED : FORGE_VERIFICATION.UNKNOWN);
        }
    }

    /// <summary>Explicit discovery/dispatch of trusted installed package code, independent of optional peers.</summary>
    public static class ForgeOperations
    {
        public const string ApiVersion = "1.0.0";
        private static readonly List<IForgeAutomationProvider> providers = new List<IForgeAutomationProvider>();
        private static readonly List<string> issues = new List<string>();
        private static bool discovered;
        static ForgeOperations() { Events.registeredPackages += _ => discovered = false; }
        public static IReadOnlyList<string> Issues { get { Ensure(); return issues.AsReadOnly(); } }
        internal static IReadOnlyList<IForgeAutomationProvider> Providers { get { Ensure(); return providers.AsReadOnly(); } }
        /// <summary>Refreshes local provider metadata only; does not inspect or mutate project content.</summary>
        public static void Refresh()
        {
            providers.Clear(); issues.Clear(); discovered = true;
            var candidates = new List<IForgeAutomationProvider>();
            var failedOwners = new HashSet<string>(StringComparer.Ordinal);
            foreach (Type type in TypeCache.GetTypesDerivedFrom<IForgeAutomationProvider>().OrderBy(value => value.FullName, StringComparer.Ordinal))
            {
                if (type.IsAbstract || !type.IsPublic || type.GetConstructor(Type.EmptyTypes) == null) continue;
                var package = PackageInfo.FindForAssembly(type.Assembly); if (package == null) continue;
                try
                {
                    var provider = (IForgeAutomationProvider)Activator.CreateInstance(type);
                    if (provider.ContractVersion != 1 || provider.OwnerPackageId != package.name) throw new InvalidOperationException("Provider contract or package identity mismatch.");
                    Validate(provider); candidates.Add(provider);
                }
                catch (Exception error) { failedOwners.Add(package.name); issues.Add(type.FullName + ": " + error.GetBaseException().Message); }
            }
            foreach (var group in candidates.GroupBy(value => value.OwnerPackageId))
                if (group.Count() == 1 && !failedOwners.Contains(group.Key)) providers.Add(group.Single()); else issues.Add(group.Key + ": duplicate or invalid providers; all contributions for this owner are unavailable.");
        }
        private static void Ensure() { if (!discovered) Refresh(); }
        internal static void Validate(IForgeAutomationProvider provider)
        {
            var operations = (provider.Operations() ?? Array.Empty<ForgeOperation>()).ToArray();
            if (operations.Any(value => value == null || !Regex.IsMatch(value.Id ?? "", "^[a-z][a-z0-9]*(?:_[a-z0-9]+)*$") || string.IsNullOrWhiteSpace(value.Description) || value.Inspect == null || value.Execute == null && value.ExecuteAsync == null) || operations.GroupBy(value => value.Id).Any(group => group.Count() != 1))
                throw new InvalidOperationException("Invalid or duplicate supported operation descriptor.");
        }
        /// <summary>Returns operation metadata from one actual installed owner, or an empty list.</summary>
        public static IReadOnlyList<ForgeOperation> Discover(string ownerPackageId)
        { Ensure(); var provider = providers.SingleOrDefault(value => value.OwnerPackageId == ownerPackageId); return Array.AsReadOnly((provider?.Operations() ?? Array.Empty<ForgeOperation>()).ToArray()); }
        /// <summary>Inspects explicit inputs without calling the execution callback.</summary>
        public static ForgeOperationResult Inspect(ForgeOperationRequest request) => Dispatch(request, false);
        /// <summary>Executes only an explicitly requested supported owner operation, including its normal confirmations.</summary>
        public static ForgeOperationResult Execute(ForgeOperationRequest request) => Dispatch(request, true);
        /// <summary>Awaits synchronous or asynchronous owner work on the caller's Unity synchronization context.</summary>
        public static async Task<ForgeOperationResult> ExecuteAsync(ForgeOperationRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            try
            {
                var operation = Discover(request.OwnerPackageId).SingleOrDefault(value => value.Id == request.OperationId);
                if (operation?.ExecuteAsync == null) return Execute(request);
                var blocked = Gate(request, operation); if (blocked != null) return blocked;
                return CheckResult(request, await operation.ExecuteAsync(request));
            }
            catch (OperationCanceledException error) { return ForgeOperationResult.For(request, FORGE_OPERATION_STATUS.CANCELLED, error.Message); }
            catch (Exception error) { return ForgeOperationResult.For(request, FORGE_OPERATION_STATUS.FAILED, error.GetBaseException().Message + " The owner may have made changes before failure; rollback is not implied."); }
        }
        private static ForgeOperationResult CheckResult(ForgeOperationRequest request, ForgeOperationResult result)
        {
            if (result == null || result.OwnerPackageId != request.OwnerPackageId || result.OperationId != request.OperationId) throw new InvalidOperationException("The owner returned a missing or mismatched result.");
            return result;
        }
        private static ForgeOperationResult Gate(ForgeOperationRequest request, ForgeOperation operation)
        {
            if (!operation.MutatesProject) return null;
            string reason = ForgeEditorOperations.UnavailableReason;
            if (reason != null) return ForgeOperationResult.For(request, FORGE_OPERATION_STATUS.BLOCKED, reason);
            var owner = BrickHost.Current?.Find(request.OwnerPackageId);
            if (owner == null || owner.Status != BRICK_STATUS.RUNNING) return ForgeOperationResult.For(request, FORGE_OPERATION_STATUS.BLOCKED, "The installed owner is not observed running. Enable it through God and resolve its reported lifecycle state.");
            return null;
        }
        private static ForgeOperationResult Dispatch(ForgeOperationRequest request, bool execute)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            try
            {
                var operation = Discover(request.OwnerPackageId).SingleOrDefault(value => value.Id == request.OperationId);
                if (operation == null) return ForgeOperationResult.For(request, FORGE_OPERATION_STATUS.UNAVAILABLE, "This operation is not provided by the installed owner.");
                if (execute) { var blocked = Gate(request, operation); if (blocked != null) return blocked; }
                if (execute && operation.Execute == null) return ForgeOperationResult.For(request, FORGE_OPERATION_STATUS.BLOCKED, "Await ForgeOperations.ExecuteAsync for this owner operation.");
                var result = (execute ? operation.Execute : operation.Inspect)(request);
                return CheckResult(request, result);
            }
            catch (OperationCanceledException error) { return ForgeOperationResult.For(request, FORGE_OPERATION_STATUS.CANCELLED, error.Message, FORGE_VERIFICATION.UNKNOWN); }
            catch (Exception error) { return ForgeOperationResult.For(request, FORGE_OPERATION_STATUS.FAILED, error.GetBaseException().Message + (execute ? " The owner may have made changes before failure; rollback is not implied." : "")); }
        }
    }
}
