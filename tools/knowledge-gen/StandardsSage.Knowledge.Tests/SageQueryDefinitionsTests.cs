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
    /// Tests the definitions in the answers of <see cref="SageQuery"/>, on a synthetic edition with the glossary and with the
    /// Word files of three of its five standards.
    /// </summary>
    [TestFixture]
    public class SageQueryDefinitionsTests
    {
        private const string Address = "standardssage://ecss-2026-02-03/";
        private const string GlossaryName = "ECSS-S-ST-00-01C-Rev.1";

        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private DirectoryInfo home = null!;
        private ServiceProvider provider = null!;
        private ISageQuery query = null!;

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-terms-{Guid.NewGuid():N}"));
            this.provider = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = this.home).BuildServiceProvider();
            this.query = this.provider.GetRequiredService<ISageQuery>();

            var sources = this.provider.GetRequiredService<ISageLayout>().Sources(Edition);
            sources.Create();
            new SyntheticEarm()
                .DataSheet(
                    "Current",
                    SyntheticEarm.Row("ECSS-X-ST-10C", "1a", "X_01", "The gizmo is red."),
                    SyntheticEarm.Row("ECSS-A-ST-20C", "1a", "X_11", "The gizmo is blue."),
                    SyntheticEarm.Row("ECSS-A-ST-20C", "A.1a", "X_12", "The lever is long."),
                    SyntheticEarm.Row("ECSS-X-ST-30C", "1a", "X_21", "The gizmo is green."))
                .DataSheet("Superseded", SyntheticEarm.Row("ECSS-X-ST-10B", "1a", "X_01", "The gizmo is grey.", project: "ECSS - Superseded v1.0"))
                .Save(Path.Combine(sources.FullName, EcssSource.WorkbookFileName));

            // An earlier revision that is still there is not used.
            this.Word("ECSS-S-ST-00-01C", Terms(null).Paragraph("Definition1", "relic").Paragraph("paragraph", "old thing"));
            this.Word(GlossaryName, Terms(null)
                .Paragraph("Definition1", "gizmo").Paragraph("paragraph", "thing with a lid")
                .Paragraph("Definition1", "wibble").Paragraph("paragraph", "thing that wobbles").Paragraph("NOTE", "It can be turquoise.")
                .Paragraph("Definition1", "trinket").Paragraph("paragraph", "small thing"));
            this.Word("ECSS-X-ST-10C", Terms("The terms from ECSS-A-ST-20, ECSS-S-ST-00-01 and ECSS-X-ST-30 apply.")
                .Paragraph("Definition1", "gizmo").Paragraph("paragraph", "red thing").Paragraph("paragraph", "[ISO 12345]")
                .Paragraph("Definition1", "acceptance of (trinket)").Paragraph("paragraph", "taking it as it is")
                .Paragraph("Definition1", "Lids")
                .Paragraph("Definition2", "edge").Paragraph("paragraph", "end of a lid")
                .Paragraph("Definition1", "Handles")
                .Paragraph("Definition2", "edge").Paragraph("paragraph", "end of a handle").Table(SyntheticWord.Row("a", "b")));
            this.Word("ECSS-A-ST-20C", Terms("The terms from ECSS-S-ST-00-01 apply.")
                .Paragraph("Definition1", "frobnicator (FRB)").Paragraph("paragraph", "machine for gizmos")
                .Paragraph("Definition1", "trinket (TRK)").Paragraph("paragraph", "blue thing")
                .Paragraph("Definition1", "trinket").Paragraph("paragraph", "blue thing of little value"));
            this.Word("ECSS-A-ST-20C", new SyntheticWord()
                .Paragraph("Annex1", "Levers").Paragraph("Annex2", "Care").Paragraph("require:level1", "The lever is long.")
                .Paragraph("Definition1", "lever").Paragraph("paragraph", "not a term of the standard"), "a_Annex A.docx");
            this.Word("ECSS-X-ST-10B", Terms(null).Paragraph("Definition1", "gizmo").Paragraph("paragraph", "grey thing"));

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
        public void Without_a_standard_every_active_one_answers_and_the_glossary_first()
        {
            var result = this.query.Definition("Gizmos");
            var answers = result.Value!.Definitions;

            Assert.Multiple(() =>
            {
                Assert.That(result.Value.Warnings, Is.Empty);
                Assert.That(
                    answers.Select(each => (each.Citation, each.Address, each.Standard, each.Term, each.Number, each.Text)),
                    Is.EqualTo(new[]
                    {
                        ("ECSS-S-ST-00-01C Rev.1, definition 1.1.1", $"{Address}{GlossaryName}/def/gizmo", GlossaryName, "gizmo", "1.1.1", "thing with a lid"),
                        ("ECSS-X-ST-10C, definition 1.1.1", $"{Address}ECSS-X-ST-10C/def/gizmo", "ECSS-X-ST-10C", "gizmo", "1.1.1", "red thing"),
                    }));
                Assert.That((answers[0].StandardTitle, answers[0].Status, answers[0].Source), Is.EqualTo(("Workshop", StandardStatus.Active, (string?)null)));
                Assert.That(answers[1].Source, Is.EqualTo("[ISO 12345]"));
                Assert.That(answers.Select(each => each.Copyright), Has.All.Contains("European Space Agency"));
                Assert.That(answers.SelectMany(each => each.Warnings), Is.Empty);
                Assert.That(result.Grounding!.Tier, Is.EqualTo(GroundingTier.Normative));
                Assert.That(result.Grounding.Source, Is.EqualTo("knowledge/ecss/ecss-2026-02-03/standards"));
            });
        }

        [Test]
        public void The_glossary_goes_before_a_standard_of_an_earlier_branch()
        {
            var answers = this.query.Definition("trinket").Value!.Definitions;

            Assert.Multiple(() =>
            {
                Assert.That(answers.Select(each => each.Text), Is.EqualTo(new[] { "small thing", "blue thing", "blue thing of little value" }));
                Assert.That(
                    this.query.Definition("trinket", "ECSS-X-ST-10").Value!.Definitions.Select(each => each.Text),
                    Is.EqualTo(answers.Select(each => each.Text)),
                    "also when the standard names it later");
                Assert.That(
                    answers.Select(each => this.query.Resolve(each.Address).Value!.Definition!.Text),
                    Is.EqualTo(answers.Select(each => each.Text)),
                    "an address means the term as it is printed");
                Assert.That(this.query.Definition("lever").Value, Is.Null, "a term in an annex in a file of its own is none of the standard");
            });
        }

        [Test]
        public void With_a_standard_its_own_meaning_counts()
        {
            var active = this.query.Definition("gizmo", "ECSS-X-ST-10");
            var superseded = this.query.Definition("gizmo", "ECSS-X-ST-10", issue: "B").Value!.Definitions.Single();

            Assert.Multiple(() =>
            {
                Assert.That(active.Value!.Definitions.Single().Text, Is.EqualTo("red thing"));
                Assert.That(active.Value.Warnings, Is.Empty);
                Assert.That(active.Grounding!.Source, Does.EndWith("ECSS-X-ST-10C/definitions.json"));
                Assert.That((superseded.Text, superseded.Status), Is.EqualTo(("grey thing", StandardStatus.Superseded)));
                Assert.That(superseded.Warnings.Single(), Does.Contain("is superseded"));
            });
        }

        [Test]
        public void With_a_standard_the_terms_it_applies_come_next_and_a_warning_says_so()
        {
            var answer = this.query.Definition("wibble", "ECSS-X-ST-10").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Definitions.Single().Standard, Is.EqualTo(GlossaryName));
                Assert.That(answer.Definitions[0].Notes, Is.EqualTo(new[] { "It can be turquoise." }));
                Assert.That(answer.Warnings, Has.Count.EqualTo(2));
                Assert.That(answer.Warnings[0], Does.StartWith("ECSS-X-ST-10C does not define this term itself.").And.EndWith(": ECSS-S-ST-00-01C Rev.1, ECSS-A-ST-20C."));
                Assert.That(answer.Warnings[1], Does.Contain("not known here: ECSS-X-ST-30."));
            });
        }

        [Test]
        public void A_term_that_is_about_another_one_does_not_stand_in_for_it()
        {
            var answer = this.query.Definition("trinket", "ECSS-X-ST-10").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Definitions.Select(each => each.Text), Does.Contain("small thing").And.No.Member("taking it as it is"));
                Assert.That(answer.Warnings[0], Does.Contain("does not define this term itself"));
            });
        }

        [Test]
        public void A_term_that_only_another_standard_defines_is_a_miss_that_names_it()
        {
            var result = this.query.Definition("frobnicator", GlossaryName);
            var own = this.query.Definition("gizmo lid", "ECSS-X-ST-10");

            Assert.Multiple(() =>
            {
                Assert.That(result.Value, Is.Null);
                Assert.That(result.Miss!.Reason, Is.EqualTo(MissReason.Term));
                Assert.That(result.Miss.Message, Does.StartWith("ECSS-S-ST-00-01C Rev.1 does not define 'frobnicator'. Defined for their own subject by: ECSS-A-ST-20C."));
                Assert.That(own.Miss!.Message, Does.Contain("neither do the standards whose terms apply to it: ECSS-S-ST-00-01C Rev.1, ECSS-A-ST-20C.").And.Contain("ECSS-X-ST-30"));
                Assert.That(own.Miss.Suggestions, Is.EqualTo(new[] { "gizmo" }));
            });
        }

        [Test]
        public void A_term_that_no_standard_defines_is_a_miss_with_what_is_near()
        {
            var miss = this.query.Definition(" wible ").Miss!;

            Assert.Multiple(() =>
            {
                Assert.That((miss.Reason, miss.Message), Is.EqualTo((MissReason.Term, "No active standard defines 'wible'. Standards with a Word file that were asked: 3.")));
                Assert.That(miss.Suggestions, Is.EqualTo(new[] { "wibble" }));
                Assert.That(this.query.Definition("relic").Value, Is.Null, "only the newest revision of the glossary counts");
                Assert.That(this.query.Definition("grey thing").Value, Is.Null);
            });
        }

        [Test]
        public void Without_a_word_file_the_definitions_are_unavailable()
        {
            Assert.Multiple(() =>
            {
                Assert.That(this.query.Definition("gizmo", "ECSS-X-ST-30").Unavailable, Does.Contain("no Word file of it was read"));
                Assert.That(this.query.Resolve($"{Address}ECSS-X-ST-30C/def/gizmo").Unavailable, Does.Contain("no Word file of it was read"));
                Assert.That(this.query.Definition("gizmo", "ECSS-X-ST-99").Miss!.Reason, Is.EqualTo(MissReason.Standard));
                Assert.That(this.query.Definition("gizmo", edition: "ecss-2020-01-01").Miss!.Reason, Is.EqualTo(MissReason.Edition));
                Assert.That(() => this.query.Definition(" "), Throws.ArgumentException);
            });
        }

        [Test]
        public void A_term_that_is_defined_twice_has_an_address_for_each()
        {
            var answers = this.query.Definition("edge").Value!.Definitions;
            var resolved = answers.Select(each => this.query.Resolve(each.Address).Value!.Definition!).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(
                    answers.Select(each => (each.Address, each.Group, each.Text)),
                    Is.EqualTo(new[]
                    {
                        ($"{Address}ECSS-X-ST-10C/def/edge", "Lids", "end of a lid"),
                        ($"{Address}ECSS-X-ST-10C/def/~4", "Handles", "end of a handle\n[table]"),
                    }));
                Assert.That(resolved.Select(each => each.Text), Is.EqualTo(answers.Select(each => each.Text)));
                Assert.That(answers[0].Warnings.Single(), Does.EndWith($"Also: {Address}ECSS-X-ST-10C/def/~4."));
                Assert.That(answers[1].Warnings, Has.Count.EqualTo(2));
                Assert.That(answers[1].Warnings[0], Does.StartWith("A part of this could not be read."));
            });
        }

        [Test]
        public void An_address_gives_a_definition_or_a_miss()
        {
            var found = this.query.Resolve($"{Address}ECSS-A-ST-20C/def/frobnicator%20%28FRB%29");
            var typed = this.query.Resolve($"{Address}ECSS-A-ST-20C/def/FRB");
            var missed = this.query.Resolve($"{Address}ECSS-A-ST-20C/def/wibble");

            Assert.Multiple(() =>
            {
                Assert.That((found.Value!.Kind, found.Value.Definition!.Text), Is.EqualTo((SageAddressKind.Definition, "machine for gizmos")));
                Assert.That(found.Grounding!.Tier, Is.EqualTo(GroundingTier.Normative));
                Assert.That(typed.Value!.Definition!.Address, Is.EqualTo(this.query.Definition("frobnicator").Value!.Definitions[0].Address));
                Assert.That((missed.Miss!.Reason, missed.Miss.Message), Is.EqualTo((MissReason.Term, "ECSS-A-ST-20C has no definition wibble.")), "an address names one standard");
                Assert.That(this.query.Resolve($"{Address}ECSS-A-ST-20C/def/~9").Miss!.Reason, Is.EqualTo(MissReason.Term));
            });
        }

        [Test]
        public void The_glossary_is_a_standard_without_requirements()
        {
            var standard = this.query.Standard("ECSS-S-ST-00-01").Value!;
            var checklist = this.query.Checklist(new ReviewScope { Standard = "ECSS-S-ST-00-01" }).Value!;
            var requirement = this.query.Requirement("ECSS-S-ST-00-01", "1a").Miss!;

            Assert.Multiple(() =>
            {
                Assert.That((standard.Standard.Designation, standard.Standard.Title, standard.Standard.Status, standard.Definitions), Is.EqualTo((GlossaryName, "Workshop", StandardStatus.Active, 3)));
                Assert.That(standard.Standard.Counts, Is.Empty);
                Assert.That(this.query.Standards().Value!.Select(each => each.Designation), Is.EqualTo(new[] { "ECSS-A-ST-20C", GlossaryName, "ECSS-X-ST-10C", "ECSS-X-ST-30C" }));
                Assert.That((checklist.Total, checklist.Items.Count), Is.EqualTo((0, 0)));
                Assert.That(checklist.Warnings.Single(), Does.Contain("has no requirements"));
                Assert.That(requirement.Message, Does.Contain("has no requirements"));
                Assert.That(this.query.Standard("ECSS-X-ST-30").Value!.Definitions, Is.Null);
            });
        }

        [Test]
        public void A_search_gives_definitions_beside_the_requirements()
        {
            var answer = this.query.Search("turquoise wibble").Value!;
            var hit = answer.Definitions.Single();

            Assert.Multiple(() =>
            {
                Assert.That(answer.Hits, Is.Empty);
                Assert.That(answer.Coverage, Is.Null, "a definition answers it");
                Assert.That((hit.Address, hit.Standard, hit.StandardTitle, hit.Status, hit.Term, hit.Number), Is.EqualTo(($"{Address}{GlossaryName}/def/wibble", GlossaryName, "Workshop", StandardStatus.Active, "wibble", "1.1.2")));
                Assert.That(hit.Excerpt, Is.EqualTo("It can be turquoise."));
                Assert.That(hit.Matched, Is.EqualTo(new[] { "turquoise", "wibble" }));
                Assert.That(answer.WithoutTables, Is.EqualTo(1));
                Assert.That(this.query.Search("FRB").Value!.Unmatched, Is.Empty);
            });
        }

        [Test]
        public void A_term_itself_counts_for_more_than_the_words_that_explain_it()
        {
            var hits = this.query.Search("gizmo").Value!.Definitions;

            Assert.That(hits.Select(hit => hit.Term), Is.EqualTo(new[] { "gizmo", "gizmo", "frobnicator (FRB)" }));
        }

        [Test]
        public void The_filters_hold_for_definitions_too()
        {
            var kind = this.query.Search("gizmo", new SearchFilter { Kind = RequirementKind.Definition }, limit: 1).Value!;
            var other = this.query.Search("gizmo", new SearchFilter { Kind = RequirementKind.Requirement }).Value!;

            Assert.Multiple(() =>
            {
                Assert.That((kind.Hits.Count, kind.Tables.Count, kind.Definitions.Count, kind.WithoutTables, kind.Coverage), Is.EqualTo((0, 0, 1, 1, (SearchCoverage?)null)));
                Assert.That((other.Hits.Count, other.Definitions.Count, other.WithoutTables), Is.EqualTo((3, 0, 0)));
                Assert.That(
                    this.query.Search("gizmo", new SearchFilter { Standard = "ECSS-A-ST-20" }).Value!.Definitions.Select(hit => hit.Standard),
                    Is.EqualTo(new[] { "ECSS-A-ST-20C" }));
                Assert.That(
                    this.query.Search("gizmo", new SearchFilter { Status = SearchStatus.Superseded }).Value!.Definitions.Select(hit => hit.Standard),
                    Is.EqualTo(new[] { "ECSS-X-ST-10B" }));
            });
        }

        [Test]
        public void The_files_match_their_schemas_and_are_the_same_each_time()
        {
            var layout = this.provider.GetRequiredService<ISageLayout>();
            var file = layout.Definitions(Edition, StandardDesignation.Parse("ECSS-X-ST-10C"));
            var glossary = StandardDesignation.Parse(GlossaryName);
            var before = File.ReadAllBytes(file.FullName);

            var result = this.provider.GetServices<ISageGenerator>().OfType<DefinitionsGenerator>().Single().GenerateAsync(Edition).GetAwaiter().GetResult();

            Assert.Multiple(() =>
            {
                Assert.That(result.Written, Has.Count.EqualTo(4), "one for each Word file");
                Assert.That(File.ReadAllBytes(file.FullName), Is.EqualTo(before));
                Assert.That(before, Has.None.EqualTo((byte)'\r'));
                SchemaCheck.Matches("definitions.schema.json", file);
                SchemaCheck.Matches("definitions.schema.json", layout.Definitions(Edition, glossary));
                SchemaCheck.Matches("requirements.schema.json", layout.Requirements(Edition, glossary));
                SchemaCheck.Matches("standards.schema.json", layout.Standards(Edition));
            });
        }

        /// <summary>Starts the Word file of a standard.</summary>
        /// <param name="applying">The sentence that says which other terms apply, if any.</param>
        /// <returns>The file, up to its first term.</returns>
        private static SyntheticWord Terms(string? applying)
        {
            var word = new SyntheticWord().Paragraph("Subtitle", "Workshop").Paragraph("heading 1", "Terms and definitions");

            return (applying is null ? word : word.Paragraph("paragraph", applying)).Paragraph("heading 2", "Terms of this standard");
        }

        private void Word(string standard, SyntheticWord word, string name = "a.docx")
        {
            var folder = this.provider.GetRequiredService<ISageLayout>().Word(Edition, StandardDesignation.Parse(standard));
            folder.Create();
            word.Save(Path.Combine(folder.FullName, name));
        }
    }
}
