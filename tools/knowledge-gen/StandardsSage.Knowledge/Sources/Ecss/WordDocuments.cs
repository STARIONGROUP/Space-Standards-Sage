// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System.Collections.Generic;

    /// <summary>
    /// What the Word files of a standard hold, and where its requirements are in them.
    /// </summary>
    public sealed record WordDocuments
    {
        /// <summary>Gets the names of the files, the annexes that are a file of their own last.</summary>
        public required IReadOnlyList<string> Files { get; init; }

        /// <summary>Gets where the paragraphs of each file start. The last one is the end of all.</summary>
        public required IReadOnlyList<int> Starts { get; init; }

        /// <summary>Gets where the files of the standard itself end, and those of its annexes start.</summary>
        public required int AnnexStart { get; init; }

        /// <summary>Gets the paragraphs of all files.</summary>
        public required IReadOnlyList<WordParagraph> Paragraphs { get; init; }

        /// <summary>Gets the tables of all files. Their places are those among all paragraphs.</summary>
        public required IReadOnlyList<WordTable> Tables { get; init; }

        /// <summary>Gets where the requirements are.</summary>
        public required IReadOnlyList<WordMatch> Matches { get; init; }

        /// <summary>
        /// Gets why the files could not be read; <c>null</c> when they could. Half a standard would look as if the other half
        /// is missing from it, so then there is nothing of any file.
        /// </summary>
        public required string? Problem { get; init; }
    }
}
