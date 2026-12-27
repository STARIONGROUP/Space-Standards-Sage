// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>
    /// A page of the complete list of requirements to review.
    /// </summary>
    public sealed record ChecklistAnswer
    {
        /// <summary>Gets the designation of the standard, with the issue and revision that answered.</summary>
        public required string Standard { get; init; }

        /// <summary>Gets how many requirements the scope holds, on all pages together.</summary>
        public required int Total { get; init; }

        /// <summary>Gets how many placeholders of deleted requirements the scope holds. They are not in the total.</summary>
        public required int Deleted { get; init; }

        /// <summary>Gets the position of the first item of this page, from 1; 0 when there are no items.</summary>
        public required int Position { get; init; }

        /// <summary>Gets the items of this page, in the order of the standard.</summary>
        public required IReadOnlyList<ChecklistItem> Items { get; init; }

        /// <summary>
        /// Gets the tables and figures that the items of this page refer to, each once. A large one is given in part.
        /// </summary>
        public required IReadOnlyList<TableAnswer> Tables { get; init; }

        /// <summary>Gets what to ask the next page with; <c>null</c> on the last one.</summary>
        public required string? NextCursor { get; init; }

        /// <summary>Gets what the reader must know, such as that the standard is superseded.</summary>
        public required IReadOnlyList<string> Warnings { get; init; }

        /// <summary>Gets the copyright notice that goes with the text.</summary>
        public required string Copyright { get; init; }
    }
}
