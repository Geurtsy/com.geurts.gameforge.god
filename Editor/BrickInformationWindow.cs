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

        /// <summary>Opens a standalone information window and populates the current package details.</summary>
        /// <param name="entry">The catalogue or installed brick to show.</param>
        /// <param name="reason">The reason a dedicated package panel is unavailable.</param>
        internal static void ShowInformation(BrickEntry entry, string reason)
        {
            var window = ForgeEditorTheme.OpenWindow<BrickInformationWindow>(new Vector2(360, 320));
            window.SetInformation(entry, reason);
            window.Show();
            window.RefreshInformation();
        }

        /// <summary>Stores the package identity and descriptive details for the information view.</summary>
        /// <param name="entry">The brick used to populate the view.</param>
        /// <param name="reason">The reason supplied by the caller.</param>
        internal void SetInformation(BrickEntry entry, string reason)
        {
            _packageId = entry.Installed?.name ?? entry.Id;
            _displayName = string.IsNullOrWhiteSpace(entry.Name) ? _packageId : entry.Name;
            _description = entry.Description;
            _reason = reason;
            titleContent = new GUIContent("Brick Information");
        }

        /// <summary>Subscribes the information window to package registration changes.</summary>
        private void OnEnable() => Events.registeredPackages += PackagesChanged;
        /// <summary>Detaches the package registration callback when the information window closes.</summary>
        private void OnDisable() => Events.registeredPackages -= PackagesChanged;
        /// <summary>Refreshes the view after Unity reports a package registration change.</summary>
        /// <param name="args">The package registration event that triggered the refresh.</param>
        private void PackagesChanged(PackageRegistrationEventArgs args) => RefreshInformation();
        /// <summary>Refreshes package observations when this information window gains focus.</summary>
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
            var card = new Foldout { text = "Package metadata · Information", name = "brick-metadata", value = true, viewDataKey = "ForgeBrickMetadata" }; card.AddToClassList("forge-card"); scroll.Add(card);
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

        /// <summary>Updates the active view from Unity package data and the catalogue description supplied at opening.</summary>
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
                _metadata.text = "Package metadata · Warning · no longer installed"; _metadataIcon.image = ForgeAuthoringPresentation.Icon(FORGE_AUTHORING_SEVERITY.WARNING);
                _notice.messageType = HelpBoxMessageType.Warning;
                _notice.text = "Warning · This brick is no longer installed. Refresh Game Forge God's catalogue to see the current package list.";
                return;
            }
            var registration = BrickHost.Current?.Find(_packageId);
            _metadata.text = "Package metadata · Information · authoring not checked"; _metadataIcon.image = ForgeAuthoringPresentation.Icon(FORGE_AUTHORING_SEVERITY.INFORMATION);
            _status.text = registration == null ? "Installed" :
                "Installed · " + registration.Status.ToString().Replace('_', ' ') + (string.IsNullOrEmpty(registration.Message) ? "" : "\n" + registration.Message);
            _notice.messageType = HelpBoxMessageType.Info;
            _notice.text = "Information · " + (_reason ?? "Package information is available here.");
        }

        /// <summary>Adds a selectable, read-only multiline value to the information panel.</summary>
        /// <param name="parent">The parent that will contain the field.</param>
        /// <param name="title">The visible field title.</param>
        /// <param name="name">The element name for lookup.</param>
        /// <returns>The attached text field.</returns>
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
