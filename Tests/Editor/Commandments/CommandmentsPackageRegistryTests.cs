// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace Geurts.GameForge.God.Editor.Commandments.Tests
{
    /// <summary>Exercises both explicitly selected inventories and malformed-data refusal in owned temporary packages.</summary>
    internal sealed class CommandmentsPackageRegistryTests
    {
        private string _root;
        private const string Manifest = "GeurtsTechniqueManifest.md";
        private const string Declaration = "<!-- GEURTS-REGISTRY: GeurtsTechniques/GeurtsDocumentationRegistry.json -->";
        /// <summary>Creates one complete historical companion archive without any consumer content.</summary>
        [SetUp] public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "Gfr_" + Guid.NewGuid().ToString("N"));
            DocumentationUpdateServiceTests.CandidateFixture.Write(_root, "# Guide\n## Topic\nRules", "route");
        }
        /// <summary>Removes only the owned package fixture.</summary>
        [TearDown] public void TearDown() => Directory.Delete(_root, true);
        /// <summary>Both formats preserve full archive membership, exact versions and selective metadata.</summary>
        [TestCase(false)] [TestCase(true)]
        public void CompleteArchiveRetainsMembershipAndSelectedMetadata(bool json)
        {
            if (json) ConvertToJson();
            byte[] before = File.ReadAllBytes(Path.Combine(_root, Manifest));
            Assert.That(DocumentationContractReader.LoadAndValidate(_root).PackageVersion, Is.EqualTo("0.11.0"));
            var index = Read();
            Assert.That(index.UsesJsonRegistry, Is.EqualTo(json));
            Assert.That(index.GetVersion("Guide.md"), Is.EqualTo("0.11.0"));
            string projection = index.GetSelectedMetadataJson(new[] { "Guide.md" });
            Assert.That(projection, Does.Contain("selected_document_records_only").And.Contain("Guide.md").And.Not.Contain("README.md"));
            if (json) Assert.That(projection, Does.Contain("whenRequired").And.Contain("When the topic is involved."));
            Assert.That(File.ReadAllBytes(Path.Combine(_root, Manifest)), Is.EqualTo(before));
            File.WriteAllText(Path.Combine(_root, "Unregistered.md"), "Must fail exact inventory.");
            Assert.Catch<Exception>(() => DocumentationContractReader.LoadAndValidate(_root));
        }
        /// <summary>New-format errors cannot silently select the historical table or conceal a malformed source.</summary>
        [TestCase("schema")] [TestCase("package")] [TestCase("duplicate")] [TestCase("case-collision")]
        [TestCase("escape")] [TestCase("windows-alias")] [TestCase("unknown-field")] [TestCase("duplicate-key")]
        [TestCase("null-array")] [TestCase("wrong-type")] [TestCase("protected")] [TestCase("reserved-id")]
        [TestCase("condition")] [TestCase("missing")] [TestCase("mixed")] [TestCase("unknown-declaration")]
        public void MalformedDeclaredRegistryFailsWithoutFallback(string fault)
        {
            string json = ConvertToJson();
            switch (fault)
            {
                case "schema": json = json.Replace("1.0.0", "2.0.0"); break;
                case "package": json = json.Replace("\"packageVersion\":\"0.11.0\"", "\"packageVersion\":\"0.12.0\""); break;
                case "duplicate": json = json.Replace("README.md", "Guide.md"); break;
                case "case-collision": json = json.Replace("README.md", "guide.md"); break;
                case "escape": json = json.Replace("README.md", "../README.md"); break;
                case "windows-alias": json = json.Replace("README.md", "CON.md"); break;
                case "unknown-field": json = json.Replace("\"schemaVersion\":", "\"unknown\":\"value\",\"schemaVersion\":"); break;
                case "duplicate-key": json = json.Replace("\"schemaVersion\":", "\"schema\\u0056ersion\":\"1.0.0\",\"schemaVersion\":"); break;
                case "null-array": json = json.Replace("\"files\":[", "\"files\":null,\"extra\":["); break;
                case "wrong-type": json = json.Replace("\"role\":\"Fixture.\"", "\"role\":true"); break;
                case "protected": json = json.Replace("\"document\":\"Guide.md\"", "\"document\":\"AI_READ_FIRST.md\""); break;
                case "reserved-id": json = json.Replace("\"id\":\"topic\"", "\"id\":\"core\""); break;
                case "condition": json = json.Replace("When the topic is involved.", ""); break;
                case "missing": File.Delete(Path.Combine(_root, CommandmentsPackageRegistry.RegistryPath)); Assert.Catch<Exception>(() => Read()); return;
                case "mixed": File.AppendAllText(Path.Combine(_root, Manifest), "\n<!-- GEURTS-PACKAGE-FILES:BEGIN -->"); break;
                case "unknown-declaration": File.WriteAllText(Path.Combine(_root, Manifest), File.ReadAllText(Path.Combine(_root, Manifest)).Replace("GeurtsDocumentationRegistry.json", "Other.json")); break;
            }
            File.WriteAllText(Path.Combine(_root, CommandmentsPackageRegistry.RegistryPath), json, new UTF8Encoding(false));
            Assert.Catch<Exception>(() => Read());
        }
        /// <summary>Builds the schema-1 representation of the same complete archive and a conditional guide section.</summary>
        private string ConvertToJson()
        {
            var legacy = Read();
            string[] paths = legacy.Paths.Concat(new[] { CommandmentsPackageRegistry.RegistryPath }).ToArray();
            string files = string.Join(",", paths.Select(path => "{\"path\":\"" + path + "\",\"version\":\"0.11.0\",\"role\":\"Fixture.\"}"));
            string json = "{\"schemaVersion\":\"1.0.0\",\"packageVersion\":\"0.11.0\",\"files\":[" + files + "],\"controlledSections\":[{\"document\":\"Guide.md\",\"id\":\"topic\",\"heading\":\"## Topic\",\"whenRequired\":\"When the topic is involved.\"}]}";
            File.WriteAllText(Path.Combine(_root, CommandmentsPackageRegistry.RegistryPath), json, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(_root, Manifest), "# Manifest\n**Version:** 0.11.0\n" + Declaration);
            return json;
        }
        /// <summary>Reads only files within the complete fixture already owned by this test.</summary>
        private CommandmentsPackageRegistry Read() => CommandmentsPackageRegistry.Parse(File.ReadAllText(Path.Combine(_root, Manifest)), path => File.ReadAllBytes(Path.Combine(_root, path)));
    }
}
