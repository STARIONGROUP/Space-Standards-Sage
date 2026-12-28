// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>
    /// The standards that differ between two editions, without the text of any requirement.
    /// </summary>
    public sealed record EditionComparison
    {
        /// <summary>Gets the older edition.</summary>
        public required string FromEdition { get; init; }

        /// <summary>Gets the newer edition.</summary>
        public required string ToEdition { get; init; }

        /// <summary>Gets how many revisions of standards differ.</summary>
        public required int Total { get; init; }

        /// <summary>Gets how many are the same in both. They are not in the total.</summary>
        public required int Unchanged { get; init; }

        /// <summary>Gets all that differ, by standard and from old to new.</summary>
        public required IReadOnlyList<StandardComparison> Items { get; init; }
    }
}
