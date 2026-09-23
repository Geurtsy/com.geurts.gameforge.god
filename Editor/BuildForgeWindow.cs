// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Explicit project setup with independently verified, repeatable steps.</summary>
    public sealed class BuildForgeWindow : EditorWindow
    {
        private readonly VisualElement[] _cards = new VisualElement[BuildForgeStatus.StepCount];
        private readonly Toggle[] _ticks = new Toggle[BuildForgeStatus.StepCount];
        private readonly Label[] _details = new Label[BuildForgeStatus.StepCount];
        private readonly Button[] _actions = new Button[BuildForgeStatus.StepCount];
        private bool _running;
        private IDisposable _statusSubscription;
        private Label _progress;
        private HelpBox _result;
        private HelpBox _busyNotice;
        private Button _next;
        private Button _refresh;
        private Button _console;
        private Button _documentation;
        private Button _importGameDesign;
        private Button _openGameDesign;
        private static string ProjectRoot => BuildForgeStatus.ProjectRoot;
        private bool Busy => _running || BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy ||
            DocumentationBridge.IsSetupBlocked || PackageOperations.instance.Busy || EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer;

        /// <summary>Opens setup without installing or changing project content.</summary>
        public static void ShowWindow()
        {
            var window = GetWindow<BuildForgeWindow>();
            window.titleContent = new GUIContent("Build Forge");
            window.minSize = new Vector2(580, 620);
            window.Show();
        }

        private void OnEnable()
        {
            _statusSubscription = BuildForgeStatus.Subscribe(ApplyStatus);
            EditorApplication.update += Tick;
        }

        private void OnDisable()
        {
            _statusSubscription?.Dispose();
            _statusSubscription = null;
            EditorApplication.update -= Tick;
        }

        private void OnFocus() => RequestRefresh();
        private void RequestRefresh() => BuildForgeStatus.RequestRefresh();

        /// <summary>Builds the setup checklist. Status checks never run from a repaint.</summary>
        public void CreateGUI()
        {
            rootVisualElement.Clear();
            ForgeEditorTheme.ApplyToolkit(rootVisualElement);
            var scroll = new ScrollView();
            scroll.style.paddingLeft = 22; scroll.style.paddingRight = 22;
            scroll.style.paddingTop = 18; scroll.style.paddingBottom = 18;
            rootVisualElement.Add(scroll);
            var eyebrow = new Label("GEURTS GAME FORGE") { name = "forge-eyebrow" };
            eyebrow.AddToClassList("forge-eyebrow");
            scroll.Add(eyebrow);
            var title = new Label("Build your forge");
            title.AddToClassList("forge-title");
            title.style.fontSize = 26; title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 6;
            scroll.Add(title);
            scroll.Add(Wrapped("Set up the project one step at a time. A tick means the installed files or scene setup have been verified."));
            _progress = new Label("Checking setup…") { name = "setup-progress" };
            _progress.style.marginTop = 14; _progress.style.marginBottom = 8;
            _progress.style.unityFontStyleAndWeight = FontStyle.Bold;
            scroll.Add(_progress);
            string[] titles = { "Install .gitignore", "Install Codex guide", "Create project folders", "Set up bootstrap scenes", "Game Design Context" };
            string[] buttons = { "Install .gitignore", "Choose folder and install", "Create folders", "Set up bootstrap", "Import primary Game Design Document" };
            for (int index = 0; index < titles.Length; index++)
            {
                int step = index;
                var card = new VisualElement { name = "setup-step-" + index };
                card.AddToClassList("forge-card");
                _cards[index] = card;
                // Reserve the border so verification never changes the card's layout.
                card.style.borderTopWidth = card.style.borderRightWidth = card.style.borderBottomWidth = card.style.borderLeftWidth = 2;
                card.style.borderTopColor = card.style.borderRightColor = card.style.borderBottomColor = card.style.borderLeftColor = ForgeEditorTheme.Border;
                card.style.paddingTop = 10; card.style.paddingBottom = 10;
                card.style.paddingLeft = 12; card.style.paddingRight = 12;
                card.style.marginBottom = 8;
                card.style.backgroundColor = ForgeEditorTheme.Panel;
                _ticks[index] = new Toggle((index + 1) + ". " + titles[index]) { name = "step-tick-" + index };
                _ticks[index].SetEnabled(false);
                _ticks[index].style.unityFontStyleAndWeight = FontStyle.Bold;
                card.Add(_ticks[index]);
                if (index == BuildForgeStatus.GameDesignStep)
                    card.Add(Wrapped("Import a Markdown (.md) document as the primary source of context about your game. GeurtsGameForgeDocumentation points to it through the project design manifest and remains the source of technical design guidance."));
                _details[index] = Wrapped("Waiting for verification…");
                _details[index].name = "step-detail-" + index;
                _details[index].style.marginTop = 5; _details[index].style.marginBottom = 7;
                card.Add(_details[index]);
                _actions[index] = new Button(() => RunStep(step)) { text = buttons[index], name = "step-action-" + index };
                _actions[index].style.alignSelf = Align.FlexStart;
                _actions[index].style.minHeight = 25;
                card.Add(_actions[index]);
                if (index == BuildForgeStatus.GameDesignStep)
                {
                    _importGameDesign = _actions[index];
                    _importGameDesign.name = "import-game-design";
                    _openGameDesign = new Button(OpenGameDesign) { text = "Open primary document", name = "open-game-design" };
                    _openGameDesign.style.alignSelf = Align.FlexStart;
                    _openGameDesign.style.minHeight = 25;
                    card.Add(_openGameDesign);
                    card.Add(Wrapped("Import another document to change the primary selection. Previously imported documents are preserved."));
                }
                scroll.Add(card);
            }
            _busyNotice = new HelpBox("Exit Play Mode, resolve script errors or missing required tools, and wait for imports, compilation or package operations to finish before setup.", HelpBoxMessageType.Info);
            scroll.Add(_busyNotice);
            _result = new HelpBox("", HelpBoxMessageType.Info) { name = "setup-result" };
            _result.style.display = DisplayStyle.None;
            scroll.Add(_result);
            var controls = new VisualElement(); controls.style.flexDirection = FlexDirection.Row;
            _next = new Button(RunNext) { text = "Start setup", name = "next-step" };
            _next.AddToClassList("forge-primary");
            _next.style.flexGrow = 1; _next.style.height = 32;
            _refresh = new Button(RequestRefresh) { text = "Recheck", name = "recheck-setup" };
            controls.Add(_next); controls.Add(_refresh); scroll.Add(controls);
            var extras = new Foldout { text = "Other setup tools", value = false };
            extras.style.marginTop = 12;
            extras.Add(Wrapped("Bootstrap setup includes Quantum Console. For another scene, use the separate console action below."));
            _console = new Button(DeveloperConsoleSetup.AddToScene) { text = "Add developer console to active scene" };
            _documentation = new Button(DocumentationBridge.OpenDocumentation) { text = "Open Documentation", name = "open-documentation" };
            extras.Add(_console); extras.Add(_documentation); scroll.Add(extras);
            RequestRefresh();
            ApplyStatus();
            UpdateControls();
        }

        private static Label Wrapped(string text)
        {
            var label = new Label(text);
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        private void Tick()
        {
            if (_progress == null) return;
            UpdateControls();
        }

        private void ApplyStatus()
        {
            if (_progress == null) return;
            for (int index = 0; index < BuildForgeStatus.StepCount; index++)
            {
                var step = BuildForgeStatus.Steps[index];
                bool complete = BuildForgeStatus.IsCurrent && step.Complete;
                _ticks[index].SetValueWithoutNotify(complete);
                _cards[index].EnableInClassList("setup-step-complete", complete);
                Color border = complete ? ForgeEditorTheme.Green : ForgeEditorTheme.Border;
                _cards[index].style.borderTopColor = _cards[index].style.borderRightColor =
                    _cards[index].style.borderBottomColor = _cards[index].style.borderLeftColor = border;
                _details[index].text = step.Detail;
            }
            _progress.text = BuildForgeStatus.ProgressText;
            UpdateControls();
        }

        private void UpdateControls()
        {
            bool busy = Busy;
            for (int index = 0; index < _actions.Length; index++)
                _actions[index]?.SetEnabled(!busy && (index == 1 || index == BuildForgeStatus.GameDesignStep || !BuildForgeStatus.IsCurrent || !BuildForgeStatus.Steps[index].Complete));
            int next = BuildForgeStatus.NextStep;
            _next.SetEnabled(!busy && next >= 0 && BuildForgeStatus.IsCurrent);
            _next.text = !DocumentationBridge.IsInstalled ? "Install Documentation first" : _running ? "Setting up…" : !BuildForgeStatus.IsCurrent ? "Checking setup…" : next < 0 ? "Setup complete" : "Run step " + (next + 1);
            _refresh.SetEnabled(!busy);
            _console.SetEnabled(!busy);
            _documentation.text = DocumentationBridge.IsInstalled ? "Open Documentation" : "Install Documentation in Game Forge God";
            _documentation.SetEnabled(!EditorApplication.isCompiling && !EditorApplication.isUpdating);
            _busyNotice.text = BuildForgeStatus.WaitingReason ?? "Exit Play Mode, resolve script errors or missing required tools, and wait for imports, compilation or package operations to finish before setup.";
            _importGameDesign.tooltip = busy
                ? "Wait for setup, imports, compilation, builds and package operations to finish, and exit Play Mode."
                : "Choose a .md file. Build Forge copies it into Docs/GameDesign and records it as the primary game context. Existing documents are preserved.";
            bool primaryAvailable = BuildForgeStatus.IsCurrent && BuildForgeStatus.Steps[BuildForgeStatus.GameDesignStep].Complete;
            _openGameDesign.SetEnabled(!busy && primaryAvailable);
            _openGameDesign.tooltip = busy ? _importGameDesign.tooltip : !primaryAvailable
                ? "Import a Markdown document, or restore the missing primary document, before opening it."
                : "Open " + BuildForgeStatus.PrimaryGameDesignPath;
            _busyNotice.style.display = busy && !_running ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void ImportGameDesign()
        {
            if (Busy) return;
            string source = EditorUtility.OpenFilePanel("Import primary Game Design Document (.md)", ProjectRoot, "md");
            if (string.IsNullOrEmpty(source)) { ShowResult("Game design document import cancelled.", false); return; }
            _running = true;
            UpdateControls();
            try
            {
                string path = BuildForgeGameDesign.Import(ProjectRoot, source);
                string message = "Primary game context: " + path + ". Technical design guidance remains in GeurtsGameForgeDocumentation.";
                GodLog.Info(message);
                ShowResult(message, false);
            }
            catch (Exception error)
            {
                GodLog.Warning("Game design import: " + error.Message);
                ShowResult(error.Message, true);
            }
            finally
            {
                _running = false;
                RequestRefresh();
                UpdateControls();
            }
        }

        private void OpenGameDesign()
        {
            if (Busy) return;
            if (!BuildForgeGameDesign.TryGetPrimary(ProjectRoot, out string path, out string detail))
            {
                RequestRefresh();
                ShowResult(detail, true);
                return;
            }
            EditorUtility.OpenWithDefaultApp(ForgeProjectLayout.SafePath(ProjectRoot, path));
        }

        private void RunNext()
        {
            int step = BuildForgeStatus.NextStep;
            if (step >= 0) RunStep(step);
        }

        private async void RunStep(int step)
        {
            if (Busy) return;
            if (step == BuildForgeStatus.GameDesignStep) { ImportGameDesign(); return; }
            _running = true;
            UpdateControls();
            try
            {
                string message;
                switch (step)
                {
                    case 0: message = BuildForgeFiles.InstallGitIgnore(ProjectRoot); break;
                    case 1:
                        string folder = EditorUtility.OpenFolderPanel("Choose where to install AGENTS.md", Path.GetDirectoryName(BuildForgeStatus.GuideTarget), "");
                        if (string.IsNullOrEmpty(folder)) { ShowResult("Codex guide installation cancelled.", false); return; }
                        string target = Path.Combine(folder, "AGENTS.md");
                        if (!DocumentationBridge.InstallCodexGuide(ProjectRoot, target)) { ShowResult("Codex guide installation cancelled.", false); return; }
                        BuildForgeStatus.SetGuideTarget(target);
                        message = "Installed and verified the Codex guide at " + target;
                        break;
                    case 2: message = BuildForgeSetup.CreateFolders(); break;
                    case 3: message = await BuildForgeSetup.SetupScenesAsync(); break;
                    default: throw new ArgumentOutOfRangeException(nameof(step));
                }
                GodLog.Info(message);
                ShowResult(message, false);
            }
            catch (Exception error)
            {
                GodLog.Warning("Build Forge: " + error.Message);
                ShowResult(error.Message, true);
            }
            finally
            {
                _running = false;
                BuildForgeStatus.RequestRefresh();
                // A closed window must not receive UI work; reopened windows verify from project state.
                if (this != null) UpdateControls();
            }
        }

        private void ShowResult(string message, bool failed)
        {
            if (this == null || _result == null) return;
            _result.text = message;
            _result.messageType = failed ? HelpBoxMessageType.Error : HelpBoxMessageType.Info;
            _result.EnableInClassList("forge-error", failed);
            _result.style.display = DisplayStyle.Flex;
            _result.schedule.Execute(() => _result.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(_result));
        }
    }
}
