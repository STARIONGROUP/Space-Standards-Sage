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
    /// Tests <see cref="SageQuery.FindStandards"/> on a synthetic edition in which one standard is about the gizmo, one mentions it
    /// among much else, and one has a single requirement.
    /// </summary>
    [TestFixture]
    public class SageQueryTopicsTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private DirectoryInfo home = null!;
        private ServiceProvider provider = null!;
        private ISageQuery query = null!;

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-topics-{Guid.NewGuid():N}"));
            this.provider = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = this.home).BuildServiceProvider();
            this.query = this.provider.GetRequiredService<ISageQuery>();

            var layout = this.provider.GetRequiredService<ISageLayout>();
            layout.Sources(Edition).Create();
            new SyntheticEarm()
                .DataSheet(
                    "Current",
                    [
                        SyntheticEarm.Row("ECSS-X-ST-10C", "4.1a", "X_01", "The wibble has a gizmo and an FMEA."),
                        .. Enumerable.Range(2, 20).Select(number =>
                            SyntheticEarm.Row("ECSS-X-ST-10C", $"4.{number}a", $"X_{number:00}", $"The wibble has step {number}.")),
                        SyntheticEarm.Row("ECSS-X-ST-20C", "5.1a", "X_31", "The gizmo is dry."),
                        SyntheticEarm.Row("ECSS-X-ST-20C", "5.2a", "X_32", "The gizmo of the gizmo is a gizmo."),
                        SyntheticEarm.Row("ECSS-X-ST-20C", "5.2b", "X_33", "The gizmo of the gizmo is dry."),
                        SyntheticEarm.Row("ECSS-X-ST-20C", "5.3a", "X_34", "The gizmo has a long, thin, flat, round and clean box."),
                        SyntheticEarm.Row("ECSS-X-ST-20C", "5.4a", "X_35", "The gizmo has a long, thin, flat, round, clean, light and old box."),
                        SyntheticEarm.Row("ECSS-Y-ST-30C", "3a", "Y_01", "The frobnicator is as told elsewhere."),
                        SyntheticEarm.Row("ECSS-Y-ST-40C", null, "Y_11", "The lever is long."),
                        .. Enumerable.Range(1, 10).Select(number =>
                            SyntheticEarm.Row("ECSS-Y-ST-50C", $"4.{number}a", $"Y_5{number:00}", "The frobnicator of the frobnicator.")),
                        SyntheticEarm.Row("ECSS-Y-ST-50C", "4.11a", "Y_511", "The WBS is on the blue wall of the old, dry, round and clean cellar."),
                        .. Enumerable.Range(1, 30).Select(number =>
                            SyntheticEarm.Row("ECSS-Y-ST-60C", $"4.{number}a", $"Y_6{number:00}", $"The WBS has part {number}.")),
                        SyntheticEarm.Row("ECSS-Y-ST-70C", "4.1a", "Y_701", "The cradle test meeting (CTM) is short."),
                        SyntheticEarm.Row("ECSS-Y-ST-71C", "4.1a", "Y_711", "A cradle test meeting is dull."),
                        .. Enumerable.Range(1, 12).Select(number =>
                            SyntheticEarm.Row("ECSS-Y-ST-72C", $"4.{number}a", $"Y_72{number:00}", "The test of the test is a test.")),
                    ])
                .DataSheet(
                    "Superseded",
                    SyntheticEarm.Row("ECSS-X-ST-20B", "5.1a", "X_31", "The gizmo of the gizmo is a gizmo.", project: "ECSS - Superseded v1.0"))
                .Save(Path.Combine(layout.Sources(Edition).FullName, EcssSource.WorkbookFileName));

            var word = layout.Word(Edition, StandardDesignation.Parse("ECSS-X-ST-20C"));
            word.Create();
            new SyntheticWord()
                .Paragraph("Subtitle", "Workshop")
                .Paragraph("heading 1", "Care")
                .Paragraph("heading 2", "Paint")
                .Paragraph("require:level1", "The gizmo is dry.")
                .Paragraph("heading 2", "Shelf")
                .Paragraph("require:level1", "The gizmo of the gizmo is a gizmo.")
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
        public void The_standard_that_is_about_the_topic_comes_first_with_its_best_clauses()
        {
            var result = this.query.FindStandards("the gizmos");
            var answer = result.Value!;
            var first = answer.Standards[0];

            Assert.Multiple(() =>
            {
                Assert.That(answer.Standards.Select(standard => standard.Standard), Is.EqualTo(new[] { "ECSS-X-ST-20C", "ECSS-X-ST-10C" }), "not the superseded one");
                Assert.That((answer.Total, answer.Coverage, answer.Unmatched.Count), Is.EqualTo((2, (SearchCoverage?)null, 0)));
                Assert.That((first.Address, first.Title), Is.EqualTo(("standardssage://ecss-2026-02-03/ECSS-X-ST-20C", "Workshop")));
                Assert.That(first.Matched, Is.EqualTo(new[] { "gizmos" }), "as it was asked");
                Assert.That(first.Clauses.Select(clause => clause.Number), Is.EqualTo(new[] { "5.2", "5.1", "5.3" }), "each once, and three at most");
                Assert.That(first.Clauses[0].Address, Is.EqualTo("standardssage://ecss-2026-02-03/ECSS-X-ST-20C/clause/5.2"));
                Assert.That(answer.Standards[1].Title, Is.Null, "no Word file of it is imported");
                Assert.That(result.Grounding, Is.EqualTo(new Grounding(
                    GroundingTier.Derived, "ecss-2026-02-03", "knowledge/ecss/ecss-2026-02-03/search-index.json")));
            });
        }

        [Test]
        public void A_clause_has_its_titles_and_an_address_that_gives_it()
        {
            var clause = this.query.FindStandards("shelf").Value!.Standards.Single().Clauses.Single();

            Assert.Multiple(() =>
            {
                Assert.That(clause.Titles.Select(title => title.Title), Is.EqualTo(new[] { "Care", "Shelf" }));
                Assert.That(this.query.Resolve(clause.Address).Value?.Clause?.Number, Is.EqualTo(clause.Number));
            });
        }

        [Test]
        public void A_standard_without_numbers_is_found_without_clauses()
        {
            var standard = this.query.FindStandards("lever").Value!.Standards.Single();

            Assert.That((standard.Standard, standard.Clauses.Count), Is.EqualTo(("ECSS-Y-ST-40C", 0)));
        }

        [Test]
        public void Only_as_many_standards_are_given_as_asked_for_and_all_are_counted()
        {
            var answer = this.query.FindStandards("gizmo", limit: 1).Value!;

            Assert.That((answer.Standards.Single().Standard, answer.Total), Is.EqualTo(("ECSS-X-ST-20C", 2)));
        }

        [TestCase("x", null, "ECSS-X-ST-20C ECSS-X-ST-10C")]
        [TestCase(null, "X-10", "ECSS-X-ST-10C")]
        [TestCase("Y", null, "", Description = "there are standards of the branch, and none deals with it")]
        public void The_standards_are_limited_to_a_branch_or_discipline(string? branch, string? discipline, string expected)
        {
            var answer = this.query.FindStandards("gizmo", branch, discipline).Value!;

            Assert.That(string.Join(' ', answer.Standards.Select(standard => standard.Standard)), Is.EqualTo(expected));
        }

        [Test]
        public void A_branch_discipline_or_edition_that_is_not_there_is_a_miss()
        {
            Assert.Multiple(() =>
            {
                Assert.That(this.query.FindStandards("gizmo", branch: "Z").Miss?.Suggestions, Is.EqualTo(new[] { "X", "Y" }));
                Assert.That(this.query.FindStandards("gizmo", discipline: "X-99").Miss?.Reason, Is.EqualTo(MissReason.Filter));
                Assert.That(this.query.FindStandards("gizmo", edition: "ecss-2020-01-01").Miss?.Reason, Is.EqualTo(MissReason.Edition));
            });
        }

        [TestCase("wibble FMEA", 10, null, "")]
        [TestCase("gizmo WBS", 10, SearchCoverage.Weak, "WBS")]
        [TestCase("gizmo FMEA", 1, SearchCoverage.Weak, "FMEA", Description = "only in a standard that is not given")]
        [TestCase("unicorn", 10, SearchCoverage.None, "")]
        public void What_is_known_to_be_missing_is_said(string topic, int limit, SearchCoverage? coverage, string unmatched)
        {
            var answer = this.query.FindStandards(topic, branch: "X", limit: limit).Value!;

            Assert.That((answer.Coverage, string.Join(' ', answer.Unmatched)), Is.EqualTo((coverage, unmatched)));
        }

        [Test]
        public void A_word_beyond_the_best_requirements_of_a_standard_is_not_missing()
        {
            var answer = this.query.FindStandards("frobnicator WBS", discipline: "Y-50").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Standards.Single().Matched, Is.EqualTo(new[] { "frobnicator", "WBS" }));
                Assert.That(answer.Standards.Single().Clauses.Select(clause => clause.Number), Has.None.EqualTo("4.11"), "it is not among the best");
                Assert.That((answer.Coverage, answer.Unmatched.Count), Is.EqualTo(((SearchCoverage?)null, 0)));
            });
        }

        [Test]
        public void An_abbreviation_finds_what_has_it_in_full_and_not_what_has_one_word_of_it()
        {
            var answer = this.query.FindStandards("CTM").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Standards.Select(standard => standard.Standard), Is.EqualTo(new[] { "ECSS-Y-ST-70C", "ECSS-Y-ST-71C" }), "not the one that is only about a test");
                Assert.That(answer.Standards.Select(standard => standard.Matched.Single()), Has.All.EqualTo("CTM"));
                Assert.That((answer.Total, answer.Coverage), Is.EqualTo((2, (SearchCoverage?)null)));
            });
        }

        [Test]
        public void An_argument_that_cannot_be_used_is_refused()
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => this.query.FindStandards(" "), Throws.ArgumentException);
                Assert.That(() => this.query.FindStandards("gizmo", limit: 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
                Assert.That(() => this.query.FindStandards("gizmo", limit: SageQuery.MaximumHits + 1), Throws.InstanceOf<ArgumentOutOfRangeException>());
            });
        }
    }
}
