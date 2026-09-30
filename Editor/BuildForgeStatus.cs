// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        internal const int StepCount = 6;
        internal const int GameDesignStep = 4;
        internal const int GitAttributesStep = 5;
        private static readonly string[] _names = { ".gitignore", "Codex guide", "Project folders", "Bootstrap scenes", "Game Design Context", "FMOD .gitattributes" };
        private static Action _changed;
        private static bool _pending = true, _checked, _checking;
        private static string _waitingReason;
        private static string[] _watchedPaths = Array.Empty<string>();
        private static string _fingerprint;
        private static double _nextPoll;
        internal static Func<BuildForgeStepStatus[]> EvaluateForTests;
        internal static Func<string> WaitingReasonForTests;
        internal static string ProjectRootForTests;
        internal static int ObserverCount { get; private set; }
        internal static int EvaluationCount { get; private set; }
        internal static BuildForgeStepStatus[] Steps { get; private set; } = EmptySteps();
        internal static string ProjectRoot => ProjectRootForTests ?? Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        internal static string PrimaryGameDesignPath { get; private set; }
        private static string GuidePreference => "GeurtsGameForge.BuildForge.CodexTarget." + Hash128.Compute(ProjectRoot);
        internal static string GuideTarget => EditorPrefs.GetString(GuidePreference, Path.Combine(ProjectRoot, "AGENTS.md"));
        internal static string WaitingReason => _waitingReason;
        internal static bool IsCurrent => _checked && !_pending && _waitingReason == null;
        internal static bool IsComplete => IsCurrent && CompletedCount == StepCount;
        internal static int CompletedCount => Steps.Count(step => step.Complete);
        internal static int NextStep => Array.FindIndex(Steps, step => !step.Complete);
        internal static string ProgressText => _waitingReason != null ? "Setup verification paused" : !IsCurrent ? "Checking setup…" :
            IsComplete ? "✓ Setup complete — " + StepCount + " of " + StepCount + " steps verified" : CompletedCount + " of " + StepCount + " steps complete";

        internal static void SetGuideTarget(string target)
        {
            EditorPrefs.SetString(GuidePreference, target);
            RequestRefresh();
        }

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
            PrimaryGameDesignPath = null;
            _watchedPaths = Array.Empty<string>(); _fingerprint = null; _nextPoll = 0;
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
            EditorApplication.update -= Tick;
            EditorApplication.projectChanged -= RequestRefresh;
            EditorBuildSettings.sceneListChanged -= RequestRefresh;
            EditorSceneManager.sceneDirtied -= SceneChanged;
            EditorSceneManager.sceneSaved -= SceneChanged;
            EditorSceneManager.sceneClosed -= SceneChanged;
            EditorSceneManager.sceneOpened -= SceneOpened;
            Undo.undoRedoPerformed -= RequestRefresh;
            _checked = false; _pending = true; _waitingReason = null;
            PrimaryGameDesignPath = null;
            _watchedPaths = Array.Empty<string>(); _fingerprint = null;
        }

        private static void SceneOpened(Scene scene, OpenSceneMode mode) => SceneChanged(scene);
        private static void SceneChanged(Scene scene)
        {
            if (!_checking && !EditorSceneManager.IsPreviewScene(scene) &&
                (scene.path == BuildForgeSetup.BootScenePath || scene.path == BuildForgeSetup.DevelopmentScenePath)) RequestRefresh();
        }

        internal static void Tick()
        {
            if (ObserverCount == 0 || _checking) return;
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
            if (!DocumentationBridge.IsInstalled) return DocumentationBridge.MissingMessage;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Exit Play Mode to verify the saved forge setup.";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return "Waiting for Unity to finish compiling or importing. Setup will be checked automatically.";
            if (EditorUtility.scriptCompilationFailed) return "Fix Unity script errors before verifying the forge setup.";
            if (BuildPipeline.isBuildingPlayer) return "Waiting for the player build to finish.";
            if (BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy) return "Build Forge is working. Setup will be checked when it finishes.";
            if (PackageOperations.instance.Busy) return "Waiting for the current package operation to finish.";
            if (DocumentationBridge.IsSetupBlocked) return "Wait for Documentation Companion operations to finish and resolve any missing required tools, then setup will be checked automatically.";
            return null;
        }

        private delegate bool CheckStep(out string detail);
        private static BuildForgeStepStatus Check(int index, CheckStep check)
        {
            try { bool complete = check(out string detail); return new BuildForgeStepStatus(_names[index], complete, detail); }
            catch (Exception error) { return new BuildForgeStepStatus(_names[index], false, error.Message); }
        }

        private static BuildForgeStepStatus[] Evaluate() => new[]
        {
            Check(0, (out string detail) => BuildForgeFiles.GitIgnoreComplete(ProjectRoot, out detail)),
            Check(1, (out string detail) => BuildForgeFiles.CodexGuideComplete(ProjectRoot, GuideTarget, out detail)),
            Check(2, BuildForgeSetup.FoldersComplete), Check(3, BuildForgeSetup.ScenesComplete), EvaluateGameDesign(ProjectRoot),
            Check(GitAttributesStep, (out string detail) => BuildForgeGitAttributes.Complete(ProjectRoot, out detail))
        };

        internal static BuildForgeStepStatus EvaluateGameDesign(string root)
        {
            bool complete = BuildForgeGameDesign.TryGetPrimary(root, out string path, out string detail);
            PrimaryGameDesignPath = path;
            return new BuildForgeStepStatus(_names[GameDesignStep], complete, detail);
        }

        private static BuildForgeStepStatus[] EmptySteps() => _names.Select(name => new BuildForgeStepStatus(name, false, "Waiting for verification…")).ToArray();

        private static string[] WatchedPaths()
        {
            string documentation = Path.Combine(ProjectRoot, "GeurtsGameForgeDocumentation");
            var paths = new List<string> { Path.Combine(ProjectRoot, ".gitignore"), Path.Combine(ProjectRoot, ".gitattributes"), GuideTarget,
                Path.Combine(documentation, "AI_READ_FIRST.md"), Path.Combine(documentation, "GeurtsTechniqueManifest.md"),
                Path.Combine(documentation, "GeurtsTechniques/GeurtsAgentTechnique.md"),
                Path.Combine(documentation, "GeurtsTechniques/GeurtsGitIgnoreTechnique.md"),
                Path.Combine(ProjectRoot, BuildForgeGitAttributes.DocumentationPath),
                Path.Combine(ProjectRoot, ForgeProjectLayout.DefinitionPath),
                Path.Combine(ProjectRoot, BuildForgeSetup.BootScenePath), Path.Combine(ProjectRoot, BuildForgeSetup.DevelopmentScenePath),
                Path.Combine(ProjectRoot, "Docs"), Path.Combine(ProjectRoot, "Docs/GameDesign"),
                Path.Combine(ProjectRoot, BuildForgeGameDesign.ManifestPath) };
            // Observe the bounded selected path parent-first: visibility and link changes can invalidate
            // the source without changing its own metadata. Retain it while missing or unreadable.
            var designPaths = new List<string>();
            if (!string.IsNullOrEmpty(PrimaryGameDesignPath)) designPaths.Add(PrimaryGameDesignPath);
            try { designPaths.AddRange(BuildForgeGameDesign.GetDocumentPaths(ProjectRoot)); }
            catch { /* The document panel reports malformed routing; never scan as a fallback. */ }
            foreach (string designPath in designPaths.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string selected = ProjectRoot;
                foreach (string segment in designPath.Split('/'))
                {
                    selected = Path.Combine(selected, segment);
                    paths.Add(selected);
                }
            }
            try { paths.AddRange(ForgeProjectLayout.Read(ProjectRoot, false).Select(path => Path.Combine(ProjectRoot, path))); }
            catch { /* The normal folder validator already explains an invalid or missing definition. */ }
            return paths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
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
