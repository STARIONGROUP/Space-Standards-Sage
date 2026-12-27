// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Reads the imported Word files of a standard, and finds its requirements in them.
    /// </summary>
    public sealed class WordFolderReader
    {
        /// <summary>Says where the files are.</summary>
        private readonly ISageLayout layout;

        /// <summary>Reads a Word file.</summary>
        private readonly IWordReader reader;

        /// <summary>Initializes a new instance of the <see cref="WordFolderReader"/> class.</summary>
        /// <param name="layout">Says where the files are.</param>
        /// <param name="reader">Reads a Word file.</param>
        public WordFolderReader(ISageLayout layout, IWordReader reader)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(reader);

            this.layout = layout;
            this.reader = reader;
        }

        /// <summary>Gets how many standards are read at the same time.</summary>
        internal static int Parallelism => Math.Clamp(Environment.ProcessorCount / 2, 1, 8);

        /// <summary>Reads the files of a standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="document">The requirements of the standard.</param>
        /// <returns>What they hold; <c>null</c> when there are none.</returns>
        public WordDocuments? Read(EditionId edition, RequirementsDocument document)
        {
            ArgumentNullException.ThrowIfNull(edition);
            ArgumentNullException.ThrowIfNull(document);

            var folder = this.layout.Word(edition, StandardDesignation.Parse(document.Designation));

            // The annexes that are a file of their own come last.
            var files = folder.Exists
                ? folder.EnumerateFiles("*.docx").OrderBy(file => WordFileName.IsAnnex(file.Name)).ThenBy(file => file.Name, StringComparer.Ordinal).ToList()
                : [];

            if (files.Count == 0)
            {
                return null;
            }

            var names = files.ConvertAll(file => file.Name);
            var paragraphs = new List<WordParagraph>();
            var tables = new List<WordTable>();
            var starts = new List<int> { 0 };

            try
            {
                foreach (var content in files.Select(this.reader.Read))
                {
                    var start = paragraphs.Count;
                    paragraphs.AddRange(content.Paragraphs);
                    tables.AddRange(content.Tables.Select(table => table with { Start = table.Start + start, End = table.End + start }));
                    starts.Add(paragraphs.Count);
                }
            }
            catch (SourceRefusedException exception)
            {
                return new WordDocuments
                {
                    Files = names,
                    Starts = [0],
                    AnnexStart = 0,
                    Paragraphs = [],
                    Tables = [],
                    Matches = [],
                    Problem = exception.Message,
                };
            }

            return new WordDocuments
            {
                Files = names,
                Starts = starts,
                AnnexStart = starts[names.Count(name => !WordFileName.IsAnnex(name))],
                Paragraphs = paragraphs,
                Tables = tables,
                Matches = WordMatcher.Match(document.Requirements, paragraphs),
                Problem = null,
            };
        }
    }
}
