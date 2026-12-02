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
        /// <summary>Loads the local catalogue and binds the setup window to its status and documentation updates.</summary>
        private void OnEnable()
        {
            _lifetime = new CancellationTokenSource();
            _catalogue = new CatalogueService();
            _catalogue.LoadLocal();
            _catalogue.Changed += ApplyStatus;
            _statusSubscription = BuildForgeStatus.Subscribe(ApplyStatus);
            CommandmentsIntegration.Changed += RequestRefresh;
        }
        /// <summary>Detaches status listeners and cancels work owned by the closing setup window.</summary>
        private void OnDisable()
        {
            _statusSubscription?.Dispose(); _statusSubscription = null;
            CommandmentsIntegration.Changed -= RequestRefresh;
            if (_catalogue != null) _catalogue.Changed -= ApplyStatus;
            _lifetime?.Cancel(); _lifetime?.Dispose(); _lifetime = null;
        }
        /// <summary>Requests a status refresh when the setup window gains focus.</summary>
        private void OnFocus() => RequestRefresh();
        /// <summary>Asks the shared setup status service to refresh its observations.</summary>
        private void RequestRefresh() => BuildForgeStatus.RequestRefresh();
        /// <summary>Refreshes setup contributor discovery and queues a new status observation.</summary>
        private void RefreshOwners() { ForgeSetupRegistry.Refresh(); RequestRefresh(); }
        /// <summary>Constructs this owner&apos;s Editor controls and binds their supported explicit actions and current status.</summary>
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
            var key = Wrapped("Red: Action required  ·  Orange: Waiting / checking  ·  Green: Verified ready", "forge-secondary");
            key.name = "setup-status-key"; page.Add(key);
            var help = new Foldout { text = "Help", value = false, name = "build-forge-help" };
            help.Add(Wrapped("First open Commandments and explicitly update its local content if missing or incompatible. Then select Set up BigBang bootstrap. This creates only the eight approved bootstrap folders and two saved scenes; it preserves authored scenes and build entries. For example, a new project can bootstrap without a console, Git repository or game design. Recommendations come from installed packages: open Diagnostics for the optional console or Angels for independent project tools. Disabled actions explain the prerequisite; no later action runs automatically."));
            page.Add(help);
            _body = new VisualElement(); page.Add(_body);
            _result = new HelpBox("", HelpBoxMessageType.Info) { name = "setup-result" }; _result.style.display = DisplayStyle.None; page.Add(_result);
            ApplyStatus();
        }
        /// <summary>Creates a selectable label that wraps within the setup window.</summary>
        /// <param name="text">The text to present.</param>
        /// <param name="className">An optional visual style class.</param>
        /// <returns>The configured label.</returns>
        private static Label Wrapped(string text, string className = null)
        {
            var label = new Label(text) { enableRichText = false }; label.style.whiteSpace = WhiteSpace.Normal;
            label.style.flexShrink = 0; label.style.minWidth = 0; label.style.marginBottom = ForgeEditorTheme.RowGap; label.selection.isSelectable = true;
            if (className != null) label.AddToClassList(className);
            return label;
        }
        // Reuse BigBang's border geometry and canonical theme colours for setup states.
        /// <summary>Maps setup readiness to the shared Editor status palette.</summary>
        /// <param name="status">The setup readiness value.</param>
        /// <returns>The color for the readiness state.</returns>
        private static Color StatusColor(FORGE_SETUP_STATUS status) => status == FORGE_SETUP_STATUS.READY ? ForgeEditorTheme.Green :
            status == FORGE_SETUP_STATUS.UNKNOWN || status == FORGE_SETUP_STATUS.IN_PROGRESS
                ? Color.Lerp(ForgeEditorTheme.Error, ForgeEditorTheme.Warning, 0.5f) : ForgeEditorTheme.Error;
        /// <summary>Translates a setup readiness value into a user-facing status caption.</summary>
        /// <param name="status">The setup readiness value.</param>
        /// <returns>The display text for the state.</returns>
        private static string StatusCaption(FORGE_SETUP_STATUS status)
        {
            switch (status)
            {
                case FORGE_SETUP_STATUS.READY: return "Verified ready";
                case FORGE_SETUP_STATUS.UNKNOWN: return "Not checked / waiting";
                case FORGE_SETUP_STATUS.IN_PROGRESS: return "Working";
                case FORGE_SETUP_STATUS.AVAILABLE: return "Optional action available";
                case FORGE_SETUP_STATUS.BLOCKED: return "Blocked";
                case FORGE_SETUP_STATUS.DISABLED: return "Module disabled";
                case FORGE_SETUP_STATUS.FAILED: return "Failed";
                default: return "Action required";
            }
        }
        /// <summary>Creates a setup status callout with the supplied message and accent.</summary>
        /// <param name="message">The status message.</param>
        /// <param name="color">The accent color.</param>
        /// <param name="failed">Whether to display error severity.</param>
        /// <param name="name">The element name for lookup.</param>
        /// <returns>The configured status callout.</returns>
        private static HelpBox StatusBox(string message, Color color, bool failed, string name)
        {
            var box = new HelpBox(message, failed ? HelpBoxMessageType.Error : HelpBoxMessageType.Info) { name = name };
            box.style.flexShrink = 0; box.style.borderLeftWidth = 4; box.style.borderLeftColor = color;
            return box;
        }
        /// <summary>Adds a bordered setup card with a heading, detail and current readiness state.</summary>
        /// <param name="parent">The parent container.</param>
        /// <param name="heading">The card heading.</param>
        /// <param name="detail">The descriptive text.</param>
        /// <param name="name">The element name for lookup.</param>
        /// <param name="status">The setup state used to style and label the card.</param>
        /// <returns>The attached card.</returns>
        private static VisualElement Card(VisualElement parent, string heading, string detail, string name, FORGE_SETUP_STATUS status)
        {
            Color color = StatusColor(status);
            var card = new VisualElement { name = name }; card.AddToClassList("forge-card");
            card.style.flexShrink = 0;
            card.style.borderTopWidth = card.style.borderRightWidth = card.style.borderBottomWidth = 2;
            card.style.borderLeftWidth = 4;
            card.style.borderTopColor = card.style.borderRightColor = card.style.borderBottomColor = card.style.borderLeftColor = color;
            card.Add(Wrapped(heading, "forge-card-title"));
            card.Add(StatusBox(StatusCaption(status) + ": " + detail, color, status == FORGE_SETUP_STATUS.FAILED,
                name + "-status"));
            parent.Add(card); return card;
        }
        /// <summary>Rebuilds the setup view from the shared status snapshot and reports current discovery or diagnostics failures.</summary>
        private void ApplyStatus()
        {
            if (_body == null || this == null) return;
            _body.Clear();
            if (ForgeLog.CaptureFailure != null) _body.Add(new HelpBox("Diagnostics capture failed: " + ForgeLog.CaptureFailure, HelpBoxMessageType.Error));
            foreach (string issue in BrickHost.DiscoveryIssues) _body.Add(new HelpBox(issue, HelpBoxMessageType.Error));
            if (BrickHost.Current?.ObserverFailure != null) _body.Add(new HelpBox(BrickHost.Current.ObserverFailure, HelpBoxMessageType.Error));
            var foundation = BuildForgeStatus.Foundation;
            bool current = BuildForgeStatus.IsCurrent;
            var local = Card(_body, "1. Local Commandments",
                current ? foundation.Reason + (!foundation.Ready ? " Open Commandments to acquire or repair the local content." : "") :
                    BuildForgeStatus.WaitingReason ?? "Waiting for local verification. Recheck local setup if this persists.", "foundation-status",
                !current ? FORGE_SETUP_STATUS.UNKNOWN : foundation.Ready ? FORGE_SETUP_STATUS.READY : FORGE_SETUP_STATUS.NEEDS_ACTION);
            local.Add(new Button(CommandmentsIntegration.OpenWindow) { text = "Open Commandments", name = "open-commandments" });
            var bootstrap = BuildForgeStatus.Steps[0];
            string bootReason = _running ? "Setting up the saved bootstrap. Wait for completion and local verification." :
                !current ? BuildForgeStatus.WaitingReason ?? "Waiting for local verification before setup is available." :
                !foundation.Ready ? bootstrap.Detail + " Open Commandments and make the local foundation ready before running bootstrap setup." :
                EditorBusy ? BuildForgeStatus.ReadWaitingReason() ?? "Wait for the current Unity operation to finish." :
                bootstrap.Detail + (!bootstrap.Complete ? " Select Set up BigBang bootstrap to create or repair the required setup." : "");
            var boot = Card(_body, "2. BigBang bootstrap", bootReason, "setup-step-0",
                _running ? FORGE_SETUP_STATUS.IN_PROGRESS : !current ? FORGE_SETUP_STATUS.UNKNOWN :
                bootstrap.Complete ? FORGE_SETUP_STATUS.READY : FORGE_SETUP_STATUS.NEEDS_ACTION);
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
                    var card = Card(_body, step.Label + " · " + result.Status.ToString().Replace('_', ' '), result.Detail + "\nOwner: " + step.OwnerPackageId + ". Open the owning tool for its controls and next steps.", "recommendation-" + step.Id, result.Status);
                    card.Add(new Button(step.OpenOwner) { text = "Open owning tool", name = "owner-" + step.Id });
                }
                foreach (string issue in ForgeSetupRegistry.Issues) _body.Add(new HelpBox(issue, HelpBoxMessageType.Error));
                if (steps.Count == 1) _body.Add(Wrapped("No optional setup owners are installed. Discover packages in God when you need them."));
            }
            var catalogue = Card(_body, "Discover optional packages", (_catalogue?.Message ?? "Catalogue not loaded.") +
                " Refresh explicitly to check online; optional packages are never required for foundation readiness.", "catalogue-guidance",
                _catalogue?.Failed == true ? FORGE_SETUP_STATUS.FAILED : _catalogue?.Busy == true ? FORGE_SETUP_STATUS.IN_PROGRESS :
                _catalogue?.Progress == 1 ? FORGE_SETUP_STATUS.READY : FORGE_SETUP_STATUS.UNKNOWN);
            var online = new Button(RefreshCatalogue) { text = "Refresh catalogue online", name = "refresh-catalogue" };
            online.SetEnabled(!_running && !EditorBusy && _catalogue?.Busy != true); catalogue.Add(online);
            catalogue.Add(new Button(BrickManagerWindow.Open) { text = "Open God package dashboard" });
            _body.Add(Wrapped("Foundation readiness covers God, compatible local Commandments and bootstrap. Each optional tool reports its own status."));
        }
        /// <summary>Refreshes catalogue metadata when the Editor is available and redraws the status from the result.</summary>
        private async void RefreshCatalogue()
        {
            if (EditorBusy || _catalogue == null || _catalogue.Busy) return;
            await _catalogue.Refresh(_lifetime.Token);
            if (this != null) ApplyStatus();
        }
        /// <summary>Runs the Build Forge scene setup and refreshes readiness after the result is shown.</summary>
        private async void RunBootstrap()
        {
            if (_running || EditorBusy) return;
            _running = true; ApplyStatus();
            try { ShowResult(await BuildForgeSetup.SetupScenesAsync(), false); }
            catch (Exception error) { ShowResult(error.Message, true); }
            finally { _running = false; RequestRefresh(); if (this != null) ApplyStatus(); }
        }
        /// <summary>Shows the latest setup result in the existing callout.</summary>
        /// <param name="message">The result or failure message.</param>
        /// <param name="failed">Whether the operation failed.</param>
        private void ShowResult(string message, bool failed)
        {
            if (this == null || _result == null) return;
            _result.style.borderLeftWidth = 4; _result.style.borderLeftColor = failed ? ForgeEditorTheme.Error : ForgeEditorTheme.Green;
            _result.text = (failed ? "Failed: " : "Result: ") + message; _result.messageType = failed ? HelpBoxMessageType.Error : HelpBoxMessageType.Info; _result.style.display = DisplayStyle.Flex;
        }
    }
}
