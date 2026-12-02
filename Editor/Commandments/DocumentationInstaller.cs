// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Applies an already confirmed documentation candidate to the managed targets and verifies their replacement.</summary>
    internal sealed class DocumentationInstaller
    {
        private readonly string _projectRoot;
        private readonly IProjectInstallCommitStore _installCommitStore;

        /// <summary>Binds the installer and comparison store to one Unity project.</summary>
        /// <param name="projectRoot">Canonical Unity project root.</param>
        /// <param name="installCommitStore">Optional project-specific comparison storage.</param>
        internal DocumentationInstaller(
            string projectRoot,
            IProjectInstallCommitStore installCommitStore = null)
        {
            if (projectRoot == null)
            {
                throw new ArgumentNullException(nameof(projectRoot));
            }

            this._projectRoot = Path.GetFullPath(projectRoot);
            if (!Directory.Exists(this._projectRoot))
            {
                throw new DirectoryNotFoundException("The Unity project root does not exist: " + this._projectRoot);
            }

            this._installCommitStore = installCommitStore ?? new ProjectInstallCommitStore(this._projectRoot);
        }

        /// <summary>Preflights all owned targets, verifies installation and records the comparison commit after full success.</summary>
        /// <param name="prepared">The validated exact-commit archive to materialize.</param>
        /// <returns>The verification result and any separate comparison-store warning.</returns>
        internal DocumentationApplyResult Apply(PreparedDocumentationUpdate prepared)
        {
            if (prepared == null)
            {
                throw new ArgumentNullException(nameof(prepared));
            }

            DocumentationCompanionContract currentContract = DocumentationContractReader.LoadAndValidate(
                prepared.Download.CandidateRoot);
            ValidatePreparedContract(prepared.Contract, currentContract);
            PreflightTargets(currentContract);
            // Review and validate user-owned root instructions before replacing any managed content.
            ProjectRootAgentRoute rootGuide = currentContract.SchemaVersion == DocumentationPackageConstants.RootGuideSchemaVersion
                ? ProjectRootAgentRoute.Prepare(_projectRoot, prepared.Download.CandidateRoot) : null;

            string documentationTarget = DocumentationFileOperations.GetSafeFullPath(
                _projectRoot,
                currentContract.ManagedDocumentationDestination);
            if (Directory.Exists(documentationTarget))
            {
                DocumentationFileOperations.EnsureRegularTree(documentationTarget);
                DocumentationFileOperations.DeleteDirectory(documentationTarget);
            }

            DocumentationFileOperations.CopyDirectory(
                prepared.Download.CandidateRoot,
                documentationTarget);

            foreach (ManagedAiRoute route in currentContract.ManagedAiRoutes)
            {
                if (route.Destination == "AGENTS.md") continue;
                string source = DocumentationFileOperations.GetSafeFullPath(documentationTarget, route.Source);
                string destination = DocumentationFileOperations.GetSafeFullPath(_projectRoot, route.Destination);
                string parent = Path.GetDirectoryName(destination);
                if (!string.IsNullOrEmpty(parent))
                {
                    Directory.CreateDirectory(parent);
                }

                DocumentationFileOperations.ClearReadOnlyFile(destination);
                File.Delete(destination);
                File.Copy(source, destination, false);
            }

            rootGuide?.Apply();
            VerifyInstalledTargets(documentationTarget, currentContract);
            rootGuide?.Verify();
            try
            {
                _installCommitStore.Write(prepared.Commit);
                return new DocumentationApplyResult(true, null);
            }
            catch (Exception exception)
            {
                return new DocumentationApplyResult(
                    false,
                    "All managed targets updated successfully, but the per-project commit signal could not be saved: " +
                    exception.Message + " A later Unity open may offer the same update again.");
            }
        }

        /// <summary>Reads the last fully successful content commit from the project-specific comparison store.</summary>
        /// <returns>The commit or no prior comparison value.</returns>
        internal string ReadLastSuccessfulCommit()
        {
            return _installCommitStore.Read();
        }

        /// <summary>Rejects unsafe managed folder and route paths before the first project mutation.</summary>
        /// <param name="contract">The validated target and route declarations.</param>
        private void PreflightTargets(DocumentationCompanionContract contract)
        {
            DocumentationFileOperations.EnsureManagedTargetIsRegular(
                _projectRoot,
                contract.ManagedDocumentationDestination,
                true);

            foreach (ManagedAiRoute route in contract.ManagedAiRoutes)
            {
                DocumentationFileOperations.EnsureManagedTargetIsRegular(
                    _projectRoot,
                    route.Destination,
                    false);
            }
        }

        /// <summary>Checks the installed contract identity and then compares each fully managed route with its source template.</summary>
        /// <param name="documentationTarget">The materialized documentation directory.</param>
        /// <param name="expectedContract">The verified contract retained from the candidate.</param>
        private void VerifyInstalledTargets(
            string documentationTarget,
            DocumentationCompanionContract expectedContract)
        {
            DocumentationCompanionContract installedContract = DocumentationContractReader.LoadAndValidate(
                documentationTarget);
            ValidatePreparedContract(expectedContract, installedContract);

            foreach (ManagedAiRoute route in installedContract.ManagedAiRoutes)
            {
                if (route.Destination == "AGENTS.md") continue;
                string source = DocumentationFileOperations.GetSafeFullPath(documentationTarget, route.Source);
                string destination = DocumentationFileOperations.GetSafeFullPath(_projectRoot, route.Destination);
                if (!DocumentationFileOperations.FilesEqual(source, destination))
                {
                    throw new IOException("A managed AI route did not verify after replacement: " + route.Destination);
                }
            }
        }

        /// <summary>Rejects changes to the prepared content identity, destination or ordered route list.</summary>
        /// <param name="expected">The contract read and reviewed during preparation.</param>
        /// <param name="actual">The contract reloaded for the mutation or verification boundary.</param>
        private static void ValidatePreparedContract(
            DocumentationCompanionContract expected,
            DocumentationCompanionContract actual)
        {
            if (!string.Equals(expected.SchemaVersion, actual.SchemaVersion, StringComparison.Ordinal) ||
                !string.Equals(expected.PackageVersion, actual.PackageVersion, StringComparison.Ordinal) ||
                !string.Equals(expected.Repository, actual.Repository, StringComparison.Ordinal) ||
                !string.Equals(expected.Branch, actual.Branch, StringComparison.Ordinal) ||
                !string.Equals(
                    expected.ManagedDocumentationDestination,
                    actual.ManagedDocumentationDestination,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException("The prepared documentation contract changed before installation.");
            }

            if (expected.ManagedAiRoutes.Count != actual.ManagedAiRoutes.Count)
            {
                throw new InvalidDataException("The prepared AI route list changed before installation.");
            }

            for (int index = 0; index < expected.ManagedAiRoutes.Count; index++)
            {
                if (!expected.ManagedAiRoutes[index].Equals(actual.ManagedAiRoutes[index]))
                {
                    throw new InvalidDataException("The prepared AI route list changed before installation.");
                }
            }
        }

    }

    /// <summary>Creates a portable root route from the candidate's exact template while preserving every unowned byte.</summary>
    internal sealed class ProjectRootAgentRoute
    {
        private const string EndMarker = "<!-- GEURTS-CODEX-ROOT:END -->";
        private const int MaximumBytes = 4 * 1024 * 1024;
        private static readonly UTF8Encoding _encoding = new UTF8Encoding(false, true);
        private readonly string _projectRoot;
        private readonly string _target;
        private readonly byte[] _expected;
        private readonly byte[] _replacement;

        /// <summary>Retains the exact source and reviewed target state until the bounded installation finishes.</summary>
        private ProjectRootAgentRoute(string projectRoot, byte[] expected, byte[] replacement)
        {
            _projectRoot = projectRoot;
            _target = DocumentationFileOperations.GetSafeFullPath(projectRoot, "AGENTS.md");
            _expected = expected;
            _replacement = replacement;
        }

        /// <summary>Rejects unsafe or conflicting root guides and renders only the registered candidate's portable template.</summary>
        internal static ProjectRootAgentRoute Prepare(string projectRoot, string candidateRoot)
        {
            DocumentationFileOperations.EnsureManagedTargetIsRegular(projectRoot, "AGENTS.md", false);
            string target = DocumentationFileOperations.GetSafeFullPath(projectRoot, "AGENTS.md");
            byte[] expected = Read(target);
            string text = expected == null ? "" : _encoding.GetString(expected);
            string technique = _encoding.GetString(File.ReadAllBytes(DocumentationFileOperations.GetSafeFullPath(
                candidateRoot, DocumentationPackageConstants.RootGuideRoute.Source))).Replace("\r\n", "\n");
            string template = Template(technique, "GEURTS-CODEX-ROOT-TEMPLATE", "1.2.0");
            if (Regex.Matches(template, Regex.Escape("./GeurtsGameForgeCommandments/AGENTS.md")).Count != 1 || template.Contains("{{"))
                throw new InvalidDataException("The root guide must route directly to ./GeurtsGameForgeCommandments/AGENTS.md.");
            string newline = text.Contains("\r\n") || !text.Contains("\n") ? "\r\n" : "\n";
            string block = ("<!-- GEURTS-CODEX-ROOT:BEGIN version=\"1.2.0\" -->\n" + template.TrimEnd('\n') + "\n" + EndMarker).Replace("\n", newline);
            int starts = Regex.Matches(text, "GEURTS-CODEX-ROOT:BEGIN").Count;
            int ends = Regex.Matches(text, "GEURTS-CODEX-ROOT:END").Count;
            string result;
            if (starts == 0 && ends == 0)
            {
                RejectUnmanagedRoute(text);
                string separator = text.Length == 0 || text == "\uFEFF" ? "" : text.EndsWith(newline, StringComparison.Ordinal) ? newline : newline + newline;
                result = text + separator + block + newline;
            }
            else
            {
                if (starts != 1 || ends != 1) throw new InvalidDataException("Duplicate or incomplete root guide markers; project instructions were preserved.");
                var match = Regex.Match(text, @"(?m)(?<![^\n\uFEFF])<!-- GEURTS-CODEX-ROOT:BEGIN version=""(?<version>1\.[012]\.0)"" -->\r?\n(?<body>[\s\S]*?)^" + Regex.Escape(EndMarker) + @"(?=\r?$)");
                if (!match.Success) throw new InvalidDataException("Unsupported root guide markers; project instructions were preserved.");
                string version = match.Groups["version"].Value;
                string prior = version == "1.2.0" ? template : Template(technique,
                    version == "1.1.0" ? "GEURTS-CODEX-LEGACY-SINGLE-ROOT-TEMPLATE" : "GEURTS-CODEX-LEGACY-ROOT-TEMPLATE", version);
                if (match.Groups["body"].Value.Replace("\r\n", "\n").TrimEnd('\n') != prior.TrimEnd('\n'))
                    throw new InvalidDataException("The managed root guide was modified; reconcile it manually before updating Commandments.");
                RejectUnmanagedRoute(text.Substring(0, match.Index) + text.Substring(match.Index + match.Length));
                result = text.Substring(0, match.Index) + block + text.Substring(match.Index + match.Length);
            }
            byte[] replacement = _encoding.GetBytes(result);
            if (replacement.Length > MaximumBytes) throw new IOException("The merged root guide exceeds 4 MiB; existing instructions were preserved.");
            return new ProjectRootAgentRoute(projectRoot, expected, replacement);
        }

        /// <summary>Extracts one exact marked template without executing or interpreting candidate code.</summary>
        private static string Template(string technique, string marker, string version)
        {
            string start = "<!-- " + marker + ":BEGIN version=\"" + version + "\" -->";
            var matches = Regex.Matches(technique, @"(?m)^" + Regex.Escape(start) + "\n```markdown\n(?<body>[\\s\\S]*?)^```\n" + Regex.Escape("<!-- " + marker + ":END -->") + "$");
            if (matches.Count != 1) throw new InvalidDataException("The candidate lacks one supported root guide template: " + marker + ".");
            return matches[0].Groups["body"].Value;
        }

        /// <summary>Preserves ambiguous user-authored routes rather than silently selecting a competing authority.</summary>
        private static void RejectUnmanagedRoute(string text)
        {
            string normalized = text.Replace('\\', '/');
            if (new[] { "AGENTS.md", "AI_READ_FIRST.md", "GeurtsTechniqueManifest.md" }.Any(entry => normalized.Contains("GeurtsGameForgeCommandments/" + entry)))
                throw new InvalidDataException("An unmanaged Commandments route exists in root AGENTS.md; reconcile it manually before installation.");
        }

        /// <summary>Reads bounded strict UTF-8 bytes, retaining an existing BOM and newline policy.</summary>
        private static byte[] Read(string target)
        {
            if (!File.Exists(target)) return null;
            if (new FileInfo(target).Length > MaximumBytes) throw new IOException("The project root guide exceeds 4 MiB; existing instructions were preserved.");
            return File.ReadAllBytes(target);
        }

        /// <summary>Revalidates the reviewed guide and atomically updates only its directory entry without a backup.</summary>
        internal void Apply()
        {
            Recheck();
            if (_expected != null && _expected.SequenceEqual(_replacement)) return;
            string temporary = Path.Combine(_projectRoot, ".ggf-root-guide-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { stream.Write(_replacement, 0, _replacement.Length); stream.Flush(true); }
                Recheck();
                if (_expected == null) File.Move(temporary, _target); else File.Replace(temporary, _target, null);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        /// <summary>Fails on a linked path or concurrent root-guide edit instead of overwriting newer user instructions.</summary>
        private void Recheck()
        {
            DocumentationFileOperations.EnsureManagedTargetIsRegular(_projectRoot, "AGENTS.md", false);
            byte[] actual = Read(_target);
            if (_expected == null ? actual != null : actual == null || !_expected.SequenceEqual(actual))
                throw new IOException("Root AGENTS.md changed during installation; its newer instructions were preserved.");
        }

        /// <summary>Requires the root route and preserved instructions to match the rendered result before reporting success.</summary>
        internal void Verify()
        {
            DocumentationFileOperations.EnsureManagedTargetIsRegular(_projectRoot, "AGENTS.md", false);
            byte[] actual = Read(_target);
            if (actual == null || !_replacement.SequenceEqual(actual)) throw new IOException("The installed root AGENTS.md did not verify.");
        }
    }
}
