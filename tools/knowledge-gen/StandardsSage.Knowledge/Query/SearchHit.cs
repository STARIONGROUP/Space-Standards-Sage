// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A requirement that a search found.
    /// </summary>
    public sealed record SearchHit
    {
        /// <summary>Gets the address of the requirement, to read it before it is quoted.</summary>
        public required string Address { get; init; }

        /// <summary>Gets the designation of the standard.</summary>
        public required string Standard { get; init; }

        /// <summary>Gets the title of the standard; <c>null</c> when it is not known.</summary>
        public required string? StandardTitle { get; init; }

        /// <summary>Gets the status of the standard.</summary>
        public required StandardStatus Status { get; init; }

        /// <summary>Gets the number; <c>null</c> when the source gives none.</summary>
        public required string? Number { get; init; }

        /// <summary>Gets the source's own identifier.</summary>
        public required string SourceId { get; init; }

        /// <summary>Gets the clause or annex, which can be the scope of a review.</summary>
        public required string? Clause { get; init; }

        /// <summary>
        /// Gets the titles of the clause and of those above it, from the top: they tell what it is about. A title that is
        /// not known is left out.
        /// </summary>
        public required IReadOnlyList<ClauseTitle> Titles { get; init; }

        /// <summary>
        /// Gets the requirement just before it in the same clause, by its number or else the source's own identifier;
        /// <c>null</c> for the first one. A requirement often makes sense only with its neighbours.
        /// </summary>
        public required string? Previous { get; init; }

        /// <summary>Gets the requirement just after it in the same clause, in the same way; <c>null</c> for the last one.</summary>
        public required string? Next { get; init; }

        /// <summary>Gets what the requirement is.</summary>
        public required RequirementKind Kind { get; init; }

        /// <summary>
        /// Gets the part of the text or of a note that matches best. It can be shortened, so it is not a
        /// quotation.
        /// </summary>
        public required string Excerpt { get; init; }

        /// <summary>Gets the words of the question that are in the requirement or in the titles above it.</summary>
        public required IReadOnlyList<string> Matched { get; init; }
    }
}
