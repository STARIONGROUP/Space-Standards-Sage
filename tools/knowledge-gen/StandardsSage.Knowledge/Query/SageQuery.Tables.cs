// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <content>
    /// Tables and figures.
    /// </content>
    public sealed partial class SageQuery
    {
        /// <summary>How many characters of one table go with a requirement.</summary>
        internal const int LargestTable = 10_000;

        /// <summary>How many characters of tables an answer has.</summary>
        internal const int LargestAnswer = 30_000;

        /// <summary>How many numbers are named when a table is not there.</summary>
        private const int MaximumOfTables = 20;

        /// <summary>What to say when the tables of a standard are not there.</summary>
        private const string NoTables =
            "The tables and figures of this standard are not known here, because no Word file of it was read. Import it with "
            + "'standards-sage import-word', or read the standard itself.";

        /// <summary>Gives the name of a table or figure, as people cite it.</summary>
        /// <param name="kind">What it is.</param>
        /// <param name="number">The number.</param>
        /// <returns>The name.</returns>
        private static string NameOf(TableKind kind, string number) => $"{(kind == TableKind.Table ? "Table" : "Figure")} {number}";

        /// <summary>Gives the name of a table or figure, also when it has no number.</summary>
        /// <param name="table">The table.</param>
        /// <returns>The name.</returns>
        private static string NameOf(TableRecord table)
        {
            if (table.Number is { } number)
            {
                return NameOf(table.Kind, number);
            }

            var name = table.Kind == TableKind.Table ? "table without a number" : "figure without a number";

            return table.Clause is { } clause ? $"{name} in {clause}" : name;
        }

        /// <summary>Gives the name of a table that was not found, with the document it is in if that is another one.</summary>
        /// <param name="reference">The reference to it.</param>
        /// <returns>The name.</returns>
        private static string NameOf(TableReference reference) =>
            NameOf(reference.Kind, reference.Number) + (reference.Document is { } document ? $" of {document}" : string.Empty);

        /// <summary>The address of a table or figure: by its number, when that names it and not another one.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="table">The table.</param>
        /// <param name="all">The tables of the standard.</param>
        /// <returns>The address.</returns>
        private static string AddressOf(EditionId edition, StandardDesignation standard, TableRecord table, IReadOnlyList<TableRecord> all) =>
            SageAddress.Table(
                edition,
                standard,
                table.Kind,
                table.Number is { } number && all.First(other => other.Kind == table.Kind && other.Number == number).Position == table.Position
                    ? number
                    : string.Create(CultureInfo.InvariantCulture, $"{SageAddress.PositionMark}{table.Position}"));

        /// <summary>Warns about what is missing from a table, or can be mistaken.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="table">The table.</param>
        /// <param name="all">The tables of the standard.</param>
        /// <returns>The warnings.</returns>
        private static IEnumerable<string> Irregularities(Located located, TableRecord table, IReadOnlyList<TableRecord> all)
        {
            if (table.Kind == TableKind.Figure && table.Rows.Count == 0)
            {
                yield return "Only the caption of this figure is known. Look at the figure in the standard itself.";
            }
            else if (table.Rows.Count == 0)
            {
                yield return "Only the caption of this table is known: it can be a picture, or be deleted. Read it in the standard itself.";
            }
            else if (table.IsIncomplete)
            {
                yield return "A part of this could not be read. A mark such as [picture] or [formula] stands in its place. Read that part in "
                    + "the standard itself.";
            }

            var sharing = all.Where(other => table.Number is not null && other.Kind == table.Kind && other.Number == table.Number && other.Position != table.Position)
                .Select(other => AddressOf(located.Edition, located.Designation, other, all))
                .ToList();

            if (sharing.Count > 0)
            {
                yield return $"The standard has this number more than once. Also: {string.Join(", ", sharing)}.";
            }
        }

        /// <summary>Reads the tables of a standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The document; <c>null</c> when no Word file of the standard was read.</returns>
        private TablesDocument? TablesOf(EditionId edition, StandardDesignation standard) =>
            this.layout.Tables(edition, standard) is { Exists: true } file
                ? this.documents.Get(file, RecordsJsonContext.Default.TablesDocument, GeneratedFiles.IsCurrent)
                : null;

        /// <summary>Finds the tables and figures that belong to a requirement.</summary>
        /// <param name="tables">Those of the standard; <c>null</c> when they are not known.</param>
        /// <param name="record">The requirement.</param>
        /// <returns>What was found, and the names of what was not.</returns>
        private static (List<TableRecord> Found, List<string> Missing) TablesFor(TablesDocument? tables, RequirementRecord record) =>
            tables is null
                ? ([], [.. TableReferenceFinder.Find(record).Select(NameOf)])
                : (
                    [.. tables.Tables.Where(table => table.Follows == record.SourceId || table.ReferredBy.Contains(record.SourceId))],
                    [.. tables.NotFound.Where(reference => reference.Requirement == record.SourceId).Select(NameOf)]);

        /// <summary>Warns about the tables a requirement refers to that are not there.</summary>
        /// <param name="tables">The tables of the standard; <c>null</c> when they are not known.</param>
        /// <param name="missing">The names of those that are not there.</param>
        /// <returns>The warning, if there is one.</returns>
        private static IEnumerable<string> Missing(TablesDocument? tables, List<string> missing)
        {
            if (missing.Count > 0)
            {
                yield return $"This refers to what is not here: {string.Join(", ", missing)}. " + (tables is null
                    ? NoTables
                    : "It was not found in the Word file of the standard, or is in another document. Read it there.");
            }
        }

        /// <summary>Counts the characters of a row.</summary>
        /// <param name="row">The row.</param>
        /// <returns>How many it has.</returns>
        private static int LengthOf(IReadOnlyList<string> row) => row.Sum(cell => cell.Length);

        /// <summary>Answers with tables, as far as there is room.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="tables">The tables.</param>
        /// <param name="all">The tables of the standard.</param>
        /// <returns>The answers. The last ones can have no rows, but say where to go on.</returns>
        private static List<TableAnswer> Describe(Located located, IEnumerable<TableRecord> tables, IReadOnlyList<TableRecord> all)
        {
            var room = LargestAnswer;
            var answers = new List<TableAnswer>();

            foreach (var table in tables)
            {
                var answer = Describe(located, table, all, 1, Math.Min(room, LargestTable));
                room -= answer.Headings.Concat(answer.Rows).Sum(LengthOf);
                answers.Add(answer);
            }

            return answers;
        }

        /// <summary>Answers with a table or a part of it.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="table">The table.</param>
        /// <param name="all">The tables of the standard.</param>
        /// <param name="from">The first row of the part, counted from 1.</param>
        /// <param name="room">How many characters there is room for.</param>
        /// <returns>The answer, with at least one row when there is any room.</returns>
        private static TableAnswer Describe(Located located, TableRecord table, IReadOnlyList<TableRecord> all, int from, int room)
        {
            var grid = TableGrid.Of(table.Rows);
            var headings = table.Rows.TakeWhile(row => row.IsHeader).Count();

            // When every row is marked as a heading, none is.
            headings = headings == grid.Count ? 0 : headings;

            var left = room - grid.Take(headings).Sum(LengthOf);
            var rows = new List<IReadOnlyList<string>>();

            foreach (var row in grid.Skip(headings + from - 1))
            {
                left -= LengthOf(row);

                if (room <= 0 || (left < 0 && rows.Count > 0))
                {
                    break;
                }

                rows.Add(row);
            }

            var total = grid.Count - headings;
            var next = from + rows.Count;

            return new TableAnswer
            {
                Citation = $"{located.Designation.ToCitation()}, {NameOf(table)}",
                Address = AddressOf(located.Edition, located.Designation, table, all),
                Kind = table.Kind,
                Number = table.Number,
                Caption = table.Caption,
                Clause = table.Clause,
                Headings = room > 0 ? [.. grid.Take(headings)] : [],
                Rows = rows,
                TotalRows = total,
                NextRow = next <= total ? next : null,
                Warnings = [.. Irregularities(located, table, all)],
                Copyright = located.Source.Copyright,
            };
        }

        /// <summary>Answers with the table or figure that an address names.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="kind">What it is.</param>
        /// <param name="target">Its number, or its position after a mark.</param>
        /// <param name="row">The first row.</param>
        /// <returns>The answer or the miss.</returns>
        private QueryResult<TableAnswer> Table(Located located, TableKind kind, string target, int row)
        {
            if (this.TablesOf(located.Edition, located.Designation) is not { } document)
            {
                return QueryResult<TableAnswer>.NotGenerated(NoTables);
            }

            var file = this.layout.Tables(located.Edition, located.Designation);
            var all = document.Tables;
            var name = TableNumber.Of(target);
            var table = target.StartsWith(SageAddress.PositionMark)
                ? all.FirstOrDefault(table => table.Kind == kind && table.Position.ToString(CultureInfo.InvariantCulture) == target[1..])
                : all.FirstOrDefault(table => table.Kind == kind && table.Number == name);

            if (table is null)
            {
                var numbers = all.Where(other => other.Kind == kind).Select(other => other.Number).OfType<string>().Distinct().ToList();
                var chapter = TableNumber.Split(name).Chapter;
                var near = numbers.FindAll(number => chapter.Length > 0 && TableNumber.Split(number).Chapter == chapter);

                return QueryResult<TableAnswer>.Missed(
                    new Miss(
                        MissReason.Table,
                        $"{located.Designation.ToCitation()} has no {NameOf(kind, target)}.",
                        [.. (near.Count > 0 ? near : numbers).Take(MaximumOfTables)]),
                    this.Ground(GroundingTier.Derived, located.Edition, file));
            }

            var answer = Describe(located, table, all, row, LargestAnswer);

            return row > 1 && row > answer.TotalRows
                ? QueryResult<TableAnswer>.Missed(
                    new Miss(MissReason.Table, $"{answer.Citation}, has {answer.TotalRows} rows.", []),
                    this.Ground(GroundingTier.Derived, located.Edition, file))
                : QueryResult<TableAnswer>.Found(answer, this.Ground(GroundingTier.Normative, located.Edition, file));
        }
    }
}
