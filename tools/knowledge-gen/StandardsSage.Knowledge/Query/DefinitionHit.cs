// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A definition that a search found.
    /// </summary>
    public sealed record DefinitionHit
    {
        /// <summary>Gets the address, to read it before it is quoted.</summary>
        public required string Address { get; init; }

        /// <summary>Gets the designation of the standard.</summary>
        public required string Standard { get; init; }

        /// <summary>Gets the title of the standard; <c>null</c> when it is not known.</summary>
        public required string? StandardTitle { get; init; }

        /// <summary>Gets the status of the standard.</summary>
        public required StandardStatus Status { get; init; }

        /// <summary>Gets the term as the standard prints it.</summary>
        public required string Term { get; init; }

        /// <summary>Gets the number; <c>null</c> when it is not known.</summary>
        public required string? Number { get; init; }

        /// <summary>Gets the part of the definition or its notes that matches best. It can be shortened, so it is not a quotation.</summary>
        public required string Excerpt { get; init; }

        /// <summary>Gets the words of the question that are in it.</summary>
        public required IReadOnlyList<string> Matched { get; init; }
    }
}
