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
            var number = 0;

            foreach (var document in documents)
            {
                var indexed = new List<IndexedDocument>();

                foreach (var record in document.Requirements.Where(record => record.Kind != RequirementKind.Deleted))
                {
                    var terms = record.Notes.Prepend(record.Text).SelectMany(Tokenizer.Terms).Select(term => term.Value).ToList();

                    if (terms.Count == 0)
                    {
                        continue;
                    }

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

                    indexed.Add(new IndexedDocument(record.SourceId, record.Kind, terms.Count));
                    number++;
                }

                standards.Add(new IndexedStandard(document.Designation, indexed));
            }

            return new SearchIndexDocument
            {
                Edition = edition,
                Standards = standards,
                Terms = new SortedDictionary<string, int[]>(
                    postings.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray()), StringComparer.Ordinal),
            };
        }

        /// <summary>
        /// Ranks the requirements that hold any of the terms with BM25: a rare term counts for more than a common
        /// one, a repeated one for a little more, and one in a long text for less.
        /// </summary>
        /// <param name="terms">The terms, each once.</param>
        /// <param name="isSearched">Whether a requirement is searched.</param>
        /// <returns>The requirements with their standard, best first, and in the order of the standards when equal.</returns>
        public IReadOnlyList<(IndexedStandard Standard, IndexedDocument Document)> Rank(
            IEnumerable<string> terms, Func<IndexedStandard, IndexedDocument, bool> isSearched)
        {
            // The usual values: how soon repetition stops counting, and how much the length matters.
            const double Saturation = 1.2;
            const double LengthWeight = 0.75;

            var all = this.Standards.SelectMany(standard => standard.Documents.Select(document => (Standard: standard, Document: document))).ToArray();
            var average = all.Length == 0 ? 1 : all.Average(entry => entry.Document.Length);
            var scores = new Dictionary<int, double>();

            foreach (var posting in terms.Select(term => this.Terms.GetValueOrDefault(term)).OfType<int[]>())
            {
                var holding = posting.Length / 2;
                var rarity = Math.Log(1 + ((all.Length - holding + 0.5) / (holding + 0.5)));
                var number = 0;

                for (var index = 0; index < posting.Length; index += 2)
                {
                    number += posting[index];

                    var (standard, document) = all[number];

                    if (isSearched(standard, document))
                    {
                        var count = posting[index + 1];
                        var length = 1 - LengthWeight + (LengthWeight * document.Length / average);

                        scores[number] = scores.GetValueOrDefault(number)
                            + (rarity * count * (Saturation + 1) / (count + (Saturation * length)));
                    }
                }
            }

            return [.. scores.OrderByDescending(score => score.Value).ThenBy(score => score.Key).Select(score => all[score.Key])];
        }
    }
}
