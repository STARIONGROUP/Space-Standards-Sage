// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;

    using DocumentFormat.OpenXml;
    using DocumentFormat.OpenXml.Packaging;
    using DocumentFormat.OpenXml.Vml;
    using DocumentFormat.OpenXml.Wordprocessing;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Sources;
    using StandardsSage.Knowledge.Sources.Ecss;

    using static StandardsSage.Knowledge.Tests.SyntheticWord;

    [TestFixture]
    public class WordReaderTests
    {
        private DirectoryInfo folder = null!;

        [SetUp]
        public void SetUp() =>
            this.folder = Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"standards-sage-word-{Guid.NewGuid():N}"));

        [TearDown]
        public void TearDown() => this.folder.Delete(recursive: true);

        [Test]
        public void A_table_has_its_rows_and_its_merged_cells()
        {
            var table = this.Content(new SyntheticWord()
                .Paragraph("Normal", "Before.")
                .Table(
                    Header("Part", "Colour", "Size"),
                    Row(Cell("Lever", merge: MergedCellValues.Restart), Cell("Blue", columns: 2)),
                    Row(Cell(string.Empty, merge: MergedCellValues.Continue), Cell("Red"), Cell("Large")))
                .Paragraph("Normal", "After.")).Tables.Single();

            Assert.Multiple(() =>
            {
                Assert.That((table.Start, table.End, table.IsIncomplete), Is.EqualTo((1, 8, false)));
                Assert.That(table.Rows.Select(row => row.IsHeader), Is.EqualTo(new[] { true, false, false }));
                Assert.That(
                    table.Rows.Skip(1).Select(row => string.Join('|', row.Cells.Select(cell => $"{cell.Text} {cell.Columns}x{cell.Rows}"))),
                    Is.EqualTo(new[] { "Lever x2|Blue 2x", "Red x|Large x" }));
            });
        }

        [Test]
        public void A_row_that_starts_further_on_stays_below_its_headings()
        {
            var row = Row("Blue", "Large");
            row.PrependChild(new TableRowProperties(new GridBefore { Val = 1 }));

            var table = this.Content(new SyntheticWord().Table(Header("Part", "Colour", "Size"), row)).Tables.Single();

            Assert.That(StandardsSage.Knowledge.Query.TableGrid.Of(table.Rows), Is.EqualTo(new[] { new[] { "Part", "Colour", "Size" }, [string.Empty, "Blue", "Large"] }));
        }

        [Test]
        public void What_is_raised_or_lowered_in_a_cell_keeps_its_meaning()
        {
            static Run At(string text, VerticalPositionValues height) =>
                new(new RunProperties(new VerticalTextAlignment { Val = height }), new Text(text) { Space = DocumentFormat.OpenXml.SpaceProcessingModeValues.Preserve });

            var content = this.Content(new SyntheticWord().Table(Row(
                Cell(new Paragraph(Run("10"), At("-6", VerticalPositionValues.Superscript), Run(" m"))),
                Cell(new Paragraph(Run("V"), At("max", VerticalPositionValues.Subscript))),
                Cell(new Paragraph(Run("1"), At("st", VerticalPositionValues.Superscript))))));

            Assert.Multiple(() =>
            {
                Assert.That(content.Tables.Single().Rows[0].Cells.Select(cell => cell.Text), Is.EqualTo(new[] { "10\u207B\u2076 m", "V_max", "1st" }));
                Assert.That(content.Paragraphs[0].Text, Is.EqualTo("10-6 m"), "a paragraph is compared with the text of the EARM");
            });
        }

        [Test]
        public void A_symbol_is_read_and_what_has_no_text_is_marked_in_a_table()
        {
            var table = this.Content(new SyntheticWord().Table(Row(
                Cell(new Paragraph(new Run(new SymbolChar { Font = "Symbol", Char = "F0A3" }), Run(" 5"))),
                Cell(new Paragraph(new Run(new SymbolChar { Font = "Unheard of", Char = "F041" }))),
                Cell(new Paragraph(new Run(new EmbeddedObject()))),
                Cell(new Paragraph(new DocumentFormat.OpenXml.Math.OfficeMath(new DocumentFormat.OpenXml.Math.Run(new DocumentFormat.OpenXml.Math.Text("a = b"))))),
                Cell(new Paragraph(new DocumentFormat.OpenXml.Math.OfficeMath(new DocumentFormat.OpenXml.Math.Fraction())))))).Tables.Single();

            Assert.Multiple(() =>
            {
                Assert.That(table.Rows[0].Cells.Select(cell => cell.Text), Is.EqualTo(new[] { "\u2264 5", "[symbol]", "[object]", "a = b", "[formula]" }));
                Assert.That(table.IsIncomplete, Is.True);
            });
        }

        [TestCaseSource(nameof(Drawings))]
        public void A_drawing_in_a_cell_is_marked_unless_it_is_one_line(OpenXmlElement drawing, string expected)
        {
            var table = this.Content(new SyntheticWord().Table(Row(Cell(new Paragraph(new Run(drawing))), Cell("Red")))).Tables.Single();

            Assert.That((table.Rows[0].Cells[0].Text, table.IsIncomplete), Is.EqualTo((expected, expected.Length > 0)));
        }

        [Test]
        public void A_table_in_a_cell_is_text_of_that_cell()
        {
            var table = this.Content(new SyntheticWord().Table(Row(Cell(new Table(Row("Lever", "Blue"))), Cell("Red")))).Tables.Single();

            Assert.That(table.Rows.Single().Cells.Select(cell => cell.Text), Is.EqualTo(new[] { "Lever\nBlue", "Red" }));
        }

        [Test]
        public void A_symbol_that_is_not_known_makes_a_table_incomplete()
        {
            var table = this.Content(new SyntheticWord().Table(Row(Cell(new Paragraph(new Run(new SymbolChar { Font = "Unheard of", Char = "F041" }))), Cell("Red")))).Tables.Single();

            Assert.That(table.IsIncomplete, Is.True);
        }

        [Test]
        public void A_paragraph_has_the_key_of_its_style_and_its_text()
        {
            var read = this.Read(new SyntheticWord()
                .Paragraph("ECSS_IEPUID", " ECSS-X-ST-10_01 ")
                .Paragraph("require:level1", Run("The gizmo"), new Run(new Break()), new Run(new TabChar()), Run("is"), new Run(new NoBreakHyphen()), Run("blue."))
                .Paragraph("a", "  ")
                .Add(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "NOTE1" }), Run("Without a name.")))
                .Add(new Paragraph(Run("Without a style."))));

            Assert.That(read, Is.EqualTo(new[]
            {
                new WordParagraph("ecssiepuid", "ECSS-X-ST-10_01", false),
                new WordParagraph("requirelevel1", "The gizmo\n\tis\u2011blue.", false),
                new WordParagraph("note1", "Without a name.", false),
                new WordParagraph(string.Empty, "Without a style.", false),
            }));
        }

        [Test]
        public void What_plain_text_leaves_out_is_there_as_it_was_written()
        {
            static DocumentFormat.OpenXml.Math.OfficeMath Formula(OpenXmlElement content) => new(content);

            var raised = Run("3");
            raised.RunProperties = new RunProperties(new VerticalTextAlignment { Val = VerticalPositionValues.Superscript });

            var read = this.Content(new SyntheticWord()
                .Paragraph("Normal", Formula(new DocumentFormat.OpenXml.Math.Fraction()))
                .Paragraph("Normal", Run("kg per m"), raised)
                .Paragraph("Normal", Formula(new DocumentFormat.OpenXml.Math.Fraction()))
                .Paragraph("Normal", Formula(new DocumentFormat.OpenXml.Math.Run(new DocumentFormat.OpenXml.Math.Text("a+b"))))
                .Paragraph("Normal", "plain")
                .Paragraph("Normal", string.Empty)).Paragraphs;

            Assert.That(
                read.Select(paragraph => (paragraph.Text, paragraph.Written, paragraph.Below)),
                Is.EqualTo(new[] { ("kg per m3", "kg per m³", "[formula]\na+b"), ("plain", (string?)null, (string?)null) }));
        }

        [Test]
        public void A_paragraph_says_that_its_numbering_is_off()
        {
            static ParagraphProperties Numbering(int number) => new(new NumberingProperties(new NumberingId { Val = number }));

            var read = this.Content(new SyntheticWord()
                .Add(new Paragraph(Numbering(0), Run("off")))
                .Add(new Paragraph(Numbering(4), Run("on")))
                .Paragraph("Normal", "by its style")).Paragraphs;

            Assert.That(read.Select(paragraph => paragraph.IsUnnumbered), Is.EqualTo(new[] { true, false, false }));
        }

        [Test]
        public void A_numbered_heading_without_text_is_kept_because_word_counts_it()
        {
            var deleted = new SyntheticWord();
            var read = this.Read(deleted
                .Paragraph("heading 2", "  ")
                .Paragraph("Annex1", string.Empty)
                .Paragraph("heading 0", string.Empty)
                .Paragraph("a", string.Empty)
                .Add(WithDeletedEnd(deleted.Make("heading 3"))));

            Assert.That(
                read.Select(paragraph => (paragraph.Style, paragraph.Text)),
                Is.EqualTo(new[] { ("heading2", string.Empty), ("annex1", string.Empty) }),
                "one whose end was deleted too is gone");
        }

        [Test]
        public void Tracked_changes_are_accepted()
        {
            var joined = new SyntheticWord();
            var first = WithDeletedEnd(joined.Make("a", Run("The gizmo ")));

            var read = this.Read(joined
                .Paragraph("a", Run("The "), new DeletedRun(new Run(new DeletedText("old "))), new InsertedRun(Run("new ")), Run("wibble"), new MoveFromRun(Run(" gone")))
                .Add(first)
                .Paragraph("b", "is blue.")
                .Add(new Table(
                    new TableRow(new TableRowProperties(new Deleted { Id = "2" }), new TableCell(new Paragraph(Run("a deleted row")))),
                    new TableRow(new TableCell(new Paragraph(Run("a row")))))));

            Assert.That(
                read.Select(paragraph => (paragraph.Style, paragraph.Text)),
                Is.EqualTo(new[] { ("a", "The new wibble"), ("b", "The gizmo is blue."), (string.Empty, "a row") }),
                "joined paragraphs have the style of the last one, as in Word");
        }

        [Test]
        public void Text_whose_paragraph_end_was_deleted_joins_nothing_across_the_edge_of_a_table_or_the_end()
        {
            var word = new SyntheticWord();

            var read = this.Read(word
                .Add(WithDeletedEnd(word.Make("a", Run("The gizmo is blue."))))
                .Add(new Table(new TableRow(
                    new TableCell(WithDeletedEnd(word.Make("a", Run("One cell.")))),
                    new TableCell(new Paragraph(Run("Another cell."))))))
                .Add(WithDeletedEnd(word.Make(
                    "a", Run("The wibble "), new Run(new Picture(new Shape(new TextBox(new TextBoxContent(new Paragraph(Run("In the box."))))))))))
                .Paragraph("b", "is red.")
                .Add(WithDeletedEnd(word.Make("a", Run("The end.")))));

            Assert.That(read, Is.EqualTo(new[]
            {
                new WordParagraph("a", "The gizmo is blue.", false),
                new WordParagraph("a", "One cell.", true),
                new WordParagraph(string.Empty, "Another cell.", true),
                new WordParagraph(string.Empty, "In the box.", false),
                new WordParagraph("b", "The wibble is red.", false),
                new WordParagraph("a", "The end.", false),
            }));
        }

        [Test]
        public void A_text_box_that_is_written_twice_is_read_once()
        {
            const string Box = """
                <w:r xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"
                     xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
                     xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing"
                     xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"
                     xmlns:wps="http://schemas.microsoft.com/office/word/2010/wordprocessingShape"
                     xmlns:v="urn:schemas-microsoft-com:vml">
                  <mc:AlternateContent>
                    <mc:Choice Requires="wps"><w:drawing><wp:inline><a:graphic>
                      <a:graphicData uri="http://schemas.microsoft.com/office/word/2010/wordprocessingShape"><wps:wsp><wps:txbx>
                        <w:txbxContent><w:p><w:r><w:t>In the box.</w:t></w:r></w:p></w:txbxContent>
                      </wps:txbx></wps:wsp></a:graphicData>
                    </a:graphic></wp:inline></w:drawing></mc:Choice>
                    <mc:Fallback><w:pict><v:shape><v:textbox>
                      <w:txbxContent><w:p><w:r><w:t>In the box.</w:t></w:r></w:p></w:txbxContent>
                    </v:textbox></v:shape></w:pict></mc:Fallback>
                  </mc:AlternateContent>
                </w:r>
                """;

            var read = this.Read(new SyntheticWord().Paragraph("a", Run("Around it."), new Run(Box)));

            Assert.That(read.Select(paragraph => paragraph.Text), Is.EqualTo(new[] { "Around it.", "In the box." }));
        }

        [Test]
        public void A_field_gives_what_it_shows_and_not_its_instruction()
        {
            var read = this.Read(new SyntheticWord()
                .Paragraph(
                    "a",
                    Run("See "),
                    Field(FieldCharValues.Begin),
                    Run("REF one "),
                    Field(FieldCharValues.Begin),
                    Run("PAGE"),
                    Field(FieldCharValues.Separate),
                    Run("9"),
                    Field(FieldCharValues.End),
                    Field(FieldCharValues.Separate),
                    Run("5.1"),
                    Field(FieldCharValues.End),
                    Run("."))
                .Paragraph("a", Field(FieldCharValues.Begin), Run("damaged"))
                .Paragraph("a", "The next one is there."));

            Assert.That(read.Select(paragraph => paragraph.Text), Is.EqualTo(new[] { "See 5.1.", "The next one is there." }));
        }

        [Test]
        public void Text_in_a_table_is_marked_and_a_text_box_follows_the_paragraph_it_is_in()
        {
            var read = this.Read(new SyntheticWord()
                .Paragraph("a", Run("Around it."), new Run(new Picture(new Shape(new TextBox(new TextBoxContent(new Paragraph(Run("In the box."))))))))
                .Add(new Table(new TableRow(new TableCell(new Paragraph(Run("In a cell.")))))));

            Assert.That(
                read.Select(paragraph => (paragraph.Text, paragraph.IsInTable)),
                Is.EqualTo(new[] { ("Around it.", false), ("In the box.", false), ("In a cell.", true) }));
        }

        [Test]
        public void A_file_that_is_no_word_file_is_refused()
        {
            var text = new FileInfo(System.IO.Path.Combine(this.folder.FullName, "text.docx"));
            File.WriteAllText(text.FullName, "not a package");
            var empty = new FileInfo(System.IO.Path.Combine(this.folder.FullName, "empty.docx"));

            using (var document = WordprocessingDocument.Create(empty.FullName, WordprocessingDocumentType.Document))
            {
                document.AddMainDocumentPart();
            }

            var bodiless = new FileInfo(System.IO.Path.Combine(this.folder.FullName, "bodiless.docx"));

            using (var document = WordprocessingDocument.Create(bodiless.FullName, WordprocessingDocumentType.Document))
            {
                document.AddMainDocumentPart().Document = new Document();
            }

            var partless = new SyntheticWord().Paragraph("a", "The gizmo is blue.").Save(System.IO.Path.Combine(this.folder.FullName, "partless.docx"));

            using (var archive = ZipFile.Open(partless.FullName, ZipArchiveMode.Update))
            {
                archive.GetEntry("word/document.xml")!.Delete();
            }

            var cut = new SyntheticWord().Paragraph("a", "The gizmo is blue.").Save(System.IO.Path.Combine(this.folder.FullName, "cut.docx"));

            using (var archive = ZipFile.Open(cut.FullName, ZipArchiveMode.Update))
            {
                using var part = archive.GetEntry("word/document.xml")!.Open();
                part.SetLength(part.Length / 2);
            }

            Assert.Multiple(() =>
            {
                Assert.That(() => new WordReader().Read(cut), Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("'cut.docx'"));
                Assert.That(() => new WordReader().Read(text), Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("'text.docx'"));
                Assert.That(() => new WordReader().Read(empty), Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("'empty.docx'"));
                Assert.That(() => new WordReader().Read(bodiless), Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("'bodiless.docx' holds no document"));
                Assert.That(() => new WordReader().Read(partless), Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("'partless.docx'"));
            });
        }

        private static IEnumerable<TestCaseData> Drawings()
        {
            yield return new TestCaseData(new Picture(new Line()), string.Empty).SetArgDisplayNames("one line");
            yield return new TestCaseData(new Picture(new Line(), new Line()), "[picture]").SetArgDisplayNames("two lines");
            yield return new TestCaseData(new Picture(new Shape(new ImageData())), "[picture]").SetArgDisplayNames("an image");
            yield return new TestCaseData(new EmbeddedObject(new Shape(new ImageData()), Ole("Equation.3")), "[formula]").SetArgDisplayNames("an equation");
            yield return new TestCaseData(new EmbeddedObject(new Shape(new ImageData()), Ole("Visio.Drawing.11")), "[object]").SetArgDisplayNames("another object");

            static OpenXmlElement Ole(string program) => new DocumentFormat.OpenXml.Vml.Office.OleObject { ProgId = program };
        }

        private static Paragraph WithDeletedEnd(Paragraph paragraph)
        {
            paragraph.ParagraphProperties!.ParagraphMarkRunProperties = new ParagraphMarkRunProperties(new Deleted { Id = "1" });

            return paragraph;
        }

        private IReadOnlyList<WordParagraph> Read(SyntheticWord word) => this.Content(word).Paragraphs;

        private WordContent Content(SyntheticWord word) =>
            new WordReader().Read(word.Save(System.IO.Path.Combine(this.folder.FullName, "file.docx")));
    }
}
