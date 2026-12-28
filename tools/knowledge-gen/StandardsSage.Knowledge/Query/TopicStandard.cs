// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>
    /// A standard that deals with a topic, without any text of its requirements.
    /// </summary>
    public sealed record TopicStandard
    {
        /// <summary>Gets the address of the standard.</summary>
        public required string Address { get; init; }

        /// <summary>Gets the designation of the standard.</summary>
        public required string Standard { get; init; }

        /// <summary>Gets the title of the standard; <c>null</c> when it is not known.</summary>
        public required string? Title { get; init; }

        /// <summary>
        /// Gets the words of the topic that any of its requirements holds, or has in the titles above it. There is always one.
        /// </summary>
        public required IReadOnlyList<string> Matched { get; init; }

        /// <summary>
        /// Gets the clauses and annexes of its best-matching requirements, best first. There are none when the source gives no
        /// numbers.
        /// </summary>
        public required IReadOnlyList<TopicClause> Clauses { get; init; }
    }
}
