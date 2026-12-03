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

        /// <summary>Reports a registered file when its exact spelling is absent from the archive inventory.</summary>
        /// <param name="rename">Whether the file remains under a different capitalization.</param>
        [TestCase(false)] [TestCase(true)]
        public void RegisteredFileRequiresAnExactInventoryMatch(bool rename)
        {
            ConvertToJson();
            string path = Path.Combine(_root, "README.md");
            if (rename)
            {
                string intermediate = Path.Combine(_root, "Renamed.md");
                File.Move(path, intermediate);
                File.Move(intermediate, Path.Combine(_root, "readme.md"));
            }
            else
            {
                File.Delete(path);
            }

            var error = Assert.Throws<InvalidDataException>(() => DocumentationContractReader.LoadAndValidate(_root));
            Assert.That(error.Message, Does.Contain("missing package file: README.md"));
        }

        /// <summary>A subsequent archive read enforces the file size bound using current filesystem metadata.</summary>
        [Test]
        public void SubsequentArchiveReadRejectsAnOversizedRegisteredFile()
        {
            Assert.DoesNotThrow(() => DocumentationContractReader.LoadAndValidate(_root));
            using (var file = File.OpenWrite(Path.Combine(_root, "README.md")))
                file.SetLength(4L * 1024 * 1024 + 1);

            var error = Assert.Throws<InvalidDataException>(() => DocumentationContractReader.LoadAndValidate(_root));
            Assert.That(error.Message, Does.Contain("per-file or complete-content size bound"));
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

        /// <summary>Accepts escaped keys, escaped values and a different order for the same closed property set.</summary>
        [Test]
        public void ShapeValidationAcceptsEscapesAndReorderedFields()
        {
            const string json = "{\"controlledSections\":[],\"files\":[{\"ro\\u006ce\":\"quote\\\" slash\\/ backslash\\\\ line\\n tab\\t \\u2603\"," +
                "\"p\\u0061t\\u0068\":\"Guide.md\",\"version\":\"0.11.0\"}],\"packageVersion\":\"0.11.0\",\"schema\\u0056ersion\":\"1.0.0\"}";
            Assert.DoesNotThrow(() => DocumentationContractJsonShapeValidator.ValidateRegistry(json));
        }

        /// <summary>Rejects malformed string escapes even when the validator only needs the string's shape.</summary>
        /// <param name="value">An invalid encoded JSON string value.</param>
        /// <param name="message">The strict syntax diagnostic to preserve.</param>
        [TestCase("\"bad\\q\"", "unsupported escape")]
        [TestCase("\"bad\\u0g00\"", "non-hexadecimal")]
        [TestCase("\"bad\nline\"", "invalid control")]
        public void ShapeValidationRejectsMalformedStringValues(string value, string message)
        {
            string json = "{\"schemaVersion\":\"1.0.0\",\"packageVersion\":\"0.11.0\",\"controlledSections\":[]," +
                "\"files\":[{\"path\":\"Guide.md\",\"version\":\"0.11.0\",\"role\":" + value + "}]}";
            var error = Assert.Throws<InvalidDataException>(() => DocumentationContractJsonShapeValidator.ValidateRegistry(json));
            Assert.That(error.Message, Does.Contain(message));
        }

        /// <summary>Rejects nested alias keys after decoding both escaped and unescaped spellings.</summary>
        [Test]
        public void ShapeValidationRejectsEscapedNestedDuplicateKey()
        {
            const string json = "{\"schemaVersion\":\"1.0.0\",\"packageVersion\":\"0.11.0\",\"controlledSections\":[]," +
                "\"files\":[{\"path\":\"Guide.md\",\"version\":\"0.11.0\",\"role\":\"one\",\"r\\u006fle\":\"two\"}]}";
            var error = Assert.Throws<InvalidDataException>(() => DocumentationContractJsonShapeValidator.ValidateRegistry(json));
            Assert.That(error.Message, Does.Contain("Duplicate contract field: role."));
        }

        /// <summary>Single-entry archives use AGENTS metadata, preserve exact route bytes and never replace the root guide.</summary>
        [Test]
        public void SingleEntryArchiveInstallsUsingAuthorityRatherThanLegacyRedirectMetadata()
        {
            ConvertToSingleEntry();
            var contract = DocumentationContractReader.LoadAndValidate(_root);
            string project = Path.Combine(_root, "..", "Gfp_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(project);
            try
            {
                File.WriteAllText(Path.Combine(project, "AGENTS.md"), "User-owned project instructions");
                new DocumentationInstaller(project).Apply(new PreparedDocumentationUpdate(new string('a', 40), new DocumentationDownload(_root, _root), contract));
                var registry = CommandmentsPackageRegistry.Read(project);
                Assert.That(registry.EntryRelativePath, Is.EqualTo("AGENTS.md"));
                Assert.That(registry.SourcePaths, Is.EquivalentTo(new[] { "AGENTS.md", CommandmentsPackageRegistry.RegistryPath }));
                Assert.That(registry.PackageVersion, Is.EqualTo("0.68.0"));
                Assert.That(File.ReadAllText(Path.Combine(project, "AGENTS.md")), Is.EqualTo("User-owned project instructions"));
                foreach (var route in contract.ManagedAiRoutes)
                    Assert.That(File.ReadAllBytes(Path.Combine(project, route.Destination)), Is.EqualTo(File.ReadAllBytes(Path.Combine(_root, route.Source))));
            }
            finally { new ProjectInstallCommitStore(project).ClearForTests(); Directory.Delete(project, true); }
        }

        /// <summary>Invalid or missing new authority and partial-entry selection cannot use an intact old redirect to pass.</summary>
        [TestCase("malformed")] [TestCase("missing")] [TestCase("partial")]
        public void InvalidSingleAuthorityNeverFallsBack(string fault)
        {
            ConvertToSingleEntry();
            string entry = Path.Combine(_root, "AGENTS.md");
            if (fault == "missing") File.Delete(entry);
            else if (fault == "malformed") File.WriteAllText(entry, "Malformed new authority");
            else
            {
                string registry = Path.Combine(_root, CommandmentsPackageRegistry.RegistryPath);
                File.WriteAllText(registry, File.ReadAllText(registry).Replace("\"document\":\"Guide.md\"", "\"document\":\"AGENTS.md\""));
            }
            Assert.Catch<Exception>(() => DocumentationContractReader.LoadAndValidate(_root));
        }

        /// <summary>Builds a complete new contract with intentionally non-normative legacy metadata to prove source selection.</summary>
        private void ConvertToSingleEntry()
        {
            string json = ConvertToJson().Replace("0.11.0", "0.68.0").Replace("\"files\":[", "\"files\":[{\"path\":\"AGENTS.md\",\"version\":\"0.68.0\",\"role\":\"Sole startup authority.\"},");
            File.WriteAllText(Path.Combine(_root, CommandmentsPackageRegistry.RegistryPath), json);
            File.WriteAllText(Path.Combine(_root, "AGENTS.md"), "# Authority\n**Version:** 0.68.0\n" + Declaration);
            File.WriteAllText(Path.Combine(_root, Manifest), "Compatibility redirect: read AGENTS.md.\n**Version:** 0.1.0\n" + Declaration);
            string contract = Path.Combine(_root, DocumentationPackageConstants.ContractRelativePath);
            File.WriteAllText(contract, File.ReadAllText(contract).Replace("0.11.0", "0.68.0").Replace("\"validationEntries\": [", "\"validationEntries\": [\n\"AGENTS.md\","));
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
