// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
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

        /// <summary>Initializes a fresh registry and discovers attributed bricks.</summary>
        public static void Initialize()
        {
            Shutdown();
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
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException error) { types = error.Types.Where(type => type != null).ToArray(); }
                foreach (var type in types)
                    if (!type.IsAbstract && typeof(IBrick).IsAssignableFrom(type) && type.IsDefined(typeof(BrickAttribute), false))
                        try
                        {
                            var brick = (IBrick)Activator.CreateInstance(type);
                            if (!Current.Register(brick)) GodLog.Warning("Duplicate brick registration ignored: " + brick.Id);
                        }
                        catch (Exception error) { GodLog.Warning("Could not register " + type.FullName + ": " + error.GetBaseException().Message); }
            }
        }

        /// <summary>Stops all owned services before reload, exit or a context change.</summary>
        public static void Shutdown() { Current?.Dispose(); Current = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Shutdown(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start()
        {
            DeveloperConsoleBridge.RestoreLoadedBridges();
            Initialize(); Application.quitting -= Shutdown; Application.quitting += Shutdown;
        }

        [Command("GeurtsGameForge.ListBricks", "Lists registered brick versions and lifecycle state. Developer only.")]
        [Preserve]
        [ForgeCommand(FORGE_AUDIENCE.DEVELOPER)]
        private static string ListBricks()
        {
            return Current == null ? "Geurts Game Forge God has not started." : string.Join("\n", Current.Registrations.Select(item => item.Brick.DisplayName + " " + item.Brick.Version + " — " + item.Status));
        }

        private sealed class GodBrick : IBrick
        {
            public string Id => GodId;
            public string DisplayName => "Geurts Game Forge God";
            public string Version => "0.33.4";
            public string[] Dependencies => Array.Empty<string>();
            public void Start(BrickContext context) { ForgeLog.RegisterTopics("GameForge"); GodHealthChecks.Register(context); GodLog.Info("Geurts Game Forge God started."); }
            public void Stop() { }
        }
    }

    /// <summary>Shared project logging entry point; uses an optional Diagnostics provider and otherwise preserves Unity Console output.</summary>
    public static class GodLog
    {
        /// <summary>Emits one Unity log captured by the configured Quantum Console instance.</summary>
        public static void Info(string message) { Write(message, GameForgeLogSeverity.Info); }
        /// <summary>Emits a warning captured by Quantum Console's Unity logging integration.</summary>
        public static void Warning(string message) { Write(message, GameForgeLogSeverity.Warning); }
        public static void Error(string message) { Write(message, GameForgeLogSeverity.Error); }
        private static void Write(string message, GameForgeLogSeverity severity)
        {
            if (severity == GameForgeLogSeverity.Warning) ForgeLog.Warning(message, FORGE_AUDIENCE.DEVELOPER, null, "GameForge");
            else if (severity == GameForgeLogSeverity.Error) ForgeLog.Error(message, FORGE_AUDIENCE.DEVELOPER, null, "GameForge");
            else ForgeLog.Info(message, FORGE_AUDIENCE.DEVELOPER, null, "GameForge");
        }
    }
}
