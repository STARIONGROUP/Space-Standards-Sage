// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>
    /// What a search found.
    /// </summary>
    public sealed record SearchAnswer
    {
        /// <summary>Gets the best hits, best first. They are not a complete list of what treats the topic.</summary>
        public required IReadOnlyList<SearchHit> Hits { get; init; }

        /// <summary>Gets how many requirements hold any word of the question, or have one in the titles above them.</summary>
        public required int Total { get; init; }

        /// <summary>
        /// Gets the best tables and figures, best first and ranked apart from the requirements. There are none in a search for
        /// one kind of requirement.
        /// </summary>
        public required IReadOnlyList<TableHit> Tables { get; init; }

        /// <summary>
        /// Gets the best definitions, best first and ranked apart from the requirements. There are none in a search for a kind
        /// of requirement other than a definition.
        /// </summary>
        public required IReadOnlyList<DefinitionHit> Definitions { get; init; }

        /// <summary>
        /// Gets how many of the searched standards have tables and definitions that could not be searched, since no Word file of
        /// them was read.
        /// </summary>
        public required int WithoutTables { get; init; }

        /// <summary>
        /// Gets what is known to be wrong with the hits. <c>null</c> does not prove that they cover the topic.
        /// </summary>
        public required SearchCoverage? Coverage { get; init; }

        /// <summary>Gets the standards and abbreviations of the question that are in none of the hits, the tables and the definitions.</summary>
        public required IReadOnlyList<string> Unmatched { get; init; }

        /// <summary>Gets what the reader must know, such as that the standard searched is superseded.</summary>
        public required IReadOnlyList<string> Warnings { get; init; }

        /// <summary>Gets the copyright notice that goes with the excerpts.</summary>
        public required string Copyright { get; init; }
    }
}
