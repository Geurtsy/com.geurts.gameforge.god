// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor
{
    public sealed partial class BuildForgeWindow
    {
        [SerializeField, Tooltip("Explicitly selected Markdown files awaiting import; retained through script reloads.")]
        private List<string> _pendingDesignFiles = new List<string>();
        [SerializeField, Tooltip("Selected primary for the first batch. Later additions preserve the current primary.")]
        private string _pendingPrimary;
        private VisualElement _designQueue;
        private VisualElement _designDocuments;
        private VisualElement _designControls;
        private Button _importBatch;

        private void CreateGameDesignControls(VisualElement card)
        {
            card.Add(Wrapped("Add files one at a time, or drag several Markdown files here. Review the queue, then import them together. Replacing changed documents requires your confirmation."));
            _designControls = new VisualElement();
            _designQueue = new VisualElement { name = "game-design-queue" };
            _designControls.Add(_designQueue);
            _importBatch = new Button(ImportQueuedDocuments) { text = "Import selected documents", name = "import-game-design-batch" };
            _designControls.Add(_importBatch);
            _designDocuments = new VisualElement { name = "game-design-documents" };
            _designControls.Add(_designDocuments);
            card.Add(_designControls);
            card.RegisterCallback<DragUpdatedEvent>(evt =>
            {
                if (!Busy && DragAndDrop.paths.Length > 0)
                {
                    DragAndDrop.visualMode = DragAndDrop.paths.All(path => string.Equals(Path.GetExtension(path), ".md", StringComparison.OrdinalIgnoreCase))
                        ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                    evt.StopPropagation();
                }
            });
            card.RegisterCallback<DragPerformEvent>(evt =>
            {
                if (Busy || DragAndDrop.paths.Length == 0) return;
                string[] paths = DragAndDrop.paths.ToArray();
                DragAndDrop.AcceptDrag();
                QueueGameDesignFiles(paths);
                evt.StopPropagation();
            });
            RefreshGameDesignDocuments();
        }

        private void QueueGameDesignFiles(IEnumerable<string> paths)
        {
            var selected = paths.ToArray();
            if (selected.Any(path => !Path.IsPathRooted(path) || !File.Exists(path) || !string.Equals(Path.GetExtension(path), ".md", StringComparison.OrdinalIgnoreCase)))
            {
                ShowResult("Choose existing Markdown (.md) files. Folders and other file types were not added.", true);
                return;
            }
            foreach (string path in selected)
                if (!_pendingDesignFiles.Contains(path, StringComparer.OrdinalIgnoreCase)) _pendingDesignFiles.Add(path);
            RefreshGameDesignQueue();
        }

        private void RefreshGameDesignQueue()
        {
            if (_designQueue == null) return;
            _designQueue.Clear();
            _designQueue.Add(Wrapped("Selected for import: " + _pendingDesignFiles.Count));
            foreach (string path in _pendingDesignFiles.ToArray())
            {
                _designQueue.Add(Wrapped(path));
                _designQueue.Add(new Button(() => { _pendingDesignFiles.Remove(path); RefreshGameDesignQueue(); }) { text = "Remove from queue" });
            }
            if (_pendingDesignFiles.Count > 0)
            {
                // A structurally valid but missing primary must remain explicit, never be silently replaced.
                BuildForgeGameDesign.TryGetPrimary(ProjectRoot, out string primary, out _);
                if (primary == null)
                {
                    if (!_pendingDesignFiles.Contains(_pendingPrimary)) _pendingPrimary = _pendingDesignFiles[0];
                    var choice = new DropdownField("Primary document", _pendingDesignFiles.Select((path, index) => (index + 1) + ". " + Path.GetFileName(path)).ToList(), _pendingDesignFiles.IndexOf(_pendingPrimary)) { name = "game-design-primary-choice" };
                    choice.style.flexDirection = FlexDirection.Column;
                    choice.tooltip = _pendingPrimary;
                    choice.RegisterValueChangedCallback(evt => { _pendingPrimary = _pendingDesignFiles[choice.index]; choice.tooltip = _pendingPrimary; });
                    _designQueue.Add(choice);
                    _designQueue.Add(Wrapped("The selected primary supplies the main game context. Other documents are added as supporting sources."));
                }
                else _designQueue.Add(Wrapped("Keep primary: " + primary + ". Use Make primary below to change it explicitly."));
            }
            _importBatch?.SetEnabled(_pendingDesignFiles.Count > 0);
        }

        private void RefreshGameDesignDocuments()
        {
            if (_designDocuments == null) return;
            _designDocuments.Clear();
            try
            {
                string[] paths = BuildForgeGameDesign.GetDocumentPaths(ProjectRoot);
                BuildForgeGameDesign.TryGetPrimary(ProjectRoot, out string primary, out _);
                _designDocuments.Add(Wrapped("Imported documents (" + paths.Length + ")"));
                foreach (string path in paths)
                {
                    _designDocuments.Add(Wrapped((string.Equals(path, primary, StringComparison.OrdinalIgnoreCase) ? "Primary: " : "Supporting: ") + path));
                    bool available = true;
                    try { BuildForgeGameDesign.ResolveDocument(ProjectRoot, path); }
                    catch (Exception error) { available = false; _designDocuments.Add(new HelpBox(error.Message, HelpBoxMessageType.Warning)); }
                    var actions = new VisualElement();
                    actions.style.flexDirection = FlexDirection.Row;
                    actions.style.flexWrap = Wrap.Wrap;
                    var open = new Button(() => UseGameDesignDocument(path, false)) { text = "Open document" };
                    open.SetEnabled(available);
                    actions.Add(open);
                    if (!string.Equals(path, primary, StringComparison.OrdinalIgnoreCase))
                    {
                        var choose = new Button(() => UseGameDesignDocument(path, true)) { text = "Make primary" };
                        choose.SetEnabled(available);
                        actions.Add(choose);
                    }
                    _designDocuments.Add(actions);
                }
            }
            catch (Exception error) { _designDocuments.Add(new HelpBox(error.Message, HelpBoxMessageType.Error)); }
            RefreshGameDesignQueue();
        }

        private void ImportQueuedDocuments()
        {
            if (Busy || _pendingDesignFiles.Count == 0) return;
            RunGameDesignAction(() =>
            {
                BuildForgeGameDesign.TryGetPrimary(ProjectRoot, out string primary, out _);
                string[] imported = BuildForgeGameDesign.ImportDocuments(ProjectRoot, _pendingDesignFiles.ToArray(), primary == null ? _pendingPrimary : null, paths => GameDesignOverwriteConfirmation.Confirm(ProjectRoot, paths));
                if (imported == null) return "Import cancelled. No documents were changed. Selected files remain in the queue.";
                _pendingDesignFiles.Clear();
                BuildForgeGameDesign.TryGetPrimary(ProjectRoot, out primary, out _);
                return "Imported documents: " + imported.Length + ". Primary: " + primary + ".";
            });
        }

        private void UseGameDesignDocument(string relative, bool makePrimary)
        {
            if (Busy) return;
            RunGameDesignAction(() =>
            {
                string path = BuildForgeGameDesign.ResolveDocument(ProjectRoot, relative);
                if (makePrimary) BuildForgeGameDesign.ImportDocuments(ProjectRoot, new[] { path }, path);
                else EditorUtility.OpenWithDefaultApp(path);
                return (makePrimary ? "Primary game context: " : "Opened: ") + relative;
            });
        }

        private void RunGameDesignAction(Func<string> action)
        {
            _running = true;
            UpdateControls();
            try { string message = action(); GodLog.Info(message); ShowResult(message, false); }
            catch (Exception error) { GodLog.Warning("Game design import: " + error.Message); ShowResult(error.Message, true); }
            finally { _running = false; RefreshGameDesignDocuments(); RequestRefresh(); UpdateControls(); }
        }
    }
}
