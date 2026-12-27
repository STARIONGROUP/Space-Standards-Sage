// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests what <see cref="SageQuery"/> says of definitions and tables when something is missing or does not fit, each on a
    /// synthetic edition of its own, without the glossary.
    /// </summary>
    [TestFixture]
    public class SageQueryWordFilesTests
    {
        private const string Address = "standardssage://ecss-2026-02-03/ECSS-X-ST-10C";

        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");
        private static readonly StandardDesignation Standard = StandardDesignation.Parse("ECSS-X-ST-10C");
        private static readonly StandardDesignation Superseded = StandardDesignation.Parse("ECSS-X-ST-10B");
        private static readonly StandardDesignation Glossary = StandardDesignation.Parse("ECSS-S-ST-00-01C");

        private DirectoryInfo home = null!;
        private ServiceProvider provider = null!;
        private ISageLayout layout = null!;
        private ISageQuery query = null!;

        [SetUp]
        public void SetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-words-{Guid.NewGuid():N}"));
            this.provider = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = this.home).BuildServiceProvider();
            this.layout = this.provider.GetRequiredService<ISageLayout>();
            this.query = this.provider.GetRequiredService<ISageQuery>();
        }

        [TearDown]
        public void TearDown()
        {
            this.provider.Dispose();
            this.home.Delete(recursive: true);
        }

        [Test]
        public async Task Without_a_word_file_the_way_out_is_to_import_it()
        {
            await this.Build(null);

            Assert.That(this.Messages(), Has.All.Contains("no Word file").And.None.Contains("standards-sage generate"));
        }

        [Test]
        public async Task With_a_word_file_that_nothing_was_generated_from_the_way_out_is_to_generate()
        {
            await this.Build(null);
            this.Word(Standard, Terms().Paragraph("Definition1", "wibble").Paragraph("paragraph", "thing that wobbles"));

            Assert.That(this.Messages(), Has.All.Contains("standards-sage generate").And.None.Contains("import-word"));
        }

        [Test]
        public async Task The_word_file_of_another_standard_does_not_count()
        {
            await this.Build(null);
            this.Word(StandardDesignation.Parse("ECSS-X-ST-10C-Rev.1"), Terms());
            this.layout.Word(Edition, Standard).Create();

            Assert.Multiple(() =>
            {
                Assert.That(this.query.Definition("wibble", "ECSS-X-ST-10").Unavailable, Does.Contain("import-word"));
                Assert.That(this.query.Search("gizmo").Value!.Warnings.Single(), Does.EndWith("because no Word file of what was searched is imported."));
            });
        }

        [Test]
        public async Task The_word_file_of_a_superseded_standard_only_counts_when_it_is_asked_for()
        {
            this.Word(Superseded, Terms().Paragraph("Definition1", "wibble").Paragraph("paragraph", "old thing"));
            await this.Build(null);

            var before = this.query.Definition("wibble").Unavailable;
            this.Word(Glossary, Terms());
            var after = this.query.Definition("wibble").Unavailable;

            Assert.Multiple(() =>
            {
                Assert.That(this.query.Definition("wibble", "ECSS-X-ST-10", issue: "B").Value!.Definitions.Single().Text, Is.EqualTo("old thing"));
                Assert.That(before, Does.Contain("no Word file of an active standard").And.Contain("import-word").And.Not.Contain("standards-sage generate"));
                Assert.That(after, Does.Contain("standards-sage generate").And.Not.Contain("import-word"), "the glossary is not among the standards yet");
            });
        }

        [Test]
        public async Task An_answer_that_is_found_without_the_glossary_says_so()
        {
            await this.Build(Terms().Paragraph("Definition1", "wibble").Paragraph("paragraph", "thing that wobbles"));

            var without = this.query.Definition("wibble").Value!;
            this.Word(Glossary, Terms().Paragraph("Definition1", "wibble").Paragraph("paragraph", "thing"));
            var imported = this.query.Definition("wibble").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(without.Definitions.Single().Text, Is.EqualTo("thing that wobbles"));
                Assert.That(without.Warnings.Single(), Does.StartWith("The glossary ECSS-S-ST-00-01 is not imported.").And.Contain("import-word"));
                Assert.That(imported.Warnings.Single(), Does.StartWith("The glossary ECSS-S-ST-00-01 is imported, but").And.Contain("standards-sage generate"));
            });
        }

        [Test]
        public async Task Of_the_standards_whose_terms_apply_each_has_its_own_way_out()
        {
            await this.Build(new SyntheticWord()
                .Paragraph("heading 1", "Terms")
                .Paragraph("paragraph", "The terms from ECSS-S-ST-00-01 and ECSS-X-ST-20 apply.")
                .Paragraph("heading 2", "Terms of this standard")
                .Paragraph("Definition1", "wibble").Paragraph("paragraph", "thing that wobbles"));

            var none = this.query.Definition("gizmo", "ECSS-X-ST-10").Miss!.Message;
            this.Word(Glossary, Terms());
            var one = this.query.Definition("gizmo", "ECSS-X-ST-10").Miss!.Message;
            this.Word(StandardDesignation.Parse("ECSS-X-ST-20C"), Terms());
            var both = this.query.Definition("gizmo", "ECSS-X-ST-10").Miss!.Message;

            Assert.Multiple(() =>
            {
                Assert.That(none, Does.Contain("not known here: ECSS-S-ST-00-01, ECSS-X-ST-20. Import").And.Not.Contain("standards-sage generate"));
                Assert.That(one, Does.Contain("not known here: ECSS-X-ST-20. Import").And.Contain("is imported: ECSS-S-ST-00-01. Generate"));
                Assert.That(both, Does.Contain("is imported: ECSS-S-ST-00-01, ECSS-X-ST-20. Generate").And.Not.Contain("import-word"));
            });
        }

        [Test]
        public async Task Of_a_standard_whose_terms_apply_a_superseded_revision_does_not_count()
        {
            this.Word(StandardDesignation.Parse("ECSS-X-ST-20B"), Terms().Paragraph("Definition1", "gizmo").Paragraph("paragraph", "old thing"));
            await this.Build(new SyntheticWord()
                .Paragraph("heading 1", "Terms")
                .Paragraph("paragraph", "The terms from ECSS-X-ST-20 apply.")
                .Paragraph("heading 2", "Terms of this standard")
                .Paragraph("Definition1", "wibble").Paragraph("paragraph", "thing that wobbles"));

            Assert.Multiple(() =>
            {
                Assert.That(this.query.Definition("gizmo", "ECSS-X-ST-20", issue: "B").Value!.Definitions.Single().Text, Is.EqualTo("old thing"));
                Assert.That(
                    this.query.Definition("gizmo", "ECSS-X-ST-10").Miss!.Message,
                    Does.Contain("not known here: ECSS-X-ST-20. Import").And.Not.Contain("standards-sage generate"));
            });
        }

        [Test]
        public async Task A_term_in_a_clause_without_a_certain_number_is_cited_by_its_name()
        {
            await this.Build(
                new SyntheticWord()
                    .Paragraph("heading 1", "Colours").Paragraph("require:level1", "The gizmo is red.")
                    .Paragraph("heading 1", "Terms").Paragraph("heading 2", "Terms of this standard")
                    .Paragraph("Definition1", "wibble").Paragraph("paragraph", "thing that wobbles")
                    .Paragraph("heading 1", "Levers").Paragraph("require:level1", "The lever is long and blue."),
                ("4a", "The lever is long and blue."));

            var answer = this.query.Definition("wibble").Value!.Definitions.Single();

            Assert.That(
                (answer.Number, answer.Citation, answer.Address),
                Is.EqualTo(((string?)null, "ECSS-X-ST-10C, definition of wibble", $"{Address}/def/wibble")),
                "the third heading is clause 4 of the requirements, so which one has no number is not known");
        }

        [Test]
        public async Task What_does_not_belong_to_the_definitions_is_refused()
        {
            await this.Build(Terms().Paragraph("Definition1", "wibble").Paragraph("paragraph", "thing that wobbles"));
            await this.Change(document => document["definitions"]!.AsArray().Clear());

            Assert.That(
                () => this.query.Search("wibble"),
                Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.Contains("does not belong to its definitions"));

            await this.Change(document => document["schemaVersion"] = "0.9.0");

            Assert.That(
                () => this.query.Definition("wibble"),
                Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.Contains("generated by another version"));
        }

        [Test]
        public async Task A_search_gives_a_few_definitions_and_more_when_only_those_are_asked()
        {
            var word = Terms();

            foreach (var number in Enumerable.Range(1, 12))
            {
                word.Paragraph("Definition1", $"wibble {number}").Paragraph("paragraph", $"thing {number}");
            }

            await this.Build(word);

            Assert.Multiple(() =>
            {
                Assert.That(this.query.Search("wibble").Value!.Definitions, Has.Count.EqualTo(5));
                Assert.That(this.query.Search("wibble", new SearchFilter { Kind = RequirementKind.Definition }, limit: 8).Value!.Definitions, Has.Count.EqualTo(8));
            });
        }

        private static SyntheticWord Terms() => new SyntheticWord().Paragraph("heading 1", "Terms").Paragraph("heading 2", "Terms of this standard");

        /// <summary>Gives each message about something that is not known.</summary>
        /// <returns>The messages.</returns>
        private string?[] Messages() =>
        [
            this.query.Definition("wibble").Unavailable,
            this.query.Definition("wibble", "ECSS-X-ST-10").Unavailable,
            this.query.Resolve($"{Address}/def/wibble").Unavailable,
            this.query.Resolve($"{Address}/table/1-1").Unavailable,
            this.query.Requirement("ECSS-X-ST-10", "2a").Value!.Warnings.Single(),
            this.query.Checklist(new ReviewScope { Standard = "ECSS-X-ST-10" }).Value!.Warnings.Single(),
            this.query.Search("gizmo").Value!.Warnings.Single(),
        ];

        private async Task Change(Action<JsonNode> change)
        {
            var file = this.layout.Definitions(Edition, Standard).FullName;
            var document = JsonNode.Parse(await File.ReadAllTextAsync(file))!;
            change(document);
            await File.WriteAllTextAsync(file, document.ToJsonString());
        }

        private void Word(StandardDesignation standard, SyntheticWord word)
        {
            var folder = this.layout.Word(Edition, standard);
            folder.Create();
            word.Save(Path.Combine(folder.FullName, "a.docx"));
        }

        private async Task Build(SyntheticWord? word, params (string Number, string Text)[] others)
        {
            this.layout.Sources(Edition).Create();
            new SyntheticEarm()
                .DataSheet(
                    "Current",
                    [
                        SyntheticEarm.Row("ECSS-X-ST-10C", "1a", "X_01", "The gizmo is red."),
                        SyntheticEarm.Row("ECSS-X-ST-20C", "1a", "X_21", "The handle is new."),
                        .. others.Append(("2a", "The gizmo is as in Table 1-1.")).Select((each, index) => SyntheticEarm.Row("ECSS-X-ST-10C", each.Item1, $"X_1{index}", each.Item2)),
                    ])
                .DataSheet(
                    "Superseded",
                    SyntheticEarm.Row("ECSS-X-ST-10B", "1a", "X_01", "The gizmo is grey.", project: "ECSS - Superseded v1.0"),
                    SyntheticEarm.Row("ECSS-X-ST-20B", "1a", "X_21", "The gizmo is old.", project: "ECSS - Superseded v1.0"))
                .Save(Path.Combine(this.layout.Sources(Edition).FullName, EcssSource.WorkbookFileName));

            if (word is not null)
            {
                this.Word(Standard, word);
            }

            Assert.That((await this.provider.GetRequiredService<ISageBuilder>().BuildAsync(Edition)).Refusal, Is.Null);
            this.provider.GetRequiredService<IEditionManifestStore>().Write(EditionManifest.Empty.WithEdition(new InstalledEdition
            {
                Edition = Edition.ToString(),
                LicenceAcceptedOn = new DateOnly(2026, 12, 1),
                Source = new EditionFile { FileName = "earm.xlsx", Sha256 = new string('0', 64), Verified = false },
            }));
        }
    }
}
