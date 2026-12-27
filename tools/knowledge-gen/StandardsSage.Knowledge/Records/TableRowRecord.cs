// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Collections.Generic;

    /// <summary>
    /// A row of a table.
    /// </summary>
    public sealed record TableRowRecord
    {
        /// <summary>Gets a value indicating whether it is a heading, which the source repeats on every page.</summary>
        public required bool IsHeader { get; init; }

        /// <summary>
        /// Gets the cells that start in this row. One that a cell from a row above covers is left out.
        /// </summary>
        public required IReadOnlyList<TableCellRecord> Cells { get; init; }
    }
}
