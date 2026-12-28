// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Collections.Generic;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Search;

    /// <summary>
    /// Tests how <see cref="SearchIndexDocument"/> ranks with titles. A requirement is given as its clause and its text.
    /// </summary>
    [TestFixture]
    public class SearchIndexDocumentTests
    {
        [Test]
        public void A_title_lifts_a_requirement_above_an_equal_one() =>
            Assert.That(
                Ranked("gizmo", [new ClauseTitle("2", "Gizmos")], ("1", "The gizmo is blue."), ("2", "The gizmo is blue.")),
                Is.EqualTo(new[] { "X_2", "X_1" }));

        [Test]
        public void The_text_of_a_requirement_counts_for_more_than_a_title() =>
            Assert.That(
                Ranked("gizmo", [new ClauseTitle("1", "Gizmos")], ("1", "The wibble is blue."), ("2", "The gizmo is blue."), ("3", "The lever is blue.")),
                Is.EqualTo(new[] { "X_2", "X_1" }));

        [Test]
        public void Clauses_without_a_title_do_not_make_a_title_count_for_less()
        {
            // The title has both words. The other requirement has one of them, and many clauses have no title at all.
            var others = Enumerable.Range(3, 200).Select(number => ($"{number}", "The lever is long."));

            Assert.That(
                Ranked(
                    "frobnicator plan",
                    [new ClauseTitle("1", "Frobnicator plan for the workshop")],
                    [("1", "The purpose is described."), ("2", "The plan is blue, and it is as long as a lever or a handle."), .. others]),
                Is.EqualTo(new[] { "X_1", "X_2" }));
        }

        [Test]
        public void A_standard_with_one_requirement_is_not_behind_one_that_only_has_more() =>
            Assert.That(
                RankedStandards("gizmo", ["The gizmo is blue."], [.. Enumerable.Repeat("The gizmo is on the blue wall of the old and dry cellar.", 8)]),
                Is.EqualTo(new[] { "ECSS-X-ST-10C", "ECSS-X-ST-11C" }));

        [Test]
        public void A_standard_that_mentions_a_topic_once_is_behind_one_that_often_writes_about_it() =>
            Assert.That(
                RankedStandards(
                    "gizmo",
                    ["The gizmo is blue.", .. Enumerable.Repeat("The lever is long.", 30)],
                    [.. Enumerable.Repeat("The gizmo is on the blue wall of the old and dry cellar.", 8)]),
                Is.EqualTo(new[] { "ECSS-X-ST-11C", "ECSS-X-ST-10C" }));

        [Test]
        public void What_else_a_standard_deals_with_does_not_count_against_it() =>
            Assert.That(
                RankedStandards(
                    "gizmo",
                    [.. Enumerable.Repeat("The gizmo is on the blue wall of the old and dry cellar.", 3)],
                    [.. Enumerable.Repeat("The gizmo is blue.", 12), .. Enumerable.Repeat("The lever is long.", 100)]),
                Is.EqualTo(new[] { "ECSS-X-ST-11C", "ECSS-X-ST-10C" }));

        [Test]
        public void A_small_standard_that_mentions_a_topic_once_is_behind_one_that_often_writes_about_it() =>
            Assert.That(
                RankedStandards(
                    "gizmo",
                    ["The gizmo is blue.", .. Enumerable.Repeat("The lever is long.", 7)],
                    [.. Enumerable.Repeat("The gizmo is on the blue wall of the old and dry cellar.", 8)]),
                Is.EqualTo(new[] { "ECSS-X-ST-11C", "ECSS-X-ST-10C" }));

        [Test]
        public void The_ten_best_requirements_of_a_standard_are_given_and_all_words_it_has()
        {
            // The lever is common elsewhere, so the one requirement that names it is not among the ten.
            var found = RankStandards(
                "lever gizmo door",
                [.. Enumerable.Repeat("The gizmo of the gizmo.", 12), "The lever is on the blue wall of the old and dry cellar."],
                [.. Enumerable.Repeat("The lever is long.", 40)]).Single(each => each.Standard.Designation == "ECSS-X-ST-10C");

            Assert.Multiple(() =>
            {
                Assert.That(found.Best.Select(document => document.Id), Is.EqualTo(Enumerable.Range(0, 10).Select(number => $"X_0_{number}")));
                Assert.That(found.Matched, Is.EqualTo(new[] { "lever", "gizmo" }), "in the order of the question");
            });
        }

        private static IReadOnlyList<string> RankedStandards(string question, params string[][] standards) =>
            [.. RankStandards(question, standards).Select(found => found.Standard.Designation)];

        private static IReadOnlyList<(IndexedStandard Standard, IReadOnlyList<IndexedDocument> Best, IReadOnlyList<string> Matched)> RankStandards(
            string question, params string[][] standards)
        {
            // Every requirement has a clause of its own, so that no clause counts for another requirement.
            var documents = standards.Select((texts, index) => new RequirementsDocument
            {
                SchemaVersion = RequirementsDocument.CurrentSchemaVersion,
                Edition = "ecss-2026-02-03",
                Designation = $"ECSS-X-ST-1{index}C",
                Clauses = [],
                Requirements = [.. texts.Select((text, number) => SyntheticRecord.Of($"X_{index}_{number}", text, $"{number + 1}"))],
            });
            var index = SearchIndexDocument.Build(
                "ecss-2026-02-03", documents.Select(document => ((string?)null, document, (TablesDocument?)null, (DefinitionsDocument?)null)));

            return index.RankStandards(new SearchQuestion(question, index.Abbreviations), _ => true);
        }

        private static IReadOnlyList<string> Ranked(string question, IReadOnlyList<ClauseTitle> titles, params (string Clause, string Text)[] requirements)
        {
            var document = new RequirementsDocument
            {
                SchemaVersion = RequirementsDocument.CurrentSchemaVersion,
                Edition = "ecss-2026-02-03",
                Designation = "ECSS-X-ST-10C",
                Clauses = titles,
                Requirements = [.. requirements.Select(each => SyntheticRecord.Of($"X_{each.Clause}", each.Text, each.Clause))],
            };
            var weights = Tokenizer.Terms(question).ToDictionary(term => term.Value, _ => 1.0);

            return [.. SearchIndexDocument.Build("ecss-2026-02-03", [(null, document, null, null)]).Rank(weights, (_, _) => true).Select(found => found.Document.Id)];
        }
    }
}
