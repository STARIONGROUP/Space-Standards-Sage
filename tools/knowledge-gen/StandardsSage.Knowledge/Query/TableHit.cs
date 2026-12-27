// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A table or a figure that a search found.
    /// </summary>
    public sealed record TableHit
    {
        /// <summary>Gets the address, to read it before it is quoted.</summary>
        public required string Address { get; init; }

        /// <summary>Gets the designation of the standard.</summary>
        public required string Standard { get; init; }

        /// <summary>Gets the title of the standard; <c>null</c> when it is not known.</summary>
        public required string? StandardTitle { get; init; }

        /// <summary>Gets the status of the standard.</summary>
        public required StandardStatus Status { get; init; }

        /// <summary>Gets what it is.</summary>
        public required TableKind Kind { get; init; }

        /// <summary>Gets the number; <c>null</c> when it has none.</summary>
        public required string? Number { get; init; }

        /// <summary>Gets the caption; <c>null</c> when it has none.</summary>
        public required string? Caption { get; init; }

        /// <summary>Gets the clause or annex it is in; <c>null</c> when that is not known.</summary>
        public required string? Clause { get; init; }

        /// <summary>
        /// Gets the row that matches best, with a bar between its cells. It can be shortened, so it is not a quotation. It is
        /// empty for a figure that is a picture.
        /// </summary>
        public required string Excerpt { get; init; }

        /// <summary>Gets the words of the question that are in it, in its caption or in the titles above it.</summary>
        public required IReadOnlyList<string> Matched { get; init; }

        /// <summary>
        /// Gets the requirements that refer to it, by their number or, without one, the source's own identifier.
        /// </summary>
        public required IReadOnlyList<string> ReferredBy { get; init; }
    }
}
