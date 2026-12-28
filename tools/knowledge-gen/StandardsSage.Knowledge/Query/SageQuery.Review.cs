// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    using StandardsSage.Knowledge.Records;

    /// <content>
    /// The checklist of a review, and the check of a finished one.
    /// </content>
    public sealed partial class SageQuery
    {
        /// <summary>The most requirements on a page of a checklist.</summary>
        public const int MaximumPage = 200;

        /// <summary>How many characters of a hash a cursor holds. It guards against a mistake, not an attack.</summary>
        private const int CursorHash = 12;

        /// <summary>
        /// Gives the complete list of requirements to review, in the order of the standard and in pages. Definitions
        /// and the placeholders of deleted requirements are left out.
        /// </summary>
        /// <param name="scope">What the review covers.</param>
        /// <param name="cursor">
        /// <see cref="ChecklistAnswer.NextCursor"/> of the page before; <c>null</c> for the first page.
        /// </param>
        /// <param name="limit">How many requirements a page has, from 1 to <see cref="SageQuery.MaximumPage"/>.</param>
        /// <returns>
        /// The page. It is a miss when the standard or one of the clauses is not there, or when the cursor is of
        /// another checklist.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// The standard or a clause is blank, a kind is not one that is reviewed, or <paramref name="limit"/> is out of
        /// range.
        /// </exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        public QueryResult<ChecklistAnswer> Checklist(ReviewScope scope, string? cursor = null, int limit = 50)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaximumPage);

            return this.InScope(scope, (located, covered) =>
            {
                var list = $"{located.Edition} {located.Standard.Designation}";
                var listed = covered.Items.Select(record => $"{record.SourceId} {record.TextHash}").ToList();

                if (!TryStart(cursor, list, listed, out var start))
                {
                    return QueryResult<ChecklistAnswer>.Missed(OtherCursor(cursor, "checklist"), this.Ground(GroundingTier.Derived, located));
                }

                var document = this.TablesOf(located.Edition, located.Designation);
                var all = document?.Tables ?? [];
                var page = covered.Items.Skip(start).Take(limit).Select(record => (Record: record, Tables: TablesFor(document, record))).ToList();
                var items = page.ConvertAll(entry => new ChecklistItem
                {
                    Number = entry.Record.Number,
                    SourceId = entry.Record.SourceId,
                    Kind = entry.Record.Kind,
                    Text = entry.Record.Text,
                    Notes = entry.Record.Notes,
                    Status = entry.Record.Status,
                    Flags = entry.Record.Flags,
                    SymbolDifferences = entry.Record.SymbolDifferences,
                    Tables = [.. entry.Tables.Found.Select(table => AddressOf(located.Edition, located.Designation, table, all))],
                    MissingTables = entry.Tables.Missing,
                });
                var next = start + items.Count;

                return QueryResult<ChecklistAnswer>.Found(
                    new ChecklistAnswer
                    {
                        Standard = located.Standard.Designation,
                        Total = covered.Items.Count,
                        Deleted = covered.Deleted,
                        Position = items.Count == 0 ? 0 : start + 1,
                        Items = items,
                        Tables = Describe(located, page.SelectMany(entry => entry.Tables.Found).DistinctBy(table => table.Position), all),
                        NextCursor = next < covered.Items.Count ? CursorAt(next, list, listed) : null,
                        Warnings = [.. covered.Warnings, .. this.Missing(located, document, [.. page.SelectMany(entry => entry.Tables.Missing).Distinct()])],
                        Copyright = located.Source.Copyright,
                    },
                    this.Ground(GroundingTier.Normative, located));
            });
        }

        /// <summary>
        /// Checks a finished review against its checklist: that every requirement has one verdict, that each one
        /// cited is there, and that the quotations are exact. It does not judge the verdicts.
        /// </summary>
        /// <param name="scope">What the review covers: the scope its checklist was asked for with.</param>
        /// <param name="items">What the review says of each requirement.</param>
        /// <returns>What is wrong. It is a miss when the standard or one of the clauses is not there.</returns>
        /// <exception cref="ArgumentException">
        /// The standard or a clause is blank, or a kind is not one that is reviewed.
        /// </exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        public QueryResult<ReviewCheck> VerifyReview(ReviewScope scope, IReadOnlyList<ReviewItem> items)
        {
            ArgumentNullException.ThrowIfNull(items);

            return this.InScope(scope, (located, covered) =>
            {
                var checker = new ReviewChecker(located, scope, covered.Items, this.RequirementsOf(located));

                for (var index = 0; index < items.Count; index++)
                {
                    checker.Check(items[index], index + 1);
                }

                var tally = checker.Tally();

                return QueryResult<ReviewCheck>.Found(
                    new ReviewCheck
                    {
                        Standard = located.Standard.Designation,
                        Total = covered.Items.Count,
                        Tally = tally,
                        Findings = checker.Findings(),
                        Warnings = [.. covered.Warnings, .. NotApplicable(tally[ReviewVerdict.NotApplicable])],
                        Copyright = located.Source.Copyright,
                    },
                    this.Ground(GroundingTier.Derived, located));
            });
        }

        /// <summary>Whether a record is something to review.</summary>
        /// <param name="kind">What the record is.</param>
        /// <returns><c>false</c> for a definition and for the placeholder of a deleted requirement.</returns>
        private static bool IsReviewed(RequirementKind kind) => kind is not (RequirementKind.Deleted or RequirementKind.Definition);

        /// <summary>Leaves out the placeholders of deleted requirements.</summary>
        /// <param name="records">The records.</param>
        /// <returns>The requirements.</returns>
        private static List<RequirementRecord> Live(IEnumerable<RequirementRecord> records) =>
            [.. records.Where(record => record.Kind != RequirementKind.Deleted)];

        /// <summary>Writes a clause as its number, as in <c>A</c> for "Annex A".</summary>
        /// <param name="clause">The clause as it was asked for.</param>
        /// <returns>The number of the clause, or the letter of the annex.</returns>
        private static string ClauseNumber(string clause)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(clause);

            return ClauseWord().Replace(TextForm.Stored(clause), string.Empty).ToUpperInvariant();
        }

        /// <summary>
        /// Writes the cursor of a page: where it starts, and a hash of that place, the list and every item. A cursor of another
        /// list, or one that was changed, is thereby found out.
        /// </summary>
        /// <param name="start">How many items come before the page.</param>
        /// <param name="list">What the list is of: the edition and the standards.</param>
        /// <param name="items">What tells each item from another one, and from itself with another text.</param>
        /// <returns>The cursor.</returns>
        private static string CursorAt(int start, string list, IReadOnlyList<string> items)
        {
            var position = start.ToString(CultureInfo.InvariantCulture);
            var hash = TextForm.Hash(string.Join('\n', items.Prepend($"{position} {list}")));

            return $"{position}-{hash[..CursorHash]}";
        }

        /// <summary>Reads where a page starts.</summary>
        /// <param name="cursor">The cursor; <c>null</c> or blank for the first page.</param>
        /// <param name="list">What the list is of, as for <see cref="CursorAt"/>.</param>
        /// <param name="items">What tells its items apart, in the same way.</param>
        /// <param name="start">How many items come before the page.</param>
        /// <returns><c>false</c> when the cursor is not one of this list.</returns>
        private static bool TryStart(string? cursor, string list, IReadOnlyList<string> items, out int start)
        {
            start = 0;

            return string.IsNullOrWhiteSpace(cursor)
                || (int.TryParse(cursor.Split('-')[0], NumberStyles.AllowLeadingWhite, CultureInfo.InvariantCulture, out start)
                    && start < items.Count
                    && cursor.Trim() == CursorAt(start, list, items));
        }

        /// <summary>Says that a cursor is of another list.</summary>
        /// <param name="cursor">The cursor.</param>
        /// <param name="name">What the list is called.</param>
        /// <returns>The miss.</returns>
        private static Miss OtherCursor(string? cursor, string name) => new(
            MissReason.Cursor,
            $"The cursor '{cursor}' is not of this {name}: something else is asked for than before, or the edition has changed since. Start "
            + "again without a cursor.",
            []);

        /// <summary>Whether an item of a review cites the standard under review.</summary>
        /// <param name="located">The standard under review.</param>
        /// <param name="scope">The scope, as it was asked for.</param>
        /// <param name="standard">The standard as the item cites it, or <c>null</c>.</param>
        /// <returns><c>true</c> when it does, or cites none.</returns>
        private static bool IsOf(Located located, ReviewScope scope, string? standard)
        {
            if (string.IsNullOrWhiteSpace(standard))
            {
                return true;
            }

            var spelled = Spelled(standard);

            return spelled == Spelled(scope.Standard)
                || (StandardDesignation.TryParse(spelled, out var named)
                    ? named == located.Designation
                    : spelled == located.Standard.Standard);
        }

        /// <summary>Says what is wrong with a quotation that is not the text of its requirement.</summary>
        /// <param name="quote">The quotation.</param>
        /// <param name="record">The requirement.</param>
        /// <returns>The explanation.</returns>
        private static string Difference(string? quote, RequirementRecord record)
        {
            if (string.IsNullOrWhiteSpace(quote))
            {
                return "The item does not quote the requirement.";
            }

            return record.Text.Length == 0
                ? "The source gives no text for this requirement, so there is nothing to quote."
                : "The quotation is not the text of the requirement.";
        }

        /// <summary>Warns about verdicts that only a project can give.</summary>
        /// <param name="count">How many items are said not to apply.</param>
        /// <returns>The warning, if there is one.</returns>
        private static IEnumerable<string> NotApplicable(int count)
        {
            if (count > 0)
            {
                yield return $"Requirements with the verdict not applicable: {count}. Only the tailoring of a project can say that, and no "
                    + "tailoring was checked.";
            }
        }

        /// <summary>The word before the number of a clause, where people write one.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A(?:sub-?clause|clause|annex|section)\s+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
        private static partial Regex ClauseWord();

        /// <summary>Finds what a review covers and answers from it.</summary>
        /// <typeparam name="T">What the query returns.</typeparam>
        /// <param name="scope">The scope.</param>
        /// <param name="answer">Answers from the standard and what is reviewed of it.</param>
        /// <returns>The answer, or the miss when the standard or a clause is not there.</returns>
        private QueryResult<T> InScope<T>(ReviewScope scope, Func<Located, Covered, QueryResult<T>> answer)
            where T : class
        {
            ArgumentNullException.ThrowIfNull(scope);

            if (scope.Kinds.Any(kind => !IsReviewed(kind)))
            {
                throw new ArgumentException("Definitions and deleted requirements are not reviewed.", nameof(scope));
            }

            var clauses = scope.Clauses.Select(ClauseNumber).Distinct().ToList();

            return this.InStandard(scope.Standard, scope.Issue, scope.Revision, scope.Edition, located =>
            {
                var requirements = this.RequirementsOf(located);

                // A clause that is not there would make the list shorter without anyone noticing.
                if (clauses.Find(clause => !requirements.Any(record => RequirementNumber.IsWithin(record.Clause, clause))) is { } unknown)
                {
                    return QueryResult<T>.Missed(this.NoClause(located, unknown), this.Ground(GroundingTier.Derived, located));
                }

                var within = requirements
                    .Where(record => clauses.Count == 0 || clauses.Exists(clause => RequirementNumber.IsWithin(record.Clause, clause)))
                    .ToList();
                var unplaced = clauses.Count == 0
                    ? []
                    : requirements.Where(record => record.Clause is null && IsAsked(record)).Select(record => record.SourceId).ToList();

                IEnumerable<string> warnings = Supersession(located);

                if (requirements.Count == 0)
                {
                    warnings = warnings.Append(NoRequirements(located));
                }

                if (unplaced.Count > 0)
                {
                    warnings = warnings.Append(
                        "The source gives no number for these requirements, so it is not known whether they are in the clauses under "
                        + $"review, and they are not in the list: {string.Join(", ", unplaced)}. Look them up by identifier.");
                }

                return answer(located, new Covered(
                    [.. within.Where(IsAsked)],
                    within.Count(record => record.Kind == RequirementKind.Deleted),
                    [.. warnings]));
            });

            bool IsAsked(RequirementRecord record) =>
                IsReviewed(record.Kind) && (scope.Kinds.Count == 0 || scope.Kinds.Contains(record.Kind));
        }

        /// <summary>What a review covers.</summary>
        /// <param name="Items">The requirements to review, in the order of the standard.</param>
        /// <param name="Deleted">How many placeholders of deleted requirements were left out.</param>
        /// <param name="Warnings">What the reader must know.</param>
        private sealed record Covered(IReadOnlyList<RequirementRecord> Items, int Deleted, IReadOnlyList<string> Warnings);
    }
}
