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
    /// The standards that deal with a topic.
    /// </content>
    public sealed partial class SageQuery
    {
        /// <summary>The most clauses that are given of a standard.</summary>
        private const int MaximumOfClauses = 3;

        /// <summary>
        /// Finds the standards that deal with a topic, to choose what to review against. It ranks the active standards by how much
        /// their best-matching requirements write about it, and matches words, not meaning.
        /// </summary>
        /// <param name="topic">The words to look for.</param>
        /// <param name="branch">Only this branch, such as <c>E</c>; <c>null</c> for every one.</param>
        /// <param name="discipline">Only this discipline, such as <c>E-10</c>; <c>null</c> for every one.</param>
        /// <param name="limit">How many standards are given, from 1 to <see cref="SageQuery.MaximumHits"/>.</param>
        /// <param name="edition">The edition; <c>null</c> for the default one.</param>
        /// <returns>
        /// The standards, each with its best-matching clauses. When nothing matches there are none, and the coverage says so; it is
        /// a miss when no standard is of the branch or discipline.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="topic"/> is blank, or <paramref name="limit"/> is out of range.
        /// </exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        public QueryResult<TopicAnswer> FindStandards(
            string topic, string? branch = null, string? discipline = null, int limit = 10, string? edition = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaximumHits);

            if (!TryEdition(this.Manifest(), edition, null, out var id, out var miss))
            {
                return QueryResult<TopicAnswer>.Missed(miss, null);
            }

            var grounding = this.Ground(GroundingTier.Derived, id, this.layout.SearchIndex(id));

            if (Limit(this.StandardsOf(id).Standards, branch, discipline, SearchStatus.Active, out var standards) is { } none)
            {
                return QueryResult<TopicAnswer>.Missed(none, grounding);
            }

            var index = this.IndexOf(id);
            var searched = standards.ToDictionary(standard => standard.Designation, StringComparer.Ordinal);
            var asked = new SearchQuestion(topic, index.Abbreviations);
            var ranked = index.RankStandards(asked.Weights, standard => searched.ContainsKey(standard.Designation));
            var found = ranked
                .Take(limit)
                .Select(each => this.TopicStandardOf(id, searched[each.Standard.Designation], each.Best, asked))
                .ToList();
            var unmatched = UnmatchedOf(asked, found.SelectMany(standard => standard.Matched));

            return QueryResult<TopicAnswer>.Found(
                new TopicAnswer
                {
                    Standards = found,
                    Total = ranked.Count,
                    Coverage = CoverageOf(found.Count, unmatched.Count),
                    Unmatched = unmatched,
                },
                grounding);
        }

        /// <summary>Describes a standard that deals with a topic.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="best">Its requirements that match best, best first.</param>
        /// <param name="asked">What the question looks for.</param>
        /// <returns>The standard with the clauses of those requirements.</returns>
        /// <exception cref="KnowledgeUnreadableException">The index names a requirement that is not there.</exception>
        private TopicStandard TopicStandardOf(
            EditionId edition, StandardRecord standard, IReadOnlyList<IndexedDocument> best, SearchQuestion asked)
        {
            var designation = StandardDesignation.Parse(standard.Designation);
            var hits = best.Select(document => this.Hit(edition, standard, document.Id, asked)).ToList();
            var matched = hits.SelectMany(hit => hit.Matched).ToHashSet(StringComparer.Ordinal);

            return new TopicStandard
            {
                Address = SageAddress.Standard(edition, designation),
                Standard = standard.Designation,
                Title = standard.Title,
                Matched = [.. asked.Terms.Select(term => term.Text).Where(matched.Contains)],
                Clauses =
                [
                    .. hits
                        .Where(hit => hit.Clause is not null)
                        .DistinctBy(hit => hit.Clause)
                        .Take(MaximumOfClauses)
                        .Select(hit => new TopicClause
                        {
                            Address = SageAddress.Clause(edition, designation, hit.Clause!),
                            Number = hit.Clause!,
                            Titles = hit.Titles,
                        }),
                ],
            };
        }
    }
}
