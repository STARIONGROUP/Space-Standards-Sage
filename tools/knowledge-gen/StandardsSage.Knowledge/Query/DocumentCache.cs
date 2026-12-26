// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Concurrent;
    using System.IO;
    using System.Text.Json.Serialization.Metadata;

    /// <summary>
    /// Keeps generated documents by path, for as long as the size and the write time of the file stay the
    /// same.
    /// </summary>
    /// <remarks>
    /// An edition that another process generates again, such as the command line or a second server, is
    /// therefore read again on the next query. Two threads that miss at once may both read the file, which
    /// costs time and changes nothing.
    /// </remarks>
    public sealed class DocumentCache : IDocumentCache
    {
        /// <summary>The documents, by full path.</summary>
        private readonly ConcurrentDictionary<string, Entry> entries = new(StringComparer.Ordinal);

        /// <summary>Gives a document, reading it when it is not held or its file has changed.</summary>
        /// <typeparam name="T">The type of the document.</typeparam>
        /// <param name="file">The file.</param>
        /// <param name="contract">The contract to read it with.</param>
        /// <param name="isCurrent">Whether a document has the shape this version reads.</param>
        /// <returns>The document.</returns>
        /// <exception cref="KnowledgeUnreadableException">
        /// The file does not exist, cannot be read, or is not a document of this type and version.
        /// </exception>
        public T Get<T>(FileInfo file, JsonTypeInfo<T> contract, Func<T, bool> isCurrent)
            where T : class
        {
            ArgumentNullException.ThrowIfNull(file);
            ArgumentNullException.ThrowIfNull(contract);
            ArgumentNullException.ThrowIfNull(isCurrent);

            file.Refresh();

            if (!file.Exists)
            {
                throw new KnowledgeUnreadableException($"{file.FullName} does not exist. {GeneratedFiles.Remedy}");
            }

            // Taken before the read: when the file is replaced in between, the next query reads it again.
            var stamp = (file.Length, file.LastWriteTimeUtc);

            if (this.entries.TryGetValue(file.FullName, out var held) && held.Stamp == stamp && held.Document is T document)
            {
                return document;
            }

            document = GeneratedFiles.Read(file, contract, isCurrent);
            this.entries[file.FullName] = new Entry(stamp, document);

            return document;
        }

        /// <summary>A document, with the size and write time of the file it was read from.</summary>
        /// <param name="Stamp">The size and write time.</param>
        /// <param name="Document">The document.</param>
        private sealed record Entry((long Length, DateTime LastWriteTimeUtc) Stamp, object Document);
    }
}
