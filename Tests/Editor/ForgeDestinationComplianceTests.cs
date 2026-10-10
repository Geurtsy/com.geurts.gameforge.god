// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Checks destination boundaries using only a uniquely owned isolated Assets folder.</summary>
    public sealed class ForgeDestinationComplianceTests
    {
        private string _root;
        /// <summary>Creates this test's disposable folder through the same Unity asset identity boundary used by authoring.</summary>
        [SetUp] public void Setup()
        {
            _root = "Assets/ForgeDestinationFixture_" + Guid.NewGuid().ToString("N");
            Assert.That(AssetDatabase.CreateFolder("Assets", Path.GetFileName(_root)), Is.Not.Empty);
        }
        /// <summary>Deletes only the uniquely owned fixture asset tree.</summary>
        [TearDown] public void Cleanup() { if (_root != null) AssetDatabase.DeleteAsset(_root); }
        /// <summary>Accepts ordinary missing parent folders while rejecting occupied files, casing mismatches and orphan metadata.</summary>
        [Test] public void DestinationAdmissionRequiresARealUnoccupiedOwnershipChain()
        {
            Assert.That(ForgeAssetDestination.InspectNew(_root + "/New/Value.asset", true), Is.Null);
            Assert.That(ForgeAssetDestination.InspectNew(_root + "/New/Value.asset", false), Is.Not.Null);
            AssetDatabase.CreateFolder(_root, "ExactCase");
            Assert.That(ForgeAssetDestination.InspectNew(_root + "/exactcase/Value.asset", true), Does.Contain("casing"));
            File.WriteAllText(_root + "/ParentFile", "retained");
            Assert.That(ForgeAssetDestination.InspectNew(_root + "/ParentFile/Value.asset", true), Does.Contain("file"));
            File.WriteAllText(_root + "/Orphan.meta", "retained");
            Assert.That(ForgeAssetDestination.InspectNew(_root + "/Orphan/Value.asset", true), Does.Contain("metadata"));
            Assert.That(File.ReadAllText(_root + "/ParentFile"), Is.EqualTo("retained"));
            Assert.That(File.ReadAllText(_root + "/Orphan.meta"), Is.EqualTo("retained"));
        }
        /// <summary>Rejects traversal, reserved names and the metadata-only Windows length boundary before creating anything.</summary>
        [Test] public void DestinationIncludesMetadataAndWindowsSegmentRules()
        {
            foreach (string segment in new[] { "../Outside", "CON", "Folder.", "Folder " })
                Assert.That(ForgeAssetDestination.InspectNew(_root + "/" + segment + "/Value.asset", true), Is.Not.Null, segment);
            string ordinary = _root + "/";
            int extra = 257 - Path.GetFullPath(ordinary + ".asset").Length;
            string path = ordinary + new string('x', extra) + ".asset";
            Assert.That(Path.GetFullPath(path).Length, Is.EqualTo(257));
            Assert.That(ForgeAssetDestination.InspectNew(path, true), Does.Contain("metadata"));
            Assert.That(File.Exists(path), Is.False);
        }
    }
}
