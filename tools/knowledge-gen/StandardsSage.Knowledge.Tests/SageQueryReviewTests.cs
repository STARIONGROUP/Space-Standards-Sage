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
    /// Tests <see cref="SageQuery.Checklist"/> and <see cref="SageQuery.VerifyReview"/> on a synthetic edition,
    /// generated from a workbook as a real one is.
    /// </summary>
    [TestFixture]
    public class SageQueryReviewTests
    {
        private const string Active = "ECSS-X-ST-10C-Rev.1";

        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        /// <summary>The identifiers of every requirement to review, in the order of the standard.</summary>
        private static readonly string[] Everything =
        [
            "X_01", "X_02", "X_04", "X_05", "X_06", "X_07", "X_08", "X_09", "X_10", "X_11", "X_A1", "X_A2",
        ];

        private DirectoryInfo home = null!;
        private ServiceProvider provider = null!;
        private ISageQuery query = null!;

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-review-{Guid.NewGuid():N}"));
            this.provider = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = this.home).BuildServiceProvider();
            this.query = this.provider.GetRequiredService<ISageQuery>();

            await this.Install(Edition, Corpus("blue"));
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            this.provider.Dispose();
            this.home.Delete(recursive: true);
        }

        [Test]
        public void An_item_has_what_a_review_needs_to_quote_and_name_it()
        {
            var result = this.query.Checklist(new ReviewScope { Standard = "ECSS-X-ST-10", Clauses = ["5.2"] });
            var answer = result.Value!;
            var item = answer.Items[0];

            Assert.Multiple(() =>
            {
                Assert.That(answer.Standard, Is.EqualTo(Active));
                Assert.That((answer.Total, answer.Deleted, answer.Position, answer.NextCursor), Is.EqualTo((5, 1, 1, (string?)null)));
                Assert.That((item.Number, item.SourceId, item.Kind), Is.EqualTo(("5.2a", "X_04", RequirementKind.Recommendation)));
                Assert.That(item.Text, Is.EqualTo("The \u201Cgizmo\u201D is on\u2011board."), "verbatim");
                Assert.That(item.Notes, Is.EqualTo(new[] { "NOTE One." }));
                Assert.That((item.Status, item.Flags.Count), Is.EqualTo((StandardStatus.Active, 0)));
                Assert.That(answer.Copyright, Does.Contain("European Space Agency"));
                Assert.That(result.Grounding, Is.EqualTo(new Grounding(
                    GroundingTier.Normative, "ecss-2026-02-03", $"knowledge/ecss/ecss-2026-02-03/standards/{Active}/requirements.json")));
            });
        }

        [TestCase("", "X_01 X_02 X_04 X_05 X_06 X_07 X_08 X_09 X_10 X_11 X_A1 X_A2", 4, Description = "the whole standard, also what has no number")]
        [TestCase("5", "X_01 X_02 X_04 X_05 X_06 X_07 X_08 X_11", 3)]
        [TestCase("5|5.2", "X_01 X_02 X_04 X_05 X_06 X_07 X_08 X_11", 3, Description = "overlapping clauses")]
        [TestCase("5.2|5|5.2", "X_01 X_02 X_04 X_05 X_06 X_07 X_08 X_11", 3, Description = "in another order, and twice")]
        [TestCase("5.2", "X_04 X_05 X_06 X_07 X_08", 1, Description = "with its subclauses, but not 5.20")]
        [TestCase("5.2.1", "X_05 X_06", 0)]
        [TestCase("A|5.1", "X_01 X_02 X_A1 X_A2", 2, Description = "in the order of the standard, not of the question")]
        [TestCase(" Annex a | clause 5.2.1", "X_05 X_06 X_A1 X_A2", 0, Description = "as people write clauses")]
        public void A_scope_gives_every_requirement_in_it_once(string clauses, string expected, int deleted)
        {
            var answer = this.query.Checklist(Scope(clauses)).Value!;

            Assert.That(answer.Items.Select(item => item.SourceId), Is.EqualTo(expected.Split(' ')));
            Assert.That((answer.Total, answer.Deleted), Is.EqualTo((expected.Split(' ').Length, deleted)));
        }

        [Test]
        public void The_pages_together_give_every_requirement_exactly_once([Values(1, 2, 5, 11, 12, 13)] int limit, [Values("", "5|5.2")] string clauses)
        {
            var expected = this.query.Checklist(Scope(clauses)).Value!.Items.Select(item => item.SourceId).ToList();
            var first = this.Pages(Scope(clauses), limit);
            var second = this.Pages(Scope(clauses), limit);

            Assert.Multiple(() =>
            {
                Assert.That(first.SelectMany(page => page.Items).Select(item => item.SourceId), Is.EqualTo(expected));
                Assert.That(first.Select(page => page.Total), Is.All.EqualTo(expected.Count));
                Assert.That(first.Select(page => page.Position), Is.EqualTo(Enumerable.Range(0, first.Count).Select(page => (page * limit) + 1)));
                Assert.That(
                    second.Select(page => (page.NextCursor, string.Join(' ', page.Items.Select(item => item.SourceId)))),
                    Is.EqualTo(first.Select(page => (page.NextCursor, string.Join(' ', page.Items.Select(item => item.SourceId))))),
                    "the same arguments give the same pages");
            });
        }

        [Test]
        public void What_the_source_left_incomplete_is_listed_and_flagged()
        {
            var items = this.query.Checklist(Scope(string.Empty)).Value!.Items.ToDictionary(item => item.SourceId);

            Assert.Multiple(() =>
            {
                Assert.That((items["X_05"].Text, items["X_05"].Flags.Single()), Is.EqualTo((string.Empty, RequirementFlag.NoText)));
                Assert.That((items["X_10"].Number, items["X_10"].Flags.Single()), Is.EqualTo(((string?)null, RequirementFlag.NoNumber)));
                Assert.That((items["X_07"].Number, items["X_07"].Flags.Single()), Is.EqualTo(("5.2b", RequirementFlag.SharedNumber)));
            });
        }

        [Test]
        public void A_review_of_clauses_says_which_requirements_have_no_place()
        {
            var clause = this.query.Checklist(Scope("5.2")).Value!;
            var other = this.query.Checklist(Scope("5.2") with { Kinds = [RequirementKind.Recommendation] }).Value!;
            var whole = this.query.Checklist(Scope(string.Empty)).Value!;

            Assert.Multiple(() =>
            {
                Assert.That(clause.Warnings.Single(), Does.Contain("X_10").And.Contain("no number"));
                Assert.That(other.Warnings, Is.Empty, "the one without a number is of another kind");
                Assert.That(whole.Warnings, Is.Empty, "it is in the list");
            });
        }

        [Test]
        public void A_scope_can_be_limited_to_kinds()
        {
            var answer = this.query.Checklist(Scope("5") with { Kinds = [RequirementKind.Permission, RequirementKind.Recommendation] }).Value!;

            Assert.That(answer.Items.Select(item => item.SourceId), Is.EqualTo(new[] { "X_02", "X_04" }));
            Assert.That(answer.Total, Is.EqualTo(2));
        }

        [Test]
        public void A_scope_with_nothing_to_review_is_empty_and_not_a_miss()
        {
            var answer = this.query.Checklist(Scope("7")).Value!;

            Assert.That((answer.Total, answer.Deleted, answer.Position, answer.NextCursor), Is.EqualTo((0, 1, 0, (string?)null)));
            Assert.That(answer.Items, Is.Empty);
        }

        [Test]
        public void A_superseded_standard_is_reviewed_with_a_warning()
        {
            var answer = this.query.Checklist(new ReviewScope { Standard = "ECSS-X-ST-10", Issue = "C", Revision = 0 }).Value!;

            Assert.That((answer.Standard, answer.Items.Single().Status), Is.EqualTo(("ECSS-X-ST-10C", StandardStatus.Superseded)));
            Assert.That(answer.Warnings.Single(), Does.Contain("superseded"));
        }

        [Test]
        public void What_is_not_there_gives_no_list()
        {
            var clause = this.query.Checklist(Scope("5.1|5.9"));

            Assert.Multiple(() =>
            {
                Assert.That((clause.Value, clause.Miss?.Reason), Is.EqualTo(((ChecklistAnswer?)null, (MissReason?)MissReason.Clause)));
                Assert.That(clause.Miss?.Message, Does.Contain("5.9"));
                Assert.That(this.query.Checklist(new ReviewScope { Standard = "ECSS-X-ST-99" }).Miss?.Reason, Is.EqualTo(MissReason.Standard));
                Assert.That(
                    this.query.Checklist(new ReviewScope { Standard = "ECSS-X-ST-10", Revision = 7 }).Miss?.Reason, Is.EqualTo(MissReason.Revision));
                Assert.That(this.query.VerifyReview(Scope("5.9"), []).Miss?.Reason, Is.EqualTo(MissReason.Clause));
            });
        }

        [Test]
        public void A_cursor_of_another_checklist_is_refused()
        {
            var cursor = this.query.Checklist(Scope("5"), limit: 2).Value!.NextCursor!;

            Assert.Multiple(() =>
            {
                Assert.That(this.query.Checklist(Scope("5"), $" {cursor} ").Value!.Position, Is.EqualTo(3));
                Assert.That(this.query.Checklist(Scope("5|5.2"), cursor, 5).Value!.Position, Is.EqualTo(3), "the same list in other words");

                foreach (var (scope, other) in new[]
                {
                    (Scope(string.Empty), cursor),
                    (Scope("5") with { Kinds = [RequirementKind.Requirement] }, cursor),
                    (Scope("5"), "2"),
                    (Scope("5"), "wibble"),
                    (Scope("5"), "-" + cursor),
                    (Scope("5"), "7" + cursor[1..]),
                })
                {
                    var result = this.query.Checklist(scope, other);
                    Assert.That((result.Value, result.Miss?.Reason), Is.EqualTo(((ChecklistAnswer?)null, (MissReason?)MissReason.Cursor)), other);
                }
            });
        }

        [Test]
        public async Task A_cursor_is_refused_when_the_text_has_changed_since()
        {
            var edition = EditionId.Parse("ecss-2025-01-01");
            var scope = Scope("5") with { Edition = edition.ToString() };

            await this.Install(edition, Corpus("blue"));
            var cursor = this.query.Checklist(scope, limit: 2).Value!.NextCursor;

            await this.Install(edition, Corpus("purple"));

            Assert.That(this.query.Checklist(scope, cursor).Miss?.Reason, Is.EqualTo(MissReason.Cursor));
        }

        [Test]
        public void An_argument_that_cannot_be_used_is_refused()
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => this.query.Checklist(null!), Throws.ArgumentNullException);
                Assert.That(() => this.query.Checklist(Scope("5| ")), Throws.ArgumentException, "a blank clause is not the whole standard");
                Assert.That(() => this.query.Checklist(Scope("5"), limit: 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
                Assert.That(() => this.query.Checklist(Scope("5"), limit: SageQuery.MaximumPage + 1), Throws.InstanceOf<ArgumentOutOfRangeException>());
                Assert.That(
                    () => this.query.Checklist(Scope("5") with { Kinds = [RequirementKind.Deleted] }), Throws.ArgumentException);
                Assert.That(() => this.query.VerifyReview(Scope("5"), null!), Throws.ArgumentNullException);
            });
        }

        [Test]
        public void A_complete_review_with_exact_quotations_is_clean()
        {
            var items = this.Reviewed(string.Empty);
            items[0] = items[0] with { Verdict = ReviewVerdict.NotMet };
            items[1] = items[1] with { Verdict = ReviewVerdict.CannotTell };

            var result = this.query.VerifyReview(Scope(string.Empty), items);
            var check = result.Value!;

            Assert.Multiple(() =>
            {
                Assert.That(check.Findings, Is.Empty);
                Assert.That(check.IsClean, Is.True);
                Assert.That((check.Standard, check.Total), Is.EqualTo((Active, Everything.Length)));
                Assert.That(check.Tally, Is.EqualTo(new Dictionary<ReviewVerdict, int>
                {
                    [ReviewVerdict.Met] = 10,
                    [ReviewVerdict.PartlyMet] = 0,
                    [ReviewVerdict.NotMet] = 1,
                    [ReviewVerdict.CannotTell] = 1,
                    [ReviewVerdict.NotApplicable] = 0,
                }));
                Assert.That(check.Warnings, Is.Empty);
                Assert.That(result.Grounding?.Tier, Is.EqualTo(GroundingTier.Derived));
            });
        }

        [TestCase("The \"gizmo\" is on-board.", Description = "straight quotes and a plain hyphen")]
        [TestCase(" The\u00A0\u201Cgizmo\u201D  is\non\u00ADboard. ", Description = "other spaces and a soft hyphen")]
        public void A_quotation_with_another_kind_of_hyphen_quote_or_space_is_accepted(string quote)
        {
            Assert.That(this.Changed("X_04", item => item with { Quote = quote }).IsClean, Is.True);
        }

        [TestCase("X_04", "The gizmo is on-board.", "not the text", Description = "quotes left out")]
        [TestCase("X_04", "the \u201Cgizmo\u201D is on-board.", "not the text", Description = "another capital")]
        [TestCase("X_04", "The \u201Cgizmo\u201D is", "not the text", Description = "only a part")]
        [TestCase("X_04", "The \u201Cgizmo\u201D is on-board. NOTE One.", "not the text", Description = "with the note")]
        [TestCase("X_04", null, "does not quote")]
        [TestCase("X_04", " ", "does not quote")]
        [TestCase("X_05", "The gizmo is invented.", "nothing to quote", Description = "a requirement without a text")]
        public void A_quotation_that_differs_is_reported_with_the_text(string sourceId, string? quote, string message)
        {
            var check = this.Changed(sourceId, item => item with { Quote = quote });
            var finding = check.Findings.Single();

            Assert.Multiple(() =>
            {
                Assert.That(check.IsClean, Is.False);
                Assert.That((finding.Kind, finding.Item), Is.EqualTo((ReviewFindingKind.QuoteDiffers, Array.IndexOf(Everything, sourceId) + 1)));
                Assert.That(finding.Message, Does.Contain(message));
                Assert.That(finding.StoredText, Is.EqualTo(sourceId == "X_04" ? "The \u201Cgizmo\u201D is on\u2011board." : string.Empty));
                Assert.That(check.Tally[ReviewVerdict.Met], Is.EqualTo(Everything.Length), "it still has a verdict");
            });
        }

        [Test]
        public void A_requirement_without_a_verdict_is_reported()
        {
            var items = this.Reviewed(string.Empty).Where(item => item.Requirement is not ("X_01" or "X_07" or "X_10")).ToList();
            var check = this.query.VerifyReview(Scope(string.Empty), items).Value!;

            Assert.That(
                check.Findings.Select(finding => (finding.Kind, finding.Item, finding.Requirement)),
                Is.EqualTo(new[]
                {
                    (ReviewFindingKind.Missing, (int?)null, "5.1a"),
                    (ReviewFindingKind.Missing, null, "X_07"),
                    (ReviewFindingKind.Missing, null, "X_10"),
                }),
                "by identifier where the number is shared or missing");
            Assert.That(check.Tally.Values.Sum() + 3, Is.EqualTo(check.Total));
        }

        [Test]
        public void A_review_without_items_misses_everything()
        {
            var check = this.query.VerifyReview(Scope("5.2"), []).Value!;

            Assert.That(check.Findings.Select(finding => finding.Kind), Is.EqualTo(Enumerable.Repeat(ReviewFindingKind.Missing, 5)));
        }

        [TestCase(ReviewVerdict.Met, "the same one")]
        [TestCase(ReviewVerdict.NotMet, "a different one")]
        public void A_second_verdict_is_reported_and_not_counted(ReviewVerdict second, string message)
        {
            var items = this.Reviewed(string.Empty);
            items.Add(items[0] with { Requirement = "5.1a", Verdict = second });

            var check = this.query.VerifyReview(Scope(string.Empty), items).Value!;
            var finding = check.Findings.Single();

            Assert.That((finding.Kind, finding.Item), Is.EqualTo((ReviewFindingKind.Duplicate, 13)), "by number and by identifier it is the same one");
            Assert.That(finding.Message, Does.Contain("Item 1 ").And.Contain(message));
            Assert.That(check.Tally[ReviewVerdict.Met], Is.EqualTo(Everything.Length));
        }

        [TestCase("5.1z", ReviewFindingKind.Unknown, "no requirement 5.1z")]
        [TestCase("", ReviewFindingKind.Unknown, "no requirement")]
        [TestCase("5.1c", ReviewFindingKind.Deleted, "deleted")]
        [TestCase("X_03", ReviewFindingKind.Deleted, "deleted")]
        [TestCase("6a", ReviewFindingKind.OutOfScope, "not in the clauses")]
        [TestCase("5.2b", ReviewFindingKind.Ambiguous, "X_07, X_08")]
        public void An_item_that_is_not_about_a_requirement_of_the_scope_is_reported(string requirement, ReviewFindingKind kind, string message)
        {
            var items = this.Reviewed("5");
            items.Insert(1, new ReviewItem { Requirement = requirement, Verdict = ReviewVerdict.Met, Quote = "The gizmo." });

            var check = this.query.VerifyReview(Scope("5"), items).Value!;
            var finding = check.Findings.Single();

            Assert.That((finding.Kind, finding.Item, finding.Requirement), Is.EqualTo((kind, 2, requirement)));
            Assert.That(finding.Message, Does.Contain(message));
            Assert.That(check.Tally.Values.Sum(), Is.EqualTo(check.Total), "it is not counted");
        }

        [Test]
        public void A_number_shared_with_a_deleted_placeholder_names_the_live_requirement()
        {
            Assert.That(this.Changed("X_02", item => item with { Requirement = " 5.1b " }).IsClean, Is.True);
        }

        [TestCase("ECSS-X-ST-10", true)]
        [TestCase("ecss-x-st-10c rev.1", true)]
        [TestCase(" ", true)]
        [TestCase("ECSS-X-ST-10C", false, Description = "another revision")]
        [TestCase("ECSS-X-ST-20C", false)]
        [TestCase("a wibble", false)]
        public void An_item_that_cites_another_standard_is_reported(string standard, bool accepted)
        {
            var check = this.Changed("X_01", item => item with { Standard = standard });

            Assert.That(
                check.Findings.Select(finding => finding.Kind),
                Is.EqualTo(accepted ? [] : new[] { ReviewFindingKind.OtherStandard, ReviewFindingKind.Missing }));
        }

        [Test]
        public void An_item_can_cite_the_standard_as_the_scope_does()
        {
            var scope = new ReviewScope { Standard = "ECSS-X-ST-10C", Revision = 1, Clauses = ["A"] };
            var items = this.Reviewed("A").ConvertAll(item => item with { Standard = "ECSS-X-ST-10C" });

            Assert.That(this.query.VerifyReview(scope, items).Value!.IsClean, Is.True);
        }

        [Test]
        public void Not_applicable_is_warned_about_because_no_tailoring_was_checked()
        {
            var check = this.Changed("X_01", item => item with { Verdict = ReviewVerdict.NotApplicable });

            Assert.That(check.Warnings.Single(), Does.Contain("not applicable: 1"));
            Assert.That(check.Tally[ReviewVerdict.NotApplicable], Is.EqualTo(1));
        }

        private static ReviewScope Scope(string clauses) => new()
        {
            Standard = "ECSS-X-ST-10",
            Clauses = clauses.Length == 0 ? [] : clauses.Split('|'),
            Edition = Edition.ToString(),
        };

        private static SyntheticEarm Corpus(string colour)
        {
            static IReadOnlyList<string?> Row(string? number, string sourceId, string? text, string? notes = null, string type = "Requirement") =>
                SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", number, sourceId, text, notes, type: type);

            return new SyntheticEarm()
                .DataSheet(
                    "Current",
                    Row("5.1a", "X_01", $"The gizmo is {colour}."),
                    Row("5.1b", "X_02", "The gizmo may be red.", type: "Permission"),
                    Row("5.1b", "X_12", "<<deleted>>"),
                    Row("5.2a", "X_04", "The \u201Cgizmo\u201D is on\u2011board.", "NOTE One.", "Recommendation"),
                    Row("5.1c", "X_03", "<<deleted>>"),
                    Row("5.2c", "X_13", "<<deleted>>"),
                    Row("5.2.1a", "X_05", null),
                    Row("5.2.1b", "X_06", "The gizmo has a lid."),
                    Row("5.2b", "X_07", "The gizmo has a wheel."),
                    Row("5.2b", "X_08", "The gizmo has a handle."),
                    Row("6a", "X_09", "The gizmo is round."),
                    Row(null, "X_10", "The gizmo has a window."),
                    Row("5.20a", "X_11", "The gizmo is flat."),
                    Row("7a", "X_14", "<<deleted>>"),
                    Row("A.1a", "X_A1", "The plan lists each gizmo."),
                    Row("A.2.1<5.2>a", "X_A2", "The plan describes each gizmo."),
                    SyntheticEarm.Row("ECSS-X-ST-20C", "5.1a", "X_01", "The gizmo is square."))
                .DataSheet(
                    "Superseded",
                    SyntheticEarm.Row("ECSS-X-ST-10C", "5.1a", "X_01", "The gizmo is green.", project: "ECSS - Superseded v1.0"));
        }

        /// <summary>A review of a scope with every quotation exact and every verdict met, by identifier.</summary>
        /// <param name="clauses">The clauses.</param>
        /// <returns>The items.</returns>
        private List<ReviewItem> Reviewed(string clauses) =>
        [
            .. this.query.Checklist(Scope(clauses)).Value!.Items.Select(item => new ReviewItem
            {
                Requirement = item.SourceId,
                Verdict = ReviewVerdict.Met,
                Quote = item.Text,
            }),
        ];

        /// <summary>Checks a review of the whole standard in which one item is changed.</summary>
        /// <param name="sourceId">The requirement of the item.</param>
        /// <param name="change">Changes the item.</param>
        /// <returns>The check.</returns>
        private ReviewCheck Changed(string sourceId, Func<ReviewItem, ReviewItem> change) => this.query.VerifyReview(
            Scope(string.Empty),
            this.Reviewed(string.Empty).ConvertAll(item => item.Requirement == sourceId ? change(item) : item)).Value!;

        private List<ChecklistAnswer> Pages(ReviewScope scope, int limit)
        {
            var pages = new List<ChecklistAnswer>();

            do
            {
                pages.Add(this.query.Checklist(scope, pages.LastOrDefault()?.NextCursor, limit).Value!);
            }
            while (pages[^1].NextCursor is not null && pages.Count < 100);

            return pages;
        }

        private async Task Install(EditionId edition, SyntheticEarm workbook)
        {
            var sources = this.provider.GetRequiredService<ISageLayout>().Sources(edition);
            sources.Create();
            workbook.Save(Path.Combine(sources.FullName, EcssSource.WorkbookFileName));

            var build = await this.provider.GetRequiredService<ISageBuilder>().BuildAsync(edition);
            Assert.That(build.Refusal, Is.Null);

            var manifests = this.provider.GetRequiredService<IEditionManifestStore>();
            manifests.Write(manifests.Read().WithEdition(new InstalledEdition
            {
                Edition = edition.ToString(),
                LicenceAcceptedOn = new DateOnly(2026, 12, 1),
                Source = new EditionFile { FileName = "earm.xlsx", Sha256 = new string('0', 64), Verified = false },
            }));
        }
    }
}
