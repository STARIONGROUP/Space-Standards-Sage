// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A revision of a standard that differs between two editions.
    /// </summary>
    public sealed record StandardComparison
    {
        /// <summary>Gets the designation of the revision.</summary>
        public required string Designation { get; init; }

        /// <summary>Gets the title, from the newer edition if that knows it; <c>null</c> when neither does.</summary>
        public required string? Title { get; init; }

        /// <summary>Gets what differs, at least one thing.</summary>
        public required IReadOnlyList<StandardDifference> Differences { get; init; }

        /// <summary>Gets the status in the older edition; <c>null</c> when that does not have the revision.</summary>
        public required StandardStatus? FromStatus { get; init; }

        /// <summary>Gets the status in the newer edition; <c>null</c> when that does not have the revision.</summary>
        public required StandardStatus? ToStatus { get; init; }

        /// <summary>
        /// Gets the designation of the revision that replaced it, in the newer edition; <c>null</c> when none did.
        /// </summary>
        public required string? SupersededBy { get; init; }

        /// <summary>Gets how many requirements differ; <c>null</c> when none do, or only one edition has the revision.</summary>
        public required RequirementCounts? Requirements { get; init; }
    }
}
