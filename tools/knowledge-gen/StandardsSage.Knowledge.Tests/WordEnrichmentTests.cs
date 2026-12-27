// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="WordEnrichment"/> through the generator that uses it, from synthetic files to the generated ones.
    /// </summary>
    [TestFixture]
    public class WordEnrichmentTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private DirectoryInfo home = null!;
        private SageLayout layout = null!;
        private RequirementsGenerator generator = null!;

        [SetUp]
        public void SetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-report-{Guid.NewGuid():N}"));
            this.layout = new SageLayout(this.home);
            this.generator = new RequirementsGenerator(this.layout, new EarmReader(), new WordEnrichment(new WordFolderReader(this.layout, new WordReader())));
            this.layout.Sources(Edition).Create();
            new SyntheticEarm()
                .DataSheet(
                    "Current DOORS1.0",
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1a", "X_01", "The gizmo is blue."),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1b", "X_02", "The wibble is cleaned with water every week."),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1c", "X_03", "<<deleted>>"),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1d", "X_04", "A frobnicator."),
                    SyntheticEarm.Row("ECSS-X-ST-20C", "5.1a", "X_11", "The gizmo is red."),
                    SyntheticEarm.Row("ECSS-X-ST-30C", null, "X_21", "The gizmo is flat."),
                    SyntheticEarm.Row("ECSS-X-ST-40C", "1a", "X_31", "The gizmo is round."),
                    SyntheticEarm.Row("ECSS-X-ST-40C", "2.1a", "X_32", "<<deleted>>"),
                    SyntheticEarm.Row("ECSS-X-ST-40C", "B.1a", "X_33", "The frobnicator is heavy."))
                .DataSheet("Superseded DOORS1.0", SyntheticEarm.Row("ECSS-X-ST-10C", "5.1a", "X_01", "The gizmo is green.", project: "ECSS - Superseded v1.0"))
                .Save(Path.Combine(this.layout.Sources(Edition).FullName, EcssSource.WorkbookFileName));
        }

        [TearDown]
        public void TearDown() => this.home.Delete(recursive: true);

        [Test]
        public async Task The_report_says_what_was_found_and_what_was_not()
        {
            this.Word(
                "ECSS-X-ST-10C-Rev.1",
                "b.docx",
                new SyntheticWord()
                    .Paragraph("ECSS_IEPUID", "X_01")
                    .Paragraph("require:level1", "The gizmo is blue.")
                    .Paragraph("require:level1", "The wibble is cleaned with soap every week.")
                    .Paragraph("require:level1", "<<deleted>>")
                    .Paragraph("require:level1", "<<deleted, moved to 5.2a>>"));
            this.Word("ECSS-X-ST-10C-Rev.1", "a, Annex A.docx", new SyntheticWord().Paragraph("require:level1", "Of the annex."));

            var result = await this.generator.GenerateAsync(Edition);
            var report = this.Report();
            var standard = report.Standards.Single();

            Assert.Multiple(() =>
            {
                Assert.That(result.Outcome, Is.EqualTo(GenerationOutcome.Generated));
                Assert.That(report.Missing, Is.EqualTo(new[] { "ECSS-X-ST-20C", "ECSS-X-ST-30C", "ECSS-X-ST-40C" }), "a superseded standard needs no file");
                Assert.That(standard.Designation, Is.EqualTo("ECSS-X-ST-10C-Rev.1"));
                Assert.That(standard.Files, Is.EqualTo(new[] { "b.docx", "a, Annex A.docx" }));
                Assert.That((standard.Requirements, standard.ByIdentifier, standard.ByText, standard.BySimilarText), Is.EqualTo((3, 1, 0, 1)));
                Assert.That(standard.NotFound, Is.EqualTo(new[] { "5.1d" }));
                Assert.That(standard.Unknown, Is.EqualTo(1), "only the one of the annex");
                Assert.That(standard.Problem, Is.Null);
                SchemaCheck.Matches("word-report.schema.json", this.layout.WordReport(Edition));
            });
        }

        [Test]
        public async Task A_damaged_file_is_in_the_report_and_does_not_stop_it()
        {
            this.Word("ECSS-X-ST-20C", "a.docx", new SyntheticWord()
                .Paragraph("Subtitle", "Care").Paragraph("heading 1", "Gizmos").Paragraph("heading 2", "Colours").Paragraph("require:level1", "The gizmo is red."));
            await File.WriteAllTextAsync(Path.Combine(this.layout.Word(Edition, StandardDesignation.Parse("ECSS-X-ST-20C")).FullName, "b.docx"), "damaged");
            this.Word("ECSS-X-ST-10C-Rev.1", "a.docx", Titled());

            await this.generator.GenerateAsync(Edition);
            var standards = this.Report().Standards;

            Assert.Multiple(() =>
            {
                Assert.That(standards.Select(standard => standard.ByText), Is.EqualTo(new[] { 3, 0 }));
                Assert.That(standards[1].NotFound, Is.EqualTo(new[] { "5.1a" }));
                Assert.That(standards[1].Problem, Does.Contain("'b.docx' cannot be read"));
                Assert.That(standards[1].WithoutTitle, Is.EqualTo(new[] { "5", "5.1" }), "the titles of half a standard are not used");
                Assert.That(this.Requirements("ECSS-X-ST-20C").Clauses, Is.Empty);
                Assert.That(this.TitleOf("ECSS-X-ST-20C"), Is.Null);
                Assert.That(this.TitleOf("ECSS-X-ST-10C-Rev.1"), Is.EqualTo("Care of gizmos"));
                Assert.That(this.Requirements("ECSS-X-ST-10C-Rev.1").Clauses, Has.Count.EqualTo(2));
                SchemaCheck.Matches("word-report.schema.json", this.layout.WordReport(Edition));
            });
        }

        [Test]
        public async Task Without_word_files_every_active_standard_is_missing_one()
        {
            var result = await this.generator.GenerateAsync(Edition);

            Assert.Multiple(() =>
            {
                Assert.That(result.Outcome, Is.EqualTo(GenerationOutcome.Generated));
                Assert.That(this.Report().Standards, Is.Empty);
                Assert.That(this.Report().Missing, Is.EqualTo(new[] { "ECSS-X-ST-10C-Rev.1", "ECSS-X-ST-20C", "ECSS-X-ST-30C", "ECSS-X-ST-40C" }));
            });
        }

        [Test]
        public async Task A_requirement_without_a_number_that_is_not_found_is_named_by_its_identifier()
        {
            this.Word("ECSS-X-ST-30C", "a.docx", new SyntheticWord().Paragraph("require:level1", "Something else."));

            await this.generator.GenerateAsync(Edition);

            Assert.That(this.Report().Standards.Single().NotFound, Is.EqualTo(new[] { "X_21" }));
        }

        [Test]
        public async Task The_report_is_the_same_each_time()
        {
            this.Word("ECSS-X-ST-20C", "a.docx", new SyntheticWord().Paragraph("require:level1", "The gizmo is red."));

            await this.generator.GenerateAsync(Edition);
            var first = await File.ReadAllBytesAsync(this.layout.WordReport(Edition).FullName);
            await this.generator.GenerateAsync(Edition);

            Assert.Multiple(() =>
            {
                Assert.That(File.ReadAllBytes(this.layout.WordReport(Edition).FullName), Is.EqualTo(first));
                Assert.That(first, Has.None.EqualTo((byte)'\r'));
            });
        }

        [Test]
        public async Task The_titles_of_the_file_come_with_the_requirements()
        {
            this.Word("ECSS-X-ST-10C-Rev.1", "a.docx", Titled());
            this.Word("ECSS-X-ST-10C-Rev.1", "a, Annex A.docx", new SyntheticWord().Paragraph("Subtitle", "Annex").Paragraph("heading 1", "Not a clause"));

            await this.generator.GenerateAsync(Edition);
            var document = this.Requirements("ECSS-X-ST-10C-Rev.1");
            var standards = JsonSerializer.Deserialize(
                await File.ReadAllTextAsync(this.layout.Standards(Edition).FullName), RecordsJsonContext.Default.StandardsDocument)!.Standards;

            Assert.Multiple(() =>
            {
                Assert.That(document.Clauses, Is.EqualTo(new[] { new ClauseTitle("5", "Gizmos"), new ClauseTitle("5.1", "Colours") }));
                Assert.That(document.Requirements.Select(record => record.ClauseTitle), Is.All.EqualTo("Colours"));
                Assert.That(
                    standards.Select(standard => (standard.Designation, standard.Title)),
                    Is.EqualTo(new[] { ("ECSS-X-ST-10C", null), ("ECSS-X-ST-10C-Rev.1", "Care of gizmos"), ("ECSS-X-ST-20C", null), ("ECSS-X-ST-30C", null), ("ECSS-X-ST-40C", (string?)null) }),
                    "a title is only that of the revision the file is of");
                Assert.That(this.Report().Standards.Single().WithoutTitle, Is.Empty);
                SchemaCheck.Matches("requirements.schema.json", this.layout.Requirements(Edition, StandardDesignation.Parse("ECSS-X-ST-10C-Rev.1")));
                SchemaCheck.Matches("standards.schema.json", this.layout.Standards(Edition));
            });
        }

        [Test]
        public async Task A_clause_without_a_title_is_in_the_report()
        {
            this.Word("ECSS-X-ST-20C", "a.docx", new SyntheticWord().Paragraph("require:level1", "The gizmo is red."));

            await this.generator.GenerateAsync(Edition);

            Assert.Multiple(() =>
            {
                Assert.That(this.Report().Standards.Single().WithoutTitle, Is.EqualTo(new[] { "5", "5.1" }));
                Assert.That(this.Requirements("ECSS-X-ST-20C").Clauses, Is.Empty);
                Assert.That(this.Requirements("ECSS-X-ST-20C").Requirements.Single().ClauseTitle, Is.Null);
            });
        }

        [Test]
        public async Task The_headings_of_an_annex_in_a_file_of_its_own_are_not_counted()
        {
            this.Word("ECSS-X-ST-40C", "a, Annex B.docx", new SyntheticWord()
                .Paragraph("Subtitle", "Other").Paragraph("Annex1", "Wibbles").Paragraph("Annex2", "Contents").Paragraph("require:level1", "The frobnicator is heavy."));
            await this.generator.GenerateAsync(Edition);
            var alone = (this.TitleOf("ECSS-X-ST-40C"), this.Requirements("ECSS-X-ST-40C").Clauses.Count);

            this.Word("ECSS-X-ST-40C", "a.docx", new SyntheticWord()
                .Paragraph("Subtitle", "Care").Paragraph("heading 1", "Scope").Paragraph("require:level1", "The gizmo is round.").Paragraph("Annex1", "Plan"));
            await this.generator.GenerateAsync(Edition);
            var report = this.Report().Standards.Single();

            Assert.Multiple(() =>
            {
                Assert.That(alone, Is.EqualTo(((string?)null, 0)));
                Assert.That(this.TitleOf("ECSS-X-ST-40C"), Is.EqualTo("Care"));
                Assert.That(this.Requirements("ECSS-X-ST-40C").Clauses, Is.EqualTo(new[] { new ClauseTitle("1", "Scope") }));
                Assert.That(report.NotFound, Is.Empty, "its requirements are found");
                Assert.That(report.WithoutTitle, Is.EqualTo(new[] { "B", "B.1" }), "not 2 and 2.1, where everything is deleted");
            });
        }

        [Test]
        public async Task A_clause_with_only_deleted_requirements_has_its_title()
        {
            this.Word("ECSS-X-ST-40C", "a.docx", new SyntheticWord()
                .Paragraph("heading 1", "Scope").Paragraph("require:level1", "The gizmo is round.")
                .Paragraph("heading 1", "Colours").Paragraph("heading 2", "Paint").Paragraph("require:level1", "<<deleted>>"));

            await this.generator.GenerateAsync(Edition);

            Assert.That(
                this.Requirements("ECSS-X-ST-40C").Clauses,
                Is.EqualTo(new[] { new ClauseTitle("1", "Scope"), new ClauseTitle("2", "Colours"), new ClauseTitle("2.1", "Paint") }));
        }

        [Test]
        public async Task A_title_goes_when_its_file_is_gone()
        {
            this.Word("ECSS-X-ST-10C-Rev.1", "a.docx", Titled());
            await this.generator.GenerateAsync(Edition);
            this.layout.Word(Edition, StandardDesignation.Parse("ECSS-X-ST-10C-Rev.1")).Delete(recursive: true);

            await this.generator.GenerateAsync(Edition);

            Assert.That(this.Requirements("ECSS-X-ST-10C-Rev.1").Clauses, Is.Empty);
        }

        [Test]
        public async Task A_symbol_that_the_source_lost_is_recorded_and_the_text_stays()
        {
            new SyntheticEarm()
                .DataSheet(
                    "Current",
                    SyntheticEarm.Row("ECSS-X-ST-20C", "5.1a", "X_11", "The gizmo has:\n1. a wibble of 5 MW;\n2. a lever.", notes: "NOTE The lever is £ 5 kg."),
                    SyntheticEarm.Row("ECSS-X-ST-20C", null, "X_12", "The frobnicator has 7 mm of paint."),
                    SyntheticEarm.Row("ECSS-X-ST-20C", "5.1c", "X_13", "The handle has 9 mm of paint."),
                    SyntheticEarm.Row("ECSS-X-ST-20C", "5.1d", "X_14", "<<deleted>>"))
                .Save(Path.Combine(this.layout.Sources(Edition).FullName, EcssSource.WorkbookFileName));
            this.Word("ECSS-X-ST-20C", "a.docx", new SyntheticWord()
                .Paragraph("heading 1", "Gizmos")
                .Paragraph("require:level1", "The gizmo has:")
                .Paragraph("require:level2", "a wibble of 5 MΩ;")
                .Paragraph("require:level2", "a lever.")
                .Paragraph("NOTE", "The lever is ≤ 5 kg.")
                .Paragraph("require:level1", "The frobnicator has 7 μm of paint.")
                .Paragraph("require:level1", "The handle has 9 mm of paint.")
                .Paragraph("heading 1", "9 μm of paint")
                .Paragraph("require:level1", "<<deleted>>"));

            await this.generator.GenerateAsync(Edition);
            var records = this.Requirements("ECSS-X-ST-20C").Requirements;

            Assert.Multiple(() =>
            {
                Assert.That(records.Select(record => record.SymbolDifferences.Count), Is.EqualTo(new[] { 2, 1, 0, 0 }));
                Assert.That(records[0].Text, Is.EqualTo("The gizmo has:\n1. a wibble of 5 MW;\n2. a lever."));
                Assert.That(records[0].TextHash, Is.EqualTo(TextForm.Hash(records[0].Text)));
                Assert.That(records[0].Flags, Is.EqualTo(new[] { RequirementFlag.DifferingSymbols }));
                Assert.That(records[1].Flags, Is.EqualTo(new[] { RequirementFlag.DifferingSymbols, RequirementFlag.NoNumber }), "in the order of the flags");
                Assert.That(records[1].SymbolDifferences.Single(), Is.EqualTo(new SymbolDifference("The frobnicator has 7 mm of paint.", "The frobnicator has 7 μm of paint.")));
                Assert.That(this.Report().Standards.Single().DifferingSymbols, Is.EqualTo(new[] { "5.1a", "X_12" }));
                Assert.That(
                    File.ReadAllText(this.layout.GenerationReport(Edition).FullName),
                    Does.Contain("no-number").And.Not.Contain("differing-symbols"),
                    "that report is of the rows of the EARM");
                SchemaCheck.Matches("requirements.schema.json", this.layout.Requirements(Edition, StandardDesignation.Parse("ECSS-X-ST-20C")));
                SchemaCheck.Matches("word-report.schema.json", this.layout.WordReport(Edition));
            });
        }

        [TestCase("heading 1")]
        [TestCase("heading 0")]
        [TestCase("Annex1")]
        [TestCase("ECSS_IEPUID")]
        public async Task What_comes_after_a_requirement_is_not_compared_with_it(string style)
        {
            this.Earm(("5.1a", "The handle has 9 mm of paint."));
            this.Word("ECSS-X-ST-20C", "a.docx", new SyntheticWord().Paragraph("require:level1", "The handle has 9 mm of paint.").Paragraph(style, "Ω"));

            await this.generator.GenerateAsync(Edition);

            Assert.That(this.SymbolsOf("ECSS-X-ST-20C"), Is.EqualTo(new[] { ("5.1a", 0) }));
        }

        [Test]
        public async Task Another_paragraph_after_a_requirement_is_compared_with_it()
        {
            this.Earm(("5.1a", "The handle has 9 mm of paint."));
            this.Word("ECSS-X-ST-20C", "a.docx", new SyntheticWord().Paragraph("require:level1", "The handle has 9 mm of paint.").Paragraph("Normal", "Ω"));

            await this.generator.GenerateAsync(Edition);

            Assert.That(this.SymbolsOf("ECSS-X-ST-20C"), Is.EqualTo(new[] { ("5.1a", 1) }), "so that the tests beside this one can fail");
        }

        [Test]
        public async Task A_symbol_in_a_table_is_not_of_the_requirement_before_it()
        {
            this.Earm(("5.1a", "The handle has 9 mm of paint."));
            this.Word("ECSS-X-ST-20C", "a.docx", new SyntheticWord()
                .Paragraph("require:level1", "The handle has 9 mm of paint.").Table(SyntheticWord.Row("Ω")));

            await this.generator.GenerateAsync(Edition);

            Assert.That(this.SymbolsOf("ECSS-X-ST-20C"), Is.EqualTo(new[] { ("5.1a", 0) }));
        }

        [Test]
        public async Task A_requirement_in_an_ordinary_style_is_not_of_the_one_before_it()
        {
            this.Earm(("5.1a", "The handle has 9 mm of paint."), ("5.1b", "The lever has 9 μm of paint."));
            this.Word("ECSS-X-ST-20C", "a.docx", new SyntheticWord()
                .Paragraph("require:level1", "The handle has paint.").Paragraph("Normal", "The lever has 9 μm of paint."));

            await this.generator.GenerateAsync(Edition);

            Assert.Multiple(() =>
            {
                Assert.That(this.SymbolsOf("ECSS-X-ST-20C"), Is.EqualTo(new[] { ("5.1a", 0), ("5.1b", 0) }));
                Assert.That(this.Report().Standards.Single().NotFound, Is.Empty);
            });
        }

        [Test]
        public async Task A_deleted_requirement_has_no_symbols()
        {
            this.Earm(("5.1a", "<<deleted>>"));
            this.Word("ECSS-X-ST-20C", "a.docx", new SyntheticWord().Paragraph("require:level1", "<<deleted>>").Paragraph("Normal", "Ω"));

            await this.generator.GenerateAsync(Edition);

            Assert.That(this.SymbolsOf("ECSS-X-ST-20C"), Is.EqualTo(new[] { ("5.1a", 0) }));
        }

        [Test]
        public async Task An_annex_in_a_file_of_its_own_is_compared_on_its_own()
        {
            this.Earm(("1a", "The gizmo is round."), ("B.1a", "The frobnicator is £ 5 kg."));
            this.Word("ECSS-X-ST-20C", "a.docx", new SyntheticWord().Paragraph("require:level1", "The gizmo is round."));
            this.Word("ECSS-X-ST-20C", "a, Annex B.docx", new SyntheticWord().Paragraph("Normal", "Ω").Paragraph("require:level1", "The frobnicator is ≤ 5 kg."));

            await this.generator.GenerateAsync(Edition);

            Assert.Multiple(() =>
            {
                Assert.That(this.SymbolsOf("ECSS-X-ST-20C"), Is.EqualTo(new[] { ("1a", 0), ("B.1a", 1) }));
                Assert.That(this.Report().Standards.Single().DifferingSymbols, Is.EqualTo(new[] { "B.1a" }));
            });
        }

        private static SyntheticWord Titled() => new SyntheticWord()
            .Paragraph("Subtitle", "Care of gizmos")
            .Paragraph("heading 1", "Scope")
            .Paragraph("heading 1", "References")
            .Paragraph("heading 1", "Terms")
            .Paragraph("heading 1", string.Empty)
            .Paragraph("heading 1", "Gizmos")
            .Paragraph("heading 2", "Colours")
            .Paragraph("require:level1", "The gizmo is blue.")
            .Paragraph("require:level1", "The wibble is cleaned with water every week.")
            .Paragraph("require:level1", "A frobnicator.");

        /// <summary>Replaces the workbook by one with only these requirements.</summary>
        /// <param name="requirements">The number and the text of each.</param>
        private void Earm(params (string Number, string Text)[] requirements) => new SyntheticEarm()
            .DataSheet("Current", [.. requirements.Select((each, index) => SyntheticEarm.Row("ECSS-X-ST-20C", each.Number, $"X_{index}", each.Text))])
            .Save(Path.Combine(this.layout.Sources(Edition).FullName, EcssSource.WorkbookFileName));

        private (string? Number, int Count)[] SymbolsOf(string standard) =>
            [.. this.Requirements(standard).Requirements.Select(record => (record.Number, record.SymbolDifferences.Count))];

        private void Word(string standard, string name, SyntheticWord word)
        {
            var folder = this.layout.Word(Edition, StandardDesignation.Parse(standard));
            folder.Create();
            word.Save(Path.Combine(folder.FullName, name));
        }

        private RequirementsDocument Requirements(string standard) => JsonSerializer.Deserialize(
            File.ReadAllText(this.layout.Requirements(Edition, StandardDesignation.Parse(standard)).FullName),
            RecordsJsonContext.Default.RequirementsDocument)!;

        private string? TitleOf(string standard) => JsonSerializer.Deserialize(
            File.ReadAllText(this.layout.Standards(Edition).FullName),
            RecordsJsonContext.Default.StandardsDocument)!.Standards.Single(each => each.Designation == standard).Title;

        private WordReport Report() =>
            JsonSerializer.Deserialize(File.ReadAllText(this.layout.WordReport(Edition).FullName), RecordsJsonContext.Default.WordReport)!;
    }
}
