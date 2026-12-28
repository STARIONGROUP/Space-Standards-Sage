// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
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
    /// Tests <see cref="SageQuery.Search"/> on a synthetic edition, generated from a workbook as a real one is.
    /// </summary>
    [TestFixture]
    public class SageQuerySearchTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private DirectoryInfo home = null!;
        private ServiceProvider provider = null!;
        private ISageQuery query = null!;

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-search-{Guid.NewGuid():N}"));
            this.provider = await Installed(this.home);
            this.query = this.provider.GetRequiredService<ISageQuery>();
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            this.provider.Dispose();
            this.home.Delete(recursive: true);
        }

        [Test]
        public void A_hit_has_its_address_clause_and_excerpt()
        {
            var result = this.query.Search("frobnicator colours");
            var hit = result.Value!.Hits.Single();

            Assert.Multiple(() =>
            {
                Assert.That(hit.Address, Is.EqualTo("standardssage://ecss-2026-02-03/ECSS-X-ST-10C-Rev.1/req/5.1a"));
                Assert.That((hit.Standard, hit.Status), Is.EqualTo(("ECSS-X-ST-10C-Rev.1", StandardStatus.Active)));
                Assert.That((hit.Number, hit.SourceId, hit.Clause), Is.EqualTo(("5.1a", "X_01", "5.1")));
                Assert.That(hit.Kind, Is.EqualTo(RequirementKind.Requirement));
                Assert.That(hit.Excerpt, Is.EqualTo("The frobnicator has a colour."));
                Assert.That(hit.Matched, Is.EqualTo(new[] { "frobnicator", "colours" }), "as they were asked");
                Assert.That(result.Value!.Copyright, Does.Contain("European Space Agency"));
                Assert.That(result.Value.Warnings.Single(), Does.StartWith("No tables"), "no Word file is imported");
                Assert.That(result.Grounding, Is.EqualTo(new Grounding(
                    GroundingTier.Derived, "ecss-2026-02-03", "knowledge/ecss/ecss-2026-02-03/search-index.json")));
            });
        }

        [TestCase("9.2b", "9.2a", "9.2c")]
        [TestCase("9.2a", null, "9.2b", Description = "the one before it is in another clause")]
        [TestCase("9.2c", "9.2b", null)]
        [TestCase("9.1a", null, null)]
        [TestCase("X_01", null, "5.1b", Description = "the placeholder of a deleted requirement is between them")]
        [TestCase("X_03", "5.1a", "X_04", Description = "the number of the next one is that of this one too")]
        [TestCase("X_04", "5.1b", null, Description = "the next one is in no clause")]
        [TestCase("X_05", null, null, Description = "it is in no clause itself")]
        [TestCase("10.1a", null, "10.1b", Description = "the placeholder between them has no number")]
        [TestCase("10.1b", "10.1a", null)]
        [TestCase("10.2a", null, "10.2b", Description = "the clause of the one between them is not known")]
        [TestCase("10.2b", "10.2a", null)]
        public void A_hit_names_the_requirements_beside_it_in_its_clause(string requirement, string? previous, string? next)
        {
            var hits = this.query.Search("frobnicator gizmo paint cellar door", limit: SageQuery.MaximumHits).Value!.Hits;
            var hit = hits.Single(hit => requirement == hit.SourceId || requirement == hit.Number);

            Assert.That((hit.Previous, hit.Next), Is.EqualTo((previous, next)));
        }

        [Test]
        public void Every_hit_has_an_address_that_gives_that_requirement()
        {
            var hits = this.query.Search("gizmo wibble", new SearchFilter { Status = SearchStatus.Any }, SageQuery.MaximumHits).Value!.Hits;

            Assert.Multiple(() =>
            {
                Assert.That(hits.Select(hit => hit.Number), Has.Some.Null);

                foreach (var hit in hits)
                {
                    var requirement = this.query.Resolve(hit.Address).Value?.Requirement;
                    Assert.That((requirement?.Standard, requirement?.SourceId), Is.EqualTo((hit.Standard, hit.SourceId)), hit.Address);
                }
            });
        }

        [TestCase("gizmo lever", "6.1b", Description = "a rare word counts for more than a common one")]
        [TestCase("spring", "6.2b 6.2a", Description = "a repeated word counts for more")]
        [TestCase("wheel", "6.3b 6.3a", Description = "a word in a short text counts for more")]
        [TestCase("hinge", "6.4a 6.4b", Description = "equal ones are in the order of the standard")]
        [TestCase("bolt", "6.5a", Description = "a note is searched too")]
        public void The_best_match_comes_first(string question, string expected)
        {
            var numbers = this.query.Search(question).Value!.Hits.Select(hit => hit.Number).ToList();

            Assert.That(numbers.Take(expected.Split(' ').Length), Is.EqualTo(expected.Split(' ')));
        }

        [Test]
        public void The_other_spelling_of_a_word_finds_the_same()
        {
            var hit = this.query.Search("frobnicator color").Value!.Hits.Single();

            Assert.That((hit.Number, string.Join(' ', hit.Matched)), Is.EqualTo(("5.1a", "frobnicator color")));
        }

        [TestCase("crates that were accepted", "accepted crates")]
        [TestCase("accepting a crate", "accepting crate")]
        public void Another_form_of_a_word_finds_the_same(string question, string matched)
        {
            var hit = this.query.Search(question).Value!.Hits.First();

            Assert.That((hit.Number, string.Join(' ', hit.Matched.Order())), Is.EqualTo(("8.1a", matched)));
        }

        [Test]
        public void The_long_form_finds_the_abbreviation()
        {
            var hits = this.query.Search("cradle test meetings").Value!.Hits;
            var abbreviated = hits.Single(hit => hit.Number == "8.3a");

            Assert.Multiple(() =>
            {
                Assert.That(abbreviated.Matched, Is.EqualTo(new[] { "cradle", "test", "meetings" }), "as they were asked");
                Assert.That(hits.Select(hit => hit.Number), Is.EquivalentTo(new[] { "8.2a", "8.3a", "8.4a" }));
            });
        }

        [TestCase("CTM")]
        [TestCase("CTMs")]
        public void The_abbreviation_finds_the_long_form(string question)
        {
            var answer = this.query.Search(question).Value!;
            var inFull = answer.Hits.Single(hit => hit.Number == "8.4a");

            Assert.Multiple(() =>
            {
                Assert.That(inFull.Matched, Is.EqualTo(new[] { question }));
                Assert.That(answer.Hits.Select(hit => hit.Number), Has.Some.EqualTo("8.3a"));
                Assert.That((answer.Coverage, answer.Unmatched.Count), Is.EqualTo(((SearchCoverage?)null, 0)));
            });
        }

        [Test]
        public void A_part_of_a_long_form_does_not_stand_for_the_abbreviation()
        {
            Assert.That(this.query.Search("cradle meeting").Value!.Hits.Select(hit => hit.Number), Is.EquivalentTo(new[] { "8.2a", "8.4a" }));
        }

        [Test]
        public void What_a_clause_is_about_counts_for_each_requirement_in_it()
        {
            var hits = this.query.Search("cellar paint").Value!.Hits.Select(hit => hit.Number);

            // 9.2b says the same as 9.1a, and comes first since its clause is about the cellar. The door of that
            // clause has none of the words, so it is no hit.
            Assert.That(hits, Is.EqualTo(new[] { "9.2a", "9.2b", "9.1a" }));
        }

        [Test]
        public void Only_as_many_hits_are_given_as_asked_for_and_all_are_counted()
        {
            var ten = this.query.Search("gizmo").Value!;
            var two = this.query.Search("gizmo", limit: 2).Value!;

            Assert.Multiple(() =>
            {
                Assert.That(ten.Hits, Has.Count.EqualTo(10));
                Assert.That(ten.Total, Is.GreaterThan(10));
                Assert.That(two.Hits.Select(hit => hit.Address), Is.EqualTo(ten.Hits.Take(2).Select(hit => hit.Address)));
                Assert.That(two.Total, Is.EqualTo(ten.Total));
            });
        }

        [Test]
        public void A_deleted_requirement_is_not_found()
        {
            Assert.That(this.query.Search("deleted moved").Value!.Hits, Is.Empty);
        }

        [TestCase(null, "ECSS-X-ST-10C-Rev.1 ECSS-Y-ST-20C")]
        [TestCase(SearchStatus.Active, "ECSS-X-ST-10C-Rev.1 ECSS-Y-ST-20C")]
        [TestCase(SearchStatus.Superseded, "ECSS-X-ST-10C")]
        [TestCase(SearchStatus.Any, "ECSS-X-ST-10C ECSS-X-ST-10C-Rev.1 ECSS-Y-ST-20C")]
        public void Superseded_standards_are_searched_only_when_asked_for(SearchStatus? status, string expected)
        {
            Assert.That(this.Standards(new SearchFilter { Status = status }), Is.EqualTo(expected.Split(' ')));
        }

        [TestCase("y", null, null, "ECSS-Y-ST-20C")]
        [TestCase(null, " x-10 ", null, "ECSS-X-ST-10C-Rev.1")]
        [TestCase("Y", "Y-20", null, "ECSS-Y-ST-20C")]
        [TestCase(null, null, "ECSS-X-ST-10", "ECSS-X-ST-10C-Rev.1")]
        [TestCase(null, null, "ECSS-X-ST-10C", "ECSS-X-ST-10C")]
        [TestCase("X", null, "ECSS-X-ST-10", "ECSS-X-ST-10C-Rev.1")]
        public void A_search_is_limited_to_a_branch_discipline_or_standard(string? branch, string? discipline, string? standard, string expected)
        {
            Assert.That(
                this.Standards(new SearchFilter { Branch = branch, Discipline = discipline, Standard = standard }),
                Is.EqualTo(new[] { expected }));
        }

        [Test]
        public void A_search_is_limited_to_a_kind()
        {
            var answer = this.query.Search("gizmo", new SearchFilter { Kind = RequirementKind.Recommendation }).Value!;

            Assert.That(answer.Hits.Select(hit => hit.Number), Is.EqualTo(new[] { "6.6a" }));
            Assert.That(answer.Total, Is.EqualTo(1));
        }

        [Test]
        public void A_search_in_a_superseded_standard_says_so()
        {
            var answer = this.query.Search("gizmo", new SearchFilter { Standard = "ECSS-X-ST-10C" }).Value!;

            Assert.That(answer.Hits.Single().Status, Is.EqualTo(StandardStatus.Superseded));
            Assert.That(answer.Warnings[0], Does.Contain("superseded").And.Contain("ECSS-X-ST-10C Rev.1"));
        }

        [Test]
        public void A_filter_that_nothing_fits_gives_no_value_and_what_there_is()
        {
            var branch = this.query.Search("gizmo", new SearchFilter { Branch = "Z" });
            var discipline = this.query.Search("gizmo", new SearchFilter { Discipline = "X-99" });
            var both = this.query.Search("gizmo", new SearchFilter { Branch = "X", Discipline = "Y-20" });

            Assert.Multiple(() =>
            {
                Assert.That((branch.Value, branch.Miss?.Reason), Is.EqualTo(((SearchAnswer?)null, (MissReason?)MissReason.Filter)));
                Assert.That(branch.Miss?.Message, Is.EqualTo("None of these standards is of branch Z."));
                Assert.That(branch.Miss?.Suggestions, Is.EqualTo(new[] { "X", "Y" }));
                Assert.That(discipline.Miss?.Suggestions, Is.EqualTo(new[] { "X-10", "Y-20" }));
                Assert.That(both.Miss?.Suggestions, Is.EqualTo(new[] { "X-10" }));
                Assert.That(
                    this.query.Search("gizmo", new SearchFilter { Standard = "ECSS-X-ST-99" }).Miss?.Reason, Is.EqualTo(MissReason.Standard));
                Assert.That(this.query.Search("gizmo", edition: "ecss-2020-01-01").Miss?.Reason, Is.EqualTo(MissReason.Edition));
            });
        }

        [TestCase("gizmo lever", null, "")]
        [TestCase("gizmo unicorn", null, "", Description = "an ordinary word that is not found gives no warning")]
        [TestCase("gizmo WBS", null, "", Description = "an abbreviation that is found")]
        [TestCase("gizmo FMEA", SearchCoverage.Weak, "FMEA")]
        [TestCase("gizmo FMEAs of ECSS-Z-ST-99C", SearchCoverage.Weak, "FMEAs ECSS-Z-ST-99C")]
        [TestCase("GIZMO UNICORN", null, "", Description = "a long word in capitals is no abbreviation")]
        [TestCase("FMEA", SearchCoverage.None, "FMEA")]
        [TestCase("unicorn", SearchCoverage.None, "")]
        [TestCase("what is the", SearchCoverage.None, "", Description = "no word to search for")]
        public void What_is_known_to_be_missing_is_said(string question, SearchCoverage? coverage, string unmatched)
        {
            var answer = this.query.Search(question).Value!;

            Assert.That(answer.Coverage, Is.EqualTo(coverage));
            Assert.That(string.Join(' ', answer.Unmatched), Is.EqualTo(unmatched));
        }

        [Test]
        public void An_abbreviation_only_in_a_requirement_that_is_not_among_the_hits_is_a_warning()
        {
            var one = this.query.Search("wibble lever WBS", limit: 1).Value!;
            var all = this.query.Search("wibble lever WBS", limit: SageQuery.MaximumHits).Value!;

            Assert.That(one.Hits.Single().Number, Is.EqualTo("6.1b"));
            Assert.That((one.Coverage, one.Unmatched.SingleOrDefault()), Is.EqualTo(((SearchCoverage?)SearchCoverage.Weak, "WBS")));
            Assert.That((all.Coverage, all.Unmatched.Count), Is.EqualTo(((SearchCoverage?)null, 0)));
        }

        [Test]
        public void The_name_of_a_standard_finds_its_requirements_and_those_that_refer_to_it()
        {
            var hits = this.query.Search("ECSS-Y-ST-20C").Value!.Hits;

            Assert.That(
                hits.Select(hit => (hit.Standard, hit.Number)),
                Is.EquivalentTo(new[] { ("ECSS-Y-ST-20C", "5.1a"), ("ECSS-X-ST-10C-Rev.1", "6.7a") }));
            Assert.That(hits.Select(hit => hit.Matched), Is.All.EqualTo(new[] { "ECSS-Y-ST-20C" }));
        }

        [Test]
        public void An_argument_that_cannot_be_used_is_refused()
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => this.query.Search(" "), Throws.ArgumentException);
                Assert.That(() => this.query.Search("gizmo", limit: 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
                Assert.That(() => this.query.Search("gizmo", limit: SageQuery.MaximumHits + 1), Throws.InstanceOf<ArgumentOutOfRangeException>());
                Assert.That(
                    () => this.query.Search("gizmo", new SearchFilter { Standard = "ECSS-X-ST-10", Status = SearchStatus.Any }),
                    Throws.ArgumentException.With.Message.Contains("revision"));
            });
        }

        [Test]
        public async Task An_index_that_is_missing_or_of_other_requirements_is_an_error()
        {
            var other = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-search-{Guid.NewGuid():N}"));

            try
            {
                using var services = await Installed(other);
                var sage = services.GetRequiredService<ISageQuery>();
                var file = services.GetRequiredService<ISageLayout>().SearchIndex(Edition);

                await File.WriteAllTextAsync(file.FullName, (await File.ReadAllTextAsync(file.FullName)).Replace("\"X_01\"", "\"X_gone\"", StringComparison.Ordinal));
                Assert.That(() => sage.Search("frobnicator"), Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.Contains("does not belong"));
                Assert.That(() => sage.FindStandards("frobnicator"), Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.Contains("does not belong"));

                File.Delete(file.FullName);
                Assert.That(() => sage.Search("frobnicator"), Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.Contains("does not exist"));
                Assert.That(() => sage.FindStandards("frobnicator"), Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.Contains("does not exist"));
            }
            finally
            {
                other.Delete(recursive: true);
            }
        }

        private static async Task<ServiceProvider> Installed(DirectoryInfo home)
        {
            var provider = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = home).BuildServiceProvider();
            var sources = provider.GetRequiredService<ISageLayout>().Sources(Edition);
            sources.Create();
            Corpus().Save(Path.Combine(sources.FullName, EcssSource.WorkbookFileName));

            var build = await provider.GetRequiredService<ISageBuilder>().BuildAsync(Edition);
            Assert.That(build.Refusal, Is.Null);

            provider.GetRequiredService<IEditionManifestStore>().Write(EditionManifest.Empty.WithEdition(new InstalledEdition
            {
                Edition = Edition.ToString(),
                LicenceAcceptedOn = new DateOnly(2026, 12, 1),
                Source = new EditionFile { FileName = "earm.xlsx", Sha256 = new string('0', 64), Verified = false },
            }));

            return provider;
        }

        private static SyntheticEarm Corpus()
        {
            static IReadOnlyList<string?> Row(string? number, string sourceId, string text, string? notes = null, string type = "Requirement") =>
                SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", number, sourceId, text, notes, type: type);

            return new SyntheticEarm()
                .DataSheet(
                    "Current",
                    [
                        Row("5.1a", "X_01", "The frobnicator has a colour."),
                        Row("5.1b", "X_02", "<<deleted, moved to 5.1a>>"),
                        Row("5.1b", "X_03", "The gizmo has a WBS."),
                        Row("5.1b", "X_04", "The gizmo has a window."),
                        Row(null, "X_05", "The gizmo has a handle."),
                        Row(null, "X_06", "The shed is empty."),
                        Row("6.1a", "X_11", "The gizmo of a gizmo is a gizmo."),
                        Row("6.1b", "X_12", "The wibble has a lever."),
                        Row("6.2a", "X_21", "The spring of the wibble is new."),
                        Row("6.2b", "X_22", "The spring of the spring is new."),
                        Row("6.3a", "X_31", "The wheel of the wibble is round, flat, thin, light, dry and clean."),
                        Row("6.3b", "X_32", "The wheel of the wibble is round."),
                        Row("6.4a", "X_41", "The hinge of the wibble."),
                        Row("6.4b", "X_42", "The hinge of the wibble."),
                        Row("6.5a", "X_51", "The wibble is closed.", "NOTE With a bolt."),
                        Row("6.6a", "X_61", "The gizmo is best kept dry.", type: "Recommendation"),
                        Row("6.7a", "X_71", "The wibble is as in ECSS-Y-ST-20."),
                        Row("8.1a", "X_81", "The acceptance of the crate."),
                        Row("8.2a", "X_82", "The cradle test meeting (CTM) is short."),
                        Row("8.3a", "X_83", "The CTM is long."),
                        Row("8.4a", "X_84", "A cradle test meeting is dull."),
                        Row("9.1a", "X_91", "The paint is blue."),
                        Row("9.2a", "X_92", "The cellar is dark."),
                        Row("9.2b", "X_93", "The paint is blue."),
                        Row("9.2c", "X_94", "The door is open."),
                        Row("10.1a", "X_101", "The door is flat."),
                        Row(null, "X_102", "<<deleted>>"),
                        Row("10.1b", "X_103", "The door is thin."),
                        Row("10.2a", "X_104", "The door is old."),
                        Row(null, "X_105", "The roof is new."),
                        Row("10.2b", "X_106", "The door is clean."),
                        .. Enumerable.Range(1, 12).Select(number => Row($"7.{number}a", $"X_7_{number}", $"The gizmo has step {number}.")),
                        SyntheticEarm.Row("ECSS-Y-ST-20C", "5.1a", "Y_01", "The gizmo is square."),
                    ])
                .DataSheet(
                    "Superseded",
                    SyntheticEarm.Row("ECSS-X-ST-10C", "5.1a", "X_01", "The gizmo is green.", project: "ECSS - Superseded v1.0"));
        }

        private IReadOnlyList<string> Standards(SearchFilter filter) =>
        [
            .. this.query.Search("gizmo", filter, SageQuery.MaximumHits).Value!.Hits
                .Select(hit => hit.Standard).Distinct().Order(StringComparer.Ordinal),
        ];
    }
}
