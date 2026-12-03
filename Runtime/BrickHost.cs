// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using QFSW.QC;
using UnityEngine;
using UnityEngine.Scripting;

namespace Geurts.GameForge.God
{
    /// <summary>One shared registry per execution context, reset even when Play Mode domain reload is disabled.</summary>
    public static class BrickHost
    {
        public const string GodId = "com.geurts.gameforge.god";
        public const string DocumentationId = "com.geurts.gameforge.documentation";
        public static BrickRegistry Current { get; private set; }
        /// <summary>Notifies main-thread scene consumers when the discovered registry becomes available or finishes shutting down.</summary>
        public static event Action CurrentChanged;
        /// <summary>Retains an observer failure from the latest registry transition even when Diagnostics is unavailable.</summary>
        public static string CurrentObserverFailure { get; private set; }
        private static readonly List<string> _discoveryIssues = new List<string>();
        public static IReadOnlyList<string> DiscoveryIssues => _discoveryIssues.AsReadOnly();
        /// <summary>Retains the first 32 discovery issues and forwards each warning to available Diagnostics.</summary>
        /// <param name="message">The discovery or registration problem to record.</param>
        private static void DiscoveryIssue(string message) { if (_discoveryIssues.Count < 32) _discoveryIssues.Add(message); GodLog.Warning(message); }

        /// <summary>Initializes a fresh registry and discovers attributed bricks.</summary>
        public static void Initialize()
        {
            Shutdown(); _discoveryIssues.Clear();
            BrickSettingsBundle defaults = null;
            string root;
#if UNITY_EDITOR
            root = Path.Combine(Path.GetDirectoryName(Application.dataPath), "ProjectSettings/GeurtsGameForge");
#else
            root = Path.Combine(Application.persistentDataPath, "GeurtsGameForge");
            var asset = Resources.Load<TextAsset>("GeurtsBrickDefaults");
            if (asset) defaults = JsonUtility.FromJson<BrickSettingsBundle>(asset.text);
#endif
            Current = new BrickRegistry(new BrickSettingsStore(root, defaults));
            Current.Register(new GodBrick());
            foreach (var assembly in UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies())
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException error) { types = error.Types.Where(type => type != null).ToArray(); DiscoveryIssue("Partial brick discovery in " + assembly.GetName().Name + ": " + error.Message); }
                catch (Exception error) { DiscoveryIssue("Brick discovery failed in " + assembly.GetName().Name + ": " + error.Message); continue; }
                foreach (var type in types)
                    if (!type.IsAbstract && typeof(IBrick).IsAssignableFrom(type) && type.IsDefined(typeof(BrickAttribute), false))
                        try
                        {
                            var brick = (IBrick)Activator.CreateInstance(type);
                            if (!Current.Register(brick)) DiscoveryIssue("Duplicate brick registration ignored: " + brick.Id);
                        }
                        catch (Exception error) { DiscoveryIssue("Could not register " + type.FullName + ": " + error.GetBaseException().Message); }
            }
            NotifyCurrentChanged();
        }

        /// <summary>Stops all owned services before reload, exit or a context change.</summary>
        public static void Shutdown()
        {
            if (Current == null) return;
            Current.Dispose();
            Current = null;
            NotifyCurrentChanged();
        }

        /// <summary>Delivers the settled host change and isolates individual observer failures.</summary>
        private static void NotifyCurrentChanged()
        {
            CurrentObserverFailure = null;
            var observers = CurrentChanged;
            if (observers == null) return;

            foreach (Action observer in observers.GetInvocationList())
                try { observer(); }
                catch (Exception error)
                {
                    CurrentObserverFailure = "Registry observer failed: " + error.GetBaseException().Message;
                    GodLog.Warning(CurrentObserverFailure);
                }
        }

        /// <summary>Stops the previous registry before a Unity execution context starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Shutdown(); }
        /// <summary>Initializes the registry after scene load and registers one shutdown callback.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start()
        {
            Initialize(); Application.quitting -= Shutdown; Application.quitting += Shutdown;
        }

        /// <summary>Returns a read-only inventory of brick versions and lifecycle states.</summary>
        /// <returns>The registered bricks, or an explanation when God has not started.</returns>
        [Command("GeurtsGameForge.ListBricks", "Lists registered brick versions and lifecycle state. Developer only.")]
        [Preserve]
        [ForgeCommand(FORGE_AUDIENCE.DEVELOPER)]
        private static string ListBricks()
        {
            return Current == null ? "Geurts Game Forge God has not started." : string.Join("\n", Current.Registrations.Select(item => item.Brick.DisplayName + " " + item.Brick.Version + " — " + item.Status));
        }

        /// <summary>Supplies the mandatory host registration for native sessions and God health checks.</summary>
        private sealed class GodBrick : IBrick
        {
            public string Id => GodId;
            public string DisplayName => "Geurts Game Forge God";
            public string Version => "0.50.2";
            public string[] Dependencies => Array.Empty<string>();
            /// <summary>Starts the owned brick through its existing God lifecycle context.</summary>
            /// <param name="context">The God-owned lifetime, settings and capability context.</param>
            public void Start(BrickContext context)
            {
                var nativeSessions = new ForgeNativeSessionRegistry();
                context.Own(nativeSessions); context.Provide<IForgeNativeSessionRegistry>(nativeSessions);
                ForgeLog.RegisterTopics("GameForge"); GodHealthChecks.Register(context); GodLog.Info("Geurts Game Forge God started.");
            }
            /// <summary>Releases the owned brick lifecycle state through the existing stop boundary.</summary>
            public void Stop() { }
        }
    }

    /// <summary>Shared project logging entry point. Logging is optional and requires available Diagnostics.</summary>
    public static class GodLog
    {
        private static readonly string[] _topics = { "GameForge" };
        /// <summary>Captures information only when Diagnostics is available.</summary>
        /// <param name="message">The owned operational message, captured only when Diagnostics is available.</param>
        public static void Info(string message) { Write(message, GameForgeLogSeverity.Info); }
        /// <summary>Captures a warning only when Diagnostics is available.</summary>
        /// <param name="message">The owned operational message, captured only when Diagnostics is available.</param>
        public static void Warning(string message) { Write(message, GameForgeLogSeverity.Warning); }
        /// <summary>Routes an owned error through the existing Forge logging boundary.</summary>
        /// <param name="message">The owned operational message, captured only when Diagnostics is available.</param>
        public static void Error(string message) { Write(message, GameForgeLogSeverity.Error); }
        /// <summary>Forwards a developer message through the GameForge topic when Diagnostics is attached.</summary>
        /// <param name="message">The operational message to forward.</param>
        /// <param name="severity">The source severity used to select the capture method.</param>
        private static void Write(string message, GameForgeLogSeverity severity)
        {
            if (!ForgeLog.CaptureAvailable) return;
            if (severity == GameForgeLogSeverity.Warning) ForgeLog.Warning(message, FORGE_AUDIENCE.DEVELOPER, null, _topics);
            else if (severity == GameForgeLogSeverity.Error) ForgeLog.Error(message, FORGE_AUDIENCE.DEVELOPER, null, _topics);
            else ForgeLog.Info(message, FORGE_AUDIENCE.DEVELOPER, null, _topics);
        }
    }
}
