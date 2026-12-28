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

        /// <summary>The most tables a search gives beside the requirements, and the most definitions.</summary>
        private const int MaximumOfOtherHits = 5;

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

            return this.Search(
                question, filter with { Status = filter.Status ?? SearchStatus.Active }, limit, id, this.SourceOf(id).Copyright, this.StandardsOf(id).Standards, []);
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

        /// <summary>Gives the standards and abbreviations of a question that were not found.</summary>
        /// <param name="asked">What the question looks for.</param>
        /// <param name="matched">The words of it that were found.</param>
        /// <returns>The others, as they were asked. An ordinary word is not among them.</returns>
        private static List<string> UnmatchedOf(SearchQuestion asked, IEnumerable<string> matched) =>
        [
            .. asked.Terms
                .Where(term => term.IsDesignation || SearchQuestion.IsAbbreviation(term))
                .Select(term => term.Text)
                .Except(matched, StringComparer.Ordinal),
        ];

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

        /// <summary>Gives the name of the requirement beside another one in its clause.</summary>
        /// <param name="requirements">The requirements of the standard, in its order.</param>
        /// <param name="position">The position of the other one.</param>
        /// <param name="step">Where to look: 1 for the one after it, -1 for the one before it.</param>
        /// <returns>
        /// The number, or the source's own identifier when that number is not its own; <c>null</c> when there is none in the same
        /// clause. The placeholder of a deleted requirement is passed over, and so is a requirement of which the clause is not known.
        /// </returns>
        private static string? NeighbourOf(IReadOnlyList<RequirementRecord> requirements, int position, int step)
        {
            var clause = requirements[position].Clause;

            for (var index = position + step; clause is not null && index >= 0 && index < requirements.Count; index += step)
            {
                var record = requirements[index];

                if (record.Clause is null || record.Kind == RequirementKind.Deleted)
                {
                    continue;
                }

                if (record.Clause != clause)
                {
                    return null;
                }

                return IsNamedByNumber(record, requirements) ? record.Number : record.SourceId;
            }

            return null;
        }

        /// <summary>Reads the search index of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The index.</returns>
        /// <exception cref="KnowledgeUnreadableException">It cannot be read.</exception>
        private SearchIndexDocument IndexOf(EditionId edition) => this.documents.Get(
            this.layout.SearchIndex(edition),
            SearchIndexJsonContext.Default.SearchIndexDocument,
            document => document.SchemaVersion == SearchIndexDocument.CurrentSchemaVersion);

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
            var grounding = this.Ground(GroundingTier.Derived, edition, this.layout.SearchIndex(edition));

            // Without a status there is one standard, which was named, so its own status does not matter.
            if (Limit(standards, filter.Branch, filter.Discipline, filter.Status ?? SearchStatus.Any, out standards) is { } miss)
            {
                return QueryResult<SearchAnswer>.Missed(miss, grounding);
            }

            var index = this.IndexOf(edition);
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
            var tables = filter.Kind is null
                ? index.RankTables(asked.Weights, standard => searched.ContainsKey(standard.Designation))
                    .Take(MaximumOfOtherHits)
                    .Select(found => this.TableHitOf(edition, searched[found.Standard.Designation], found.Position, asked))
                    .ToList()
                : [];
            var isDefinition = filter.Kind is null or RequirementKind.Definition;
            var mostDefinitions = filter.Kind is null ? MaximumOfOtherHits : limit;
            var definitions = isDefinition
                ? index.RankDefinitions(asked.Weights, standard => searched.ContainsKey(standard.Designation))
                    .Take(mostDefinitions)
                    .Select(found => this.DefinitionHitOf(edition, searched[found.Standard.Designation], found.Position, asked))
                    .ToList()
                : [];
            var without = isDefinition ? index.Standards.Count(standard => standard.Tables is null && searched.ContainsKey(standard.Designation)) : 0;
            var unmatched = UnmatchedOf(
                asked,
                hits.SelectMany(hit => hit.Matched)
                    .Concat(tables.SelectMany(hit => hit.Matched))
                    .Concat(definitions.SelectMany(hit => hit.Matched)));

            return QueryResult<SearchAnswer>.Found(
                new SearchAnswer
                {
                    Hits = hits,
                    Total = ranked.Count,
                    Tables = tables,
                    Definitions = definitions,
                    WithoutTables = without,
                    Coverage = CoverageOf(hits.Count + tables.Count + definitions.Count, unmatched.Count),
                    Unmatched = unmatched,
                    Warnings = without > 0 && without == searched.Count
                        ? [.. warnings, this.NothingOfWordFiles(edition, searched.Keys)]
                        : warnings,
                    Copyright = copyright,
                },
                grounding);
        }

        /// <summary>Says why no tables, figures and definitions were searched, and what to do.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="searched">The standards that were searched.</param>
        /// <returns>The message.</returns>
        private string NothingOfWordFiles(EditionId edition, IReadOnlyCollection<string> searched) =>
            "No tables, figures or definitions were searched, "
            + (HasWordFile(this.layout.Word(edition), standard => searched.Contains(standard.ToString()))
                ? $"although Word files of what was searched are imported. {GenerateIt}"
                : "because no Word file of what was searched is imported.");

        /// <summary>
        /// Chooses the row to show. A term that is in few rows says more, so the row with the value that was asked for goes
        /// before one that only has the name of a column.
        /// </summary>
        /// <param name="table">The table.</param>
        /// <param name="rows">The text of each of its rows, at least one.</param>
        /// <param name="asked">What the question looks for.</param>
        /// <returns>The row. A heading is chosen only when no other row has any of the terms.</returns>
        private static string BestRow(TableRecord table, List<string> rows, SearchQuestion asked)
        {
            var terms = rows.ConvertAll(row => Tokenizer.Terms(row).Select(term => term.Value).Where(asked.Weights.ContainsKey).ToHashSet(StringComparer.Ordinal));
            var spread = terms.SelectMany(each => each).CountBy(term => term).ToDictionary(StringComparer.Ordinal);

            return rows
                .Select((row, index) => (Row: row, IsHeader: table.Rows[index].IsHeader, Score: terms[index].Sum(term => asked.Weights[term] / spread[term])))
                .OrderByDescending(each => each.Score > 0)
                .ThenBy(each => each.IsHeader)
                .ThenByDescending(each => each.Score)
                .First().Row;
        }

        /// <summary>Makes a hit of a table.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="position">The position of the table.</param>
        /// <param name="asked">What the question looks for.</param>
        /// <returns>The hit.</returns>
        /// <exception cref="KnowledgeUnreadableException">The index names a table that is not there.</exception>
        private TableHit TableHitOf(EditionId edition, StandardRecord standard, int position, SearchQuestion asked)
        {
            var designation = StandardDesignation.Parse(standard.Designation);
            var all = this.TablesOf(edition, designation)?.Tables ?? [];
            var table = all.FirstOrDefault(table => table.Position == position)
                ?? throw new KnowledgeUnreadableException(
                    $"The search index of {edition} does not belong to its tables. {GeneratedFiles.Remedy}");
            var document = this.DocumentOf(edition, designation);
            var numbers = document.Requirements.ToLookup(record => record.SourceId, record => record.Number, StringComparer.Ordinal);
            var rows = table.Rows.Select(row => string.Join(" | ", row.Cells.Select(cell => cell.Text.ReplaceLineEndings(" ")))).ToList();
            var terms = rows.Append(table.Caption ?? string.Empty)
                .Concat(TitlesOf(document, table.Clause).Select(title => title.Title))
                .Append(standard.Title ?? string.Empty)
                .SelectMany(Tokenizer.Terms).Select(term => term.Value)
                .ToHashSet(StringComparer.Ordinal);

            return new TableHit
            {
                Address = AddressOf(edition, designation, table, all),
                Standard = standard.Designation,
                StandardTitle = standard.Title,
                Status = standard.Status,
                Kind = table.Kind,
                Number = table.Number,
                Caption = table.Caption,
                Clause = table.Clause,
                Excerpt = rows.Count > 0 ? Excerpt.Of([BestRow(table, rows, asked)], asked.Weights.Keys.ToHashSet(StringComparer.Ordinal)) : string.Empty,
                Matched = [.. asked.MatchedBy(terms).Select(term => term.Text)],
                ReferredBy = [.. table.ReferredBy.Concat(table.Follows is { } above ? [above] : []).Select(id => numbers[id].FirstOrDefault() ?? id)],
            };
        }

        /// <summary>Makes a hit of a definition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="position">The position of the definition.</param>
        /// <param name="asked">What the question looks for.</param>
        /// <returns>The hit.</returns>
        /// <exception cref="KnowledgeUnreadableException">The index names a definition that is not there.</exception>
        private DefinitionHit DefinitionHitOf(EditionId edition, StandardRecord standard, int position, SearchQuestion asked)
        {
            var designation = StandardDesignation.Parse(standard.Designation);
            var all = this.DefinitionsOf(edition, designation)?.Definitions ?? [];
            var record = all.FirstOrDefault(definition => definition.Position == position)
                ?? throw new KnowledgeUnreadableException(
                    $"The search index of {edition} does not belong to its definitions. {GeneratedFiles.Remedy}");
            var texts = record.Notes.Prepend(record.Text).ToList();
            var terms = texts.Append(record.Term).SelectMany(Tokenizer.Terms).Select(term => term.Value).ToHashSet(StringComparer.Ordinal);

            return new DefinitionHit
            {
                Address = AddressOf(edition, designation, record, all),
                Standard = standard.Designation,
                StandardTitle = standard.Title,
                Status = standard.Status,
                Term = record.Term,
                Number = record.Number,
                Excerpt = Excerpt.Of(texts, asked.Weights.Keys.ToHashSet(StringComparer.Ordinal)),
                Matched = [.. asked.MatchedBy(terms).Select(term => term.Text)],
            };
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
            var position = requirements.Index().Where(entry => entry.Item.SourceId == sourceId).Select(entry => entry.Index).FirstOrDefault(-1);

            if (position < 0)
            {
                throw new KnowledgeUnreadableException(
                    $"The search index of {edition} does not belong to its requirements. {GeneratedFiles.Remedy}");
            }

            var record = requirements[position];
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
                Previous = NeighbourOf(requirements, position, -1),
                Next = NeighbourOf(requirements, position, 1),
                Kind = record.Kind,
                Excerpt = Excerpt.Of(texts, asked.Weights.Keys.ToHashSet(StringComparer.Ordinal)),
                Matched = [.. asked.MatchedBy(terms).Select(term => term.Text)],
            };
        }
    }
}
