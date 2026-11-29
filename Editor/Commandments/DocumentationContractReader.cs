// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Validates one inert archive's closed replacement contract, selected authority and complete registered file membership.</summary>
    internal static class DocumentationContractReader
    {

        /// <summary>Loads a validated Commandments contract and verifies its required documents and exact registered membership.</summary>
        /// <param name="candidateRoot">The documentation archive or installed managed directory.</param>
        /// <returns>The validated companion contract.</returns>
        internal static DocumentationCompanionContract LoadAndValidate(string candidateRoot)
        {
            DocumentationFileOperations.EnsureRegularTree(candidateRoot);

            string contractPath = DocumentationFileOperations.GetSafeFullPath(
                candidateRoot,
                DocumentationPackageConstants.ContractRelativePath);
            if (!File.Exists(contractPath))
            {
                throw new InvalidDataException(
                    "The documentation archive does not contain " +
                    DocumentationPackageConstants.ContractRelativePath + ".");
            }

            string contractJson;
            try
            {
                contractJson = File.ReadAllText(contractPath);
            }
            catch (Exception exception)
            {
                throw new InvalidDataException("The documentation companion contract could not be read.", exception);
            }

            ContractDto dto;
            try
            {
                DocumentationContractJsonShapeValidator.Validate(contractJson);
                dto = JsonUtility.FromJson<ContractDto>(contractJson);
            }
            catch (InvalidDataException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new InvalidDataException("The documentation companion contract is not valid JSON.", exception);
            }

            if (dto == null)
            {
                throw new InvalidDataException("The documentation companion contract is empty.");
            }

            ValidateContractShape(dto);

            IReadOnlyList<string> validationEntries = Array.AsReadOnly(dto.validationEntries);
            ManagedAiRoute[] routes = dto.routeMappings
                .Select(mapping => new ManagedAiRoute(mapping.template, mapping.target))
                .ToArray();

            DocumentationCompanionContract contract = new DocumentationCompanionContract(
                dto.schemaVersion,
                dto.packageVersion,
                dto.source.repository,
                dto.source.branch,
                dto.destination.projectRelativePath,
                validationEntries,
                Array.AsReadOnly(routes));

            HashSet<string> readableEntries = new HashSet<string>(
                contract.RequiredCandidateEntries,
                StringComparer.Ordinal);
            bool singleEntry = contract.SchemaVersion == DocumentationPackageConstants.RootGuideSchemaVersion || new Version(contract.PackageVersion) >= new Version(0, 68, 0);
            foreach (string entry in singleEntry ? new[] { CommandmentsPackageRegistry.EntryPath, "GeurtsTechniques/GeurtsAgentTechnique.md" } : DocumentationPackageConstants.RequiredRoutingEntries)
            {
                readableEntries.Add(entry);
            }

            readableEntries.Add(DocumentationPackageConstants.ContractRelativePath);
            foreach (ManagedAiRoute route in contract.ManagedAiRoutes)
            {
                readableEntries.Add(route.Source);
            }

            ValidateCandidateEntries(candidateRoot, readableEntries);
            ValidateManifestRegistry(candidateRoot, contract.PackageVersion);
            return contract;
        }

        /// <summary>Enforces the supported schema, approved source, destination, routes and consent fields.</summary>
        /// <param name="dto">The parsed contract before validation.</param>
        private static void ValidateContractShape(ContractDto dto)
        {
            bool rootGuide = dto.schemaVersion == DocumentationPackageConstants.RootGuideSchemaVersion;
            if (!rootGuide) RequireEqual(dto.schemaVersion, DocumentationPackageConstants.ExpectedSchemaVersion, "schemaVersion");
            if (string.IsNullOrWhiteSpace(dto.packageVersion) ||
                !Regex.IsMatch(dto.packageVersion, @"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$"))
            {
                throw new InvalidDataException("packageVersion must be a valid three-part semantic version.");
            }

            if (dto.source == null || dto.destination == null || dto.updateUi == null)
            {
                throw new InvalidDataException("The documentation companion contract is missing a required object.");
            }

            RequireEqual(dto.source.repository, DocumentationPackageConstants.RepositoryUrl, "source.repository");
            RequireEqual(dto.source.branch, DocumentationPackageConstants.RepositoryBranch, "source.branch");
            RequireEqual(dto.source.selection, "exact-resolved-head-commit-archive", "source.selection");
            RequireEqual(dto.destination.projectRelativePath, DocumentationPackageConstants.ManagedDocumentationDirectory, "destination.projectRelativePath");
            RequireEqual(dto.destination.replacement, "complete-directory", "destination.replacement");
            RequireEqual(dto.destination.access, "logically-read-only", "destination.access");

            RequireEqual(dto.updateUi.actionLabel, DocumentationPackageConstants.UpdateActionLabel, "updateUi.actionLabel");
            RequireEqual(dto.updateUi.confirmationDefault, "cancel", "updateUi.confirmationDefault");
            RequireEqual(dto.updateUi.cancelResult, "no-network-or-filesystem-change", "updateUi.cancelResult");

            ValidateValidationEntries(dto.validationEntries, "validationEntries");
            ValidateRouteMappings(dto.routeMappings, rootGuide);
            ValidateConfirmationTargets(dto.updateUi.confirmationTargets, rootGuide);
        }

        /// <summary>Checks the exact ordered list of approved guide and instruction mappings.</summary>
        /// <param name="actual">The mappings declared by the candidate.</param>
        /// <param name="rootGuide">Whether this schema includes the portable root guide.</param>
        private static void ValidateRouteMappings(RouteMappingDto[] actual, bool rootGuide)
        {
            int count = DocumentationPackageConstants.ExpectedManagedAiRoutes.Count + (rootGuide ? 1 : 0);
            if (actual == null || actual.Length != count)
            {
                throw new InvalidDataException("The documentation contract must declare exactly three managed AI routes.");
            }

            for (int index = 0; index < actual.Length; index++)
            {
                RouteMappingDto mapping = actual[index];
                ManagedAiRoute expected = index < DocumentationPackageConstants.ExpectedManagedAiRoutes.Count
                    ? DocumentationPackageConstants.ExpectedManagedAiRoutes[index] : DocumentationPackageConstants.RootGuideRoute;
                if (mapping == null)
                {
                    throw new InvalidDataException("The documentation contract contains an empty route mapping.");
                }

                RequireEqual(mapping.template, expected.Source, "routeMappings.template");
                RequireEqual(mapping.target, expected.Destination, "routeMappings.target");
                DocumentationFileOperations.ValidateRelativePath(mapping.template);
                ValidateProjectTarget(mapping.target);
            }
        }

        /// <summary>Checks that the confirmation identifies each authorized target and replacement effect in order.</summary>
        /// <param name="actual">The confirmation targets declared by the candidate.</param>
        /// <param name="rootGuide">Whether the compatible schema includes a managed root guide block.</param>
        private static void ValidateConfirmationTargets(ConfirmationTargetDto[] actual, bool rootGuide)
        {
            if (actual == null || actual.Length != (rootGuide ? 5 : 4))
            {
                throw new InvalidDataException("The documentation contract must display exactly four confirmation targets.");
            }

            RequireEqual(actual[0]?.path, DocumentationPackageConstants.ManagedDocumentationDirectory, "updateUi.confirmationTargets.path");
            RequireEqual(actual[0]?.effect, "replace-complete-directory", "updateUi.confirmationTargets.effect");

            for (int index = 0; index < DocumentationPackageConstants.ExpectedManagedAiRoutes.Count; index++)
            {
                ConfirmationTargetDto target = actual[index + 1];
                RequireEqual(target?.path, DocumentationPackageConstants.ExpectedManagedAiRoutes[index].Destination, "updateUi.confirmationTargets.path");
                RequireEqual(target?.effect, "replace-complete-file", "updateUi.confirmationTargets.effect");
            }
            if (rootGuide)
            {
                RequireEqual(actual[4]?.path, "AGENTS.md", "updateUi.confirmationTargets.path");
                RequireEqual(actual[4]?.effect, "replace-managed-block", "updateUi.confirmationTargets.effect");
            }
        }

        /// <summary>Rejects missing, duplicate or unsafe members in the required candidate entry list.</summary>
        /// <param name="actual">The listed candidate entries.</param>
        /// <param name="field">The field name to use in a validation failure.</param>
        private static void ValidateValidationEntries(string[] actual, string field)
        {
            if (actual == null || actual.Length == 0)
            {
                throw new InvalidDataException(field + " must contain at least one entry.");
            }

            HashSet<string> actualSet = new HashSet<string>(actual, StringComparer.Ordinal);
            if (actualSet.Count != actual.Length)
            {
                throw new InvalidDataException(field + " must contain unique entries.");
            }

            foreach (string item in actual)
            {
                DocumentationFileOperations.ValidateRelativePath(item);
            }
        }

        /// <summary>Opens each required contained candidate file to verify that it is readable.</summary>
        /// <param name="candidateRoot">The validated documentation root.</param>
        /// <param name="entries">The unique required archive-relative paths.</param>
        private static void ValidateCandidateEntries(string candidateRoot, IEnumerable<string> entries)
        {
            foreach (string entry in entries)
            {
                string path = DocumentationFileOperations.GetSafeFullPath(candidateRoot, entry);
                if (!File.Exists(path))
                {
                    throw new InvalidDataException("The documentation candidate is missing required file: " + entry);
                }

                using (FileStream stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (stream.Length < 0)
                    {
                        throw new InvalidDataException("A required documentation file could not be read: " + entry);
                    }
                }
            }
        }

        /// <summary>Checks the selected inventory against the companion version and every actual archive file before installation.</summary>
        private static void ValidateManifestRegistry(string candidateRoot, string contractPackageVersion)
        {
            string entryPath = File.Exists(DocumentationFileOperations.GetSafeFullPath(candidateRoot, CommandmentsPackageRegistry.EntryPath))
                ? CommandmentsPackageRegistry.EntryPath : "GeurtsTechniqueManifest.md";
            var registry = CommandmentsPackageRegistry.Parse(
                File.ReadAllText(DocumentationFileOperations.GetSafeFullPath(candidateRoot, entryPath)),
                path => File.ReadAllBytes(DocumentationFileOperations.GetSafeFullPath(candidateRoot, path)), entryPath);
            if (registry.PackageVersion != contractPackageVersion)
                throw new InvalidDataException("The contract packageVersion does not match the archive manifest.");
            var registered = new HashSet<string>(registry.Paths, StringComparer.Ordinal);
            foreach (string relativePath in registry.Paths)
                if (!File.Exists(DocumentationFileOperations.GetSafeFullPath(candidateRoot, relativePath)))
                    throw new InvalidDataException("The registry references a missing package file: " + relativePath);

            HashSet<string> candidateFiles = new HashSet<string>(
                Directory.EnumerateFiles(candidateRoot, "*", SearchOption.AllDirectories)
                    .Select(path => DocumentationFileOperations.GetRelativePath(candidateRoot, path)
                        .Replace('\\', '/')),
                StringComparer.Ordinal);
            if (!candidateFiles.SetEquals(registered))
            {
                throw new InvalidDataException(
                    "The documentation candidate does not exactly match its package-file registry.");
            }
        }

        /// <summary>Rejects unsafe destination syntax and prevents routing into project game-design documents.</summary>
        /// <param name="target">The proposed project-relative instruction target.</param>
        private static void ValidateProjectTarget(string target)
        {
            DocumentationFileOperations.ValidateRelativePath(target);
            string normalized = target.Replace('\\', '/');
            if (normalized.Equals("Docs/GameDesign", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("Docs/GameDesign/", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("The documentation contract cannot manage Docs/GameDesign.");
            }
        }

        /// <summary>Rejects an unsupported contract value using ordinal comparison and a field-specific error.</summary>
        /// <param name="actual">The value declared by the candidate.</param>
        /// <param name="expected">The supported value.</param>
        /// <param name="field">The field to identify on failure.</param>
        private static void RequireEqual(string actual, string expected, string field)
        {
            if (!string.Equals(actual, expected, StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "Unsupported documentation contract value for " + field + ". Expected '" +
                    expected + "'." + (field == "schemaVersion"
                        ? " Update the documentation companion package first, then retry the documentation update."
                        : string.Empty));
            }
        }

        /// <summary>Carries the parsed companion schema, source, destination, confirmation and route declarations.</summary>
        [Serializable]
        private sealed class ContractDto
        {
            public string schemaVersion = null;
            public string packageVersion = null;
            public SourceDto source = null;
            public DestinationDto destination = null;
            public string[] validationEntries = null;
            public UpdateUiDto updateUi = null;
            public RouteMappingDto[] routeMappings = null;
        }

        /// <summary>Carries the repository, branch and exact archive selection declared by Commandments.</summary>
        [Serializable]
        private sealed class SourceDto
        {
            public string repository = null;
            public string branch = null;
            public string selection = null;
        }

        /// <summary>Carries the managed directory, replacement mode and access boundary.</summary>
        [Serializable]
        private sealed class DestinationDto
        {
            public string projectRelativePath = null;
            public string replacement = null;
            public string access = null;
        }

        /// <summary>Carries the action label, default, cancellation outcome and targets shown during review.</summary>
        [Serializable]
        private sealed class UpdateUiDto
        {
            public string actionLabel = null;
            public string confirmationDefault = null;
            public string cancelResult = null;
            public ConfirmationTargetDto[] confirmationTargets = null;
        }

        /// <summary>Pairs one displayed target with its declared replacement effect.</summary>
        [Serializable]
        private sealed class ConfirmationTargetDto
        {
            public string path = null;
            public string effect = null;
        }

        /// <summary>Pairs one archive template with its approved project-relative destination.</summary>
        [Serializable]
        private sealed class RouteMappingDto
        {
            public string template = null;
            public string target = null;
        }
    }
}
