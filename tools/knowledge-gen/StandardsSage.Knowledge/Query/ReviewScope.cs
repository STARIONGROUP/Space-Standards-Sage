// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// What a review covers: one revision of one standard, or some of its clauses and annexes.
    /// </summary>
    public sealed record ReviewScope
    {
        /// <summary>Gets the standard, with or without its issue and revision.</summary>
        public required string Standard { get; init; }

        /// <summary>Gets the issue; <c>null</c> when it is not named.</summary>
        public string? Issue { get; init; }

        /// <summary>Gets the revision; <c>null</c> when it is not named.</summary>
        public int? Revision { get; init; }

        /// <summary>
        /// Gets the clauses and annexes, such as <c>5.2</c> and <c>A</c>. Each includes its subclauses. None means
        /// the whole standard.
        /// </summary>
        public IReadOnlyList<string> Clauses { get; init; } = [];

        /// <summary>Gets the kinds of requirement. None means every kind that can be reviewed.</summary>
        public IReadOnlyList<RequirementKind> Kinds { get; init; } = [];

        /// <summary>Gets the edition; <c>null</c> for the default one.</summary>
        public string? Edition { get; init; }
    }
}
