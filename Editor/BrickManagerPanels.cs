// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor
{
    public sealed partial class BrickManagerWindow
    {
        [SerializeField, HideInInspector, Tooltip("Installed brick currently displayed inside God; empty shows the catalogue.")]
        private string _activeBrickId;
        private BrickPanelSession _brickPanel;
        private VisualElement _brickPanelHost;
        private int _panelNavigationRevision;
        internal bool ViewingBrickPanel => !string.IsNullOrEmpty(_activeBrickId);
        internal Func<BrickEntry, Type> PanelTypeForTests;
        internal EditorWindow EmbeddedWindowForTests => _brickPanel?.Window;
        internal string EmbeddedDrawFailureForTests => _brickPanel?.DrawFailureForTests;
        internal bool EmbeddedDrawingReadyForTests => _brickPanel?.DrawingReadyForTests == true;

        internal void OpenBrickPanel(BrickEntry entry)
        {
            DisposeBrickPanel();
            _activeBrickId = entry.Installed?.name ?? entry.Id;
            string reason = null;
            Type type = entry.Id == CommandmentsPanelId ? typeof(Commandments.CommandmentsWindow) : PanelTypeForTests != null ? PanelTypeForTests(entry) : BrickEditorMenus.Shared.PanelType(entry, out reason);
            _brickPanel = new BrickPanelSession(entry, type, reason, NavigateBrick);
            _brickPanelHost = new VisualElement { name = "brick_panel_host" };
            _brickPanelHost.style.position = Position.Absolute;
            _brickPanelHost.style.left = _brickPanelHost.style.right = _brickPanelHost.style.top = _brickPanelHost.style.bottom = 0;
            ForgeEditorTheme.ApplyToolkit(_brickPanelHost);
            var navigation = new VisualElement { name = "brick_panel_navigation" };
            navigation.style.flexDirection = FlexDirection.Row;
            navigation.style.flexShrink = 0;
            navigation.style.paddingLeft = navigation.style.paddingRight = 12;
            navigation.style.paddingTop = navigation.style.paddingBottom = 8;
            navigation.style.backgroundColor = ForgeEditorTheme.Panel;
            var back = new Button(BackToGod) { text = "Back to God", name = "brick_panel_back" };
            back.style.minWidth = 112; back.style.minHeight = 30; navigation.Add(back);
            var title = new Label(entry.Name) { name = "brick_panel_title", enableRichText = false };
            title.style.whiteSpace = WhiteSpace.Normal; title.style.flexGrow = 1;
            title.style.marginLeft = 12; title.style.unityTextAlign = TextAnchor.MiddleLeft;
            navigation.Add(title); _brickPanelHost.Add(navigation);
            var body = new VisualElement { name = "brick_panel_content" };
            body.style.flexGrow = 1; body.style.minHeight = 0; body.style.overflow = Overflow.Hidden;
            body.Add(_brickPanel.Content); _brickPanelHost.Add(body);
            rootVisualElement.Add(_brickPanelHost);
            Repaint();
        }

        internal const string CommandmentsPanelId = "geurts_commandments";
        internal void OpenCommandmentsPanel() => OpenBrickPanel(new BrickEntry
        {
            Catalogue = new CatalogueEntry { id = CommandmentsPanelId, name = "Geurts Game Forge Commandments", description = "God-owned Commandments tools" }
        });

        private void NavigateBrick(string id)
        {
            if (id == CommandmentsPanelId || id == BrickHost.DocumentationId) { OpenCommandmentsPanel(); return; }
            int revision = ++_panelNavigationRevision;
            var installed = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().FirstOrDefault(package => package.name == id);
            var entry = _controller.Entries.FirstOrDefault(item => item.Installed?.name == id) ?? new BrickEntry { Installed = installed, Catalogue = new CatalogueEntry { id = id, name = id } };
            Defer(() => { if (revision == _panelNavigationRevision) OpenBrickPanel(entry); });
        }

        internal void BackToGod()
        {
            ++_panelNavigationRevision;
            _activeBrickId = null;
            DisposeBrickPanel();
            Repaint();
        }

        private void RestoreBrickPanel()
        {
            if (this != null && ViewingBrickPanel && _brickPanel == null) NavigateBrick(_activeBrickId);
        }

        private void DisposeBrickPanel()
        {
            _brickPanel?.Dispose(); _brickPanel = null;
            _brickPanelHost?.RemoveFromHierarchy(); _brickPanelHost = null;
        }
    }
}
