// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="EarmNormalizer"/>: each irregularity of the EARM, one at a time.
    /// </summary>
    [TestFixture]
    public class EarmNormalizerTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private int rowNumber;

        [SetUp]
        public void SetUp() => this.rowNumber = 2;

        [Test]
        public void A_row_becomes_a_record()
        {
            var record = Normalize(this.Row() with
            {
                Standard = "ECSS-X-ST-10-02C Rev. 1",
                Number = "5.2.1a",
                SourceId = "ECSS-X-ST-10-02_0001",
                Type = "Recommendation",
                ChangeStatus = "Normative Change",
                Text = "The gizmo is blue. ",
                Notes = "NOTE\tSee clause 5.2.1.",
            }).Requirements.Single().Requirements.Single();

            Assert.Multiple(() =>
            {
                Assert.That(record.Standard, Is.EqualTo("ECSS-X-ST-10-02"));
                Assert.That((record.Issue, record.Revision, record.Corrigendum), Is.EqualTo(("C", 1, 0)));
                Assert.That(record.Number, Is.EqualTo("5.2.1a"));
                Assert.That(record.SourceId, Is.EqualTo("ECSS-X-ST-10-02_0001"));
                Assert.That(record.Kind, Is.EqualTo(RequirementKind.Recommendation));
                Assert.That(record.Text, Is.EqualTo("The gizmo is blue."));
                Assert.That(record.TextHash, Is.EqualTo(TextForm.Hash("The gizmo is blue.")));
                Assert.That(record.Clause, Is.EqualTo("5.2.1"));
                Assert.That(record.ClauseTitle, Is.Null);
                Assert.That(record.Status, Is.EqualTo(StandardStatus.Active));
                Assert.That(record.Change, Is.EqualTo(RequirementChange.NormativeChange));
                Assert.That(record.Flags, Is.Empty);
                Assert.That(record.Notes, Is.EqualTo(new[] { "NOTE\tSee clause 5.2.1." }));
                Assert.That(record.References, Is.EqualTo(new[]
                {
                    new Reference("clause 5.2.1", null, "standardssage://ecss-2026-02-03/ECSS-X-ST-10-02C-Rev.1/clause/5.2.1"),
                }));
            });
        }

        [Test]
        public void A_standard_gets_its_branch_discipline_and_counts()
        {
            var standard = Normalize(
                this.Row() with { Standard = "ECSS-X-ST-10-02C" },
                this.Row() with { Standard = "ECSS-X-ST-10-02C", Type = "Permission" },
                this.Row() with { Standard = "ECSS-X-ST-10-02C", Text = "<<deleted>>" },
                this.Row() with { Standard = "ECSS-X-ST-10-02C" }).Standards.Standards.Single();

            Assert.Multiple(() =>
            {
                Assert.That((standard.Branch, standard.Discipline), Is.EqualTo(("X", "X-10")));
                Assert.That(standard.Title, Is.Null);
                Assert.That(standard.Counts, Is.EqualTo(new Dictionary<RequirementKind, int>
                {
                    [RequirementKind.Requirement] = 2,
                    [RequirementKind.Permission] = 1,
                    [RequirementKind.Deleted] = 1,
                }));
            });
        }

        [Test]
        public void A_superseded_standard_names_the_active_revision_or_else_the_newest_later_one()
        {
            var superseded = this.Row() with { Status = EarmStatus.Superseded };
            var standards = Normalize(
                superseded with { Standard = "ECSS-X-ST-10C" },
                superseded with { Standard = "ECSS-X-ST-10C Rev.1" },
                this.Row() with { Standard = "ECSS-X-ST-10C Rev. 2" },
                superseded with { Standard = "ECSS-X-ST-20C" },
                superseded with { Standard = "ECSS-X-ST-20C Rev.1 Corr.1" },
                this.Row() with { Standard = "ECSS-X-ST-20-01C" }).Standards.Standards;

            Assert.That(
                standards.Select(standard => (standard.Designation, standard.Status, standard.SupersededBy)),
                Is.EqualTo(new (string, StandardStatus, string?)[]
                {
                    ("ECSS-X-ST-10C", StandardStatus.Superseded, "ECSS-X-ST-10C-Rev.2"),
                    ("ECSS-X-ST-10C-Rev.1", StandardStatus.Superseded, "ECSS-X-ST-10C-Rev.2"),
                    ("ECSS-X-ST-10C-Rev.2", StandardStatus.Active, null),
                    ("ECSS-X-ST-20C", StandardStatus.Superseded, "ECSS-X-ST-20C-Rev.1-Corr.1"),
                    ("ECSS-X-ST-20C-Rev.1-Corr.1", StandardStatus.Superseded, null),
                    ("ECSS-X-ST-20-01C", StandardStatus.Active, null),
                }));
        }

        [TestCase("<<deleted>>")]
        [TestCase("<<deleted>>\n")]
        [TestCase("<< deleted >>")]
        [TestCase("<<Deleted>>.")]
        [TestCase("<deleted>")]
        [TestCase("<<deleted>")]
        [TestCase(">>deleted>>")]
        [TestCase("<<deleted, moved to 5.2a.")]
        [TestCase("<<deleted (moved to ECSS-X-ST-20)>>")]
        [TestCase("<<deleted, moved into requirement B.2.1<4>a>>")]
        public void A_placeholder_is_deleted_whatever_the_status_says(string text)
        {
            var records = this.Records(
                this.Row() with { Text = text, ChangeStatus = "Unchanged" }, this.Row() with { Text = text, ChangeStatus = "Deleted" });

            Assert.Multiple(() =>
            {
                Assert.That(records.Select(record => record.Kind), Is.All.EqualTo(RequirementKind.Deleted));
                Assert.That(records.SelectMany(record => record.Flags), Is.Empty);
                Assert.That(records[0].Change, Is.EqualTo(RequirementChange.Unchanged), "the source's own statement is kept");
            });
        }

        [TestCase("The gizmo is blue.")]
        [TestCase("The gizmo has:\n1. a lid\n2. <<deleted>>")]
        [TestCase("<<first sentence deleted, moved to 5.2a>>The gizmo is blue.")]
        [TestCase("<<deleted>> The gizmo is blue.")]
        [TestCase("<<deleted>>\nThe gizmo is blue.")]
        public void A_requirement_marked_as_deleted_that_has_its_text_stays_and_is_flagged(string text)
        {
            var records = this.Records(
                this.Row() with { Text = text, ChangeStatus = "Deleted" }, this.Row() with { Text = text });

            Assert.Multiple(() =>
            {
                Assert.That(records.Select(record => record.Kind), Is.All.EqualTo(RequirementKind.Requirement));
                Assert.That(records[0].Flags, Is.EqualTo(new[] { RequirementFlag.MarkedDeleted }));
                Assert.That(records[1].Flags, Is.Empty);
            });
        }

        [Test]
        public void A_record_without_number_or_text_is_kept_and_flagged()
        {
            var records = this.Records(
                this.Row() with { Number = null },
                this.Row() with { Number = " ", Text = null },
                this.Row() with { Text = "\u00A0" },
                this.Row() with { Text = null, ChangeStatus = "Deleted" });

            Assert.Multiple(() =>
            {
                Assert.That(records[0].Flags, Is.EqualTo(new[] { RequirementFlag.NoNumber }));
                Assert.That((records[0].Number, records[0].Clause), Is.EqualTo(((string?)null, (string?)null)));
                Assert.That(records[1].Flags, Is.EqualTo(new[] { RequirementFlag.NoNumber, RequirementFlag.NoText }));
                Assert.That(records[2].Flags, Is.EqualTo(new[] { RequirementFlag.NoText }));
                Assert.That((records[2].Text, records[2].Kind), Is.EqualTo((string.Empty, RequirementKind.Requirement)));
                Assert.That(records[3].Flags, Is.EqualTo(new[] { RequirementFlag.NoText }));
                Assert.That(records[3].Kind, Is.EqualTo(RequirementKind.Deleted));
            });
        }

        [Test]
        public void Records_that_share_a_number_are_both_kept_and_flagged()
        {
            var records = this.Records(
                this.Row() with { Number = "5.1a", Text = "<<deleted>>" },
                this.Row() with { Number = "5.1a" },
                this.Row() with { Number = "5.1b" });

            Assert.That(
                records.Select(record => (record.Number, record.Kind, record.Flags.Contains(RequirementFlag.SharedNumber))),
                Is.EqualTo(new[]
                {
                    ("5.1a", RequirementKind.Deleted, true),
                    ("5.1a", RequirementKind.Requirement, true),
                    ("5.1b", RequirementKind.Requirement, false),
                }));
        }

        [Test]
        public void The_same_number_in_two_revisions_is_not_shared()
        {
            var earm = Normalize(
                this.Row() with { Number = "5.1a" },
                this.Row() with { Number = "5.1a", Standard = "ECSS-X-ST-10C Rev.1" });

            Assert.That(earm.Report.Totals.Flags, Is.Empty);
        }

        [Test]
        public void An_exact_duplicate_is_merged_and_counted()
        {
            var row = this.Row() with { Text = "The on-board gizmo is blue." };
            var earm = Normalize(
                row,
                this.Row(),
                row with { RowNumber = 9, Text = "The on\u2011board  gizmo is blue.\n", Version = "2" });

            Assert.Multiple(() =>
            {
                Assert.That(earm.Requirements.Single().Requirements, Has.Count.EqualTo(2));
                Assert.That(earm.Requirements.Single().Requirements[0].Text, Is.EqualTo("The on-board gizmo is blue."));
                Assert.That(earm.Report.Totals, Has.Property("RowsRead").EqualTo(3).And.Property("RowsMerged").EqualTo(1));
                Assert.That(earm.Report.Totals.Flags, Is.Empty);
                Assert.That(earm.Report.DifferingDuplicates, Is.Empty);
            });
        }

        [Test]
        public void A_duplicate_that_differs_is_merged_flagged_and_reported()
        {
            var row = this.Row() with { SourceId = "ECSS-X-ST-10_7", Notes = "NOTE\tOne." };
            var earm = Normalize(
                row,
                row with
                {
                    RowNumber = 9, Type = "Permission", ChangeStatus = "Unchanged", Text = "The gizmo is red.", Notes = "NOTE\tTwo.",
                });

            Assert.Multiple(() =>
            {
                Assert.That(earm.Requirements.Single().Requirements.Single().Text, Is.EqualTo(row.Text));
                Assert.That(
                    earm.Requirements.Single().Requirements.Single().Flags,
                    Is.EqualTo(new[] { RequirementFlag.DifferingDuplicate }));

                var reported = earm.Report.DifferingDuplicates.Single();

                Assert.That(
                    (reported.Designation, reported.SourceId, reported.Kept, reported.Merged),
                    Is.EqualTo(("ECSS-X-ST-10C", "ECSS-X-ST-10_7", "Current, row 3", "Current, row 9")));
                Assert.That(reported.Differs, Is.EqualTo(new[] { "type", "change", "text", "notes" }));
            });
        }

        [Test]
        public void An_identifier_of_another_standard_stays_where_it_is_listed()
        {
            var record = this.Records(this.Row() with { SourceId = "ECSS-X-ST-60-13_0001" }).Single();

            Assert.That((record.Standard, record.SourceId), Is.EqualTo(("ECSS-X-ST-10", "ECSS-X-ST-60-13_0001")));
        }

        [Test]
        public void The_records_are_in_the_order_of_the_source()
        {
            var numbers = new[] { "5.10a", "5.2a", "A.1a", "4a" };

            Assert.That(
                this.Records([.. numbers.Select(number => this.Row() with { Number = number })]).Select(record => record.Number),
                Is.EqualTo(numbers));
        }

        [TestCase("NOTE 1\tOne.\nNOTE 2\tTwo,\nwith a list.", "NOTE 1\tOne.", "NOTE 2\tTwo,\nwith a list.")]
        [TestCase(" \u00A0NOTE One.\n\n  NOTE Two. ", "NOTE One.", "NOTE Two.")]
        [TestCase("EXPECTED OUTPUT: a gizmo.\nNOTE\tOne.", "EXPECTED OUTPUT: a gizmo.", "NOTE\tOne.")]
        [TestCase("Without a marker, see NOTE 2.\nNOTES are here.", "Without a marker, see NOTE 2.\nNOTES are here.")]
        [TestCase(" \n")]
        [TestCase(null)]
        public void The_notes_of_a_cell_are_split_on_their_markers(string? cell, params string[] notes) =>
            Assert.That(EarmNormalizer.Notes(cell), Is.EqualTo(notes));

        [Test]
        public void A_row_that_cannot_be_understood_stops_the_generation_and_is_named()
        {
            this.Refused("standard", this.Row() with { Standard = "ECSS-X-ST-10" });
            this.Refused("standard", this.Row() with { Standard = "ISO-9001A" });
            this.Refused("standard", this.Row() with { Standard = null });
            this.Refused("type 'Wish'", this.Row() with { Type = "Wish" });
            this.Refused("change status 'Lost'", this.Row() with { ChangeStatus = "Lost" });
            this.Refused("no identifier", this.Row() with { SourceId = null });
            this.Refused("contradicts", this.Row() with { Status = EarmStatus.Superseded });
            this.Refused(
                "is 5.9z, but has the identifier ECSS-X-ST-10_1",
                this.Row() with { SourceId = "ECSS-X-ST-10_1", Number = "5.9z" });
        }

        [Test]
        public void A_cancelled_generation_stops()
        {
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();

            Assert.That(
                () => EarmNormalizer.Normalize(Edition, [this.Row()], cancelled.Token),
                Throws.InstanceOf<OperationCanceledException>());
        }

        private static NormalizedEarm Normalize(params EarmRow[] rows) => EarmNormalizer.Normalize(Edition, rows);

        private IReadOnlyList<RequirementRecord> Records(params EarmRow[] rows) =>
            Normalize(rows).Requirements.Single().Requirements;

        private void Refused(string reason, EarmRow row)
        {
            this.rowNumber = 2;
            var first = this.Row() with { SourceId = "ECSS-X-ST-10_1" };

            Assert.That(
                () => Normalize(first, row with { RowNumber = 77 }),
                Throws.InstanceOf<GenerationRefusedException>()
                    .With.Message.Contains("row 77 of sheet 'Current'").And.Message.Contains(reason));
        }

        /// <summary>A row with a number and an identifier of its own.</summary>
        /// <returns>The row.</returns>
        private EarmRow Row()
        {
            this.rowNumber++;

            return new EarmRow
            {
                Sheet = "Current",
                RowNumber = this.rowNumber,
                Status = EarmStatus.Current,
                Standard = "ECSS-X-ST-10C",
                Number = $"5.{this.rowNumber}a",
                Type = "Requirement",
                SourceId = $"ECSS-X-ST-10_{this.rowNumber:0000}",
                Version = "1",
                ChangeStatus = "Created",
                Text = "The gizmo is blue.",
            };
        }
    }
}
