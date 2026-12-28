// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A requirement as one of the two sides of a comparison has it.
    /// </summary>
    public sealed record ComparedRequirement
    {
        /// <summary>Gets the address of the requirement.</summary>
        public required string Address { get; init; }

        /// <summary>Gets the number; <c>null</c> when the source gives none.</summary>
        public required string? Number { get; init; }

        /// <summary>Gets the source's own identifier.</summary>
        public required string SourceId { get; init; }

        /// <summary>Gets what it is.</summary>
        public required RequirementKind Kind { get; init; }

        /// <summary>
        /// Gets the text, verbatim; empty when the source gives none. That of a deleted placeholder can say where the requirement
        /// went.
        /// </summary>
        public required string Text { get; init; }

        /// <summary>Gets the notes, verbatim. The source has those of some revisions within the text.</summary>
        public required IReadOnlyList<string> Notes { get; init; }

        /// <summary>
        /// Gets what the source left incomplete or contradictory. With any flag, read the standard itself.
        /// </summary>
        public required IReadOnlyList<RequirementFlag> Flags { get; init; }
    }
}
