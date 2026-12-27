// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Collections.Generic;

    /// <summary>
    /// A table or a figure of a standard.
    /// </summary>
    public sealed record TableRecord
    {
        /// <summary>Gets its place among the tables and figures of the standard, counted from 1.</summary>
        public required int Position { get; init; }

        /// <summary>Gets what it is.</summary>
        public required TableKind Kind { get; init; }

        /// <summary>Gets the number, such as <c>5-1</c> or <c>A-2</c>; <c>null</c> when it has none.</summary>
        public required string? Number { get; init; }

        /// <summary>Gets the caption without the number; <c>null</c> when it has none.</summary>
        public required string? Caption { get; init; }

        /// <summary>Gets the clause or annex it is in; <c>null</c> when that is not certain.</summary>
        public required string? Clause { get; init; }

        /// <summary>Gets the rows. A figure has them when it is drawn as a table, and none when it is a picture.</summary>
        public required IReadOnlyList<TableRowRecord> Rows { get; init; }

        /// <summary>Gets a value indicating whether a part of a table could not be read, such as a picture in a cell.</summary>
        public required bool IsIncomplete { get; init; }

        /// <summary>
        /// Gets the source identifier of the requirement that it stands right after, for a table without a number.
        /// </summary>
        public required string? Follows { get; init; }

        /// <summary>Gets the source identifiers of the requirements that refer to it.</summary>
        public required IReadOnlyList<string> ReferredBy { get; init; }
    }
}
