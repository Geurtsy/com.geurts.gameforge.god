// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor
{
    public enum FORGE_AUTHORING_SEVERITY { INFORMATION, WARNING, ERROR }
    /// <summary>Stable machine-readable diagnosis shared by authoring APIs and their views.</summary>
    public sealed class ForgeAuthoringIssue
    {
        public string Code { get; }
        public FORGE_AUTHORING_SEVERITY Severity { get; }
        public UnityEngine.Object Context { get; }
        public string Message { get; }
        public string Action { get; }
        /// <summary>Creates an authoring issue with a stable code and a suggested remedy.</summary>
        /// <param name="code">The identifying issue code.</param>
        /// <param name="message">The message to show the author.</param>
        /// <param name="action">The suggested corrective action.</param>
        /// <param name="context">The associated Unity object, when known.</param>
        /// <param name="severity">The finding severity.</param>
        public ForgeAuthoringIssue(string code, string message, string action, UnityEngine.Object context = null, FORGE_AUTHORING_SEVERITY severity = FORGE_AUTHORING_SEVERITY.ERROR)
        { Code = code; Message = message; Action = action; Context = context; Severity = severity; }
        /// <summary>Returns the current result&apos;s readable detail without performing another operation.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public override string ToString() => Message + " " + Action;
    }
    /// <summary>Records actual created, reused and changed objects with shared actionable authoring issues.</summary>
    public sealed class ForgeAuthoringResult
    {
        public readonly List<UnityEngine.Object> Created = new List<UnityEngine.Object>();
        public readonly List<UnityEngine.Object> Reused = new List<UnityEngine.Object>();
        public readonly List<UnityEngine.Object> Changed = new List<UnityEngine.Object>();
        public readonly List<ForgeAuthoringIssue> Issues = new List<ForgeAuthoringIssue>();
        public bool Succeeded => Issues.All(issue => issue.Severity != FORGE_AUTHORING_SEVERITY.ERROR);
    }
    /// <summary>Explicit caller-selected host, menu, route and catalogue inputs for the optional UI-owned Settings authoring bridge.</summary>
    public sealed class ForgeSettingsMenuRequest
    {
        public Component Host;
        public ScriptableObject Menu;
        public ScriptableObject Screen;
        public string ControlName;
        public ScriptableObject Action;
        public ScriptableObject Catalogue;
        public ScriptableObject Appearance;
        public string ScreenId = "auto_settings_menu";
        public bool ReplaceSelectedRoute;
    }
    /// <summary>Frozen Settings menu review with proposed changes, blocking issues and the fingerprint required at commit.</summary>
    public sealed class ForgeSettingsMenuReview
    {
        public string Fingerprint;
        public readonly List<string> Changes = new List<string>();
        public readonly List<ForgeAuthoringIssue> Issues = new List<ForgeAuthoringIssue>();
        public bool CanCommit => Issues.All(issue => issue.Severity != FORGE_AUTHORING_SEVERITY.ERROR);
    }
    /// <summary>Identifies an existing authored menu control and its owning screen for a Settings connection review.</summary>
    public sealed class ForgeSettingsMenuControl
    {
        public ScriptableObject Screen;
        public string Name;
        public string Label;
    }
    public interface IForgeSettingsPreviewView : IDisposable { VisualElement Root { get; } }
    /// <summary>Optional UI-owned Editor implementation; neither Settings nor God references a peer package assembly.</summary>
    public interface IForgeSettingsMenuAuthoring
    {
        int ApiVersion { get; }
        Type HostType { get; }
        Type MenuType { get; }
        Type AppearanceType { get; }
        /// <summary>Returns the authored menu associated with the selected UI host without changing the host.</summary>
        /// <param name="host">Caller-supplied Component input selecting the host for this operation.</param>
        /// <returns>The ScriptableObject result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ScriptableObject MenuFor(Component host);
        /// <summary>Returns the authored appearance referenced by the selected menu without changing the asset.</summary>
        /// <param name="menu">Caller-supplied ScriptableObject input selecting the menu for this operation.</param>
        /// <returns>The ScriptableObject result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ScriptableObject AppearanceFor(ScriptableObject menu);
        /// <summary>Lists the existing authored menu controls eligible for a Settings connection without adding or rewiring controls.</summary>
        /// <param name="menu">Caller-supplied ScriptableObject input selecting the menu for this operation.</param>
        /// <returns>The IReadOnlyList&lt;ForgeSettingsMenuControl&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        IReadOnlyList<ForgeSettingsMenuControl> Controls(ScriptableObject menu);
        /// <summary>Inspects the supplied configuration through the owner&apos;s shared rules without committing authoring changes.</summary>
        /// <param name="request">Explicit selected inputs and arguments for this operation; no implicit project-wide scope is added.</param>
        /// <returns>The ForgeSettingsMenuReview result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeSettingsMenuReview Inspect(ForgeSettingsMenuRequest request);
        /// <summary>Revalidates the supplied review and applies only its explicitly selected authoring changes through the shared Undo boundary.</summary>
        /// <param name="request">Explicit selected inputs and arguments for this operation; no implicit project-wide scope is added.</param>
        /// <param name="review">Previously inspected changes and fingerprint, checked again before any commit.</param>
        /// <returns>The ForgeAuthoringResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeAuthoringResult Commit(ForgeSettingsMenuRequest request, ForgeSettingsMenuReview review);
        /// <summary>Creates an isolated Settings presentation using the supplied service, selection and appearance; the caller disposes its owned view.</summary>
        /// <param name="service">Existing registered service used by this view; creating the view does not enable its owner.</param>
        /// <param name="selection">Caller-supplied IReadOnlyList&lt;string&gt; input selecting the selection for this operation.</param>
        /// <param name="appearance">Caller-supplied ScriptableObject input selecting the appearance for this operation.</param>
        /// <returns>The IForgeSettingsPreviewView result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        IForgeSettingsPreviewView CreatePreview(IForgeSettingsService service, IReadOnlyList<string> selection, ScriptableObject appearance);
    }
    /// <summary>One read-only eligibility decision drives disabled states, messages and immediate pre-commit checks.</summary>
    public static class ForgeSettingsAuthoring
    {
        public const string SettingsId = "com.geurts.gameforge.settings";
        public const string UiId = "com.geurts.gameforge.userinterface";
        private static readonly Version MinimumSettingsVersion = new Version(0, 5, 0);
        private static readonly Version MinimumUiVersion = new Version(0, 11, 0);
        /// <summary>Inspects shared authoring conflicts and the required local foundation immediately before a configuration mutation.</summary>
        /// <returns>The actionable blocking issue, or null when the inspected conditions allow authoring.</returns>
        public static ForgeAuthoringIssue MutationIssue()
        {
            string reason = ForgeEditorOperations.MutationReason(BrickHost.GodId);
            return reason == null ? null : new ForgeAuthoringIssue("authoring_blocked", reason, "Resolve the reported condition and refresh the review before saving.");
        }
        /// <summary>Verifies the installed module version, saved enabled state and observed lifecycle without installing or enabling the package.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        /// <param name="minimum">Caller-supplied Version input selecting the minimum for this operation.</param>
        /// <returns>The actionable blocking issue, or null when the inspected conditions allow authoring.</returns>
        public static ForgeAuthoringIssue ModuleIssue(string id, Version minimum)
        {
            string label = id == SettingsId ? "Settings System" : id == UiId ? "UI Foundations" : "Game Forge God";
            try
            {
                var package = PackageInfo.GetAllRegisteredPackages().SingleOrDefault(item => item.name == id);
                if (package == null) return new ForgeAuthoringIssue("module_unavailable", label + " isn't installed.", "Install it through Game Forge God.");
                if (!Version.TryParse(package.version, out var version) || version < minimum) return new ForgeAuthoringIssue("module_incompatible", label + " needs version " + minimum + " or later.", "Update it manually through Game Forge God.");
                var store = new BrickSettingsStore(Path.Combine(Path.GetDirectoryName(Application.dataPath), "ProjectSettings/GeurtsGameForge"));
                var record = store.Read(id);
                string path = Path.Combine(store.Root, id + ".json");
                if (File.Exists(path))
                {
                    var enabled = new BrickSettingsRecord { enabled = true }; var disabled = new BrickSettingsRecord { enabled = false };
                    string json = File.ReadAllText(path); JsonUtility.FromJsonOverwrite(json, enabled); JsonUtility.FromJsonOverwrite(json, disabled);
                    if (enabled.enabled != disabled.enabled) throw new InvalidDataException("The saved module preference has no explicit enabled state.");
                }
                if (!record.enabled) return new ForgeAuthoringIssue("module_disabled", label + " is disabled.", "Enable it in Game Forge God.");
                if (BrickHost.Current?.Find(id)?.Status != BRICK_STATUS.RUNNING) return new ForgeAuthoringIssue("module_not_running", label + " is not observed running.", "Resolve its lifecycle status in Game Forge God.");
                return null;
            }
            catch (Exception error) { return new ForgeAuthoringIssue("module_unknown", label + " availability could not be verified: " + error.Message, "Check its saved module preferences in Game Forge God."); }
        }
        /// <summary>Resolves the optional UI-owned Settings bridge only after shared foundation and module eligibility checks.</summary>
        /// <param name="authoring">Caller-supplied IForgeSettingsMenuAuthoring input selecting the authoring for this operation.</param>
        /// <returns>The blocking issue, or null with a compatible authoring bridge assigned to the output parameter.</returns>
        public static ForgeAuthoringIssue MenuEligibility(out IForgeSettingsMenuAuthoring authoring) =>
            MenuEligibility(out authoring, out _);

        /// <summary>Observes setup and menu eligibility together using one current foundation and Settings check.</summary>
        /// <param name="authoring">The compatible UI bridge when menu authoring is available.</param>
        /// <param name="setupIssue">The setup blocker, or null when foundation and Settings checks pass.</param>
        /// <returns>The menu blocker, or null when the bridge is ready. Recheck immediately before an authoring mutation.</returns>
        public static ForgeAuthoringIssue MenuEligibility(out IForgeSettingsMenuAuthoring authoring, out ForgeAuthoringIssue setupIssue)
        {
            authoring = null;
            setupIssue = MutationIssue() ?? ModuleIssue(SettingsId, MinimumSettingsVersion);
            if (setupIssue != null) return setupIssue;
            var uiIssue = ModuleIssue(UiId, MinimumUiVersion);
            if (uiIssue != null) return uiIssue;
            try
            {
                var implementations = TypeCache.GetTypesDerivedFrom<IForgeSettingsMenuAuthoring>().Where(type => !type.IsAbstract && !type.IsInterface && PackageInfo.FindForAssembly(type.Assembly)?.name == UiId).ToArray();
                if (implementations.Length != 1) return new ForgeAuthoringIssue("editor_api_unavailable", "UI Foundations' Settings authoring API is missing or ambiguous.", "Install a compatible UI Foundations release.");
                authoring = (IForgeSettingsMenuAuthoring)Activator.CreateInstance(implementations[0]);
                if (authoring.ApiVersion == 1) return null;
            }
            catch (Exception error) { authoring = null; return new ForgeAuthoringIssue("editor_api_unavailable", error.Message, "Repair the compatible UI Foundations installation."); }
            authoring = null; return new ForgeAuthoringIssue("editor_api_incompatible", "UI Foundations' authoring API is incompatible.", "Update the cooperating packages through Game Forge God.");
        }
    }
}
