// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Owns a hidden, independent view instance; never reuses, shows or closes a user's standalone window.</summary>
    internal sealed class BrickPanelSession : IDisposable
    {
        internal EditorWindow Window { get; private set; }
        internal VisualElement Content { get; private set; }
        private IMGUIContainer _imgui;
        private MethodInfo _draw;
        private bool _disposed;
        private string _drawFailure;
        internal int OdinRepaintsForTests;
        private const BindingFlags InstanceMethods = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal BrickPanelSession(BrickEntry entry, Type type, string reason, Action<string> navigate)
        {
            Action<string> navigateWhileOwned = id => { if (!_disposed) navigate(id); };
            try
            {
                if (type == null) Window = Information(entry, reason);
                else if (entry.Id == BrickHost.DocumentationId)
                {
                    var api = Type.GetType("Geurts.GameForge.Documentation.DocumentationIntegration, Geurts.GameForge.Documentation.Editor");
                    var factory = api?.GetMethod("CreateEmbeddedWindow", BindingFlags.Public | BindingFlags.Static,
                        null, new[] { typeof(Action<string>) }, null);
                    Window = factory == null ? Information(entry, "This Documentation release cannot display its tools inside God. Use Back, then update Documentation to 0.13.0 or later.") :
                        (EditorWindow)factory.Invoke(null, new object[] { navigateWhileOwned });
                }
                else Window = ScriptableObject.CreateInstance(type) as EditorWindow;
                if (!Window) throw new InvalidOperationException("The brick did not create a panel view.");
                Window.hideFlags = HideFlags.HideAndDontSave;
                if (Window is OdinEditorWindow)
                {
                    _draw = Window.GetType().GetMethod("OnGUI", InstanceMethods);
                    if (_draw == null) throw new InvalidOperationException("The Odin panel has no draw method.");
                    _imgui = new IMGUIContainer(DrawOdin) { name = "brick_panel_imgui", cullingEnabled = false };
                    _imgui.style.flexGrow = 1;
                    Content = _imgui;
                }
                else
                {
                    var create = Window.GetType().GetMethod("CreateGUI", InstanceMethods, null, Type.EmptyTypes, null);
                    if (create == null) throw new InvalidOperationException("The brick must provide a UI Toolkit or Odin panel.");
                    create.Invoke(Window, null);
                    Content = Window.rootVisualElement;
                    Content.style.flexGrow = 1;
                    Content.style.minHeight = 0;
                    HidePackageManagement(Content);
                    var documentation = Content.Q<Button>("open-documentation");
                    if (documentation != null) documentation.clickable = new Clickable(() => navigateWhileOwned(BrickHost.DocumentationId));
                }
            }
            catch (Exception error)
            {
                if (Window) UnityEngine.Object.DestroyImmediate(Window);
                Window = Information(entry, "The brick's panel could not be opened: " + (error.InnerException ?? error).Message);
                Window.hideFlags = HideFlags.HideAndDontSave;
                ((BrickInformationWindow)Window).CreateGUI();
                Content = Window.rootVisualElement; Content.style.flexGrow = 1;
            }
        }

        private static EditorWindow Information(BrickEntry entry, string reason)
        {
            var information = ScriptableObject.CreateInstance<BrickInformationWindow>();
            information.SetInformation(entry, reason);
            return information;
        }

        // Existing starter releases include one package-management card. Remove it only from this owned view.
        internal static void HidePackageManagement(VisualElement root)
        {
            foreach (var button in root.Query<Button>("open-game-forge-god").ToList())
            {
                var card = button.parent;
                while (card != null && card != root && !card.ClassListContains("forge-card")) card = card.parent;
                if (card != null && card != root && card.Query<Label>().ToList().Any(label => label.text == "Install and update")) card.RemoveFromHierarchy();
                else button.RemoveFromHierarchy();
            }
            foreach (var element in root.Query<VisualElement>(className: "forge-package-management").ToList()) element.RemoveFromHierarchy();
        }

        private void DrawOdin()
        {
            if (Event.current.type == EventType.Repaint) ++OdinRepaintsForTests;
            if (_disposed || !Window) return;
            if (_drawFailure != null) { EditorGUILayout.HelpBox(_drawFailure, MessageType.Error); return; }
            Rect bounds = _imgui.contentRect;
            if (bounds.width > 0 && bounds.height > 0) Window.position = new Rect(0, 0, bounds.width, bounds.height);
            try { _draw.Invoke(Window, null); }
            catch (TargetInvocationException error)
            {
                if (error.InnerException is ExitGUIException) ExceptionDispatchInfo.Capture(error.InnerException).Throw();
                _drawFailure = "The brick's panel could not be drawn: " + (error.InnerException ?? error).Message + ". Use Back to return to God.";
                ForgeLog.Warning(_drawFailure, topics: new[] { "God.Editor" });
            }
        }

        internal string DrawFailureForTests => _drawFailure;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Content?.RemoveFromHierarchy();
            if (_imgui != null) _imgui.onGUIHandler = null;
            if (Window) UnityEngine.Object.DestroyImmediate(Window);
            Window = null; Content = null; _draw = null;
        }
    }
}
