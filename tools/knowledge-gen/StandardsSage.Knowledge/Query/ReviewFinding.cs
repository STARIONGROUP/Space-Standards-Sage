// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    /// <summary>
    /// Something wrong with a finished review.
    /// </summary>
    public sealed record ReviewFinding
    {
        /// <summary>Gets what is wrong.</summary>
        public required ReviewFindingKind Kind { get; init; }

        /// <summary>Gets the position of the item in the review, from 1; <c>null</c> for a requirement without one.</summary>
        public required int? Item { get; init; }

        /// <summary>
        /// Gets the requirement: as the item names it, or for a missing one its number, or its identifier when the
        /// number does not name it alone.
        /// </summary>
        public required string Requirement { get; init; }

        /// <summary>Gets the explanation, in words a user can act on.</summary>
        public required string Message { get; init; }

        /// <summary>Gets the text that should have been quoted, verbatim, for a quotation that differs.</summary>
        public string? StoredText { get; init; }
    }
}
