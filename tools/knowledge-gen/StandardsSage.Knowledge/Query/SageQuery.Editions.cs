// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Records;

    /// <content>
    /// The comparison of two editions.
    /// </content>
    public sealed partial class SageQuery
    {
        /// <summary>
        /// Compares two editions: which standards and revisions only one of them has, whose status differs, and in which
        /// requirements differ, with counts and without text. A standard without requirements, such as a glossary, is left out.
        /// </summary>
        /// <param name="fromEdition">The older edition, such as <c>ecss-2025-11-01</c>.</param>
        /// <param name="edition">The newer edition; <c>null</c> for the default one.</param>
        /// <returns>The standards that differ. It is a miss when one of the editions is not installed, or when both are the same.</returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="fromEdition"/> is blank, or newer than <paramref name="edition"/>.
        /// </exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of an edition cannot be read.</exception>
        public QueryResult<EditionComparison> CompareEditions(string fromEdition, string? edition = null)
        {
            if (string.IsNullOrWhiteSpace(fromEdition))
            {
                throw new ArgumentException("Name the older edition, such as ecss-2025-11-01.", nameof(fromEdition));
            }

            var manifest = this.Manifest();

            if (!TryEdition(manifest, fromEdition, null, out var older, out var miss)
                || !TryEdition(manifest, edition, older.Body, out var newer, out miss))
            {
                return QueryResult<EditionComparison>.Missed(miss, null);
            }

            if (older == newer)
            {
                return QueryResult<EditionComparison>.Missed(SameEdition(manifest, older), null);
            }

            RequireOrder(older, newer);

            var from = this.WithRequirements(older);
            var to = this.WithRequirements(newer);
            var all = from.Keys.Union(to.Keys)
                .Order()
                .Select(designation => this.Compare(designation, (older, from.GetValueOrDefault(designation)), (newer, to.GetValueOrDefault(designation))))
                .ToList();
            var items = all.FindAll(item => item.Differences.Count > 0);

            return QueryResult<EditionComparison>.Found(
                new EditionComparison
                {
                    FromEdition = older.ToString(),
                    ToEdition = newer.ToString(),
                    Total = items.Count,
                    Unchanged = all.Count - items.Count,
                    Items = items,
                },
                this.Ground(GroundingTier.Derived, newer, this.layout.Standards(newer)));
        }

        /// <summary>Says that both sides are the same edition.</summary>
        /// <param name="manifest">What is installed.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The miss, with the other editions of its body.</returns>
        private static Miss SameEdition(EditionManifest manifest, EditionId edition)
        {
            var others = manifest.GetIds().Where(id => id.Body == edition.Body && id != edition).Select(id => id.ToString()).ToList();

            return new Miss(
                MissReason.Edition,
                others.Count == 0
                    ? $"{edition} is the only {edition.Body.ToUpperInvariant()} edition installed, so there is nothing to compare it with."
                    : $"Both sides are edition {edition}. Name another one. Also installed: {string.Join(", ", others)}.",
                others);
        }

        /// <summary>
        /// Whether two lists of requirements are the same to the letter. Nearly all are between two editions, and this is much
        /// faster than to compare them.
        /// </summary>
        /// <param name="older">The one.</param>
        /// <param name="newer">The other.</param>
        /// <returns><c>true</c> when nothing differs that a comparison would tell.</returns>
        private static bool IsSame(IReadOnlyList<RequirementRecord> older, IReadOnlyList<RequirementRecord> newer) =>
            older.Count == newer.Count && older.Zip(newer).All(pair =>
                pair.First.SourceId == pair.Second.SourceId
                && pair.First.Number == pair.Second.Number
                && pair.First.Kind == pair.Second.Kind
                && pair.First.Text == pair.Second.Text
                && pair.First.Notes.SequenceEqual(pair.Second.Notes));

        /// <summary>Compares a revision of a standard in two editions.</summary>
        /// <param name="designation">The revision.</param>
        /// <param name="older">The older edition, and the revision in it, if it is there.</param>
        /// <param name="newer">The newer edition, and the revision in it, if it is there.</param>
        /// <returns>What differs, which can be nothing.</returns>
        private StandardComparison Compare(
            StandardDesignation designation, (EditionId Edition, StandardRecord? Standard) older, (EditionId Edition, StandardRecord? Standard) newer)
        {
            var differences = new List<StandardDifference>();
            RequirementCounts? counts = null;

            if (older.Standard is null || newer.Standard is null)
            {
                differences.Add(older.Standard is null ? StandardDifference.Added : StandardDifference.Removed);
            }
            else
            {
                counts = this.Differing(designation, older.Edition, newer.Edition);

                if (older.Standard.Status != newer.Standard.Status)
                {
                    differences.Add(StandardDifference.Status);
                }

                if (counts is not null)
                {
                    differences.Add(StandardDifference.Requirements);
                }
            }

            return new StandardComparison
            {
                Designation = designation.ToString(),
                Title = newer.Standard?.Title ?? older.Standard?.Title,
                Differences = differences,
                FromStatus = older.Standard?.Status,
                ToStatus = newer.Standard?.Status,
                SupersededBy = newer.Standard?.SupersededBy,
                Requirements = counts,
            };
        }

        /// <summary>Counts the requirements of a revision that differ between two editions.</summary>
        /// <param name="designation">The revision.</param>
        /// <param name="older">The older edition.</param>
        /// <param name="newer">The newer edition.</param>
        /// <returns>The counts, or <c>null</c> when none differ.</returns>
        private RequirementCounts? Differing(StandardDesignation designation, EditionId older, EditionId newer)
        {
            // Read without the cache, which would keep every requirement of both editions for as long as the server runs.
            var from = GeneratedFiles.Requirements(this.layout, older, designation).Requirements;
            var to = GeneratedFiles.Requirements(this.layout, newer, designation).Requirements;

            if (IsSame(from, to))
            {
                return null;
            }

            var differing = RequirementPair.Of(from, to, isOneRevision: true)
                .Select(pair => DifferencesOf(pair, isOneRevision: true))
                .Where(differences => differences.Count > 0)
                .ToList();

            return differing.Count == 0 ? null : RequirementCounts.Of(differing);
        }

        /// <summary>Gives the standards of an edition that have requirements.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The standards, by designation.</returns>
        private Dictionary<StandardDesignation, StandardRecord> WithRequirements(EditionId edition) => this.StandardsOf(edition).Standards
            .Where(record => record.Counts.Values.Sum() > 0)
            .ToDictionary(record => StandardDesignation.Parse(record.Designation));
    }
}
