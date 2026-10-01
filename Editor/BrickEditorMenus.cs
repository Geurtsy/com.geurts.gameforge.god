// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Associates an installed brick with one synchronous, static, parameterless Editor menu opener.</summary>
    /// <remarks>Apply in an Editor-only assembly. Openers display tools; they must not install packages or change project content on opening.</remarks>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class BrickEditorMenuAttribute : Attribute
    {
        public string PackageId { get; }

        /// <summary>Optional concrete EditorWindow used for the brick's panel inside God. Defaults to the opener's declaring window type.</summary>
        public Type PanelType { get; set; }

        /// <summary>Declares the installed package whose tools this method opens.</summary>
        /// <param name="packageId">The exact Unity package identity, for example com.geurts.gameforge.example.</param>
        public BrickEditorMenuAttribute(string packageId) { PackageId = packageId; }
    }

    /// <summary>Routes installed bricks to locally registered tools without optional package assembly dependencies.</summary>
    internal sealed class BrickEditorMenus
    {
        private sealed class Route
        {
            internal MethodInfo Open, Validate;
            internal string Unavailable;
        }

        private static readonly Dictionary<string, string[]> _knownMenuPaths = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { BrickHost.GodId, new[] { "Tools/Geurts Game Forge/Build Forge" } },
            { BrickHost.DocumentationId, new[] { DocumentationBridge.CompanionMenuPath, DocumentationBridge.PreviousCompanionMenuPath, DocumentationBridge.LegacyMenuPath } },
            { "com.geurts.gameforge.diagnostics", new[] { "Tools/Geurts Game Forge/Diagnostics" } },
            { "com.geurts.gameforge.sceneloading", new[] { "Tools/Geurts Game Forge/Scene Loading and Bootstrap" } }
        };
        internal static BrickEditorMenus Shared { get; } = new BrickEditorMenus();
        private readonly Func<PackageInfo[]> _packages;
        private readonly Func<IEnumerable<MethodInfo>> _discover;
        private readonly Func<MethodInfo, IEnumerable<MenuItem>> _menuAttributes;
        private readonly Action<BrickEntry, string> _information;
        private Dictionary<string, Route> _routes;
        private string _discoveryFailure;

        internal BrickEditorMenus(Func<PackageInfo[]> packages = null, Func<IEnumerable<MethodInfo>> discover = null,
            Action<BrickEntry, string> information = null, Func<MethodInfo, IEnumerable<MenuItem>> menuAttributes = null)
        {
            _packages = packages ?? PackageInfo.GetAllRegisteredPackages;
            _discover = discover ?? (() => TypeCache.GetMethodsWithAttribute<BrickEditorMenuAttribute>()
                .Concat(TypeCache.GetMethodsWithAttribute<MenuItem>()));
            _information = information ?? BrickInformationWindow.ShowInformation;
            _menuAttributes = menuAttributes ?? (method => method.GetCustomAttributes<MenuItem>());
        }

        internal static BrickEntry[] Installed(IEnumerable<BrickEntry> entries) => entries
            .Where(entry => entry?.Installed != null && entry.Installed.name.StartsWith("com.geurts.gameforge.", StringComparison.Ordinal))
            .GroupBy(entry => entry.Installed.name, StringComparer.Ordinal).Select(group => group.First())
            .OrderBy(entry => entry.Installed.name == BrickHost.GodId ? 0 : 1)
            .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToArray();

        internal string ActionLabel(BrickEntry entry)
        {
            string id = Identity(entry);
            var route = Resolve(id);
            return route.Unavailable != null ? "Information" : id == BrickHost.GodId ? "Build Forge" : "Open panel";
        }

        internal bool Open(BrickEntry entry)
        {
            string id = Identity(entry);
            try
            {
                var installed = _packages().FirstOrDefault(package => package.name == id);
                if (installed == null)
                {
                    _information(entry, "This brick is no longer installed. Refresh the catalogue to see the current package list.");
                    return false;
                }
                entry = new BrickEntry { Installed = installed, Catalogue = entry.Catalogue?.id == id ? entry.Catalogue : null };
                var route = Resolve(id);
                if (route.Unavailable != null) { _information(entry, route.Unavailable); return false; }
                if (route.Validate != null && !(bool)route.Validate.Invoke(null, null))
                {
                    _information(entry, "This brick's menu is currently unavailable. Resolve its setup requirements or wait for Unity to finish its current work, then try again.");
                    return false;
                }
                route.Open.Invoke(null, null);
                return true;
            }
            catch (Exception error)
            {
                if (error is TargetInvocationException invocation && invocation.InnerException != null) error = invocation.InnerException;
                _information(entry, "The brick's menu could not be opened: " + error.Message + " Check the package's setup and try again.");
                return false;
            }
        }

        // Resolve only locally registered code. Never invoke a window opener while embedding a panel.
        internal Type PanelType(BrickEntry entry, out string reason)
        {
            reason = null;
            try
            {
                string id = Identity(entry);
                if (!_packages().Any(package => package.name == id))
                { reason = "This brick is no longer installed."; return null; }
                var route = Resolve(id);
                if (route.Unavailable != null) { reason = route.Unavailable; return null; }
                if (route.Validate != null && !(bool)route.Validate.Invoke(null, null))
                { reason = "This brick's panel is currently unavailable. Resolve its setup requirements and try again."; return null; }
                Type type = route.Open.GetCustomAttribute<BrickEditorMenuAttribute>()?.PanelType ??
                    (id == BrickHost.GodId ? typeof(BuildForgeWindow) : route.Open.DeclaringType);
                if (type == null || !typeof(EditorWindow).IsAssignableFrom(type) || type.IsAbstract || type.ContainsGenericParameters)
                { reason = "This menu does not declare an embeddable Editor window. Its package information is available here."; return null; }
                return type;
            }
            catch (Exception error)
            { reason = "The brick's panel could not be resolved: " + (error.InnerException ?? error).Message; return null; }
        }

        private static string Identity(BrickEntry entry) => entry.Installed?.name ?? entry.Id;

        private Route Resolve(string id)
        {
            EnsureRoutes();
            if (_routes.TryGetValue(id, out var route)) return route;
            route = new Route
            {
                Unavailable = _discoveryFailure ?? "This brick has no registered Editor menu. Its package information is available here."
            };
            _routes.Add(id, route);
            return route;
        }

        // Discovery is cached until the next assembly reload. Catalogue data never selects executable code.
        private void EnsureRoutes()
        {
            if (_routes != null) return;
            _routes = new Dictionary<string, Route>(StringComparer.Ordinal);
            try
            {
                var methods = _discover().Distinct().ToArray();
                var custom = methods.Select(method => new { Method = method, Attribute = method.GetCustomAttribute<BrickEditorMenuAttribute>() })
                    .Where(item => !string.IsNullOrEmpty(item.Attribute?.PackageId));
                foreach (var group in custom.GroupBy(item => item.Attribute.PackageId, StringComparer.Ordinal))
                    _routes.Add(group.Key, BuildRoute(group.Select(item => item.Method).ToArray(), Array.Empty<MethodInfo>()));

                var menuItems = methods.SelectMany(method => _menuAttributes(method)
                    .Select(attribute => new { Method = method, Attribute = attribute })).ToArray();
                foreach (var known in _knownMenuPaths)
                {
                    if (_routes.ContainsKey(known.Key)) continue;
                    // Prefer the current fixed route, retaining the older companion route when it is absent.
                    // A malformed current registration remains unavailable rather than bypassing its validation.
                    string path = known.Value.FirstOrDefault(candidate => menuItems.Any(item => item.Attribute.menuItem == candidate));
                    var matches = menuItems.Where(item => path != null && item.Attribute.menuItem == path).ToArray();
                    _routes.Add(known.Key, BuildRoute(matches.Where(item => !item.Attribute.validate).Select(item => item.Method).ToArray(),
                        matches.Where(item => item.Attribute.validate).Select(item => item.Method).ToArray()));
                }
            }
            catch (Exception error)
            {
                _routes.Clear();
                _discoveryFailure = "Editor menu discovery failed: " + error.Message + " Resolve script errors and reopen Game Forge God.";
            }
        }

        private static Route BuildRoute(MethodInfo[] openers, MethodInfo[] validators)
        {
            if (openers.Length == 0) return new Route { Unavailable = "This installed package does not provide its expected Editor menu. Check its setup or update the package; its information is available here." };
            if (openers.Length > 1 || validators.Length > 1) return new Route { Unavailable = "Multiple Editor menus are registered for this brick. Ask the package author to keep one menu registration; no conflicting menu was opened." };
            if (!ValidMethod(openers[0], typeof(void)) || (validators.Length == 1 && !ValidMethod(validators[0], typeof(bool))))
                return new Route { Unavailable = "This brick has an invalid Editor menu registration. Its opener must be synchronous, static, parameterless and return void; a menu validator must return bool. Update the package or contact its author." };
            return new Route { Open = openers[0], Validate = validators.FirstOrDefault() };
        }

        private static bool ValidMethod(MethodInfo method, Type result) => method.IsStatic && !method.ContainsGenericParameters &&
            method.ReturnType == result && method.GetParameters().Length == 0 && !method.IsDefined(typeof(AsyncStateMachineAttribute), false);
    }
}
