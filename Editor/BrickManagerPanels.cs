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

        /// <summary>Creates the owned embedded panel for the selected brick and replaces the previous panel.</summary>
        /// <param name="entry">The brick whose Editor or information panel should open.</param>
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
        /// <summary>Opens God&apos;s Commandments tool inside the brick panel host.</summary>
        internal void OpenCommandmentsPanel() => OpenBrickPanel(new BrickEntry
        {
            Catalogue = new CatalogueEntry { id = CommandmentsPanelId, name = "Geurts Game Forge Commandments", description = "God-owned Commandments tools" }
        });

        /// <summary>Resolves a package identity and navigates the current dashboard to its panel.</summary>
        /// <param name="id">The registered package or Commandments panel identity.</param>
        private void NavigateBrick(string id)
        {
            if (id == CommandmentsPanelId || id == BrickHost.DocumentationId) { OpenCommandmentsPanel(); return; }
            int revision = ++_panelNavigationRevision;
            var installed = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().FirstOrDefault(package => package.name == id);
            var entry = _controller.Entries.FirstOrDefault(item => item.Installed?.name == id) ?? new BrickEntry { Installed = installed, Catalogue = new CatalogueEntry { id = id, name = id } };
            Defer(() => { if (revision == _panelNavigationRevision) OpenBrickPanel(entry); });
        }

        /// <summary>Closes the current panel, cancels pending navigation and restores the God dashboard.</summary>
        internal void BackToGod()
        {
            ++_panelNavigationRevision;
            _activeBrickId = null;
            DisposeBrickPanel();
            Repaint();
        }

        /// <summary>Reopens an active panel whose embedded window was lost during a view rebuild.</summary>
        private void RestoreBrickPanel()
        {
            if (this != null && ViewingBrickPanel && _brickPanel == null) NavigateBrick(_activeBrickId);
        }

        /// <summary>Disposes the embedded panel and removes its visual host from the window.</summary>
        private void DisposeBrickPanel()
        {
            _brickPanel?.Dispose(); _brickPanel = null;
            _brickPanelHost?.RemoveFromHierarchy(); _brickPanelHost = null;
        }
    }
}
