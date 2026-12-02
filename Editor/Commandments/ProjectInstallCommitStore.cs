using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;

namespace Geurts.GameForge.God.Editor.Commandments
{
    internal interface IProjectInstallCommitStore
    {
        /// <summary>Reads the project-specific comparison commit without inspecting the managed files.</summary>
        /// <returns>The last successful commit or no recorded value.</returns>
        string Read();
        /// <summary>Persists only the commit that finished and verified every managed write.</summary>
        /// <param name="commit">The exact successfully installed revision.</param>
        void Write(string commit);
    }

    /// <summary>Stores the comparison-only commit in Editor preferences keyed by the normalized Unity project root.</summary>
    internal sealed class ProjectInstallCommitStore : IProjectInstallCommitStore
    {
        private readonly string _key;

        /// <summary>Derives the established preference key from the project path without reading content.</summary>
        /// <param name="projectRoot">The selected Unity project root.</param>
        internal ProjectInstallCommitStore(string projectRoot)
        {
            if (projectRoot == null)
            {
                throw new ArgumentNullException(nameof(projectRoot));
            }

            string normalizedRoot = Path.GetFullPath(projectRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (Path.DirectorySeparatorChar == '\\')
            {
                normalizedRoot = normalizedRoot.ToUpperInvariant();
            }

            _key = DocumentationPackageConstants.LegacyPreferenceIdentity + ".commandments.last-successful-commit." +
                  ComputeSha256(normalizedRoot);
        }

        /// <summary>Returns a valid normalized comparison commit from Editor preferences.</summary>
        /// <returns>The lowercase commit or null for absent or malformed state.</returns>
        public string Read()
        {
            string value = EditorPrefs.GetString(_key, string.Empty);
            return IsCommit(value) ? value.ToLowerInvariant() : null;
        }

        /// <summary>Persists the comparison commit and verifies its readback.</summary>
        /// <param name="commit">The exact identity of the fully verified content update.</param>
        public void Write(string commit)
        {
            if (!IsCommit(commit))
            {
                throw new InvalidDataException("The last-successful commit identity is invalid.");
            }

            string normalizedCommit = commit.ToLowerInvariant();
            EditorPrefs.SetString(_key, normalizedCommit);
            string persisted = EditorPrefs.GetString(_key, string.Empty);
            if (!string.Equals(persisted, normalizedCommit, StringComparison.Ordinal))
            {
                throw new IOException("The per-project commit signal did not persist.");
            }
        }

        /// <summary>Removes the comparison key owned by the isolated fixture.</summary>
        internal void ClearForTests()
        {
            EditorPrefs.DeleteKey(_key);
        }

        /// <summary>Hashes the normalized root used to namespace the per-project preference.</summary>
        /// <param name="value">The normalized project root.</param>
        /// <returns>The lowercase hexadecimal digest.</returns>
        private static string ComputeSha256(string value)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(value));
                StringBuilder builder = new StringBuilder(hash.Length * 2);
                foreach (byte item in hash)
                {
                    builder.Append(item.ToString("x2"));
                }

                return builder.ToString();
            }
        }

        /// <summary>Checks the exact 40-character hexadecimal comparison format.</summary>
        /// <param name="value">The candidate commit or stored preference value.</param>
        /// <returns>Whether the value represents a well-formed identity.</returns>
        private static bool IsCommit(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length != 40)
            {
                return false;
            }

            foreach (char character in value)
            {
                bool isDigit = character >= '0' && character <= '9';
                bool isLowerHex = character >= 'a' && character <= 'f';
                bool isUpperHex = character >= 'A' && character <= 'F';
                if (!isDigit && !isLowerHex && !isUpperHex)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
