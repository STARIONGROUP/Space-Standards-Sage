// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A table of a Word file, as it reads once every tracked change is accepted.
    /// </summary>
    /// <param name="Start">
    /// The place of its first paragraph among those of the file, counted from 0. For a table without text it is the place of
    /// the paragraph after it.
    /// </param>
    /// <param name="End">The place of the first paragraph after it.</param>
    /// <param name="Rows">The rows that have a cell of their own.</param>
    /// <param name="IsIncomplete">Whether a picture or something else in it could not be read.</param>
    public sealed record WordTable(int Start, int End, IReadOnlyList<TableRowRecord> Rows, bool IsIncomplete)
    {
        /// <summary>
        /// Gets a value indicating whether a picture without text comes before the next paragraph with text. A caption of a
        /// figure after it is that of the picture then, and not of the table.
        /// </summary>
        public bool IsBeforePicture { get; init; }
    }
}
