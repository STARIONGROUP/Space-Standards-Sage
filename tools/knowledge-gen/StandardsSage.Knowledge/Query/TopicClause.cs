// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A clause or annex that deals with a topic, which can be the scope of a review.
    /// </summary>
    public sealed record TopicClause
    {
        /// <summary>Gets the address of the clause.</summary>
        public required string Address { get; init; }

        /// <summary>Gets the number of the clause, or of the clause in an annex.</summary>
        public required string Number { get; init; }

        /// <summary>
        /// Gets the titles of the clause and of those above it, from the top: they tell what it is about. A title that is not
        /// known is left out.
        /// </summary>
        public required IReadOnlyList<ClauseTitle> Titles { get; init; }
    }
}
