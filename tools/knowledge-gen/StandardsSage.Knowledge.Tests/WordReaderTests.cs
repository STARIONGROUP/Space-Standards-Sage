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

        private static Paragraph WithDeletedEnd(Paragraph paragraph)
        {
            paragraph.ParagraphProperties!.ParagraphMarkRunProperties = new ParagraphMarkRunProperties(new Deleted { Id = "1" });

            return paragraph;
        }

        private IReadOnlyList<WordParagraph> Read(SyntheticWord word) =>
            new WordReader().Read(word.Save(System.IO.Path.Combine(this.folder.FullName, "file.docx")));
    }
}
