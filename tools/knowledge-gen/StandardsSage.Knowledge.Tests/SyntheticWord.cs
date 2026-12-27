// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using DocumentFormat.OpenXml;
    using DocumentFormat.OpenXml.Packaging;
    using DocumentFormat.OpenXml.Wordprocessing;

    /// <summary>
    /// Writes a Word file with invented text, in the styles that ECSS uses.
    /// </summary>
    internal sealed class SyntheticWord
    {
        private readonly List<OpenXmlElement> content = [];
        private readonly List<string> styles = [];

        public static Run Run(string text) => new(new Text(text) { Space = SpaceProcessingModeValues.Preserve });

        public static Run Field(FieldCharValues type) => new(new FieldChar { FieldCharType = type });

        /// <summary>Makes a row.</summary>
        /// <param name="cells">Its cells.</param>
        /// <returns>The row.</returns>
        public static TableRow Row(params TableCell[] cells) => new(cells);

        /// <summary>Makes a row that repeats on every page.</summary>
        /// <param name="texts">The text of each cell.</param>
        /// <returns>The row.</returns>
        public static TableRow Header(params string[] texts) =>
            new([new TableRowProperties(new TableHeader()), .. texts.Select(text => Cell(text))]);

        /// <summary>Makes a row of cells with a text.</summary>
        /// <param name="texts">The text of each cell.</param>
        /// <returns>The row.</returns>
        public static TableRow Row(params string[] texts) => new(texts.Select(text => Cell(text)));

        /// <summary>Makes a cell.</summary>
        /// <param name="text">Its text.</param>
        /// <param name="columns">How many columns it covers.</param>
        /// <param name="merge">Whether it starts a cell over several rows, or goes on with one.</param>
        /// <returns>The cell.</returns>
        public static TableCell Cell(string text, int columns = 1, MergedCellValues? merge = null) =>
            Cell(new Paragraph(Run(text)), columns, merge);

        /// <summary>Makes a cell.</summary>
        /// <param name="content">What is in it.</param>
        /// <param name="columns">How many columns it covers.</param>
        /// <param name="merge">Whether it starts a cell over several rows, or goes on with one.</param>
        /// <returns>The cell.</returns>
        public static TableCell Cell(OpenXmlElement content, int columns = 1, MergedCellValues? merge = null)
        {
            var properties = new TableCellProperties();

            if (columns > 1)
            {
                properties.Append(new GridSpan { Val = columns });
            }

            if (merge is { } value)
            {
                properties.Append(new VerticalMerge { Val = value });
            }

            return new TableCell(properties, content);
        }

        /// <summary>Adds a table.</summary>
        /// <param name="rows">Its rows.</param>
        /// <returns>This.</returns>
        public SyntheticWord Table(params TableRow[] rows) => this.Add(new Table(rows));

        public SyntheticWord Paragraph(string style, string text) => this.Paragraph(style, Run(text));

        public SyntheticWord Paragraph(string style, params OpenXmlElement[] parts) => this.Add(this.Make(style, parts));

        public SyntheticWord Add(OpenXmlElement element)
        {
            this.content.Add(element);

            return this;
        }

        public Paragraph Make(string style, params OpenXmlElement[] parts)
        {
            if (!this.styles.Contains(style))
            {
                this.styles.Add(style);
            }

            // The identifier says nothing, as in a file that was written in another language.
            var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = $"S{this.styles.IndexOf(style)}" }));
            paragraph.Append(parts);

            return paragraph;
        }

        public FileInfo Save(string path)
        {
            using (var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document))
            {
                var main = document.AddMainDocumentPart();
                main.Document = new Document(new Body(this.content.Select(element => element.CloneNode(true))));
                main.AddNewPart<StyleDefinitionsPart>().Styles = new Styles(this.styles.Select((name, index) =>
                    new Style(new StyleName { Val = name }) { Type = StyleValues.Paragraph, StyleId = $"S{index}" }));
            }

            return new FileInfo(path);
        }
    }
}
