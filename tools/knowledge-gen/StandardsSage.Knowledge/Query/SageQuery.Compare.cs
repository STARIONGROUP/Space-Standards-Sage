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
    /// The comparison of two revisions, or of one revision in two editions.
    /// </content>
    public sealed partial class SageQuery
    {
        /// <summary>
        /// Compares two revisions of a standard, or one revision in two editions: which requirements were added, removed, renumbered
        /// or changed. Tables, figures and definitions are not compared.
        /// </summary>
        /// <param name="from">The older revision, such as <c>ECSS-E-ST-10-02C</c>.</param>
        /// <param name="to">
        /// The newer revision, such as <c>ECSS-E-ST-10-02C Rev.1</c>. When it is <c>null</c>, it is the one in force, and between two
        /// editions what <paramref name="from"/> names.
        /// </param>
        /// <param name="cursor">
        /// <see cref="ComparisonAnswer.NextCursor"/> of the page before; <c>null</c> for the first page.
        /// </param>
        /// <param name="limit">How many differences a page has, from 1 to <see cref="SageQuery.MaximumPage"/>.</param>
        /// <param name="edition">The edition; <c>null</c> for the default one.</param>
        /// <param name="fromEdition">
        /// The edition of <paramref name="from"/>, when it is another and older one than <paramref name="edition"/>; <c>null</c> or
        /// blank for the same one.
        /// </param>
        /// <returns>
        /// The page. It is a miss when one of the editions or revisions is not there, when both sides are the same one, when
        /// <paramref name="fromEdition"/> is the same as <paramref name="edition"/> and there is no <paramref name="to"/>, or when the
        /// cursor is of another comparison.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="from"/> is blank, or newer than <paramref name="to"/>, or they are of different standards;
        /// <paramref name="fromEdition"/> is newer than <paramref name="edition"/>; <paramref name="limit"/> is out of range.
        /// </exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        public QueryResult<ComparisonAnswer> Compare(
            string from, string? to = null, string? cursor = null, int limit = 25, string? edition = null, string? fromEdition = null)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaximumPage);

            return this.InStandard(from, null, null, string.IsNullOrWhiteSpace(fromEdition) ? edition : fromEdition, older =>
            {
                var manifest = this.Manifest();

                if (!TryEdition(manifest, edition, older.Source.Body, out var other, out var miss))
                {
                    return QueryResult<ComparisonAnswer>.Missed(miss, null);
                }

                if (other == older.Edition && !string.IsNullOrWhiteSpace(fromEdition) && string.IsNullOrWhiteSpace(to))
                {
                    return QueryResult<ComparisonAnswer>.Missed(SameEdition(manifest, other), null);
                }

                var usual = other == older.Edition ? older.Standard.Standard : from;

                return this.InStandard(
                    string.IsNullOrWhiteSpace(to) ? usual : to, null, null, other.ToString(), newer => this.Compare(older, newer, cursor, limit));
            });
        }

        /// <summary>Says what differs between the two sides of a requirement.</summary>
        /// <param name="pair">The requirement.</param>
        /// <param name="isOneRevision">
        /// Whether both sides are the same revision. What the source marks is then no difference: it is about the revision before.
        /// </param>
        /// <returns>The differences; none when it is the same, or deleted in both.</returns>
        private static List<RequirementDifference> DifferencesOf(RequirementPair pair, bool isOneRevision)
        {
            var older = pair.From is { Kind: not RequirementKind.Deleted } ? pair.From : null;
            var newer = pair.To is { Kind: not RequirementKind.Deleted } ? pair.To : null;

            if (older is null || newer is null)
            {
                return (older, newer) switch
                {
                    (null, null) => [],
                    (null, _) => [RequirementDifference.Added],
                    _ => [RequirementDifference.Removed],
                };
            }

            var (isOtherText, hasOtherNotes) = WordingOf(older, newer);
            var differences = new List<RequirementDifference>();

            AddIf(older.Number != newer.Number, RequirementDifference.Renumbered);
            AddIf(isOtherText, RequirementDifference.Text);
            AddIf(hasOtherNotes, RequirementDifference.Notes);
            AddIf(older.Kind != newer.Kind, RequirementDifference.Kind);
            AddIf(
                !isOneRevision && differences.Count == 0 && newer.Change is RequirementChange.NormativeChange or RequirementChange.Deleted,
                RequirementDifference.MarkedOnly);

            return differences;

            void AddIf(bool isSo, RequirementDifference difference)
            {
                if (isSo)
                {
                    differences.Add(difference);
                }
            }
        }

        /// <summary>Says whether the text and the notes of a requirement differ.</summary>
        /// <remarks>
        /// The source has the notes of older revisions within the text. When only one side has them apart, its text and its notes
        /// are looked for at the start and at the end of the other side.
        /// </remarks>
        /// <param name="older">It in the older revision.</param>
        /// <param name="newer">It in the newer revision.</param>
        /// <returns>Whether each of them differs. At least one does when the whole differs.</returns>
        private static (bool IsOtherText, bool HasOtherNotes) WordingOf(RequirementRecord older, RequirementRecord newer)
        {
            if (RequirementPair.Whole(older) == RequirementPair.Whole(newer))
            {
                return (false, false);
            }

            if (older.Notes.Count == 0 == (newer.Notes.Count == 0))
            {
                return (older.TextHash != newer.TextHash, NotesOf(older) != NotesOf(newer));
            }

            var (within, apart) = older.Notes.Count == 0 ? (older, newer) : (newer, older);
            var whole = RequirementPair.Whole(within);
            var text = TextForm.Comparison(apart.Text);

            return whole == text || whole.StartsWith($"{text} NOTE", StringComparison.Ordinal)
                ? (false, true)
                : (true, !whole.EndsWith($" {NotesOf(apart)}", StringComparison.Ordinal));

            static string NotesOf(RequirementRecord record) => TextForm.Comparison(string.Join(' ', record.Notes));
        }

        /// <summary>Refuses to compare from a newer edition to an older one.</summary>
        /// <param name="older">What was given as the older edition.</param>
        /// <param name="newer">What was given as the newer one.</param>
        /// <exception cref="ArgumentException">The first is the newer one.</exception>
        private static void RequireOrder(EditionId older, EditionId newer)
        {
            if (older.Date > newer.Date)
            {
                throw new ArgumentException($"Edition {older} is newer than {newer}. Give the older edition as 'fromEdition'.", nameof(older));
            }
        }

        /// <summary>Compares two revisions that are there, or one in two editions.</summary>
        /// <param name="older">The older side.</param>
        /// <param name="newer">The newer side.</param>
        /// <param name="cursor">Where the page starts.</param>
        /// <param name="limit">How many differences it has.</param>
        /// <returns>The page or the miss.</returns>
        /// <exception cref="ArgumentException">
        /// They are of different standards, or the first is the newer revision or of the newer edition.
        /// </exception>
        private QueryResult<ComparisonAnswer> Compare(Located older, Located newer, string? cursor, int limit)
        {
            var grounding = this.Ground(GroundingTier.Derived, newer);

            if (older.Standard.Standard != newer.Standard.Standard)
            {
                throw new ArgumentException(
                    $"{older.Standard.Standard} and {newer.Standard.Standard} are different standards. Give two revisions of one.", nameof(newer));
            }

            RequireOrder(older.Edition, newer.Edition);

            var order = older.Designation.CompareTo(newer.Designation);
            var isOneRevision = order == 0;

            if (order > 0)
            {
                throw new ArgumentException(
                    $"{older.Designation.ToCitation()} is newer than {newer.Designation.ToCitation()}. Give the older revision as 'from'.", nameof(older));
            }

            var others = newer.All
                .Where(record => record.Standard == newer.Standard.Standard && record != newer.Standard)
                .OrderByDescending(record => StandardDesignation.Parse(record.Designation))
                .ToList();

            if (isOneRevision && older.Edition == newer.Edition)
            {
                return QueryResult<ComparisonAnswer>.Missed(NothingToCompare(newer, others), grounding);
            }

            var isTraceable = this.TryThrough(older, newer, out var through);
            var pairs = RequirementPair.Of(this.RequirementsOf(older), this.RequirementsOf(newer), isOneRevision, through);
            var compared = pairs.Select(pair => (Pair: pair, Differences: DifferencesOf(pair, isOneRevision))).ToList();
            var all = compared.Where(entry => entry.Differences.Count > 0).ToList();
            var counts = RequirementCounts.Of(all.Select(entry => entry.Differences));
            var list = $"{older.Edition} {newer.Edition} {older.Standard.Designation} {newer.Standard.Designation}";
            var items = all.ConvertAll(entry => $"{entry.Pair.From?.SourceId} {entry.Pair.From?.TextHash} {entry.Pair.To?.SourceId} {entry.Pair.To?.TextHash}");

            if (!TryStart(cursor, list, items, out var start))
            {
                return QueryResult<ComparisonAnswer>.Missed(OtherCursor(cursor, "comparison"), grounding);
            }

            var page = all.Skip(start).Take(limit).Select(entry => new ComparisonItem
            {
                Differences = entry.Differences,
                Change = isOneRevision ? null : entry.Pair.To?.Change,
                PairedBy = entry.Pair.PairedBy,
                From = this.SideOf(older, entry.Pair.From),
                To = this.SideOf(newer, entry.Pair.To),
            }).ToList();
            var next = start + page.Count;

            return QueryResult<ComparisonAnswer>.Found(
                new ComparisonAnswer
                {
                    From = older.Standard.Designation,
                    FromEdition = older.Edition.ToString(),
                    To = newer.Standard.Designation,
                    ToEdition = newer.Edition.ToString(),
                    Total = all.Count,
                    Added = counts.Added,
                    Removed = counts.Removed,
                    Renumbered = counts.Renumbered,
                    Changed = counts.Changed,
                    MarkedOnly = all.Count(entry => entry.Differences.Contains(RequirementDifference.MarkedOnly)),
                    Unchanged = compared.Count(entry => entry.Differences.Count == 0 && entry.Pair.To is { Kind: not RequirementKind.Deleted }),
                    Position = page.Count == 0 ? 0 : start + 1,
                    Items = page,
                    NextCursor = next < all.Count ? CursorAt(next, list, items) : null,
                    Warnings = [.. Supersession(newer), .. Between(older, newer, others), .. Untraceable(older, newer, isTraceable), .. Doubts(pairs, isOneRevision ? "edition" : "revision")],
                    Copyright = newer.Source.Copyright,
                },
                grounding);
        }

        /// <summary>Says that both sides are the same revision.</summary>
        /// <param name="located">The revision.</param>
        /// <param name="others">The other revisions of the standard.</param>
        /// <returns>The miss, with those revisions.</returns>
        private static Miss NothingToCompare(Located located, List<StandardRecord> others) => new(
            MissReason.Revision,
            others.Count == 0
                ? $"{located.Designation.ToCitation()} is the only revision of this standard in edition {located.Edition}, so there is nothing to compare it with."
                : $"Both sides are {located.Designation.ToCitation()}. Name the older revision with its issue and revision. Edition {located.Edition} "
                + $"also holds {string.Join(", ", others.Select(Cited))}.",
            [.. others.Select(record => record.Designation)]);

        /// <summary>Warns when there are revisions between the two, since the source compares each only with the one before it.</summary>
        /// <param name="older">The older revision.</param>
        /// <param name="newer">The newer revision.</param>
        /// <param name="others">The revisions of the standard beside the newer one.</param>
        /// <returns>The warning, if there is one.</returns>
        private static IEnumerable<string> Between(Located older, Located newer, List<StandardRecord> others)
        {
            var between = others.FindAll(record => StandardDesignation.Parse(record.Designation) is var each
                && each.CompareTo(older.Designation) > 0 && each.CompareTo(newer.Designation) < 0);

            if (between.Count > 0)
            {
                yield return $"{string.Join(", ", between.Select(Cited))} came between these two. 'change' says only what "
                    + $"{newer.Designation.ToCitation()} did to the revision before it, and not what changed earlier.";
            }
        }

        /// <summary>Warns when the newer edition cannot tell whether identifiers moved.</summary>
        /// <param name="older">The older side.</param>
        /// <param name="newer">The newer side.</param>
        /// <param name="isTraceable">Whether it can tell.</param>
        /// <returns>The warning, if there is one.</returns>
        private static IEnumerable<string> Untraceable(Located older, Located newer, bool isTraceable)
        {
            if (!isTraceable)
            {
                yield return $"A newer edition can give an identifier to another requirement, and edition {newer.Edition} does not hold "
                    + $"{older.Designation.ToCitation()} to see whether it did. Two sides with the same identifier and quite another text can be "
                    + "different requirements.";
            }
        }

        /// <summary>Warns about what cannot be compared with certainty.</summary>
        /// <param name="pairs">The requirements of both sides.</param>
        /// <param name="side">What the sides are: revisions or editions.</param>
        /// <returns>The warnings.</returns>
        private static IEnumerable<string> Doubts(IReadOnlyList<RequirementPair> pairs, string side)
        {
            var worded = pairs.Count(pair => pair.PairedBy == RequirementPairing.Wording);
            var gone = pairs.Count(pair => pair is { From.Kind: not RequirementKind.Deleted, To: null });
            var empty = pairs.Count(pair => IsEmpty(pair.From) || IsEmpty(pair.To));

            if (worded > 0)
            {
                yield return $"{worded} requirements have another identifier in the newer {side} and were paired by their wording. That is "
                    + "an inference: 'pairedBy' is 'wording' where they differ. One that was reworded a lot counts as removed and added.";
            }

            if (gone > 0)
            {
                yield return $"{gone} requirements of the older {side} are not in the newer one, not even as deleted. The source does not say "
                    + "what became of them: they can have been removed or reworded, or be missing from it.";
            }

            if (empty > 0)
            {
                yield return $"{empty} requirements have no text in one of the {side}s, because the source lacks it. Read the standard itself for those.";
            }

            static bool IsEmpty(RequirementRecord? record) => record?.Flags.Contains(RequirementFlag.NoText) == true;
        }

        /// <summary>
        /// Looks for the older revision in the edition of the newer side, which tells what became of the identifiers between the two
        /// editions.
        /// </summary>
        /// <param name="older">The older side.</param>
        /// <param name="newer">The newer side.</param>
        /// <param name="through">
        /// Its requirements there; <c>null</c> when both sides are of one edition or one revision, so that it is not needed, or when
        /// it is not there.
        /// </param>
        /// <returns><c>false</c> when it is not there, which is only possible when it is needed.</returns>
        private bool TryThrough(Located older, Located newer, out IReadOnlyList<RequirementRecord>? through)
        {
            var isNeeded = older.Edition != newer.Edition && older.Designation != newer.Designation;
            var isThere = newer.All.Any(record => record.Designation == older.Standard.Designation);

            through = isNeeded && isThere ? this.RequirementsOf(newer.Edition, older.Designation) : null;

            return isThere;
        }

        /// <summary>Gives a requirement as one of the revisions has it.</summary>
        /// <param name="located">The revision.</param>
        /// <param name="record">The requirement, or <c>null</c>.</param>
        /// <returns>The requirement, or <c>null</c>.</returns>
        private ComparedRequirement? SideOf(Located located, RequirementRecord? record) => record is null
            ? null
            : new ComparedRequirement
            {
                Address = AddressOf(located.Edition, located.Designation, record, this.RequirementsOf(located)),
                Number = record.Number,
                SourceId = record.SourceId,
                Kind = record.Kind,
                Text = record.Text,
                Notes = record.Notes,
                Flags = record.Flags,
            };
    }
}
