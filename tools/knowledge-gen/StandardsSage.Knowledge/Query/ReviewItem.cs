// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    /// <summary>
    /// What a finished review says of one requirement.
    /// </summary>
    public sealed record ReviewItem
    {
        /// <summary>Gets the standard as the review cites it; <c>null</c> for that of the scope.</summary>
        public string? Standard { get; init; }

        /// <summary>
        /// Gets the number of the requirement, or the source's own identifier when the number is missing or shared.
        /// </summary>
        public required string Requirement { get; init; }

        /// <summary>Gets the verdict.</summary>
        public required ReviewVerdict Verdict { get; init; }

        /// <summary>Gets the text of the requirement as the review quotes it, without the notes.</summary>
        public required string? Quote { get; init; }
    }
}
