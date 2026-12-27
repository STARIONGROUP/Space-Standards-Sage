// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using DocumentFormat.OpenXml.Wordprocessing;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    using static StandardsSage.Knowledge.Tests.SyntheticWord;

    /// <summary>
    /// Tests <see cref="WordTables"/> on synthetic Word files, read as the generator reads them.
    /// </summary>
    [TestFixture]
    public class WordTablesTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private DirectoryInfo home = null!;
        private SageLayout layout = null!;

        [SetUp]
        public void SetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-tables-{Guid.NewGuid():N}"));
            this.layout = new SageLayout(this.home);
        }

        [TearDown]
        public void TearDown() => this.home.Delete(recursive: true);

        [Test]
        public void A_table_has_the_caption_above_it_and_what_refers_to_it()
        {
            var tables = this.Read(
                Clause("Colours")
                    .Paragraph("require:level1", "The gizmo is as in Table 1-1.")
                    .Paragraph("caption", "Table 1\u20111: Colours of a\ngizmo")
                    .Table(Header("Part", "Colour"), Row("Lever", "Blue")),
                SyntheticRecord.Of("X_01", "The gizmo is as in Table 1-1.", "1"),
                SyntheticRecord.Of("X_02", "The wibble is as in Table 1-2, and as in Table 3 of ISO 12345.", "1"));
            var table = tables.Tables.Single();

            Assert.Multiple(() =>
            {
                Assert.That((table.Position, table.Kind, table.Number, table.Caption, table.Clause), Is.EqualTo((1, TableKind.Table, "1-1", "Colours of a gizmo", "1")));
                Assert.That(table.Rows.Select(row => (row.IsHeader, string.Join('|', row.Cells.Select(cell => cell.Text)))), Is.EqualTo(new[] { (true, "Part|Colour"), (false, "Lever|Blue") }));
                Assert.That((table.IsIncomplete, table.Follows), Is.EqualTo((false, (string?)null)));
                Assert.That(table.ReferredBy, Is.EqualTo(new[] { "X_01" }));
                Assert.That(tables.NotFound, Is.EqualTo(new[]
                {
                    new TableReference("X_02", TableKind.Table, "1-2", null), new TableReference("X_02", TableKind.Table, "3", "ISO 12345"),
                }));
            });
        }

        [Test]
        public void A_table_that_goes_on_is_one_table_without_its_repeated_headings()
        {
            var table = this.Read(
                Clause("Colours")
                    .Paragraph("caption", "Table 1-1: Colours").Table(Header("Part", "Colour"), Row("Lever", "Blue"))
                    .Paragraph("caption", "Table 1-1: Colours (continued)").Table(Header("Part", "Colour"), Row("Handle", "Red"))
                    .Paragraph("caption", "Table 1-1: Colours").Table(Header("Part", "Colour"), Row("Wheel", "Green"))).Tables.Single();

            Assert.That(table.Rows.Select(row => row.Cells[0].Text), Is.EqualTo(new[] { "Part", "Lever", "Handle", "Wheel" }));
        }

        [Test]
        public void Two_tables_with_the_same_number_are_both_kept()
        {
            var tables = this.Read(
                Clause("Colours")
                    .Paragraph("caption", "Table 1-1: Colours").Table(Row("Lever", "Blue"))
                    .Paragraph("caption", "Table 1-1: Shapes").Table(Row("Lever", "Round"))).Tables;

            Assert.That(tables.Select(table => (table.Position, table.Number, table.Caption)), Is.EqualTo(new[] { (1, "1-1", "Colours"), (2, "1-1", "Shapes") }));
        }

        [Test]
        public void What_is_left_of_a_deleted_table_goes_when_its_number_is_used_again()
        {
            var tables = this.Read(
                Clause("Colours")
                    .Paragraph("caption", "Table 1-1: <<deleted>>")
                    .Paragraph("caption", "Table 1-2: <<deleted>>")
                    .Paragraph("caption", "Table 1-1: Shapes").Table(Row("Lever", "Round"))).Tables;

            Assert.That(tables.Select(table => (table.Number, table.Caption)), Is.EqualTo(new[] { ("1-2", "<<deleted>>"), ("1-1", "Shapes") }));
        }

        [Test]
        public void A_figure_has_a_caption_below_it_and_rows_only_when_it_is_drawn_as_a_table()
        {
            var tables = this.Read(
                Clause("Colours")
                    .Table(Row("Header", "Data"), Row("2 bytes", "8 bytes"))
                    .Paragraph("caption", "Figure 1-1: Shape of a wibble")
                    .Paragraph("Normal", "A text.")
                    .Paragraph("caption", "Figure 1-2: Photo of a wibble")).Tables;

            Assert.That(
                tables.Select(table => (table.Kind, table.Number, table.Rows.Count, table.IsIncomplete)),
                Is.EqualTo(new[] { (TableKind.Figure, "1-1", 2, false), (TableKind.Figure, "1-2", 0, false) }));
        }

        [Test]
        public void A_picture_after_a_table_has_the_caption_below_it()
        {
            var picture = new Run(new Drawing(new DocumentFormat.OpenXml.Drawing.Wordprocessing.Inline(new DocumentFormat.OpenXml.Drawing.Blip())));
            var tables = this.Read(
                Clause("Colours")
                    .Table(Row("Lever", "Blue"))
                    .Paragraph("Normal", picture)
                    .Paragraph("caption", "Figure 1-1: Photo")).Tables;

            Assert.That(
                tables.Select(table => (table.Kind, table.Number, table.Rows.Count)),
                Is.EqualTo(new[] { (TableKind.Table, (string?)null, 1), (TableKind.Figure, "1-1", 0) }));
        }

        [Test]
        public void A_caption_can_be_two_paragraphs_above_its_table_or_right_below_it()
        {
            var above = this.Read(
                Clause("Colours")
                    .Paragraph("caption", "Table 1-1: Colours")
                    .Paragraph("Normal", "One.").Paragraph("Normal", "Two.")
                    .Table(Row("Lever", "Blue"))).Tables.Single();
            var below = this.Read(Clause("Colours").Table(Row("Lever", "Blue")).Paragraph("caption", "Table 1-1: Colours")).Tables.Single();

            Assert.Multiple(() =>
            {
                Assert.That((above.Number, above.Caption, above.Rows.Count, above.IsIncomplete), Is.EqualTo(("1-1", "Colours", 1, false)));
                Assert.That((below.Number, below.Caption, below.Rows.Count, below.IsIncomplete), Is.EqualTo(("1-1", "Colours", 1, false)));
            });
        }

        [Test]
        public void A_figure_that_is_drawn_as_two_tables_is_one_figure()
        {
            var figure = this.Read(
                Clause("Colours")
                    .Table(Row("Header", "Data")).Paragraph("caption", "Figure 1-1: Shape")
                    .Table(Row("Trailer", "Check")).Paragraph("caption", "Figure 1-1: Shape (continued)")).Tables.Single();

            Assert.That(
                (figure.Kind, figure.Number, figure.Caption, string.Join('|', figure.Rows.Select(row => row.Cells[0].Text))),
                Is.EqualTo((TableKind.Figure, "1-1", "Shape", "Header|Trailer")));
        }

        [Test]
        public void The_parts_of_a_table_are_one_table()
        {
            var table = this.Read(
                Clause("Colours")
                    .Paragraph("caption", "Table 1-1: Colours (part 1 of 2)").Table(Row("Lever", "Blue"))
                    .Paragraph("caption", "Table 1-1: Colours (part 2 of 2)").Table(Row("Handle", "Red"))).Tables.Single();

            Assert.That((table.Number, string.Join('|', table.Rows.Select(row => row.Cells[0].Text))), Is.EqualTo(("1-1", "Lever|Handle")));
        }

        [Test]
        public void A_caption_whose_table_is_a_picture_is_kept_as_incomplete()
        {
            var table = this.Read(
                Clause("Colours")
                    .Paragraph("caption", "Table 1-1: Colours")
                    .Paragraph("Normal", "One.").Paragraph("Normal", "Two.").Paragraph("Normal", "Three.")
                    .Table(Row("Something", "Else"))).Tables;

            Assert.That(
                table.Select(each => (each.Number, each.Rows.Count, each.IsIncomplete)).Order(),
                Is.EqualTo(new[] { ((string?)null, 1, false), ("1-1", 0, true) }));
        }

        [Test]
        public void A_table_without_a_caption_knows_the_requirement_it_stands_right_after()
        {
            var tables = this.Read(
                Clause("Colours")
                    .Paragraph("require:level1", "The gizmo has these colours.")
                    .Table(Row("Lever", "Blue"))
                    .Paragraph("Normal", "A text.")
                    .Table(Row("Handle", "Red")),
                SyntheticRecord.Of("X_01", "The gizmo has these colours.", "1")).Tables;

            Assert.That(tables.Select(table => (table.Number, table.Caption, table.Follows)), Is.EqualTo(new[] { ((string?)null, (string?)null, (string?)"X_01"), (null, null, null) }));
        }

        [Test]
        public void Word_numbers_the_tables_and_figures_of_each_annex()
        {
            var tables = this.Read(
                Clause("Colours")
                    .Paragraph("Annex1", "(normative) Wibble plan")
                    .Paragraph("Caption:Annex Table", "Colours").Table(Row("Lever", "Blue"))
                    .Paragraph("Caption:Annex Figure", "Shape")
                    .Paragraph("Caption:Annex Table", "Shapes").Table(Row("Lever", "Round"))
                    .Paragraph("Annex1", "(informative) Gizmo plan")
                    .Paragraph("Caption:Annex Table", "Sizes").Table(Row("Lever", "Large"))).Tables;

            Assert.That(
                tables.Select(table => (table.Kind, table.Number, table.Clause)),
                Is.EqualTo(new[] { (TableKind.Table, "A-1", "A"), (TableKind.Figure, "A-1", "A"), (TableKind.Table, "A-2", "A"), (TableKind.Table, "B-1", "B") }));
        }

        [Test]
        public void What_is_no_table_of_the_standard_is_left_out()
        {
            var tables = this.Read(
                new SyntheticWord()
                    .Table(Row("Issue", "Date"), Row("A", "2031"))
                    .Paragraph("heading 0", "Change log").Table(Row("Issue", "Change"), Row("A", "First"))
                    .Paragraph("heading 1", "Colours")
                    .Table(Row(string.Empty, " "))
                    .Table(Row("Only a frame"))
                    .Table(Row(string.Empty, "(1-1)"))
                    .Paragraph("heading 1", "Abbreviated terms").Table(Row("WBL", "wibble"), Row("GZM", "gizmo"))).Tables;

            Assert.That(tables, Is.Empty);
        }

        [Test]
        public void An_annex_in_a_file_of_its_own_adds_only_what_the_standard_does_not_have()
        {
            this.Word("a.docx", Clause("Colours").Paragraph("caption", "Table 1-1: Colours").Table(Row("Lever", "Blue")));
            this.Word("b, Annex A.docx", new SyntheticWord()
                .Paragraph("Annex1", "(normative) Form")
                .Paragraph("caption", "Table 1-1: Colours").Table(Row("Lever", "Blue"))
                .Paragraph("caption", "Table A-7: Form").Table(Row("Name", "Date")));

            Assert.That(this.Tables([]).Tables.Select(table => (table.Position, table.Number)), Is.EqualTo(new[] { (1, "1-1"), (2, "A-7") }));
        }

        [Test]
        public void A_caption_without_a_table_is_in_its_own_clause_and_takes_no_table_of_the_next()
        {
            var tables = this.Read(
                Clause("Colours")
                    .Paragraph("caption", "Table 1-1: Colours")
                    .Paragraph("heading 1", "Shapes")
                    .Table(Row("Lever", "Round"))
                    .Paragraph("heading 1", "Sizes")
                    .Paragraph("caption", "Figure 3-1: Photo")).Tables;

            Assert.That(
                tables.Select(table => (table.Number, table.Clause, table.Rows.Count, table.IsIncomplete)),
                Is.EqualTo(new[] { ("1-1", "1", 0, true), (null, "2", 1, false), ("3-1", "3", 0, false) }));
        }

        [Test]
        public void A_caption_that_is_too_far_from_a_table_goes_before_it()
        {
            var tables = this.Read(
                Clause("Colours")
                    .Paragraph("caption", "Table 1-1: Colours")
                    .Paragraph("Normal", "One.").Paragraph("Normal", "Two.").Paragraph("Normal", "Three.")
                    .Table(Row("Something", "Else"))).Tables;

            Assert.That(tables.Select(table => table.Number), Is.EqualTo(new[] { "1-1", null }));
        }

        [Test]
        public void A_caption_in_a_table_is_its_own()
        {
            var table = this.Read(Clause("Colours").Table(Row(Captioned("Table 1-5: Own")), Row("Lever", "Blue"))).Tables.Single();

            Assert.That((table.Number, table.Caption, table.Rows.Count), Is.EqualTo(("1-5", "Own", 2)));
        }

        [Test]
        public void A_caption_in_a_frame_is_not_that_of_an_earlier_table()
        {
            var far = this.Read(
                Clause("Colours").Table(Row("Lever", "Blue")).Paragraph("Normal", "A text.").Table(Row(Captioned("Table 1-5: Other")))).Tables;
            var near = this.Read(
                Clause("Colours").Table(Row("Lever", "Blue")).Paragraph("Normal", " ").Table(Row(Captioned("Figure 1-5: Photo")))).Tables;

            Assert.Multiple(() =>
            {
                Assert.That(
                    far.Select(table => (table.Number, table.Rows.Count, table.IsIncomplete)),
                    Is.EqualTo(new[] { ((string?)null, 1, false), ("1-5", 0, true) }));
                Assert.That(
                    near.Select(table => (table.Kind, table.Number, table.Rows.Count)),
                    Is.EqualTo(new[] { (TableKind.Table, (string?)null, 1), (TableKind.Figure, "1-5", 0) }));
            });
        }

        [Test]
        public void A_second_caption_in_a_cell_of_a_table_leaves_an_earlier_table_alone()
        {
            var tables = this.Read(
                Clause("Colours")
                    .Table(Row("Lever", "Blue"))
                    .Paragraph("caption", "Table 1-1: Shapes")
                    .Table(Row(Captioned("Table 1-5: Other"), Cell("Round")))).Tables;

            Assert.That(tables.Select(table => (table.Number, table.Rows.Count)), Is.EqualTo(new[] { ((string?)null, 1), ("1-1", 1), ("1-5", 0) }));
        }

        [Test]
        public void An_annex_in_a_file_of_its_own_without_requirements_has_no_letter()
        {
            this.Word("a.docx", Clause("Colours"));
            this.Word("b, Annex C.docx", Annex());

            var table = this.Tables([]).Tables.Single();

            Assert.That((table.Number, table.Caption, table.Clause), Is.EqualTo(((string?)null, "Sizes", (string?)null)), "counting would make it annex A");
        }

        [Test]
        public void An_annex_in_a_file_of_its_own_has_the_letter_of_its_requirements()
        {
            this.Word("a.docx", Clause("Colours"));
            this.Word("b, Annex C.docx", Annex());

            var table = this.Tables([SyntheticRecord.Of("X_01", "The wibble is described.", "C.1")]).Tables.Single();

            Assert.That((table.Number, table.Caption, table.Clause), Is.EqualTo(("C-1", "Sizes", "C.1")));
        }

        private static SyntheticWord Annex() => new SyntheticWord()
            .Paragraph("Annex1", "(normative) Wibble plan")
            .Paragraph("Annex2", "Contents")
            .Paragraph("require:level1", "The wibble is described.")
            .Paragraph("Caption:Annex Table", "Sizes")
            .Table(Row("Lever", "Large"));

        /// <summary>Makes a cell that holds a caption. Without a style of its own, a paragraph has the key of its identifier.</summary>
        /// <param name="text">The caption.</param>
        /// <returns>The cell.</returns>
        private static TableCell Captioned(string text) =>
            Cell(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Caption" }), Run(text)));

        private static SyntheticWord Clause(string title) => new SyntheticWord().Paragraph("heading 1", title);

        private TablesDocument Read(SyntheticWord word, params RequirementRecord[] requirements)
        {
            this.Word("a.docx", word);

            return this.Tables(requirements);
        }

        private void Word(string name, SyntheticWord word)
        {
            var folder = this.layout.Word(Edition, StandardDesignation.Parse("ECSS-X-ST-10C"));
            folder.Create();
            word.Save(Path.Combine(folder.FullName, name));
        }

        private TablesDocument Tables(IReadOnlyList<RequirementRecord> requirements)
        {
            var document = new RequirementsDocument
            {
                SchemaVersion = RequirementsDocument.CurrentSchemaVersion,
                Edition = Edition.ToString(),
                Designation = "ECSS-X-ST-10C",
                Clauses = [],
                Requirements = requirements,
            };

            return WordTables.Of(document, new WordFolderReader(this.layout, new WordReader()).Read(Edition, document)!);
        }
    }
}
