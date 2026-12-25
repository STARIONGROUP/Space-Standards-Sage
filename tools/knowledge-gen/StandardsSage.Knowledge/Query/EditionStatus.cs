// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;

    /// <summary>
    /// An installed edition and what there is of it.
    /// </summary>
    public sealed record EditionStatus
    {
        /// <summary>Gets the edition.</summary>
        public required string Edition { get; init; }

        /// <summary>Gets a value indicating whether it answers when no edition is named.</summary>
        public required bool IsDefault { get; init; }

        /// <summary>Gets the date the user accepted the licence for it.</summary>
        public required DateOnly LicenceAcceptedOn { get; init; }

        /// <summary>Gets the file it was imported from.</summary>
        public required EditionFile Source { get; init; }

        /// <summary>Gets the artifacts, and whether each is generated.</summary>
        public required IReadOnlyList<ArtifactStatus> Artifacts { get; init; }

        /// <summary>
        /// Gets what became of the rows of the source, from the generation report; <c>null</c> when there is no
        /// report that can be read.
        /// </summary>
        public required GenerationCounts? Totals { get; init; }
    }
}
