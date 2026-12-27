// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A table or a figure, or a part of a large table.
    /// </summary>
    public sealed record TableAnswer
    {
        /// <summary>Gets the citation, such as <c>ECSS-E-ST-10-02C Rev.1, Table 5-1</c>.</summary>
        public required string Citation { get; init; }

        /// <summary>Gets the address that names exactly this table or figure.</summary>
        public required string Address { get; init; }

        /// <summary>Gets what it is.</summary>
        public required TableKind Kind { get; init; }

        /// <summary>Gets the number; <c>null</c> when it has none.</summary>
        public required string? Number { get; init; }

        /// <summary>Gets the caption, verbatim; <c>null</c> when it has none.</summary>
        public required string? Caption { get; init; }

        /// <summary>Gets the clause or annex it is in; <c>null</c> when that is not known.</summary>
        public required string? Clause { get; init; }

        /// <summary>Gets the rows with the headings of the columns, if the source marks them.</summary>
        public required IReadOnlyList<IReadOnlyList<string>> Headings { get; init; }

        /// <summary>
        /// Gets the other rows of this part, each with the text of its cells, verbatim. The text of a merged cell is given
        /// in each place that it covers.
        /// </summary>
        public required IReadOnlyList<IReadOnlyList<string>> Rows { get; init; }

        /// <summary>Gets how many rows there are, without the headings.</summary>
        public required int TotalRows { get; init; }

        /// <summary>
        /// Gets the row that comes after this part, counted from 1, to ask for with the address; <c>null</c> when this is all.
        /// </summary>
        public required int? NextRow { get; init; }

        /// <summary>Gets what the reader must know before relying on it, such as that a picture in it is not here.</summary>
        public required IReadOnlyList<string> Warnings { get; init; }

        /// <summary>Gets the copyright notice to give with a quotation.</summary>
        public required string Copyright { get; init; }
    }
}
