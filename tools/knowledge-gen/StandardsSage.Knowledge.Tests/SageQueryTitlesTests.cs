// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Linq;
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
    /// Tests the titles in the answers of <see cref="SageQuery"/>, on a synthetic edition with a Word file of one of its two
    /// standards.
    /// </summary>
    [TestFixture]
    public class SageQueryTitlesTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private DirectoryInfo home = null!;
        private ServiceProvider provider = null!;
        private ISageQuery query = null!;

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-titles-{Guid.NewGuid():N}"));
            this.provider = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = this.home).BuildServiceProvider();
            this.query = this.provider.GetRequiredService<ISageQuery>();

            var layout = this.provider.GetRequiredService<ISageLayout>();
            layout.Sources(Edition).Create();
            new SyntheticEarm()
                .DataSheet(
                    "Current",
                    SyntheticEarm.Row("ECSS-X-ST-10C", "1.1a", "X_01", "The gizmo is blue."),
                    SyntheticEarm.Row("ECSS-X-ST-10C", "1.2a", "X_02", "The frobnicator is green."),
                    SyntheticEarm.Row("ECSS-X-ST-10C", "A.1.1<1>a", "X_03", "The purpose is described."),
                    SyntheticEarm.Row("ECSS-X-ST-10C", null, "X_04", "The lever is long."),
                    SyntheticEarm.Row("ECSS-X-ST-20C", "1a", "X_11", "The gizmo is flat."))
                .Save(Path.Combine(layout.Sources(Edition).FullName, EcssSource.WorkbookFileName));

            var word = layout.Word(Edition, StandardDesignation.Parse("ECSS-X-ST-10C"));
            word.Create();
            new SyntheticWord()
                .Paragraph("Subtitle", "Workshop")
                .Paragraph("heading 1", "Care")
                .Paragraph("heading 2", "Paint")
                .Paragraph("require:level1", "The gizmo is blue.")
                .Paragraph("heading 2", string.Empty)
                .Paragraph("require:level1", "The frobnicator is green.")
                .Paragraph("Annex1", "(normative) Wibble plan")
                .Paragraph("Annex2", "Contents")
                .Paragraph("Annex3", "Introduction")
                .Paragraph("require:level1", "The purpose is described.")
                .Save(Path.Combine(word.FullName, "a.docx"));

            Assert.That((await this.provider.GetRequiredService<ISageBuilder>().BuildAsync(Edition)).Refusal, Is.Null);
            this.provider.GetRequiredService<IEditionManifestStore>().Write(EditionManifest.Empty.WithEdition(new InstalledEdition
            {
                Edition = Edition.ToString(),
                LicenceAcceptedOn = new DateOnly(2026, 12, 1),
                Source = new EditionFile { FileName = "earm.xlsx", Sha256 = new string('0', 64), Verified = false },
            }));
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            this.provider.Dispose();
            this.home.Delete(recursive: true);
        }

        [Test]
        public void The_outline_has_the_titles_that_are_known()
        {
            var titled = this.query.Standard("ECSS-X-ST-10").Value!;
            var untitled = this.query.Standard("ECSS-X-ST-20").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(titled.Standard.Title, Is.EqualTo("Workshop"));
                Assert.That(titled.Clauses.Select(clause => (clause.Number, clause.Title)), Is.EqualTo(new[] { ("1", "Care"), ("1.1", "Paint"), ("1.2", null) }));
                Assert.That(titled.Annexes.Select(annex => (annex.Number, annex.Title)), Is.EqualTo(new[] { ("A", "Wibble plan") }));
                Assert.That(titled.Annexes[0].Clauses.Select(clause => clause.Title), Is.EqualTo(new[] { "Contents", "Introduction" }));
                Assert.That(untitled.Standard.Title, Is.Null);
                Assert.That(untitled.Clauses.Single().Title, Is.Null);
            });
        }

        [Test]
        public void An_answer_has_the_titles_from_the_top()
        {
            var requirement = this.query.Requirement("ECSS-X-ST-10", "A.1.1<1>a").Value!;
            var clause = this.query.Resolve("standardssage://ecss-2026-02-03/ECSS-X-ST-10C/clause/A.1").Value!.Clause!;

            Assert.Multiple(() =>
            {
                Assert.That(requirement.Titles, Is.EqualTo(new[]
                {
                    new ClauseTitle("A", "Wibble plan"), new ClauseTitle("A.1", "Contents"), new ClauseTitle("A.1.1", "Introduction"),
                }));
                Assert.That(clause.Titles, Is.EqualTo(new[] { new ClauseTitle("A", "Wibble plan"), new ClauseTitle("A.1", "Contents") }));
                Assert.That(this.query.Requirement("ECSS-X-ST-10", "1.2a").Value!.Titles, Is.EqualTo(new[] { new ClauseTitle("1", "Care") }));
                Assert.That(this.query.Requirement("ECSS-X-ST-20", "1a").Value!.Titles, Is.Empty);
            });
        }

        [Test]
        public void The_name_of_a_document_finds_the_annex_that_defines_it()
        {
            var result = this.query.Search("wibble plan").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(result.Hits.Select(hit => hit.SourceId), Is.EqualTo(new[] { "X_03" }), "which says neither word itself");
                Assert.That((result.Hits[0].StandardTitle, result.Hits[0].Titles[0].Title), Is.EqualTo(("Workshop", "Wibble plan")));
                Assert.That(result.Hits[0].Matched, Is.EqualTo(new[] { "wibble", "plan" }));
                Assert.That(result.Coverage, Is.Null);
                Assert.That(this.query.Search("flat").Value!.Hits.Single().StandardTitle, Is.Null);
            });
        }

        [Test]
        public void The_title_of_a_standard_finds_its_requirements()
        {
            var hits = this.query.Search("workshop").Value!.Hits;

            Assert.Multiple(() =>
            {
                Assert.That(hits.Select(hit => hit.SourceId), Is.EquivalentTo(new[] { "X_01", "X_02", "X_03", "X_04" }));
                Assert.That(hits.Select(hit => hit.Matched), Is.All.EqualTo(new[] { "workshop" }));
                Assert.That(hits.Single(hit => hit.SourceId == "X_04").Titles, Is.Empty, "it has no number, and so no clause");
            });
        }

        [Test]
        public async Task Knowledge_from_before_the_titles_is_refused_with_what_to_do()
        {
            var layout = this.provider.GetRequiredService<ISageLayout>();
            var file = layout.Requirements(Edition, StandardDesignation.Parse("ECSS-X-ST-20C"));
            var current = await File.ReadAllTextAsync(file.FullName);
            Assert.That(current, Does.Contain("\"clauses\": [],"));

            try
            {
                await File.WriteAllTextAsync(file.FullName, current.Replace("\"clauses\": [],", string.Empty, StringComparison.Ordinal));

                Assert.That(
                    () => this.query.Requirement("ECSS-X-ST-20", "1a"),
                    Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.Contains("Generate the edition again"));
            }
            finally
            {
                await File.WriteAllTextAsync(file.FullName, current);
            }
        }
    }
}
