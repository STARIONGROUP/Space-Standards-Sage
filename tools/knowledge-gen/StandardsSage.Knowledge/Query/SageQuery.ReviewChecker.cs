// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using StandardsSage.Knowledge.Records;

    /// <content>
    /// The check of the items of a finished review.
    /// </content>
    public sealed partial class SageQuery
    {
        /// <summary>
        /// Goes through the items of one review, and keeps the verdicts and what is wrong.
        /// </summary>
        private sealed class ReviewChecker
        {
            /// <summary>The standard under review.</summary>
            private readonly Located located;

            /// <summary>The scope, as it was asked for.</summary>
            private readonly ReviewScope scope;

            /// <summary>The requirements under review, in the order of the standard.</summary>
            private readonly IReadOnlyList<RequirementRecord> reviewed;

            /// <summary>The identifiers of the requirements under review.</summary>
            private readonly HashSet<string> reviewedIds;

            /// <summary>Every record of the standard, by number.</summary>
            private readonly ILookup<string?, RequirementRecord> numbered;

            /// <summary>Every record of the standard, by identifier.</summary>
            private readonly ILookup<string, RequirementRecord> identified;

            /// <summary>The first verdict on each requirement, by identifier, with the position of its item.</summary>
            private readonly Dictionary<string, (int Position, ReviewVerdict Verdict)> verdicts = new(StringComparer.Ordinal);

            /// <summary>What is wrong with the items.</summary>
            private readonly List<ReviewFinding> findings = [];

            /// <summary>Initializes a new instance of the <see cref="ReviewChecker"/> class.</summary>
            /// <param name="located">The standard under review.</param>
            /// <param name="scope">The scope, as it was asked for.</param>
            /// <param name="reviewed">The requirements under review.</param>
            /// <param name="requirements">Every record of the standard.</param>
            public ReviewChecker(
                Located located,
                ReviewScope scope,
                IReadOnlyList<RequirementRecord> reviewed,
                IReadOnlyList<RequirementRecord> requirements)
            {
                this.located = located;
                this.scope = scope;
                this.reviewed = reviewed;
                this.reviewedIds = reviewed.Select(record => record.SourceId).ToHashSet(StringComparer.Ordinal);
                this.numbered = requirements.ToLookup(record => record.Number, StringComparer.Ordinal);
                this.identified = requirements.ToLookup(record => record.SourceId, StringComparer.Ordinal);
            }

            /// <summary>Counts how many requirements have each verdict.</summary>
            /// <returns>The count for every verdict.</returns>
            public IReadOnlyDictionary<ReviewVerdict, int> Tally() => Enum.GetValues<ReviewVerdict>().ToDictionary(
                verdict => verdict, verdict => this.verdicts.Values.Count(given => given.Verdict == verdict));

            /// <summary>Lists what is wrong with the items, and then the requirements that have no verdict.</summary>
            /// <returns>The findings.</returns>
            public IReadOnlyList<ReviewFinding> Findings() =>
            [
                .. this.findings,
                .. this.reviewed.Where(record => !this.verdicts.ContainsKey(record.SourceId)).Select(record => new ReviewFinding
                {
                    Kind = ReviewFindingKind.Missing,
                    Item = null,
                    Requirement = this.NameOf(record),
                    Message = "The review gives no verdict on this requirement.",
                }),
            ];

            /// <summary>Checks the next item.</summary>
            /// <param name="item">The item.</param>
            /// <param name="position">Its position in the review, from 1.</param>
            public void Check(ReviewItem item, int position)
            {
                if (!IsOf(this.located, this.scope, item.Standard))
                {
                    this.Report(
                        item,
                        position,
                        ReviewFindingKind.OtherStandard,
                        $"The item cites {item.Standard}, and the review is of {this.located.Designation.ToCitation()}.");
                }
                else if (this.Find(item, position) is { } record)
                {
                    this.CheckVerdict(item, position, record);
                    this.CheckQuote(item, position, record);
                }
            }

            /// <summary>Finds the requirement an item is about, and reports when it is about none that is under review.</summary>
            /// <param name="item">The item.</param>
            /// <param name="position">Its position.</param>
            /// <returns>The requirement, or <c>null</c>.</returns>
            private RequirementRecord? Find(ReviewItem item, int position)
            {
                var name = TextForm.Stored(item.Requirement);
                var live = Live(this.numbered[name]);
                var record = Preferred(this.numbered[name]) ?? this.identified[name].FirstOrDefault();

                if (live.Count > 1)
                {
                    this.Report(
                        item,
                        position,
                        ReviewFindingKind.Ambiguous,
                        $"{live.Count} requirements have the number {name}. Name the one that is meant by its identifier: "
                        + $"{string.Join(", ", live.Select(other => other.SourceId))}.");
                }
                else if (record is null)
                {
                    this.Report(
                        item, position, ReviewFindingKind.Unknown, $"{this.located.Designation.ToCitation()} has no requirement {name}.");
                }
                else if (record.Kind == RequirementKind.Deleted)
                {
                    this.Report(
                        item,
                        position,
                        ReviewFindingKind.Deleted,
                        $"This requirement was deleted in {this.located.Designation.ToCitation()}, so there is nothing to judge.");
                }
                else if (!this.reviewedIds.Contains(record.SourceId))
                {
                    this.Report(
                        item,
                        position,
                        ReviewFindingKind.OutOfScope,
                        "This requirement is not in the clauses or of the kinds under review.");
                }
                else
                {
                    return record;
                }

                return null;
            }

            /// <summary>Keeps the verdict of an item, or reports that there is one already.</summary>
            /// <param name="item">The item.</param>
            /// <param name="position">Its position.</param>
            /// <param name="record">The requirement it is about.</param>
            private void CheckVerdict(ReviewItem item, int position, RequirementRecord record)
            {
                if (this.verdicts.TryAdd(record.SourceId, (position, item.Verdict)))
                {
                    return;
                }

                var first = this.verdicts[record.SourceId];

                this.Report(
                    item,
                    position,
                    ReviewFindingKind.Duplicate,
                    $"Item {first.Position} already gives a verdict on this requirement, "
                    + (first.Verdict == item.Verdict ? "the same one." : "and a different one. The first is counted."));
            }

            /// <summary>Compares the quotation of an item with the text of the requirement.</summary>
            /// <param name="item">The item.</param>
            /// <param name="position">Its position.</param>
            /// <param name="record">The requirement it is about.</param>
            private void CheckQuote(ReviewItem item, int position, RequirementRecord record)
            {
                if (TextForm.Comparison(item.Quote ?? string.Empty) != TextForm.Comparison(record.Text))
                {
                    this.Report(item, position, ReviewFindingKind.QuoteDiffers, Difference(item.Quote, record), record.Text);
                }
            }

            /// <summary>Names a requirement: by its number, when no other one has it.</summary>
            /// <param name="record">The requirement.</param>
            /// <returns>The number or the identifier.</returns>
            private string NameOf(RequirementRecord record) =>
                record.Number is { } number && Live(this.numbered[number]).Count == 1 ? number : record.SourceId;

            /// <summary>Keeps a finding on an item.</summary>
            /// <param name="item">The item.</param>
            /// <param name="position">Its position.</param>
            /// <param name="kind">What is wrong.</param>
            /// <param name="message">The explanation.</param>
            /// <param name="stored">The text that should have been quoted, for a quotation that differs.</param>
            private void Report(ReviewItem item, int position, ReviewFindingKind kind, string message, string? stored = null) =>
                this.findings.Add(new ReviewFinding
                {
                    Kind = kind,
                    Item = position,
                    Requirement = item.Requirement,
                    Message = message,
                    StoredText = stored,
                });
        }
    }
}
