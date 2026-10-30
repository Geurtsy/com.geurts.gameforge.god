// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>God-owned offline view; all mutation actions use the shared service.</summary>
    internal sealed class CommandmentsWindow : EditorWindow
    {
        internal bool EmbeddedInGod;
        internal Action<string> EmbeddedNavigation;
        private Label _status, _versions, _unavailable, _downloadSize, _estimate;
        private Button _check, _update;
        private Toggle _module;
        private TextField _document;
        private bool _drawing;
        private Foldout _updateSection;
        private Image _updateIcon;
        private ForgeProgressBar _progress;

        [MenuItem("Tools/Geurts Game Forge/Commandments")]
#if !GEURTS_LEGACY_COMPANION
        [MenuItem("Tools/Geurts Game Forge/Commandments Companion")]
        [MenuItem("Tools/Geurts Game Forge/Documentation Companion")]
        [MenuItem("Tools/Geurts Game Forge/Documentation")]
#endif
        internal static void ShowWindow() => ForgeEditorTheme.OpenWindow<CommandmentsWindow>(new Vector2(540, 560), "Commandments · God").Show();

        private void OnEnable()
        {
            titleContent = new GUIContent("Commandments · God");
            CommandmentsIntegration.Changed -= Refresh;
            CommandmentsIntegration.Changed += Refresh;
        }
        private void OnDisable() => CommandmentsIntegration.Changed -= Refresh;

        internal void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear(); ForgeEditorTheme.ApplyToolkit(root);
            _progress = new ForgeProgressBar { name = "commandments_pinned_progress" }; root.Add(_progress);
            _downloadSize = Text(""); _downloadSize.name = "commandments_download_size";
            _downloadSize.style.marginTop = 8; _downloadSize.style.marginBottom = 0;
            _progress.Add(_downloadSize);
            var scroll = new ScrollView { name = "commandments_scroll" };
            scroll.style.flexGrow = 1; root.Add(scroll);
            scroll.style.paddingLeft = scroll.style.paddingRight = 16;
            scroll.style.paddingTop = scroll.style.paddingBottom = 16;
            var title = Text("Geurts Game Forge Commandments"); title.AddToClassList("forge-title"); scroll.Add(title);
            scroll.Add(Text("Read local guidance or explicitly update it from the authoritative repository. These tools are included in God."));
            _module = new Toggle("Commandments enabled") { name = "commandments_enabled" };
            _module.RegisterValueChangedCallback(evt => Run(() => CommandmentsIntegration.SetModuleEnabled(evt.newValue)));
            scroll.Add(_module);
            _status = Text(""); _status.name = "commandments_status"; scroll.Add(_status);
            _unavailable = Text(""); _unavailable.name = "commandments_unavailable"; scroll.Add(_unavailable);
            var card = new Foldout { name = "commandments_update_card", value = true, viewDataKey = "ForgeCommandmentsUpdate" }; card.AddToClassList("forge-card"); scroll.Add(card);
            _updateSection = card; _updateIcon = AddHeaderIcon(card);
            _versions = Text(""); _versions.name = "commandments_versions"; card.Add(_versions);
            card.Add(new Button(() => Run(CommandmentsIntegration.RefreshLocalSourceInformation))
                { text = "Refresh local source information (offline)", name = "commandments_refresh_local" });
            _estimate = Text(""); _estimate.name = "commandments_download_estimate"; card.Add(_estimate);
            _check = new Button(() => EditorApplication.delayCall += Check) { text = "Check for Commandments updates", name = "commandments_check" };
            _update = new Button(() => EditorApplication.delayCall += () => Run(CommandmentsIntegration.UpdateCommandments))
                { text = DocumentationPackageConstants.UpdateActionLabel, name = "commandments_update" };
            _check.style.minHeight = _update.style.minHeight = 32;
            card.Add(_check); card.Add(_update);
            card.Add(Text("Opening or restoring this view starts no network work. A package update does not update this content. Local file integrity is not certified by a commit match."));
            var reader = new Foldout { text = "Read local Commandments · Information · document integrity not checked", value = false, name = "commandments_reader", viewDataKey = "ForgeCommandmentsReader" };
            reader.AddToClassList("forge-card"); AddHeaderIcon(reader).image = ForgeAuthoringPresentation.Icon(FORGE_AUTHORING_SEVERITY.INFORMATION);
            var path = new TextField("Document") { value = "AI_READ_FIRST.md", name = "commandments_document_path" };
            reader.Add(path);
            reader.Add(new Button(() => Run(() => _document.value = CommandmentsIntegration.ReadLocalDocument(path.value)))
                { text = "Read selected document", name = "commandments_read" });
            _document = new TextField { multiline = true, isReadOnly = true, name = "commandments_document" };
            _document.style.minHeight = 220; _document.style.whiteSpace = WhiteSpace.Normal;
            reader.Add(_document); scroll.Add(reader);
            var source = new Foldout { text = "Source and exact update targets · Information", value = false, viewDataKey = "ForgeCommandmentsSource" };
            source.AddToClassList("forge-card"); AddHeaderIcon(source).image = ForgeAuthoringPresentation.Icon(FORGE_AUTHORING_SEVERITY.INFORMATION);
            source.Add(Text(DocumentationPackageConstants.RepositoryUrl));
            source.Add(Text(DocumentationPackageConstants.BuildConfirmationMessage()));
            source.Add(Text("AI tools must support the native route files or explicitly read AI_READ_FIRST.md and its manifest. Local Markdown remains readable without God."));
            scroll.Add(source);
            var setup = new Button(() => EditorApplication.delayCall += () =>
            {
                if (this == null) return;
                if (EmbeddedInGod && EmbeddedNavigation != null) EmbeddedNavigation(BrickHost.GodId);
                else EditorApplication.ExecuteMenuItem("Tools/Geurts Game Forge/Build Forge");
            }) { text = "Open Build Forge", name = "commandments_setup" };
            scroll.Add(setup);
            var help = new Foldout { text = "Help · Commandments updates", value = false, name = "commandments_help", viewDataKey = "ForgeCommandmentsHelp" };
            help.AddToClassList("forge-card");
            help.Add(Text("Use Check to compare the official source with the recorded installed commit. Use Update and confirm its four named targets to acquire content. Odin Inspector and Quantum Console are required for these tools. Use Read local Commandments for offline guidance."));
            help.Add(Text("The bar measures archive download bytes when a total is supplied. Otherwise it animates and shows bytes received; the exact archive size appears when downloading ends. Extraction, validation and installation have their own stages. A completed download does not mean the content update succeeded: read its final status."));
            help.Add(Text("Check requests size metadata for its exact candidate without downloading an archive. If the server omits download length, a complete source-file total may be shown instead. Embedded archives count as stored files. Neither figure predicts installed disk allocation or temporary space. Update resolves the source again after confirmation."));
            scroll.Add(help);
            // Local version is presentation only. No networking, target validation or content mutation.
            CommandmentsIntegration.RefreshLocalSourceInformation();
            Refresh();
        }

        private static Label Text(string text) => new Label(text) { style = { whiteSpace = WhiteSpace.Normal, marginBottom = 8 } };
        private static Image AddHeaderIcon(Foldout section)
        {
            var header = section.Q<Toggle>(); var label = header.Q<Label>(); if (label != null) { label.style.whiteSpace = WhiteSpace.Normal; label.style.flexShrink = 1; }
            var icon = new Image(); icon.style.width = 20; icon.style.height = 20; icon.style.marginRight = 6; header.Add(icon); return icon;
        }
        private async void Check()
        {
            if (this == null) return;
            try { await CommandmentsIntegration.CheckForUpdatesAsync(); }
            catch (Exception error) { ShowError(error); }
        }
        private void Run(Action action)
        {
            if (this == null) return;
            try { action(); }
            catch (Exception error) { ShowError(error); return; }
            Refresh();
        }
        private void ShowError(Exception error)
        {
            if (this == null) return;
            _status.text = "Error · " + error.Message;
            _status.style.color = ForgeEditorTheme.Error;
            _updateSection.text = "Content updates · Error"; _updateIcon.image = ForgeAuthoringPresentation.Icon(FORGE_AUTHORING_SEVERITY.ERROR);
        }
        private void Refresh()
        {
            if (this == null || _status == null || _drawing) return;
            _drawing = true;
            try
            {
                bool busy = CommandmentsIntegration.IsBusy;
                var download = CommandmentsIntegration.DownloadProgress;
                float? fraction = busy ? CommandmentsIntegration.Progress : download?.Fraction;
                string stage = busy ? ForgeProgressBar.DocumentationStage(CommandmentsIntegration.StatusMessage) :
                    download != null ? download.Complete ? "Archive download complete" : "Archive download stopped" :
                    CommandmentsIntegration.Failed ? "Commandments update failed" : "Commandments idle";
                _progress.SetProgress(fraction, stage, busy, CommandmentsIntegration.Failed ? ForgeEditorTheme.Error : ForgeEditorTheme.Green);
                _downloadSize.text = download?.SizeLabel ?? "";
                _downloadSize.style.display = download == null ? DisplayStyle.None : DisplayStyle.Flex;
                _module.SetValueWithoutNotify(CommandmentsIntegration.ModuleEnabled);
                _module.SetEnabled(CommandmentsIntegration.ModuleToggleUnavailableReason == null);
                _versions.text = DocumentationSourcePresentation.Identity(CommandmentsIntegration.SourceInformation) +
                    "\nEditor tools: God " + UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(CommandmentsWindow).Assembly)?.version;
                _estimate.text = DocumentationSourcePresentation.Estimate(CommandmentsIntegration.DownloadEstimate);
                _status.text = (CommandmentsIntegration.Failed ? "Error · " : "Information · ") + CommandmentsIntegration.StatusMessage;
                _status.style.color = CommandmentsIntegration.Failed ? ForgeEditorTheme.Error : ForgeEditorTheme.Text;
                string reason = CommandmentsIntegration.ActionUnavailableReason;
                _unavailable.text = reason == null ? "Information · Updates require confirmation for the four managed targets." : "Warning · " + reason;
                var severity = CommandmentsIntegration.Failed ? FORGE_AUTHORING_SEVERITY.ERROR : reason != null ? FORGE_AUTHORING_SEVERITY.WARNING : FORGE_AUTHORING_SEVERITY.INFORMATION;
                _updateSection.text = "Content updates · " + ForgeAuthoringPresentation.SeverityLabel(severity) + " · local integrity not checked";
                _updateIcon.image = ForgeAuthoringPresentation.Icon(severity);
                _unavailable.style.color = reason == null ? ForgeEditorTheme.Muted : ForgeEditorTheme.Warning;
                _check.SetEnabled(reason == null); _update.SetEnabled(reason == null);
            }
            finally { _drawing = false; }
        }
    }
}
