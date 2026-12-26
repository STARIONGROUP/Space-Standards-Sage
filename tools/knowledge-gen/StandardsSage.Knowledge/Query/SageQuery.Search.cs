// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Search;

    /// <content>
    /// The search.
    /// </content>
    public sealed partial class SageQuery
    {
        /// <summary>The most hits a search gives.</summary>
        public const int MaximumHits = 50;

        /// <summary>
        /// Finds requirements by topic. It matches words, not meaning: a question is best put in the terms a
        /// standard would use. Deleted requirements are not searched.
        /// </summary>
        /// <param name="question">The words to look for.</param>
        /// <param name="filter">What the search is limited to; <c>null</c> for the active standards.</param>
        /// <param name="limit">How many hits are given, from 1 to <see cref="SageQuery.MaximumHits"/>.</param>
        /// <param name="edition">The edition; <c>null</c> for the default one.</param>
        /// <returns>
        /// The best hits. When nothing matches there are none, and the coverage says so; it is a miss when a
        /// standard, branch or discipline of the filter is not there.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="question"/> is blank, <paramref name="limit"/> is out of range, or the filter has both a
        /// standard and a status.
        /// </exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        public QueryResult<SearchAnswer> Search(string question, SearchFilter? filter = null, int limit = 10, string? edition = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(question);
            ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaximumHits);

            filter ??= new SearchFilter();

            if (!string.IsNullOrWhiteSpace(filter.Standard))
            {
                if (filter.Status is not null)
                {
                    throw new ArgumentException(
                        "One revision of a standard is searched, so a status cannot be given with it. Name the revision instead.",
                        nameof(filter));
                }

                return this.InStandard(filter.Standard, null, null, edition, located => this.Search(
                    question, filter, limit, located.Edition, located.Source.Copyright, [located.Standard], [.. Supersession(located)]));
            }

            if (!TryEdition(this.Manifest(), edition, null, out var id, out var miss))
            {
                return QueryResult<SearchAnswer>.Missed(miss, null);
            }

            var source = this.sources.FirstOrDefault(source => source.Body == id.Body)
                ?? throw new KnowledgeUnreadableException($"This version of Standards Sage cannot read editions of {id.Body}.");

            return this.Search(
                question, filter with { Status = filter.Status ?? SearchStatus.Active }, limit, id, source.Copyright, this.StandardsOf(id).Standards, []);
        }

        /// <summary>Says what is known to be wrong with the hits.</summary>
        /// <param name="hits">How many hits there are.</param>
        /// <param name="unmatched">How many standards and abbreviations of the question are in none of them.</param>
        /// <returns>The warning, or <c>null</c>.</returns>
        private static SearchCoverage? CoverageOf(int hits, int unmatched)
        {
            if (hits == 0)
            {
                return SearchCoverage.None;
            }

            return unmatched > 0 ? SearchCoverage.Weak : null;
        }

        /// <summary>Limits standards to a status, a branch and a discipline.</summary>
        /// <param name="standards">The standards.</param>
        /// <param name="branch">The branch, or nothing.</param>
        /// <param name="discipline">The discipline, or nothing.</param>
        /// <param name="status">The status; <c>null</c> for the active ones.</param>
        /// <param name="limited">The standards that are left.</param>
        /// <returns>The miss when none is of the branch or the discipline, or else <c>null</c>.</returns>
        private static Miss? Limit(
            IReadOnlyList<StandardRecord> standards,
            string? branch,
            string? discipline,
            SearchStatus? status,
            out IReadOnlyList<StandardRecord> limited)
        {
            limited =
            [
                .. standards.Where(standard => (status ?? SearchStatus.Active) switch
                {
                    SearchStatus.Active => standard.Status == StandardStatus.Active,
                    SearchStatus.Superseded => standard.Status == StandardStatus.Superseded,
                    _ => true,
                }),
            ];

            return Limit(limited, branch, standard => standard.Branch, "branch", out limited)
                ?? Limit(limited, discipline, standard => standard.Discipline, "discipline", out limited);
        }

        /// <summary>Limits standards to a branch or a discipline.</summary>
        /// <param name="standards">The standards.</param>
        /// <param name="asked">What is asked for, or nothing.</param>
        /// <param name="valueOf">Gives the branch or the discipline of a standard.</param>
        /// <param name="name">What it is called.</param>
        /// <param name="limited">The standards that have it.</param>
        /// <returns>The miss when none has it, or else <c>null</c>.</returns>
        private static Miss? Limit(
            IReadOnlyList<StandardRecord> standards,
            string? asked,
            Func<StandardRecord, string?> valueOf,
            string name,
            out IReadOnlyList<StandardRecord> limited)
        {
            limited = standards;

            if (string.IsNullOrWhiteSpace(asked))
            {
                return null;
            }

            var value = asked.Trim().ToUpperInvariant();
            limited = [.. standards.Where(standard => valueOf(standard) == value)];

            return limited.Count > 0
                ? null
                : new Miss(
                    MissReason.Filter,
                    $"None of these standards is of {name} {value}.",
                    [.. standards.Select(valueOf).OfType<string>().Distinct().Order(StringComparer.Ordinal)]);
        }

        /// <summary>Searches standards.</summary>
        /// <param name="question">The words to look for.</param>
        /// <param name="filter">What the search is limited to.</param>
        /// <param name="limit">How many hits are given.</param>
        /// <param name="edition">The edition.</param>
        /// <param name="copyright">The notice of its body.</param>
        /// <param name="standards">The standards to search, before the filter on branch and discipline.</param>
        /// <param name="warnings">What the reader must know about them.</param>
        /// <returns>The answer or the miss.</returns>
        private QueryResult<SearchAnswer> Search(
            string question,
            SearchFilter filter,
            int limit,
            EditionId edition,
            string copyright,
            IReadOnlyList<StandardRecord> standards,
            IReadOnlyList<string> warnings)
        {
            var file = this.layout.SearchIndex(edition);
            var grounding = this.Ground(GroundingTier.Derived, edition, file);

            // Without a status there is one standard, which was named, so its own status does not matter.
            if (Limit(standards, filter.Branch, filter.Discipline, filter.Status ?? SearchStatus.Any, out standards) is { } miss)
            {
                return QueryResult<SearchAnswer>.Missed(miss, grounding);
            }

            var index = this.documents.Get(
                file,
                SearchIndexJsonContext.Default.SearchIndexDocument,
                document => document.SchemaVersion == SearchIndexDocument.CurrentSchemaVersion);
            var searched = standards.ToDictionary(standard => standard.Designation, StringComparer.Ordinal);
            var asked = new SearchQuestion(question, index.Abbreviations);
            var ranked = index.Rank(
                asked.Weights,
                (standard, document) => searched.ContainsKey(standard.Designation)
                    && (filter.Kind is null || document.Kind == filter.Kind));
            var hits = ranked
                .Take(limit)
                .Select(found => this.Hit(edition, searched[found.Standard.Designation], found.Document.Id, asked))
                .ToList();
            var matched = hits.SelectMany(hit => hit.Matched).ToHashSet(StringComparer.Ordinal);
            var unmatched = asked.Terms
                .Where(term => (term.IsDesignation || SearchQuestion.IsAbbreviation(term)) && !matched.Contains(term.Text))
                .Select(term => term.Text)
                .ToList();

            return QueryResult<SearchAnswer>.Found(
                new SearchAnswer
                {
                    Hits = hits,
                    Total = ranked.Count,
                    Coverage = CoverageOf(hits.Count, unmatched.Count),
                    Unmatched = unmatched,
                    Warnings = warnings,
                    Copyright = copyright,
                },
                grounding);
        }

        /// <summary>Makes a hit.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="sourceId">The identifier of the requirement.</param>
        /// <param name="asked">What the question looks for.</param>
        /// <returns>The hit.</returns>
        /// <exception cref="KnowledgeUnreadableException">The index names a requirement that is not there.</exception>
        private SearchHit Hit(EditionId edition, StandardRecord standard, string sourceId, SearchQuestion asked)
        {
            var designation = StandardDesignation.Parse(standard.Designation);
            var document = this.DocumentOf(edition, designation);
            var requirements = document.Requirements;
            var record = requirements.FirstOrDefault(record => record.SourceId == sourceId)
                ?? throw new KnowledgeUnreadableException(
                    $"The search index of {edition} does not belong to its requirements. {GeneratedFiles.Remedy}");
            var texts = record.Notes.Prepend(record.Text).ToList();
            var titles = TitlesOf(document, record.Clause);
            var terms = texts.Concat(titles.Select(title => title.Title)).Append(standard.Title ?? string.Empty)
                .SelectMany(Tokenizer.Terms).Select(term => term.Value)
                .Append(record.Standard.ToLowerInvariant())
                .ToHashSet(StringComparer.Ordinal);

            return new SearchHit
            {
                Address = AddressOf(edition, designation, record, requirements),
                Standard = standard.Designation,
                StandardTitle = standard.Title,
                Status = standard.Status,
                Number = record.Number,
                SourceId = record.SourceId,
                Clause = record.Clause,
                Titles = titles,
                Kind = record.Kind,
                Excerpt = Excerpt.Of(texts, asked.Weights.Keys.ToHashSet(StringComparer.Ordinal)),
                Matched = [.. asked.MatchedBy(terms).Select(term => term.Text)],
            };
        }
    }
}
