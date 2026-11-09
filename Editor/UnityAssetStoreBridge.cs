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
        private object _account, _query;
        private EventInfo _loginEvent;
        private Action<bool, bool> _loginChanged;
        private double _deadline;
        private int _generation;
        private bool _disposed;
        internal event Action Changed;
        internal bool Checking => _query != null;
        internal string Message { get; private set; }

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
            EditorApplication.update += Tick;
        }

        private Type Type(string name) => _assembly.GetType(Prefix + name, true);
        private object Resolve(string name)
        {
            var type = Type("ServicesContainer");
            var container = type.GetProperty("instance", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy).GetValue(null);
            return type.GetMethod("Resolve").MakeGenericMethod(Type(name)).Invoke(container, null);
        }
        private object Call(string service, string method, params object[] args) => Type(service).GetMethod(method).Invoke(Resolve(service), args);
        internal static object Member(object value, string name)
        {
            if (value == null) return null;
            var type = value.GetType();
            return type.GetField(name)?.GetValue(value) ?? type.GetProperty(name)?.GetValue(value);
        }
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

        internal static HashSet<long> PurchasedIds(object result)
        {
            var list = Member(result, "list") as IEnumerable;
            if (list == null) throw new InvalidDataException("Unity returned incomplete ownership information.");
            return new HashSet<long>(list.Cast<object>().Select(item =>
            {
                object id = Member(item, "productId");
                if (id == null || Convert.ToInt64(id) <= 0) throw new InvalidDataException("Unity returned an invalid product identity.");
                return Convert.ToInt64(id);
            }));
        }

        internal void Refresh()
        {
            try { Call("IAssetStoreClient", "RefreshLocal"); Call("IAssetStoreClient", "RefreshImportedAssets"); }
            catch (Exception) { Message = "Unity's local asset metadata could not refresh. Use My Assets for details."; }
            Changed?.Invoke();
        }

        internal void CheckPurchases(IEnumerable<long> products)
        {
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

        private void RequestPurchases(long[] ids, bool hidden, int generation)
        {
            try
            {
                _query = PurchaseQuery(ids, hidden);
                Set(ids, ASSET_OWNERSHIP.CHECKING); _deadline = EditorApplication.timeSinceStartup + 45;
                var method = Type("IAssetStoreRestAPI").GetMethod("GetPurchases");
                var parameters = method.GetParameters();
                var success = Callback(parameters[1].ParameterType, result =>
                {
                    if (_disposed || generation != _generation) return;
                    try
                    {
                        var owned = PurchasedIds(result);
                        foreach (long id in ids) if (owned.Contains(id)) _ownership[id] = ASSET_OWNERSHIP.PURCHASED;
                        var missing = ids.Where(id => !owned.Contains(id)).ToArray();
                        // Unity omits hidden purchases from its normal list. Check those before reporting absence.
                        if (!hidden && missing.Length > 0) { RequestPurchases(missing, true, generation); return; }
                        foreach (long id in missing) _ownership[id] = ASSET_OWNERSHIP.NOT_IN_MY_ASSETS;
                        _query = null; Message = "My Assets checked. Purchases from a publisher's own store may not appear here."; Changed?.Invoke();
                    }
                    catch (Exception) { Fail(ids, "Unity returned incomplete ownership information. Retry or use My Assets."); }
                });
                var failure = Callback(parameters[2].ParameterType, error =>
                {
                    if (!_disposed && generation == _generation) Fail(ids, "Unity could not verify ownership. Check your connection and Unity sign-in, then retry or use My Assets.");
                });
                method.Invoke(Resolve("IAssetStoreRestAPI"), new[] { _query, success, failure });
            }
            catch (Exception) { Fail(ids, "Ownership checking is unavailable in this Editor. Use My Assets to verify ownership and install."); }
        }
        private void Set(IEnumerable<long> ids, ASSET_OWNERSHIP state) { foreach (long id in ids) _ownership[id] = state; Changed?.Invoke(); }
        private void Fail(long[] ids, string message) { _query = null; Message = message; Set(ids, ASSET_OWNERSHIP.UNAVAILABLE); }
        private void Tick()
        {
            if (!Checking || EditorApplication.timeSinceStartup < _deadline) return;
            var pending = _ownership.Where(item => item.Value == ASSET_OWNERSHIP.CHECKING).Select(item => item.Key).ToArray();
            CancelCheck(); Fail(pending, "Ownership check timed out. Retry or use My Assets.");
        }
        private void CancelCheck()
        {
            _generation++;
            var query = _query; _query = null;
            if (query != null) try { Call("IAssetStoreRestAPI", "AbortGetPurchases", query); } catch (Exception) { }
            foreach (long id in _ownership.Keys.ToArray()) if (_ownership[id] == ASSET_OWNERSHIP.CHECKING) _ownership[id] = ASSET_OWNERSHIP.NOT_CHECKED;
        }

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

        internal static void OpenMyAssets(long productId) => UnityEditor.PackageManager.UI.Window.Open(productId.ToString());
        public void Dispose()
        {
            _disposed = true; CancelCheck(); EditorApplication.update -= Tick;
            if (_account != null && _loginEvent != null && _loginChanged != null) _loginEvent.RemoveEventHandler(_account, _loginChanged);
        }
    }
}
