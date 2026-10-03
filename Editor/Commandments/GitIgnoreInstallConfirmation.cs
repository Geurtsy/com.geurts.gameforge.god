// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor.Commandments
{
    internal sealed class GitIgnoreInstallConfirmation : EditorWindow
    {
        private string _message;
        private bool _confirmed;

        internal static bool Confirm(string message)
        {
            GitIgnoreInstallConfirmation window = CreateInstance<GitIgnoreInstallConfirmation>();
            window._message = message;
            window.titleContent = new GUIContent("Confirm .gitignore Installation");
            window.minSize = new Vector2(580f, 280f);
            ForgeEditorTheme.SetInitialSize(window, window.minSize);
            window.ShowModalUtility();
            return window._confirmed;
        }

        private void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            ForgeEditorTheme.ApplyToolkit(root);
            root.style.paddingTop = root.style.paddingBottom = 12f;
            root.style.paddingLeft = root.style.paddingRight = 12f;
            var heading = new Label("Install Git ignore rules");
            heading.AddToClassList("forge-header");
            root.Add(heading);
            var message = new ScrollView();
            message.style.flexGrow = 1f;
            var warning = new HelpBox("Warning · " + _message, HelpBoxMessageType.Warning);
            warning.AddToClassList("forge-warning");
            message.Add(warning);
            root.Add(message);

            VisualElement buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.justifyContent = Justify.FlexEnd;
            buttons.style.marginTop = 12f;
            buttons.style.flexShrink = 0f;
            Button cancel = new Button(Close) { text = "Cancel", name = "cancel-install" };
            Button install = new Button(() =>
            {
                _confirmed = true;
                Close();
            }) { text = "Install", name = "confirm-install" };
            install.AddToClassList("forge-primary");
            cancel.style.minWidth = 100f;
            install.style.minWidth = 170f;
            buttons.Add(cancel);
            buttons.Add(install);
            root.Add(buttons);

            // Enter, Escape, and closing the window decline; installation requires an explicit choice.
            root.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape || evt.keyCode == KeyCode.Return ||
                    evt.keyCode == KeyCode.KeypadEnter)
                {
                    evt.StopImmediatePropagation();
                    Close();
                }
            }, TrickleDown.TrickleDown);
            cancel.schedule.Execute(cancel.Focus);
        }
    }
}
