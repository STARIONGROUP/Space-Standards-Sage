// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System;
    using System.IO;
    using System.Text.Json.Serialization.Metadata;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Generates <c>definitions.json</c> of each standard that has a Word file.
    /// </summary>
    public sealed class DefinitionsGenerator : WordFileGenerator<DefinitionsDocument>
    {
        /// <summary>The artifact this generator produces.</summary>
        public const string ArtifactName = "definitions";

        /// <summary>Initializes a new instance of the <see cref="DefinitionsGenerator"/> class.</summary>
        /// <param name="layout">Says where the files are.</param>
        /// <param name="reader">Reads the Word files of a standard.</param>
        public DefinitionsGenerator(ISageLayout layout, WordFolderReader reader)
            : base(layout, reader)
        {
        }

        /// <summary>Gets what this generator produces: <see cref="ArtifactName"/>.</summary>
        public override string Artifact => ArtifactName;

        /// <summary>Gets where this generator sits in a full run: after the requirements, which it reads, and before the search index, which reads the definitions.</summary>
        public override int Order => 25;

        /// <summary>Gets the contract of <c>definitions.json</c>.</summary>
        protected override JsonTypeInfo<DefinitionsDocument> Contract => RecordsJsonContext.Readable.DefinitionsDocument;

        /// <summary>Says where <c>definitions.json</c> of a standard goes.</summary>
        /// <param name="files">Says where the files are.</param>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The file.</returns>
        protected override FileInfo FileOf(ISageLayout files, EditionId edition, StandardDesignation standard)
        {
            ArgumentNullException.ThrowIfNull(files);

            return files.Definitions(edition, standard);
        }

        /// <summary>Finds the definitions of a standard.</summary>
        /// <param name="requirements">The requirements of the standard.</param>
        /// <param name="word">What its Word files hold.</param>
        /// <returns>The definitions.</returns>
        protected override DefinitionsDocument Of(RequirementsDocument requirements, WordDocuments word) => WordDefinitions.Of(requirements, word);
    }
}
