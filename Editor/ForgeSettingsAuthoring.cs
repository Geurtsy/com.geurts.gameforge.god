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
        public ForgeAuthoringIssue(string code, string message, string action, UnityEngine.Object context = null, FORGE_AUTHORING_SEVERITY severity = FORGE_AUTHORING_SEVERITY.ERROR)
        { Code = code; Message = message; Action = action; Context = context; Severity = severity; }
        public override string ToString() => Message + " " + Action;
    }
    public sealed class ForgeAuthoringResult
    {
        public readonly List<UnityEngine.Object> Created = new List<UnityEngine.Object>();
        public readonly List<UnityEngine.Object> Reused = new List<UnityEngine.Object>();
        public readonly List<UnityEngine.Object> Changed = new List<UnityEngine.Object>();
        public readonly List<ForgeAuthoringIssue> Issues = new List<ForgeAuthoringIssue>();
        public bool Succeeded => Issues.All(issue => issue.Severity != FORGE_AUTHORING_SEVERITY.ERROR);
    }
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
    public sealed class ForgeSettingsMenuReview
    {
        public string Fingerprint;
        public readonly List<string> Changes = new List<string>();
        public readonly List<ForgeAuthoringIssue> Issues = new List<ForgeAuthoringIssue>();
        public bool CanCommit => Issues.All(issue => issue.Severity != FORGE_AUTHORING_SEVERITY.ERROR);
    }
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
        ScriptableObject MenuFor(Component host);
        ScriptableObject AppearanceFor(ScriptableObject menu);
        IReadOnlyList<ForgeSettingsMenuControl> Controls(ScriptableObject menu);
        ForgeSettingsMenuReview Inspect(ForgeSettingsMenuRequest request);
        ForgeAuthoringResult Commit(ForgeSettingsMenuRequest request, ForgeSettingsMenuReview review);
        IForgeSettingsPreviewView CreatePreview(IForgeSettingsService service, IReadOnlyList<string> selection, ScriptableObject appearance);
    }
    /// <summary>One read-only eligibility decision drives disabled states, messages and immediate pre-commit checks.</summary>
    public static class ForgeSettingsAuthoring
    {
        public const string SettingsId = "com.geurts.gameforge.settings";
        public const string UiId = "com.geurts.gameforge.userinterface";
        public static ForgeAuthoringIssue MutationIssue()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return new ForgeAuthoringIssue("play_transition", "Authoring is paused during Play Mode.", "Return to Edit Mode to save setup.");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return new ForgeAuthoringIssue("editor_busy", "Unity is importing or compiling.", "Wait for Unity to finish, then refresh the review.");
            return null;
        }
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
                return null;
            }
            catch (Exception error) { return new ForgeAuthoringIssue("module_unknown", label + " availability could not be verified: " + error.Message, "Check its saved module preferences in Game Forge God."); }
        }
        public static ForgeAuthoringIssue MenuEligibility(out IForgeSettingsMenuAuthoring authoring)
        {
            authoring = null;
            var issue = MutationIssue() ?? ModuleIssue(SettingsId, new Version(0, 5, 0)) ?? ModuleIssue(UiId, new Version(0, 11, 0));
            if (issue != null) return issue;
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
