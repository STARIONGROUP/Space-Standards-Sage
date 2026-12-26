// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Xml;

    using DocumentFormat.OpenXml;
    using DocumentFormat.OpenXml.Packaging;
    using DocumentFormat.OpenXml.Spreadsheet;

    /// <summary>
    /// Reads an EARM workbook through the Open XML SDK.
    /// </summary>
    /// <remarks>
    /// The exports differ in their sheets: those since DOORS database v1.0 have one for the current and one for
    /// the superseded standards, under another name each time, and earlier ones have both on one sheet. So a
    /// data sheet is any sheet with the header on its second row, and whether a standard is current is read
    /// from the row, in the column "DOORS Project". Columns are found by the text of their header, never by
    /// their position.
    /// </remarks>
    public sealed class EarmReader : IEarmReader
    {
        /// <summary>The row that holds the header; the first holds a title.</summary>
        private const int HeaderRow = 2;

        /// <summary>The header of the column with the standard.</summary>
        private const string Standard = "ECSS Source Reference";

        /// <summary>The header of the column that says whether the standard is current, such as "ECSS - Current v1.0".</summary>
        private const string Project = "DOORS Project";

        /// <summary>The header of the column with the requirement number.</summary>
        private const string Number = "ECSS Req. Identifier";

        /// <summary>The header of the column with the type.</summary>
        private const string Type = "Type";

        /// <summary>The header of the column with ECSS's own identifier.</summary>
        private const string SourceId = "IE PUID";

        /// <summary>The header of the column with the version of the requirement.</summary>
        private const string Version = "RCM Version";

        /// <summary>The header of the column with the change status.</summary>
        private const string ChangeStatus = "ECSS Change Status";

        /// <summary>The header of the column with the text.</summary>
        private const string Text = "Original requirement";

        /// <summary>The header of the column with the notes.</summary>
        private const string Notes = "Text of Note of Original requirement";

        /// <summary>Every header the reader needs.</summary>
        private static readonly string[] Headers =
            [Standard, Project, Number, Type, SourceId, Version, ChangeStatus, Text, Notes];

        /// <summary>Checks that the workbook has the sheets and columns the reader needs, without reading the data.</summary>
        /// <param name="workbook">The workbook.</param>
        /// <exception cref="SourceRefusedException">It is not a workbook, or a sheet or column is missing.</exception>
        public void Check(FileInfo workbook)
        {
            ArgumentNullException.ThrowIfNull(workbook);

            using var stream = Open(workbook);
            using var document = OpenDocument(stream, workbook);

            FindDataSheets(document, SharedStrings(document));
        }

        /// <summary>
        /// Reads every row of the data sheets that holds something, in the order of the workbook.
        /// </summary>
        /// <param name="workbook">The workbook.</param>
        /// <returns>The rows, read while they are enumerated.</returns>
        /// <exception cref="SourceRefusedException">
        /// While enumerating: it is not a workbook, a sheet or column is missing, or a row does not say whether
        /// its standard is current.
        /// </exception>
        public IEnumerable<EarmRow> Read(FileInfo workbook)
        {
            ArgumentNullException.ThrowIfNull(workbook);

            return ReadRows(workbook);
        }

        /// <summary>Reads the rows of both data sheets.</summary>
        /// <param name="workbook">The workbook.</param>
        /// <returns>The rows.</returns>
        private static IEnumerable<EarmRow> ReadRows(FileInfo workbook)
        {
            using var stream = Open(workbook);
            using var document = OpenDocument(stream, workbook);

            var strings = SharedStrings(document);

            foreach (var sheet in FindDataSheets(document, strings))
            {
                foreach (var (number, cells) in Rows(sheet.Part, strings))
                {
                    if (number <= HeaderRow || cells.Count == 0)
                    {
                        continue;
                    }

                    string? Cell(string header) => cells.GetValueOrDefault(sheet.Columns[header]);

                    yield return new EarmRow
                    {
                        Sheet = sheet.Name,
                        RowNumber = number,
                        Status = Status(Cell(Project), sheet.Name, number),
                        Standard = Cell(Standard),
                        Number = Cell(Number),
                        Type = Cell(Type),
                        SourceId = Cell(SourceId),
                        Version = Cell(Version),
                        ChangeStatus = Cell(ChangeStatus),
                        Text = Cell(Text),
                        Notes = Cell(Notes),
                    };
                }
            }
        }

        /// <summary>Opens the file, also while Excel has it open.</summary>
        /// <param name="workbook">The workbook.</param>
        /// <returns>The stream.</returns>
        private static FileStream Open(FileInfo workbook) =>
            new(workbook.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        /// <summary>Opens the workbook in the file.</summary>
        /// <param name="stream">The content of the file.</param>
        /// <param name="workbook">The file, for the message.</param>
        /// <returns>The document.</returns>
        /// <exception cref="SourceRefusedException">The file is not an Excel workbook.</exception>
        private static SpreadsheetDocument OpenDocument(Stream stream, FileInfo workbook)
        {
            try
            {
                var document = SpreadsheetDocument.Open(stream, isEditable: false);

                if (document.WorkbookPart?.Workbook?.Sheets is not null)
                {
                    return document;
                }

                document.Dispose();
            }
            catch (Exception exception) when (
                exception is OpenXmlPackageException or FileFormatException or InvalidDataException or XmlException)
            {
                throw new SourceRefusedException(
                    $"'{workbook.Name}' cannot be read as an Excel workbook (.xlsx); it can be damaged, encrypted or "
                    + "of another format",
                    exception);
            }

            throw new SourceRefusedException($"'{workbook.Name}' is not an Excel workbook (.xlsx)");
        }

        /// <summary>Finds the data sheets, in the order of the workbook.</summary>
        /// <param name="document">The workbook.</param>
        /// <param name="strings">Its shared strings.</param>
        /// <returns>Each data sheet with the column of every header.</returns>
        /// <exception cref="SourceRefusedException">There is none, or one misses a column.</exception>
        private static List<DataSheet> FindDataSheets(SpreadsheetDocument document, IReadOnlyList<string> strings)
        {
            var workbook = document.WorkbookPart!;
            var names = new List<string>();
            var found = new List<DataSheet>();

            foreach (var sheet in workbook.Workbook!.Sheets!.Elements<Sheet>())
            {
                if (sheet.Id?.Value is not { } id || !workbook.TryGetPartById(id, out var any) || any is not WorksheetPart part)
                {
                    continue;
                }

                var name = sheet.Name?.Value ?? string.Empty;
                var columns = Columns(part, strings);
                var missing = Headers.Where(header => !columns.ContainsKey(header)).ToList();

                names.Add(name);

                // A sheet with most of the header is a data sheet too. Leaving it out would lose its
                // requirements without a word.
                if (missing.Count > Headers.Length / 2)
                {
                    continue;
                }

                if (missing.Count > 0)
                {
                    throw new SourceRefusedException(
                        $"sheet '{name}' has no column {Quoted(missing)} in its header on row {HeaderRow}");
                }

                found.Add(new DataSheet(name, part, columns));
            }

            return found.Count > 0
                ? found
                : throw new SourceRefusedException(
                    $"the workbook has no sheet with the header of an EARM export on row {HeaderRow}; it has {Quoted(names)}");
        }

        /// <summary>Reads whether a row's standard is current.</summary>
        /// <param name="project">The text of the row's "DOORS Project" cell.</param>
        /// <param name="sheet">The sheet, for the message.</param>
        /// <param name="number">The row, for the message.</param>
        /// <returns>The status.</returns>
        /// <exception cref="SourceRefusedException">The cell says neither current nor superseded.</exception>
        private static EarmStatus Status(string? project, string sheet, int number)
        {
            foreach (var status in Enum.GetValues<EarmStatus>())
            {
                if (project?.Contains(status.ToString(), StringComparison.OrdinalIgnoreCase) == true)
                {
                    return status;
                }
            }

            throw new SourceRefusedException(
                $"row {number} of sheet '{sheet}' does not say in column '{Project}' whether its standard is current or superseded");
        }

        /// <summary>Lists names for a message.</summary>
        /// <param name="names">The names.</param>
        /// <returns>The names in quotes, with commas between them.</returns>
        private static string Quoted(IEnumerable<string> names) => string.Join(", ", names.Select(name => $"'{name}'"));

        /// <summary>Reads the header of a sheet.</summary>
        /// <param name="part">The sheet.</param>
        /// <param name="strings">The workbook's shared strings.</param>
        /// <returns>The column of each header, by its text with every run of white space as one space.</returns>
        private static Dictionary<string, string> Columns(WorksheetPart part, IReadOnlyList<string> strings)
        {
            var columns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var header = Rows(part, strings).TakeWhile(row => row.Number <= HeaderRow).LastOrDefault(row => row.Number == HeaderRow);

            foreach (var (column, text) in header.Cells ?? [])
            {
                columns.TryAdd(string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), column);
            }

            return columns;
        }

        /// <summary>Reads the rows of a sheet one by one, since a sheet can hold tens of thousands.</summary>
        /// <param name="part">The sheet.</param>
        /// <param name="strings">The workbook's shared strings.</param>
        /// <returns>The number of each row, and the text of its cells that are not empty by the letters of their column.</returns>
        private static IEnumerable<(int Number, Dictionary<string, string> Cells)> Rows(
            WorksheetPart part, IReadOnlyList<string> strings)
        {
            using var reader = OpenXmlReader.Create(part);

            var number = 0;

            while (reader.Read())
            {
                if (reader.ElementType != typeof(Row) || !reader.IsStartElement)
                {
                    continue;
                }

                var row = (Row)reader.LoadCurrentElement()!;
                var cells = new Dictionary<string, string>(StringComparer.Ordinal);

                // The number is optional in the file format: without one, the row follows the one before.
                number = row.RowIndex?.Value is { } index ? (int)index : number + 1;

                foreach (var cell in row.Elements<Cell>())
                {
                    if (cell.CellReference?.Value is { } reference && Content(cell, strings) is { Length: > 0 } text)
                    {
                        cells[reference.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9')] = text;
                    }
                }

                yield return (number, cells);
            }
        }

        /// <summary>Reads the text of a cell.</summary>
        /// <param name="cell">The cell.</param>
        /// <param name="strings">The workbook's shared strings.</param>
        /// <returns>The text, or <c>null</c> when the cell is empty.</returns>
        private static string? Content(Cell cell, IReadOnlyList<string> strings)
        {
            if (cell.InlineString is { } inline)
            {
                return PlainText(inline);
            }

            var value = cell.CellValue?.Text;

            return value is not null && cell.DataType?.Value == CellValues.SharedString
                ? strings[int.Parse(value, CultureInfo.InvariantCulture)]
                : value;
        }

        /// <summary>Reads the shared strings, which hold nearly all text of a workbook.</summary>
        /// <param name="document">The workbook.</param>
        /// <returns>The strings, by their index.</returns>
        private static List<string> SharedStrings(SpreadsheetDocument document)
        {
            var strings = new List<string>();

            if (document.WorkbookPart?.SharedStringTablePart is not { } part)
            {
                return strings;
            }

            using var reader = OpenXmlReader.Create(part);

            while (reader.Read())
            {
                if (reader.ElementType == typeof(SharedStringItem) && reader.IsStartElement)
                {
                    strings.Add(PlainText((SharedStringItem)reader.LoadCurrentElement()!));
                }
            }

            return strings;
        }

        /// <summary>Joins the runs of a text, leaving out the phonetic guides a cell can carry beside it.</summary>
        /// <param name="item">The text.</param>
        /// <returns>The text without its formatting.</returns>
        private static string PlainText(RstType item) =>
            item.Text is { } text
                ? text.Text
                : string.Concat(item.Elements<Run>().Select(run => run.Text?.Text));

        /// <summary>A data sheet of the workbook.</summary>
        /// <param name="Name">Its name.</param>
        /// <param name="Part">The sheet.</param>
        /// <param name="Columns">The letters of the column of each header.</param>
        private sealed record DataSheet(string Name, WorksheetPart Part, Dictionary<string, string> Columns);
    }
}
