// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Layout
{
    using System;
    using System.IO;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// The layout, resolved from one root.
    /// </summary>
    public sealed class SageLayout : ISageLayout
    {
        /// <summary>The folder holding the files a user obtained.</summary>
        public const string SourcesFolder = "sources";

        /// <summary>The folder holding the generated knowledge.</summary>
        public const string KnowledgeFolder = "knowledge";

        /// <summary>The folder in an edition's knowledge that holds one folder per standard.</summary>
        public const string StandardsFolder = "standards";

        /// <summary>The file with the requirements of a standard.</summary>
        public const string RequirementsFileName = "requirements.json";

        /// <summary>The file with the tables and figures of a standard.</summary>
        public const string TablesFileName = "tables.json";

        /// <summary>The file with the terms that a standard defines.</summary>
        public const string DefinitionsFileName = "definitions.json";

        /// <summary>The file that tells a checkout of this repository from any other folder.</summary>
        public const string CheckoutMarker = "standards-sage.slnx";

        /// <summary>Initializes a new instance of the <see cref="SageLayout"/> class.</summary>
        /// <param name="root">The folder that holds <c>sources/</c> and <c>knowledge/</c>.</param>
        public SageLayout(DirectoryInfo root)
        {
            ArgumentNullException.ThrowIfNull(root);

            this.Root = root;
        }

        /// <summary>Gets the folder that holds <c>sources/</c> and <c>knowledge/</c>.</summary>
        public DirectoryInfo Root { get; }

        /// <summary>Gets <c>knowledge/editions.json</c>, the record of what is installed.</summary>
        public FileInfo EditionManifest =>
            new(Path.Combine(this.Root.FullName, KnowledgeFolder, Editions.EditionManifest.FileName));

        /// <summary>
        /// Walks up from <paramref name="start"/> looking for a checkout of this repository.
        /// </summary>
        /// <param name="start">Where to start; defaults to the running assembly's folder.</param>
        /// <returns>
        /// The folder that holds <c>sources/</c>, <c>knowledge/</c> and <see cref="CheckoutMarker"/>, or
        /// <c>null</c> when there is none. The two folders alone are not enough: a user's own project may
        /// well have folders of those names.
        /// </returns>
        public static DirectoryInfo? FindCheckout(DirectoryInfo? start = null)
        {
            for (var directory = start ?? new DirectoryInfo(AppContext.BaseDirectory);
                 directory is not null;
                 directory = directory.Parent)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, SourcesFolder))
                    && Directory.Exists(Path.Combine(directory.FullName, KnowledgeFolder))
                    && File.Exists(Path.Combine(directory.FullName, CheckoutMarker)))
                {
                    return directory;
                }
            }

            return null;
        }

        /// <summary>Resolves <c>sources/&lt;body&gt;/&lt;edition&gt;</c>: the files an edition is generated from.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The folder, whether or not it exists.</returns>
        public DirectoryInfo Sources(EditionId edition) => this.EditionFolder(SourcesFolder, edition);

        /// <summary>Resolves <c>knowledge/&lt;body&gt;/&lt;edition&gt;</c>: what was generated for an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The folder, whether or not it exists.</returns>
        public DirectoryInfo Knowledge(EditionId edition) => this.EditionFolder(KnowledgeFolder, edition);

        /// <summary>Resolves an edition's <c>standards.json</c>, the list of its standards.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The file, whether or not it exists.</returns>
        public FileInfo Standards(EditionId edition) =>
            new(Path.Combine(this.Knowledge(edition).FullName, "standards.json"));

        /// <summary>Resolves an edition's <c>generation-report.json</c>.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The file, whether or not it exists.</returns>
        public FileInfo GenerationReport(EditionId edition) =>
            new(Path.Combine(this.Knowledge(edition).FullName, "generation-report.json"));

        /// <summary>Resolves an edition's <c>search-index.json</c>.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The file, whether or not it exists.</returns>
        public FileInfo SearchIndex(EditionId edition) =>
            new(Path.Combine(this.Knowledge(edition).FullName, "search-index.json"));

        /// <summary>Resolves <c>standards/&lt;designation&gt;/requirements.json</c> of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The file, whether or not it exists.</returns>
        public FileInfo Requirements(EditionId edition, StandardDesignation standard)
        {
            ArgumentNullException.ThrowIfNull(standard);

            return new FileInfo(Path.Combine(
                this.Knowledge(edition).FullName, StandardsFolder, standard.ToString(), RequirementsFileName));
        }

        /// <summary>Resolves <c>standards/&lt;designation&gt;/tables.json</c> of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The file. It is there only when the standard has a Word file that could be read.</returns>
        public FileInfo Tables(EditionId edition, StandardDesignation standard)
        {
            ArgumentNullException.ThrowIfNull(standard);

            return new FileInfo(Path.Combine(
                this.Knowledge(edition).FullName, StandardsFolder, standard.ToString(), TablesFileName));
        }

        /// <summary>Resolves <c>standards/&lt;designation&gt;/definitions.json</c> of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The file. It is there only when the standard has a Word file that could be read.</returns>
        public FileInfo Definitions(EditionId edition, StandardDesignation standard)
        {
            ArgumentNullException.ThrowIfNull(standard);

            return new FileInfo(Path.Combine(
                this.Knowledge(edition).FullName, StandardsFolder, standard.ToString(), DefinitionsFileName));
        }

        /// <summary>Resolves <c>word</c> in the sources of an edition: the folder with a folder of Word files per standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The folder, whether or not it exists.</returns>
        public DirectoryInfo Word(EditionId edition) => new(Path.Combine(this.Sources(edition).FullName, "word"));

        /// <summary>Resolves <c>word/&lt;designation&gt;</c> in the sources of an edition: the Word files of a standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The folder, whether or not it exists.</returns>
        public DirectoryInfo Word(EditionId edition, StandardDesignation standard)
        {
            ArgumentNullException.ThrowIfNull(standard);

            return new DirectoryInfo(Path.Combine(this.Word(edition).FullName, standard.ToString()));
        }

        /// <summary>Resolves an edition's <c>word-report.json</c>.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The file, whether or not it exists.</returns>
        public FileInfo WordReport(EditionId edition) =>
            new(Path.Combine(this.Knowledge(edition).FullName, "word-report.json"));

        /// <summary>Resolves an edition's folder below one of the two top folders.</summary>
        /// <param name="folder">The top folder.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The folder, whether or not it exists.</returns>
        private DirectoryInfo EditionFolder(string folder, EditionId edition)
        {
            ArgumentNullException.ThrowIfNull(edition);

            return new DirectoryInfo(Path.Combine(this.Root.FullName, folder, edition.Body, edition.ToString()));
        }
    }
}
