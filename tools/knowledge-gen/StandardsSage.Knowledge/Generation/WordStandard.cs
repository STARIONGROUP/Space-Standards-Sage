// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System.Collections.Generic;

    /// <summary>
    /// How well the Word file of a standard fits its requirements. Deleted placeholders are left out.
    /// </summary>
    public sealed record WordStandard
    {
        /// <summary>Gets the standard, with its issue and revision.</summary>
        public required string Designation { get; init; }

        /// <summary>Gets the files that were read, the main one first.</summary>
        public required IReadOnlyList<string> Files { get; init; }

        /// <summary>Gets how many requirements the edition has.</summary>
        public required int Requirements { get; init; }

        /// <summary>Gets how many were found by the identifier printed with them.</summary>
        public required int ByIdentifier { get; init; }

        /// <summary>Gets how many were found by their text.</summary>
        public required int ByText { get; init; }

        /// <summary>Gets how many were found by a text that is much the same, which can be a mistake.</summary>
        public required int BySimilarText { get; init; }

        /// <summary>
        /// Gets the requirements that were not found: the number of each, or its source identifier when it has none.
        /// </summary>
        public required IReadOnlyList<string> NotFound { get; init; }

        /// <summary>Gets how many paragraphs look like a requirement and are none of the edition.</summary>
        public required int Unknown { get; init; }

        /// <summary>
        /// Gets the clauses and annexes with requirements, and those above them, whose title was not found or is not
        /// certain.
        /// </summary>
        public required IReadOnlyList<string> WithoutTitle { get; init; }

        /// <summary>
        /// Gets the requirements with a symbol that the source lacks, or has as another character: the number of each, or its
        /// source identifier when it has none.
        /// </summary>
        public required IReadOnlyList<string> DifferingSymbols { get; init; }

        /// <summary>Gets why the files could not be read; <c>null</c> when they could.</summary>
        public required string? Problem { get; init; }
    }
}
