// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// The definition of a term by one standard, ready to be quoted.
    /// </summary>
    public sealed record DefinitionAnswer
    {
        /// <summary>Gets the citation, which goes with every quotation.</summary>
        public required string Citation { get; init; }

        /// <summary>Gets the address.</summary>
        public required string Address { get; init; }

        /// <summary>Gets the designation of the standard that defines it.</summary>
        public required string Standard { get; init; }

        /// <summary>Gets the title of the standard; <c>null</c> when it is not known.</summary>
        public required string? StandardTitle { get; init; }

        /// <summary>Gets the status of the standard.</summary>
        public required StandardStatus Status { get; init; }

        /// <summary>Gets the term as the standard prints it.</summary>
        public required string Term { get; init; }

        /// <summary>Gets the number, such as <c>3.2.4</c>; <c>null</c> when it is not known.</summary>
        public required string? Number { get; init; }

        /// <summary>
        /// Gets the heading or the wider term it is listed under, to which its meaning can be limited; <c>null</c> when there is
        /// none.
        /// </summary>
        public required string? Group { get; init; }

        /// <summary>Gets the exact definition.</summary>
        public required string Text { get; init; }

        /// <summary>Gets the exact notes.</summary>
        public required IReadOnlyList<string> Notes { get; init; }

        /// <summary>Gets the document the standard took it from, as printed; <c>null</c> when it names none.</summary>
        public required string? Source { get; init; }

        /// <summary>Gets what the reader must know before relying on it.</summary>
        public required IReadOnlyList<string> Warnings { get; init; }

        /// <summary>Gets the copyright notice, which goes with every quotation.</summary>
        public required string Copyright { get; init; }
    }
}
