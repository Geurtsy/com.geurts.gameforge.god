// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Odin-based package dashboard with responsive cards and visible operation outcomes.</summary>
    public sealed class BrickManagerWindow : OdinEditorWindow
    {
        private BrickManagerController _controller;
        private GUIStyle _title, _body, _small, _card, _section;
        private readonly Dictionary<string, PropertyTree> _settingsTrees = new Dictionary<string, PropertyTree>();
        private readonly HashSet<string> _expanded = new HashSet<string>();
        private string _search = "";
        private bool _showActivity = true;
        private static readonly Color _accent = new Color(0.32f, 0.79f, 0.75f);
        private static readonly Color _amber = new Color(0.96f, 0.72f, 0.36f);
        private static readonly Color _red = new Color(0.98f, 0.48f, 0.48f);

        /// <summary>Opens the real Odin interface and schedules a catalogue refresh.</summary>
        [MenuItem("Tools/Geurts Game Forge/Brick Manager")]
        public static void Open()
        {
            var window = GetWindow<BrickManagerWindow>();
            window.titleContent = new GUIContent("Brick Manager", EditorGUIUtility.IconContent("Package Manager").image);
            window.minSize = new Vector2(560, 440);
            window.Show();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            WindowPadding = new Vector4(22, 22, 18, 18);
            _controller = new BrickManagerController();
            _controller.Changed += Repaint;
            PackageOperations.Changed += OperationChanged;
            Events.registeredPackages += PackagesChanged;
            EditorApplication.update += Tick;
            if (!Application.isBatchMode) EditorApplication.delayCall += RefreshOnOpen;
        }
        protected override void OnDisable()
        {
            if (_controller != null) _controller.Changed -= Repaint;
            PackageOperations.Changed -= OperationChanged;
            Events.registeredPackages -= PackagesChanged;
            EditorApplication.update -= Tick;
            EditorApplication.delayCall -= RefreshOnOpen;
            ClearSettingsTrees();
            base.OnDisable();
        }
        private async void RefreshOnOpen() { if (this != null) await _controller.Catalogue.Refresh(); }
        private void PackagesChanged(PackageRegistrationEventArgs args) { ClearSettingsTrees(); _controller.Rebuild(); }
        private void OperationChanged() { _controller.Rebuild(); Repaint(); }
        private void Tick() { if (_controller != null && _controller.Busy) Repaint(); }
        private void ClearSettingsTrees() { foreach (var tree in _settingsTrees.Values) tree.Dispose(); _settingsTrees.Clear(); }

        [OnInspectorGUI]
        private void DrawDashboard()
        {
            Styles();
            GUILayout.Label("GEURTS GAME FORGE GOD", _small);
            GUILayout.Label("Your forge, in one place.", _title);
            GUILayout.Label("Install, coordinate and maintain your game development bricks.", _body);
            GUILayout.Space(14);
            int installed = _controller.Entries.Count(item => item.Installed != null);
            int running = BrickHost.Current?.Registrations.Count(item => item.Status == BRICK_STATUS.RUNNING) ?? 0;
            GUILayout.Label(installed + " INSTALLED     ·     " + running + " RUNNING     ·     UNITY " + Application.unityVersion, _small);
            GUILayout.Space(14);
            DrawToolbar();
            GUILayout.Space(10);
            Notice(_controller.Catalogue.Message, _controller.Catalogue.Failed ? _amber : _accent);
            if (_controller.Catalogue.Failed && !_controller.Busy && GUILayout.Button("Retry catalogue refresh", GUILayout.Height(25))) RefreshOnOpen();
            if (EditorApplication.isPlayingOrWillChangePlaymode) Notice("Play Mode: lifecycle toggles are available. Exit Play Mode before installing, updating or removing packages.", _amber);
            string tools = BrickManagerController.ToolProblem();
            if (tools != null) Notice(tools, _red);
            if (!string.IsNullOrEmpty(_controller.Message)) Notice(_controller.Message, _accent);
            GUILayout.Space(10);
            DrawActivity();
            GUILayout.Space(12);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("BRICK CATALOGUE", _section);
                GUILayout.FlexibleSpace();
                _search = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField, GUILayout.Width(Mathf.Clamp(position.width * 0.35f, 150, 280)));
            }
            GUILayout.Space(8);
            foreach (var entry in _controller.Entries.Where(item => string.IsNullOrEmpty(_search) || (item.Name + " " + item.Description).IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0).ToArray()) DrawCard(entry);
            if (_controller.Entries.Count == 0) GUILayout.Label("No Geurts packages detected. Refresh the catalogue or install God through Unity Package Manager.", _body);
            GUILayout.Space(12);
            GUILayout.Label("Odin Inspector + Quantum Console · Required tools installed separately", _small);
        }

        private void DrawToolbar()
        {
            using (new EditorGUI.DisabledScope(_controller.Busy))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("↻  Refresh Catalogue", GUILayout.Height(30))) RefreshOnOpen();
                    if (GUILayout.Button("Check All for Updates", GUILayout.Height(30))) CheckAll();
                }
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!_controller.Entries.Any(item => item.IsInstallable)))
                        if (GUILayout.Button("Install All", GUILayout.Height(28))) _controller.InstallOrUpdate(_controller.Entries, false);
                    using (new EditorGUI.DisabledScope(!_controller.Entries.Any(item => item.CanUpdate)))
                        if (GUILayout.Button("Update All", GUILayout.Height(28))) _controller.InstallOrUpdate(_controller.Entries, true);
                }
            }
        }
        private async void CheckAll() { await _controller.Check(_controller.Entries.Where(item => item.Installed != null)); }
        private async void CheckOne(BrickEntry entry) { await _controller.Check(new[] { entry }); }

        private void DrawActivity()
        {
            var record = PackageOperations.instance.Record;
            Color color = record.state == OPERATION_STATE.FAILED ? _red : record.state == OPERATION_STATE.CANCELLED ? _amber : _accent;
            using (new EditorGUILayout.VerticalScope(_card))
            {
                _showActivity = EditorGUILayout.Foldout(_showActivity, "ACTIVITY  ·  " + record.state.ToString().Replace('_', ' '), true);
                if (!_showActivity) return;
                if (PackageOperations.instance.Busy)
                {
                    var spinner = EditorGUIUtility.IconContent("WaitSpin" + ((int)(EditorApplication.timeSinceStartup * 8) % 12).ToString("00"));
                    using (new EditorGUILayout.HorizontalScope())
                    { GUILayout.Label(spinner, GUILayout.Width(20), GUILayout.Height(20)); GUILayout.Label("Package " + (record.index + 1) + " of " + record.jobs.Count, _section); }
                }
                Notice(record.message, color);
                // Counts are real, but Unity exposes no download/install percentage for Client.Add.
                foreach (string line in record.history.Skip(Math.Max(0, record.history.Count - 8))) GUILayout.Label("• " + line, _body);
                if (record.state == OPERATION_STATE.FAILED && record.jobs.Count > record.index && GUILayout.Button("Retry failed operation", GUILayout.Height(26)))
                {
                    bool confirmed = EditorUtility.DisplayDialog("Retry package operation", string.Join("\n", record.jobs.Skip(record.index).Select(job => job.name + (job.remove ? " — remove package and its saved settings" : " — " + job.source))), "Retry", "Cancel");
                    try { PackageOperations.instance.Retry(confirmed); } catch (Exception error) { ShowNotification(new GUIContent(error.Message)); }
                }
                if (PackageOperations.instance.Busy && record.jobs.Count > record.index + 1 && GUILayout.Button("Cancel remaining queued operations")) PackageOperations.instance.CancelRemaining();
            }
        }

        private void DrawCard(BrickEntry entry)
        {
            var registration = BrickHost.Current?.Find(entry.Id);
            using (new EditorGUILayout.VerticalScope(_card))
            {
                GUILayout.Label(entry.Name, _section);
                string state = entry.Installed == null ? entry.Catalogue?.released == true ? "AVAILABLE" : "NO RELEASE AVAILABLE" : "INSTALLED";
                if (entry.Id == BrickHost.GodId) state += "  ·  ALWAYS ENABLED";
                else if (registration != null) state += "  ·  " + registration.Status.ToString().Replace('_', ' ');
                if (entry.Catalogue?.developmentOnly == true) state += "  ·  LOCAL TEST SOURCE";
                GUILayout.Label(state, _small);
                GUILayout.Space(6);
                GUILayout.Label(entry.Description, _body);
                GUILayout.Space(10);
                using (new EditorGUILayout.HorizontalScope())
                {
                    VersionLabel("INSTALLED", entry.Installed?.version ?? "—");
                    VersionLabel("AVAILABLE", entry.AvailableVersion ?? entry.Catalogue?.version ?? "Unknown");
                }
                GUILayout.Space(8);
                Notice(entry.CheckMessage, entry.UpdateState == UPDATE_STATE.FAILED || entry.UpdateState == UPDATE_STATE.VERSION_WARNING ? _amber : _accent);
                if (registration != null && registration.Status != BRICK_STATUS.RUNNING && registration.Status != BRICK_STATUS.DISABLED) Notice(registration.Message, _amber);
                if (entry.Installed != null && registration == null && entry.Id != BrickHost.DocumentationId) Notice("Installed, but no lifecycle implementation registered. Check the Console for compile or registration errors.", _amber);
                string compatibility = BrickManagerController.Compatibility(entry);
                if (compatibility.Length > 0) Notice(compatibility, _amber);
                GUILayout.Space(8);
                using (new EditorGUI.DisabledScope(_controller.Busy))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (entry.Installed == null)
                        {
                            using (new EditorGUI.DisabledScope(!entry.IsInstallable || EditorApplication.isPlayingOrWillChangePlaymode))
                                if (GUILayout.Button("Install", GUILayout.Height(28))) _controller.InstallOrUpdate(new[] { entry }, false);
                        }
                        else
                        {
                            if (GUILayout.Button(entry.UpdateState == UPDATE_STATE.FAILED ? "Retry update check" : "Check for Updates", GUILayout.Height(28))) CheckOne(entry);
                            using (new EditorGUI.DisabledScope(!entry.CanUpdate || EditorApplication.isPlayingOrWillChangePlaymode))
                                if (GUILayout.Button("Update", GUILayout.Height(28))) _controller.InstallOrUpdate(new[] { entry }, true);
                        }
                        if (GUILayout.Button("Open Website", GUILayout.Height(28))) Application.OpenURL(entry.Website);
                    }
                    if (entry.Installed != null)
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (entry.Id != BrickHost.GodId && registration != null)
                        {
                            bool enabled = BrickHost.Current.Settings.Read(entry.Id).enabled;
                            if (GUILayout.Button(enabled ? "Disable" : "Enable", GUILayout.Height(25))) { _controller.Toggle(entry, !enabled); ClearSettingsTrees(); }
                        }
                        if (registration?.Status == BRICK_STATUS.FAILED && GUILayout.Button("Retry startup", GUILayout.Height(25))) BrickHost.Current.Retry(entry.Id);
                        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                            if (GUILayout.Button("Remove", GUILayout.Height(25))) _controller.Remove(entry);
                    }
                }
                bool expanded = _expanded.Contains(entry.Id);
                bool next = EditorGUILayout.Foldout(expanded, "Dependencies, source and settings", true);
                if (next) _expanded.Add(entry.Id); else _expanded.Remove(entry.Id);
                if (next) DrawDetails(entry, registration);
            }
            GUILayout.Space(10);
        }

        private void DrawDetails(BrickEntry entry, BrickRegistration registration)
        {
            GUILayout.Space(8);
            GUILayout.Label(entry.Id, _small);
            if (entry.Installed != null)
            {
                GUILayout.Label("Source: " + entry.Installed.source, _body);
                EditorGUILayout.SelectableLabel(entry.Installed.packageId, _body, GUILayout.Height(_body.CalcHeight(new GUIContent(entry.Installed.packageId), position.width - 100)));
                foreach (var dependency in entry.Installed.dependencies) GUILayout.Label("Requires " + dependency.name + " " + dependency.version, _body);
                var dependents = BrickInventory.Dependents(entry.Id, PackageInfo.GetAllRegisteredPackages());
                if (dependents.Length > 0) GUILayout.Label("Required by: " + string.Join(", ", dependents) + ". Remove these first to remove this package.", _body);
            }
            else foreach (var dependency in entry.Catalogue?.dependencies ?? Array.Empty<CatalogueDependency>()) GUILayout.Label("Requires " + dependency.id + " ≥ " + dependency.minimumVersion, _body);
            GUILayout.Label("Required tools: Odin Inspector and Quantum Console (installed separately).", _body);
            if (entry.IsLocal) GUILayout.Label("Development source is managed outside release updates. God will not delete an embedded source directory.", _body);
            if (registration?.Brick is IBrickSettingsEditor editor && editor.Settings != null)
            {
                if (!_settingsTrees.TryGetValue(entry.Id, out var tree) || !ReferenceEquals(tree.WeakTargets[0], editor.Settings))
                {
                    tree?.Dispose(); tree = PropertyTree.Create(editor.Settings); _settingsTrees[entry.Id] = tree;
                }
                using (new EditorGUI.DisabledScope(_controller.Busy))
                {
                    EditorGUI.BeginChangeCheck(); tree.Draw(false);
                    if (EditorGUI.EndChangeCheck()) editor.Save();
                }
                string actionKey = entry.Id + "/actions";
                if (!_settingsTrees.TryGetValue(actionKey, out var actions) || !ReferenceEquals(actions.WeakTargets[0], registration.Brick))
                { actions?.Dispose(); actions = PropertyTree.Create(registration.Brick); _settingsTrees[actionKey] = actions; }
                using (new EditorGUI.DisabledScope(_controller.Busy)) actions.Draw(false);
            }
        }

        private void VersionLabel(string title, string value)
        { using (new EditorGUILayout.VerticalScope()) { GUILayout.Label(title, _small); GUILayout.Label(value, _section); } }
        private void Notice(string message, Color color)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            var rect = GUILayoutUtility.GetRect(new GUIContent(message), _body, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(new Rect(rect.x, rect.y + 2, 3, Mathf.Max(12, rect.height - 4)), color);
            GUI.Label(new Rect(rect.x + 10, rect.y, rect.width - 10, rect.height), message, _body);
        }
        private void Styles()
        {
            if (_title != null) return;
            _title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 26, wordWrap = true };
            _body = new GUIStyle(EditorStyles.wordWrappedLabel) { fontSize = 12, richText = false, padding = new RectOffset(0, 0, 2, 2) };
            _small = new GUIStyle(EditorStyles.miniLabel) { fontSize = 10, wordWrap = true, normal = { textColor = EditorGUIUtility.isProSkin ? new Color(.65f, .7f, .74f) : new Color(.3f, .35f, .4f) } };
            _section = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14, wordWrap = true };
            _card = new GUIStyle(EditorStyles.helpBox) { padding = new RectOffset(16, 16, 14, 14), margin = new RectOffset(0, 0, 0, 0) };
        }

        /// <summary>Loads a selected local test catalogue for controlled install/update validation.</summary>
        [MenuItem("Tools/Geurts Game Forge/Development/Load Test Catalogue")]
        public static void LoadTestCatalogue()
        {
            string path = EditorUtility.OpenFilePanel("Select a data-only test catalogue", "", "json");
            if (string.IsNullOrEmpty(path)) return;
            Open();
            var window = GetWindow<BrickManagerWindow>();
            try { window._controller.Catalogue.LoadDevelopment(path); } catch (Exception error) { EditorUtility.DisplayDialog("Catalogue could not be loaded", error.Message, "Close"); }
        }

        /// <summary>Leaves controlled local catalogue mode and resumes the authoritative documentation source.</summary>
        [MenuItem("Tools/Geurts Game Forge/Development/Use Authoritative Catalogue")]
        public static void UseAuthoritativeCatalogue()
        {
            SessionState.EraseString("GeurtsGod.DevelopmentCatalogue");
            Open();
            var window = GetWindow<BrickManagerWindow>();
            window._controller.Catalogue.LoadLocal();
            window._controller.Rebuild();
            window.RefreshOnOpen();
        }
    }
}
