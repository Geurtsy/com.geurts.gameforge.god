// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.UIElements;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Readable package information when an installed brick has no usable Editor menu.</summary>
    internal sealed class BrickInformationWindow : EditorWindow
    {
        [SerializeField, Tooltip("Package whose information is displayed.")] private string _packageId;
        [SerializeField, Tooltip("Last known display name, retained if the package is removed.")] private string _displayName;
        [SerializeField, Tooltip("Last known description, retained if the package is removed.")] private string _description;
        [SerializeField, Tooltip("Why the package's Editor menu was unavailable.")] private string _reason;
        private Label _heading, _status;
        private TextField _version, _identity, _details;
        private HelpBox _notice;
        private Foldout _metadata;
        private Image _metadataIcon;
        internal Func<PackageInfo[]> PackagesForTests;

        internal static void ShowInformation(BrickEntry entry, string reason)
        {
            var window = ForgeEditorTheme.OpenWindow<BrickInformationWindow>(new Vector2(360, 320));
            window.SetInformation(entry, reason);
            window.Show();
            window.RefreshInformation();
        }

        internal void SetInformation(BrickEntry entry, string reason)
        {
            _packageId = entry.Installed?.name ?? entry.Id;
            _displayName = string.IsNullOrWhiteSpace(entry.Name) ? _packageId : entry.Name;
            _description = entry.Description;
            _reason = reason;
            titleContent = new GUIContent("Brick Information");
        }

        private void OnEnable() => Events.registeredPackages += PackagesChanged;
        private void OnDisable() => Events.registeredPackages -= PackagesChanged;
        private void PackagesChanged(PackageRegistrationEventArgs args) => RefreshInformation();
        private void OnFocus() => RefreshInformation();

        /// <summary>Builds a themed, read-only information surface with selectable package metadata.</summary>
        public void CreateGUI()
        {
            rootVisualElement.Clear();
            ForgeEditorTheme.ApplyToolkit(rootVisualElement);
            var scroll = new ScrollView();
            scroll.style.paddingLeft = scroll.style.paddingRight = 22;
            scroll.style.paddingTop = scroll.style.paddingBottom = 18;
            rootVisualElement.Add(scroll);
            var eyebrow = new Label("GEURTS GAME FORGE"); eyebrow.AddToClassList("forge-eyebrow"); scroll.Add(eyebrow);
            _heading = new Label { name = "brick-name", enableRichText = false };
            _heading.AddToClassList("forge-title"); scroll.Add(_heading);
            var card = new Foldout { text = "Package metadata Â· Information", name = "brick-metadata", value = true, viewDataKey = "ForgeBrickMetadata" }; card.AddToClassList("forge-card"); scroll.Add(card);
            _metadata = card; _metadataIcon = new Image(); _metadataIcon.style.width = 20; _metadataIcon.style.height = 20;
            _metadataIcon.style.marginRight = 6; card.Q<Toggle>().Add(_metadataIcon);
            var headerLabel = card.Q<Toggle>().Q<Label>(); if (headerLabel != null) { headerLabel.style.whiteSpace = WhiteSpace.Normal; headerLabel.style.flexShrink = 1; }
            _status = new Label { name = "brick-status", enableRichText = false };
            _status.style.whiteSpace = WhiteSpace.Normal; card.Add(_status);
            _version = ReadOnlyField(card, "Installed version", "brick-version");
            _identity = ReadOnlyField(card, "Package identity", "brick-identity");
            _details = ReadOnlyField(card, "Description", "brick-description");
            _notice = new HelpBox("", HelpBoxMessageType.Info) { name = "brick-menu-reason" }; scroll.Add(_notice);
            scroll.Add(new Button(RefreshInformation) { text = "Refresh information", name = "refresh-brick-information" });
            RefreshInformation();
        }

        internal void RefreshInformation()
        {
            if (_heading == null) return;
            var installed = (PackagesForTests?.Invoke() ?? PackageInfo.GetAllRegisteredPackages()).FirstOrDefault(package => package.name == _packageId);
            _heading.text = _displayName ?? "Brick information";
            _identity.SetValueWithoutNotify(_packageId ?? "Unknown package");
            _details.SetValueWithoutNotify(string.IsNullOrWhiteSpace(installed?.description) ? _description ?? "No description supplied." : installed.description);
            _version.SetValueWithoutNotify(installed?.version ?? "Not installed");
            if (installed == null)
            {
                _status.text = "Not installed";
                _metadata.text = "Package metadata Â· Warning Â· no longer installed"; _metadataIcon.image = ForgeAuthoringPresentation.Icon(FORGE_AUTHORING_SEVERITY.WARNING);
                _notice.messageType = HelpBoxMessageType.Warning;
                _notice.text = "Warning Â· This brick is no longer installed. Refresh Game Forge God's catalogue to see the current package list.";
                return;
            }
            var registration = BrickHost.Current?.Find(_packageId);
            _metadata.text = "Package metadata Â· Information Â· authoring not checked"; _metadataIcon.image = ForgeAuthoringPresentation.Icon(FORGE_AUTHORING_SEVERITY.INFORMATION);
            _status.text = registration == null ? "Installed" :
                "Installed Â· " + registration.Status.ToString().Replace('_', ' ') + (string.IsNullOrEmpty(registration.Message) ? "" : "\n" + registration.Message);
            _notice.messageType = HelpBoxMessageType.Info;
            _notice.text = "Information Â· " + (_reason ?? "Package information is available here.");
        }

        private static TextField ReadOnlyField(VisualElement parent, string title, string name)
        {
            var field = new TextField(title) { name = name, isReadOnly = true, multiline = true };
            field.style.flexDirection = FlexDirection.Column;
            field.style.marginTop = 8;
            field.style.whiteSpace = WhiteSpace.Normal;
            parent.Add(field);
            return field;
        }
    }
}
