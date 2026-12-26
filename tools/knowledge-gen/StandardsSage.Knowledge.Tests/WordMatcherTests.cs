// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Collections.Generic;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    [TestFixture]
    public class WordMatcherTests
    {
        [Test]
        public void A_printed_identifier_decides_also_when_the_text_differs()
        {
            var found = Match(
                [Requirement("X_01", "The gizmo is blue."), Requirement("X_02", "The wibble is red.")],
                Id("X_02"),
                Required("Something else."),
                Id("X_01"),
                Required("The gizmo is blue."));

            Assert.That(found, Is.EqualTo(new[] { ("X_01", 3, WordMatchKind.Identifier), ("X_02", 1, WordMatchKind.Identifier) }));
        }

        [Test]
        public void An_identifier_with_the_text_of_another_requirement_is_not_believed()
        {
            var found = Match(
                [Requirement("X_01", "The gizmo is blue."), Requirement("X_02", "Every wibble has a long handle.")],
                Id("X_02"),
                Required("The gizmo is blue."),
                Id("X_01"),
                Required("Every wibble has a long handle."));

            Assert.That(found, Is.EqualTo(new[] { ("X_01", 1, WordMatchKind.Text), ("X_02", 3, WordMatchKind.Text) }));
        }

        [Test]
        public void An_identifier_with_a_text_that_no_requirement_has_is_believed()
        {
            var found = Match([Requirement("X_01", "The gizmo is blue.")], Id("X_01"), Required("Something that was written again."));

            Assert.That(found, Is.EqualTo(new[] { ("X_01", 1, WordMatchKind.Identifier) }));
        }

        [Test]
        public void Without_identifiers_the_text_and_the_order_decide()
        {
            var found = Match(
                [Requirement("X_01", "The gizmo is blue."), Requirement("X_02", "The wibble is red."), Requirement("X_03", "The gizmo is blue.")],
                Required("Not of this edition at all."),
                Required("THE GIZMO  is blue"),
                Required("The wibble is red."),
                Required("The gizmo is blue."));

            Assert.That(found, Is.EqualTo(new[] { ("X_01", 1, WordMatchKind.Text), ("X_02", 2, WordMatchKind.Text), ("X_03", 3, WordMatchKind.Text) }));
        }

        [Test]
        public void Only_the_first_line_is_compared_and_one_can_go_on_where_a_long_one_ends()
        {
            const string Start = "The frobnicator is painted in the colour of the gizmo that is next to it";

            var found = Match(
                [Requirement("X_01", "The gizmo has:\n1. a wibble\n2. a frobnicator"), Requirement("X_02", $"{Start}, and it is dry.")],
                Required("The gizmo has:"),
                Required(Start));

            Assert.That(found.Select(match => match.Kind), Is.EqualTo(new[] { WordMatchKind.Text, WordMatchKind.Text }));
        }

        [Test]
        public void A_text_that_is_much_the_same_is_found_between_its_neighbours()
        {
            var found = Match(
                [
                    Requirement("X_01", "The gizmo is blue."),
                    Requirement("X_02", "The wibble is cleaned with water every week."),
                    Requirement("X_03", "A frobnicator is heavy."),
                ],
                Required("The gizmo is blue."),
                Required("The wibble is cleaned with soap every week."),
                Required("Nothing that looks like it."));

            Assert.That(found, Is.EqualTo(new[] { ("X_01", 0, WordMatchKind.Text), ("X_02", 1, WordMatchKind.SimilarText) }));
        }

        [Test]
        public void A_requirement_with_the_style_of_other_text_is_found_when_it_is_the_same_and_not_in_a_table()
        {
            var found = Match(
                [Requirement("X_01", "The gizmo is blue."), Requirement("X_02", "The wibble is red.")],
                new WordParagraph("paragraph", "The gizmo is blue.", false),
                new WordParagraph("paragraph", "The wibble is red.", true));

            Assert.That(found, Is.EqualTo(new[] { ("X_01", 0, WordMatchKind.Text) }));
        }

        [Test]
        public void A_printed_identifier_stays_decisive_when_the_file_has_another_order()
        {
            var found = Match(
                [Requirement("X_01", "The gizmo is blue."), Requirement("X_02", "The wibble is red."), Requirement("X_03", "A frobnicator is heavy.")],
                Id("X_02"),
                Required("The wibble is red."),
                Id("X_01"),
                Required("The gizmo is blue."),
                Required("The wibble is red."),
                Required("A frobnicator is heavy."));

            Assert.That(found, Is.EqualTo(new[]
            {
                ("X_01", 3, WordMatchKind.Identifier), ("X_02", 1, WordMatchKind.Identifier), ("X_03", 5, WordMatchKind.Text),
            }));
        }

        [Test]
        public void A_paragraph_is_of_one_requirement_only()
        {
            var found = Match(
                [
                    Requirement("X_01", "The gizmo is blue."),
                    Requirement("X_02", "The wibble is cleaned with water every week."),
                    Requirement("X_03", "A frobnicator is heavy."),
                    Requirement("X_04", "The wibble is cleaned with soap every week."),
                ],
                Id("X_01"),
                Required("The gizmo is blue."),
                Id("X_04"),
                Required("The wibble is cleaned with soap every week."),
                Id("X_03"),
                Required("A frobnicator is heavy."));

            Assert.That(found.Select(match => (match.SourceId, match.Place)), Is.EqualTo(new[] { ("X_01", 1), ("X_03", 5), ("X_04", 3) }));
        }

        [Test]
        public void One_requirement_in_another_place_does_not_hide_the_others()
        {
            var found = Match(
                [Requirement("X_01", "The gizmo is blue."), Requirement("X_02", "The wibble is red."), Requirement("X_03", "A frobnicator is heavy.")],
                Required("The wibble is red."),
                Required("A frobnicator is heavy."),
                Id("X_01"),
                Required("The gizmo is blue."));

            Assert.That(found.Select(match => (match.SourceId, match.Place)), Is.EqualTo(new[] { ("X_01", 3), ("X_02", 0), ("X_03", 1) }));
        }

        [Test]
        public void Of_two_requirements_with_the_same_text_the_order_decides_which_is_there()
        {
            var found = Match(
                [Requirement("X_01", "The gizmo is blue."), Requirement("X_02", "The wibble is red."), Requirement("X_03", "The gizmo is blue.")],
                Required("The wibble is red."),
                Required("The gizmo is blue."));

            Assert.That(found.Select(match => (match.SourceId, match.Place)), Is.EqualTo(new[] { ("X_02", 0), ("X_03", 1) }));
        }

        [TestCase("gizmo wibble one two", "gizmo wibble three four", false, TestName = "Half of the words is not enough to be alike")]
        [TestCase("gizmo wibble frobnicator one two", "gizmo wibble frobnicator three four", true, TestName = "Three of five words is enough to be alike")]
        public void Texts_are_alike_from_six_words_in_ten(string required, string printed, bool expected)
        {
            Assert.That(
                Match([Requirement("X_01", required)], Required(printed)).Select(match => match.Kind),
                Is.EqualTo(expected ? new[] { WordMatchKind.SimilarText } : []));
        }

        [Test]
        public void A_short_text_is_not_the_start_of_a_requirement()
        {
            Assert.That(Match([Requirement("X_01", "The gizmo is blue.")], new WordParagraph("paragraph", "The gizmo", false)), Is.Empty);
        }

        [Test]
        public void Nothing_is_found_in_nothing()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Match([Requirement("X_01", string.Empty)], Required("\u2026")), Is.Empty, "two texts without a word are not the same");
                Assert.That(Match([Requirement("X_01", "The gizmo is blue.")]), Is.Empty);
                Assert.That(Match([], Required("The gizmo is blue.")), Is.Empty);
            });
        }

        private static WordParagraph Id(string id) => new(WordMatcher.IdentifierStyle, id, false);

        private static WordParagraph Required(string text) => new(WordMatcher.RequirementStyle, text, false);

        private static List<(string SourceId, int Place, WordMatchKind Kind)> Match(
            IReadOnlyList<RequirementRecord> requirements, params WordParagraph[] paragraphs) =>
            [.. WordMatcher.Match(requirements, paragraphs).Select(match => (match.Requirement.SourceId, match.Paragraph, match.Kind))];

        private static RequirementRecord Requirement(string id, string text) => SyntheticRecord.Of(id, text);
    }
}
