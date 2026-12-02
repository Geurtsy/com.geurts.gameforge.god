// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        private MethodInfo _drawEditors;
        private bool _odinReady;
        private IVisualElementScheduledItem _repaint;
        private IVisualElementScheduledItem _initializeDrawing;
        private VisualElement _viewport;
        private bool _disposed;
        private string _drawFailure;
        private const BindingFlags InstanceMethods = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>Creates the appropriate embedded window and limits its navigation callbacks to the session lifetime.</summary>
        /// <param name="entry">The brick to present.</param>
        /// <param name="type">The registered window type, or null for the information panel.</param>
        /// <param name="reason">The reason used by the information fallback.</param>
        /// <param name="navigate">The owning dashboard navigation callback.</param>
        internal BrickPanelSession(BrickEntry entry, Type type, string reason, Action<string> navigate)
        {
            Action<string> navigateWhileOwned = id => { if (!_disposed) navigate(id); };
            try
            {
                if (type == null) Window = Information(entry, reason);
                else if (entry.Id == BrickManagerWindow.CommandmentsPanelId || (entry.Installed?.name ?? entry.Id) == BrickHost.DocumentationId)
                    Window = CommandmentsIntegration.CreateEmbeddedWindow(navigateWhileOwned);
                else Window = ScriptableObject.CreateInstance(type) as EditorWindow;
                if (!Window) throw new InvalidOperationException("The brick did not create a panel view.");
                Window.hideFlags = HideFlags.HideAndDontSave;
                if (Window is OdinEditorWindow)
                {
                    _draw = Window.GetType().GetMethod("OnGUI", InstanceMethods);
                    _drawEditors = Window.GetType().GetMethod("DrawEditors", InstanceMethods);
                    if (_draw == null) throw new InvalidOperationException("The Odin panel has no draw method.");
                    _imgui = new IMGUIContainer(DrawOdin) { name = "brick_panel_imgui", cullingEnabled = false };
                    bool scroll = (bool)typeof(OdinEditorWindow).GetProperty("UseScrollView", InstanceMethods).GetValue(Window);
                    if (scroll)
                    {
                        var viewport = new ScrollView(ScrollViewMode.Vertical) { name = "brick_panel_scroll" };
                        viewport.style.flexGrow = 1; viewport.style.minHeight = 0;
                        _imgui.style.flexShrink = 0;
                        viewport.Add(_imgui); Content = _viewport = viewport;
                    }
                    else { _imgui.style.flexGrow = 1; Content = _viewport = _imgui; }
                    // Native input still draws immediately. Bound fallback live-status redraws
                    // for hidden Odin windows, whose Repaint cannot reach the embedded container.
                    _repaint = _imgui.schedule.Execute(() => _imgui.MarkDirtyRepaint()).Every(250);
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

        /// <summary>Creates the fallback information view for a brick without a dedicated panel.</summary>
        /// <param name="entry">The brick to describe.</param>
        /// <param name="reason">The reason for using an information view.</param>
        /// <returns>The populated information window.</returns>
        private static EditorWindow Information(BrickEntry entry, string reason)
        {
            var information = ScriptableObject.CreateInstance<BrickInformationWindow>();
            information.SetInformation(entry, reason);
            return information;
        }

        // Existing starter releases include one package-management card. Remove it only from this owned view.
        /// <summary>Removes redundant package-management actions from the embedded tool view.</summary>
        /// <param name="root">The root of the embedded view to adjust.</param>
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

        /// <summary>Draws the embedded Odin editors using the active viewport and surfaces drawing failures.</summary>
        private void DrawOdin()
        {
            if (_disposed || !Window) return;
            if (_drawFailure != null) { EditorGUILayout.HelpBox(_drawFailure, MessageType.Error); return; }
            Rect bounds = _viewport.contentRect;
            if (bounds.width > 0 && bounds.height > 0) Window.position = new Rect(0, 0, bounds.width, bounds.height);
            try
            {
                // Odin's native window wrapper initializes its target editors. Draw those same editors
                // directly on subsequent events so its native clipping cannot hide the embedded content.
                _draw.Invoke(Window, null);
                if (!_odinReady && Event.current.type == EventType.Repaint && _initializeDrawing == null)
                    _initializeDrawing = _imgui.schedule.Execute(() =>
                    {
                        if (_disposed) return;
                        _draw = _drawEditors; _odinReady = true; _imgui.MarkDirtyRepaint();
                    });
            }
            catch (TargetInvocationException error)
            {
                if (error.InnerException is ExitGUIException) ExceptionDispatchInfo.Capture(error.InnerException).Throw();
                _drawFailure = "The brick's panel could not be drawn: " + (error.InnerException ?? error).Message + ". Use Back to return to God.";
                ForgeLog.Warning(_drawFailure, topics: new[] { "God.Editor" });
            }
        }

        internal string DrawFailureForTests => _drawFailure;
        internal bool DrawingReadyForTests => _imgui == null || _odinReady;

        /// <summary>Stops scheduled rendering and releases the embedded window and its owned UI.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _repaint?.Pause(); _initializeDrawing?.Pause();
            Content?.RemoveFromHierarchy();
            if (_imgui != null) _imgui.onGUIHandler = null;
            if (Window) UnityEngine.Object.DestroyImmediate(Window);
            Window = null; Content = null; _draw = null;
        }
    }
}
