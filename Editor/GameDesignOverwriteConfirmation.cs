// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Collects a one-time choice for the exact changed import destinations; never writes files.</summary>
    internal sealed class GameDesignOverwriteConfirmation : EditorWindow
    {
        private bool _confirmed;
        private string _projectRoot;
        private string[] _paths;
        internal static Action<GameDesignOverwriteConfirmation> OpenedForTests;

        internal static bool Confirm(string projectRoot, string[] paths)
        {
            var window = CreateInstance<GameDesignOverwriteConfirmation>();
            window._projectRoot = projectRoot;
            window._paths = (string[])paths.Clone();
            window.titleContent = new GUIContent("Overwrite Game Design Documents?");
            window.minSize = new Vector2(540, 360);
            window.position = new Rect(100, 100, 620, 450);
            window.ShowModalUtility();
            return window._confirmed;
        }

        private void CreateGUI()
        {
            var root = rootVisualElement;
            ForgeEditorTheme.ApplyToolkit(root);
            root.style.paddingTop = root.style.paddingBottom = 12;
            root.style.paddingLeft = root.style.paddingRight = 12;
            var title = new Label("Overwrite existing game design documents?");
            title.AddToClassList("forge-header");
            title.style.whiteSpace = WhiteSpace.Normal;
            root.Add(title);
            var scroll = new ScrollView();
            scroll.style.flexGrow = 1;
            var warning = new HelpBox("The following project files will be replaced with the selected source files. Existing contents and local edits will be lost. No backup or rollback is created.\n\nProject: " + _projectRoot + "\n\n" + string.Join("\n", _paths ?? Array.Empty<string>()) + "\n\nCancel leaves the entire batch unchanged. Unlisted documents and manual manifest notes are preserved.", HelpBoxMessageType.Warning);
            warning.AddToClassList("forge-warning");
            scroll.Add(warning);
            root.Add(scroll);
            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.justifyContent = Justify.FlexEnd;
            buttons.style.flexWrap = Wrap.Wrap;
            buttons.style.flexShrink = 0;
            buttons.style.marginTop = 12;
            var cancel = new Button(Close) { text = "Cancel", name = "cancel-overwrite" };
            var accept = new Button(() => { _confirmed = true; Close(); }) { text = "Overwrite documents", name = "confirm-overwrite" };
            accept.AddToClassList("forge-danger");
            cancel.style.minWidth = 100;
            accept.style.minWidth = 200;
            cancel.style.height = accept.style.height = 28;
            buttons.Add(cancel);
            buttons.Add(accept);
            root.Add(buttons);
            root.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Escape && evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
                evt.StopImmediatePropagation();
                Close();
            }, TrickleDown.TrickleDown);
            cancel.schedule.Execute(cancel.Focus);
            if (OpenedForTests != null) root.schedule.Execute(() => OpenedForTests?.Invoke(this)).StartingIn(100);
        }
    }
}
