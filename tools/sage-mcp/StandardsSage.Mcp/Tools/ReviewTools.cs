// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Diagnostics.CodeAnalysis;

    using ModelContextProtocol.Server;

    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// The tools a review starts and ends with. The review itself is the client's work.
    /// </summary>
    [McpServerToolType]
    public sealed class ReviewTools
    {
        /// <summary>What the argument with the clauses is for.</summary>
        private const string Clauses =
            "Only these clauses and annexes, each with its subclauses, such as [\"5.2\", \"A\"]. The whole standard when left out.";

        /// <summary>What the argument with the kinds is for.</summary>
        private const string Kinds = "Only these kinds. Every kind that can be reviewed when left out.";

        /// <summary>Answers the questions.</summary>
        private readonly ISageQuery query;

        /// <summary>Initializes a new instance of the <see cref="ReviewTools"/> class.</summary>
        /// <param name="query">Answers the questions.</param>
        public ReviewTools(ISageQuery query)
        {
            ArgumentNullException.ThrowIfNull(query);

            this.query = query;
        }

        /// <summary>Gives a page of the checklist.</summary>
        /// <param name="standard">The standard.</param>
        /// <param name="issue">The issue.</param>
        /// <param name="revision">The revision.</param>
        /// <param name="clauses">The clauses.</param>
        /// <param name="kinds">The kinds.</param>
        /// <param name="cursor">Where the page starts.</param>
        /// <param name="limit">How long the page is.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The page, as JSON.</returns>
        [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "They are the arguments of the tool.")]
        [McpServerTool(Name = "standardssage_checklist", Title = "Review checklist", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Gives every requirement of a standard, or of the clauses and annexes you name, in the order of the standard and with its "
            + "exact text: the basis of a review. It comes in pages: call it again with 'nextCursor' as 'cursor' and the same scope "
            + "until 'nextCursor' is null. 'total' is the number of requirements on all pages. A requirement with a flag is "
            + "incomplete or contradictory in the source, so the standard itself has to be read. 'symbolDifferences' says where the "
            + "text lost a symbol, such as an ohm that became a W. 'tables' has the tables and figures "
            + "that the items refer to by address, and 'missingTables' names those that are not here.")]
        public string Checklist(
            [Description(Describe.Standard)] string standard,
            [Description(Describe.Issue)] string? issue = null,
            [Description(Describe.Revision)] int? revision = null,
            [Description(Clauses)] IReadOnlyList<string>? clauses = null,
            [Description(Kinds)] IReadOnlyList<RequirementKind>? kinds = null,
            [Description("The 'nextCursor' of the page before. Leave it out for the first page.")] string? cursor = null,
            [Description("How many requirements a page has, from 1 to 200. Many clients cut off a page of more than 50.")] int limit = 50,
            [Description(Describe.Edition)] string? edition = null) =>
            Answer.Of(() => this.query.Checklist(Scope(standard, issue, revision, clauses, kinds, edition), cursor, limit));

        /// <summary>Checks a finished review.</summary>
        /// <param name="standard">The standard.</param>
        /// <param name="items">What the review says of each requirement.</param>
        /// <param name="issue">The issue.</param>
        /// <param name="revision">The revision.</param>
        /// <param name="clauses">The clauses.</param>
        /// <param name="kinds">The kinds.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>What is wrong, as JSON.</returns>
        [McpServerTool(Name = "standardssage_verify", Title = "Check a review", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Checks a finished review against its checklist: that every requirement in scope has one verdict, that each one cited "
            + "exists, and that each quotation is exact. 'findings' says what to correct, and 'tally' counts the verdicts. It does not "
            + "judge whether a verdict is right. Give the same scope as for standardssage_checklist, and all items of the review in "
            + "one call.")]
        public string Verify(
            [Description(Describe.Standard)] string standard,
            [Description(
                "One item for each requirement: 'requirement' is its number, or its source identifier when the number is missing or "
                + "shared; 'verdict'; 'quote' is its text as the review quotes it, without the notes, or null when it is not quoted; "
                + "'standard' only when the review cites another one.")] IReadOnlyList<ReviewItem> items,
            [Description(Describe.Issue)] string? issue = null,
            [Description(Describe.Revision)] int? revision = null,
            [Description(Clauses)] IReadOnlyList<string>? clauses = null,
            [Description(Kinds)] IReadOnlyList<RequirementKind>? kinds = null,
            [Description(Describe.Edition)] string? edition = null) =>
            Answer.Of(() => this.query.VerifyReview(Scope(standard, issue, revision, clauses, kinds, edition), items));

        /// <summary>Makes the scope of a review.</summary>
        /// <param name="standard">The standard.</param>
        /// <param name="issue">The issue.</param>
        /// <param name="revision">The revision.</param>
        /// <param name="clauses">The clauses.</param>
        /// <param name="kinds">The kinds.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The scope.</returns>
        private static ReviewScope Scope(
            string standard,
            string? issue,
            int? revision,
            IReadOnlyList<string>? clauses,
            IReadOnlyList<RequirementKind>? kinds,
            string? edition) => new()
            {
                Standard = standard,
                Issue = issue,
                Revision = revision,
                Clauses = clauses ?? [],
                Kinds = kinds ?? [],
                Edition = edition,
            };
    }
}
