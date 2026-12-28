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
    /// Tests <see cref="SageQuery.Compare(string, string, string, int, string)"/> on a synthetic edition with three revisions of
    /// one standard, and with others that have what is special: new identifiers, several differences at once, or none.
    /// </summary>
    [TestFixture]
    public class SageQueryCompareTests
    {
        private const string First = "ECSS-X-ST-10C";
        private const string Second = "ECSS-X-ST-10C Rev.1";
        private const string Third = "ECSS-X-ST-10C Rev.2";

        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private DirectoryInfo home = null!;
        private ServiceProvider provider = null!;
        private ISageQuery query = null!;

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-compare-{Guid.NewGuid():N}"));
            this.provider = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = this.home).BuildServiceProvider();
            this.query = this.provider.GetRequiredService<ISageQuery>();

            await this.Install(Edition, Corpus("green"));
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            this.provider.Dispose();
            this.home.Delete(recursive: true);
        }

        [TestCase("X_01", "Text", RequirementChange.NormativeChange)]
        [TestCase("X_02", "Renumbered", RequirementChange.Unchanged)]
        [TestCase("X_04", "Notes", RequirementChange.Unchanged, Description = "the source says otherwise, and both are given")]
        [TestCase("X_05", "Kind", RequirementChange.NormativeChange)]
        [TestCase("X_06", "MarkedOnly", RequirementChange.NormativeChange, Description = "its table can have changed")]
        [TestCase("X_07", "Removed", RequirementChange.Deleted)]
        [TestCase("X_08", "Removed", null, Description = "there is no placeholder of it")]
        [TestCase("X_10", "Added", RequirementChange.Created, Description = "it was deleted before")]
        [TestCase("X_12", "Added", RequirementChange.Created)]
        public void What_differs_is_told_with_what_the_source_says(string id, string differences, RequirementChange? change)
        {
            var item = this.query.Compare(First, Second).Value!.Items.Single(item => (item.To ?? item.From)!.SourceId == id);

            Assert.That((string.Join(' ', item.Differences), item.Change), Is.EqualTo((differences, change)));
        }

        [TestCase("W_01", "Notes", Description = "the older revision has the note within the text")]
        [TestCase("W_02", "Text", Description = "the note is the same one, but no longer within the text")]
        [TestCase("W_03", "Text Notes")]
        [TestCase("W_04", "Notes", Description = "there was no note")]
        [TestCase("W_05", "Notes", Description = "the note is gone")]
        [TestCase("W_06", "Renumbered Text Notes Kind")]
        [TestCase("W_07", "Renumbered", Description = "that explains the mark of the source")]
        [TestCase("W_08", "MarkedOnly", Description = "the source marks it as deleted and gives its text")]
        [TestCase("W_13", "Added", Description = "it was deleted before")]
        [TestCase("W_14", "Text", Description = "the newer revision has the same note within the text")]
        [TestCase("W_20", "Text", Description = "both have the note within the text")]
        public void Everything_that_differs_is_told(string id, string differences)
        {
            var item = this.query.Compare("ECSS-X-ST-40C").Value!.Items.Single(item => item.To?.SourceId == id);

            Assert.That(string.Join(' ', item.Differences), Is.EqualTo(differences));
        }

        [Test]
        public void One_with_several_differences_counts_once_and_one_with_only_another_identifier_not()
        {
            var answer = this.query.Compare("ECSS-X-ST-40C").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(
                    (answer.Total, answer.Added, answer.Removed, answer.Renumbered, answer.Changed, answer.MarkedOnly), Is.EqualTo((11, 1, 0, 2, 8, 1)));
                Assert.That(answer.Unchanged, Is.EqualTo(2), "the two with another identifier");
                Assert.That(answer.Items.Select(item => item.To?.SourceId), Has.None.AnyOf("W_19", "W_11", "W_10"), "nor a placeholder that only the newer one has");
                Assert.That(answer.Warnings.Single(), Does.StartWith("2 requirements have another identifier"), "although neither is listed");
                Assert.That(answer.Items.Single(item => item.To?.SourceId == "W_08").Change, Is.EqualTo(RequirementChange.Deleted));
            });
        }

        [Test]
        public void One_that_comes_back_shows_its_placeholder_unless_the_source_says_it_is_new()
        {
            var back = this.query.Compare("ECSS-X-ST-40C").Value!.Items.Single(item => item.To?.SourceId == "W_13");
            var created = this.query.Compare(First, Second).Value!.Items.Single(item => item.To?.SourceId == "X_10");

            Assert.Multiple(() =>
            {
                Assert.That((back.From?.Kind, back.PairedBy), Is.EqualTo((RequirementKind.Deleted, RequirementPairing.SourceId)));
                Assert.That((created.From, created.PairedBy), Is.EqualTo(((ComparedRequirement?)null, (RequirementPairing?)null)));
            });
        }

        [Test]
        public void Two_revisions_without_a_difference_give_an_empty_page_and_not_a_miss()
        {
            var answer = this.query.Compare("ECSS-X-ST-50C Rev.1").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.To, Is.EqualTo("ECSS-X-ST-50C-Rev.1-Corr.1"));
                Assert.That((answer.Total, answer.Unchanged, answer.Position, answer.Items.Count, answer.NextCursor), Is.EqualTo((0, 1, 0, 0, (string?)null)));
            });
        }

        [Test]
        public void Without_a_revision_in_force_the_newest_one_is_compared_with_a_warning()
        {
            var answer = this.query.Compare("ECSS-X-ST-60C").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.To, Is.EqualTo("ECSS-X-ST-60C-Rev.1"));
                Assert.That(answer.Warnings, Has.Count.EqualTo(2));
                Assert.That(answer.Warnings[0], Does.Contain("holds no later revision"));
                Assert.That(answer.Warnings[1], Does.StartWith("1 requirements have no text"), "the older one lacks it");
            });
        }

        [TestCase("purple", "new")]
        [TestCase("green", "old", Description = "in the older revision")]
        public async Task A_cursor_is_refused_when_a_text_has_changed_since(string colour, string roof)
        {
            const string Other = "ecss-2025-01-01";

            await this.Install(EditionId.Parse(Other), Corpus("green"));
            var cursor = this.query.Compare(First, Second, limit: 2, edition: Other).Value!.NextCursor;
            var before = this.query.Compare(First, Second, cursor, edition: Other).Value?.Position;

            await this.Install(EditionId.Parse(Other), Corpus(colour, roof));

            Assert.That((before, this.query.Compare(First, Second, cursor, edition: Other).Miss?.Reason), Is.EqualTo((3, MissReason.Cursor)));
        }

        [Test]
        public void The_counts_are_of_every_requirement_and_what_is_the_same_is_not_listed()
        {
            var result = this.query.Compare(First, Second);
            var answer = result.Value!;

            Assert.Multiple(() =>
            {
                Assert.That((answer.From, answer.To), Is.EqualTo(("ECSS-X-ST-10C", "ECSS-X-ST-10C-Rev.1")));
                Assert.That(
                    (answer.Total, answer.Added, answer.Removed, answer.Renumbered, answer.Changed, answer.MarkedOnly), Is.EqualTo((9, 2, 2, 1, 3, 1)));
                Assert.That(answer.Unchanged, Is.EqualTo(2), "a note that was moved, and another kind of space and hyphen");
                Assert.That(
                    answer.Items.Select(item => (item.To ?? item.From)!.SourceId),
                    Is.EqualTo(new[] { "X_01", "X_02", "X_04", "X_05", "X_06", "X_07", "X_08", "X_10", "X_12" }));
                Assert.That((answer.Position, answer.NextCursor), Is.EqualTo((1, (string?)null)));
                Assert.That(answer.Copyright, Does.Contain("European Space Agency"));
                Assert.That(result.Grounding, Is.EqualTo(new Grounding(
                    GroundingTier.Derived, "ecss-2026-02-03", "knowledge/ecss/ecss-2026-02-03/standards/ECSS-X-ST-10C-Rev.1/requirements.json")));
            });
        }

        [Test]
        public void Both_sides_are_given_word_for_word_with_an_address()
        {
            var items = this.query.Compare(First, Second).Value!.Items;
            var notes = items.Single(item => item.To?.SourceId == "X_04");
            var deleted = items.Single(item => item.To?.SourceId == "X_07");
            var gone = items.Single(item => item.From?.SourceId == "X_08");
            var added = items.Single(item => item.To?.SourceId == "X_12");

            Assert.Multiple(() =>
            {
                Assert.That((notes.From!.Number, notes.From.Kind, notes.From.Text), Is.EqualTo(("5.1d", RequirementKind.Requirement, "The lever is long.")));
                Assert.That((notes.From.Notes.Single(), notes.To!.Notes.Single()), Is.EqualTo(("NOTE One.", "NOTE Two.")));
                Assert.That(notes.From.Address, Is.EqualTo("standardssage://ecss-2026-02-03/ECSS-X-ST-10C/req/5.1d"));
                Assert.That(notes.To.Address, Is.EqualTo("standardssage://ecss-2026-02-03/ECSS-X-ST-10C-Rev.1/req/5.1d"));
                Assert.That((notes.PairedBy, gone.PairedBy, added.PairedBy), Is.EqualTo((RequirementPairing.SourceId, (RequirementPairing?)null, (RequirementPairing?)null)));
                Assert.That((deleted.From!.Text, deleted.To!.Text), Is.EqualTo(("The shed is empty.", "<<deleted, moved to 5.3a>>")));
                Assert.That((gone.To, added.From), Is.EqualTo(((ComparedRequirement?)null, (ComparedRequirement?)null)));
                Assert.That(added.To!.Flags, Does.Contain(RequirementFlag.NoText));
            });
        }

        [Test]
        public void What_is_uncertain_is_warned_about()
        {
            var warnings = this.query.Compare(First, Second).Value!.Warnings;

            Assert.Multiple(() =>
            {
                Assert.That(warnings, Has.Count.EqualTo(3));
                Assert.That(warnings[0], Does.Contain("Rev.1 is superseded"));
                Assert.That(warnings[1], Does.StartWith("1 requirements of the older revision are not in the newer one"));
                Assert.That(warnings[2], Does.StartWith("1 requirements have no text"));
            });
        }

        [Test]
        public void A_requirement_with_another_identifier_is_found_by_its_wording_with_a_warning()
        {
            var answer = this.query.Compare("ECSS-X-ST-20C").Value!;

            Assert.Multiple(() =>
            {
                Assert.That((answer.Changed, answer.Added, answer.Removed), Is.EqualTo((1, 1, 0)));
                Assert.That((answer.Items[0].From!.SourceId, answer.Items[0].To!.SourceId, answer.Items[0].PairedBy), Is.EqualTo(("Y_01", "Y_11", RequirementPairing.Wording)));
                Assert.That(answer.Warnings.Single(), Does.StartWith("1 requirements have another identifier"));
            });
        }

        [Test]
        public void Without_the_newer_revision_it_is_the_one_in_force_and_those_between_are_named()
        {
            var answer = this.query.Compare(First, " ").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.To, Is.EqualTo("ECSS-X-ST-10C-Rev.2"));
                Assert.That(answer.Warnings[0], Does.StartWith("ECSS-X-ST-10C Rev.1 came between these two."));
                Assert.That(this.query.Compare(Second).Value!.Warnings, Has.None.Contains("came between"));
            });
        }

        [Test]
        public void The_pages_together_are_the_whole_list()
        {
            var whole = this.query.Compare(First, Second).Value!;
            var pages = new List<ComparisonAnswer>();

            do
            {
                pages.Add(this.query.Compare(First, Second, pages.LastOrDefault()?.NextCursor, 4).Value!);
            }
            while (pages[^1].NextCursor is not null && pages.Count < 10);

            Assert.Multiple(() =>
            {
                Assert.That(pages.Select(page => (page.Position, page.Items.Count, page.Total)), Is.EqualTo(new[] { (1, 4, 9), (5, 4, 9), (9, 1, 9) }));
                Assert.That(pages.SelectMany(page => page.Items).Select(item => item.To?.Address), Is.EqualTo(whole.Items.Select(item => item.To?.Address)));
                Assert.That(this.query.Compare(Second, Third, pages[0].NextCursor).Miss?.Reason, Is.EqualTo(MissReason.Cursor));
            });
        }

        [Test]
        public void A_placeholder_that_the_newer_revision_leaves_out_is_not_removed()
        {
            var answer = this.query.Compare(Second, Third).Value!;

            Assert.Multiple(() =>
            {
                Assert.That((answer.Unchanged, answer.Removed, answer.Total), Is.EqualTo((1, 8, 8)), "there are two placeholders");
                Assert.That(answer.Warnings[0], Does.StartWith("8 requirements of the older revision"));
            });
        }

        [Test]
        public void The_same_revision_twice_is_a_miss_that_names_the_others()
        {
            var twice = this.query.Compare("ECSS-X-ST-10").Miss!;
            var only = this.query.Compare("ECSS-X-ST-30C").Miss!;

            Assert.Multiple(() =>
            {
                Assert.That((twice.Reason, only.Reason), Is.EqualTo((MissReason.Revision, MissReason.Revision)));
                Assert.That(twice.Message, Does.Contain("ECSS-X-ST-10C Rev.1, ECSS-X-ST-10C."));
                Assert.That(twice.Suggestions, Is.EqualTo(new[] { "ECSS-X-ST-10C-Rev.1", "ECSS-X-ST-10C" }));
                Assert.That((only.Message, only.Suggestions.Count), Is.EqualTo(("ECSS-X-ST-30C is the only revision of this standard in edition ecss-2026-02-03, so there is nothing to compare it with.", 0)));
            });
        }

        [Test]
        public void A_revision_or_an_edition_that_is_not_there_is_a_miss()
        {
            Assert.Multiple(() =>
            {
                Assert.That(this.query.Compare("ECSS-X-ST-10C Rev.7").Miss?.Reason, Is.EqualTo(MissReason.Revision));
                Assert.That(this.query.Compare(First, "ECSS-X-ST-10C Rev.7").Miss?.Reason, Is.EqualTo(MissReason.Revision));
                Assert.That(this.query.Compare("ECSS-X-ST-99C").Miss?.Reason, Is.EqualTo(MissReason.Standard));
                Assert.That(this.query.Compare(First, edition: "ecss-2020-01-01").Miss?.Reason, Is.EqualTo(MissReason.Edition));
            });
        }

        [Test]
        public void An_argument_that_cannot_be_used_is_refused()
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => this.query.Compare(" "), Throws.ArgumentException);
                Assert.That(() => this.query.Compare(Second, First), Throws.ArgumentException.With.Message.Contains("ECSS-X-ST-10C Rev.1 is newer than ECSS-X-ST-10C."));
                Assert.That(() => this.query.Compare(First, "ECSS-X-ST-20C"), Throws.ArgumentException.With.Message.Contains("different standards"));
                Assert.That(() => this.query.Compare(First, limit: 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
                Assert.That(() => this.query.Compare(First, limit: SageQuery.MaximumPage + 1), Throws.InstanceOf<ArgumentOutOfRangeException>());
            });
        }

        /// <summary>Makes the workbook.</summary>
        /// <param name="colour">A word of a requirement of the newer revisions.</param>
        /// <param name="roof">A word of one of the oldest revision.</param>
        /// <returns>The workbook.</returns>
        private static SyntheticEarm Corpus(string colour, string roof = "new")
        {
            const string Fourth = "ECSS-X-ST-40C";
            const string FourthNew = "ECSS-X-ST-40C Rev.1";

            return new SyntheticEarm()
                .DataSheet(
                    "Current",
                    New(Third, "5.1a", "X_01", $"The gizmo is {colour}.", change: "Unchanged"),
                    New("ECSS-X-ST-20C Rev.1", "5.1a", "Y_11", "The gizmo is on the green wall of the old and dry cellar."),
                    New("ECSS-X-ST-20C Rev.1", "5.2a", "Y_12", "A lever has two ends."),
                    New("ECSS-X-ST-30C", "5.1a", "Z_01", "The wibble is flat."),
                    New(FourthNew, "6.1a", "W_01", "The gizmo is blue.", "NOTE A light one.", change: "Informative Change"),
                    New(FourthNew, "6.2a", "W_02", "The door is new.", "NOTE A dark one.", change: "Normative Change"),
                    New(FourthNew, "6.3a", "W_03", "The roof is new.", "NOTE A light one.", change: "Normative Change"),
                    New(FourthNew, "6.4a", "W_04", "The shed is dry.", "NOTE A light one.", change: "Informative Change"),
                    New(FourthNew, "6.5a", "W_05", "The gate is dry.", change: "Informative Change"),
                    New(FourthNew, "6.6b", "W_06", "The crate is long.", "NOTE Two.", change: "Normative Change"),
                    New(FourthNew, "6.7b", "W_07", "The lamp is lit.", change: "Normative Change"),
                    New(FourthNew, "6.8a", "W_08", "The rope is long.", change: "Deleted"),
                    New(FourthNew, "6.9a", "W_19", "The spring of the wibble is new."),
                    New(FourthNew, "6.10a", "W_10", "<<deleted>>"),
                    New(FourthNew, "6.12a", "W_11", "The hinge of the wibble is old."),
                    New(FourthNew, "6.13a", "W_13", "The bolt is back.", change: "Normative Change"),
                    New(FourthNew, "6.14a", "W_14", "The cable is new. NOTE One.", change: "Normative Change"),
                    New(FourthNew, "6.20a", "W_20", "The chair is new. NOTE A dark one.", change: "Normative Change"),
                    New("ECSS-X-ST-50C Rev.1 Corr.1", "5.1a", "V_01", "The wibble is flat.", change: "Unchanged"))
                .DataSheet(
                    "Superseded",
                    Old(First, "5.1a", "X_01", "The gizmo is blue."),
                    Old(First, "5.1b", "X_02", "The wibble is round."),
                    Old(First, "5.1c", "X_03", "The gizmo is dry. NOTE A wet one is not."),
                    Old(First, "5.1d", "X_04", "The lever is long.", "NOTE One."),
                    Old(First, "5.1e", "X_05", "The door is flat.", type: "Recommendation"),
                    Old(First, "5.1f", "X_06", "The gizmo is as in Table 5-1."),
                    Old(First, "5.1g", "X_07", "The shed is empty."),
                    Old(First, "5.1h", "X_08", $"The roof is {roof}."),
                    Old(First, "5.1i", "X_09", "<<deleted>>"),
                    Old(First, "5.1j", "X_10", "<<deleted>>"),
                    Old(First, "5.1k", "X_11", "The gizmo\u00A0is on\u2011board."),
                    Old(Second, "5.1a", "X_01", $"The gizmo is {colour}.", change: "Normative Change"),
                    Old(Second, "5.2a", "X_02", "The wibble is round.", change: "Unchanged"),
                    Old(Second, "5.1c", "X_03", "The gizmo is dry.", "NOTE A wet one is not.", change: "Informative Change"),
                    Old(Second, "5.1d", "X_04", "The lever is long.", "NOTE Two.", change: "Unchanged"),
                    Old(Second, "5.1e", "X_05", "The door is flat.", change: "Normative Change"),
                    Old(Second, "5.1f", "X_06", "The gizmo is as in Table 5-1.", change: "Normative Change"),
                    Old(Second, "5.1g", "X_07", "<<deleted, moved to 5.3a>>", change: "Deleted"),
                    Old(Second, "5.1i", "X_09", "<<deleted>>", change: "Unchanged"),
                    Old(Second, "5.1j", "X_10", "The crate is back.", change: "Created"),
                    Old(Second, "5.1k", "X_11", "The gizmo is on-board.", change: "Unchanged"),
                    Old(Second, "5.3a", "X_12", null, change: "Created"),
                    Old("ECSS-X-ST-20C", "5.1a", "Y_01", "The gizmo is on the blue wall of the old and dry cellar."),
                    Old(Fourth, "6.1a", "W_01", "The gizmo is blue. NOTE A dark one."),
                    Old(Fourth, "6.2a", "W_02", "The door is old. NOTE A dark one."),
                    Old(Fourth, "6.3a", "W_03", "The roof is old. NOTE A dark one."),
                    Old(Fourth, "6.4a", "W_04", "The shed is dry."),
                    Old(Fourth, "6.5a", "W_05", "The gate is dry.", "NOTE One."),
                    Old(Fourth, "6.6a", "W_06", "The crate is short.", "NOTE One.", type: "Recommendation"),
                    Old(Fourth, "6.7a", "W_07", "The lamp is lit."),
                    Old(Fourth, "6.8a", "W_08", "The rope is long."),
                    Old(Fourth, "6.9a", "W_09", "The spring of the wibble is new."),
                    Old(Fourth, "6.11a", "W_11", "<<deleted>>"),
                    Old(Fourth, "6.12a", "W_12", "The hinge of the wibble is old."),
                    Old(Fourth, "6.13a", "W_13", "<<deleted>>"),
                    Old(Fourth, "6.14a", "W_14", "The cable is old.", "NOTE One."),
                    Old(Fourth, "6.20a", "W_20", "The chair is old. NOTE A dark one."),
                    Old("ECSS-X-ST-50C Rev.1", "5.1a", "V_01", "The wibble is flat."),
                    Old("ECSS-X-ST-60C", "5.1a", "U_01", null),
                    Old("ECSS-X-ST-60C Rev.1", "5.1a", "U_01", "The wibble is flat.", change: "Normative Change"));

            static IReadOnlyList<string?> New(string standard, string number, string id, string text, string? notes = null, string change = "Created") =>
                SyntheticEarm.Row(standard, number, id, text, notes, change: change);

            static IReadOnlyList<string?> Old(
                string standard, string number, string id, string? text, string? notes = null, string type = "Requirement", string change = "Created") =>
                SyntheticEarm.Row(standard, number, id, text, notes, "ECSS - Superseded v1.0", type, change);
        }

        private async Task Install(EditionId edition, SyntheticEarm workbook)
        {
            var sources = this.provider.GetRequiredService<ISageLayout>().Sources(edition);
            sources.Create();
            workbook.Save(Path.Combine(sources.FullName, EcssSource.WorkbookFileName));

            Assert.That((await this.provider.GetRequiredService<ISageBuilder>().BuildAsync(edition)).Refusal, Is.Null);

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
