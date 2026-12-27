// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Collections.Generic;

    /// <summary>
    /// A term that a standard defines, with the exact wording of the definition.
    /// </summary>
    public sealed record DefinitionRecord
    {
        /// <summary>Gets the place among the definitions of the standard, from 1.</summary>
        public required int Position { get; init; }

        /// <summary>Gets the term as it is printed, with its abbreviation if that is there, such as <c>single event upset (SEU)</c>.</summary>
        public required string Term { get; init; }

        /// <summary>Gets the number, such as <c>3.2.4</c>; <c>null</c> when the standard prints none, or when it is not certain.</summary>
        public required string? Number { get; init; }

        /// <summary>
        /// Gets the heading or the wider term it is listed under, such as <c>Coverglasses</c>; <c>null</c> when there is none.
        /// </summary>
        public required string? Group { get; init; }

        /// <summary>Gets the definition, verbatim, with a new line between paragraphs.</summary>
        public required string Text { get; init; }

        /// <summary>Gets the notes, in the order of the standard.</summary>
        public required IReadOnlyList<string> Notes { get; init; }

        /// <summary>
        /// Gets the document the standard took the definition from, as printed, such as <c>[ISO 9000:2015]</c>; <c>null</c> when
        /// it names none.
        /// </summary>
        public required string? Source { get; init; }

        /// <summary>
        /// Gets a value indicating whether a part could not be read. A mark such as <c>[formula]</c> or <c>[table]</c> stands in
        /// its place.
        /// </summary>
        public required bool IsIncomplete { get; init; }
    }
}
