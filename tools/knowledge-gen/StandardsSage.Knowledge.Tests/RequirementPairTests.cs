// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Collections.Generic;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Tests <see cref="RequirementPair"/>: which requirements of two revisions are the same one.
    /// </summary>
    [TestFixture]
    public class RequirementPairTests
    {
        private const string Long = "The gizmo is on the blue wall of the old and dry cellar.";

        [Test]
        public void An_identifier_pairs_whatever_the_number_and_the_wording_are() =>
            Assert.That(
                Paired([Of("X_01", "5.1a", "The gizmo is blue.")], [Of("X_01", "7.3c", "A lever has two ends.", RequirementChange.NormativeChange)]),
                Is.EqualTo(new[] { "X_01=X_01 SourceId" }));

        [Test]
        public void An_identifier_that_is_used_again_for_another_requirement_does_not_pair() =>
            Assert.That(
                Paired(
                    [Of("X_01", "5.1a", Long)],
                    [Of("X_01", "6.2a", "A lever has two ends.", RequirementChange.Created), Of("X_09", "5.1a", Long, RequirementChange.Created)]),
                Is.EqualTo(new[] { "-=X_01 ", "X_01=X_09 Wording" }));

        [Test]
        public void An_identifier_of_a_requirement_that_is_marked_created_pairs_when_the_wording_is_alike() =>
            Assert.That(
                Paired([Of("X_01", "5.1a", "The gizmo is blue.")], [Of("X_01", "5.1a", "The gizmo is green.", RequirementChange.Created)]),
                Is.EqualTo(new[] { "X_01=X_01 SourceId" }));

        [Test]
        public void An_identifier_of_a_deleted_requirement_that_is_used_again_leaves_the_new_one_to_its_wording() =>
            Assert.That(
                Paired(
                    [Of("X_01", "5.1a", "<<deleted>>", kind: RequirementKind.Deleted), Of("X_02", "5.2a", Long)],
                    [Of("X_01", "5.2a", Long, RequirementChange.Created)]),
                Is.EqualTo(new[] { "X_01=- ", "X_02=X_01 Wording" }));

        [Test]
        public void A_deleted_requirement_that_comes_back_keeps_its_identifier() =>
            Assert.That(
                Paired(
                    [Of("X_01", "5.1a", "<<deleted>>", kind: RequirementKind.Deleted)], [Of("X_01", "5.1a", Long, RequirementChange.NormativeChange)]),
                Is.EqualTo(new[] { "X_01=X_01 SourceId" }));

        [TestCase(Long, "")]
        [TestCase("", Long)]
        [TestCase("", "")]
        public void Without_a_text_nothing_says_that_an_identifier_is_used_again(string from, string to) =>
            Assert.That(
                Paired([Of("X_01", "5.1a", from)], [Of("X_01", "5.1a", to, RequirementChange.Created)]), Is.EqualTo(new[] { "X_01=X_01 SourceId" }));

        [Test]
        public void A_deleted_placeholder_that_is_marked_created_keeps_its_identifier() =>
            Assert.That(
                Paired([Of("X_01", "5.1a", Long)], [Of("X_01", "5.1a", "<<deleted>>", RequirementChange.Created, RequirementKind.Deleted)]),
                Is.EqualTo(new[] { "X_01=X_01 SourceId" }));

        [TestCase("5.1a", "The gizmo is on a red door of the new and dry shed.", "X_01=Y_01 Wording", Description = "more than half of the words")]
        [TestCase("5.1b", "The gizmo is on a red door of the new and dry shed.", "-=Y_01 |X_01=- ")]
        [TestCase("5.1b", "The gizmo is on the green wall of the old and dry cellar.", "X_01=Y_01 Wording", Description = "nearly all of them")]
        [TestCase("5.1a", "The gizmo is a tool that turns in the hands of its owner.", "-=Y_01 |X_01=- ", Description = "less than half of them")]
        [TestCase("5.1a", "A lever has two ends.", "-=Y_01 |X_01=- ")]
        [TestCase(null, "The gizmo is on a red door of the new and dry shed.", "-=Y_01 |X_01=- ")]
        public void With_other_identifiers_the_wording_pairs_and_the_same_number_helps(string? number, string text, string expected) =>
            Assert.That(string.Join('|', Paired([Of("X_01", "5.1a", Long)], [Of("Y_01", number, text)]).Order()), Is.EqualTo(expected));

        [TestCase("5.1a", "The gizmo is blue.", "The gizmo was green.", 1, Description = "exactly half of the words")]
        [TestCase("5.1a", "The gizmo is blue.", "The gizmo was very green.", 2, Description = "four ninths")]
        [TestCase("5.1b", "The gizmo is very blue.", "The gizmo is very green.", 1, Description = "exactly four fifths")]
        [TestCase("5.1b", "The gizmo is blue.", "The gizmo is green.", 2, Description = "three quarters")]
        public void The_wording_pairs_from_half_with_the_same_number_and_from_four_fifths_with_another(string number, string from, string to, int count) =>
            Assert.That(Paired([Of("X_01", "5.1a", from)], [Of("Y_01", number, to)]), Has.Count.EqualTo(count));

        [Test]
        public void An_identifier_marked_created_pairs_from_half_of_the_words() =>
            Assert.That(
                Paired([Of("X_01", "5.1a", "The gizmo is blue.")], [Of("X_01", "7.1a", "The gizmo was green.", RequirementChange.Created)]),
                Is.EqualTo(new[] { "X_01=X_01 SourceId" }));

        [Test]
        public void The_same_number_outweighs_a_small_difference_in_wording() =>
            Assert.That(
                Paired(
                    [Of("X_01", "5.1a", Long)],
                    [Of("Y_01", "5.1a", "The gizmo is on the green wall of the old and dry cellar."), Of("Y_02", "5.2a", Long)]),
                Is.EqualTo(new[] { "X_01=Y_01 Wording", "-=Y_02 " }));

        [Test]
        public void Two_requirements_without_a_number_do_not_have_the_same_one() =>
            Assert.That(
                Paired([Of("X_01", null, Long)], [Of("Y_01", null, "The gizmo is on a red door of the new and dry shed.")]),
                Has.Count.EqualTo(2));

        [Test]
        public void Of_equal_texts_the_one_with_the_same_number_is_chosen() =>
            Assert.That(
                Paired(
                    [Of("X_01", "5.1a", Long), Of("X_02", "5.2a", Long)],
                    [Of("Y_02", "5.2a", Long), Of("Y_01", "5.1a", Long)]),
                Is.EqualTo(new[] { "X_02=Y_02 Wording", "X_01=Y_01 Wording" }));

        [Test]
        public void The_most_alike_are_paired_first() =>
            Assert.That(
                Paired(
                    [Of("X_01", "5.1a", "The gizmo is on the blue wall of the old and wet cellar."), Of("X_02", "5.2a", Long)],
                    [Of("Y_01", "6.1a", Long)]),
                Is.EqualTo(new[] { "X_01=- ", "X_02=Y_01 Wording" }));

        [Test]
        public void What_is_deleted_or_empty_is_not_paired_by_wording() =>
            Assert.That(
                Paired(
                    [Of("X_01", "5.1a", "<<deleted>>", kind: RequirementKind.Deleted), Of("X_02", "5.2a", string.Empty), Of("X_03", "5.3a", Long)],
                    [Of("Y_01", "5.1a", "<<deleted>>"), Of("Y_02", "5.2a", string.Empty), Of("Y_03", "5.3a", Long, kind: RequirementKind.Deleted)]),
                Has.Count.EqualTo(6).And.All.EndsWith(" "));

        [TestCase("5.1a", "A lever has two ends.", 1, Description = "the same number")]
        [TestCase("5.1b", "The gizmo is on the green wall of the old and dry cellar.", 1, Description = "a like wording")]
        [TestCase("5.1b", "A lever has two ends.", 2, Description = "neither")]
        public void In_one_revision_an_identifier_counts_with_the_same_number_or_a_like_wording(string number, string to, int count)
        {
            var older = new[] { Of("X_01", "5.1a", Long) };
            var newer = new[] { Of("X_01", number, to, RequirementChange.Created) };

            Assert.Multiple(() =>
            {
                Assert.That(RequirementPair.Of(older, newer, isOneRevision: true), Has.Count.EqualTo(count));
                Assert.That(
                    RequirementPair.Of(older, [newer[0] with { Change = RequirementChange.Unchanged }], isOneRevision: true),
                    Has.Count.EqualTo(count),
                    "the mark does not matter");
            });
        }

        [Test]
        public void In_one_revision_what_did_not_change_is_paired_before_an_identifier_that_moved_to_a_similar_one()
        {
            var older = new[] { Of("X_01", "5.1a", "The gizmo is blue."), Of("X_02", "5.1b", "The gizmo is green."), Of("X_03", "5.1c", "The gizmo is red.") };
            var newer = new[] { Of("X_00", "5.1a", "The gizmo is blue."), Of("X_01", "5.1b", "The gizmo is green."), Of("X_02", "5.1c", "The gizmo is red.") };

            Assert.Multiple(() =>
            {
                Assert.That(Paired(older, newer, isOneRevision: true), Is.EqualTo(new[] { "X_01=X_00 Wording", "X_02=X_01 Wording", "X_03=X_02 Wording" }));
                Assert.That(Paired(older, newer), Is.EqualTo(new[] { "-=X_00 ", "X_01=X_01 SourceId", "X_02=X_02 SourceId", "X_03=- " }), "a revision can renumber");
            });
        }

        [Test]
        public void In_one_revision_what_did_not_change_is_paired_before_a_placeholder_with_its_identifier() =>
            Assert.That(
                Paired(
                    [Of("X_01", "5.1a", Long)],
                    [Of("X_00", "5.1a", Long), Of("X_01", "5.1b", "<<deleted>>", kind: RequirementKind.Deleted)],
                    isOneRevision: true),
                Is.EqualTo(new[] { "X_01=X_00 Wording", "-=X_01 " }));

        [Test]
        public void Of_what_did_not_change_the_same_identifier_comes_first() =>
            Assert.That(
                Paired([Of("X_01", "5.1a", Long), Of("X_02", "5.1a", Long)], [Of("X_02", "5.1a", Long), Of("X_01", "5.1a", Long)], isOneRevision: true),
                Is.EqualTo(new[] { "X_02=X_02 SourceId", "X_01=X_01 SourceId" }));

        [Test]
        public void Of_two_that_are_the_same_only_one_is_paired_with_the_one_that_is_left() =>
            Assert.That(
                Paired([Of("X_01", "5.1a", Long), Of("X_02", "5.1a", Long)], [Of("Y_01", "5.1a", Long)], isOneRevision: true),
                Is.EqualTo(new[] { "X_01=Y_01 Wording", "X_02=- " }));

        [TestCase("", RequirementKind.Requirement, RequirementKind.Requirement)]
        [TestCase(Long, RequirementKind.Deleted, RequirementKind.Requirement)]
        [TestCase(Long, RequirementKind.Requirement, RequirementKind.Deleted)]
        public void In_one_revision_the_same_number_alone_does_not_pair(string text, RequirementKind from, RequirementKind to) =>
            Assert.That(
                Paired([Of("X_01", "5.1a", text, kind: from)], [Of("Y_01", "5.1a", text, kind: to)], isOneRevision: true),
                Is.EqualTo(new[] { "X_01=- ", "-=Y_01 " }));

        [Test]
        public void In_one_revision_a_placeholder_keeps_its_identifier_whatever_its_number() =>
            Assert.That(
                RequirementPair.Of(
                    [Of("X_01", "5.1a", Long)], [Of("X_01", "5.1b", "<<deleted>>", kind: RequirementKind.Deleted)], isOneRevision: true),
                Has.Count.EqualTo(1));

        [Test]
        public void The_order_is_that_of_the_newer_revision_and_what_is_gone_follows_what_it_followed() =>
            Assert.That(
                Paired(
                    [Of("X_00", "1a", "One."), Of("X_01", "2a", "Two."), Of("X_02", "3a", "Three."), Of("X_03", "4a", "Four."), Of("X_04", "5a", "Five.")],
                    [Of("X_04", "2a", "Five."), Of("X_09", "3a", "Nine."), Of("X_01", "4a", "Two.")]).Select(pair => pair.Split(' ')[0]),
                Is.EqualTo(new[] { "X_00=-", "X_04=X_04", "-=X_09", "X_01=X_01", "X_02=-", "X_03=-" }));

        [Test]
        public void Between_two_revisions_of_two_editions_the_identifiers_of_the_newer_edition_count()
        {
            var older = new[] { Of("X_01", "5.1a", "The gizmo is blue."), Of("X_02", "5.1b", "The gizmo is green."), Of("X_03", "5.1c", "The gizmo is red.") };
            var through = new[] { Of("X_00", "5.1a", "The gizmo is blue."), Of("X_01", "5.1b", "The gizmo is green."), Of("X_03", "5.1c", "The gizmo is red.") };
            var newer = new[] { Of("X_00", "5.1a", "The gizmo is blue."), Of("X_01", "6.1a", "Every chair stands."), Of("X_03", "6.1b", "A hinge has two halves.") };

            Assert.That(
                Paired(older, newer, through: through),
                Is.EqualTo(new[] { "X_01=X_00 Wording", "X_02=X_01 Wording", "X_03=X_03 SourceId" }),
                "another identifier was found by the wording, whatever the newer revision says");
        }

        [Test]
        public void An_identifier_that_another_requirement_has_in_the_newer_edition_does_not_count()
        {
            var other = Of("X_01", "5.1b", "Every chair stands.");

            Assert.That(Paired([Of("X_01", "5.1a", Long)], [other], through: [other]), Is.EqualTo(new[] { "X_01=- ", "-=X_01 " }));
        }

        [Test]
        public void A_requirement_that_the_newer_edition_lacks_in_the_older_revision_keeps_its_identifier() =>
            Assert.That(
                Paired([Of("X_01", "5.1a", Long)], [Of("X_01", "6.1a", "Every chair stands.")], through: [Of("X_02", "5.1b", "A hinge has two halves.")]),
                Is.EqualTo(new[] { "X_01=X_01 SourceId" }));

        [Test]
        public void A_note_counts_the_same_within_the_text_and_beside_it()
        {
            var within = Of("X_01", "5.1a", "The gizmo is blue. NOTE  A dark one.");
            var beside = Of("X_01", "5.1a", "The gizmo is blue.") with { Notes = ["NOTE A dark one."] };

            Assert.That(RequirementPair.Whole(within), Is.EqualTo(RequirementPair.Whole(beside)));
        }

        private static List<string> Paired(
            IReadOnlyList<RequirementRecord> from,
            IReadOnlyList<RequirementRecord> to,
            bool isOneRevision = false,
            IReadOnlyList<RequirementRecord>? through = null) =>
            [.. RequirementPair.Of(from, to, isOneRevision, through).Select(pair => $"{pair.From?.SourceId ?? "-"}={pair.To?.SourceId ?? "-"} {pair.PairedBy}")];

        private static RequirementRecord Of(
            string id, string? number, string text, RequirementChange? change = null, RequirementKind kind = RequirementKind.Requirement) =>
            SyntheticRecord.Of(id, text, kind: kind) with { Number = number, Change = change };
    }
}
