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

    [TestFixture]
    public class WordReportGeneratorTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private DirectoryInfo home = null!;
        private SageLayout layout = null!;
        private WordReportGenerator generator = null!;

        [SetUp]
        public async Task SetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-report-{Guid.NewGuid():N}"));
            this.layout = new SageLayout(this.home);
            this.generator = new WordReportGenerator(this.layout, new WordReader());
            this.layout.Sources(Edition).Create();
            new SyntheticEarm()
                .DataSheet(
                    "Current DOORS1.0",
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1a", "X_01", "The gizmo is blue."),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1b", "X_02", "The wibble is cleaned with water every week."),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1c", "X_03", "<<deleted>>"),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1d", "X_04", "A frobnicator."),
                    SyntheticEarm.Row("ECSS-X-ST-20C", "5.1a", "X_11", "The gizmo is red."),
                    SyntheticEarm.Row("ECSS-X-ST-30C", null, "X_21", "The gizmo is flat."))
                .DataSheet("Superseded DOORS1.0", SyntheticEarm.Row("ECSS-X-ST-10C", "5.1a", "X_01", "The gizmo is green.", project: "ECSS - Superseded v1.0"))
                .Save(Path.Combine(this.layout.Sources(Edition).FullName, EcssSource.WorkbookFileName));
            await new RequirementsGenerator(this.layout, new EarmReader()).GenerateAsync(Edition);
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
                Assert.That(report.Missing, Is.EqualTo(new[] { "ECSS-X-ST-20C", "ECSS-X-ST-30C" }), "a superseded standard needs no file");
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
            this.Word("ECSS-X-ST-20C", "a.docx", new SyntheticWord().Paragraph("require:level1", "The gizmo is red."));
            await File.WriteAllTextAsync(Path.Combine(this.layout.Word(Edition, StandardDesignation.Parse("ECSS-X-ST-20C")).FullName, "b.docx"), "damaged");
            this.Word("ECSS-X-ST-10C-Rev.1", "a.docx", new SyntheticWord().Paragraph("require:level1", "The gizmo is blue."));

            await this.generator.GenerateAsync(Edition);
            var standards = this.Report().Standards;

            Assert.Multiple(() =>
            {
                Assert.That(standards.Select(standard => standard.ByText), Is.EqualTo(new[] { 1, 0 }));
                Assert.That(standards[1].NotFound, Is.EqualTo(new[] { "5.1a" }));
                Assert.That(standards[1].Problem, Does.Contain("'b.docx' cannot be read"));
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
                Assert.That(this.Report().Missing, Is.EqualTo(new[] { "ECSS-X-ST-10C-Rev.1", "ECSS-X-ST-20C", "ECSS-X-ST-30C" }));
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
        public async Task Without_requirements_there_is_nothing_to_compare_with()
        {
            var none = await this.generator.GenerateAsync(EditionId.Parse("ecss-2020-01-01"));
            await File.WriteAllTextAsync(this.layout.Standards(Edition).FullName, "damaged");

            Assert.Multiple(() =>
            {
                Assert.That(none.Outcome, Is.EqualTo(GenerationOutcome.Skipped));
                Assert.That(() => this.generator.GenerateAsync(Edition), Throws.InstanceOf<GenerationRefusedException>());
            });
        }

        [Test]
        public async Task Requirements_of_a_standard_that_cannot_be_read_are_refused()
        {
            this.Word("ECSS-X-ST-20C", "a.docx", new SyntheticWord().Paragraph("require:level1", "The gizmo is red."));
            await File.WriteAllTextAsync(this.layout.Requirements(Edition, StandardDesignation.Parse("ECSS-X-ST-20C")).FullName, "damaged");

            Assert.That(
                () => this.generator.GenerateAsync(Edition),
                Throws.InstanceOf<GenerationRefusedException>().With.Message.Contains("requirements.json"));
        }

        private void Word(string standard, string name, SyntheticWord word)
        {
            var folder = this.layout.Word(Edition, StandardDesignation.Parse(standard));
            folder.Create();
            word.Save(Path.Combine(folder.FullName, name));
        }

        private WordReport Report() =>
            JsonSerializer.Deserialize(File.ReadAllText(this.layout.WordReport(Edition).FullName), RecordsJsonContext.Default.WordReport)!;
    }
}
