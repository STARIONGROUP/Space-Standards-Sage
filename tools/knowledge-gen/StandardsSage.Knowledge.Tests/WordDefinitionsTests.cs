// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Linq;

    using DocumentFormat.OpenXml.Drawing.Wordprocessing;
    using DocumentFormat.OpenXml.Wordprocessing;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    using static StandardsSage.Knowledge.Tests.SyntheticWord;

    using Directory = System.IO.Directory;
    using DirectoryInfo = System.IO.DirectoryInfo;
    using OfficeMath = DocumentFormat.OpenXml.Math.OfficeMath;
    using Path = System.IO.Path;

    [TestFixture]
    public class WordDefinitionsTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");
        private static readonly StandardDesignation Standard = StandardDesignation.Parse("ECSS-X-ST-10C");

        private DirectoryInfo home = null!;

        [SetUp]
        public void SetUp() =>
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-definitions-{Guid.NewGuid():N}"));

        [TearDown]
        public void TearDown() => this.home.Delete(recursive: true);

        [Test]
        public void A_term_has_its_number_text_notes_and_source()
        {
            var definitions = this.Read(Start()
                .Paragraph("Definition1", "gizmo lid (GL)")
                .Paragraph("paragraph", "part that covers a gizmo")
                .Paragraph("indentpara2", "or a wibble")
                .Paragraph("NOTE:numbered", "It can be blue.")
                .Paragraph("NOTE:cont", "Or red.")
                .Paragraph("NOTE:numbered", "It has a handle:")
                .Paragraph("NOTE:bul", "a long one")
                .Paragraph("paragraph", "[ISO 12345:2020]")
                .Paragraph("Definition 1", "wibble")
                .Paragraph("NOTE:cont", "Only a note.")
                .Paragraph("paragraph", "thing that wobbles")
                .Paragraph("heading 2", "Abbreviated terms")
                .Paragraph("paragraph", "This is no definition."));

            Assert.Multiple(() =>
            {
                Assert.That(definitions.Definitions, Has.Count.EqualTo(2));
                Assert.That(
                    definitions.Definitions.Select(each => (each.Position, each.Number, each.Term, each.Text, each.Source, each.Group, each.IsIncomplete)),
                    Is.EqualTo(new[]
                    {
                        (1, "1.1.1", "gizmo lid (GL)", "part that covers a gizmo\nor a wibble", (string?)"[ISO 12345:2020]", (string?)null, false),
                        (2, "1.1.2", "wibble", "thing that wobbles", null, null, false),
                    }));
                Assert.That(definitions.Definitions[0].Notes, Is.EqualTo(new[] { "It can be blue.\nOr red.", "It has a handle:\na long one" }));
                Assert.That(definitions.Definitions[1].Notes, Is.EqualTo(new[] { "Only a note." }));
            });
        }

        [Test]
        public void A_term_without_a_definition_is_a_heading_above_others()
        {
            var definitions = this.Read(Start()
                .Paragraph("Definition1", "Lids")
                .Paragraph("Definition2", "round lid").Paragraph("paragraph", "lid of a round gizmo")
                .Paragraph("Definition2", "flat lid").Paragraph("paragraph", "lid of a flat gizmo")
                .Paragraph("Definition1", "Handles")
                .Paragraph("Definition2", "round lid").Paragraph("paragraph", "handle that looks like a lid")
                .Paragraph("Definition3", "knob").Paragraph("paragraph", "small handle")
                .Paragraph("Definition1", "wibble").Paragraph("paragraph", "thing that wobbles"));

            Assert.That(
                definitions.Definitions.Select(each => (each.Position, each.Number, each.Group, each.Term)),
                Is.EqualTo(new[]
                {
                    (1, "1.1.1.1", "Lids", "round lid"),
                    (2, "1.1.1.2", "Lids", "flat lid"),
                    (3, "1.1.2.1", "Handles", "round lid"),
                    (4, "1.1.2.1.1", "round lid", "knob"),
                    (5, "1.1.3", null, "wibble"),
                }));
        }

        [Test]
        public void Headings_among_the_terms_are_counted_with_them_as_word_does()
        {
            var definitions = this.Read(Start()
                .Paragraph("heading 3", "Purpose")
                .Paragraph("heading 3", "Terms for lids")
                .Paragraph("Definition2", "round lid").Paragraph("paragraph", "lid of a round gizmo")
                .Paragraph("heading 3", "Terms for handles")
                .Paragraph("Definition3", "knob").Paragraph("paragraph", "small handle")
                .Paragraph("heading 2", "Other terms")
                .Paragraph("Definition1", "wibble").Paragraph("paragraph", "thing that wobbles"));

            Assert.That(
                definitions.Definitions.Select(each => (each.Number, each.Term)),
                Is.EqualTo(new[] { ("1.1.2.1", "round lid"), ("1.1.3.1", "knob"), ("1.2.1", "wibble") }));
        }

        [Test]
        public void A_copy_that_word_does_not_number_is_left_out()
        {
            var definitions = this.Read(Start()
                .Add(Unnumbered("2.3.17\tgizmo")).Paragraph("paragraph", "example of how a term looks")
                .Add(Unnumbered("knob")).Paragraph("paragraph", "small handle")
                .Paragraph("Definition1", "gizmo").Paragraph("paragraph", "thing with a lid"));

            Assert.That(
                definitions.Definitions.Select(each => (each.Position, each.Number, each.Term, each.Text)),
                Is.EqualTo(new[] { (1, (string?)null, "knob", "small handle"), (2, "1.1.1", "gizmo", "thing with a lid") }));
        }

        [Test]
        public void A_deleted_term_keeps_its_number_for_the_ones_after_it()
        {
            var definitions = this.Read(Start()
                .Paragraph("Definition1", "<<deleted>>").Paragraph("paragraph", "nothing")
                .Paragraph("Definition1", "wibble").Paragraph("paragraph", "thing that wobbles"));

            Assert.That(definitions.Definitions.Select(each => (each.Number, each.Term)), Is.EqualTo(new[] { ("1.1.2", "wibble") }));
        }

        [Test]
        public void A_deleted_term_is_no_group()
        {
            var definitions = this.Read(Start()
                .Paragraph("Definition1", "Lids")
                .Paragraph("Definition2", "<<deleted>>")
                .Paragraph("Definition3", "round lid").Paragraph("paragraph", "lid of a round gizmo")
                .Paragraph("Definition1", "<<deleted>>")
                .Paragraph("Definition2", "flat lid").Paragraph("paragraph", "lid of a flat gizmo"));

            Assert.That(
                definitions.Definitions.Select(each => (each.Number, each.Group, each.Term)),
                Is.EqualTo(new[] { ("1.1.1.1.1", "Lids", "round lid"), ("1.1.2.1", (string?)null, "flat lid") }));
        }

        [Test]
        public void A_definition_that_is_only_a_formula_is_kept()
        {
            var definition = this.Read(Start().Paragraph("Definition1", "ratio").Paragraph("paragraph", Half())).Definitions.Single();

            Assert.That((definition.Number, definition.Term, definition.Text, definition.IsIncomplete), Is.EqualTo(("1.1.1", "ratio", "[formula]", true)));
        }

        [Test]
        public void A_table_after_a_note_belongs_to_the_note()
        {
            var definition = this.Read(Start()
                .Paragraph("Definition1", "sizes").Paragraph("paragraph", "large or small").Paragraph("NOTE", "See these:").Table(Row("Large", "Small"))).Definitions.Single();

            Assert.Multiple(() =>
            {
                Assert.That((definition.Text, definition.IsIncomplete), Is.EqualTo(("large or small", true)));
                Assert.That(definition.Notes, Is.EqualTo(new[] { "See these:\n[table]" }));
            });
        }

        [Test]
        public void A_term_on_two_lines_is_one_name()
        {
            var definition = this.Read(Start()
                .Paragraph("Definition1", Run("gizmo"), new Run(new Break()), Run("lid")).Paragraph("paragraph", "part that covers a gizmo")).Definitions.Single();

            Assert.That(definition.Term, Is.EqualTo("gizmo lid"));
        }

        [Test]
        public void What_cannot_be_read_leaves_a_mark()
        {
            var raised = Run("3");
            raised.RunProperties = new RunProperties(new VerticalTextAlignment { Val = VerticalPositionValues.Superscript });

            var definitions = this.Read(Start()
                .Paragraph("Definition1", "ratio").Paragraph("paragraph", Run("weight per m"), raised, Run(" as "), Half())
                .Paragraph("Definition1", Run("rate "), Half()).Paragraph("paragraph", "speed of a gizmo")
                .Paragraph("Definition1", "shape").Paragraph("paragraph", "as drawn:").Paragraph("paragraph", Picture()).Paragraph("NOTE", "See also:").Paragraph("NOTE", Picture())
                .Paragraph("Definition1", "sizes").Paragraph("paragraph", "one of:").Table(Row("Large", "Small"), Row("1", "2")).Table(Row("3", "4"))
                .Paragraph("Definition1", "whole").Paragraph("paragraph", Run("sum of "), Sum()));

            Assert.Multiple(() =>
            {
                Assert.That(
                    definitions.Definitions.Select(each => (each.Text, each.IsIncomplete)),
                    Is.EqualTo(new[] { ("weight per m³ as [formula]", true), ("speed of a gizmo", true), ("as drawn:\n[picture]", true), ("one of:\n[table]", true), ("sum of a+b", false) }));
                Assert.That(definitions.Definitions[2].Notes, Is.EqualTo(new[] { "See also:\n[picture]" }));
            });
        }

        [Test]
        public void The_standards_whose_terms_apply_are_named()
        {
            var definitions = this.Read(new SyntheticWord()
                .Paragraph("paragraph", "The terms of ECSS-X-ST-98 apply, says the front page.")
                .Paragraph("heading 1", "Terms, definitions and abbreviated terms")
                .Paragraph("heading 2", "Terms from other standards")
                .Paragraph("paragraph", "The terms and definitions from ECSS-ST-00-01 and ECSS\u2011X\u2011ST\u201120C apply here.")
                .Paragraph("paragraph", "The terms from ECSS-X-ST-20, ECSS-X-ST-10 and ECSS-E-ST-00-01C apply as well.")
                .Paragraph("paragraph", "The following definitions of ECSS-X-ST-30 apply:")
                .Paragraph("paragraph", "Compare ECSS-X-ST-97.")
                .Paragraph("heading 2", "Abbreviated terms")
                .Paragraph("paragraph", "The abbreviated terms from ECSS-X-ST-96 apply."));

            Assert.Multiple(() =>
            {
                Assert.That(definitions.TermsFrom, Is.EqualTo(new[] { "ECSS-S-ST-00-01", "ECSS-X-ST-20", "ECSS-X-ST-30" }));
                Assert.That(definitions.Definitions, Is.Empty);
            });
        }

        private static SyntheticWord Start() => new SyntheticWord()
            .Paragraph("Definition1", "not a term, but a line of the contents")
            .Paragraph("paragraph", "with its page")
            .Paragraph("heading 1", "Terms")
            .Paragraph("heading 2", "Terms of this standard");

        private static Paragraph Unnumbered(string text)
        {
            // Without a style name of its own, the identifier is the name.
            var paragraph = new Paragraph(new ParagraphProperties(
                new ParagraphStyleId { Val = "Definition1" },
                new NumberingProperties(new NumberingLevelReference { Val = 0 }, new NumberingId { Val = 0 })));
            paragraph.Append(Run(text));

            return paragraph;
        }

        private static Run Picture() => new(new Drawing(new Inline(new DocumentFormat.OpenXml.Drawing.Blip())));

        private static OfficeMath Half() => new(new DocumentFormat.OpenXml.Math.Fraction());

        private static OfficeMath Sum() => new(new DocumentFormat.OpenXml.Math.Run(new DocumentFormat.OpenXml.Math.Text("a+b")));

        private DefinitionsDocument Read(SyntheticWord word)
        {
            var layout = new SageLayout(this.home);
            var folder = layout.Word(Edition, Standard);
            var requirements = new RequirementsDocument { Edition = Edition.ToString(), Designation = Standard.ToString(), Clauses = [], Requirements = [] };
            folder.Create();
            word.Save(Path.Combine(folder.FullName, "a.docx"));

            return WordDefinitions.Of(requirements, new WordFolderReader(layout, new WordReader()).Read(Edition, requirements)!);
        }
    }
}
