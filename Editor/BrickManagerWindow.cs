// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using Geurts.GameForge.God.Editor.Commandments;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Odin-based package dashboard with responsive cards and visible operation outcomes.</summary>
    public sealed partial class BrickManagerWindow : OdinEditorWindow
    {
        private BrickManagerController _controller;
        private IDisposable _forgeStatusSubscription;
        [NonSerialized] private (ApiCompatibilityLevel Standalone, EditorAssembliesCompatibilityLevel Editor, bool SuppressWarnings, BuildTarget Target)? _compatibilityInputs;
        [NonSerialized] private GUIStyle _body, _small, _card, _section, _dependency, _frame, _catalogueFoldout;
        [NonSerialized] private ForgeEditorTheme _theme;
        [NonSerialized] private Texture2D _furnace, _workingFurnace;
        private readonly ForgeActivityAnimation _furnaceAnimation = new ForgeActivityAnimation();
        private readonly Dictionary<string, PropertyTree> _settingsTrees = new Dictionary<string, PropertyTree>();
        private readonly Dictionary<string, ForgeAuthoringValidation> _settingsValidations = new Dictionary<string, ForgeAuthoringValidation>();
        private readonly Dictionary<string, object> _settingsValidationTargets = new Dictionary<string, object>();
        private readonly HashSet<string> _expanded = new HashSet<string>();
        [SerializeField, HideInInspector, Tooltip("Catalogue entries opened in this window; all others start folded. Retained across script reloads.")]
        private List<string> _expandedCatalogueEntries = new List<string>();
        private string _search = "";
        [NonSerialized] private bool _showActivity, _showActivityDetails;
        private bool _needsCheck;
        [SerializeField, HideInInspector, Tooltip("Expansion of the installed-menu content section.")] private bool _showInstalledMenus = true;
        [SerializeField, HideInInspector, Tooltip("Expansion of the setup explanation; verification and setup actions remain visible.")] private bool _showForgeStatus = true;
        [SerializeField, HideInInspector, Tooltip("Expansion of guidance version details; content action outcomes remain visible.")] private bool _showDocumentationDetails = true;
        [SerializeField, HideInInspector, Tooltip("Expansion of the complete compatibility findings; the action summary stays visible.")] private bool _showCompatibilityDetails;
        [SerializeField, HideInInspector, Tooltip("Expansion of local catalogue, update-check and cancellation Help.")] private bool _showUpdateHelp;
        private Vector2 _compatibilityScroll;
        private string _measuredCompatibilityDetails, _commandmentsIdentity, _commandmentsEstimate;
        private float _compatibilityDetailsWidth, _compatibilityDetailsHeight;
        private double _nextDependencyRefresh;
        private double _nextFurnaceRetry;
        private Vector2 _scroll, _activityScroll;
        private ForgeActivityStatus _displayedActivity;
        private OperationRecord _displayedOperation;
        private string[] _displayedHistory = Array.Empty<string>();
        internal Action<BrickEntry, Rect> UpdateButtonDrawnForTests;
        internal Action<BrickEntry, Rect, bool> CatalogueCardDrawnForTests;
        internal Action<BrickEntry, Rect, Rect> BrickMenuDrawnForTests;
        internal Action<BrickEntry> OpenBrickMenuForTests;
        internal Action<BrickEntry, string> UpdateNoticeDrawnForTests;
        internal Action<string, string, bool, Rect> ForgeStatusDrawnForTests;
        internal Action<Rect, Texture2D, int, bool> PinnedForgeDrawnForTests;
        internal Action<Rect, Rect, Rect, string, int, bool> PinnedActivityDrawnForTests;
        internal Action<Rect, float?, string> PinnedProgressDrawnForTests;
        internal Action<Rect, string, bool> ActivityActionDrawnForTests;
        internal Action<bool, Rect> CompatibilityDetailsDrawnForTests;
        internal Action<string> ActivityActionForTests;
        internal Func<ForgeActivityStatus> ActivityStatusForTests;
        internal Func<OperationRecord> ActivityRecordForTests;
        internal Action<string, bool, Rect> DocumentationContentDrawnForTests;
        internal Action<CommandmentsDownloadProgress, float?, bool, Rect> DocumentationProgressDrawnForTests;
        internal Action<GUIContent, Rect, float> DocumentationHeadingDrawnForTests;
        internal Func<string> ActivityForTests;
        private static readonly Color _green = ForgeEditorTheme.Green;
        private static readonly Color _blue = ForgeEditorTheme.Muted;
        private static readonly Color _accent = ForgeEditorTheme.Green;
        private static readonly Color _amber = ForgeEditorTheme.Warning;
        private static readonly Color _red = ForgeEditorTheme.Error;

        /// <summary>Opens cached package state; the saved catalogue preference permits only a read on deliberate menu openings.</summary>
        [MenuItem("Tools/Geurts Game Forge/Game Forge God")]
        public static void Open()
        {
            var window = ForgeEditorTheme.OpenWindow<BrickManagerWindow>(new Vector2(560, 440));
            window.titleContent = new GUIContent("Game Forge God", EditorGUIUtility.IconContent("Package Manager").image);
            window.Show();
            DocumentationUpdaterController.ObserveLocalVersionForDisplay();
            window.Defer(window.RunLayoutOpening);
        }

        /// <summary>Creates the dashboard controller and subscribes to Editor, package and settings changes.</summary>
        protected override void OnEnable()
        {
            base.OnEnable();
            WindowPadding = Vector4.zero;
            UseScrollView = false;
            _showActivity = _showActivityDetails = false;
            titleContent = new GUIContent("Game Forge God", EditorGUIUtility.IconContent("Package Manager").image);
            _nextFurnaceRetry = 0;
            TryLoadFurnaceTextures();
            _controller = new BrickManagerController();
            _compatibilityInputs = null;
            BrickManagerController.RequestToolCheck();
            InitializeDependencies();
            _controller.Changed += DashboardChanged;
            EditorApplication.projectChanged += DashboardChanged;
            ObserveDashboardRegistry();
            PackageOperations.Changed += OperationChanged;
            Events.registeredPackages += PackagesChanged;
            EditorApplication.update += Tick;
            _forgeStatusSubscription = BuildForgeStatus.Subscribe(Repaint);
            DocumentationBridge.Changed += DocumentationChanged;
            ForgeSettingsValidationRegistry.Changed += SettingsRulesChanged;
            LoadAutomaticUpdateSetting();
            PrepareOpeningResume();
            EditorApplication.delayCall += RestoreBrickPanel;
        }
        /// <summary>Detaches dashboard listeners and disposes its controller, embedded views and inspector resources.</summary>
        protected override void OnDisable()
        {
            EditorApplication.delayCall -= RestoreBrickPanel;
            DisposeBrickPanel();
            _forgeStatusSubscription?.Dispose();
            _forgeStatusSubscription = null;
            DocumentationBridge.Changed -= DocumentationChanged;
            ForgeSettingsValidationRegistry.Changed -= SettingsRulesChanged;
            _furnaceAnimation.Reset();
            // These are imported shared assets; release our references, never destroy the assets.
            _furnace = _workingFurnace = null;
            DisposeDependencies();
            DisposeDashboardPresentation();
            EditorApplication.projectChanged -= DashboardChanged;
            if (_controller != null) { _controller.Changed -= DashboardChanged; _controller.Dispose(); }
            PackageOperations.Changed -= OperationChanged;
            Events.registeredPackages -= PackagesChanged;
            EditorApplication.update -= Tick;
            EditorApplication.delayCall -= RefreshOnOpen;
            EditorApplication.delayCall -= RunOpeningActions;
            EditorApplication.delayCall -= RunLayoutOpening;
            EditorApplication.delayCall -= ResumeOpeningActions;
            ClearSettingsTrees();
            _theme?.Dispose(); _theme = null;
            _body = _small = _card = _section = _dependency = _frame = _catalogueFoldout = null;
            base.OnDisable();
        }

        // Own only the outer scrolling frame; Odin still draws the dashboard and settings trees.
        /// <summary>Draws the pinned operation panel and gives Odin the scrolling dashboard area.</summary>
        protected override void DrawEditors()
        {
            if (ViewingBrickPanel) return;
            Styles();
            EditorGUI.DrawRect(new Rect(0, 0, position.width, position.height), ForgeEditorTheme.Background);
            using (_theme.Scope())
            {
                // Keep the message and animation on the same sampled operation state.
                if (Event.current.type == EventType.Layout)
                {
                    var activity = CurrentActivity;
                    if (_displayedActivity == null || activity.Heading != _displayedActivity.Heading || activity.Detail != _displayedActivity.Detail)
                        _activityScroll = Vector2.zero;
                    _displayedActivity = activity;
                    _displayedOperation = ActivityRecordForTests?.Invoke() ?? PackageOperations.instance.Record;
                    _displayedHistory = _displayedOperation.history?.Skip(Math.Max(0, _displayedOperation.history.Count - 8)).ToArray() ?? Array.Empty<string>();
                }
                _furnaceAnimation.Advance(_displayedActivity?.IsWorking == true, EditorApplication.timeSinceStartup);
                DrawEditorLayoutControls();
                DrawPinnedActivity();
                using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll))
                {
                    _scroll = scroll.scrollPosition;
                    using (new EditorGUILayout.VerticalScope(_frame)) base.DrawEditors();
                }
            }
        }

        /// <summary>Shows the sampled operation state and exposes the available activity actions.</summary>
        private void DrawPinnedActivity()
        {
            if (_displayedActivity == null) return;
            const float padding = 12, inset = 16, iconSize = 112, gap = 16;
            string message = _displayedActivity.Heading + " · " + _displayedActivity.Detail;
            string title = "Activity · " + _displayedActivity.Heading;
            float textWidth = Mathf.Max(1, position.width - inset * 2 - iconSize - gap);
            float headingHeight = _section.CalcHeight(new GUIContent(title), textWidth);
            float contentWidth = Mathf.Max(1, textWidth - 16);
            bool hasDetails = !string.IsNullOrWhiteSpace(_displayedActivity.Detail);
            float detailHeight = hasDetails && _showActivityDetails ? _body.CalcHeight(new GUIContent(_displayedActivity.Detail), contentWidth) + 4 : 0;
            string history = _showActivity ? string.Join("\n", _displayedHistory.Select(line => "• " + line)) : "";
            float historyHeight = history.Length > 0 ? _body.CalcHeight(new GUIContent(history), contentWidth) + 4 : 0;
            float contentHeight = (hasDetails ? 22 : 0) + detailHeight + (_displayedHistory.Length > 0 ? 22 : 0) + historyHeight;
            int jobCount = _displayedOperation?.jobs?.Count ?? 0;
            int jobIndex = _displayedOperation?.index ?? -1;
            string action = _controller.CanCancelMetadata ? "Cancel catalogue/update checks" :
                jobIndex >= 0 && _displayedOperation?.state == OPERATION_STATE.FAILED && jobCount > jobIndex && _displayedOperation.jobs.All(job => job != null) ? "Retry failed operation" :
                jobIndex >= 0 && _displayedOperation?.state == OPERATION_STATE.RUNNING && jobCount > jobIndex + 1 ? "Cancel remaining queued operations" : null;
            string actionUnavailable = action == "Retry failed operation" ?
                EditorApplication.isPlayingOrWillChangePlaymode ? "Exit Play Mode before retrying the package operation." :
                _displayedActivity.IsWorking || _controller.Busy ? "Wait for the current operation to finish before retrying." : null : null;
            float actionReasonHeight = actionUnavailable == null ? 0 : _small.CalcHeight(new GUIContent(actionUnavailable), textWidth) + 4;
            float actionHeight = action == null ? 0 : 32 + actionReasonHeight;
            float desiredHeight = Mathf.Ceil(Mathf.Max(iconSize, headingHeight + 12 + ForgeProgressBar.Height + contentHeight + actionHeight) + padding * 2);
            // Keep the activity visible without allowing a long result/history to consume the dashboard.
            float height = Mathf.Min(desiredHeight, Mathf.Max(iconSize + padding * 2, Mathf.Min(260, position.height * .44f)));
            Rect row = GUILayoutUtility.GetRect(0, height, GUILayout.ExpandWidth(true));
            var imageRect = new Rect(row.xMax - inset - iconSize, row.center.y - iconSize * .5f, iconSize, iconSize);
            var textRect = new Rect(row.x + inset, row.y + padding, textWidth, row.height - padding * 2);
            var headingRect = new Rect(textRect.x, textRect.y, textRect.width, headingHeight);
            var progressRect = new Rect(textRect.x, headingRect.yMax + 6, textRect.width, ForgeProgressBar.Height);
            var detailRect = new Rect(textRect.x, progressRect.yMax + 6, textRect.width,
                Mathf.Max(20, textRect.yMax - progressRect.yMax - 6 - actionHeight));
            Color color = StatusColor(_displayedActivity.Tone);
            EditorGUI.DrawRect(row, ForgeEditorTheme.Panel);
            EditorGUI.DrawRect(new Rect(row.x, row.yMax - 1, row.width, 1), ForgeEditorTheme.Border);
            EditorGUI.DrawRect(new Rect(row.x, row.y, 3, row.height), color);
            GUI.Label(headingRect, title, _section);
            ForgeProgressBar.Draw(progressRect, _displayedActivity.Progress, _displayedActivity.ProgressLabel,
                _displayedActivity.IsWorking, _displayedActivity.IsWorking ? ForgeEditorTheme.Green : color, _small);
            _activityScroll = GUI.BeginScrollView(detailRect, _activityScroll, new Rect(0, 0, contentWidth, contentHeight));
            float contentY = 0;
            if (hasDetails)
            {
                _showActivityDetails = EditorGUI.Foldout(new Rect(0, contentY, contentWidth, 18), _showActivityDetails, "Details", true);
                contentY += 22;
                if (detailHeight > 0)
                    GUI.Label(new Rect(0, contentY, contentWidth, detailHeight - 4), new GUIContent(_displayedActivity.Detail, _displayedActivity.Detail), _body);
                contentY += detailHeight;
            }
            if (_displayedHistory.Length > 0)
            {
                _showActivity = EditorGUI.Foldout(new Rect(0, contentY, contentWidth, 18), _showActivity,
                    "Recent results (" + _displayedHistory.Length + ")", true);
                if (historyHeight > 0)
                    GUI.Label(new Rect(0, contentY + 22, contentWidth, historyHeight - 4), new GUIContent(history, history), _body);
            }
            GUI.EndScrollView();
            if (action != null)
            {
                var actionRect = new Rect(textRect.x, textRect.yMax - 26, textRect.width, 26);
                bool enabled = actionUnavailable == null && (ActivityRecordForTests == null || ActivityActionForTests != null);
                if (actionUnavailable != null)
                    GUI.Label(new Rect(textRect.x, actionRect.y - actionReasonHeight, textRect.width, actionReasonHeight - 4), actionUnavailable, _small);
                using (new EditorGUI.DisabledScope(!enabled))
                    if (GUI.Button(actionRect, action)) Defer(() => InvokeActivityAction(action));
                if (Event.current.type == EventType.Repaint) ActivityActionDrawnForTests?.Invoke(actionRect, action, enabled);
            }
            Texture2D image = DrawFurnaceImage(imageRect);
            if (Event.current.type == EventType.Repaint)
            {
                PinnedForgeDrawnForTests?.Invoke(imageRect, image, _furnaceAnimation.Frame, _furnaceAnimation.IsWorking && _workingFurnace);
                Vector2 offset = GUIUtility.GUIToScreenPoint(Vector2.zero) - position.position;
                PinnedProgressDrawnForTests?.Invoke(new Rect(progressRect.position + offset, progressRect.size), _displayedActivity.Progress, ForgeProgressBar.Percentage(_displayedActivity.Progress, _displayedActivity.IsWorking));
                PinnedActivityDrawnForTests?.Invoke(new Rect(row.position + offset, row.size),
                    new Rect(textRect.position + offset, textRect.size), new Rect(imageRect.position + offset, imageRect.size),
                    message, _furnaceAnimation.Frame, _furnaceAnimation.IsWorking && _workingFurnace);
            }
        }

        /// <summary>Refreshes the catalogue and checks packages through the opening workflow.</summary>
        private async void RefreshOnOpen()
        {
            try { if (this != null) await _controller.RefreshAndCheck(); }
            catch (Exception) { /* The controller retains the failure and retry guidance in Activity. */ }
        }
        /// <summary>Refreshes only the catalogue; package-source checks remain separate explicit actions.</summary>
        private async void RefreshCatalogueOnly()
        {
            try { if (this != null) await _controller.RefreshCatalogue(); }
            catch (Exception) { /* The controller retains the failure and retry guidance in Activity. */ }
        }

        /// <summary>Refreshes release pins before checking the selected card, without checking unrelated packages.</summary>
        private async void CheckSelectedEntry(BrickEntry entry)
        {
            try { if (this != null) await _controller.RefreshAndCheck(new[] { entry }); }
            catch (Exception) { /* The controller retains the failure and retry guidance in Activity. */ }
        }
        /// <summary>Invalidates dashboard presentation and requests a local setup status refresh on focus.</summary>
        private void OnFocus() { DashboardChanged(); BuildForgeStatus.RequestRefresh(); }
        /// <summary>Discards stale inspectors and prerequisite findings before rebuilding the registered inventory.</summary>
        private void PackagesChanged(PackageRegistrationEventArgs args)
        {
            BrickManagerController.RequestToolCheck();
            ClearSettingsTrees();
            _controller.Rebuild();
        }
        /// <summary>Refreshes the inventory and schedules a package check after successful work in this opening.</summary>
        private void OperationChanged()
        {
            _controller.Rebuild();
            if (PackageOperations.instance.Record.state == OPERATION_STATE.SUCCEEDED && IsCurrentOpening)
                _needsCheck = true;
            Repaint();
        }
        /// <summary>Refreshes the foundation report and dashboard presentation when guidance changes.</summary>
        private void DocumentationChanged()
        {
            _commandmentsIdentity = _commandmentsEstimate = null;
            BuildForgeStatus.RequestRefresh();
            DashboardChanged();
        }
        /// <summary>Observes Editor transitions, advances activity animation and dispatches ready deferred checks.</summary>
        private void Tick()
        {
            if (_controller == null) return;
            ObserveDashboardRegistry();
            if (!ViewingBrickPanel && TryLoadFurnaceTextures()) Repaint();
            if (!ViewingBrickPanel && _furnaceAnimation.Advance(_displayedActivity?.IsWorking == true, EditorApplication.timeSinceStartup)) Repaint();
            // Observe Unity transitions without continuously repainting an unchanged dashboard.
            bool observeEditor = EditorApplication.timeSinceStartup >= _nextDependencyRefresh;
            if (observeEditor)
            {
                _nextDependencyRefresh = EditorApplication.timeSinceStartup + .25;
                if (EditorStateChanged()) Repaint();
            }
            if (TickAutomaticUpdates()) return;
            if (_controller.Busy || DocumentationBridge.IsBusy) return;
            if (!ViewingBrickPanel)
            {
                bool canCheckCompatibility = !BuildPipeline.isBuildingPlayer;
                if (canCheckCompatibility && (observeEditor || BrickManagerController.ToolCheckPending)) ObserveCompatibilityInputs();
                if (BrickManagerController.RefreshToolCheck(canCheckCompatibility)) Repaint();
            }
            if (_needsCheck) { _needsCheck = false; Defer(CheckAfterPackageChange); }
        }

        /// <summary>Queues verification when the native compiler profile or selected build target actually changes.</summary>
        private void ObserveCompatibilityInputs()
        {
            // Compare native values without inspecting package sources on an unchanged profile.
            var current = (PlayerSettings.GetApiCompatibilityLevel(NamedBuildTarget.Standalone), PlayerSettings.GetEditorAssembliesCompatibilityLevel(),
                PlayerSettings.suppressCommonWarnings, EditorUserBuildSettings.activeBuildTarget);
            if (_compatibilityInputs.HasValue && !_compatibilityInputs.Value.Equals(current)) BrickManagerController.RequestToolCheck();
            _compatibilityInputs = current;
        }

        // A package's scripts can reload before its images finish importing. Retry only missing assets.
        /// <summary>Retries importing references to missing activity textures after Unity is idle.</summary>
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

        /// <summary>Disposes cached Odin settings inspectors and their validation state.</summary>
        private void ClearSettingsTrees()
        {
            foreach (var tree in _settingsTrees.Values) tree.Dispose(); _settingsTrees.Clear();
            foreach (var validation in _settingsValidations.Values) validation.Dispose(); _settingsValidations.Clear();
            _settingsValidationTargets.Clear();
        }
        /// <summary>Invalidates the cached settings findings when registered validation rules change.</summary>
        private void SettingsRulesChanged() { foreach (var validation in _settingsValidations.Values) validation.Invalidate(); Repaint(); }
        /// <summary>Keeps the validation cache bound to the brick's current settings object.</summary>
        private ForgeAuthoringValidation SettingsFindings(BrickEntry entry, BrickRegistration registration)
        {
            object settings = (registration?.Brick as IBrickSettingsEditor)?.Settings;
            if (settings == null)
            {
                if (_settingsValidations.TryGetValue(entry.Id, out var old)) { old.Dispose(); _settingsValidations.Remove(entry.Id); _settingsValidationTargets.Remove(entry.Id); }
                return null;
            }
            if (!_settingsValidationTargets.TryGetValue(entry.Id, out var previous) || !ReferenceEquals(previous, settings))
            {
                if (_settingsValidations.TryGetValue(entry.Id, out var old)) old.Dispose();
                var validation = new ForgeAuthoringValidation(() => new[] { ForgeSettingsValidationRegistry.Evaluate(settings, entry.Name + " settings") });
                validation.Invalidated += Repaint; _settingsValidations[entry.Id] = validation; _settingsValidationTargets[entry.Id] = settings;
            }
            return _settingsValidations[entry.Id];
        }

        /// <summary>Draws the documentation, installed tools, setup status and filtered brick catalogue.</summary>
        [OnInspectorGUI]
        private void DrawDashboard()
        {
            Styles();
            GUILayout.Label("GEURTS  /  GAME FORGE", _theme.Eyebrow);
            GUILayout.Label("Game Forge God", _theme.Title);
            GUILayout.Label("Install, coordinate and maintain your game development bricks.", _body);
            GUILayout.Space(14);
            int installed = _controller.Entries.Count(item => item.Installed != null);
            int available = _controller.Entries.Count(item => item.PackageState == PACKAGE_STATE.AVAILABLE);
            int planned = _controller.Entries.Count(item => item.IsPlanned);
            int running = BrickHost.Current?.Registrations.Count(item => item.Status == BRICK_STATUS.RUNNING) ?? 0;
            GUILayout.Label(installed + " INSTALLED     ·     " + available + " AVAILABLE     ·     " + planned + " PLANNED", _small);
            GUILayout.Label(running + " RUNNING     ·     UNITY " + Application.unityVersion, _small);
            GUILayout.Space(14);
            DrawDocumentationContent(null);
            GUILayout.Space(10);
            DrawInstalledBrickMenus();
            GUILayout.Space(10);
            DrawForgeStatus();
            GUILayout.Space(10);
            DrawToolbar();
            GUILayout.Space(10);
            Notice(_controller.Catalogue.Message, _controller.Catalogue.Failed ? _amber : _accent);
            if (_controller.Catalogue.Failed && !_controller.Busy && GUILayout.Button("Retry catalogue refresh", GUILayout.Height(25))) Defer(RefreshCatalogueOnly);
            if (EditorApplication.isPlayingOrWillChangePlaymode) Notice("Play Mode: lifecycle toggles are available. Exit Play Mode before installing, updating or removing packages.", _amber);
            if (BrickManagerController.ToolCheckPending) Notice("Compatibility check pending. Verification runs when Unity is idle.", _blue);
            else DrawCompatibilityStatus(BrickManagerController.CachedToolProblem);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Open Compatibility")) Defer(Geurts.GameForge.Compatibility.Editor.CompatibilityWindow.Open);
                if (GUILayout.Button("Recheck compatibility")) Defer(() => { BrickManagerController.RequestToolCheck(); Repaint(); });
            }
            if (!string.IsNullOrEmpty(_controller.Message) && _controller.Message != _controller.Catalogue.Message) Notice(_controller.Message,
                _controller.ActionNoticeUtcTicks > 0 || _controller.MetadataWaitReason != null ? _amber : _controller.CheckFailed ? _red : _accent);
            if (_controller.Entries.Any(item => item.IsLocal))
                Notice("Unsupported local installations detected. Preserve and publish their changes to Git, then install verified Git releases with Unity Package Manager.", _amber);
            GUILayout.Space(10);
            DrawDependencies();
            GUILayout.Space(16);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("BRICK CATALOGUE", _section);
                GUILayout.FlexibleSpace();
                _search = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField, GUILayout.Width(Mathf.Clamp(position.width * 0.35f, 150, 280)));
            }
            GUILayout.Space(8);
            foreach (var entry in _controller.Entries)
                if ((entry.Installed != null || entry.Catalogue?.compatibilityOnly != true) &&
                    entry.MatchesCatalogueSearch(_search)) DrawCard(entry);
            if (_controller.Entries.Count == 0) GUILayout.Label("No Geurts packages detected. Refresh the catalogue or install God through Unity Package Manager.", _body);
            GUILayout.Space(12);
            GUILayout.Label("God tools: Odin Inspector + Quantum Console · installed separately", _small);
        }

        /// <summary>Keeps prerequisite failures actionable while containing the complete selectable report in an optional scroll area.</summary>
        private void DrawCompatibilityStatus(string problem)
        {
            if (problem == null) return;
            Notice(problem, _red);
            string details = BrickManagerController.CompatibilityDetails;
            if (string.IsNullOrEmpty(details)) return;
            _showCompatibilityDetails = EditorGUILayout.Foldout(_showCompatibilityDetails, "Compatibility details", true, _theme.Foldout);
            if (!_showCompatibilityDetails)
            {
                if (Event.current.type == EventType.Repaint) CompatibilityDetailsDrawnForTests?.Invoke(false, default);
                return;
            }
            float width = Mathf.Max(100, position.width - 75);
            if (!ReferenceEquals(_measuredCompatibilityDetails, details) || !Mathf.Approximately(_compatibilityDetailsWidth, width))
            {
                _measuredCompatibilityDetails = details;
                _compatibilityDetailsWidth = width;
                _compatibilityDetailsHeight = Mathf.Max(180, _body.CalcHeight(new GUIContent(details), width));
            }
            using (var scroll = new EditorGUILayout.ScrollViewScope(_compatibilityScroll, GUILayout.Height(180)))
            {
                _compatibilityScroll = scroll.scrollPosition;
                EditorGUILayout.SelectableLabel(details, _body, GUILayout.Height(_compatibilityDetailsHeight));
            }
            if (Event.current.type == EventType.Repaint) CompatibilityDetailsDrawnForTests?.Invoke(true, GUILayoutUtility.GetLastRect());
        }

        /// <summary>Draws installed brick versions, enable controls and navigation to owned tools.</summary>
        private void DrawInstalledBrickMenus()
        {
            using (new EditorGUILayout.VerticalScope(_card))
            {
                _showInstalledMenus = EditorGUILayout.Foldout(_showInstalledMenus, new GUIContent("Installed brick menus · Information", ForgeAuthoringPresentation.Icon(FORGE_AUTHORING_SEVERITY.INFORMATION)), true, _theme.Foldout);
                if (!_showInstalledMenus) return;
                GUILayout.Label("Open your installed bricks' tools and information.", _small);
                GUILayout.Space(6);
                bool any = false;
                const float actionWidth = 112;
                // Reserve the action and scrollbar before Unity measures a wrapped name.
                float nameWidth = Mathf.Max(100, position.width - _frame.padding.horizontal - _card.padding.horizontal - actionWidth - 24);
                foreach (var entry in InstalledMenuEntries())
                {
                    if (entry.Id == BrickHost.DocumentationId) continue;
                    any = true;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        Rect nameRect;
                        using (new EditorGUILayout.VerticalScope(GUILayout.Width(nameWidth)))
                        {
                            nameRect = GUILayoutUtility.GetRect(new GUIContent(entry.Name), _body, GUILayout.Width(nameWidth));
                            GUI.Label(nameRect, entry.Name, _body);
                            GUILayout.Label("Installed " + entry.Installed.version, _small);
                            DrawModuleToggle(entry);
                        }
                        string label = BrickEditorMenus.Shared.ActionLabel(entry);
                        Rect buttonRect = GUILayoutUtility.GetRect(new GUIContent(label), GUI.skin.button, GUILayout.Width(actionWidth), GUILayout.Height(30));
                        if (GUI.Button(buttonRect, label)) Defer(() =>
                        {
                            if (OpenBrickMenuForTests != null) OpenBrickMenuForTests(entry);
                            else OpenBrickPanel(entry);
                        });
                        if (Event.current.type == EventType.Repaint) BrickMenuDrawnForTests?.Invoke(entry, nameRect, buttonRect);
                    }
                    GUILayout.Space(5);
                }
                if (!any) GUILayout.Label("No Geurts bricks are installed.", _body);
            }
        }

        /// <summary>Draws the idle furnace or the current activity animation frame and returns its texture.</summary>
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
        private ForgeActivityStatus CurrentActivity
        {
            get
            {
                if (ActivityStatusForTests != null) return ActivityStatusForTests();
                if (ActivityForTests != null)
                {
                    string activity = ActivityForTests();
                    return new ForgeActivityStatus(activity == null ? "Idle" : "Working", activity ?? "No operation in progress.", activity != null, CARD_TONE.NEUTRAL);
                }
                return ForgeActivityStatus.Read(_controller);
            }
        }

        /// <summary>Draws separate explicit catalogue, bulk-check and package actions with local read-only Help.</summary>
        private void DrawToolbar()
        {
            DrawAutomaticUpdateSetting();
            string updateAllDisabledReason = _controller.UpdateAllDisabledReason;
            using (new EditorGUI.DisabledScope(_controller.Busy))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("↻  Refresh Catalogue", GUILayout.Height(30))) Defer(RefreshCatalogueOnly);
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
            _showUpdateHelp = EditorGUILayout.Foldout(_showUpdateHelp, "Help · catalogue and update checks", true, _theme.Foldout);
            if (_showUpdateHelp)
                Notice("Refresh Catalogue downloads release data only. A card's Check for Updates refreshes that data and checks just that package; Check All checks every eligible card. " +
                    "Cancel catalogue/update checks remains in the pinned Activity panel. Checks never install packages. " +
                    "Downloads time out after 30 seconds, a package check after 60 seconds, and a full request after five minutes. Retry after resolving a reported failure.", _blue);
            if (updateAllDisabledReason != null) Notice("Update All unavailable: " + updateAllDisabledReason, _amber);
        }

        /// <summary>Shows the cached local foundation status and offers setup navigation and explicit recheck.</summary>
        private void DrawForgeStatus()
        {
            bool current = BuildForgeStatus.IsCurrent;
            bool ready = BuildForgeStatus.IsComplete;
            string heading = ready ? "✓ Foundation and bootstrap ready" : current ? "Forge setup needs attention" :
                BuildForgeStatus.WaitingReason != null ? "Forge verification paused" : "Checking forge setup…";
            string detail;
            if (!current) detail = BuildForgeStatus.WaitingReason ?? "Checking local Commandments and the saved bootstrap. Optional recommendations are shown in Build Forge.";
            else if (ready) detail = "Local Commandments and bootstrap are ready. Optional tools have their own scoped status in Build Forge.";
            else
            {
                int next = Math.Max(0, BuildForgeStatus.NextStep);
                var step = BuildForgeStatus.Steps[next];
                detail = !BuildForgeStatus.Foundation.Ready ? BuildForgeStatus.Foundation.Reason : step.Detail + "\nOpen Build Forge to review bootstrap setup and installed owners.";
            }
            using (var card = new EditorGUILayout.VerticalScope(_card))
            {
                var severity = current && !ready ? FORGE_AUTHORING_SEVERITY.WARNING : FORGE_AUTHORING_SEVERITY.INFORMATION;
                var header = new GUIContent(heading + " · " + (!current ? "Not checked" : ready ? "Checked · complete" : "Warning"), ForgeAuthoringPresentation.Icon(severity));
                _showForgeStatus = EditorGUILayout.Foldout(_showForgeStatus, header, true, _theme.Foldout);
                if (_showForgeStatus) Notice(detail, ready ? _green : current ? _amber : _blue);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(new GUIContent(ready ? "Open Build Forge" : "Build Forge — complete setup",
                        "Review foundation, bootstrap and recommendations from installed owners."), GUILayout.Height(30))) OpenForgeSetup();
                    using (new EditorGUI.DisabledScope(BuildForgeStatus.WaitingReason != null))
                        if (GUILayout.Button("Recheck", GUILayout.Width(85), GUILayout.Height(30))) BuildForgeStatus.RequestRefresh();
                }
                if (Event.current.type == EventType.Repaint) ForgeStatusDrawnForTests?.Invoke(heading, detail, ready, card.rect);
            }
        }

        /// <summary>Navigates to the Build Forge tool inside God's brick panel.</summary>
        internal void OpenForgeSetup() => NavigateBrick(BrickHost.GodId);
        /// <summary>Requests update checks for the current controller inventory.</summary>
        private async void CheckAll()
        {
            try { await _controller.Check(_controller.Entries); }
            catch (Exception) { /* The controller retains the failure and retry guidance in Activity. */ }
        }

        /// <summary>Runs the controller's follow-up check for changed packages.</summary>
        private async void CheckAfterPackageChange()
        {
            try { await _controller.CheckAfterPackageChange(); }
            catch (Exception) { /* The controller retains the failure and retry guidance in Activity. */ }
        }

        // Modal confirmations and package changes must run after Odin's current layout has finished.
        /// <summary>Runs an action after layout if this window still owns the same active controller.</summary>
        internal void Defer(Action action)
        {
            var owner = _controller;
            EditorApplication.delayCall += () =>
            {
                if (this != null && owner != null && !owner.IsDisposed && ReferenceEquals(_controller, owner)) action();
            };
        }

        // Keep package actions on the pinned panel; confirmations run after the current GUI event.
        /// <summary>Handles metadata cancellation and reviewed retry or cancellation of queued package work.</summary>
        private void InvokeActivityAction(string action)
        {
            if (ActivityActionForTests != null) { ActivityActionForTests(action); return; }
            if (ActivityRecordForTests != null) return;
            if (action == "Cancel catalogue/update checks") { _controller.CancelMetadata(); return; }
            var record = PackageOperations.instance.Record;
            if (action == "Retry failed operation")
            {
                if (record.state != OPERATION_STATE.FAILED || record.jobs == null || record.jobs.Any(job => job == null) || record.index < 0 || record.jobs.Count <= record.index || _controller.Busy || EditorApplication.isPlayingOrWillChangePlaymode) return;
                string reviewed = JsonUtility.ToJson(record);
                bool confirmed = EditorUtility.DisplayDialog("Retry package operation", string.Join("\n", record.jobs.Skip(record.index).Select(job => job.name + (job.remove ? " — remove package and its saved settings" : " — " + job.source))), "Retry", "Cancel");
                if (confirmed && !string.Equals(reviewed, JsonUtility.ToJson(PackageOperations.instance.Record), StringComparison.Ordinal))
                {
                    ShowNotification(new GUIContent("The package plan changed during review. Select Retry again."));
                    return;
                }
                try { PackageOperations.instance.Retry(confirmed); } catch (Exception error) { ShowNotification(new GUIContent(error.Message)); }
            }
            else if (action == "Cancel remaining queued operations") PackageOperations.instance.CancelRemaining();
        }

        /// <summary>Draws a brick's summary, expansion control and most relevant collapsed status.</summary>
        private void DrawCard(BrickEntry entry)
        {
            var registration = BrickHost.Current?.Find(entry.Id);
            var authoring = SettingsFindings(entry, registration);
            var status = BrickCardStatus.Read(entry, PackageOperations.instance.Record);
            string updateDisabledReason = entry.Installed != null ? _controller.UpdateDisabledReason(entry) : null;
            Color color = StatusColor(status.Tone);
            bool contentFailed = entry.Id == BrickHost.DocumentationId && DocumentationBridge.ContentFailed;
            bool lifecycleMissing = entry.Installed != null && registration == null && entry.Id != BrickHost.DocumentationId;
            bool lifecycleFailed = registration?.Status == BRICK_STATUS.FAILED;
            bool lifecycleWaiting = registration?.Status == BRICK_STATUS.WAITING_FOR_DEPENDENCY;
            Color summaryColor = contentFailed || lifecycleFailed ? _red :
                status.Tone != CARD_TONE.RED && (lifecycleMissing || lifecycleWaiting) ? _amber : color;
            using (var card = new EditorGUILayout.VerticalScope(_card))
            {
                if (Event.current.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(card.rect, new Color(summaryColor.r, summaryColor.g, summaryColor.b, 0.06f));
                    EditorGUI.DrawRect(new Rect(card.rect.x, card.rect.y, 4, card.rect.height), summaryColor);
                }
                bool expanded = _expandedCatalogueEntries.Contains(entry.Id);
                var heading = authoring != null ? ForgeAuthoringPresentation.Header(entry.Name, authoring) : new GUIContent(entry.Name, "Expand or collapse this catalogue entry.");
                Rect headingRect = GUILayoutUtility.GetRect(heading, _catalogueFoldout, GUILayout.ExpandWidth(true));
                // Native foldouts draw within the Inspector label width; match the width used to wrap this heading.
                float previousLabelWidth = EditorGUIUtility.labelWidth;
                bool next;
                try
                {
                    EditorGUIUtility.labelWidth = headingRect.width;
                    next = EditorGUI.Foldout(headingRect, expanded, heading, true, _catalogueFoldout);
                }
                finally { EditorGUIUtility.labelWidth = previousLabelWidth; }
                if (next != expanded)
                {
                    if (next) _expandedCatalogueEntries.Add(entry.Id); else _expandedCatalogueEntries.Remove(entry.Id);
                }
                if (Event.current.type == EventType.Repaint) CatalogueCardDrawnForTests?.Invoke(entry, headingRect, next);
                string state = entry.PackageState.ToString();
                if (entry.Id == BrickHost.GodId && entry.Installed != null) state += "  ·  ALWAYS ENABLED";
                else if (registration != null) state += "  ·  " + registration.Status.ToString().Replace('_', ' ');
                if (entry.Catalogue?.developmentOnly == true) state += "  ·  LOCAL TEST SOURCE";
                Color previous = GUI.contentColor;
                GUI.contentColor = summaryColor; GUILayout.Label(state, _small); GUI.contentColor = previous;
                if (entry.Installed != null) DrawModuleToggle(entry);
                if (!entry.IsPlanned)
                {
                    if (entry.Catalogue?.released == true)
                        GUILayout.Label("Catalogue release: " + entry.Catalogue.version + "  ·  Installed: " + (entry.Installed?.version ?? "Not installed"), _small);
                    GUILayout.Label(status.Label, _small);
                }
                if (next) DrawCardContent(entry, registration, status, color, updateDisabledReason);
                else
                {
                    // Package currency must not conceal content or lifecycle problems when details are folded.
                    if (contentFailed) Notice("Commandments content failed. Expand this entry for details.", _red);
                    if (lifecycleFailed) Notice("Brick startup failed. Expand this entry for details and retry.", _red);
                    else if (lifecycleWaiting) Notice("Waiting for a dependency. Expand this entry for details.", _amber);
                    else if (lifecycleMissing) Notice("Lifecycle unavailable. Expand this entry for details.", _amber);
                }
            }
            GUILayout.Space(10);
        }

        // A folded card keeps its live summary above; all existing details and actions remain together here.
        /// <summary>Draws an expanded brick's versions, lifecycle status, actions and optional details.</summary>
        private void DrawCardContent(BrickEntry entry, BrickRegistration registration, BrickCardStatus status, Color color, string updateDisabledReason)
        {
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
            string compatibility = _controller.GetCompatibilityNotice(entry.Id);
            if (compatibility.Length > 0) Notice(compatibility, _amber);
            GUILayout.Space(8);
            using (new EditorGUI.DisabledScope(_controller.Busy))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (entry.PackageState == PACKAGE_STATE.AVAILABLE)
                    {
                        if (GUILayout.Button(entry.UpdateState == UPDATE_STATE.FAILED ? "Retry check" : "Check Availability", GUILayout.Height(28))) Defer(() => CheckSelectedEntry(entry));
                        using (new EditorGUI.DisabledScope(!entry.IsInstallable || EditorApplication.isPlayingOrWillChangePlaymode))
                            if (GUILayout.Button(entry.Id == BrickHost.DocumentationId ? "Install Package" : "Install", GUILayout.Height(28))) Defer(() => _controller.InstallOrUpdate(new[] { entry }, false));
                    }
                    else if (entry.Installed != null)
                    {
                        // Refresh release pins and dependency availability as well as the installed source.
                        if (GUILayout.Button(entry.UpdateState == UPDATE_STATE.FAILED ? "Retry update check" : "Check for Updates", GUILayout.Height(28))) Defer(() => CheckSelectedEntry(entry));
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
                    if (registration?.Status == BRICK_STATUS.FAILED && GUILayout.Button("Retry startup", GUILayout.Height(25))) BrickHost.Current.Retry(entry.Id);
                    using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                        if (GUILayout.Button("Remove", _theme.DangerButton, GUILayout.Height(25))) Defer(() => _controller.Remove(entry));
                }
            }
            if (updateDisabledReason != null) Notice("Update unavailable: " + updateDisabledReason, _amber);
            if (Event.current.type == EventType.Repaint) UpdateNoticeDrawnForTests?.Invoke(entry, updateDisabledReason);

            bool expanded = _expanded.Contains(entry.Id);
            var findings = SettingsFindings(entry, registration);
            var detailsHeading = findings != null ? ForgeAuthoringPresentation.Header("Dependencies, source and settings", findings) : new GUIContent("Dependencies, source and settings");
            bool next = EditorGUILayout.Foldout(expanded, detailsHeading, true);
            if (next) _expanded.Add(entry.Id); else _expanded.Remove(entry.Id);
            if (next) DrawDetails(entry, registration);
        }

        /// <summary>Shows local guidance status and the available Commandments operations.</summary>
        private void DrawDocumentationContent(BrickEntry entry)
        {
            GUILayout.Space(12);
            // Other dashboard rows may request horizontal scrolling; keep this card inside the visible viewport.
            float cardWidth = Mathf.Max(200, position.width - _frame.padding.horizontal - 18);
            using (new EditorGUILayout.VerticalScope(_card, GUILayout.Width(cardWidth)))
            {
            var severity = DocumentationBridge.ContentFailed ? FORGE_AUTHORING_SEVERITY.ERROR : FORGE_AUTHORING_SEVERITY.INFORMATION;
            var heading = new GUIContent("Commandments · " + ForgeAuthoringPresentation.SeverityLabel(severity) + " · local integrity not checked", ForgeAuthoringPresentation.Icon(severity));
            var headingRect = GUILayoutUtility.GetRect(heading, _catalogueFoldout, GUILayout.ExpandWidth(true));
            float previousLabelWidth = EditorGUIUtility.labelWidth;
            try
            {
                EditorGUIUtility.labelWidth = headingRect.width;
                _showDocumentationDetails = EditorGUI.Foldout(headingRect, _showDocumentationDetails, heading, true, _catalogueFoldout);
                if (Event.current.type == EventType.Repaint)
                    DocumentationHeadingDrawnForTests?.Invoke(heading, headingRect, EditorGUIUtility.labelWidth);
            }
            finally { EditorGUIUtility.labelWidth = previousLabelWidth; }
            if (_showDocumentationDetails)
            {
                if (DocumentationBridge.SupportsContentActions)
                {
                    _commandmentsIdentity ??= DocumentationSourcePresentation.Identity(new CommandmentsSourceInformation(DocumentationUpdaterController.Status));
                    GUILayout.Label(_commandmentsIdentity, _body);
                }
            }
            Notice(DocumentationBridge.StatusMessage, DocumentationBridge.ContentFailed ? _red : _accent);
            var download = DocumentationBridge.ContentDownload;
            bool contentBusy = DocumentationBridge.IsBusy;
            if (download != null) GUILayout.Label(download.SizeLabel, _body);
            else if (DocumentationBridge.SupportsContentActions)
            {
                _commandmentsEstimate ??= DocumentationSourcePresentation.Estimate(DocumentationUpdaterController.Status.Estimate);
                GUILayout.Label(_commandmentsEstimate, _body);
            }
            if (contentBusy || download != null)
            {
                GUILayout.Space(8);
                string stage = contentBusy ? ForgeProgressBar.DocumentationStage(DocumentationBridge.StatusMessage) :
                    download.Complete ? "Archive download complete" : "Archive download stopped";
                float? fraction = contentBusy ? DocumentationBridge.ContentProgress : download.Fraction;
                var rect = GUILayoutUtility.GetRect(0, ForgeProgressBar.Height, GUILayout.ExpandWidth(true));
                ForgeProgressBar.Draw(rect, fraction, stage, contentBusy,
                    DocumentationBridge.ContentFailed ? _red : _accent, _small);
                if (Event.current.type == EventType.Repaint)
                {
                    Vector2 offset = GUIUtility.GUIToScreenPoint(Vector2.zero) - position.position;
                    DocumentationProgressDrawnForTests?.Invoke(download, fraction, contentBusy, new Rect(rect.position + offset, rect.size));
                }
                GUILayout.Space(8);
            }
            string unavailable = _controller.Busy ? "Wait for the current catalogue, package or Unity operation to finish." :
                DocumentationBridge.ContentActionUnavailableReason;
            using (new EditorGUI.DisabledScope(unavailable != null))
            {
                if (GUILayout.Button(new GUIContent("Update Geurts Game Forge Commandments", unavailable ??
                    "Install or replace the project guidance. God will show the exact replacement targets for confirmation."), GUILayout.Height(30)))
                    Defer(() => RunDocumentationAction(DocumentationBridge.UpdateContent));
                if (Event.current.type == EventType.Repaint)
                    DocumentationContentDrawnForTests?.Invoke(DocumentationBridge.StatusMessage, unavailable == null, GUILayoutUtility.GetLastRect());
                if (GUILayout.Button(new GUIContent("Check Commandments Content", unavailable ?? "Check the official documentation source for updates."), GUILayout.Height(25)))
                    Defer(CheckDocumentationContent);
            }
            if (unavailable != null) Notice("Documentation action unavailable: " + unavailable, _amber);
            using (new EditorGUI.DisabledScope(!DocumentationBridge.IsInstalled))
                if (GUILayout.Button("View Commandments", GUILayout.Height(25))) OpenCommandmentsPanel();
            }
        }

        /// <summary>Requests an explicit availability check from the Commandments owner.</summary>
        private async void CheckDocumentationContent()
        {
            try { await DocumentationBridge.CheckContentForUpdatesAsync(); }
            catch (Exception error) { if (this != null) ShowNotification(new GUIContent(error.Message)); }
        }

        /// <summary>Runs a Commandments action and surfaces failures in the window notification.</summary>
        private void RunDocumentationAction(Action action)
        {
            try { action(); }
            catch (Exception error) { ShowNotification(new GUIContent(error.Message)); }
        }

        /// <summary>Draws the brick's sources, dependencies and owned settings from the current dashboard inventory.</summary>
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
                string dependentsNotice = _controller.GetDependentsNotice(entry.Id);
                if (dependentsNotice != null) GUILayout.Label(dependentsNotice, _body);
            }
            else foreach (var dependency in entry.Catalogue?.dependencies ?? Array.Empty<CatalogueDependency>())
                GUILayout.Label("Requires " + dependency.id + (string.IsNullOrEmpty(dependency.minimumVersion) ? " (version selected on release)" : " ≥ " + dependency.minimumVersion), _body);
            if (entry.Id != BrickHost.DocumentationId)
                GUILayout.Label("God's Editor tools require Odin Inspector and Quantum Console (installed separately).", _body);
            if (entry.IsLocal) GUILayout.Label("Only Git installations are supported. Publish existing changes before switching to a verified Git release; source folders are preserved.", _body);
            if (registration?.Brick is IBrickSettingsEditor editor && editor.Settings != null)
            {
                if (!_settingsTrees.TryGetValue(entry.Id, out var tree) || !ReferenceEquals(tree.WeakTargets[0], editor.Settings))
                {
                    tree?.Dispose(); tree = PropertyTree.Create(editor.Settings); _settingsTrees[entry.Id] = tree;
                }
                var findings = SettingsFindings(entry, registration);
                GUILayout.Label(ForgeAuthoringPresentation.Header("Settings", findings), _small);
                using (new EditorGUI.DisabledScope(_controller.Busy))
                using (ForgeAuthoringPresentation.Scope(findings, _theme))
                {
                    EditorGUI.BeginChangeCheck(); tree.Draw(false);
                    if (EditorGUI.EndChangeCheck()) { findings.Invalidate(); editor.Save(); }
                }
                string actionKey = entry.Id + "/actions";
                if (!_settingsTrees.TryGetValue(actionKey, out var actions) || !ReferenceEquals(actions.WeakTargets[0], registration.Brick))
                { actions?.Dispose(); actions = PropertyTree.Create(registration.Brick); _settingsTrees[actionKey] = actions; }
                using (new EditorGUI.DisabledScope(_controller.Busy)) actions.Draw(false);
            }
        }

        /// <summary>Draws a version caption and its corresponding value.</summary>
        private void VersionLabel(string title, string value)
        { using (new EditorGUILayout.VerticalScope()) { GUILayout.Label(title, _small); GUILayout.Label(value, _section); } }

        /// <summary>Maps a status tone to the dashboard's themed color.</summary>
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

        /// <summary>Draws the operation progress bar using the current card status.</summary>
        private void DrawProgress(BrickCardStatus status, Color color)
        {
            Rect rect = GUILayoutUtility.GetRect(0, ForgeProgressBar.Height, GUILayout.ExpandWidth(true));
            float? fraction = status.Progress > 0 || status.Busy && status.Progress >= 0 ? status.Progress : (float?)null;
            ForgeProgressBar.Draw(rect, fraction, status.Label, status.Busy, status.Busy ? ForgeEditorTheme.Green : color, _small);
            GUILayout.Space(6);
        }
        /// <summary>Draws a wrapped message in the dashboard's themed callout.</summary>
        private void Notice(string message, Color color)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                // Reserve the accent inset before measuring wrapped text so its last line stays visible.
                GUILayout.Space(10);
                var severity = color == _red ? FORGE_AUTHORING_SEVERITY.ERROR : color == _amber ? FORGE_AUTHORING_SEVERITY.WARNING : FORGE_AUTHORING_SEVERITY.INFORMATION;
                var content = new GUIContent(ForgeAuthoringPresentation.NoticeTitle(message, severity), ForgeAuthoringPresentation.Icon(severity));
                var rect = GUILayoutUtility.GetRect(content, _body, GUILayout.ExpandWidth(true));
                EditorGUI.DrawRect(new Rect(rect.x - 10, rect.y + 2, 3, Mathf.Max(12, rect.height - 4)), color);
                GUI.Label(rect, content, _body);
            }
        }
        /// <summary>Creates and registers the window's cached dashboard styles on first use.</summary>
        private void Styles()
        {
            _theme = _theme ?? new ForgeEditorTheme();
            if (_body != null && _small != null && _card != null && _section != null && _dependency != null && _frame != null && _catalogueFoldout != null) return;
            _frame = new GUIStyle { padding = new RectOffset(22, 22, 18, 18) };
            _body = new GUIStyle(_theme.Body) { richText = false, padding = new RectOffset(0, 0, 2, 2) };
            _dependency = new GUIStyle(_body) { padding = new RectOffset(8, 8, 6, 6), normal = { textColor = Color.white } };
            _small = _theme.Small;
            _section = _theme.Section;
            _catalogueFoldout = new GUIStyle(_theme.Foldout)
            {
                fontSize = _section.fontSize, wordWrap = true, fixedHeight = 0, margin = new RectOffset(),
                padding = new RectOffset(_theme.Foldout.padding.left, _theme.Foldout.padding.right, 2, 2)
            };
            _card = new GUIStyle(_theme.Card) { padding = new RectOffset(16, 16, 14, 14), margin = new RectOffset(0, 0, 0, 0) };
        }

    }
}
