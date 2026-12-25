// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.IO;
    using System.Text.Json.Serialization.Metadata;

    /// <summary>
    /// Reads generated documents and keeps each until its file changes. It can be used from several threads.
    /// </summary>
    public interface IDocumentCache
    {
        /// <summary>Gives a document, reading it when it is not held or its file has changed.</summary>
        /// <typeparam name="T">The type of the document.</typeparam>
        /// <param name="file">The file.</param>
        /// <param name="contract">The contract to read it with.</param>
        /// <param name="isCurrent">Whether a document has the shape this version reads.</param>
        /// <returns>The document.</returns>
        /// <exception cref="KnowledgeUnreadableException">
        /// The file does not exist, cannot be read, or is not a document of this type and version.
        /// </exception>
        T Get<T>(FileInfo file, JsonTypeInfo<T> contract, Func<T, bool> isCurrent)
            where T : class;
    }
}
