// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

/// <summary>Optional isolated-fixture Editor callback; records test progress without Console or Diagnostics output.</summary>
[InitializeOnLoad]
public static class GodTestProgress
{
    private static readonly TestRunnerApi _api;
    static GodTestProgress()
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        if (!File.Exists(Path.Combine(root, "ComplianceValidation.marker"))) return;
        _api = ScriptableObject.CreateInstance<TestRunnerApi>();
        _api.RegisterCallbacks(new Progress(Path.Combine(root, "Evidence", "test-progress.txt")));
    }
    private sealed class Progress : ICallbacks
    {
        private readonly string _path;
        internal Progress(string path) { _path = path; }
        /// <summary>Records the root of the actual selected test tree.</summary>
        /// <param name="testsToRun">The selected test tree.</param>
        public void RunStarted(ITestAdaptor testsToRun) => Write("Run started: " + testsToRun.FullName);
        /// <summary>Records the complete run's real final result.</summary>
        /// <param name="result">The completed root result.</param>
        public void RunFinished(ITestResultAdaptor result) => Write("Run finished: " + result.ResultState);
        /// <summary>Records each started node so an unattended stall can be located.</summary>
        /// <param name="test">The node that is starting.</param>
        public void TestStarted(ITestAdaptor test) => Write("Started: " + test.FullName);
        /// <summary>Records each completed node and its actual result.</summary>
        /// <param name="result">The node's completed result.</param>
        public void TestFinished(ITestResultAdaptor result) => Write(result.ResultState + ": " + result.FullName);
        private void Write(string message) => File.AppendAllText(_path, message + "\r\n");
    }
}
