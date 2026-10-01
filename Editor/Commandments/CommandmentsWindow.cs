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
        private Label _status, _versions, _unavailable;
        private Button _check, _update;
        private Toggle _module;
        private TextField _document;
        private bool _drawing;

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
            var scroll = new ScrollView { name = "commandments_scroll" };
            scroll.style.flexGrow = 1; root.Add(scroll);
            scroll.style.paddingLeft = scroll.style.paddingRight = 16;
            scroll.style.paddingTop = scroll.style.paddingBottom = 16;
            var title = Text("Geurts Game Forge Commandments"); title.AddToClassList("forge-title"); scroll.Add(title);
            scroll.Add(Text("Read local guidance or explicitly update it from the authoritative repository. These tools are included in God."));
            _module = new Toggle("Commandments enabled") { name = "commandments_enabled" };
            _module.RegisterValueChangedCallback(evt => Run(() => CommandmentsIntegration.SetModuleEnabled(evt.newValue)));
            scroll.Add(_module);
            var card = new VisualElement { name = "commandments_update_card" }; card.AddToClassList("forge-card"); scroll.Add(card);
            _versions = Text(""); _versions.name = "commandments_versions"; card.Add(_versions);
            _status = Text(""); _status.name = "commandments_status"; card.Add(_status);
            _unavailable = Text(""); _unavailable.name = "commandments_unavailable"; card.Add(_unavailable);
            _check = new Button(() => EditorApplication.delayCall += Check) { text = "Check for Commandments updates", name = "commandments_check" };
            _update = new Button(() => EditorApplication.delayCall += () => Run(CommandmentsIntegration.UpdateCommandments))
                { text = DocumentationPackageConstants.UpdateActionLabel, name = "commandments_update" };
            _check.style.minHeight = _update.style.minHeight = 32;
            card.Add(_check); card.Add(_update);
            card.Add(Text("Opening or restoring this view starts no network work. A package update does not update this content. Local file integrity is not certified by a commit match."));
            var reader = new Foldout { text = "Read local Commandments", value = false, name = "commandments_reader" };
            var path = new TextField("Document") { value = "AI_READ_FIRST.md", name = "commandments_document_path" };
            reader.Add(path);
            reader.Add(new Button(() => Run(() => _document.value = CommandmentsIntegration.ReadLocalDocument(path.value)))
                { text = "Read selected document", name = "commandments_read" });
            _document = new TextField { multiline = true, isReadOnly = true, name = "commandments_document" };
            _document.style.minHeight = 220; _document.style.whiteSpace = WhiteSpace.Normal;
            reader.Add(_document); scroll.Add(reader);
            var source = new Foldout { text = "Source and exact update targets", value = false };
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
            // Local version is presentation only. No networking, target validation or content mutation.
            DocumentationUpdaterController.Status.InstalledVersion = DocumentationUpdaterController.Service.ReadInstalledVersion();
            Refresh();
        }

        private static Label Text(string text) => new Label(text) { style = { whiteSpace = WhiteSpace.Normal, marginBottom = 8 } };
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
            _status.text = "Failed: " + error.Message;
            _status.style.color = ForgeEditorTheme.Error;
        }
        private void Refresh()
        {
            if (this == null || _status == null || _drawing) return;
            _drawing = true;
            try
            {
                _module.SetValueWithoutNotify(CommandmentsIntegration.ModuleEnabled);
                _module.SetEnabled(CommandmentsIntegration.ModuleToggleUnavailableReason == null);
                _versions.text = "Installed content: " + CommandmentsIntegration.InstalledVersion + "\nAvailable content: " + CommandmentsIntegration.AvailableVersion +
                    "\nEditor tools: God " + UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(CommandmentsWindow).Assembly)?.version;
                _status.text = (CommandmentsIntegration.Failed ? "Failed: " : "") + CommandmentsIntegration.StatusMessage;
                _status.style.color = CommandmentsIntegration.Failed ? ForgeEditorTheme.Error : ForgeEditorTheme.Text;
                string reason = CommandmentsIntegration.ActionUnavailableReason;
                _unavailable.text = reason ?? "Updates require confirmation for the four managed targets.";
                _unavailable.style.color = reason == null ? ForgeEditorTheme.Muted : ForgeEditorTheme.Warning;
                _check.SetEnabled(reason == null); _update.SetEnabled(reason == null);
            }
            finally { _drawing = false; }
        }
    }
}
