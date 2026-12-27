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
