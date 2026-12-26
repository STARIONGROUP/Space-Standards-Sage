// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Collections.Generic;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="WordTitles"/>. A line of a document is a heading (<c># Title</c>, with a <c>#</c> for each level),
    /// a heading of an annex (<c>@ Title</c>), or the clause of a requirement.
    /// </summary>
    [TestFixture]
    public class WordTitlesTests
    {
        [Test]
        public void The_headings_are_counted_as_word_does() => Assert.That(
            Titles("# Scope", "# Gizmos", "## Colours", "2.1", "## Sizes", "### Of a wibble", "2.2.1", "@ Plan", "@@ Contents", "@@@ Purpose", "A.1.1", "@ Report", "B"),
            Is.EqualTo(new[] { "2 Gizmos", "2.1 Colours", "2.2 Sizes", "2.2.1 Of a wibble", "A Plan", "A.1 Contents", "A.1.1 Purpose", "B Report" }),
            "a clause without requirements is not listed");

        [Test]
        public void A_heading_without_text_counts_and_has_no_title() =>
            Assert.That(Titles("# Scope", "#", "## Colours", "2.1", "# Sizes", "3"), Is.EqualTo(new[] { "2.1 Colours", "3 Sizes" }));

        [Test]
        public void The_requirements_correct_a_number_and_what_is_uncertain_has_no_title()
        {
            // The document of the EARM has a clause 2 that is missing here, somewhere before the clause that is 4 there.
            Assert.That(
                Titles("# Scope", "1", "# Gizmos", "# Colours", "4", "# Sizes", "5", "2", "3"),
                Is.EqualTo(new[] { "1 Scope", "4 Colours", "5 Sizes" }));
        }

        [Test]
        public void A_corrected_number_corrects_the_headings_above_it() =>
            Assert.That(
                Titles("# Gizmos", "## Colours", "### Blue", "5.4.1", "### Red", "5.4.2", "## Sizes", "5.5"),
                Is.EqualTo(new[] { "5 Gizmos", "5.4 Colours", "5.4.1 Blue", "5.4.2 Red", "5.5 Sizes" }));

        [TestCase("# Scope|1|## Sizes|2.1", "1 Scope|2.1 Sizes")]
        [TestCase("# Scope|1|# Gizmos|2|## A|2.1|## C|3.1|## D|3.2|# E|4", "1 Scope|2 Gizmos|2.1 A|3.1 C|3.2 D|4 E")]
        [TestCase("@ Plan|@@ Contents|A.1|@@ Contents|B.1|@@ Remarks|B.2|@ Report|@@ Contents|C.1", "A Plan|A.1 Contents|B.1 Contents|B.2 Remarks|C Report|C.1 Contents")]
        public void A_missing_main_heading_does_not_give_its_number_to_the_one_before_it(string lines, string titles) =>
            Assert.That(Titles(lines.Split('|')), Is.EqualTo(titles.Split('|')));

        [Test]
        public void A_missing_heading_does_not_give_its_number_to_the_one_before_it_when_it_has_more_requirements() =>
            Assert.That(
                Titles("# Scope", "1", "# Gizmos", "## Colours", "2.1", "2.2", "2.2", "## Sizes", "2.3", "## Weights", "2.4"),
                Is.EqualTo(new[] { "1 Scope", "2 Gizmos", "2.1 Colours", "2.3 Sizes", "2.4 Weights" }));

        [Test]
        public void A_requirement_deeper_than_its_heading_changes_no_number() => Assert.Multiple(() =>
        {
            Assert.That(Titles("# Scope", "1", "# Gizmos", "2.1", "## Sizes", "2.2"), Is.EqualTo(new[] { "1 Scope", "2 Gizmos", "2.2 Sizes" }));
            Assert.That(
                Titles("# Scope", "1", "# Gizmos", "# Colours", "3.1.1", "# Sizes", "4", "2"),
                Is.EqualTo(new[] { "1 Scope", "2 Gizmos", "3 Colours", "4 Sizes" }),
                "a heading without requirements in between keeps its number");
        });

        [Test]
        public void One_requirement_in_another_place_changes_nothing() =>
            Assert.That(
                Titles("# Scope", "1", "# Gizmos", "7", "# Colours", "3", "# Sizes", "4", "2"),
                Is.EqualTo(new[] { "1 Scope", "2 Gizmos", "3 Colours", "4 Sizes" }));

        [Test]
        public void The_clause_of_most_requirements_decides() =>
            Assert.That(Titles("# Scope", "1", "# Gizmos", "5", "3", "3", "# Colours", "4", "# Sizes", "5"), Does.Contain("3 Gizmos").And.Contain("4 Colours"));

        [Test]
        public void What_is_left_of_a_deleted_requirement_decides_nothing()
        {
            var requirements = new[] { SyntheticRecord.Of("X_01", "<<deleted>>", "9", RequirementKind.Deleted), SyntheticRecord.Of("X_02", "The gizmo.", "1") };
            var paragraphs = new[] { new WordParagraph("heading1", "Gizmos", false), new WordParagraph("requirelevel1", "<<deleted>>", false) };

            Assert.That(
                WordTitles.OfClauses(requirements, paragraphs, [new WordMatch(requirements[0], 1, WordMatchKind.Text)]),
                Is.EqualTo(new[] { new ClauseTitle("1", "Gizmos") }));
        }

        [Test]
        public void A_heading_below_a_clause_of_the_earm_is_a_part_of_it() =>
            Assert.That(
                Titles("@ Plan", "@@ Contents", "@@@ Purpose", "A.1", "@@@ Wibbles", "A.1", "@@ Remarks", "A.2"),
                Is.EqualTo(new[] { "A Plan", "A.1 Contents", "A.2 Remarks" }));

        [TestCase("(normative)\nPlan for gizmos", "Plan for gizmos")]
        [TestCase("(Informative) Plan", "Plan")]
        [TestCase("Plan\n\tfor  gizmos", "Plan for gizmos")]
        [TestCase("Plan (normative)", "Plan (normative)")]
        [TestCase("<<deleted>>", null)]
        [TestCase("(normative)", null)]
        public void A_title_is_one_line_without_what_the_annex_is(string text, string? title) =>
            Assert.That(Titles($"@ {text}", "A"), Is.EqualTo(title is null ? [] : new[] { $"A {title}" }));

        [Test]
        public void The_title_of_the_standard_has_a_style_of_its_own() => Assert.Multiple(() =>
        {
            Assert.That(
                WordTitles.OfStandard([new WordParagraph("documenttitle", "Wibbles", false), new WordParagraph("subtitle", "Care of\ngizmos", false)]),
                Is.EqualTo("Care of gizmos"));
            Assert.That(WordTitles.OfStandard([new WordParagraph("heading1", "Scope", false)]), Is.Null);
        });

        private static IReadOnlyList<string> Titles(params string[] lines)
        {
            var requirements = new List<RequirementRecord>();
            var paragraphs = new List<WordParagraph>();
            var matches = new List<WordMatch>();

            foreach (var line in lines)
            {
                if (line[0] is '#' or '@')
                {
                    var level = line.TakeWhile(character => character == line[0]).Count();
                    paragraphs.Add(new WordParagraph($"{(line[0] == '#' ? "heading" : "annex")}{level}", line[level..], false));

                    continue;
                }

                requirements.Add(SyntheticRecord.Of($"X_{requirements.Count}", "The gizmo.", line));
                matches.Add(new WordMatch(requirements[^1], paragraphs.Count, WordMatchKind.Text));
                paragraphs.Add(new WordParagraph("requirelevel1", "The gizmo.", false));
            }

            return [.. WordTitles.OfClauses(requirements, paragraphs, matches).Select(clause => $"{clause.Number} {clause.Title}")];
        }
    }
}
