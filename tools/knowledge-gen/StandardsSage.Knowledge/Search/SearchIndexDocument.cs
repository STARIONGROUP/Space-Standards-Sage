// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Search
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// The content of a <c>search-index.json</c>: for each term the requirements that hold it.
    /// </summary>
    /// <remarks>
    /// The requirements are counted through all standards, from 0. Deleted ones are left out, and so are those
    /// without any text.
    /// </remarks>
    internal sealed record SearchIndexDocument
    {
        /// <summary>The version of the document's shape, and of how a text is split into terms.</summary>
        public const string CurrentSchemaVersion = "1.0.0";

        /// <summary>Gets the version of the document's shape.</summary>
        public string SchemaVersion { get; init; } = CurrentSchemaVersion;

        /// <summary>Gets the edition.</summary>
        public required string Edition { get; init; }

        /// <summary>Gets the standards, in the order of <c>standards.json</c>.</summary>
        public required IReadOnlyList<IndexedStandard> Standards { get; init; }

        /// <summary>
        /// Gets the abbreviations the texts explain, each with its long forms as terms, the most frequent first.
        /// </summary>
        public required IReadOnlyDictionary<string, IReadOnlyList<string>> Abbreviations { get; init; }

        /// <summary>
        /// Gets the terms. Each has pairs of numbers: how far the next requirement is after the one before it,
        /// and how often the term is in it.
        /// </summary>
        public required IReadOnlyDictionary<string, int[]> Terms { get; init; }

        /// <summary>Makes the index of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="documents">The requirements of each standard.</param>
        /// <returns>The index.</returns>
        public static SearchIndexDocument Build(string edition, IEnumerable<RequirementsDocument> documents)
        {
            ArgumentNullException.ThrowIfNull(documents);

            var standards = new List<IndexedStandard>();
            var postings = new SortedDictionary<string, List<int>>(StringComparer.Ordinal);
            var last = new Dictionary<string, int>(StringComparer.Ordinal);
            var abbreviations = new Abbreviations();
            var number = 0;
            var clauses = 0;

            foreach (var document in documents)
            {
                var indexed = new List<IndexedDocument>();
                var clauseNumbers = new Dictionary<string, int>(StringComparer.Ordinal);

                foreach (var record in document.Requirements.Where(record => record.Kind != RequirementKind.Deleted))
                {
                    var texts = record.Notes.Prepend(record.Text).ToList();
                    var terms = texts.SelectMany(Tokenizer.Terms).Select(term => term.Value).ToList();

                    if (terms.Count == 0)
                    {
                        continue;
                    }

                    texts.ForEach(abbreviations.Add);

                    // Its own standard is a term of a requirement, so naming one in a question brings up its
                    // requirements, beside those that refer to it.
                    foreach (var (term, count) in terms.Append(record.Standard.ToLowerInvariant()).CountBy(term => term))
                    {
                        if (!postings.TryGetValue(term, out var posting))
                        {
                            postings[term] = posting = [];
                        }

                        posting.Add(number - last.GetValueOrDefault(term));
                        posting.Add(count);
                        last[term] = number;
                    }

                    // A requirement without a clause is on its own.
                    var clause = record.Clause ?? $"without clause: {record.SourceId}";

                    if (!clauseNumbers.TryGetValue(clause, out var clauseNumber))
                    {
                        clauseNumbers[clause] = clauseNumber = clauses++;
                    }

                    indexed.Add(new IndexedDocument(record.SourceId, record.Kind, terms.Count, clauseNumber));
                    number++;
                }

                standards.Add(new IndexedStandard(document.Designation, indexed));
            }

            return new SearchIndexDocument
            {
                Edition = edition,
                Standards = standards,
                Abbreviations = abbreviations.ToDictionary(),
                Terms = new SortedDictionary<string, int[]>(
                    postings.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray()), StringComparer.Ordinal),
            };
        }

        /// <summary>
        /// Ranks the requirements that hold any of the terms with BM25: a rare term counts for more than a common
        /// one, a repeated one for a little more, and one in a long text for less. The clause a requirement is in
        /// is ranked in the same way, and counts for a part: a requirement often leaves out what its clause is
        /// about.
        /// </summary>
        /// <param name="weights">The terms, and how much each counts.</param>
        /// <param name="isSearched">Whether a requirement is searched.</param>
        /// <returns>The requirements with their standard, best first, and in the order of the standards when equal.</returns>
        public IReadOnlyList<(IndexedStandard Standard, IndexedDocument Document)> Rank(
            IReadOnlyDictionary<string, double> weights, Func<IndexedStandard, IndexedDocument, bool> isSearched)
        {
            // How much the clause counts beside the requirement itself.
            const double ClauseWeight = 0.3;

            var all = this.Standards.SelectMany(standard => standard.Documents.Select(document => (Standard: standard, Document: document))).ToArray();
            var clauseLengths = new int[all.Length == 0 ? 0 : all.Max(entry => entry.Document.Clause) + 1];

            foreach (var (_, document) in all)
            {
                clauseLengths[document.Clause] += document.Length;
            }

            var scores = new Dictionary<int, double>();
            var clauseScores = new Dictionary<int, double>();
            var lengths = Array.ConvertAll(all, entry => entry.Document.Length);

            foreach (var (term, weight) in weights)
            {
                if (!this.Terms.TryGetValue(term, out var posting))
                {
                    continue;
                }

                var counts = CountsOf(posting);
                var clauseCounts = new Dictionary<int, int>();

                foreach (var (number, count) in counts)
                {
                    var clause = all[number].Document.Clause;
                    clauseCounts[clause] = clauseCounts.GetValueOrDefault(clause) + count;
                }

                Add(scores, counts, lengths, weight);
                Add(clauseScores, clauseCounts, clauseLengths, weight);
            }

            return
            [
                .. scores
                    .Where(score => isSearched(all[score.Key].Standard, all[score.Key].Document))
                    .Select(score => (Number: score.Key, Score: score.Value + (ClauseWeight * clauseScores[all[score.Key].Document.Clause])))
                    .OrderByDescending(found => found.Score)
                    .ThenBy(found => found.Number)
                    .Select(found => all[found.Number]),
            ];
        }

        /// <summary>Reads the pairs of a term.</summary>
        /// <param name="posting">The pairs, as they are stored.</param>
        /// <returns>How often the term is in each requirement that holds it.</returns>
        private static Dictionary<int, int> CountsOf(int[] posting)
        {
            var counts = new Dictionary<int, int>(posting.Length / 2);
            var number = 0;

            for (var index = 0; index < posting.Length; index += 2)
            {
                number += posting[index];
                counts[number] = posting[index + 1];
            }

            return counts;
        }

        /// <summary>Adds what one term counts for to the scores of the texts that hold it.</summary>
        /// <param name="scores">The scores.</param>
        /// <param name="counts">How often the term is in each text that holds it.</param>
        /// <param name="lengths">How many terms each text has.</param>
        /// <param name="weight">How much the term counts.</param>
        private static void Add(Dictionary<int, double> scores, Dictionary<int, int> counts, int[] lengths, double weight)
        {
            // The usual values: how soon repetition stops counting, and how much the length matters.
            const double Saturation = 1.2;
            const double LengthWeight = 0.75;

            var average = lengths.Average();
            var rarity = Math.Log(1 + ((lengths.Length - counts.Count + 0.5) / (counts.Count + 0.5)));

            foreach (var (number, count) in counts)
            {
                var length = 1 - LengthWeight + (LengthWeight * lengths[number] / average);

                scores[number] = scores.GetValueOrDefault(number)
                    + (weight * rarity * count * (Saturation + 1) / (count + (Saturation * length)));
            }
        }
    }
}
