// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    using static StandardsSage.Knowledge.Tests.SyntheticWord;

    [TestFixture]
    public class TablesGeneratorTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");
        private static readonly StandardDesignation First = StandardDesignation.Parse("ECSS-X-ST-10C");
        private static readonly StandardDesignation Second = StandardDesignation.Parse("ECSS-X-ST-20C");

        private DirectoryInfo home = null!;
        private SageLayout layout = null!;
        private TablesGenerator generator = null!;

        [SetUp]
        public async Task SetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-tables-{Guid.NewGuid():N}"));
            this.layout = new SageLayout(this.home);
            this.layout.Sources(Edition).Create();
            new SyntheticEarm()
                .DataSheet(
                    "Current DOORS1.0",
                    SyntheticEarm.Row("ECSS-X-ST-10C", "1a", "X_01", "The gizmo is as in Table 1-1 and Table 1-2."),
                    SyntheticEarm.Row("ECSS-X-ST-20C", "1a", "X_11", "The gizmo is red."))
                .Save(Path.Combine(this.layout.Sources(Edition).FullName, EcssSource.WorkbookFileName));

            var reader = new WordFolderReader(this.layout, new WordReader());
            await new RequirementsGenerator(this.layout, new EarmReader(), new WordEnrichment(reader)).GenerateAsync(Edition);
            this.generator = new TablesGenerator(this.layout, reader);
        }

        [TearDown]
        public void TearDown() => this.home.Delete(recursive: true);

        [Test]
        public async Task The_file_matches_its_schema_and_is_the_same_each_time()
        {
            this.Word(First, Merged());

            var result = await this.generator.GenerateAsync(Edition);
            var file = this.layout.Tables(Edition, First);
            var first = await File.ReadAllBytesAsync(file.FullName);
            await this.generator.GenerateAsync(Edition);

            Assert.Multiple(() =>
            {
                Assert.That(result.Outcome, Is.EqualTo(GenerationOutcome.Generated));
                Assert.That(result.Written.Select(written => written.FullName), Is.EqualTo(new[] { file.FullName }), "the other standard has no Word file");
                Assert.That(File.ReadAllBytes(file.FullName), Is.EqualTo(first));
                Assert.That(first, Has.None.EqualTo((byte)'\r'));
                SchemaCheck.Matches("tables.schema.json", file);
            });
        }

        [Test]
        public async Task Without_a_word_file_there_is_nothing_to_write_and_what_was_there_goes()
        {
            this.Word(First, Merged());
            this.Word(Second, Merged());
            await this.generator.GenerateAsync(Edition);
            this.layout.Word(Edition, First).Delete(recursive: true);

            await this.generator.GenerateAsync(Edition);
            var one = (this.layout.Tables(Edition, First).Exists, this.layout.Tables(Edition, Second).Exists);
            await File.WriteAllTextAsync(Path.Combine(this.layout.Word(Edition, Second).FullName, "b.docx"), "damaged");
            var result = await this.generator.GenerateAsync(Edition);

            Assert.Multiple(() =>
            {
                Assert.That(one, Is.EqualTo((false, true)));
                Assert.That(result.Outcome, Is.EqualTo(GenerationOutcome.Nothing));
                Assert.That(result.Reason, Does.Contain("no Word file"));
                Assert.That(this.layout.Tables(Edition, Second).Exists, Is.False, "half a standard is not used");
            });
        }

        [Test]
        public async Task Without_requirements_it_is_skipped()
        {
            var result = await this.generator.GenerateAsync(EditionId.Parse("ecss-2025-01-01"));

            Assert.That((result.Outcome, result.Reason), Is.EqualTo((GenerationOutcome.Skipped, "the requirements of ecss-2025-01-01 are not generated")));
        }

        [Test]
        public async Task Requirements_that_cannot_be_read_refuse_the_generation()
        {
            this.Word(First, Merged());
            await File.WriteAllTextAsync(this.layout.Requirements(Edition, First).FullName, "{");

            Assert.That(() => this.generator.GenerateAsync(Edition), Throws.InstanceOf<GenerationRefusedException>());
        }

        private static SyntheticWord Merged() => new SyntheticWord()
            .Paragraph("heading 1", "Colours")
            .Paragraph("caption", "Table 1-1: Colours")
            .Table(
                Header("Part", "Colour", "Size"),
                Row(Cell("Lever", merge: DocumentFormat.OpenXml.Wordprocessing.MergedCellValues.Restart), Cell("Blue", columns: 2)),
                Row(Cell(string.Empty, merge: DocumentFormat.OpenXml.Wordprocessing.MergedCellValues.Continue), Cell("Red"), Cell("Large")))
            .Paragraph("caption", "Figure 1-1: Photo");

        private void Word(StandardDesignation standard, SyntheticWord word)
        {
            var folder = this.layout.Word(Edition, standard);
            folder.Create();
            word.Save(Path.Combine(folder.FullName, "a.docx"));
        }
    }
}
