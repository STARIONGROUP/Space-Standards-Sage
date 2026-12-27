// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// What an address names. Exactly one of the values is there, by the <see cref="Kind"/> of the address.
    /// </summary>
    public sealed record ResolvedAddress
    {
        /// <summary>Gets what kind of thing the address names.</summary>
        public required SageAddressKind Kind { get; init; }

        /// <summary>Gets the standard.</summary>
        public StandardAnswer? Standard { get; init; }

        /// <summary>Gets the requirement, for an address by number or by identifier.</summary>
        public RequirementAnswer? Requirement { get; init; }

        /// <summary>Gets the clause.</summary>
        public ClauseAnswer? Clause { get; init; }

        /// <summary>Gets the table or figure, or a part of a large table; <c>null</c> for another kind.</summary>
        public TableAnswer? Table { get; init; }

        /// <summary>Gets the definition; <c>null</c> for another kind.</summary>
        public DefinitionAnswer? Definition { get; init; }
    }
}
