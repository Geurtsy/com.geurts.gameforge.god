// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.God.Editor
{
    internal sealed class BuildForgeStepStatus
    {
        internal readonly string Name;
        internal readonly bool Complete;
        internal readonly string Detail;
        internal BuildForgeStepStatus(string name, bool complete, string detail)
        { Name = name; Complete = complete; Detail = detail; }
    }

    /// <summary>Shares read-only setup verification between open Forge windows; no completion flag is persisted.</summary>
    internal static class BuildForgeStatus
    {
        internal const int StepCount = 1;
        private static readonly string[] _names = { "BigBang bootstrap" };
        internal static CommandmentsReadiness Foundation { get; private set; } = new CommandmentsReadiness(false, null, "Local Commandments not checked.");
        private static Action _changed;
        private static BrickRegistry _registry;
        private static bool _pending = true, _checked, _checking;
        private static string _waitingReason;
        private static string[] _watchedPaths = Array.Empty<string>();
        private static string _fingerprint;
        private static double _nextPoll;
        internal static Func<BuildForgeStepStatus[]> EvaluateForTests;
        internal static Func<CommandmentsReadiness> EvaluateFoundationForTests;
        internal static Func<string> WaitingReasonForTests;
        internal static string ProjectRootForTests;
        internal static int ObserverCount { get; private set; }
        internal static int EvaluationCount { get; private set; }
        internal static BuildForgeStepStatus[] Steps { get; private set; } = EmptySteps();
        internal static string ProjectRoot => ProjectRootForTests ?? Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        internal static string WaitingReason => _waitingReason;
        internal static bool IsCurrent => _checked && !_pending && _waitingReason == null;
        internal static bool IsComplete => IsCurrent && Foundation.Ready && CompletedCount == StepCount;
        internal static int CompletedCount => Steps.Count(step => step.Complete);
        internal static int NextStep => Array.FindIndex(Steps, step => !step.Complete);
        internal static string ProgressText => _waitingReason != null ? "Setup verification paused" : !IsCurrent ? "Checking setup…" :
            IsComplete ? "Foundation and bootstrap ready" : !Foundation.Ready ? "Local Commandments need attention" : "Bootstrap needs setup";

        internal static IDisposable Subscribe(Action changed)
        {
            if (changed == null) throw new ArgumentNullException(nameof(changed));
            if (ObserverCount++ == 0) StartWatching();
            _changed += changed;
            RequestRefresh();
            return new Subscription(changed);
        }

        internal static void RequestRefresh()
        {
            // Loading a preview scene for verification must not invalidate its own result.
            if (_checking) return;
            bool wasCurrent = IsCurrent;
            _pending = true;
            if (wasCurrent) _changed?.Invoke();
        }

        private static void StartWatching()
        {
            _checked = false; _pending = true; _waitingReason = null;
            Steps = EmptySteps();

            _watchedPaths = Array.Empty<string>(); _fingerprint = null; _nextPoll = 0;
            _registry = BrickHost.Current; if (_registry != null) _registry.Changed += RequestRefresh;
            UnityEditor.PackageManager.Events.registeredPackages += PackagesChanged;
            CommandmentsIntegration.Changed += RequestRefresh;
            EditorApplication.update += Tick;
            EditorApplication.projectChanged += RequestRefresh;
            EditorBuildSettings.sceneListChanged += RequestRefresh;
            EditorSceneManager.sceneDirtied += SceneChanged;
            EditorSceneManager.sceneSaved += SceneChanged;
            EditorSceneManager.sceneClosed += SceneChanged;
            EditorSceneManager.sceneOpened += SceneOpened;
            Undo.undoRedoPerformed += RequestRefresh;
        }

        private static void StopWatching()
        {
            if (_registry != null) _registry.Changed -= RequestRefresh; _registry = null;
            UnityEditor.PackageManager.Events.registeredPackages -= PackagesChanged;
            CommandmentsIntegration.Changed -= RequestRefresh;
            EditorApplication.update -= Tick;
            EditorApplication.projectChanged -= RequestRefresh;
            EditorBuildSettings.sceneListChanged -= RequestRefresh;
            EditorSceneManager.sceneDirtied -= SceneChanged;
            EditorSceneManager.sceneSaved -= SceneChanged;
            EditorSceneManager.sceneClosed -= SceneChanged;
            EditorSceneManager.sceneOpened -= SceneOpened;
            Undo.undoRedoPerformed -= RequestRefresh;
            _checked = false; _pending = true; _waitingReason = null;

            _watchedPaths = Array.Empty<string>(); _fingerprint = null;
        }

        private static void PackagesChanged(UnityEditor.PackageManager.PackageRegistrationEventArgs _) { RequestRefresh(); }
        private static void SceneOpened(Scene scene, OpenSceneMode mode) => SceneChanged(scene);
        private static void SceneChanged(Scene scene)
        {
            if (!_checking && !EditorSceneManager.IsPreviewScene(scene) &&
                (scene.path == BuildForgeSetup.BootScenePath || scene.path == BuildForgeSetup.DevelopmentScenePath)) RequestRefresh();
        }

        internal static void Tick()
        {
            if (ObserverCount == 0 || _checking) return;
            if (_registry != BrickHost.Current)
            {
                if (_registry != null) _registry.Changed -= RequestRefresh;
                _registry = BrickHost.Current; if (_registry != null) _registry.Changed += RequestRefresh;
                _pending = true;
            }
            string reason = WaitingReasonForTests != null ? WaitingReasonForTests() : ReadWaitingReason();
            bool changed = reason != _waitingReason;
            if (changed) { _waitingReason = reason; _pending = true; }
            if (reason != null) { if (changed) _changed?.Invoke(); return; }

            // Poll only exact file metadata and registered directory existence. No directory traversal,
            // scene loading or asset search occurs here unless an observed input actually changes.
            bool watchInputs = EvaluateForTests == null || ProjectRootForTests != null;
            if (!_pending && EditorApplication.timeSinceStartup >= _nextPoll && watchInputs)
            {
                _nextPoll = EditorApplication.timeSinceStartup + 2;
                if (Fingerprint(_watchedPaths) != _fingerprint) _pending = true;
            }
            if (!_pending) return;
            _checking = true;
            try
            {
                var result = EvaluateForTests != null ? EvaluateForTests() : Evaluate();
                if (EvaluateFoundationForTests != null) Foundation = EvaluateFoundationForTests();
                if (result == null || result.Length != StepCount || result.Any(step => step == null))
                    throw new InvalidOperationException("Setup verification returned an incomplete result. Recheck the forge.");
                Steps = result;
                if (watchInputs)
                {
                    _watchedPaths = WatchedPaths();
                    _fingerprint = Fingerprint(_watchedPaths);
                }
                _checked = true;
                _pending = false;
            }
            catch (Exception error)
            {
                Steps = _names.Select(name => new BuildForgeStepStatus(name, false, error.Message)).ToArray();
                _checked = true; _pending = false;
            }
            finally { _checking = false; EvaluationCount++; _nextPoll = EditorApplication.timeSinceStartup + 2; }
            _changed?.Invoke();
        }

        internal static string ReadWaitingReason()
        {

            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Exit Play Mode to verify the saved forge setup.";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return "Waiting for Unity to finish compiling or importing. Setup will be checked automatically.";
            if (EditorUtility.scriptCompilationFailed) return "Fix Unity script errors before verifying the forge setup.";
            if (BuildPipeline.isBuildingPlayer) return "Waiting for the player build to finish.";
            if (BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy || ForgeSetupRegistry.FindOwner<IForgeProjectTools>("com.geurts.gameforge.angels")?.Busy == true) return "Build Forge is working. Setup will be checked when it finishes.";
            if (PackageOperations.instance.Busy) return "Waiting for the current package operation to finish.";
            if (CommandmentsIntegration.IsBusy) return "Wait for the current Commandments operation to finish.";
            return null;
        }

        private delegate bool CheckStep(out string detail);
        private static BuildForgeStepStatus[] EmptySteps() => _names.Select(name => new BuildForgeStepStatus(name, false, "Not checked.")).ToArray();
        private static BuildForgeStepStatus Check(int index, CheckStep check)
        {
            try { bool complete = check(out string detail); return new BuildForgeStepStatus(_names[index], complete, detail); }
            catch (Exception error) { return new BuildForgeStepStatus(_names[index], false, error.Message); }
        }

        private static BuildForgeStepStatus[] Evaluate()
        {
            Foundation = CommandmentsIntegration.InspectLocalFoundationAt(ProjectRoot);
            return new[] { Check(0, BuildForgeSetup.ScenesComplete) };
        }

        private static string[] WatchedPaths()
        {
            var paths = new List<string> { Path.Combine(ProjectRoot, "GeurtsGameForgeCommandments/AI_READ_FIRST.md"),
                Path.Combine(ProjectRoot, "GeurtsGameForgeCommandments/GeurtsTechniqueManifest.md"),
                Path.Combine(ProjectRoot, "GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsCommandmentsCompanionContract.json"),
                Path.Combine(ProjectRoot, ForgeProjectLayout.DefinitionPath), Path.Combine(ProjectRoot, BuildForgeSetup.BootScenePath),
                Path.Combine(ProjectRoot, BuildForgeSetup.DevelopmentScenePath), Path.Combine(ProjectRoot, "ProjectSettings/EditorBuildSettings.asset") };
            try
            {
                string manifest = System.Text.Encoding.UTF8.GetString(CommandmentsIntegration.ReadLocalBytes(ProjectRoot, "GeurtsTechniqueManifest.md"));
                foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(manifest, @"(?m)^\| `(?<path>[^`]+)` \|"))
                    paths.Add(ForgeProjectLayout.SafePath(ProjectRoot, "GeurtsGameForgeCommandments/" + match.Groups["path"].Value));
            }
            catch { /* Foundation reports the validation failure. */ }
            return paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        private static string Fingerprint(IEnumerable<string> paths)
        {
            var result = new StringBuilder();
            var linkedParents = new List<string>();
            foreach (string path in paths)
            {
                if (linkedParents.Any(parent => path.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                {
                    result.Append("linked-parent;");
                    continue;
                }
                try
                {
                    FileAttributes attributes = File.GetAttributes(path);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        result.Append("link:").Append((int)attributes).Append(';');
                        linkedParents.Add(path);
                    }
                    else if ((attributes & FileAttributes.Directory) != 0) result.Append("directory:").Append((int)attributes).Append(';');
                    else
                    {
                        var file = new FileInfo(path);
                        result.Append(file.Length).Append(':').Append(file.LastWriteTimeUtc.Ticks).Append(':').Append((int)file.Attributes).Append(';');
                    }
                }
                catch (Exception error) { result.Append(error.GetType().Name).Append(';'); }
            }
            return result.ToString();
        }

        private sealed class Subscription : IDisposable
        {
            private Action _listener;
            internal Subscription(Action listener) { _listener = listener; }
            /// <summary>Releases this observer and stops verification when the final Forge window closes.</summary>
            public void Dispose()
            {
                if (_listener == null) return;
                _changed -= _listener; _listener = null;
                if (--ObserverCount == 0) StopWatching();
            }
        }
    }
}
