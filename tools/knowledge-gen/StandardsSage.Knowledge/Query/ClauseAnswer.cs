// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A clause or annex with the requirements in it and in its subclauses, without their text.
    /// </summary>
    public sealed record ClauseAnswer
    {
        /// <summary>Gets the address of the clause.</summary>
        public required string Address { get; init; }

        /// <summary>Gets the designation of the standard.</summary>
        public required string Standard { get; init; }

        /// <summary>Gets the number of the clause, or the letter of the annex.</summary>
        public required string Number { get; init; }

        /// <summary>
        /// Gets the titles of the clause and of those above it, from the top: they tell what it is about. A title that is
        /// not known is left out.
        /// </summary>
        public required IReadOnlyList<ClauseTitle> Titles { get; init; }

        /// <summary>Gets what the reader must know before relying on it, such as that the standard is superseded.</summary>
        public required IReadOnlyList<string> Warnings { get; init; }

        /// <summary>Gets the requirements, in the order of the standard, with the placeholders of deleted ones.</summary>
        public required IReadOnlyList<ListedRequirement> Requirements { get; init; }
    }
}
