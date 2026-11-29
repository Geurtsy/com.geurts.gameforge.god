// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    public sealed partial class BrickManagerWindow
    {
        private UnityAssetStoreBridge _assetStore;
        private DependencyList _dependencyList;
        private AssetDependency[] _dependencies = Array.Empty<AssetDependency>();
        private readonly Dictionary<long, DependencyStatus> _dependencyStatuses = new Dictionary<long, DependencyStatus>();
        private readonly HashSet<long> _collapsedDependencyRows = new HashSet<long>();
        [SerializeField, HideInInspector, Tooltip("Whether the Dependencies section is open in this window; folded until selected.")]
        private bool _expandedDependencies;
        private bool _addDependency, _dependencyRefreshQueued;
        private string _dependencyName = "", _dependencyProduct = "", _dependencyAssembly = "", _dependencyMessage;
        private ForgeAuthoringValidation _dependencyDraftValidation;
        private bool _expandedDependencyDraft = true;
        internal Action<AssetDependency, DependencyStatus> DependencyDrawnForTests;

        /// <summary>Creates the passive dashboard dependency reader and attaches its owned Editor callbacks.</summary>
        private void InitializeDependencies()
        {
            _dependencyList = DependencyList.ForProject();
            _assetStore = new UnityAssetStoreBridge();
            _assetStore.Changed += ReadDependencyStatus;
            EditorApplication.projectChanged += QueueDependencyRefresh;
            AssetDatabase.importPackageCompleted += DependencyImported;
            AssetDatabase.importPackageCancelled += DependencyImportCancelled;
            AssetDatabase.importPackageFailed += DependencyImportFailed;
            RefreshDependencies();
        }
        /// <summary>Detaches dashboard callbacks and releases the dependency editor and active account request.</summary>
        private void DisposeDependencies()
        {
            _dependencyDraftValidation?.Dispose(); _dependencyDraftValidation = null;
            EditorApplication.projectChanged -= QueueDependencyRefresh;
            EditorApplication.delayCall -= RefreshDependencies;
            AssetDatabase.importPackageCompleted -= DependencyImported;
            AssetDatabase.importPackageCancelled -= DependencyImportCancelled;
            AssetDatabase.importPackageFailed -= DependencyImportFailed;
            if (_assetStore != null) { _assetStore.Changed -= ReadDependencyStatus; _assetStore.Dispose(); _assetStore = null; }
        }
        /// <summary>Coalesces local cache notifications until the next Editor delay callback.</summary>
        private void QueueDependencyRefresh()
        {
            if (_dependencyRefreshQueued) return;
            _dependencyRefreshQueued = true; EditorApplication.delayCall += RefreshDependencies;
        }
        /// <summary>Displays Unity's import outcome and queues a local dependency refresh.</summary>
        /// <param name="package">The package name reported by Unity.</param>
        private void DependencyImported(string package) { _dependencyMessage = "Unity completed import of " + package + "."; QueueDependencyRefresh(); }
        /// <summary>Displays a native import cancellation and rechecks only local dependency state.</summary>
        /// <param name="package">The package name reported by Unity.</param>
        private void DependencyImportCancelled(string package) { _dependencyMessage = "Import cancelled: " + package + "."; QueueDependencyRefresh(); }
        /// <summary>Displays the native import failure and schedules a local state refresh.</summary>
        /// <param name="package">The package whose import failed.</param>
        /// <param name="error">Unity's failure details.</param>
        private void DependencyImportFailed(string package, string error) { _dependencyMessage = "Import failed for " + package + ": " + error; QueueDependencyRefresh(); }
        /// <summary>Reloads configured tools and refreshes the native cache before displaying current local metadata.</summary>
        private void RefreshDependencies()
        {
            _dependencyRefreshQueued = false;
            if (this == null || _assetStore == null) return;
            // Refresh notifies the subscribed status reader after Unity's local cache work.
            try { _dependencies = _dependencyList.Read(); _assetStore.Refresh(); }
            catch (Exception error) { _dependencyMessage = error.Message; ReadDependencyStatus(); }
        }
        /// <summary>Reads actual local tool statuses and invalidates the dashboard after a provider notification.</summary>
        private void ReadDependencyStatus()
        {
            if (_assetStore == null) return;
            _dependencyStatuses.Clear();
            foreach (var dependency in _dependencies) _dependencyStatuses[dependency.productId] = _assetStore.Read(dependency);
            _dependencyDraftValidation?.Invalidate();
            Repaint();
        }
        /// <summary>Defers a reviewed action until the dashboard's current UI event has finished.</summary>
        /// <param name="action">The selected dependency operation.</param>
        private void DependencyAction(Action action)
        {
            Defer(() => { try { _dependencyMessage = null; action(); } catch (Exception error) { _dependencyMessage = error.GetBaseException().Message; } Repaint(); });
        }

        /// <summary>Presents tracked dependency status and the explicit ownership and import controls.</summary>
        private void DrawDependencies()
        {
            using (new EditorGUILayout.VerticalScope(_card))
            {
            bool missing = _dependencies.Any(item => item.Required && (!_dependencyStatuses.TryGetValue(item.productId, out var state) || !state.Installed));
            var severity = missing ? FORGE_AUTHORING_SEVERITY.ERROR : FORGE_AUTHORING_SEVERITY.INFORMATION;
            var heading = new GUIContent("Dependencies · " + ForgeAuthoringPresentation.SeverityLabel(severity) + " · " + _dependencyStatuses.Values.Count(item => item.Installed) + "/" + _dependencies.Length + " installed · ownership checked separately", ForgeAuthoringPresentation.Icon(severity));
            Rect headingRect = GUILayoutUtility.GetRect(heading, _theme.Foldout, GUILayout.ExpandWidth(true));
            _expandedDependencies = EditorGUI.Foldout(headingRect, _expandedDependencies, heading, true, _theme.Foldout);
            if (!string.IsNullOrEmpty(_dependencyMessage)) Notice(_dependencyMessage, _amber);
            if (!_expandedDependencies && _addDependency && GUILayout.Button("Cancel tracked tool draft", GUILayout.Height(25))) _addDependency = false;
            if (!_expandedDependencies) return;
            GUILayout.Label("Your separately licensed tools. Check My Assets with the Unity account that owns them; download and import through Unity.", _body);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Refresh installed status", GUILayout.Height(27))) DependencyAction(RefreshDependencies);
                using (new EditorGUI.DisabledScope(_assetStore.Checking))
                    if (GUILayout.Button(_assetStore.Checking ? "Checking My Assets…" : "Check My Assets", GUILayout.Height(27)))
                        DependencyAction(() => _assetStore.CheckPurchases(_dependencies.Select(item => item.productId)));
                if (GUILayout.Button("Add dependency", GUILayout.Height(27))) _addDependency = !_addDependency;
            }
            if (!string.IsNullOrEmpty(_assetStore.Message)) GUILayout.Label(_assetStore.Message, _body);
            if (_addDependency) DrawAddDependency();
            foreach (var dependency in _dependencies)
            {
                if (!_dependencyStatuses.TryGetValue(dependency.productId, out var status)) continue;
                using (new EditorGUILayout.VerticalScope(_card))
                {
                    var rowSeverity = status.Installed ? FORGE_AUTHORING_SEVERITY.INFORMATION : dependency.Required ? FORGE_AUTHORING_SEVERITY.ERROR : FORGE_AUTHORING_SEVERITY.WARNING;
                    var rowHeading = new GUIContent(dependency.name + (dependency.Required ? " · required by God" : " · tracked optional tool") + " · " + ForgeAuthoringPresentation.SeverityLabel(rowSeverity) + " · " + status.Installation, ForgeAuthoringPresentation.Icon(rowSeverity));
                    bool expanded = EditorGUILayout.Foldout(!_collapsedDependencyRows.Contains(dependency.productId), rowHeading, true, _theme.Foldout);
                    if (expanded) _collapsedDependencyRows.Remove(dependency.productId); else { _collapsedDependencyRows.Add(dependency.productId); continue; }
                    var color = GUI.contentColor; GUI.contentColor = status.Installed ? _green : _amber;
                    GUILayout.Label(status.Installation + (status.Installed ? "  ·  " + (string.IsNullOrEmpty(status.InstalledVersion) ? "Version not recorded" : status.InstalledVersion) : ""), _body);
                    GUI.contentColor = color;
                    GUILayout.Label(status.PurchaseLabel, _small);
                    GUILayout.Label(status.Downloaded ? "Downloaded in Unity cache  ·  " + status.DownloadedVersion : "No downloaded package found in Unity's cache", _small);
                    if (!string.IsNullOrEmpty(status.Message)) GUILayout.Label(status.Message, _body);
                    using (new EditorGUI.DisabledScope(_controller.Busy || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
                        if (status.CanImport && GUILayout.Button(status.Installed ? "Reimport downloaded…" : "Import downloaded…", GUILayout.Height(26)))
                            DependencyAction(() => _assetStore.Import(dependency));
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUI.DisabledScope(_controller.Busy || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
                        {
                            if (GUILayout.Button(status.Ownership == ASSET_OWNERSHIP.PURCHASED ? "Download / Install in My Assets…" : "Open My Assets…", GUILayout.Height(26)))
                                DependencyAction(() => UnityAssetStoreBridge.OpenMyAssets(dependency.productId));
                        }
                        if (GUILayout.Button("Asset Store", GUILayout.Width(85), GUILayout.Height(26)))
                            DependencyAction(() => Application.OpenURL("https://assetstore.unity.com/packages/" + dependency.productId));
                        if (!dependency.Required && GUILayout.Button(new GUIContent("Untrack", "Remove this row only. Imported files remain in the project."), GUILayout.Width(65), GUILayout.Height(26)))
                            DependencyAction(() => { _dependencyList.Remove(dependency.productId); RefreshDependencies(); });
                    }
                    if (Event.current.type == EventType.Repaint) DependencyDrawnForTests?.Invoke(dependency, status);
                }
            }
            GUILayout.Label("Already own a publisher download? Import your licensed .unitypackage through Assets → Import Package → Custom Package, then refresh. My Assets only verifies purchases linked to your Unity account.", _small);
            }
        }

        /// <summary>Presents and validates an editable draft before a tool is tracked.</summary>
        private void DrawAddDependency()
        {
            if (_dependencyDraftValidation == null)
            {
                _dependencyDraftValidation = new ForgeAuthoringValidation(() => new[] { DependencyDraft(_dependencyName, _dependencyProduct, _dependencyAssembly, _dependencies) });
                _dependencyDraftValidation.Invalidated += Repaint;
            }
            using (new EditorGUILayout.VerticalScope(_card))
            {
                _expandedDependencyDraft = EditorGUILayout.Foldout(_expandedDependencyDraft, ForgeAuthoringPresentation.Header("Tracked tool draft", _dependencyDraftValidation), true, _theme.Foldout);
                if (_expandedDependencyDraft)
                {
                ForgeAuthoringPresentation.DrawFindings(_theme, _dependencyDraftValidation);
                EditorGUI.BeginChangeCheck();
                _dependencyName = EditorGUILayout.TextField("Name", _dependencyName);
                _dependencyProduct = EditorGUILayout.TextField("Asset Store link or ID", _dependencyProduct);
                _dependencyAssembly = EditorGUILayout.TextField(new GUIContent("Assembly (optional)", "Exact assembly name without .dll. If supplied, it must be loaded before this dependency is marked installed. Otherwise Unity's imported-asset record is used."), _dependencyAssembly);
                if (EditorGUI.EndChangeCheck()) _dependencyDraftValidation.Invalidate();
                GUILayout.Label("Save adds a tracked tool to this project. It does not purchase or install anything.", _small);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!_dependencyDraftValidation.Summary().Clean))
                    if (GUILayout.Button("Save dependency")) DependencyAction(() =>
                    {
                        _dependencyList.Add(AssetDependency.Create(_dependencyName, _dependencyProduct, _dependencyAssembly));
                        _addDependency = false; _dependencyName = _dependencyProduct = _dependencyAssembly = ""; RefreshDependencies();
                    });
                    if (GUILayout.Button("Cancel")) _addDependency = false;
                }
            }
        }
        /// <summary>Validates one proposed tracked tool and reports a duplicate without saving.</summary>
        /// <param name="name">The proposed display name.</param>
        /// <param name="product">The native Asset Store URL or numeric identity.</param>
        /// <param name="assembly">The optional exact managed assembly name.</param>
        /// <param name="tracked">The tools already recorded in this project.</param>
        /// <returns>The authoring result with actionable validation findings.</returns>
        internal static ForgeAuthoringObjectResult DependencyDraft(string name, string product, string assembly, AssetDependency[] tracked)
        {
            try
            {
                var value = AssetDependency.Create(name, product, assembly);
                if ((tracked ?? Array.Empty<AssetDependency>()).Any(item => item.productId == value.productId))
                    return new ForgeAuthoringObjectResult("Tracked tool draft", FORGE_AUTHORING_STATE.CHECKED, new[] { new ForgeAuthoringFinding("Tool", "Product", "This dependency is already tracked. Choose another product or cancel.") });
                return new ForgeAuthoringObjectResult("Tracked tool draft", FORGE_AUTHORING_STATE.CHECKED);
            }
            catch (ArgumentException error) { return new ForgeAuthoringObjectResult("Tracked tool draft", FORGE_AUTHORING_STATE.CHECKED,
                new[] { new ForgeAuthoringFinding("Tool", "Name / Product / Assembly", error.Message) }); }
        }
    }
}
