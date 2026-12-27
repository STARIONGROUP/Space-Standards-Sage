// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using DocumentFormat.OpenXml.Wordprocessing;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Collects the rows and cells of a table while it is read.
    /// </summary>
    /// <param name="start">The place of its first paragraph.</param>
    internal sealed class WordTableBuilder(int start)
    {
        /// <summary>The rows.</summary>
        private readonly List<(bool IsHeader, List<Cell> Cells)> rows = [];

        /// <summary>The last cell in each column, for a cell that goes on in the next row.</summary>
        private readonly Dictionary<int, Cell> last = [];

        /// <summary>The cell that is being read.</summary>
        private Cell? current;

        /// <summary>The column of the next cell.</summary>
        private int column;

        /// <summary>Whether something could not be read.</summary>
        private bool isIncomplete;

        /// <summary>Starts a row.</summary>
        /// <param name="row">The row.</param>
        public void StartRow(TableRow row)
        {
            this.column = Math.Max(0, row.TableRowProperties?.GetFirstChild<GridBefore>()?.Val?.Value ?? 0);
            this.rows.Add((row.TableRowProperties?.GetFirstChild<TableHeader>() is { } header && header.Val?.InnerText is not ("off" or "0" or "false"), []));

            // The columns that the row skips are an empty cell, so that the others stay below their headings.
            if (this.column > 0)
            {
                this.rows[^1].Cells.Add(new Cell(this.column, false));
            }
        }

        /// <summary>Starts a cell.</summary>
        /// <param name="cell">The cell.</param>
        public void StartCell(TableCell cell)
        {
            var merge = cell.TableCellProperties?.VerticalMerge;
            var span = Math.Max(1, cell.TableCellProperties?.GridSpan?.Val?.Value ?? 1);
            var goesOn = merge is not null && merge.Val?.Value != MergedCellValues.Restart;

            if (goesOn && this.last.TryGetValue(this.column, out var above) && above.IsMerged)
            {
                above.Rows++;
                this.current = above;
            }
            else
            {
                this.current = new Cell(span, merge is not null);
                this.last[this.column] = this.current;
                this.rows[^1].Cells.Add(this.current);
            }

            this.column += span;
        }

        /// <summary>Adds a paragraph to the cell.</summary>
        /// <param name="text">The paragraph.</param>
        public void Add(WordText text)
        {
            this.isIncomplete |= text.HasMarks;

            if (TextForm.Stored(text.ToWritten()) is { Length: > 0 } written)
            {
                this.isIncomplete |= written.Contains(SymbolFont.Unknown, StringComparison.Ordinal);
                this.current?.Lines.Add(written);
            }
        }

        /// <summary>Makes the table.</summary>
        /// <param name="end">The place of the first paragraph after it.</param>
        /// <returns>The table.</returns>
        public WordTable Build(int end) => new(
            start,
            end,
            [
                .. this.rows.Select(row => new TableRowRecord
                {
                    IsHeader = row.IsHeader,
                    Cells =
                    [
                        .. row.Cells.Select(cell => new TableCellRecord
                        {
                            Text = string.Join('\n', cell.Lines),
                            Columns = cell.Columns > 1 ? cell.Columns : null,
                            Rows = cell.Rows > 1 ? cell.Rows : null,
                        }),
                    ],
                }),
            ],
            this.isIncomplete);

        /// <summary>A cell.</summary>
        /// <param name="columns">How many columns it covers.</param>
        /// <param name="isMerged">Whether it can go on in the next row.</param>
        private sealed class Cell(int columns, bool isMerged)
        {
            /// <summary>Gets how many columns it covers.</summary>
            public int Columns { get; } = columns;

            /// <summary>Gets a value indicating whether it can go on in the next row.</summary>
            public bool IsMerged { get; } = isMerged;

            /// <summary>Gets or sets how many rows it covers.</summary>
            public int Rows { get; set; } = 1;

            /// <summary>Gets its paragraphs.</summary>
            public List<string> Lines { get; } = [];
        }
    }
}
