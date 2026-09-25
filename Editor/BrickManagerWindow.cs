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
    public sealed partial class BrickManagerWindow : OdinEditorWindow
    {
        private BrickManagerController _controller;
        private IDisposable _forgeStatusSubscription;
        [NonSerialized] private GUIStyle _body, _small, _card, _section, _dependency, _frame;
        [NonSerialized] private ForgeEditorTheme _theme;
        [NonSerialized] private Texture2D _furnace, _workingFurnace;
        private readonly ForgeActivityAnimation _furnaceAnimation = new ForgeActivityAnimation();
        private readonly Dictionary<string, PropertyTree> _settingsTrees = new Dictionary<string, PropertyTree>();
        private readonly HashSet<string> _expanded = new HashSet<string>();
        private string _search = "";
        private bool _showActivity = true;
        private bool _needsCheck;
        private double _nextDependencyRefresh;
        private double _nextFurnaceRetry;
        private Vector2 _scroll;
        private string _displayedActivity;
        internal Action<BrickEntry, Rect> UpdateButtonDrawnForTests;
        internal Action<BrickEntry, string> UpdateNoticeDrawnForTests;
        internal Action<Rect, bool> DeveloperHeaderDrawnForTests;
        internal Action<string, string, bool, Rect> ForgeStatusDrawnForTests;
        internal Action<Rect, Texture2D> FurnaceDrawnForTests;
        internal Action<Rect, Texture2D, int, bool> FurnaceAnimationDrawnForTests;
        internal Action<Rect, Rect, Rect, string, int, bool> PinnedActivityDrawnForTests;
        internal Action<string, bool, Rect> DocumentationContentDrawnForTests;
        internal Func<string> ActivityForTests;
        private static readonly Color _green = ForgeEditorTheme.Green;
        private static readonly Color _blue = ForgeEditorTheme.Muted;
        private static readonly Color _accent = ForgeEditorTheme.Green;
        private static readonly Color _amber = ForgeEditorTheme.Warning;
        private static readonly Color _red = ForgeEditorTheme.Error;

        /// <summary>Opens the real Odin interface and schedules a catalogue refresh.</summary>
        [MenuItem("Tools/Geurts Game Forge/Game Forge God")]
        public static void Open()
        {
            var window = GetWindow<BrickManagerWindow>();
            window.titleContent = new GUIContent("Game Forge God", EditorGUIUtility.IconContent("Package Manager").image);
            window.minSize = new Vector2(560, 440);
            window.Show();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            WindowPadding = Vector4.zero;
            UseScrollView = false;
            titleContent = new GUIContent("Game Forge God", EditorGUIUtility.IconContent("Package Manager").image);
            _nextFurnaceRetry = 0;
            TryLoadFurnaceTextures();
            OnEndGUI += DrawDeveloperOutline;
            _controller = new BrickManagerController();
            InitializeDependencies();
            _controller.Changed += Repaint;
            PackageOperations.Changed += OperationChanged;
            Events.registeredPackages += PackagesChanged;
            EditorApplication.update += Tick;
            _forgeStatusSubscription = BuildForgeStatus.Subscribe(Repaint);
            DocumentationBridge.Changed += DocumentationChanged;
            if (!Application.isBatchMode) EditorApplication.delayCall += RefreshOnOpen;
        }
        protected override void OnDisable()
        {
            _forgeStatusSubscription?.Dispose();
            _forgeStatusSubscription = null;
            DocumentationBridge.Changed -= DocumentationChanged;
            _furnaceAnimation.Reset();
            // These are imported shared assets; release our references, never destroy the assets.
            _furnace = _workingFurnace = null;
            DisposeDependencies();
            if (_controller != null) _controller.Changed -= Repaint;
            PackageOperations.Changed -= OperationChanged;
            Events.registeredPackages -= PackagesChanged;
            EditorApplication.update -= Tick;
            EditorApplication.delayCall -= RefreshOnOpen;
            ClearSettingsTrees();
            OnEndGUI -= DrawDeveloperOutline;
            _theme?.Dispose(); _theme = null;
            _body = _small = _card = _section = _dependency = _frame = null;
            base.OnDisable();
        }

        // Own only the outer scrolling frame; Odin still draws the dashboard and settings trees.
        protected override void DrawEditors()
        {
            Styles();
            EditorGUI.DrawRect(new Rect(0, 0, position.width, position.height), ForgeEditorTheme.Background);
            using (_theme.Scope())
            {
                // Sample once for the whole draw: both furnaces share the same state and frame.
                if (Event.current.type == EventType.Layout) _displayedActivity = CurrentActivity;
                _furnaceAnimation.Advance(_displayedActivity != null, EditorApplication.timeSinceStartup);
                DrawPinnedActivity();
                bool developerMode = DeveloperModeSettings.instance.Enabled;
                if (developerMode) DrawDeveloperHeader();
                using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll))
                {
                    _scroll = scroll.scrollPosition;
                    if (!developerMode) DrawDeveloperHeader();
                    using (new EditorGUILayout.VerticalScope(_frame)) base.DrawEditors();
                }
            }
        }

        private void DrawPinnedActivity()
        {
            const float padding = 12, inset = 16, iconSize = 48, gap = 12;
            string message = _displayedActivity == null ? "Idle · No operation in progress." : "Working · " + _displayedActivity;
            var content = new GUIContent(message, message);
            float textWidth = Mathf.Max(1, position.width - inset * 2 - iconSize - gap);
            float textHeight = _body.CalcHeight(content, textWidth);
            float height = Mathf.Max(iconSize, textHeight) + padding * 2;
            Rect row = GUILayoutUtility.GetRect(0, height, GUILayout.ExpandWidth(true));
            var imageRect = new Rect(row.xMax - inset - iconSize, row.center.y - iconSize * .5f, iconSize, iconSize);
            var textRect = new Rect(row.x + inset, row.center.y - textHeight * .5f,
                Mathf.Max(1, imageRect.x - gap - row.x - inset), textHeight);
            EditorGUI.DrawRect(row, ForgeEditorTheme.Panel);
            EditorGUI.DrawRect(new Rect(row.x, row.yMax - 1, row.width, 1), ForgeEditorTheme.Border);
            GUI.Label(textRect, content, _body);
            DrawFurnaceImage(imageRect);
            if (Event.current.type == EventType.Repaint)
            {
                Vector2 offset = GUIUtility.GUIToScreenPoint(Vector2.zero) - position.position;
                PinnedActivityDrawnForTests?.Invoke(new Rect(row.position + offset, row.size),
                    new Rect(textRect.position + offset, textRect.size), new Rect(imageRect.position + offset, imageRect.size),
                    message, _furnaceAnimation.Frame, _furnaceAnimation.IsWorking && _workingFurnace);
            }
        }

        private void DrawDeveloperHeader()
        {
            bool enabled = DeveloperModeSettings.instance.Enabled;
            using (var header = new EditorGUILayout.VerticalScope(_card))
            {
                if (enabled && Event.current.type == EventType.Repaint) EditorGUI.DrawRect(header.rect, new Color(.55f, .08f, .08f, .25f));
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(enabled ? "DEVELOPER MODE" : "PACKAGE RELEASE MODE", _section);
                    using (new EditorGUI.DisabledScope(_controller.Busy || EditorApplication.isPlayingOrWillChangePlaymode))
                        if (GUILayout.Button(enabled ? "Turn Off Developer Mode" : "Enable Developer Mode", GUILayout.Width(205), GUILayout.Height(28)))
                            Defer(() => { _controller.SetDeveloperMode(!enabled); Repaint(); if (!_controller.Busy) CheckAll(); });
                }
                GUILayout.Label("Developer Mode is for Geurts Game Forge package developers only.", _body);
                if (enabled) GUILayout.Label("Local source folders and test catalogues are enabled.", _small);
                if (Event.current.type == EventType.Repaint) DeveloperHeaderDrawnForTests?.Invoke(new Rect(GUIUtility.GUIToScreenPoint(header.rect.position) - position.position, header.rect.size), enabled);
            }
        }

        private void DrawDeveloperOutline()
        {
            if (!DeveloperModeSettings.instance.Enabled || Event.current.type != EventType.Repaint) return;
            const float width = 4;
            EditorGUI.DrawRect(new Rect(0, 0, position.width, width), _red);
            EditorGUI.DrawRect(new Rect(0, position.height - width, position.width, width), _red);
            EditorGUI.DrawRect(new Rect(0, 0, width, position.height), _red);
            EditorGUI.DrawRect(new Rect(position.width - width, 0, width, position.height), _red);
        }
        private async void RefreshOnOpen() { if (this != null) await _controller.RefreshAndCheck(); }
        private void OnFocus() => BuildForgeStatus.RequestRefresh();
        private void PackagesChanged(PackageRegistrationEventArgs args) { ClearSettingsTrees(); _controller.Rebuild(); _needsCheck = true; }
        private void OperationChanged() { _controller.Rebuild(); if (PackageOperations.instance.Record.state == OPERATION_STATE.SUCCEEDED) _needsCheck = true; Repaint(); }
        private void DocumentationChanged() { BuildForgeStatus.RequestRefresh(); Repaint(); }
        private void Tick()
        {
            if (_controller == null) return;
            if (TryLoadFurnaceTextures()) Repaint();
            string activity = CurrentActivity;
            if (_furnaceAnimation.Advance(activity != null, EditorApplication.timeSinceStartup)) Repaint();
            if (_controller.Busy || DocumentationBridge.IsBusy) return;
            if (_needsCheck) { _needsCheck = false; Defer(CheckAll); }
            else if (EditorApplication.timeSinceStartup >= _nextDependencyRefresh)
            {
                _nextDependencyRefresh = EditorApplication.timeSinceStartup + .25;
                Repaint();
            }
        }

        // A package's scripts can reload before its images finish importing. Retry only missing assets.
        private bool TryLoadFurnaceTextures()
        {
            if ((_furnace && _workingFurnace) || EditorApplication.isUpdating || EditorApplication.isCompiling ||
                EditorApplication.timeSinceStartup < _nextFurnaceRetry) return false;
            _nextFurnaceRetry = EditorApplication.timeSinceStartup + 1;
            bool loaded = false;
            if (!_furnace)
            {
                _furnace = AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.geurts.gameforge.god/Editor/Art/ForgeFurnaceIdle.png");
                loaded = _furnace != null;
            }
            if (!_workingFurnace)
            {
                _workingFurnace = AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.geurts.gameforge.god/Editor/Art/ForgeFurnaceWorking.png");
                loaded |= _workingFurnace != null;
            }
            return loaded;
        }

        private void ClearSettingsTrees() { foreach (var tree in _settingsTrees.Values) tree.Dispose(); _settingsTrees.Clear(); }

        [OnInspectorGUI]
        private void DrawDashboard()
        {
            Styles();
            GUILayout.Label("GEURTS  /  GAME FORGE", _theme.Eyebrow);
            GUILayout.Label("Game Forge God", _theme.Title);
            DrawFurnace();
            GUILayout.Label("Install, coordinate and maintain your game development bricks.", _body);
            GUILayout.Space(14);
            int installed = _controller.Entries.Count(item => item.Installed != null);
            int available = _controller.Entries.Count(item => item.PackageState == PACKAGE_STATE.AVAILABLE);
            int planned = _controller.Entries.Count(item => item.IsPlanned);
            int running = BrickHost.Current?.Registrations.Count(item => item.Status == BRICK_STATUS.RUNNING) ?? 0;
            GUILayout.Label(installed + " INSTALLED     ·     " + available + " AVAILABLE     ·     " + planned + " PLANNED", _small);
            GUILayout.Label(running + " RUNNING     ·     UNITY " + Application.unityVersion, _small);
            GUILayout.Space(14);
            DrawForgeStatus();
            GUILayout.Space(10);
            DrawToolbar();
            GUILayout.Space(10);
            Notice(_controller.Catalogue.Message, _controller.Catalogue.Failed ? _amber : _accent);
            if (_controller.Catalogue.Failed && !_controller.Busy && GUILayout.Button("Retry catalogue refresh", GUILayout.Height(25))) Defer(RefreshOnOpen);
            if (EditorApplication.isPlayingOrWillChangePlaymode) Notice("Play Mode: lifecycle toggles are available. Exit Play Mode before installing, updating or removing packages.", _amber);
            string tools = BrickManagerController.ToolProblem();
            if (tools != null) Notice(tools, _red);
            if (!string.IsNullOrEmpty(_controller.Message)) Notice(_controller.Message, _accent);
            if (!DeveloperModeSettings.instance.Enabled && _controller.Entries.Any(item => item.IsLocal))
                Notice("Local package sources are still active. Update overwrites their local changes with the published version after a warning.", _amber);
            GUILayout.Space(10);
            DrawActivity();
            GUILayout.Space(12);
            DrawDependencies();
            GUILayout.Space(16);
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

        private void DrawFurnace()
        {
            GUILayout.Space(6);
            Rect row = GUILayoutUtility.GetRect(0, 144, GUILayout.ExpandWidth(true));
            float size = Mathf.Min(row.width, row.height);
            var imageRect = new Rect(row.center.x - size * .5f, row.y, size, size);
            Texture2D image = DrawFurnaceImage(imageRect);
            if (Event.current.type == EventType.Repaint)
            {
                FurnaceDrawnForTests?.Invoke(imageRect, image);
                FurnaceAnimationDrawnForTests?.Invoke(imageRect, image, _furnaceAnimation.Frame, _furnaceAnimation.IsWorking && _workingFurnace);
            }
            GUILayout.Label(_displayedActivity == null ? "Idle" : "Working · " + _displayedActivity, _small);
            GUILayout.Space(6);
        }

        private Texture2D DrawFurnaceImage(Rect imageRect)
        {
            bool animated = _furnaceAnimation.IsWorking && _workingFurnace;
            Texture2D image = animated ? _workingFurnace : _furnace;
            if (image)
            {
                if (animated) GUI.DrawTextureWithTexCoords(imageRect, image, ForgeActivityAnimation.FrameUv(_furnaceAnimation.Frame), true);
                else GUI.DrawTexture(imageRect, image, ScaleMode.ScaleToFit, true);
            }
            return image;
        }

        // Only active work animates. Missing setup, missing tools and failures are idle states.
        private string CurrentActivity
        {
            get
            {
                if (ActivityForTests != null) return ActivityForTests();
                if (DocumentationBridge.IsBusy) return "Documentation companion operation in progress.";
                if (PackageOperations.instance.Busy) return PackageOperations.instance.Record.message;
                if (_controller?.Catalogue.Busy == true) return _controller.Catalogue.Message;
                if (_controller?.Checking == true) return _controller.Message;
                if (BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy) return "Building forge setup";
                if (EditorApplication.isCompiling) return "Compiling scripts";
                if (EditorApplication.isUpdating) return "Importing assets";
                if (!BuildForgeStatus.IsCurrent && BuildForgeStatus.WaitingReason == null) return "Verifying forge setup";
                return null;
            }
        }

        private void DrawToolbar()
        {
            string updateAllDisabledReason = _controller.UpdateAllDisabledReason;
            using (new EditorGUI.DisabledScope(_controller.Busy))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("↻  Refresh Catalogue", GUILayout.Height(30))) Defer(RefreshOnOpen);
                    if (GUILayout.Button("Check All for Updates", GUILayout.Height(30))) Defer(RefreshOnOpen);
                }
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!_controller.Entries.Any(item => item.IsInstallable)))
                        if (GUILayout.Button("Install All", GUILayout.Height(28))) Defer(() => _controller.InstallOrUpdate(_controller.Entries, false));
                    using (new EditorGUI.DisabledScope(updateAllDisabledReason != null))
                        if (GUILayout.Button(new GUIContent("Update All", updateAllDisabledReason ?? "Update all eligible bricks."), GUILayout.Height(28))) Defer(() => _controller.InstallOrUpdate(_controller.Entries, true));
                }
            }
            if (updateAllDisabledReason != null) Notice("Update All unavailable: " + updateAllDisabledReason, _amber);
        }

        private void DrawForgeStatus()
        {
            bool current = BuildForgeStatus.IsCurrent;
            bool ready = BuildForgeStatus.IsComplete;
            string heading = ready ? "✓ Forge ready" : current ? "Forge setup needs attention" :
                BuildForgeStatus.WaitingReason != null ? "Forge verification paused" : "Checking forge setup…";
            string detail;
            if (!current) detail = BuildForgeStatus.WaitingReason ?? "Checking your ignore rules, Codex guide, project folders, bootstrap scenes and game design context.";
            else if (ready) detail = "All " + BuildForgeStatus.StepCount + " setup steps are verified. Your forge is ready to use.";
            else
            {
                int next = BuildForgeStatus.NextStep;
                var step = BuildForgeStatus.Steps[next];
                detail = BuildForgeStatus.CompletedCount + " of " + BuildForgeStatus.StepCount + " steps complete. Next: " + step.Name + ".\n" + step.Detail +
                    "\nOpen Build Forge to complete the highlighted setup steps.";
            }
            using (var card = new EditorGUILayout.VerticalScope(_card))
            {
                GUILayout.Label(heading, _section);
                Notice(detail, ready ? _green : current ? _amber : _blue);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(new GUIContent(ready ? "Open Build Forge" : "Build Forge — complete setup",
                        "Open the setup checklist. No installation runs until you select a step."), GUILayout.Height(30))) OpenForgeSetup();
                    using (new EditorGUI.DisabledScope(BuildForgeStatus.WaitingReason != null))
                        if (GUILayout.Button("Recheck", GUILayout.Width(85), GUILayout.Height(30))) BuildForgeStatus.RequestRefresh();
                }
                if (Event.current.type == EventType.Repaint) ForgeStatusDrawnForTests?.Invoke(heading, detail, ready, card.rect);
            }
        }

        internal void OpenForgeSetup() => Defer(BuildForgeSetup.ShowBuildForge);
        private async void CheckAll() { await _controller.Check(_controller.Entries); }

        // Modal confirmations and package changes must run after Odin's current layout has finished.
        internal void Defer(Action action) { EditorApplication.delayCall += () => { if (this != null) action(); }; }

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
                if (record.state == OPERATION_STATE.FAILED && record.jobs.Count > record.index && GUILayout.Button("Retry failed operation", GUILayout.Height(26))) Defer(() =>
                {
                    bool confirmed = EditorUtility.DisplayDialog("Retry package operation", string.Join("\n", record.jobs.Skip(record.index).Select(job => job.name + (job.remove ? " — remove package and its saved settings" : " — " + job.source))), "Retry", "Cancel");
                    try { PackageOperations.instance.Retry(confirmed); } catch (Exception error) { ShowNotification(new GUIContent(error.Message)); }
                });
                if (PackageOperations.instance.Busy && record.jobs.Count > record.index + 1 && GUILayout.Button("Cancel remaining queued operations")) Defer(() => PackageOperations.instance.CancelRemaining());
            }
        }

        private void DrawCard(BrickEntry entry)
        {
            var registration = BrickHost.Current?.Find(entry.Id);
            var status = BrickCardStatus.Read(entry, PackageOperations.instance.Record);
            string updateDisabledReason = entry.Installed != null ? _controller.UpdateDisabledReason(entry) : null;
            Color color = StatusColor(status.Tone);
            using (var card = new EditorGUILayout.VerticalScope(_card))
            {
                if (Event.current.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(card.rect, new Color(color.r, color.g, color.b, 0.06f));
                    EditorGUI.DrawRect(new Rect(card.rect.x, card.rect.y, 4, card.rect.height), color);
                }
                GUILayout.Label(entry.Name, _section);
                string state = entry.PackageState.ToString();
                if (entry.Id == BrickHost.GodId && entry.Installed != null) state += "  ·  ALWAYS ENABLED";
                else if (registration != null) state += "  ·  " + registration.Status.ToString().Replace('_', ' ');
                if (entry.Catalogue?.developmentOnly == true) state += "  ·  LOCAL TEST SOURCE";
                Color previous = GUI.contentColor;
                GUI.contentColor = color; GUILayout.Label(state, _small); GUI.contentColor = previous;
                if (!entry.IsPlanned) GUILayout.Label(status.Label, _small);
                GUILayout.Space(6);
                GUILayout.Label(entry.Description, _body);
                if (entry.Id == BrickHost.DocumentationId)
                {
                    GUILayout.Space(6);
                    GUILayout.Label("Required external dependencies", _small);
                    string[] tools = entry.Catalogue?.requiredTools;
                    if (tools == null || tools.Length == 0)
                        tools = new[] { "Odin Inspector", "Quantum Console" };
                    foreach (string tool in tools)
                    {
                        var dependencyStatus = BrickManagerController.ToolStatus(tool);
                        var content = new GUIContent(tool + " — Required · " + dependencyStatus.Message);
                        Rect box = GUILayoutUtility.GetRect(content, _dependency, GUILayout.ExpandWidth(true));
                        if (Event.current.type == EventType.Repaint)
                        {
                            EditorGUI.DrawRect(box, ForgeEditorTheme.Panel);
                            EditorGUI.DrawRect(new Rect(box.x, box.y, 3, box.height), dependencyStatus.Background);
                        }
                        GUI.Label(box, content, _dependency);
                        GUILayout.Space(4);
                    }
                    GUILayout.Label("Import licensed copies separately before using this package.", _small);
                }
                GUILayout.Space(10);
                if (!entry.IsPlanned)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        VersionLabel("INSTALLED", entry.Installed?.version ?? "—");
                        VersionLabel(entry.IsLocal ? "PUBLISHED VERSION" : "AVAILABLE FROM SOURCE", entry.AvailableVersion ?? (entry.UpdateState == UPDATE_STATE.CHECKING ? "Checking…" : "Unknown"));
                    }
                    if (!entry.IsLocal && (entry.Installed?.git != null || entry.TargetCommit != null))
                        GUILayout.Label("Installed Git: " + UpdateChecker.Short(entry.Installed?.git?.hash) + "     Available Git: " + UpdateChecker.Short(entry.TargetCommit), _small);
                    if (entry.LastChecked.HasValue) GUILayout.Label("Last checked: " + entry.LastChecked.Value.ToString("HH:mm:ss, d MMM yyyy"), _small);
                    GUILayout.Space(8);
                    DrawProgress(status, color);
                }
                Notice(status.Message, color);
                if (registration != null && registration.Status != BRICK_STATUS.RUNNING && registration.Status != BRICK_STATUS.DISABLED) Notice(registration.Message, _amber);
                if (entry.Installed != null && registration == null && entry.Id != BrickHost.DocumentationId) Notice("Installed, but no lifecycle implementation registered. Check the Console for compile or registration errors.", _amber);
                string compatibility = BrickManagerController.Compatibility(entry, false);
                if (compatibility.Length > 0) Notice(compatibility, _amber);
                GUILayout.Space(8);
                using (new EditorGUI.DisabledScope(_controller.Busy))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (entry.PackageState == PACKAGE_STATE.AVAILABLE)
                        {
                            if (GUILayout.Button(entry.UpdateState == UPDATE_STATE.FAILED ? "Retry check" : "Check Availability", GUILayout.Height(28))) Defer(RefreshOnOpen);
                            using (new EditorGUI.DisabledScope(!entry.IsInstallable || EditorApplication.isPlayingOrWillChangePlaymode))
                                if (GUILayout.Button(entry.Id == BrickHost.DocumentationId ? "Install Package" : "Install", GUILayout.Height(28))) Defer(() => _controller.InstallOrUpdate(new[] { entry }, false));
                        }
                        else if (entry.Installed != null)
                        {
                            // Refresh release pins and dependency availability as well as the installed source.
                            if (GUILayout.Button(entry.UpdateState == UPDATE_STATE.FAILED ? "Retry update check" : "Check for Updates", GUILayout.Height(28))) Defer(RefreshOnOpen);
                            using (new EditorGUI.DisabledScope(updateDisabledReason != null))
                            {
                                if (GUILayout.Button(new GUIContent(entry.Id == BrickHost.DocumentationId ? "Update Package" : "Update", updateDisabledReason ?? "Update this brick to the verified release."), GUILayout.Height(28))) Defer(() => _controller.InstallOrUpdate(new[] { entry }, true));
                                if (Event.current.type == EventType.Repaint) UpdateButtonDrawnForTests?.Invoke(entry, GUILayoutUtility.GetLastRect());
                            }
                        }
                        if (GUILayout.Button(entry.IsPlanned ? "View Plans" : "Open Website", GUILayout.Height(28))) Application.OpenURL(entry.Website);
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
                            if (GUILayout.Button("Remove", _theme.DangerButton, GUILayout.Height(25))) Defer(() => _controller.Remove(entry));
                    }
                }
                if (updateDisabledReason != null) Notice("Update unavailable: " + updateDisabledReason, _amber);
                if (Event.current.type == EventType.Repaint) UpdateNoticeDrawnForTests?.Invoke(entry, updateDisabledReason);
                if (entry.Id == BrickHost.DocumentationId) DrawDocumentationContent(entry);
                if (DeveloperModeSettings.instance.Enabled && !entry.IsPlanned)
                    using (new EditorGUI.DisabledScope(_controller.Busy || EditorApplication.isPlayingOrWillChangePlaymode))
                        if (GUILayout.Button("Use Local Source Folder", GUILayout.Height(26))) Defer(() =>
                        {
                            string folder = EditorUtility.OpenFolderPanel("Select " + entry.Name + " source folder", DeveloperModeSettings.instance.SourceFor(entry.Id) ?? "", "");
                            if (!string.IsNullOrEmpty(folder)) _controller.UseLocalSource(entry, folder);
                        });
                bool expanded = _expanded.Contains(entry.Id);
                bool next = EditorGUILayout.Foldout(expanded, "Dependencies, source and settings", true);
                if (next) _expanded.Add(entry.Id); else _expanded.Remove(entry.Id);
                if (next) DrawDetails(entry, registration);
            }
            GUILayout.Space(10);
        }

        private void DrawDocumentationContent(BrickEntry entry)
        {
            GUILayout.Space(12);
            GUILayout.Label("DOCUMENTATION CONTENT", _section);
            GUILayout.Label("The project guidance is updated separately from the Documentation editor package above.", _body);
            if (entry.Installed != null && DocumentationBridge.SupportsContentActions)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    VersionLabel("INSTALLED GUIDANCE", DocumentationBridge.InstalledContentVersion);
                    VersionLabel("AVAILABLE GUIDANCE", DocumentationBridge.AvailableContentVersion);
                }
            }
            Notice(DocumentationBridge.StatusMessage, DocumentationBridge.ContentFailed ? _red : _accent);
            string unavailable = _controller.Busy ? "Wait for the current catalogue, package or Unity operation to finish." :
                DocumentationBridge.ContentActionUnavailableReason;
            using (new EditorGUI.DisabledScope(unavailable != null))
            {
                if (GUILayout.Button(new GUIContent("Update Geurts Game Forge Documentation", unavailable ??
                    "Install or replace the project guidance. The Documentation companion will show the exact replacement targets for confirmation."), GUILayout.Height(30)))
                    Defer(() => RunDocumentationAction(DocumentationBridge.UpdateContent));
                if (Event.current.type == EventType.Repaint)
                    DocumentationContentDrawnForTests?.Invoke(DocumentationBridge.StatusMessage, unavailable == null, GUILayoutUtility.GetLastRect());
                if (GUILayout.Button(new GUIContent("Check Documentation Content", unavailable ?? "Check the official documentation source for updates."), GUILayout.Height(25)))
                    Defer(CheckDocumentationContent);
            }
            if (unavailable != null) Notice("Documentation action unavailable: " + unavailable, _amber);
            using (new EditorGUI.DisabledScope(!DocumentationBridge.IsInstalled))
                if (GUILayout.Button("Open Documentation", GUILayout.Height(25))) Defer(() => RunDocumentationAction(DocumentationBridge.OpenDocumentation));
        }

        private async void CheckDocumentationContent()
        {
            try { await DocumentationBridge.CheckContentForUpdatesAsync(); }
            catch (Exception error) { if (this != null) ShowNotification(new GUIContent(error.Message)); }
        }

        private void RunDocumentationAction(Action action)
        {
            try { action(); }
            catch (Exception error) { ShowNotification(new GUIContent(error.Message)); }
        }

        private void DrawDetails(BrickEntry entry, BrickRegistration registration)
        {
            GUILayout.Space(8);
            GUILayout.Label(entry.Id, _small);
            if (!string.IsNullOrEmpty(entry.CheckedSource)) GUILayout.Label("Checked source: " + entry.CheckedSource, _body);
            if (entry.Catalogue?.released == true) GUILayout.Label("Catalogue snapshot: " + entry.Catalogue.version + ". Installed Git branches are checked directly; the catalogue supplies pinned release installations.", _body);
            if (entry.Installed != null)
            {
                GUILayout.Label("Source: " + entry.Installed.source, _body);
                EditorGUILayout.SelectableLabel(entry.Installed.packageId, _body, GUILayout.Height(_body.CalcHeight(new GUIContent(entry.Installed.packageId), position.width - 100)));
                foreach (var dependency in entry.Installed.dependencies) GUILayout.Label("Requires " + dependency.name + " " + dependency.version, _body);
                var dependents = BrickInventory.Dependents(entry.Id, PackageInfo.GetAllRegisteredPackages());
                if (dependents.Length > 0) GUILayout.Label("Required by: " + string.Join(", ", dependents) + ". Remove these first to remove this package.", _body);
            }
            else foreach (var dependency in entry.Catalogue?.dependencies ?? Array.Empty<CatalogueDependency>())
                GUILayout.Label("Requires " + dependency.id + (string.IsNullOrEmpty(dependency.minimumVersion) ? " (version selected on release)" : " ≥ " + dependency.minimumVersion), _body);
            if (entry.Id != BrickHost.DocumentationId)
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

        private static Color StatusColor(CARD_TONE tone)
        {
            switch (tone)
            {
                case CARD_TONE.GREEN: return _green;
                case CARD_TONE.ORANGE: return _amber;
                case CARD_TONE.BLUE: return _blue;
                case CARD_TONE.RED: return _red;
                case CARD_TONE.PURPLE: return ForgeEditorTheme.Muted;
                default: return ForgeEditorTheme.Muted;
            }
        }

        private static void DrawProgress(BrickCardStatus status, Color color)
        {
            Rect track = GUILayoutUtility.GetRect(0, 7, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(track, new Color(0, 0, 0, 0.18f));
            if (status.Busy)
            {
                float width = track.width * 0.24f;
                float position = Mathf.PingPong((float)EditorApplication.timeSinceStartup * 0.55f, 1);
                EditorGUI.DrawRect(new Rect(track.x + position * (track.width - width), track.y, width, track.height), color);
            }
            else if (status.Progress > 0)
                EditorGUI.DrawRect(new Rect(track.x, track.y, track.width * status.Progress, track.height), color);
            GUILayout.Space(6);
        }
        private void Notice(string message, Color color)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                // Reserve the accent inset before measuring wrapped text so its last line stays visible.
                GUILayout.Space(10);
                var rect = GUILayoutUtility.GetRect(new GUIContent(message), _body, GUILayout.ExpandWidth(true));
                EditorGUI.DrawRect(new Rect(rect.x - 10, rect.y + 2, 3, Mathf.Max(12, rect.height - 4)), color);
                GUI.Label(rect, message, _body);
            }
        }
        private void Styles()
        {
            _theme = _theme ?? new ForgeEditorTheme();
            if (_body != null && _small != null && _card != null && _section != null && _dependency != null && _frame != null) return;
            _frame = new GUIStyle { padding = new RectOffset(22, 22, 18, 18) };
            _body = new GUIStyle(_theme.Body) { richText = false, padding = new RectOffset(0, 0, 2, 2) };
            _dependency = new GUIStyle(_body) { padding = new RectOffset(8, 8, 6, 6), normal = { textColor = Color.white } };
            _small = _theme.Small;
            _section = _theme.Section;
            _card = new GUIStyle(_theme.Card) { padding = new RectOffset(16, 16, 14, 14), margin = new RectOffset(0, 0, 0, 0) };
        }

        /// <summary>Loads a selected local test catalogue for controlled install/update validation.</summary>
        [MenuItem("Tools/Geurts Game Forge/Development/Load Test Catalogue")]
        public static void LoadTestCatalogue()
        {
            if (!DeveloperModeSettings.instance.Enabled) { Open(); return; }
            string path = EditorUtility.OpenFilePanel("Select a data-only test catalogue", "", "json");
            if (string.IsNullOrEmpty(path)) return;
            Open();
            var window = GetWindow<BrickManagerWindow>();
            try { window._controller.Catalogue.LoadDevelopment(path); } catch (Exception error) { EditorUtility.DisplayDialog("Catalogue could not be loaded", error.Message, "Close"); }
        }

        [MenuItem("Tools/Geurts Game Forge/Development/Load Test Catalogue", true)]
        private static bool CanLoadTestCatalogue() => DeveloperModeSettings.instance.Enabled;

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
