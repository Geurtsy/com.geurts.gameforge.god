// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Buffers;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Applies path and filesystem boundaries for Commandments inspection, replacement and owned temporary cleanup.</summary>
    internal static class DocumentationFileOperations
    {
        /// <summary>Resolves a project-relative path and rejects any escape from its expected root.</summary>
        /// <param name="root">The trusted base directory.</param>
        /// <param name="projectRelativePath">The slash-delimited managed path.</param>
        /// <returns>The absolute path inside the supplied root.</returns>
        internal static string GetSafeFullPath(string root, string projectRelativePath)
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                throw new ArgumentException("A root path is required.", nameof(root));
            }

            ValidateRelativePath(projectRelativePath);

            string fullRoot = Path.GetFullPath(root);
            string combined = Path.GetFullPath(Path.Combine(
                fullRoot,
                projectRelativePath.Replace('/', Path.DirectorySeparatorChar)));

            string rootedPrefix = fullRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                                  Path.DirectorySeparatorChar;
            if (!combined.StartsWith(rootedPrefix, PathComparison) &&
                !string.Equals(combined, fullRoot, PathComparison))
            {
                throw new InvalidDataException("A managed path escaped its allowed root: " + projectRelativePath);
            }

            return combined;
        }

        /// <summary>Rejects rooted, mixed-separator and traversal paths before filesystem access.</summary>
        /// <param name="relativePath">The untrusted managed path to validate.</param>
        internal static void ValidateRelativePath(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                throw new InvalidDataException("Managed paths must be non-empty relative paths.");
            }

            string normalized = relativePath.Replace('\\', '/');
            if (Path.IsPathRooted(relativePath) ||
                normalized.StartsWith("/", StringComparison.Ordinal) ||
                normalized.IndexOf(':') >= 0 ||
                relativePath.IndexOf('\\') >= 0)
            {
                throw new InvalidDataException(
                    "Managed paths must be project-relative and use '/' separators: " + relativePath);
            }

            string[] segments = normalized.Split('/');
            foreach (string segment in segments)
            {
                if (string.IsNullOrEmpty(segment) || segment == "." || segment == "..")
                {
                    throw new InvalidDataException("Managed paths cannot contain empty or traversal segments: " + relativePath);
                }
            }
        }

        /// <summary>Rejects links, Git metadata and over-limit entries or content before accepting a documentation tree.</summary>
        /// <param name="root">The candidate or installed documentation root.</param>
        internal static void EnsureRegularTree(string root)
        {
            string fullRoot = Path.GetFullPath(root);
            if (!Directory.Exists(fullRoot))
            {
                throw new DirectoryNotFoundException("The candidate documentation root is missing: " + fullRoot);
            }

            Queue<string> directories = new Queue<string>();
            directories.Enqueue(fullRoot);
            int entries = 0;
            long bytes = 0;

            while (directories.Count > 0)
            {
                string directory = directories.Dequeue();
                FileAttributes directoryAttributes = File.GetAttributes(directory);
                if ((directoryAttributes & FileAttributes.ReparsePoint) != 0)
                {
                    throw new InvalidDataException("The documentation candidate contains a linked directory.");
                }

                foreach (string child in Directory.EnumerateFileSystemEntries(directory))
                {
                    if (++entries > 10000) throw new InvalidDataException("Commandments exceed the supported 10000-entry inspection bound.");
                    var entry = new FileInfo(child);
                    FileAttributes attributes = entry.Attributes;
                    if (attributes == (FileAttributes)(-1))
                        throw new IOException("A documentation entry is no longer readable: " + child);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        throw new InvalidDataException("The documentation candidate contains a linked entry.");
                    }

                    if (string.Equals(Path.GetFileName(child), ".git", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("The documentation candidate must not contain Git metadata.");
                    }

                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        directories.Enqueue(child);
                    }
                    else
                    {
                        long length = entry.Length;
                        if (length > 4L * 1024 * 1024 || (bytes += length) > DocumentationPackageConstants.ExtractedLimitBytes)
                            throw new InvalidDataException("Commandments exceed the supported per-file or complete-content size bound.");
                    }
                }
            }
        }

        /// <summary>Checks the managed target and its ancestors for links and incompatible filesystem types.</summary>
        /// <param name="projectRoot">The selected trusted Unity root.</param>
        /// <param name="relativePath">The project-relative target.</param>
        /// <param name="expectDirectory">Whether this target is the managed directory.</param>
        internal static void EnsureManagedTargetIsRegular(string projectRoot, string relativePath, bool expectDirectory)
        {
            string target = GetSafeFullPath(projectRoot, relativePath);
            string fullRoot = Path.GetFullPath(projectRoot);
            string current = target;

            while (!string.Equals(current, fullRoot, PathComparison))
            {
                if (TryGetWindowsAttributes(current, out FileAttributes attributes))
                {
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        throw new IOException("A managed target or its parent is a linked path: " + relativePath);
                    }
                }

                DirectoryInfo parent = Directory.GetParent(current);
                if (parent == null)
                {
                    break;
                }

                current = parent.FullName;
            }

            if (expectDirectory && File.Exists(target))
            {
                throw new IOException("The managed documentation destination is a file, not a directory.");
            }

            if (!expectDirectory && Directory.Exists(target))
            {
                throw new IOException("A managed AI instruction destination is a directory: " + relativePath);
            }

            string targetParent = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(targetParent) && File.Exists(targetParent))
            {
                throw new IOException("A managed target parent is a file: " + relativePath);
            }
        }

        /// <summary>Removes an owned directory after clearing read-only attributes on its contents.</summary>
        /// <param name="path">The directory already authorized for removal.</param>
        internal static void DeleteDirectory(string path)
        {
            if (!Directory.Exists(path))
            {
                return;
            }

            ClearReadOnlyAttributes(path);
            Directory.Delete(path, true);
        }

        /// <summary>Makes an existing file writable so the authorized operation can replace it.</summary>
        /// <param name="path">The owned file to make writable.</param>
        internal static void ClearReadOnlyFile(string path)
        {
            if (!File.Exists(path))
            {
                return;
            }

            FileAttributes attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
            }
        }

        /// <summary>Attempts to remove an owned temporary directory without obscuring the update outcome.</summary>
        /// <param name="path">The ephemeral directory owned by the operation.</param>
        internal static void DeleteDirectoryBestEffort(string path)
        {
            try
            {
                DeleteDirectory(path);
            }
            catch
            {
                // Ephemeral archive cleanup must not hide the update result.
            }
        }

        /// <summary>Clears read-only attributes throughout an owned directory before removal.</summary>
        /// <param name="root">The directory already authorized for cleanup.</param>
        internal static void ClearReadOnlyAttributes(string root)
        {
            if (!Directory.Exists(root))
            {
                return;
            }

            foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                FileAttributes attributes = File.GetAttributes(file);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
                }
            }

            foreach (string directory in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories))
            {
                FileAttributes attributes = File.GetAttributes(directory);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(directory, attributes & ~FileAttributes.ReadOnly);
                }
            }
        }

        /// <summary>Copies a validated tree and creates its relative subdirectories at the destination.</summary>
        /// <param name="source">The validated source tree.</param>
        /// <param name="destination">The authorized destination tree.</param>
        internal static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);

            foreach (string directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            {
                string relative = GetRelativePath(source, directory);
                Directory.CreateDirectory(Path.Combine(destination, relative));
            }

            foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                string relative = GetRelativePath(source, file);
                string target = Path.Combine(destination, relative);
                string parent = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(parent))
                {
                    Directory.CreateDirectory(parent);
                }

                File.Copy(file, target, true);
            }
        }

        private const int ComparisonBlockSize = 64 * 1024;

        /// <summary>Compares regular files byte for byte using at most two reusable blocks.</summary>
        /// <param name="left">The first file path.</param>
        /// <param name="right">The second file path.</param>
        /// <returns>Whether both files exist and contain the same bytes.</returns>
        internal static bool FilesEqual(string left, string right)
        {
            var leftInfo = new FileInfo(left);
            var rightInfo = new FileInfo(right);
            if (!leftInfo.Exists || !rightInfo.Exists || leftInfo.Length != rightInfo.Length) return false;

            using var leftStream = File.OpenRead(left);
            using var rightStream = File.OpenRead(right);
            long remaining = leftStream.Length;
            if (remaining != rightStream.Length) return false;
            if (remaining == 0) return true;

            int capacity = (int)Math.Min(remaining, ComparisonBlockSize);
            var leftBuffer = ArrayPool<byte>.Shared.Rent(capacity);
            byte[] rightBuffer = null;
            try
            {
                rightBuffer = ArrayPool<byte>.Shared.Rent(capacity);
                while (remaining > 0)
                {
                    int count = (int)Math.Min(remaining, capacity);
                    if (!ReadComparisonBlock(leftStream, leftBuffer, count) ||
                        !ReadComparisonBlock(rightStream, rightBuffer, count) ||
                        !leftBuffer.AsSpan(0, count).SequenceEqual(rightBuffer.AsSpan(0, count))) return false;
                    remaining -= count;
                }
                return true;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(leftBuffer, clearArray: true);
                if (rightBuffer != null) ArrayPool<byte>.Shared.Return(rightBuffer, clearArray: true);
            }
        }

        /// <summary>Checks a reviewed byte sequence against the current complete file with bounded scratch space.</summary>
        /// <param name="path">The authorized file to check.</param>
        /// <param name="expected">The exact expected bytes, or null when the file must be absent.</param>
        /// <returns>Whether the target matches the reviewed bytes or absence.</returns>
        internal static bool MatchesFileBytes(string path, byte[] expected)
        {
            if (!File.Exists(path)) return expected == null;
            if (expected == null) return false;

            using var stream = File.OpenRead(path);
            if (stream.Length != expected.Length) return false;
            if (expected.Length == 0) return true;

            int capacity = Math.Min(expected.Length, ComparisonBlockSize);
            var buffer = ArrayPool<byte>.Shared.Rent(capacity);
            try
            {
                for (int offset = 0; offset < expected.Length;)
                {
                    int count = Math.Min(expected.Length - offset, capacity);
                    if (!ReadComparisonBlock(stream, buffer, count) ||
                        !buffer.AsSpan(0, count).SequenceEqual(expected.AsSpan(offset, count))) return false;
                    offset += count;
                }
                return true;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
            }
        }

        /// <summary>Fills the requested part of a comparison buffer or reports an early end of file.</summary>
        /// <param name="stream">The locked read stream.</param>
        /// <param name="buffer">Scratch storage for the exact requested count.</param>
        /// <param name="count">The bytes to read into the buffer.</param>
        /// <returns>Whether the full block was read.</returns>
        private static bool ReadComparisonBlock(Stream stream, byte[] buffer, int count)
        {
            for (int offset = 0; offset < count;)
            {
                int read = stream.Read(buffer, offset, count - offset);
                if (read == 0) return false;
                offset += read;
            }
            return true;
        }

        /// <summary>Creates a missing parent and writes the complete owned file as UTF-8 without a BOM.</summary>
        /// <param name="path">The authorized target file.</param>
        /// <param name="text">The text to write.</param>
        internal static void WriteUtf8(string path, string text)
        {
            string parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        /// <summary>Returns a child path after verifying containment under the expected root.</summary>
        /// <param name="root">The expected ancestor directory.</param>
        /// <param name="path">The candidate descendant path.</param>
        /// <returns>The filesystem-relative path under the root.</returns>
        internal static string GetRelativePath(string root, string path)
        {
            string fullRoot = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(path);
            if (!fullPath.StartsWith(fullRoot, PathComparison))
            {
                throw new InvalidDataException("A path is outside the expected root: " + path);
            }

            return fullPath.Substring(fullRoot.Length);
        }

        private static StringComparison PathComparison =>
            Path.DirectorySeparatorChar == '\\'
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

        /// <summary>Reads Windows attributes and distinguishes an absent path from an inspection failure.</summary>
        /// <param name="path">The exact path to inspect.</param>
        /// <param name="attributes">The attributes returned for an existing path.</param>
        /// <returns>Whether Windows reported an existing path.</returns>
        private static bool TryGetWindowsAttributes(string path, out FileAttributes attributes)
        {
            const uint invalidAttributes = 0xffffffff;
            const int fileNotFound = 2;
            const int pathNotFound = 3;

            uint nativeAttributes = GetFileAttributes(path);
            if (nativeAttributes != invalidAttributes)
            {
                attributes = (FileAttributes)nativeAttributes;
                return true;
            }

            int error = Marshal.GetLastWin32Error();
            if (error == fileNotFound || error == pathNotFound)
            {
                attributes = default(FileAttributes);
                return false;
            }

            throw new IOException(
                "A managed target path could not be inspected: " + path,
                new Win32Exception(error));
        }

        /// <summary>Reads native path attributes without following a reparse target.</summary>
        /// <param name="fileName">The Windows path to inspect.</param>
        /// <returns>The native attributes or the Windows error sentinel.</returns>
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetFileAttributesW")]
        private static extern uint GetFileAttributes(string fileName);
    }
}
