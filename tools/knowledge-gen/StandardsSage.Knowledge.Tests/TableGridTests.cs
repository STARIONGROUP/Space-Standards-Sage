// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using NUnit.Framework;

    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;

    [TestFixture]
    public class TableGridTests
    {
        [Test]
        public void The_text_of_a_merged_cell_is_in_each_place_it_covers()
        {
            var grid = TableGrid.Of(
            [
                Row(Cell("a", rows: 2), Cell("b", columns: 2), Cell("c", rows: 3)),
                Row(Cell("d"), Cell("e")),
                Row(Cell("f"), Cell("g", columns: 2)),
            ]);

            Assert.That(grid, Is.EqualTo(new[] { new[] { "a", "b", "b", "c" }, ["a", "d", "e", "c"], ["f", "g", "g", "c"] }));
        }

        [Test]
        public void A_cell_that_covers_more_rows_than_there_are_ends_with_the_table()
        {
            Assert.That(TableGrid.Of([Row(Cell("a", rows: 5), Cell("b"))]), Is.EqualTo(new[] { new[] { "a", "b" } }));
        }

        private static TableRowRecord Row(params TableCellRecord[] cells) => new() { IsHeader = false, Cells = cells };

        private static TableCellRecord Cell(string text, int? columns = null, int? rows = null) => new() { Text = text, Columns = columns, Rows = rows };
    }
}
