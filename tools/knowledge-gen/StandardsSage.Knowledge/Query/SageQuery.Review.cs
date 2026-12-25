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

        /// <inheritdoc/>
        public QueryResult<ChecklistAnswer> Checklist(ReviewScope scope, string? cursor = null, int limit = 50)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaximumPage);

            return this.InScope(scope, (located, covered) =>
            {
                if (!TryStart(cursor, located, covered, out var start))
                {
                    return QueryResult<ChecklistAnswer>.Missed(
                        new Miss(
                            MissReason.Cursor,
                            $"The cursor '{cursor}' is not of this checklist: the scope is another one, or the edition has changed "
                            + "since. Start again without a cursor.",
                            []),
                        this.Ground(GroundingTier.Derived, located));
                }

                var items = covered.Items.Skip(start).Take(limit).Select(record => new ChecklistItem
                {
                    Number = record.Number,
                    SourceId = record.SourceId,
                    Kind = record.Kind,
                    Text = record.Text,
                    Notes = record.Notes,
                    Status = record.Status,
                    Flags = record.Flags,
                }).ToList();
                var next = start + items.Count;

                return QueryResult<ChecklistAnswer>.Found(
                    new ChecklistAnswer
                    {
                        Standard = located.Standard.Designation,
                        Total = covered.Items.Count,
                        Deleted = covered.Deleted,
                        Position = items.Count == 0 ? 0 : start + 1,
                        Items = items,
                        NextCursor = next < covered.Items.Count ? CursorAt(next, located, covered) : null,
                        Warnings = covered.Warnings,
                        Copyright = located.Source.Copyright,
                    },
                    this.Ground(GroundingTier.Normative, located));
            });
        }

        /// <inheritdoc/>
        public QueryResult<ReviewCheck> VerifyReview(ReviewScope scope, IReadOnlyList<ReviewItem> items)
        {
            ArgumentNullException.ThrowIfNull(items);

            return this.InScope(scope, (located, covered) =>
            {
                var requirements = this.RequirementsOf(located);
                var numbered = requirements.ToLookup(record => record.Number, StringComparer.Ordinal);
                var reviewed = covered.Items.ToDictionary(record => record.SourceId, StringComparer.Ordinal);
                var verdicts = new Dictionary<string, (int Item, ReviewVerdict Verdict)>(StringComparer.Ordinal);
                var findings = new List<ReviewFinding>();

                for (var index = 0; index < items.Count; index++)
                {
                    var item = items[index];
                    var position = index + 1;

                    void Report(ReviewFindingKind kind, string message, string? stored = null) => findings.Add(new ReviewFinding
                    {
                        Kind = kind, Item = position, Requirement = item.Requirement, Message = message, StoredText = stored,
                    });

                    if (!IsOf(located, scope, item.Standard))
                    {
                        Report(
                            ReviewFindingKind.OtherStandard,
                            $"The item cites {item.Standard}, and the review is of {located.Designation.ToCitation()}.");

                        continue;
                    }

                    if (Problem(located, reviewed, requirements, numbered, item.Requirement, out var record) is { } problem)
                    {
                        Report(problem.Kind, problem.Message);

                        continue;
                    }

                    if (!verdicts.TryAdd(record!.SourceId, (position, item.Verdict)))
                    {
                        var first = verdicts[record.SourceId];

                        Report(
                            ReviewFindingKind.Duplicate,
                            $"Item {first.Item} already gives a verdict on this requirement, "
                            + (first.Verdict == item.Verdict ? "the same one." : "and a different one. The first is counted."));
                    }

                    if (TextForm.Comparison(item.Quote ?? string.Empty) != TextForm.Comparison(record.Text))
                    {
                        Report(ReviewFindingKind.QuoteDiffers, Difference(item.Quote, record), record.Text);
                    }
                }

                findings.AddRange(covered.Items.Where(record => !verdicts.ContainsKey(record.SourceId)).Select(record => new ReviewFinding
                {
                    Kind = ReviewFindingKind.Missing,
                    Item = null,
                    Requirement = record.Number is { } number && Live(numbered[number]).Count == 1 ? number : record.SourceId,
                    Message = "The review gives no verdict on this requirement.",
                }));

                var tally = Enum.GetValues<ReviewVerdict>().ToDictionary(
                    verdict => verdict, verdict => verdicts.Values.Count(given => given.Verdict == verdict));

                return QueryResult<ReviewCheck>.Found(
                    new ReviewCheck
                    {
                        Standard = located.Standard.Designation,
                        Total = covered.Items.Count,
                        Tally = tally,
                        Findings = findings,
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
        /// Writes the cursor of a page: where it starts, and a hash of that place, the edition, the standard and
        /// every item. A cursor of another list, or one that was changed, is thereby found out.
        /// </summary>
        /// <param name="start">How many items come before the page.</param>
        /// <param name="located">The standard.</param>
        /// <param name="covered">What is reviewed.</param>
        /// <returns>The cursor.</returns>
        private static string CursorAt(int start, Located located, Covered covered)
        {
            var position = start.ToString(CultureInfo.InvariantCulture);
            var hash = TextForm.Hash(string.Join(
                '\n',
                covered.Items.Select(record => $"{record.SourceId} {record.TextHash}")
                    .Prepend($"{position} {located.Edition} {located.Standard.Designation}")));

            return $"{position}-{hash[..CursorHash]}";
        }

        /// <summary>Reads where a page starts.</summary>
        /// <param name="cursor">The cursor; <c>null</c> or blank for the first page.</param>
        /// <param name="located">The standard.</param>
        /// <param name="covered">What is reviewed.</param>
        /// <param name="start">How many items come before the page.</param>
        /// <returns><c>false</c> when the cursor is not one of this checklist.</returns>
        private static bool TryStart(string? cursor, Located located, Covered covered, out int start)
        {
            start = 0;

            return string.IsNullOrWhiteSpace(cursor)
                || (int.TryParse(cursor.Split('-')[0], NumberStyles.AllowLeadingWhite, CultureInfo.InvariantCulture, out start)
                    && start < covered.Items.Count
                    && cursor.Trim() == CursorAt(start, located, covered));
        }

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

        /// <summary>Finds the requirement an item is about.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="reviewed">The requirements under review, by identifier.</param>
        /// <param name="requirements">The requirements of the standard.</param>
        /// <param name="numbered">The same, by number.</param>
        /// <param name="asked">The number or identifier in the item.</param>
        /// <param name="record">The requirement.</param>
        /// <returns>Why the item is about none that is under review, or <c>null</c>.</returns>
        private static (ReviewFindingKind Kind, string Message)? Problem(
            Located located,
            Dictionary<string, RequirementRecord> reviewed,
            IReadOnlyList<RequirementRecord> requirements,
            ILookup<string?, RequirementRecord> numbered,
            string asked,
            out RequirementRecord? record)
        {
            var name = TextForm.Stored(asked);
            var live = Live(numbered[name]);

            record = null;

            if (live.Count > 1)
            {
                return (
                    ReviewFindingKind.Ambiguous,
                    $"{live.Count} requirements have the number {name}. Name the one that is meant by its identifier: "
                    + $"{string.Join(", ", live.Select(other => other.SourceId))}.");
            }

            record = Preferred(numbered[name])
                ?? requirements.FirstOrDefault(other => other.SourceId == name);

            if (record is null)
            {
                return (ReviewFindingKind.Unknown, $"{located.Designation.ToCitation()} has no requirement {name}.");
            }

            if (record.Kind == RequirementKind.Deleted)
            {
                return (
                    ReviewFindingKind.Deleted,
                    $"This requirement was deleted in {located.Designation.ToCitation()}, so there is nothing to judge.");
            }

            return reviewed.ContainsKey(record.SourceId)
                ? null
                : (ReviewFindingKind.OutOfScope, "This requirement is not in the clauses or of the kinds under review.");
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
