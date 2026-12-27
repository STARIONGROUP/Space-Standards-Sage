// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// One revision of a standard with its outline, without any text of its requirements.
    /// </summary>
    public sealed record StandardAnswer
    {
        /// <summary>Gets the address of the standard.</summary>
        public required string Address { get; init; }

        /// <summary>Gets the standard.</summary>
        public required StandardRecord Standard { get; init; }

        /// <summary>Gets what the reader must know before relying on it, such as that it is superseded.</summary>
        public required IReadOnlyList<string> Warnings { get; init; }

        /// <summary>Gets how many terms it defines; <c>null</c> when that is not known, because no Word file of it was read.</summary>
        public required int? Definitions { get; init; }

        /// <summary>Gets the clauses and subclauses, in the order of their numbers.</summary>
        public required IReadOnlyList<OutlineClause> Clauses { get; init; }

        /// <summary>Gets the annexes.</summary>
        public required IReadOnlyList<OutlineAnnex> Annexes { get; init; }

        /// <summary>
        /// Gets the identifiers of the requirements without a number. They are in no clause of the outline, and
        /// can only be looked up by these.
        /// </summary>
        public required IReadOnlyList<string> WithoutNumber { get; init; }
    }
}
