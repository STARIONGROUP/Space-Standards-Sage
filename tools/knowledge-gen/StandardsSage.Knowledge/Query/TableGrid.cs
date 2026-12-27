// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// The rows of a table with a text in each column, so that a value stands below its heading.
    /// </summary>
    internal static class TableGrid
    {
        /// <summary>Lays out rows.</summary>
        /// <param name="rows">The rows, with each merged cell once.</param>
        /// <returns>The texts of each row. That of a merged cell is in each place it covers.</returns>
        public static IReadOnlyList<IReadOnlyList<string>> Of(IReadOnlyList<TableRowRecord> rows)
        {
            ArgumentNullException.ThrowIfNull(rows);

            var grid = rows.Select(_ => new SortedDictionary<int, string>()).ToList();

            for (var row = 0; row < rows.Count; row++)
            {
                var column = 0;

                foreach (var cell in rows[row].Cells)
                {
                    while (grid[row].ContainsKey(column))
                    {
                        column++;
                    }

                    Place(grid, cell, row, column);
                    column += cell.Columns ?? 1;
                }
            }

            return [.. grid.Select(texts => (IReadOnlyList<string>)[.. texts.Values])];
        }

        /// <summary>Puts the text of a cell in every place it covers.</summary>
        /// <param name="grid">The rows.</param>
        /// <param name="cell">The cell.</param>
        /// <param name="row">Its first row.</param>
        /// <param name="column">Its first column.</param>
        private static void Place(List<SortedDictionary<int, string>> grid, TableCellRecord cell, int row, int column)
        {
            foreach (var texts in grid.Skip(row).Take(cell.Rows ?? 1))
            {
                for (var covered = column; covered < column + (cell.Columns ?? 1); covered++)
                {
                    texts.TryAdd(covered, cell.Text);
                }
            }
        }
    }
}
