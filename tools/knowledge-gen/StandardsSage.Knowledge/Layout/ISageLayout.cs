// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Layout
{
    using System.IO;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Where everything lives: the files a user obtained under <c>sources/</c>, and the knowledge
    /// generated from them under <c>knowledge/</c>.
    /// </summary>
    /// <remarks>
    /// The one place that knows the layout. Every member is a path, not a promise that the path exists.
    /// </remarks>
    public interface ISageLayout
    {
        /// <summary>Gets the folder that holds <c>sources/</c> and <c>knowledge/</c>.</summary>
        DirectoryInfo Root { get; }

        /// <summary>Gets <c>knowledge/editions.json</c>, the record of what is installed.</summary>
        FileInfo EditionManifest { get; }

        /// <summary>Resolves <c>sources/&lt;body&gt;/&lt;edition&gt;</c>: the files an edition is generated from.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The folder, whether or not it exists.</returns>
        DirectoryInfo Sources(EditionId edition);

        /// <summary>Resolves <c>knowledge/&lt;body&gt;/&lt;edition&gt;</c>: what was generated for an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The folder, whether or not it exists.</returns>
        DirectoryInfo Knowledge(EditionId edition);

        /// <summary>Resolves an edition's <c>standards.json</c>, the list of its standards.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The file, whether or not it exists.</returns>
        FileInfo Standards(EditionId edition);

        /// <summary>Resolves an edition's <c>generation-report.json</c>.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The file, whether or not it exists.</returns>
        FileInfo GenerationReport(EditionId edition);

        /// <summary>Resolves an edition's <c>search-index.json</c>.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The file, whether or not it exists.</returns>
        FileInfo SearchIndex(EditionId edition);

        /// <summary>Resolves <c>standards/&lt;designation&gt;/requirements.json</c> of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The file, whether or not it exists.</returns>
        FileInfo Requirements(EditionId edition, StandardDesignation standard);

        /// <summary>Resolves <c>standards/&lt;designation&gt;/tables.json</c> of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The file. It is there only when the standard has a Word file that could be read.</returns>
        FileInfo Tables(EditionId edition, StandardDesignation standard);

        /// <summary>Resolves <c>standards/&lt;designation&gt;/definitions.json</c> of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The file. It is there only when the standard has a Word file that could be read.</returns>
        FileInfo Definitions(EditionId edition, StandardDesignation standard);

        /// <summary>Resolves <c>word</c> in the sources of an edition: the folder with a folder of Word files per standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The folder, whether or not it exists.</returns>
        DirectoryInfo Word(EditionId edition);

        /// <summary>Resolves <c>word/&lt;designation&gt;</c> in the sources of an edition: the Word files of a standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The folder, whether or not it exists.</returns>
        DirectoryInfo Word(EditionId edition, StandardDesignation standard);

        /// <summary>Resolves an edition's <c>word-report.json</c>.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The file, whether or not it exists.</returns>
        FileInfo WordReport(EditionId edition);
    }
}
