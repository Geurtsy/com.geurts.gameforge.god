// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.IO;

namespace Geurts.GameForge.God.Editor.Commandments
{
    internal sealed class DocumentationInstaller
    {
        private readonly string _projectRoot;
        private readonly IProjectInstallCommitStore _installCommitStore;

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

            VerifyInstalledTargets(documentationTarget, currentContract);
            try
            {
                _installCommitStore.Write(prepared.Commit);
                return new DocumentationApplyResult(true, null);
            }
            catch (Exception exception)
            {
                return new DocumentationApplyResult(
                    false,
                    "The four managed targets updated successfully, but the per-project commit signal could not be saved: " +
                    exception.Message + " A later Unity open may offer the same update again.");
            }
        }

        internal string ReadLastSuccessfulCommit()
        {
            return _installCommitStore.Read();
        }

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

        private void VerifyInstalledTargets(
            string documentationTarget,
            DocumentationCompanionContract expectedContract)
        {
            DocumentationCompanionContract installedContract = DocumentationContractReader.LoadAndValidate(
                documentationTarget);
            ValidatePreparedContract(expectedContract, installedContract);

            foreach (ManagedAiRoute route in installedContract.ManagedAiRoutes)
            {
                string source = DocumentationFileOperations.GetSafeFullPath(documentationTarget, route.Source);
                string destination = DocumentationFileOperations.GetSafeFullPath(_projectRoot, route.Destination);
                if (!DocumentationFileOperations.FilesEqual(source, destination))
                {
                    throw new IOException("A managed AI route did not verify after replacement: " + route.Destination);
                }
            }
        }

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
}
