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

        /// <summary>From how many terms on a part of a table ends.</summary>
        private const int PartLength = 150;

        /// <summary>How often the terms of a caption count, or of a term that is defined. It says what the rest is about.</summary>
        private const int NameWeight = 3;

        /// <summary>
        /// How many of its best requirements say how much a standard writes about a topic. With fewer, one that mentions it once
        /// comes before the one that is about it; with more, a standard with many requirements has the advantage.
        /// </summary>
        private const int BestOfStandard = 10;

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

        /// <summary>
        /// Gets the terms of the titles, in the same pairs, but of clauses. The titles of a clause are its own, those of
        /// the clauses above it, and that of the standard.
        /// </summary>
        public required IReadOnlyDictionary<string, int[]> TitleTerms { get; init; }

        /// <summary>Gets how many terms the titles of each clause have, by the number of the clause.</summary>
        public required IReadOnlyList<int> TitleLengths { get; init; }

        /// <summary>
        /// Gets the terms of the tables and figures, in the same pairs, but of parts of tables. They are apart, so they do not
        /// change which requirements a search finds.
        /// </summary>
        public required IReadOnlyDictionary<string, int[]> TableTerms { get; init; }

        /// <summary>Gets the terms of the definitions, in the same pairs, and apart for the same reason.</summary>
        public required IReadOnlyDictionary<string, int[]> DefinitionTerms { get; init; }

        /// <summary>Makes the index of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="documents">
        /// The title of each standard, if it has one, its requirements, and its tables and definitions, if a Word file of it was
        /// read.
        /// </param>
        /// <returns>The index.</returns>
        public static SearchIndexDocument Build(
            string edition, IEnumerable<(string? Title, RequirementsDocument Requirements, TablesDocument? Tables, DefinitionsDocument? Definitions)> documents)
        {
            ArgumentNullException.ThrowIfNull(documents);

            var standards = new List<IndexedStandard>();
            var postings = new Postings();
            var titlePostings = new Postings();
            var titleLengths = new List<int>();
            var tablePostings = new Postings();
            var parts = 0;
            var definitionPostings = new Postings();
            var defined = 0;
            var abbreviations = new Abbreviations();
            var number = 0;

            foreach (var (title, document, tables, definitions) in documents)
            {
                var titles = document.Clauses.ToDictionary(clause => clause.Number, clause => clause.Title, StringComparer.Ordinal);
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
                    postings.Add(number, terms.Append(record.Standard.ToLowerInvariant()));

                    // A requirement without a clause is on its own.
                    var clause = record.Clause ?? $"without clause: {record.SourceId}";

                    if (!clauseNumbers.TryGetValue(clause, out var clauseNumber))
                    {
                        clauseNumbers[clause] = clauseNumber = titleLengths.Count;

                        var titleTerms = TitlesOf(title, titles, record.Clause).SelectMany(Tokenizer.Terms).Select(term => term.Value).ToList();
                        titlePostings.Add(clauseNumber, titleTerms);
                        titleLengths.Add(titleTerms.Count);
                    }

                    indexed.Add(new IndexedDocument(record.SourceId, record.Kind, terms.Count, clauseNumber));
                    number++;
                }

                List<IndexedTablePart>? indexedTables = tables is null ? null : [];

                foreach (var table in tables?.Tables ?? [])
                {
                    foreach (var terms in PartsOf(table, TitlesOf(title, titles, table.Clause)))
                    {
                        tablePostings.Add(parts++, terms);
                        indexedTables!.Add(new IndexedTablePart(table.Position, terms.Count));
                    }
                }

                List<int>? definitionLengths = definitions is null ? null : [];

                foreach (var definition in definitions?.Definitions ?? [])
                {
                    var terms = TermsOf(definition);
                    definitionPostings.Add(defined++, terms);
                    definitionLengths!.Add(terms.Count);
                }

                standards.Add(new IndexedStandard(document.Designation, indexed, indexedTables, definitionLengths));
            }

            return new SearchIndexDocument
            {
                Edition = edition,
                Standards = standards,
                Abbreviations = abbreviations.ToDictionary(),
                Terms = postings.ToDictionary(),
                TitleTerms = titlePostings.ToDictionary(),
                TitleLengths = titleLengths,
                TableTerms = tablePostings.ToDictionary(),
                DefinitionTerms = definitionPostings.ToDictionary(),
            };
        }

        /// <summary>Gives the titles that say what the requirements of a clause are about.</summary>
        /// <param name="standard">The title of the standard, if it has one.</param>
        /// <param name="titles">The titles of its clauses, by number.</param>
        /// <param name="clause">The clause, if there is one.</param>
        /// <returns>The titles there are: of the standard, and of the clause and those above it.</returns>
        public static IEnumerable<string> TitlesOf(string? standard, IReadOnlyDictionary<string, string> titles, string? clause)
        {
            if (standard is not null)
            {
                yield return standard;
            }

            for (var number = clause; number is not null; number = RequirementNumber.ParentOf(number))
            {
                if (titles.TryGetValue(number, out var title))
                {
                    yield return title;
                }
            }
        }

        /// <summary>
        /// Ranks the tables that hold any of the terms with BM25. A table counts as the best of its parts, so a value in a
        /// large table is found as well as one in a small table.
        /// </summary>
        /// <param name="weights">The terms, and how much each counts.</param>
        /// <param name="isSearched">Whether a standard is searched.</param>
        /// <returns>The position of each table with its standard, best first.</returns>
        public IReadOnlyList<(IndexedStandard Standard, int Position)> RankTables(
            IReadOnlyDictionary<string, double> weights, Func<IndexedStandard, bool> isSearched) => RankTexts(
                this.TableTerms,
                [.. this.Standards.SelectMany(standard => (standard.Tables ?? []).Select(part => (standard, part.Table, part.Length)))],
                weights,
                isSearched);

        /// <summary>Ranks the definitions that hold any of the terms with BM25.</summary>
        /// <param name="weights">The terms, and how much each counts.</param>
        /// <param name="isSearched">Whether a standard is searched.</param>
        /// <returns>The position of each definition with its standard, best first.</returns>
        public IReadOnlyList<(IndexedStandard Standard, int Position)> RankDefinitions(
            IReadOnlyDictionary<string, double> weights, Func<IndexedStandard, bool> isSearched) => RankTexts(
                this.DefinitionTerms,
                [.. this.Standards.SelectMany(standard => (standard.Definitions ?? []).Select((length, index) => (standard, index + 1, length)))],
                weights,
                isSearched);

        /// <summary>Ranks texts that are not requirements.</summary>
        /// <param name="postings">The terms, with the texts that hold them.</param>
        /// <param name="all">Every text: its standard, the position of what it is of, and how many terms it has.</param>
        /// <param name="weights">The terms to look for, and how much each counts.</param>
        /// <param name="isSearched">Whether a standard is searched.</param>
        /// <returns>The position of each with its standard, best first, and in the order of the standards when equal.</returns>
        private static IReadOnlyList<(IndexedStandard Standard, int Position)> RankTexts(
            IReadOnlyDictionary<string, int[]> postings,
            (IndexedStandard Standard, int Position, int Length)[] all,
            IReadOnlyDictionary<string, double> weights,
            Func<IndexedStandard, bool> isSearched)
        {
            var lengths = Array.ConvertAll(all, entry => entry.Length);
            var scores = new Dictionary<int, double>();

            foreach (var (term, weight) in weights)
            {
                if (postings.TryGetValue(term, out var posting))
                {
                    Add(scores, CountsOf(posting), lengths, weight);
                }
            }

            return
            [
                .. scores
                    .Where(score => isSearched(all[score.Key].Standard))
                    .OrderByDescending(score => score.Value)
                    .ThenBy(score => score.Key)
                    .Select(score => (all[score.Key].Standard, all[score.Key].Position))
                    .DistinctBy(found => (found.Standard.Designation, found.Position)),
            ];
        }

        /// <summary>Gives the terms that tell what a definition is about.</summary>
        /// <param name="definition">The definition.</param>
        /// <returns>The terms of the term itself, which count more, and of its text and notes.</returns>
        private static List<string> TermsOf(DefinitionRecord definition) =>
        [
            .. Enumerable.Repeat(definition.Term, NameWeight).Append(definition.Text).Concat(definition.Notes)
                .SelectMany(Tokenizer.Terms)
                .Select(term => term.Value),
        ];

        /// <summary>Splits a table into parts, each with the terms that tell what it is about.</summary>
        /// <param name="table">The table.</param>
        /// <param name="titles">The titles above it.</param>
        /// <returns>The terms of each part. There is always one, for the caption.</returns>
        private static IEnumerable<List<string>> PartsOf(TableRecord table, IEnumerable<string> titles)
        {
            static IEnumerable<string> TermsOf(string text) => Tokenizer.Terms(text).Select(term => term.Value);

            var caption = TermsOf(table.Caption ?? string.Empty).ToList();
            var headings = table.Rows.TakeWhile(row => row.IsHeader).ToList();
            var about = titles.SelectMany(TermsOf)
                .Concat(Enumerable.Repeat(caption, NameWeight).SelectMany(terms => terms))
                .Concat(headings.SelectMany(row => row.Cells).SelectMany(cell => TermsOf(cell.Text)))
                .ToList();
            var part = new List<string>();
            var isGiven = false;

            foreach (var row in table.Rows.Skip(headings.Count))
            {
                part.AddRange(row.Cells.SelectMany(cell => TermsOf(cell.Text)));

                if (part.Count >= PartLength)
                {
                    yield return [.. about, .. part];
                    part.Clear();
                    isGiven = true;
                }
            }

            if (part.Count > 0 || !isGiven)
            {
                yield return [.. about, .. part];
            }
        }

        /// <summary>
        /// Ranks the standards that write about a topic: by the average score of the best requirements of each. A sum would leave
        /// a standard with only a few requirements behind, and an average of all would do so with a standard that deals with more
        /// than the topic.
        /// </summary>
        /// <remarks>
        /// Only a requirement that answers to a term of the topic counts. One that has a word of the long form of an abbreviation,
        /// and not the others, does not: such a word is often a common one, so a standard that has nothing to do with the topic
        /// would come before one that has the abbreviation a few times.
        /// </remarks>
        /// <param name="topic">What to look for.</param>
        /// <param name="isSearched">Whether a standard is searched.</param>
        /// <returns>
        /// The standards, best first; of equal ones the one with the best single requirement, and then in the order of the index.
        /// Each has those requirements, best first, and the terms of the topic that any of its requirements answers to, as they
        /// were asked.
        /// </returns>
        public IReadOnlyList<(IndexedStandard Standard, IReadOnlyList<IndexedDocument> Best, IReadOnlyList<string> Matched)> RankStandards(
            SearchQuestion topic, Func<IndexedStandard, bool> isSearched)
        {
            ArgumentNullException.ThrowIfNull(topic);

            var holders = topic.Weights.Keys
                .Select(term => (Term: term, Requirements: HoldersOf(this.Terms, term), Clauses: HoldersOf(this.TitleTerms, term)))
                .ToList();

            return
            [
                .. this.Score(topic.Weights, (standard, _) => isSearched(standard))
                    .Select(found => (found.Standard, found.Document, found.Score, Matched: MatchedBy(found.Number, found.Document.Clause)))
                    .Where(found => found.Matched.Count > 0)
                    .GroupBy(found => found.Standard.Designation, StringComparer.Ordinal)
                    .Select(found => (found.First().Standard, Best: found.Take(BestOfStandard).ToList(), Matched: found.SelectMany(each => each.Matched).ToHashSet()))
                    .OrderByDescending(found => found.Best.Sum(each => each.Score) / Math.Min(BestOfStandard, found.Standard.Documents.Count))
                    .Select(found => (
                        found.Standard,
                        (IReadOnlyList<IndexedDocument>)found.Best.ConvertAll(each => each.Document),
                        (IReadOnlyList<string>)[.. topic.Terms.Where(found.Matched.Contains).Select(term => term.Text)])),
            ];

            List<SearchTerm> MatchedBy(int number, int clause) =>
            [
                .. topic.MatchedBy(holders
                    .Where(each => each.Requirements.Contains(number) || each.Clauses.Contains(clause))
                    .Select(each => each.Term)
                    .ToHashSet(StringComparer.Ordinal)),
            ];
        }

        /// <summary>Ranks the requirements that hold any of the terms.</summary>
        /// <param name="weights">The terms, and how much each counts.</param>
        /// <param name="isSearched">Whether a requirement is searched.</param>
        /// <returns>The requirements with their standard, best first, and in the order of the standards when equal.</returns>
        public IReadOnlyList<(IndexedStandard Standard, IndexedDocument Document)> Rank(
            IReadOnlyDictionary<string, double> weights, Func<IndexedStandard, IndexedDocument, bool> isSearched) =>
            [.. this.Score(weights, isSearched).Select(found => (found.Standard, found.Document))];

        /// <summary>Gives the requirements that hold a term, or the clauses that have it in their titles.</summary>
        /// <param name="postings">The terms, with what holds them.</param>
        /// <param name="term">The term.</param>
        /// <returns>Their numbers; none when nothing holds it.</returns>
        private static HashSet<int> HoldersOf(IReadOnlyDictionary<string, int[]> postings, string term) =>
            postings.TryGetValue(term, out var posting) ? [.. CountsOf(posting).Keys] : [];

        /// <summary>
        /// Ranks the requirements that hold any of the terms with BM25: a rare term counts for more than a common
        /// one, a repeated one for a little more, and one in a long text for less. The clause a requirement is in
        /// is ranked in the same way, and counts for a part: a requirement often leaves out what its clause is
        /// about. So do the titles above it, which can bring up a requirement that holds none of the terms itself.
        /// </summary>
        /// <param name="weights">The terms, and how much each counts.</param>
        /// <param name="isSearched">Whether a requirement is searched.</param>
        /// <returns>
        /// The requirements with their number, standard and score, best first, and in the order of the standards when equal.
        /// </returns>
        private IEnumerable<(int Number, IndexedStandard Standard, IndexedDocument Document, double Score)> Score(
            IReadOnlyDictionary<string, double> weights, Func<IndexedStandard, IndexedDocument, bool> isSearched)
        {
            // How much the clause counts beside the requirement itself.
            const double ClauseWeight = 0.3;

            // How much the titles count beside it.
            const double TitleWeight = 0.5;

            var all = this.Standards.SelectMany(standard => standard.Documents.Select(document => (Standard: standard, Document: document))).ToArray();
            var clauseLengths = new int[all.Length == 0 ? 0 : all.Max(entry => entry.Document.Clause) + 1];

            foreach (var (_, document) in all)
            {
                clauseLengths[document.Clause] += document.Length;
            }

            var scores = new Dictionary<int, double>();
            var clauseScores = new Dictionary<int, double>();
            var titleScores = new Dictionary<int, double>();
            var lengths = Array.ConvertAll(all, entry => entry.Document.Length);

            foreach (var (term, weight) in weights)
            {
                if (this.TitleTerms.TryGetValue(term, out var titlePosting))
                {
                    Add(titleScores, CountsOf(titlePosting), this.TitleLengths, weight);
                }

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

            return all.Index()
                .Where(entry => scores.ContainsKey(entry.Index) || titleScores.ContainsKey(entry.Item.Document.Clause))
                .Where(entry => isSearched(entry.Item.Standard, entry.Item.Document))
                .Select(entry => (Number: entry.Index, Score: scores.GetValueOrDefault(entry.Index)
                    + (ClauseWeight * clauseScores.GetValueOrDefault(entry.Item.Document.Clause))
                    + (TitleWeight * titleScores.GetValueOrDefault(entry.Item.Document.Clause))))
                .OrderByDescending(found => found.Score)
                .ThenBy(found => found.Number)
                .Select(found => (found.Number, all[found.Number].Standard, all[found.Number].Document, found.Score));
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
        /// <param name="lengths">How many terms each text has; none for one that is not there.</param>
        /// <param name="weight">How much the term counts.</param>
        private static void Add(Dictionary<int, double> scores, Dictionary<int, int> counts, IReadOnlyList<int> lengths, double weight)
        {
            // The usual values: how soon repetition stops counting, and how much the length matters.
            const double Saturation = 1.2;
            const double LengthWeight = 0.75;

            // Clauses without a title would make every title look long, and so count for little.
            var average = lengths.Where(length => length > 0).Average();
            var rarity = Math.Log(1 + ((lengths.Count - counts.Count + 0.5) / (counts.Count + 0.5)));

            foreach (var (number, count) in counts)
            {
                var length = 1 - LengthWeight + (LengthWeight * lengths[number] / average);

                scores[number] = scores.GetValueOrDefault(number)
                    + (weight * rarity * count * (Saturation + 1) / (count + (Saturation * length)));
            }
        }
    }
}
