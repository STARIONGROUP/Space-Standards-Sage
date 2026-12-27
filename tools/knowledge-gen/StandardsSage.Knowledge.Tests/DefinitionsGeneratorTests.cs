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
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>Tests what is generated from the terms of the standards, and from the glossary of ECSS.</summary>
    [TestFixture]
    public class DefinitionsGeneratorTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");
        private static readonly StandardDesignation First = StandardDesignation.Parse("ECSS-X-ST-10C");
        private static readonly StandardDesignation Second = StandardDesignation.Parse("ECSS-X-ST-20C");
        private static readonly StandardDesignation OldGlossary = StandardDesignation.Parse("ECSS-S-ST-00-01C");
        private static readonly StandardDesignation Glossary = StandardDesignation.Parse("ECSS-S-ST-00-01C-Rev.1");

        private DirectoryInfo home = null!;
        private SageLayout layout = null!;
        private RequirementsGenerator requirements = null!;
        private DefinitionsGenerator generator = null!;

        [SetUp]
        public async Task SetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-definitions-{Guid.NewGuid():N}"));
            this.layout = new SageLayout(this.home);
            await this.Install("ECSS-X-ST-10C", "ECSS-X-ST-20C");
        }

        [TearDown]
        public void TearDown() => this.home.Delete(recursive: true);

        [Test]
        public async Task A_standard_without_terms_has_a_file_and_one_without_a_word_file_has_none()
        {
            this.Word(First, new SyntheticWord().Paragraph("heading 1", "Colours"));

            var result = await this.generator.GenerateAsync(Edition);

            Assert.Multiple(() =>
            {
                Assert.That(result.Written.Select(written => written.FullName), Is.EqualTo(new[] { this.layout.Definitions(Edition, First).FullName }));
                Assert.That(GeneratedFiles.Definitions(this.layout, Edition, First)!.Definitions, Is.Empty);
                Assert.That(GeneratedFiles.Definitions(this.layout, Edition, Second), Is.Null);
                SchemaCheck.Matches("definitions.schema.json", this.layout.Definitions(Edition, First));
            });
        }

        [Test]
        public async Task What_an_earlier_generation_wrote_goes_with_its_word_file()
        {
            this.Word(First, Terms());
            await this.generator.GenerateAsync(Edition);
            this.layout.Word(Edition, First).Delete(recursive: true);

            var result = await this.generator.GenerateAsync(Edition);

            Assert.Multiple(() =>
            {
                Assert.That(result.Outcome, Is.EqualTo(GenerationOutcome.Nothing));
                Assert.That(this.layout.Definitions(Edition, First).Exists, Is.False);
            });
        }

        [Test]
        public async Task Without_requirements_it_is_skipped_and_with_damaged_ones_refused()
        {
            var skipped = await this.generator.GenerateAsync(EditionId.Parse("ecss-2025-01-01"));
            this.Word(First, Terms());
            await File.WriteAllTextAsync(this.layout.Requirements(Edition, First).FullName, "{");

            Assert.Multiple(() =>
            {
                Assert.That(skipped.Outcome, Is.EqualTo(GenerationOutcome.Skipped));
                Assert.That(() => this.generator.GenerateAsync(Edition), Throws.InstanceOf<GenerationRefusedException>());
            });
        }

        [Test]
        public async Task The_newest_glossary_becomes_a_standard_without_requirements()
        {
            this.Word(OldGlossary, Terms());
            this.Word(Glossary, Terms());
            this.layout.Word(Edition, StandardDesignation.Parse("ECSS-S-ST-00-01C-Rev.2")).Create();

            await this.requirements.GenerateAsync(Edition);
            await this.generator.GenerateAsync(Edition);
            var standards = GeneratedFiles.Standards(this.layout, Edition).Standards;

            Assert.Multiple(() =>
            {
                Assert.That(standards.Select(each => each.Designation), Is.EqualTo(new[] { Glossary.ToString(), First.ToString(), Second.ToString() }), "a folder without a file does not count");
                Assert.That((standards[0].Status, standards[0].Title), Is.EqualTo((StandardStatus.Active, "Workshop")));
                Assert.That(GeneratedFiles.Requirements(this.layout, Edition, Glossary).Requirements, Is.Empty);
                Assert.That(GeneratedFiles.Definitions(this.layout, Edition, Glossary)!.Definitions.Single().Term, Is.EqualTo("gizmo"));
                Assert.That(this.layout.Requirements(Edition, OldGlossary).Exists, Is.False);
            });
        }

        [Test]
        public async Task A_glossary_that_the_earm_has_itself_is_not_added()
        {
            await this.Install("ECSS-S-ST-00-01C", "ECSS-X-ST-10C");
            this.Word(Glossary, Terms());

            await this.requirements.GenerateAsync(Edition);

            Assert.That(
                GeneratedFiles.Standards(this.layout, Edition).Standards.Select(each => each.Designation),
                Is.EqualTo(new[] { OldGlossary.ToString(), First.ToString() }));
        }

        private static SyntheticWord Terms() => new SyntheticWord()
            .Paragraph("Subtitle", "Workshop")
            .Paragraph("heading 1", "Terms")
            .Paragraph("heading 2", "Terms of this standard")
            .Paragraph("Definition1", "gizmo")
            .Paragraph("paragraph", "thing with a lid");

        private async Task Install(params string[] standards)
        {
            this.layout.Sources(Edition).Create();
            new SyntheticEarm()
                .DataSheet("Current DOORS1.0", [.. standards.Select((standard, index) => SyntheticEarm.Row(standard, "1a", $"X_0{index}", "The gizmo is red."))])
                .Save(Path.Combine(this.layout.Sources(Edition).FullName, EcssSource.WorkbookFileName));

            var reader = new WordFolderReader(this.layout, new WordReader());
            this.requirements = new RequirementsGenerator(this.layout, new EarmReader(), new WordEnrichment(reader));
            this.generator = new DefinitionsGenerator(this.layout, reader);
            await this.requirements.GenerateAsync(Edition);
        }

        private void Word(StandardDesignation standard, SyntheticWord word)
        {
            var folder = this.layout.Word(Edition, standard);
            folder.Create();
            word.Save(Path.Combine(folder.FullName, "a.docx"));
        }
    }
}
