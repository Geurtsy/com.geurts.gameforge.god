// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Copy into an isolated fixture's Assets; verifies actual Windows-player bootstrap ownership without desktop interaction.</summary>
public sealed class GodBootstrapProbe : MonoBehaviour
{
    private readonly List<string> _checks = new List<string>();
    [Serializable] private sealed class Report
    {
        public bool passed;
        public string unity, godVersion, failure;
        public string[] checks;
    }

    private IEnumerator Start()
    {
        if (Application.isEditor) yield break;
        IEnumerator probe = Verify();
        while (true)
        {
            bool more;
            try { more = probe.MoveNext(); }
            catch (Exception error) { Finish(false, error.ToString()); yield break; }
            if (!more) { Finish(true, null); yield break; }
            yield return probe.Current;
        }
    }

    private IEnumerator Verify()
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 30;
        while (SceneManager.GetActiveScene().path != ForgeBootstrap.DefaultScenePath && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
        Require(SceneManager.GetActiveScene().path == ForgeBootstrap.DefaultScenePath, "Initial content became active additively");
        Scene boot = ForgeBootstrap.RequireOwnershipScene();
        Require(boot.name == "SCN_BigBang" && boot.isLoaded, "Ordinary bootstrap remains loaded");
        Require(BrickHost.Current?.Find(BrickHost.GodId)?.Status == BRICK_STATUS.RUNNING, "One God registry starts after the initial scene");
        Require(Object.FindObjectsByType<ForgeBootstrap>().Length == 1, "Exactly one authored bootstrap owner");
        Require(boot.GetRootGameObjects().All(root => root.GetComponentInChildren<ForgeEventSystemLifetime>(true) == null), "Minimal bootstrap adds no console EventSystem marker");
        GameObject host = ForgeBootstrap.CreateRuntimeHost("CTRL_GameForge_OwnershipProbe");
        Require(host.scene == boot, "Service creation ignores active content ownership");
        Scene transient = SceneManager.CreateScene("SCN_Compliance_Transient");
        SceneManager.SetActiveScene(transient);
        var local = new GameObject("DBG_Compliance_SceneLocal");
        SceneManager.MoveGameObjectToScene(local, transient);
        SceneManager.SetActiveScene(SceneManager.GetSceneByPath(ForgeBootstrap.DefaultScenePath));
        yield return SceneManager.UnloadSceneAsync(transient);
        Require(!local, "Scene-local objects are reclaimed on content unload");
        Require(host && host.scene == boot, "Content unload retains service ownership");
        Object.Destroy(host);
        yield return null;
        Require(!host, "Creating owner can release its service root");
        ForgeBootstrap bootstrap = Object.FindAnyObjectByType<ForgeBootstrap>(); bootstrap.enabled = false;
        int before = Object.FindObjectsByType<Transform>().Length;
        bool rejected = false;
        try { ForgeBootstrap.CreateRuntimeHost("CTRL_GameForge_RejectedProbe"); }
        catch (InvalidOperationException) { rejected = true; }
        bootstrap.enabled = true;
        Require(rejected && Object.FindObjectsByType<Transform>().Length == before, "Missing enabled bootstrap rejects creation without orphan objects");
    }

    private void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _checks.Add(message);
    }
    private void Finish(bool passed, string failure)
    {
        string[] args = Environment.GetCommandLineArgs();
        string destination = null;
        for (int index = 0; index < args.Length - 1; index++) if (args[index] == "-forgeEvidence") destination = args[index + 1];
        if (destination == null) throw new InvalidOperationException("The isolated player probe requires an explicit -forgeEvidence output path.");
        var report = new Report { passed = passed, unity = Application.unityVersion, godVersion = BrickHost.Current?.Find(BrickHost.GodId)?.Brick.Version, failure = failure, checks = _checks.ToArray() };
        File.WriteAllText(destination, JsonUtility.ToJson(report, true));
        Application.Quit(passed ? 0 : 1);
    }
}
