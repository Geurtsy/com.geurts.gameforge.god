// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Presents the confirmation for the exact Commandments content update.</summary>
    internal sealed class DocumentationUpdateConfirmation : EditorWindow
    {
        private bool _confirmed;
        internal static Action<DocumentationUpdateConfirmation> OpenedForTests;

        /// <summary>Collects the user&apos;s modal confirmation before the caller starts an update.</summary>
        /// <returns>Whether the user confirmed the requested update.</returns>
        internal static bool Confirm()
        {
            DocumentationUpdateConfirmation window = CreateInstance<DocumentationUpdateConfirmation>();
            window.titleContent = new GUIContent("Confirm Commandments Update");
            window.minSize = new Vector2(620f, 350f);
            ForgeEditorTheme.SetInitialSize(window, window.minSize);
            // Only capture the choice here. The caller starts work after the modal event loop returns.
            window.ShowModalUtility();
            return window._confirmed;
        }

        /// <summary>Builds the confirmation content with its listed destinations and the cancel and update actions.</summary>
        private void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            ForgeEditorTheme.ApplyToolkit(root);
            root.style.paddingTop = root.style.paddingBottom = 12f;
            root.style.paddingLeft = root.style.paddingRight = 12f;
            var heading = new Label(DocumentationPackageConstants.UpdateActionLabel)
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 8f }
            };
            heading.AddToClassList("forge-header");
            heading.style.whiteSpace = WhiteSpace.Normal;
            root.Add(heading);
            // Keep exact replacement targets readable at a narrow window size.
            var message = new ScrollView();
            message.style.flexGrow = 1f;
            var warning = new HelpBox("Warning · " + DocumentationPackageConstants.BuildConfirmationMessage(), HelpBoxMessageType.Warning);
            warning.AddToClassList("forge-warning");
            message.Add(warning);
            UpdateStatus evidence = DocumentationUpdaterController.Status;
            var metadata = new Label(DocumentationSourcePresentation.Candidate(new CommandmentsSourceInformation(evidence)) +
                "\n" + DocumentationSourcePresentation.Estimate(evidence.Estimate))
            { name = "commandments_confirmation_estimate", style = { whiteSpace = WhiteSpace.Normal, marginTop = 8f } };
            message.Add(metadata);
            root.Add(message);
            VisualElement buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.justifyContent = Justify.FlexEnd;
            buttons.style.marginTop = 12f;
            buttons.style.flexShrink = 0f;
            Button cancel = new Button(() => root.schedule.Execute(Close)) { text = "Cancel", name = "cancel-update" };
            Button accept = new Button(() => { _confirmed = true; root.schedule.Execute(Close); })
            {
                text = DocumentationPackageConstants.UpdateActionLabel, name = "confirm-update"
            };
            accept.AddToClassList("forge-danger");
            cancel.style.minWidth = 100f;
            accept.style.minWidth = 290f;
            cancel.style.height = accept.style.height = 28f;
            buttons.Add(cancel);
            buttons.Add(accept);
            root.Add(buttons);
            root.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter || evt.keyCode == KeyCode.Escape)
                {
                    evt.StopImmediatePropagation();
                    root.schedule.Execute(Close);
                }
            }, TrickleDown.TrickleDown);
            cancel.schedule.Execute(cancel.Focus);
            if (OpenedForTests != null) root.schedule.Execute(() => OpenedForTests?.Invoke(this)).StartingIn(100);
        }
    }
}
