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

    using Moq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="SageQuery"/> on a synthetic edition, generated from a workbook as a real one is.
    /// </summary>
    [TestFixture]
    public class SageQueryTests
    {
        private const string Active = "ECSS-X-ST-10C-Rev.1";

        private const string Address = "standardssage://ecss-2026-02-03/ECSS-X-ST-10C-Rev.1";

        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private DirectoryInfo home = null!;
        private ServiceProvider provider = null!;
        private ISageQuery query = null!;

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-query-{Guid.NewGuid():N}"));
            this.provider = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = this.home).BuildServiceProvider();
            this.query = this.provider.GetRequiredService<ISageQuery>();

            var layout = this.provider.GetRequiredService<ISageLayout>();
            var sources = layout.Sources(Edition);
            sources.Create();
            Corpus().Save(Path.Combine(sources.FullName, EcssSource.WorkbookFileName));

            var build = await this.provider.GetRequiredService<ISageBuilder>().BuildAsync(Edition);
            Assert.That(build.Refusal, Is.Null);

            this.provider.GetRequiredService<IEditionManifestStore>().Write(
                EditionManifest.Empty.WithEdition(Installed("ecss-2026-02-03")).WithEdition(Installed("ecss-2025-11-01")));
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            this.provider.Dispose();
            this.home.Delete(recursive: true);
        }

        [Test]
        public void The_standards_of_the_default_edition_are_listed()
        {
            var result = this.query.Standards(status: SearchStatus.Any);

            Assert.Multiple(() =>
            {
                Assert.That(result.Value!.Select(standard => (standard.Designation, standard.Status, standard.SupersededBy)), Is.EqualTo(new[]
                {
                    ("ECSS-X-ST-10B", StandardStatus.Superseded, Active),
                    ("ECSS-X-ST-10C", StandardStatus.Superseded, Active),
                    (Active, StandardStatus.Active, null),
                    ("ECSS-X-ST-20B", StandardStatus.Superseded, "ECSS-X-ST-20C"),
                    ("ECSS-X-ST-20C", StandardStatus.Superseded, null),
                    ("ECSS-X-ST-30C-Rev.1-Corr.1", StandardStatus.Active, null),
                }));
                Assert.That(result.Value![0].Counts, Is.EqualTo(new Dictionary<RequirementKind, int> { [RequirementKind.Requirement] = 1 }));
                Assert.That(result.Grounding, Is.EqualTo(new Grounding(
                    GroundingTier.Derived, "ecss-2026-02-03", "knowledge/ecss/ecss-2026-02-03/standards.json")));
                Assert.That((result.Miss, result.Unavailable), Is.EqualTo(((Miss?)null, (string?)null)));
            });
        }

        [Test]
        public void The_list_can_be_limited_and_holds_the_active_standards_unless_asked_otherwise()
        {
            var miss = Missed(this.query.Standards(branch: "Z"), MissReason.Filter);

            Assert.Multiple(() =>
            {
                Assert.That(
                    this.query.Standards().Value!.Select(standard => standard.Designation),
                    Is.EqualTo(new[] { Active, "ECSS-X-ST-30C-Rev.1-Corr.1" }));
                Assert.That(this.query.Standards(status: SearchStatus.Superseded).Value, Has.Count.EqualTo(4));
                Assert.That(
                    this.query.Standards(" x ", "x-10").Value!.Select(standard => standard.Designation), Is.EqualTo(new[] { Active }));
                Assert.That(miss.Suggestions, Is.EqualTo(new[] { "X" }));
            });
        }

        [Test]
        public void A_requirement_is_given_verbatim_with_its_citation_address_and_copyright()
        {
            var result = this.query.Requirement("ECSS-X-ST-10", "5.1b");
            var answer = result.Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Citation, Is.EqualTo("ECSS-X-ST-10C Rev.1, requirement 5.1b"));
                Assert.That(answer.Address, Is.EqualTo($"{Address}/req/5.1b"));
                Assert.That(answer.Standard, Is.EqualTo(Active));
                Assert.That(answer.SourceId, Is.EqualTo("X_02"));
                Assert.That(answer.Kind, Is.EqualTo(RequirementKind.Recommendation));
                Assert.That(answer.Text, Is.EqualTo("The \u201Cgizmo\u201D has a lid, see clause 5.2."));
                Assert.That(answer.Notes, Is.EqualTo(new[] { "NOTE 1 One.", "NOTE 2 Two." }));
                Assert.That(answer.Clause, Is.EqualTo("5.1"));
                Assert.That(answer.Change, Is.EqualTo(RequirementChange.NormativeChange));
                Assert.That((answer.Status, answer.SupersededBy), Is.EqualTo((StandardStatus.Active, (string?)null)));
                Assert.That(answer.Flags, Is.Empty);
                Assert.That(answer.Warnings, Is.Empty);
                Assert.That(answer.References, Is.EqualTo(new[] { new Reference("clause 5.2", null, $"{Address}/clause/5.2") }));
                Assert.That(answer.Copyright, Does.Contain("\u00A9").And.Contain("European Space Agency").And.Contain("ECSS"));
                Assert.That(result.Grounding, Is.EqualTo(new Grounding(
                    GroundingTier.Normative,
                    "ecss-2026-02-03",
                    $"knowledge/ecss/ecss-2026-02-03/standards/{Active}/requirements.json")));
            });
        }

        [Test]
        public void A_requirement_is_found_by_its_source_identifier_too()
        {
            var numbered = this.query.Requirement("ECSS-X-ST-10", "X_02").Value!;
            var without = this.query.Requirement("ECSS-X-ST-10", " X_07 ").Value!;

            Assert.Multiple(() =>
            {
                Assert.That((numbered.Number, numbered.Address), Is.EqualTo(("5.1b", $"{Address}/req/5.1b")));
                Assert.That(without.Number, Is.Null);
                Assert.That(without.Citation, Is.EqualTo("ECSS-X-ST-10C Rev.1, requirement X_07"));
                Assert.That(without.Address, Is.EqualTo($"{Address}/id/X_07"));
                Assert.That(without.Text, Is.EqualTo("The gizmo has a handle."));
                Assert.That(without.Warnings, Has.One.Contains("no number"));
            });
        }

        [TestCase("ECSS-X-ST-10", null, null, Active, Description = "nothing named: the newest active one")]
        [TestCase("ECSS-X-ST-10", "C", null, Active, Description = "the newest active one of the issue")]
        [TestCase("ECSS-X-ST-10", "c", 1, Active)]
        [TestCase("ECSS-X-ST-10", "C", 0, "ECSS-X-ST-10C", Description = "before any revision")]
        [TestCase("ECSS-X-ST-10", "B", null, "ECSS-X-ST-10B")]
        [TestCase("ECSS-X-ST-10", null, 1, Active)]
        [TestCase("ECSS-X-ST-10C", null, null, "ECSS-X-ST-10C", Description = "exactly the issue that was named")]
        [TestCase("ECSS-X-ST-10C", null, 1, Active)]
        [TestCase("ECSS-X-ST-10C Rev.1", null, null, Active)]
        [TestCase("ECSS-X-ST-10C-Rev.1", "C", 1, Active)]
        [TestCase("ecss-x-st-10c rev 1", null, null, Active)]
        [TestCase(" ECSS\u2011X\u2011ST\u201110C\u00A0Rev. 1 ", null, null, Active)]
        [TestCase("ECSS X ST 10", null, null, Active)]
        [TestCase("ECSS-X-ST-10 C", null, null, "ECSS-X-ST-10C")]
        [TestCase("ecss x st 10 c rev 1", null, null, Active)]
        [TestCase("ECSS-X-ST-20", null, null, "ECSS-X-ST-20C", Description = "none is active: the newest")]
        [TestCase("ECSS-X-ST-30C Rev.1 Corr.1", null, null, "ECSS-X-ST-30C-Rev.1-Corr.1")]
        [TestCase("ECSS-X-ST-30", "C", 1, "ECSS-X-ST-30C-Rev.1-Corr.1", Description = "the corrigendum was left open")]
        public void The_revision_that_answers_is_the_one_asked_for(string standard, string? issue, int? revision, string expected)
        {
            var requirement = this.query.Requirement(standard, "5.1a", issue, revision);
            var outline = this.query.Standard(standard, issue, revision);

            Assert.Multiple(() =>
            {
                Assert.That(requirement.Value?.Standard, Is.EqualTo(expected), requirement.Miss?.Message);
                Assert.That(outline.Value?.Standard.Designation, Is.EqualTo(expected));
            });
        }

        [TestCase("ECSS-X-ST-10", "D", null, "issue D")]
        [TestCase("ECSS-X-ST-10", "C", 2, "issue C, revision 2")]
        [TestCase("ECSS-X-ST-10", null, 2, "revision 2")]
        [TestCase("ECSS-X-ST-10C Rev.2", null, null, "ECSS-X-ST-10C Rev.2")]
        [TestCase("ECSS-X-ST-10C Rev.1", null, 2, "ECSS-X-ST-10C Rev.1, revision 2", Description = "contradictory")]
        [TestCase("ECSS-X-ST-10C", "B", null, "ECSS-X-ST-10C, issue B", Description = "contradictory")]
        [TestCase("ECSS-X-ST-10C Rev.1 Corr.1", null, null, "ECSS-X-ST-10C Rev.1 Corr.1")]
        public void A_revision_that_is_not_there_gives_no_value_and_names_the_ones_that_are(
            string standard, string? issue, int? revision, string asked)
        {
            var miss = Missed(this.query.Requirement(standard, "5.1a", issue, revision), MissReason.Revision);

            Assert.Multiple(() =>
            {
                Assert.That(miss.Message, Is.EqualTo(
                    $"Edition ecss-2026-02-03 does not hold ECSS-X-ST-10 as {asked}. It holds ECSS-X-ST-10C Rev.1 (active), "
                    + "ECSS-X-ST-10C (superseded), ECSS-X-ST-10B (superseded)."));
                Assert.That(miss.Suggestions, Is.EqualTo(new[] { Active, "ECSS-X-ST-10C", "ECSS-X-ST-10B" }));
                Assert.That(Missed(this.query.Standard(standard, issue, revision), MissReason.Revision), Is.EqualTo(miss).Using<Miss>(Same));
            });
        }

        [Test]
        public void A_corrigendum_that_was_not_named_is_not_taken_for_the_revision_that_was()
        {
            var miss = Missed(this.query.Requirement("ECSS-X-ST-30C Rev.1", "5.1a"), MissReason.Revision);

            Assert.That(miss.Suggestions, Is.EqualTo(new[] { "ECSS-X-ST-30C-Rev.1-Corr.1" }));
        }

        [TestCase("ECSS-X-ST-40", "Edition ecss-2026-02-03 holds no standard ECSS-X-ST-40.", "ECSS-X-ST-10,ECSS-X-ST-20,ECSS-X-ST-30")]
        [TestCase("ECSS-X-HB-10C Rev.1", "Edition ecss-2026-02-03 holds no standard ECSS-X-HB-10.", "ECSS-X-ST-10,ECSS-X-ST-20,ECSS-X-ST-30")]
        [TestCase("ECSS-Something-Else", "Edition ecss-2026-02-03 holds no standard ECSS-SOMETHING-ELSE.", "")]
        [TestCase("X-ST-10C", "'X-ST-10C' is not a standard of an installed body. Installed: ECSS.", "ECSS-X-ST-10")]
        [TestCase("ISO 9001", "'ISO 9001' is not a standard of an installed body. Installed: ECSS.", "")]
        public void A_standard_that_is_not_there_gives_no_value_and_the_ones_that_look_like_it(string standard, string message, string suggestions)
        {
            var miss = Missed(this.query.Requirement(standard, "5.1a"), MissReason.Standard);

            Assert.Multiple(() =>
            {
                Assert.That(miss.Message, Is.EqualTo(message));
                Assert.That(string.Join(',', miss.Suggestions), Is.EqualTo(suggestions));
            });
        }

        [TestCase("5.1.b", "5.1b", Description = "written in another way")]
        [TestCase("5.1 B", "5.1b")]
        [TestCase("A.2.1a", "A.2.1<5.2>a", Description = "without the clause in angle brackets")]
        [TestCase("a.2.1<5.2>a", "A.2.1<5.2>a")]
        [TestCase("5.1z", "5.1a,5.1b,5.1c,5.1e,5.1f", Description = "the live ones of the same clause")]
        [TestCase("5.2.1k", "5.2.1c,5.2.1d,5.2.1e,5.2.1f,5.2.1g,5.2.1h,5.2.1i,5.2.1j,5.2.1l,5.2.1m", Description = "the nearest ones")]
        [TestCase("5.2.9a", "5.2.1d,5.2.1e,5.2.1f,5.2.1g,5.2.1h,5.2.1i,5.2.1j,5.2.1l,5.2.1m,5.2.10a", Description = "no such clause: the one above")]
        public void A_number_that_is_not_there_gives_no_value_and_the_nearest_ones(string number, string suggestions)
        {
            var result = this.query.Requirement("ECSS-X-ST-10", number);
            var miss = Missed(result, MissReason.Number);

            Assert.Multiple(() =>
            {
                Assert.That(miss.Message, Does.StartWith($"ECSS-X-ST-10C Rev.1 has no requirement {number}."));
                Assert.That(string.Join(',', miss.Suggestions), Is.EqualTo(suggestions));
                Assert.That(result.Grounding!.Source, Does.EndWith($"{Active}/requirements.json"));
            });
        }

        [TestCase("12.1a")]
        [TestCase("X_99")]
        public void A_number_far_from_any_other_gives_the_main_clauses(string number)
        {
            var miss = Missed(this.query.Requirement("ECSS-X-ST-10", number), MissReason.Number);

            Assert.Multiple(() =>
            {
                Assert.That(miss.Suggestions, Is.Empty);
                Assert.That(miss.Message, Is.EqualTo(
                    $"ECSS-X-ST-10C Rev.1 has no requirement {number}. Its main clauses and annexes with requirements: 4, 5, 6, 7, A, B."));
            });
        }

        [Test]
        public void The_number_of_a_clause_gives_the_requirements_in_it()
        {
            var clause = Missed(this.query.Requirement("ECSS-X-ST-10", "5.1"), MissReason.Number);
            var large = Missed(this.query.Requirement("ECSS-X-ST-10", "6"), MissReason.Number);
            var deleted = Missed(this.query.Requirement("ECSS-X-ST-10", "7"), MissReason.Number);

            Assert.Multiple(() =>
            {
                Assert.That(clause.Message, Is.EqualTo("5.1 is a clause of ECSS-X-ST-10C Rev.1, not a requirement. Requirements in it: 5."));
                Assert.That(clause.Suggestions, Is.EqualTo(new[] { "5.1a", "5.1b", "5.1c", "5.1e", "5.1f" }));
                Assert.That(large.Message, Does.EndWith("Requirements in it: 60, of which the first 50 are named."));
                Assert.That(large.Suggestions, Has.Count.EqualTo(50).And.Member("6.50a").And.No.Member("6.51a"));
                Assert.That(deleted.Message, Does.EndWith("It holds only deleted requirements."));
                Assert.That(deleted.Suggestions, Is.EqualTo(new[] { "7.1a" }));
            });
        }

        [Test]
        public void A_deleted_requirement_is_found_as_deleted_with_where_it_went()
        {
            var answer = this.query.Requirement("ECSS-X-ST-10", "5.1d").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Kind, Is.EqualTo(RequirementKind.Deleted));
                Assert.That(answer.Text, Is.EqualTo("<<deleted, moved to 5.1b>>"));
                Assert.That(answer.References.Select(reference => reference.Address), Is.EqualTo(new[] { $"{Address}/req/5.1b" }));
                Assert.That(answer.Warnings, Has.Count.EqualTo(1).And.One.Contains("was deleted in ECSS-X-ST-10C Rev.1"));
            });
        }

        [Test]
        public void A_number_shared_with_a_placeholder_gives_the_live_one_and_mentions_the_placeholder()
        {
            var live = this.query.Requirement("ECSS-X-ST-10", "5.1c").Value!;
            var placeholder = this.query.Requirement("ECSS-X-ST-10", "X_03").Value!;

            Assert.Multiple(() =>
            {
                Assert.That((live.SourceId, live.Kind, live.Text), Is.EqualTo(("X_04", RequirementKind.Permission, "The gizmo may be red.")));
                Assert.That(live.Address, Is.EqualTo($"{Address}/req/5.1c"));
                Assert.That(live.Warnings, Is.EqualTo(new[] { "The number 5.1c is also that of the placeholder of a deleted requirement, X_03." }));
                Assert.That((placeholder.SourceId, placeholder.Kind), Is.EqualTo(("X_03", RequirementKind.Deleted)));
                Assert.That(placeholder.Address, Is.EqualTo($"{Address}/id/X_03"), "the number names the other one");
                Assert.That(placeholder.Warnings, Has.One.Contains("another requirement, X_04"));
            });
        }

        [TestCase("5.1f", RequirementFlag.NoText, "gives no text")]
        [TestCase("5.1e", RequirementFlag.MarkedDeleted, "marks this requirement as deleted")]
        [TestCase("4.1a", RequirementFlag.DifferingDuplicate, "twice, with a difference")]
        public void What_the_source_left_incomplete_is_found_and_said(string number, RequirementFlag flag, string warning)
        {
            var answer = this.query.Requirement("ECSS-X-ST-10", number).Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Flags, Is.EqualTo(new[] { flag }));
                Assert.That(answer.Warnings, Has.Count.EqualTo(1).And.One.Contains(warning));
                Assert.That(answer.Text.Length == 0, Is.EqualTo(flag == RequirementFlag.NoText));
            });
        }

        [TestCase("ECSS-X-ST-10C", Active, "ECSS-X-ST-10C is superseded. The revision in force is ECSS-X-ST-10C Rev.1.")]
        [TestCase("ECSS-X-ST-20B", "ECSS-X-ST-20C", "ECSS-X-ST-20B is superseded. The newest revision in edition ecss-2026-02-03 is ECSS-X-ST-20C, which is superseded too.")]
        [TestCase("ECSS-X-ST-20C", null, "ECSS-X-ST-20C is superseded. Edition ecss-2026-02-03 holds no later revision.")]
        public void A_superseded_revision_answers_with_a_warning_and_its_successor(string standard, string? successor, string warning)
        {
            var requirement = this.query.Requirement(standard, "5.1a").Value!;
            var outline = this.query.Standard(standard).Value!;
            var clause = this.query.Resolve($"standardssage://ecss-2026-02-03/{standard}/clause/5").Value!.Clause!;

            Assert.Multiple(() =>
            {
                Assert.That((requirement.Status, requirement.SupersededBy), Is.EqualTo((StandardStatus.Superseded, successor)));
                Assert.That(requirement.Warnings, Is.EqualTo(new[] { warning }));
                Assert.That(outline.Standard.SupersededBy, Is.EqualTo(successor));
                Assert.That(outline.Warnings, Is.EqualTo(requirement.Warnings));
                Assert.That(clause.Warnings, Is.EqualTo(requirement.Warnings));
            });
        }

        [Test]
        public void The_outline_counts_the_requirements_of_each_clause_and_annex()
        {
            var result = this.query.Standard("ECSS-X-ST-10");
            var answer = result.Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Address, Is.EqualTo(Address));
                Assert.That(answer.Warnings, Is.Empty);
                Assert.That(answer.Clauses.Where(clause => !clause.Number.StartsWith("6.")), Is.EqualTo(new[]
                {
                    new OutlineClause("4", null, 3, 0),
                    new OutlineClause("4.1", null, 3, 0),
                    new OutlineClause("5", null, 18, 2),
                    new OutlineClause("5.1", null, 5, 2),
                    new OutlineClause("5.2", null, 13, 0),
                    new OutlineClause("5.2.1", null, 12, 0),
                    new OutlineClause("5.2.10", null, 1, 0),
                    new OutlineClause("6", null, 60, 0),
                    new OutlineClause("7", null, 0, 1),
                    new OutlineClause("7.1", null, 0, 1),
                }));
                Assert.That(answer.WithoutNumber, Is.EqualTo(new[] { "X_07" }));
                Assert.That(
                    answer.Clauses.Where(clause => !clause.Number.Contains('.')).Sum(clause => clause.Requirements + clause.Deleted)
                        + answer.Annexes.Sum(annex => annex.Requirements + annex.Deleted)
                        + answer.WithoutNumber.Count,
                    Is.EqualTo(answer.Standard.Counts.Values.Sum()),
                    "nothing is left out");
                Assert.That(result.Grounding!.Tier, Is.EqualTo(GroundingTier.Derived));
            });
        }

        [Test]
        public void An_annex_in_the_outline_names_the_requirements_in_the_body_that_refer_to_it()
        {
            var annexes = this.query.Standard("ECSS-X-ST-10").Value!.Annexes;

            Assert.Multiple(() =>
            {
                Assert.That(annexes.Select(annex => (annex.Number, annex.Requirements, annex.Deleted)), Is.EqualTo(new[] { ("A", 1, 1), ("B", 1, 0) }));
                Assert.That(annexes[0].Clauses, Is.EqualTo(new[] { new OutlineClause("A.2", null, 1, 1), new OutlineClause("A.2.1", null, 1, 1) }));

                // Not the annex that refers to itself or to another one, nor a deleted requirement, nor a
                // reference to an annex of another standard.
                Assert.That(annexes[0].ReferredToBy, Is.EqualTo(new[] { "4.1a", "4.1b" }));
                Assert.That(annexes[1].ReferredToBy, Is.EqualTo(new[] { "4.1b" }));
            });
        }

        [Test]
        public void An_address_gives_what_the_matching_query_gives()
        {
            var standard = this.query.Resolve(Address);
            var requirement = this.query.Resolve($"{Address}/req/A.2.1%3C5.2%3Ea");
            var placeholder = this.query.Resolve($"{Address}/id/X_03");
            var clause = this.query.Resolve($"{Address}/clause/5.1");

            Assert.Multiple(() =>
            {
                Assert.That(standard.Value!.Kind, Is.EqualTo(SageAddressKind.Standard));
                Assert.That(standard.Value.Standard!.Address, Is.EqualTo(Address));
                Assert.That((standard.Value.Requirement, standard.Value.Clause), Is.EqualTo(((RequirementAnswer?)null, (ClauseAnswer?)null)));
                Assert.That(standard.Grounding, Is.EqualTo(this.query.Standard(Active).Grounding));

                Assert.That(requirement.Value!.Kind, Is.EqualTo(SageAddressKind.Requirement));
                Assert.That(requirement.Value.Requirement!.Number, Is.EqualTo("A.2.1<5.2>a"));
                Assert.That(requirement.Value.Requirement.Address, Is.EqualTo($"{Address}/req/A.2.1%3C5.2%3Ea"));
                Assert.That(requirement.Grounding!.Tier, Is.EqualTo(GroundingTier.Normative));

                Assert.That(placeholder.Value!.Kind, Is.EqualTo(SageAddressKind.SourceId));
                Assert.That(placeholder.Value.Requirement!.Kind, Is.EqualTo(RequirementKind.Deleted));

                Assert.That(clause.Value!.Kind, Is.EqualTo(SageAddressKind.Clause));
                Assert.That(clause.Value.Clause!.Address, Is.EqualTo($"{Address}/clause/5.1"));
                Assert.That((clause.Value.Clause.Standard, clause.Value.Clause.Number), Is.EqualTo((Active, "5.1")));
                Assert.That(clause.Value.Clause.Requirements, Is.EqualTo(new[]
                {
                    new ListedRequirement("5.1a", "X_01", RequirementKind.Requirement),
                    new ListedRequirement("5.1b", "X_02", RequirementKind.Recommendation),
                    new ListedRequirement("5.1c", "X_03", RequirementKind.Deleted),
                    new ListedRequirement("5.1c", "X_04", RequirementKind.Permission),
                    new ListedRequirement("5.1d", "X_05", RequirementKind.Deleted),
                    new ListedRequirement("5.1e", "X_06", RequirementKind.Requirement),
                    new ListedRequirement("5.1f", "X_08", RequirementKind.Requirement),
                }));
                Assert.That(clause.Grounding!.Tier, Is.EqualTo(GroundingTier.Derived));
            });
        }

        [Test]
        public void Every_address_in_an_answer_resolves_to_that_answer()
        {
            var outline = this.query.Standard("ECSS-X-ST-10").Value!;
            var clauses = outline.Clauses.Select(clause => clause.Number)
                .Concat(outline.Annexes.SelectMany(annex => annex.Clauses.Select(clause => clause.Number).Prepend(annex.Number)))
                .Select(number => this.query.Resolve($"{Address}/clause/{number}").Value!.Clause!)
                .ToList();
            var requirements = clauses.SelectMany(clause => clause.Requirements).Select(listed => listed.SourceId)
                .Concat(outline.WithoutNumber)
                .Distinct()
                .Select(sourceId => this.query.Requirement(Active, sourceId).Value!)
                .ToList();

            Assert.Multiple(() =>
            {
                Assert.That(requirements, Has.Count.EqualTo(outline.Standard.Counts.Values.Sum()));

                foreach (var requirement in requirements)
                {
                    Assert.That(this.query.Resolve(requirement.Address).Value!.Requirement!.SourceId, Is.EqualTo(requirement.SourceId));
                }
            });
        }

        [TestCase("ECSS-X-ST-10C-Rev.1/req/5.1a", MissReason.Address, "")]
        [TestCase(Address + "/req/X_01", MissReason.Number, "", Description = "an identifier is not a number")]
        [TestCase(Address + "/id/5.1a", MissReason.Number, "5.1a", Description = "a number is not an identifier")]
        [TestCase(Address + "/req/5.1z", MissReason.Number, "5.1a,5.1b,5.1c,5.1e,5.1f")]
        [TestCase(Address + "/clause/5.2.2", MissReason.Clause, "5.2,5.2.1,5.2.10")]
        [TestCase(Address + "/clause/8", MissReason.Clause, "")]
        [TestCase(Address + "/clause/5.1a", MissReason.Clause, "5,5.1,5.2,5.2.1,5.2.10", Description = "a requirement is not a clause")]
        [TestCase("standardssage://ecss-2026-02-03/ECSS-X-ST-10D/req/5.1a", MissReason.Revision, Active + ",ECSS-X-ST-10C,ECSS-X-ST-10B")]
        [TestCase("standardssage://ecss-2026-02-03/ECSS-X-ST-11C", MissReason.Standard, "ECSS-X-ST-10,ECSS-X-ST-20,ECSS-X-ST-30")]
        [TestCase("standardssage://ecss-2024-12-01/ECSS-X-ST-10C/req/5.1a", MissReason.Edition, "ecss-2026-02-03,ecss-2025-11-01")]
        public void An_address_of_something_that_is_not_there_gives_no_value(string address, MissReason reason, string suggestions) =>
            Assert.That(string.Join(',', Missed(this.query.Resolve(address), reason).Suggestions), Is.EqualTo(suggestions));

        [TestCase("/def/gizmo", "no Word file")]
        [TestCase("/table/5-1", "no Word file")]
        [TestCase("/figure/5-1", "no Word file")]
        public void An_address_of_what_is_not_generated_is_unavailable(string target, string reason)
        {
            var result = this.query.Resolve(Address + target);

            Assert.Multiple(() =>
            {
                Assert.That(result.Unavailable, Does.Contain(reason));
                Assert.That((result.Value, result.Miss), Is.EqualTo(((ResolvedAddress?)null, (Miss?)null)));
            });
        }

        [TestCase("ecss-2024-12-01")]
        [TestCase("latest")]
        [TestCase("")]
        public void An_edition_that_is_not_installed_gives_no_value_and_names_the_installed_ones(string edition)
        {
            Assert.Multiple(() =>
            {
                foreach (var miss in new[]
                {
                    Missed(this.query.Standards(edition: edition), MissReason.Edition),
                    Missed(this.query.Standard("ECSS-X-ST-10", edition: edition), MissReason.Edition),
                    Missed(this.query.Requirement("ECSS-X-ST-10", "5.1a", edition: edition), MissReason.Edition),
                })
                {
                    Assert.That(miss.Suggestions, Is.EqualTo(new[] { "ecss-2026-02-03", "ecss-2025-11-01" }));
                    Assert.That(miss.Message, Does.EndWith($"edition '{edition}' installed. Installed: ecss-2026-02-03, ecss-2025-11-01."));
                }
            });
        }

        [Test]
        public void An_installed_edition_without_its_knowledge_is_an_error_and_not_a_miss()
        {
            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.query.Standards(edition: "ecss-2025-11-01"),
                    Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.Contains("ecss-2025-11-01"));
                Assert.That(
                    () => this.query.Requirement("ECSS-X-ST-10", "5.1a", edition: "ecss-2025-11-01"),
                    Throws.InstanceOf<KnowledgeUnreadableException>());
                Assert.That(
                    () => this.query.CompareEditions("ecss-2025-11-01"),
                    Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.Contains("ecss-2025-11-01"));
            });
        }

        [Test]
        public void A_damaged_manifest_is_an_error_of_the_same_kind()
        {
            var store = new Mock<IEditionManifestStore>();
            store.Setup(mock => mock.Read()).Throws(new InvalidDataException("not a valid edition manifest"));

            Assert.That(
                () => this.Query(store.Object).Standards(),
                Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.EqualTo("not a valid edition manifest"));
        }

        [Test]
        public void Without_any_edition_every_question_misses()
        {
            var empty = this.Query(Manifest());

            Assert.Multiple(() =>
            {
                Assert.That(Missed(empty.Standards(), MissReason.Edition).Message, Is.EqualTo("No edition is installed. Install one first."));
                Assert.That(Missed(empty.Standards(edition: "ecss-2026-02-03"), MissReason.Edition).Suggestions, Is.Empty);
                Assert.That(
                    Missed(empty.Requirement("ECSS-X-ST-10", "5.1a"), MissReason.Edition).Message,
                    Is.EqualTo("No ECSS edition is installed. Install one first."));
                Assert.That(
                    Missed(empty.Standard("X-ST-10"), MissReason.Edition).Message,
                    Is.EqualTo("No edition is installed. Install one first."));
                Missed(empty.Resolve(Address), MissReason.Edition);
            });
        }

        [Test]
        public void With_several_bodies_a_standard_is_answered_from_its_own()
        {
            var both = this.Query(Manifest("ecss-2026-02-03", "other-2026-01-01"));

            Assert.Multiple(() =>
            {
                Assert.That(both.Requirement("ECSS-X-ST-10", "5.1a").Value!.Standard, Is.EqualTo(Active));
                Assert.That(
                    Missed(both.Requirement("ECSS-X-ST-10", "5.1a", edition: "other-2026-01-01"), MissReason.Edition).Suggestions,
                    Is.EqualTo(new[] { "ecss-2026-02-03" }),
                    "not quietly from the edition of its own body");
                Assert.That(both.Standards(status: SearchStatus.Any, edition: "ecss-2026-02-03").Value, Has.Count.EqualTo(6));
                Assert.That(
                    Missed(both.Standards(), MissReason.Edition).Suggestions,
                    Is.EqualTo(new[] { "ecss-2026-02-03", "other-2026-01-01" }));
                Assert.That(Missed(both.CompareEditions("ecss-2026-02-03"), MissReason.Edition).Suggestions, Is.Empty);
                Assert.That(both.CompareEditions("ecss-2026-02-03").Miss!.Message, Does.Contain("the only ECSS edition installed"));
            });
        }

        [Test]
        public void A_blank_argument_is_refused()
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => this.query.Standard(" "), Throws.ArgumentException);
                Assert.That(() => this.query.Requirement(" ", "5.1a"), Throws.ArgumentException);
                Assert.That(() => this.query.Requirement("ECSS-X-ST-10", " "), Throws.ArgumentException);
                Assert.That(() => this.query.Resolve(" "), Throws.ArgumentException);
            });
        }

        private static SyntheticEarm Corpus()
        {
            static IReadOnlyList<string?> Row(
                string number, string sourceId, string? text, string? notes = null, string type = "Requirement", string change = "Unchanged") =>
                SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", number.Length > 0 ? number : null, sourceId, text, notes, type: type, change: change);

            static IReadOnlyList<string?> Old(string standard, string text) =>
                SyntheticEarm.Row(standard, "5.1a", "X_01", text, project: "ECSS - Superseded v1.0");

            return new SyntheticEarm()
                .DataSheet(
                    "Current",
                    [
                        Row("4.1a", "X_40", "The gizmo is described in a plan as in annex A."),
                        Row("4.1b", "X_41", "The wibble is as in annexes A and B."),
                        Row("4.1c", "X_42", "The wibble is as in annex B of ECSS-X-ST-20C."),
                        Row("5.1a", "X_01", "The gizmo is blue."),
                        Row("5.1b", "X_02", "The \u201Cgizmo\u201D has a lid, see clause 5.2.", "NOTE 1 One.\nNOTE 2 Two.", "Recommendation", "Normative Change"),
                        Row("5.1c", "X_03", "<<deleted>>"),
                        Row("5.1c", "X_04", "The gizmo may be red.", type: "Permission"),
                        Row("5.1d", "X_05", "<<deleted, moved to 5.1b>>", change: "Deleted"),
                        Row("5.1e", "X_06", "The gizmo has a wheel.", change: "Deleted"),
                        Row(string.Empty, "X_07", "The gizmo has a handle."),
                        Row("5.1f", "X_08", null),
                        .. "abcdefghijlm".Select(letter => Row($"5.2.1{letter}", $"X_521{letter}", $"The gizmo has part {letter}.")),
                        Row("5.2.10a", "X_5210a", "The gizmo is round."),
                        .. Enumerable.Range(1, 60).Select(number => Row($"6.{number}a", $"X_6{number}", $"The gizmo has step {number}.")),
                        Row("7.1a", "X_71", "<<deleted, was in annex A>>", change: "Deleted"),
                        Row("A.2.1<5.2>a", "X_A1", "The plan lists each gizmo, as annex A says."),
                        Row("A.2.1<5.2>b", "X_A2", "<<deleted>>", change: "Deleted"),
                        Row("B.1a", "X_B1", "The wibble list is as in annex A."),
                        Row("4.1a", "X_40", "The gizmo is described in a report as in annex A."),
                        SyntheticEarm.Row("ECSS-X-ST-30C Rev.1 Corr.1", "5.1a", "X_01", "The gizmo is square."),
                    ])
                .DataSheet(
                    "Superseded",
                    Old("ECSS-X-ST-10B", "The gizmo is green."),
                    Old("ECSS-X-ST-10C", "The gizmo is yellow."),
                    Old("ECSS-X-ST-20B", "The gizmo is thin."),
                    Old("ECSS-X-ST-20C", "The gizmo is flat."),
                    SyntheticEarm.Row("ECSS-X-ST-20C", "B.1a", "X_02", "The gizmo list is long.", project: "ECSS - Superseded v1.0"));
        }

        private static InstalledEdition Installed(string edition) => new()
        {
            Edition = edition,
            LicenceAcceptedOn = new DateOnly(2026, 12, 1),
            Source = new EditionFile { FileName = "earm.xlsx", Sha256 = new string('0', 64), Verified = false },
        };

        private static IEditionManifestStore Manifest(params string[] editions)
        {
            var store = new Mock<IEditionManifestStore>();
            store.Setup(mock => mock.Read()).Returns(
                editions.Aggregate(EditionManifest.Empty, (manifest, edition) => manifest.WithEdition(Installed(edition))));

            return store.Object;
        }

        private static bool Same(Miss one, Miss other) =>
            one.Reason == other.Reason && one.Message == other.Message && one.Suggestions.SequenceEqual(other.Suggestions);

        /// <summary>Checks that a query missed for a reason, and that nothing came with it.</summary>
        /// <typeparam name="T">What the query returns.</typeparam>
        /// <param name="result">The result.</param>
        /// <param name="reason">The reason.</param>
        /// <returns>The miss.</returns>
        private static Miss Missed<T>(QueryResult<T> result, MissReason reason)
            where T : class
        {
            Assert.That(result.Miss?.Reason, Is.EqualTo(reason), result.Miss?.Message);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Unavailable, Is.Null);

            return result.Miss!;
        }

        private SageQuery Query(IEditionManifestStore manifests) => new(
            this.provider.GetRequiredService<ISageLayout>(),
            manifests,
            this.provider.GetRequiredService<IDocumentCache>(),
            this.provider.GetServices<IStandardsSource>());
    }
}
