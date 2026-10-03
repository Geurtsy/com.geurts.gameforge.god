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
        public void RunStarted(ITestAdaptor testsToRun) => Write("Run started: " + testsToRun.FullName);
        public void RunFinished(ITestResultAdaptor result) => Write("Run finished: " + result.ResultState);
        public void TestStarted(ITestAdaptor test) => Write("Started: " + test.FullName);
        public void TestFinished(ITestResultAdaptor result) => Write(result.ResultState + ": " + result.FullName);
        private void Write(string message) => File.AppendAllText(_path, message + "\r\n");
    }
}
