// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.IO;
    using System.Text.Json;
    using System.Text.Json.Serialization.Metadata;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Reads generated files, each time from disk.
    /// </summary>
    internal static class GeneratedFiles
    {
        /// <summary>What to do about a file that cannot be used.</summary>
        public const string Remedy = "Generate the edition again.";

        /// <summary>Reads the standards of an edition.</summary>
        /// <param name="layout">Says where the file is.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The document.</returns>
        /// <exception cref="KnowledgeUnreadableException">The file cannot be read.</exception>
        public static StandardsDocument Standards(ISageLayout layout, EditionId edition) => Read(
            layout.Standards(edition), RecordsJsonContext.Default.StandardsDocument, IsCurrent);

        /// <summary>Reads the requirements of a standard.</summary>
        /// <param name="layout">Says where the file is.</param>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The document.</returns>
        /// <exception cref="KnowledgeUnreadableException">The file cannot be read.</exception>
        public static RequirementsDocument Requirements(ISageLayout layout, EditionId edition, StandardDesignation standard) => Read(
            layout.Requirements(edition, standard), RecordsJsonContext.Default.RequirementsDocument, IsCurrent);

        /// <summary>Reads the tables of a standard.</summary>
        /// <param name="layout">Says where the files are.</param>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The document; <c>null</c> when no Word file of the standard was read.</returns>
        /// <exception cref="KnowledgeUnreadableException">It is there, but cannot be read.</exception>
        public static TablesDocument? Tables(ISageLayout layout, EditionId edition, StandardDesignation standard) =>
            layout.Tables(edition, standard) is { Exists: true } file
                ? Read(file, RecordsJsonContext.Default.TablesDocument, IsCurrent)
                : null;

        /// <summary>Reads the definitions of a standard.</summary>
        /// <param name="layout">Says where the files are.</param>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The document; <c>null</c> when no Word file of the standard was read.</returns>
        /// <exception cref="KnowledgeUnreadableException">It is there, but cannot be read.</exception>
        public static DefinitionsDocument? Definitions(ISageLayout layout, EditionId edition, StandardDesignation standard) =>
            layout.Definitions(edition, standard) is { Exists: true } file
                ? Read(file, RecordsJsonContext.Default.DefinitionsDocument, IsCurrent)
                : null;

        /// <summary>Whether a document has the shape this version reads.</summary>
        /// <param name="document">The document.</param>
        /// <returns><c>true</c> when it has.</returns>
        public static bool IsCurrent(StandardsDocument document) => document.SchemaVersion == StandardsDocument.CurrentSchemaVersion;

        /// <summary>Whether a document has the shape this version reads.</summary>
        /// <param name="document">The document.</param>
        /// <returns><c>true</c> when it has.</returns>
        public static bool IsCurrent(RequirementsDocument document) => document.SchemaVersion == RequirementsDocument.CurrentSchemaVersion;

        /// <summary>Whether a document has the shape this version reads.</summary>
        /// <param name="document">The document.</param>
        /// <returns><c>true</c> when it has.</returns>
        public static bool IsCurrent(TablesDocument document) => document.SchemaVersion == TablesDocument.CurrentSchemaVersion;

        /// <summary>Whether a document has the shape this version reads.</summary>
        /// <param name="document">The document.</param>
        /// <returns><c>true</c> when it has.</returns>
        public static bool IsCurrent(DefinitionsDocument document) => document.SchemaVersion == DefinitionsDocument.CurrentSchemaVersion;

        /// <summary>Reads a document.</summary>
        /// <typeparam name="T">The type of the document.</typeparam>
        /// <param name="file">The file.</param>
        /// <param name="contract">The contract to read it with.</param>
        /// <param name="isCurrent">Whether a document has the shape this version reads.</param>
        /// <returns>The document.</returns>
        /// <exception cref="KnowledgeUnreadableException">
        /// The file cannot be read, or is not a document of this type and version.
        /// </exception>
        public static T Read<T>(FileInfo file, JsonTypeInfo<T> contract, Func<T, bool> isCurrent)
            where T : class
        {
            T document;

            try
            {
                document = JsonSerializer.Deserialize(ReaderSafeFile.ReadAllText(file.FullName), contract)
                    ?? throw new KnowledgeUnreadableException($"{file.FullName} is empty. {Remedy}");
            }
            catch (JsonException exception)
            {
                throw new KnowledgeUnreadableException(
                    $"{file.FullName} is not a valid generated file: {exception.Message} {Remedy}", exception);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new KnowledgeUnreadableException(
                    $"{file.FullName} could not be read: {exception.Message} If the edition is being generated, try again "
                    + "when that is done.",
                    exception);
            }

            return isCurrent(document)
                ? document
                : throw new KnowledgeUnreadableException(
                    $"{file.FullName} was generated by another version of Standards Sage. {Remedy}");
        }
    }
}
