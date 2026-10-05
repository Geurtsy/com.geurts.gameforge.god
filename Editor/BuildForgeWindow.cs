// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using System.Threading;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Foundation and bootstrap status with recommendations supplied by trusted installed owners.</summary>
    public sealed class BuildForgeWindow : EditorWindow
    {
        private IDisposable _statusSubscription;
        private VisualElement _body;
        private HelpBox _result;
        private CatalogueService _catalogue;
        private CancellationTokenSource _lifetime;
        private bool _running;
        private static bool EditorBusy => EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
            EditorApplication.isUpdating || EditorUtility.scriptCompilationFailed || BuildPipeline.isBuildingPlayer ||
            PackageOperations.instance.Busy || CommandmentsIntegration.IsBusy || DeveloperConsoleSetup.Busy || BuildForgeSetup.Busy;

        /// <summary>Opens the read-only overview. No acquisition, initializer or optional tool operation runs on opening.</summary>
        public static void ShowWindow()
        {
            var window = ForgeEditorTheme.OpenWindow<BuildForgeWindow>(new Vector2(520, 420));
            window.titleContent = new GUIContent("Build Forge");
        }
        private void OnEnable()
        {
            _lifetime = new CancellationTokenSource();
            _catalogue = new CatalogueService();
            _catalogue.LoadLocal();
            _catalogue.Changed += ApplyStatus;
            _statusSubscription = BuildForgeStatus.Subscribe(ApplyStatus);
            CommandmentsIntegration.Changed += RequestRefresh;
        }
        private void OnDisable()
        {
            _statusSubscription?.Dispose(); _statusSubscription = null;
            CommandmentsIntegration.Changed -= RequestRefresh;
            if (_catalogue != null) _catalogue.Changed -= ApplyStatus;
            _lifetime?.Cancel(); _lifetime?.Dispose(); _lifetime = null;
        }
        private void OnFocus() => RequestRefresh();
        private void RequestRefresh() => BuildForgeStatus.RequestRefresh();
        private void RefreshOwners() { ForgeSetupRegistry.Refresh(); RequestRefresh(); }
        public void CreateGUI()
        {
            rootVisualElement.Clear();
            ForgeEditorTheme.ApplyToolkit(rootVisualElement);
            var scroll = new ScrollView { name = "forge-scroll" };
            rootVisualElement.Add(scroll);
            var page = new VisualElement(); page.AddToClassList("forge-page"); scroll.Add(page);
            page.Add(Wrapped("GEURTS  /  GAME FORGE", "forge-eyebrow"));
            page.Add(Wrapped("Build Forge", "forge-title"));
            page.Add(Wrapped("Review the foundation and bootstrap, then open the relevant tools supplied by your installed packages."));
            var help = new Foldout { text = "Help", value = false, name = "build-forge-help" };
            help.Add(Wrapped("First open Commandments and explicitly update its local content if missing or incompatible. Then select Set up BigBang bootstrap. This creates only the eight approved bootstrap folders and two saved scenes; it preserves authored scenes and build entries. For example, a new project can bootstrap without a console, Git repository or game design. Recommendations come from installed packages: open Diagnostics for the optional console or Angels for independent project tools. Disabled actions explain the prerequisite; no later action runs automatically."));
            page.Add(help);
            _body = new VisualElement(); page.Add(_body);
            _result = new HelpBox("", HelpBoxMessageType.Info) { name = "setup-result" }; _result.style.display = DisplayStyle.None; page.Add(_result);
            ApplyStatus();
        }
        private static Label Wrapped(string text, string className = null)
        {
            var label = new Label(text); label.style.whiteSpace = WhiteSpace.Normal;
            if (className != null) label.AddToClassList(className);
            return label;
        }
        private static VisualElement Card(VisualElement parent, string heading, string detail, string name)
        {
            var card = new VisualElement { name = name }; card.AddToClassList("forge-card");
            card.Add(Wrapped(heading, "forge-card-title")); card.Add(Wrapped(detail)); parent.Add(card); return card;
        }
        private void ApplyStatus()
        {
            if (_body == null || this == null) return;
            _body.Clear();
            if (ForgeLog.CaptureFailure != null) _body.Add(new HelpBox("Diagnostics capture failed: " + ForgeLog.CaptureFailure, HelpBoxMessageType.Error));
            foreach (string issue in BrickHost.DiscoveryIssues) _body.Add(new HelpBox(issue, HelpBoxMessageType.Error));
            if (BrickHost.Current?.ObserverFailure != null) _body.Add(new HelpBox(BrickHost.Current.ObserverFailure, HelpBoxMessageType.Error));
            var foundation = BuildForgeStatus.Foundation;
            bool current = BuildForgeStatus.IsCurrent;
            var local = Card(_body, "Local Commandments · " + (!current ? "Not checked" : foundation.Ready ? "Ready" : "Needs attention"),
                current ? foundation.Reason : BuildForgeStatus.WaitingReason ?? "Waiting for local verification.", "foundation-status");
            local.Add(new Button(CommandmentsIntegration.OpenWindow) { text = "Open Commandments", name = "open-commandments" });
            var bootstrap = BuildForgeStatus.Steps[0];
            var boot = Card(_body, "BigBang bootstrap · " + (!current ? "Not checked" : bootstrap.Complete ? "Ready" : "Needs setup"), bootstrap.Detail, "setup-step-0");
            var tick = new Toggle("Saved bootstrap verified") { name = "step-tick-0" }; tick.SetValueWithoutNotify(current && bootstrap.Complete); tick.SetEnabled(false); boot.Add(tick);
            var action = new Button(RunBootstrap) { text = _running ? "Setting up bootstrap…" : "Set up BigBang bootstrap", name = "step-action-0" };
            action.SetEnabled(!_running && !EditorBusy && current && foundation.Ready); boot.Add(action);
            var refresh = new Button(RefreshOwners) { text = "Recheck local setup and installed owners", name = "recheck-setup" }; refresh.SetEnabled(!_running && !EditorBusy); _body.Add(refresh);
            if (current && !EditorBusy && !_running)
            {
                var steps = ForgeSetupRegistry.ReadSteps();
                foreach (var step in steps.Where(item => item.OwnerPackageId != BrickHost.GodId))
                {
                    var result = ForgeSetupRegistry.Inspect(step, steps, foundation);
                    if (result.Status == FORGE_SETUP_STATUS.NOT_APPLICABLE) continue;
                    var card = Card(_body, step.Label + " · " + result.Status.ToString().Replace('_', ' '), result.Detail + "\nOwner: " + step.OwnerPackageId, "recommendation-" + step.Id);
                    card.Add(new Button(step.OpenOwner) { text = "Open owning tool", name = "owner-" + step.Id });
                }
                foreach (string issue in ForgeSetupRegistry.Issues) _body.Add(new HelpBox(issue, HelpBoxMessageType.Error));
                if (steps.Count == 1) _body.Add(Wrapped("No optional setup owners are installed. Discover packages in God when you need them."));
            }
            var catalogue = Card(_body, "Discover optional packages", _catalogue?.Message ?? "Catalogue not loaded.", "catalogue-guidance");
            var online = new Button(RefreshCatalogue) { text = "Refresh catalogue online", name = "refresh-catalogue" };
            online.SetEnabled(!_running && !EditorBusy && _catalogue?.Busy != true); catalogue.Add(online);
            catalogue.Add(new Button(BrickManagerWindow.Open) { text = "Open God package dashboard" });
            _body.Add(Wrapped("Foundation readiness covers God, compatible local Commandments and bootstrap. Each optional tool reports its own status."));
        }
        private async void RefreshCatalogue()
        {
            if (EditorBusy || _catalogue == null || _catalogue.Busy) return;
            await _catalogue.Refresh(_lifetime.Token);
            if (this != null) ApplyStatus();
        }
        private async void RunBootstrap()
        {
            if (_running || EditorBusy) return;
            _running = true; ApplyStatus();
            try { ShowResult(await BuildForgeSetup.SetupScenesAsync(), false); }
            catch (Exception error) { ShowResult(error.Message, true); }
            finally { _running = false; RequestRefresh(); if (this != null) ApplyStatus(); }
        }
        private void ShowResult(string message, bool failed)
        {
            if (this == null || _result == null) return;
            _result.text = message; _result.messageType = failed ? HelpBoxMessageType.Error : HelpBoxMessageType.Info; _result.style.display = DisplayStyle.Flex;
        }
    }
}
