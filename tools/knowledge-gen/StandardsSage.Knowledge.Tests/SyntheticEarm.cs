// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using DocumentFormat.OpenXml;
    using DocumentFormat.OpenXml.Packaging;
    using DocumentFormat.OpenXml.Spreadsheet;

    /// <summary>
    /// Builds a workbook with the sheets and headers of an EARM export and invented content, so that no
    /// test needs the text of a standard.
    /// </summary>
    internal sealed class SyntheticEarm
    {
        /// <summary>The headers of a data sheet, written as ECSS writes them.</summary>
        public static readonly IReadOnlyList<string> Headers =
        [
            "ECSS Source Reference", "DOORS Project", "ECSS Req. Identifier", "Type", "IE PUID", "RCM Version",
            "ECSS Change Status", "Original requirement", "Text of Note of Original requirement",
            "4. Applicability\n(A/M/D/N)", "5. Modified or New requirement\n(full text)",
            "6. Justification\n(only in case of M, D or N in colum 4)",
        ];

        private readonly List<(string Name, IReadOnlyList<IReadOnlyList<string?>> Rows)> sheets = [];

        /// <summary>Gets a value indicating whether the text is written in the cells rather than as shared strings.</summary>
        public bool Inline { get; init; }

        /// <summary>A workbook with one requirement on each data sheet.</summary>
        /// <returns>The builder.</returns>
        public static SyntheticEarm Small() => new SyntheticEarm()
            .DataSheet("Current DOORS1.0", Row("ECSS-X-ST-10C Rev.1", "5.1a", "ECSS-X-ST-10_0001", "The gizmo is blue."))
            .DataSheet("Superseded DOORS1.0", Row("ECSS-X-ST-10C", "5.1a", "ECSS-X-ST-10_0001", "The gizmo is red.", project: "ECSS - Superseded v1.0"));

        /// <summary>The cells of one requirement.</summary>
        /// <param name="standard">The standard.</param>
        /// <param name="number">The requirement number.</param>
        /// <param name="sourceId">The identifier.</param>
        /// <param name="text">The text.</param>
        /// <param name="notes">The notes.</param>
        /// <param name="project">The project, which gives the status of the standard.</param>
        /// <param name="type">The type.</param>
        /// <param name="change">The change status.</param>
        /// <returns>The cells, in the order of <see cref="Headers"/>.</returns>
        public static IReadOnlyList<string?> Row(
            string? standard, string? number, string? sourceId, string? text, string? notes = null,
            string? project = "ECSS - Current v1.0", string? type = "Requirement", string? change = "Created") =>
            [standard, project, number, type, sourceId, "1", change, text, notes, null, null, null];

        /// <summary>Adds a sheet with a title, the header and rows.</summary>
        /// <param name="name">The name of the sheet.</param>
        /// <param name="rows">The rows.</param>
        /// <returns>This builder.</returns>
        public SyntheticEarm DataSheet(string name, params IReadOnlyList<string?>[] rows) =>
            this.Sheet(name, [["EARM"], Headers, .. rows]);

        /// <summary>Adds a sheet with exactly these rows.</summary>
        /// <param name="name">The name of the sheet.</param>
        /// <param name="rows">The rows, from the first.</param>
        /// <returns>This builder.</returns>
        public SyntheticEarm Sheet(string name, params IReadOnlyList<string?>[] rows)
        {
            this.sheets.Add((name, rows));

            return this;
        }

        /// <summary>Writes the workbook.</summary>
        /// <param name="path">The file to write.</param>
        /// <returns>The file.</returns>
        public FileInfo Save(string path)
        {
            using (var document = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook))
            {
                var workbook = document.AddWorkbookPart();
                var strings = new SharedStringTable();
                var list = new Sheets();

                foreach (var (name, rows) in this.sheets)
                {
                    var part = workbook.AddNewPart<WorksheetPart>();
                    part.Worksheet = new Worksheet(new SheetData(
                        rows.Select((cells, index) => this.Render(cells, (uint)index + 1, strings))));
                    list.Append(new Sheet
                    {
                        Name = name,
                        SheetId = (uint)list.Count() + 1,
                        Id = workbook.GetIdOfPart(part),
                    });
                }

                workbook.AddNewPart<SharedStringTablePart>().SharedStringTable = strings;
                workbook.Workbook = new Workbook(list);
            }

            return new FileInfo(path);
        }

        private Row Render(IReadOnlyList<string?> cells, uint number, SharedStringTable strings)
        {
            var row = new Row { RowIndex = number };

            for (var column = 0; column < cells.Count; column++)
            {
                if (cells[column] is not { } text)
                {
                    continue;
                }

                var cell = new Cell { CellReference = $"{(char)('A' + column)}{number}" };

                if (this.Inline)
                {
                    cell.DataType = CellValues.InlineString;
                    cell.InlineString = new InlineString(Preserved(text));
                }
                else
                {
                    cell.DataType = CellValues.SharedString;
                    cell.CellValue = new CellValue(strings.Count());

                    // In two runs, as Excel stores a text that is partly formatted.
                    var middle = text.Length / 2;
                    strings.Append(new SharedStringItem(
                        new Run(Preserved(text[..middle])), new Run(Preserved(text[middle..]))));
                }

                row.Append(cell);
            }

            return row;
        }

        private static Text Preserved(string text) => new(text) { Space = SpaceProcessingModeValues.Preserve };
    }
}
