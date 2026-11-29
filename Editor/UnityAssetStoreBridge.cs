// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using UnityEditor;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Unity owns authentication, acquisition and import. Internal metadata APIs are isolated and fail visibly.</summary>
    internal sealed class UnityAssetStoreBridge : IDisposable
    {
        private const string Prefix = "UnityEditor.PackageManager.UI.Internal.";
        private readonly Assembly _assembly = typeof(UnityEditor.PackageManager.UI.Window).Assembly;
        private readonly Dictionary<long, ASSET_OWNERSHIP> _ownership = new Dictionary<long, ASSET_OWNERSHIP>();
        private readonly Action<object, Action<object>, Action> _sendPurchaseQuery;
        private readonly Action<object> _abortPurchaseQuery;
        private object _account, _query;
        private EventInfo _loginEvent;
        private Action<bool, bool> _loginChanged;
        private double _deadline;
        private int _generation;
        private bool _disposed;
        internal event Action Changed;
        internal bool Checking => _query != null;
        internal string Message { get; private set; }

        /// <summary>Attaches to Unity's account lifecycle without starting a purchase check.</summary>
        internal UnityAssetStoreBridge()
        {
            try
            {
                _account = Resolve("IUnityConnectProxy");
                _loginEvent = Type("IUnityConnectProxy").GetEvent("onUserLoginStateChange");
                _loginChanged = (ready, loggedIn) => { CancelCheck(); _ownership.Clear(); Message = "Unity account changed. Check My Assets again."; Changed?.Invoke(); };
                if (_loginEvent == null) throw new MissingMemberException("Unity account notifications are unavailable.");
                _loginEvent.AddEventHandler(_account, _loginChanged);
            }
            catch (Exception) { Message = "Unity's Asset Store metadata is unavailable in this Editor. Use My Assets to manage installation."; _account = null; }
        }

        /// <summary>Creates an isolated bridge with a supplied account and purchase transport.</summary>
        /// <param name="account">The account readiness object for this transport.</param>
        /// <param name="sendPurchaseQuery">Dispatches the actual bounded query and its completion callbacks.</param>
        /// <param name="abortPurchaseQuery">Aborts the supplied query without changing Unity's account service.</param>
        internal UnityAssetStoreBridge(object account, Action<object, Action<object>, Action> sendPurchaseQuery, Action<object> abortPurchaseQuery)
        {
            _account = account ?? throw new ArgumentNullException(nameof(account));
            _sendPurchaseQuery = sendPurchaseQuery ?? throw new ArgumentNullException(nameof(sendPurchaseQuery));
            _abortPurchaseQuery = abortPurchaseQuery ?? throw new ArgumentNullException(nameof(abortPurchaseQuery));
        }

        /// <summary>Resolves an exact member of the Unity-owned Package Manager API.</summary>
        /// <param name="name">The unqualified Unity internal type name.</param>
        /// <returns>The requested Unity type, or an exception handled by the caller.</returns>
        private Type Type(string name) => _assembly.GetType(Prefix + name, true);
        /// <summary>Gets the currently active Unity service from its native container.</summary>
        /// <param name="name">The expected service interface name.</param>
        /// <returns>The current Unity service instance.</returns>
        private object Resolve(string name)
        {
            var type = Type("ServicesContainer");
            var container = type.GetProperty("instance", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy).GetValue(null);
            return type.GetMethod("Resolve").MakeGenericMethod(Type(name)).Invoke(container, null);
        }
        /// <summary>Invokes the requested operation through Unity's current owning service.</summary>
        /// <param name="service">The owning service interface name.</param>
        /// <param name="method">The expected operation name.</param>
        /// <param name="args">The exact inputs expected by the Unity method.</param>
        /// <returns>The service's return value, or null for a void call.</returns>
        private object Call(string service, string method, params object[] args) => Type(service).GetMethod(method).Invoke(Resolve(service), args);
        /// <summary>Reads the field or property used by Unity's current data contract.</summary>
        /// <param name="value">The optional object returned by Unity.</param>
        /// <param name="name">The supported member name.</param>
        /// <returns>The member's value, or null when absent.</returns>
        internal static object Member(object value, string name)
        {
            if (value == null) return null;
            var type = value.GetType();
            return type.GetField(name)?.GetValue(value) ?? type.GetProperty(name)?.GetValue(value);
        }
        /// <summary>Adapts a bridge callback to Unity's resolved response delegate type.</summary>
        /// <param name="delegateType">The actual parameter type on Unity's service method.</param>
        /// <param name="callback">The bridge receiver for Unity's result.</param>
        /// <returns>A callback Unity can invoke with its result type.</returns>
        internal static Delegate Callback(Type delegateType, Action<object> callback)
        {
            var argument = Expression.Parameter(delegateType.GetMethod("Invoke").GetParameters()[0].ParameterType);
            return Expression.Lambda(delegateType, Expression.Invoke(Expression.Constant(callback), Expression.Convert(argument, typeof(object))), argument).Compile();
        }

        /// <summary>Reads current assembly presence and Unity's local asset metadata without checking purchases.</summary>
        /// <param name="dependency">Tracked tool identity and optional exact assembly name.</param>
        /// <returns>Local installation/download status with separately retained ownership verification.</returns>
        internal DependencyStatus Read(AssetDependency dependency)
        {
            bool assemblyPresent = string.IsNullOrEmpty(dependency.assemblyName) ? false :
                UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Any(item => item.GetName().Name == dependency.assemblyName);
            var status = new DependencyStatus { Installed = assemblyPresent, Ownership = _ownership.TryGetValue(dependency.productId, out var ownership) ? ownership : ASSET_OWNERSHIP.NOT_CHECKED };
            try
            {
                var imported = Call("IAssetStoreCache", "GetImportedPackage", (long?)dependency.productId);
                status.ImportedAssets = imported != null;
                if (string.IsNullOrEmpty(dependency.assemblyName)) status.Installed = status.ImportedAssets;
                if (status.Installed) status.InstalledVersion = Member(imported, "versionString") as string;
                var local = Call("IAssetStoreCache", "GetLocalInfo", (long?)dependency.productId);
                status.Downloaded = File.Exists(Member(local, "packagePath") as string);
                if (status.Downloaded) status.DownloadedVersion = Member(local, "versionString") as string;
            }
            catch (Exception) { status.Message = "Unity import/download metadata unavailable. Assembly detection is still shown; use My Assets for details."; }
            return status;
        }

        /// <summary>Parses verified product IDs and rejects incomplete purchase results.</summary>
        /// <param name="result">Unity's returned purchase-list object.</param>
        /// <returns>The reported positive IDs, including an empty set for a valid empty list.</returns>
        internal static HashSet<long> PurchasedIds(object result)
        {
            var list = Member(result, "list") as IEnumerable;
            if (list == null) throw new InvalidDataException("Unity returned incomplete ownership information.");
            return new HashSet<long>(list.Cast<object>().Select(item =>
            {
                object id = Member(item, "productId");
                long productId = id == null ? 0 : Convert.ToInt64(id);
                if (productId <= 0) throw new InvalidDataException("Unity returned an invalid product identity.");
                return productId;
            }));
        }

        /// <summary>Refreshes Unity's local download and import metadata and notifies the owner.</summary>
        internal void Refresh()
        {
            try { Call("IAssetStoreClient", "RefreshLocal"); Call("IAssetStoreClient", "RefreshImportedAssets"); }
            catch (Exception) { Message = "Unity's local asset metadata could not refresh. Use My Assets for details."; }
            Changed?.Invoke();
        }

        /// <summary>Starts a fresh explicit ownership check for the tracked products when signed in.</summary>
        /// <param name="products">The product IDs included in the reviewed check.</param>
        internal void CheckPurchases(IEnumerable<long> products)
        {
            if (_disposed) return;
            CancelCheck();
            var ids = products.Distinct().ToArray();
            if (ids.Length == 0) return;
            int generation = _generation;
            Message = null;
            try
            {
                if (_account == null) throw new InvalidOperationException();
                if (!(Member(_account, "isUserInfoReady") is bool ready && ready) || !(Member(_account, "isUserLoggedIn") is bool loggedIn && loggedIn))
                { Set(ids, ASSET_OWNERSHIP.SIGN_IN_REQUIRED); return; }
                RequestPurchases(ids, false, generation);
            }
            catch (Exception) { Fail(ids, "Ownership checking is unavailable in this Editor. Use My Assets to verify ownership and install."); }
        }

        /// <summary>Creates one Unity query bounded to the selected products and requested visibility.</summary>
        /// <param name="ids">The exact tracked products for this request.</param>
        /// <param name="hidden">Whether to use Unity's hidden-purchases filter.</param>
        /// <returns>The native Unity query object.</returns>
        internal object PurchaseQuery(long[] ids, bool hidden)
        {
            // Limit every request, including hidden purchases, to the tracked tools.
            var query = Activator.CreateInstance(Type("PurchasesQueryArgs"), 0, ids.Length, "", null);
            var field = query.GetType().GetField("productIds");
            field.SetValue(query, field.FieldType == typeof(long[]) ? (object)ids : ids.ToList());
            if (hidden)
            {
                var updateStatus = query.GetType().GetMethod("UpdateStatus");
                if (updateStatus != null) updateStatus.Invoke(query, new[] { Enum.Parse(updateStatus.GetParameters()[0].ParameterType, "Hidden") });
                else
                {
                    var status = query.GetType().GetField("status");
                    if (status == null || !status.FieldType.IsEnum) throw new MissingMemberException("Unity's hidden-purchase filter is unavailable.");
                    status.SetValue(query, Enum.Parse(status.FieldType, "Hidden"));
                }
            }
            return query;
        }

        /// <summary>Begins one owned purchase request and keeps its timeout until the active query ends.</summary>
        /// <param name="ids">The selected items still being checked.</param>
        /// <param name="hidden">Whether this is the hidden-purchases fallback.</param>
        /// <param name="generation">The account-check generation that admitted this request.</param>
        private void RequestPurchases(long[] ids, bool hidden, int generation)
        {
            object query = null;
            try
            {
                query = PurchaseQuery(ids, hidden);
                _deadline = EditorApplication.timeSinceStartup + 45;
                WatchQuery(query);
                Set(ids, ASSET_OWNERSHIP.CHECKING);
                // Status listeners may cancel, dispose or replace the operation before it is dispatched.
                if (!IsCurrentQuery(query, generation)) return;
                var send = _sendPurchaseQuery ?? SendNativePurchaseQuery;
                send(query, result => CompleteQuery(query, generation, ids, hidden, result), () =>
                {
                    if (IsCurrentQuery(query, generation))
                        Fail(ids, "Unity could not verify ownership. Check your connection and Unity sign-in, then retry or use My Assets.");
                });
            }
            catch (Exception)
            {
                if (!_disposed && generation == _generation && (query == null || ReferenceEquals(_query, query)))
                    Fail(ids, "Ownership checking is unavailable in this Editor. Use My Assets to verify ownership and install.");
            }
        }

        /// <summary>Dispatches the admitted query through Unity's current purchase service.</summary>
        /// <param name="query">The exact query object owned by this attempt.</param>
        /// <param name="succeeded">Consumes the returned purchase list.</param>
        /// <param name="failed">Reports Unity's failed request.</param>
        private void SendNativePurchaseQuery(object query, Action<object> succeeded, Action failed)
        {
            var method = Type("IAssetStoreRestAPI").GetMethod("GetPurchases");
            var parameters = method.GetParameters();
            var success = Callback(parameters[1].ParameterType, succeeded);
            var failure = Callback(parameters[2].ParameterType, _ => failed());
            method.Invoke(Resolve("IAssetStoreRestAPI"), new[] { query, success, failure });
        }

        /// <summary>Consumes only the current query response and checks hidden purchases before reporting absence.</summary>
        /// <param name="query">The responding attempt's exact query.</param>
        /// <param name="generation">The account-check generation owning the result.</param>
        /// <param name="ids">The tracked IDs for this attempt.</param>
        /// <param name="hidden">Whether this result is from the hidden-purchase filter.</param>
        /// <param name="result">Unity's returned purchase list.</param>
        private void CompleteQuery(object query, int generation, long[] ids, bool hidden, object result)
        {
            if (!IsCurrentQuery(query, generation)) return;
            HashSet<long> owned;
            try { owned = PurchasedIds(result); }
            catch (Exception) { Fail(ids, "Unity returned incomplete ownership information. Retry or use My Assets."); return; }
            foreach (long id in ids) if (owned.Contains(id)) _ownership[id] = ASSET_OWNERSHIP.PURCHASED;
            var missing = ids.Where(id => !owned.Contains(id)).ToArray();
            // Unity omits hidden purchases from its normal list. Keep watching the replacement query.
            if (!hidden && missing.Length > 0) { RequestPurchases(missing, true, generation); return; }
            foreach (long id in missing) _ownership[id] = ASSET_OWNERSHIP.NOT_IN_MY_ASSETS;
            WatchQuery(null);
            Message = "My Assets checked. Purchases from a publisher's own store may not appear here.";
            Changed?.Invoke();
        }

        /// <summary>Rejects callbacks from a cancelled attempt or an earlier stage of the same check.</summary>
        /// <param name="query">The exact native query captured by the callback.</param>
        /// <param name="generation">The account-check generation captured by the callback.</param>
        /// <returns>Whether this query still owns the current check.</returns>
        private bool IsCurrentQuery(object query, int generation) =>
            !_disposed && generation == _generation && ReferenceEquals(_query, query);

        /// <summary>Subscribes only for an outstanding request and detaches on every terminal path.</summary>
        /// <param name="query">The current request, or null when no request remains.</param>
        private void WatchQuery(object query)
        {
            bool wasChecking = Checking;
            _query = query;
            if (Checking == wasChecking) return;
            if (Checking) EditorApplication.update += Tick;
            else EditorApplication.update -= Tick;
        }

        /// <summary>Updates the selected ownership rows and publishes their new status once.</summary>
        /// <param name="ids">The products whose state changed.</param>
        /// <param name="state">The verified state to display.</param>
        private void Set(IEnumerable<long> ids, ASSET_OWNERSHIP state) { foreach (long id in ids) _ownership[id] = state; Changed?.Invoke(); }
        /// <summary>Stops monitoring a failed request and preserves an actionable reason.</summary>
        /// <param name="ids">The products that could not be verified.</param>
        /// <param name="message">The displayed failure and recovery action.</param>
        private void Fail(long[] ids, string message) { WatchQuery(null); Message = message; Set(ids, ASSET_OWNERSHIP.UNAVAILABLE); }
        /// <summary>Expires only the active request when its deadline passes.</summary>
        private void Tick()
        {
            if (!Checking || EditorApplication.timeSinceStartup < _deadline) return;
            var pending = _ownership.Where(item => item.Value == ASSET_OWNERSHIP.CHECKING).Select(item => item.Key).ToArray();
            CancelCheck(); Fail(pending, "Ownership check timed out. Retry or use My Assets.");
        }
        /// <summary>Detaches the timeout and fences late replies before asking Unity to abort.</summary>
        private void CancelCheck()
        {
            _generation++;
            var query = _query;
            WatchQuery(null);
            if (query != null)
                try
                {
                    if (_abortPurchaseQuery == null) Call("IAssetStoreRestAPI", "AbortGetPurchases", query);
                    else _abortPurchaseQuery(query);
                }
                catch (Exception) { } // A late Unity response cannot re-enter the retired generation.
            foreach (long id in _ownership.Keys.ToArray()) if (_ownership[id] == ASSET_OWNERSHIP.CHECKING) _ownership[id] = ASSET_OWNERSHIP.NOT_CHECKED;
        }

        /// <summary>Opens Unity's native import confirmation only for a verified, downloaded tool.</summary>
        /// <param name="dependency">The tracked product the caller explicitly chose to import.</param>
        internal void Import(AssetDependency dependency)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || PackageOperations.instance.Busy)
                throw new InvalidOperationException("Finish the current package operation and exit Play Mode before importing.");
            if (_account == null || !(Member(_account, "isUserLoggedIn") is bool loggedIn && loggedIn) || !Read(dependency).CanImport)
                throw new InvalidOperationException("Check My Assets first. Import requires verified ownership and a downloaded package.");
            // Unity's installer records AssetOrigin and opens its native file-selection confirmation.
            Call("IAssetStorePackageInstaller", "Install", dependency.productId, true);
            Message = "Complete the Import dialog in Unity. Cancel leaves the project unchanged. Status refreshes after import.";
            Changed?.Invoke();
        }

        /// <summary>Opens Unity's own Package Manager at the selected tracked product.</summary>
        /// <param name="productId">The verified identifier of the product to select.</param>
        internal static void OpenMyAssets(long productId) => UnityEditor.PackageManager.UI.Window.Open(productId.ToString());
        /// <summary>Retires the request and removes the bridge's account and timeout listeners.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true; CancelCheck();
            if (_account != null && _loginEvent != null && _loginChanged != null) _loginEvent.RemoveEventHandler(_account, _loginChanged);
        }
    }
}
