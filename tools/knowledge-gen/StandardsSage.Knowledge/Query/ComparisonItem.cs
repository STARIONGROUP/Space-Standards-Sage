// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A requirement that differs between two revisions of a standard, or in one revision between two editions.
    /// </summary>
    public sealed record ComparisonItem
    {
        /// <summary>Gets what differs, at least one thing.</summary>
        public required IReadOnlyList<RequirementDifference> Differences { get; init; }

        /// <summary>
        /// Gets what the source says that the newer revision did to it, compared with the revision before that one;
        /// <c>null</c> when it says nothing or the newer revision does not have it, and in one revision between two editions, since it
        /// does not say what changed there.
        /// </summary>
        public required RequirementChange? Change { get; init; }

        /// <summary>Gets what tells that both sides are the same requirement; <c>null</c> when there is one side.</summary>
        public required RequirementPairing? PairedBy { get; init; }

        /// <summary>Gets it on the older side; <c>null</c> when that does not have it.</summary>
        public required ComparedRequirement? From { get; init; }

        /// <summary>
        /// Gets it on the newer side; <c>null</c> when that does not have it. For a requirement that was deleted it is the
        /// placeholder, when there is one.
        /// </summary>
        public required ComparedRequirement? To { get; init; }
    }
}
