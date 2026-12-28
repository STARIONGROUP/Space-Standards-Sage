// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tools
{
    using System;
    using System.ComponentModel;
    using System.Diagnostics.CodeAnalysis;

    using ModelContextProtocol;
    using ModelContextProtocol.Server;

    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// The tools that find and quote.
    /// </summary>
    [McpServerToolType]
    public sealed class StandardTools
    {
        /// <summary>Answers the questions.</summary>
        private readonly ISageQuery query;

        /// <summary>Initializes a new instance of the <see cref="StandardTools"/> class.</summary>
        /// <param name="query">Answers the questions.</param>
        public StandardTools(ISageQuery query)
        {
            ArgumentNullException.ThrowIfNull(query);

            this.query = query;
        }

        /// <summary>Lists the standards, or describes one.</summary>
        /// <param name="standard">The standard.</param>
        /// <param name="issue">The issue.</param>
        /// <param name="revision">The revision.</param>
        /// <param name="branch">The branch to list.</param>
        /// <param name="discipline">The discipline to list.</param>
        /// <param name="status">The status to list.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The standards or the standard, as JSON.</returns>
        [McpServerTool(Name = "standardssage_standard", Title = "Standards", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "With 'standard': that standard, whether it is in force and what supersedes it, how many terms it defines, and its clauses "
            + "and annexes with the title and the number of requirements of each. An annex often has the name of the document it defines. Without it: the "
            + "list of standards, limited by 'branch', 'discipline' and 'status'. A title is null when it is not known, such as when "
            + "the Word files are not imported; then find a standard by topic with standardssage_find.")]
        public string Standard(
            [Description(Describe.Standard + " Leave it out for the list.")] string? standard = null,
            [Description(Describe.Issue)] string? issue = null,
            [Description(Describe.Revision)] int? revision = null,
            [Description("For the list: only this branch, such as E.")] string? branch = null,
            [Description("For the list: only this discipline, such as E-10.")] string? discipline = null,
            [Description("For the list: the active standards (when left out), the superseded ones, or any.")] SearchStatus? status = null,
            [Description(Describe.Edition)] string? edition = null) =>
            string.IsNullOrWhiteSpace(standard)
                ? Answer.Of(() => this.query.Standards(branch, discipline, status, edition))
                : Answer.Of(() => this.query.Standard(standard, issue, revision, edition));

        /// <summary>Gives a requirement.</summary>
        /// <param name="standard">The standard.</param>
        /// <param name="number">The number.</param>
        /// <param name="issue">The issue.</param>
        /// <param name="revision">The revision.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The requirement, as JSON.</returns>
        [McpServerTool(Name = "standardssage_lookup", Title = "Requirement", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Gives one requirement: its exact text and notes, its citation and copyright notice, whether its standard is in force, and "
            + "what it refers to. 'tables' has the tables and figures it refers to, and the 'warnings' name those that are not here. "
            + "Use it before you quote a requirement. When it is not found, the 'miss' says what is near.")]
        public string Lookup(
            [Description(Describe.Standard)] string standard,
            [Description("The number, such as 5.2.1a, or the identifier the source gives it, such as ECSS-E-ST-10-02_0750290.")] string number,
            [Description(Describe.Issue)] string? issue = null,
            [Description(Describe.Revision)] int? revision = null,
            [Description(Describe.Edition)] string? edition = null) =>
            Answer.Of(() => this.query.Requirement(standard, number, issue, revision, edition));

        /// <summary>Gives what the standards mean by a term.</summary>
        /// <param name="term">The term.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="issue">The issue.</param>
        /// <param name="revision">The revision.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The definitions, as JSON.</returns>
        [McpServerTool(Name = "standardssage_term", Title = "Definition", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Gives what the standards mean by a term: the exact definition with its notes, citation and copyright notice. Without "
            + "'standard' every active standard that defines the term answers, the ECSS glossary first; they can differ, each for its own "
            + "subject. With it: the definition that counts in that standard, which can be that of another one whose terms it applies; the "
            + "'warnings' say so. When a term is not found, the 'miss' has the terms that are near and says which standards define it.")]
        public string Definition(
            [Description("The term or its abbreviation, such as: verification level.")] string term,
            [Description(Describe.Standard + " Leave it out for the meaning in every standard.")] string? standard = null,
            [Description(Describe.Issue)] string? issue = null,
            [Description(Describe.Revision)] int? revision = null,
            [Description(Describe.Edition)] string? edition = null) =>
            Answer.Of(() => this.query.Definition(term, standard, issue, revision, edition));

        /// <summary>Searches requirements.</summary>
        /// <param name="text">The words.</param>
        /// <param name="standard">Only this standard.</param>
        /// <param name="branch">Only this branch.</param>
        /// <param name="discipline">Only this discipline.</param>
        /// <param name="kind">Only this kind.</param>
        /// <param name="status">Only this status.</param>
        /// <param name="limit">How many hits.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The hits, as JSON.</returns>
        [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "They are the arguments of the tool.")]
        [McpServerTool(Name = "standardssage_search", Title = "Search requirements", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Finds requirements, tables, figures and definitions by topic, best first. It matches words, not meaning: use the terms a standard would use, and search "
            + "again with synonyms before you conclude that there is nothing. The titles above a requirement count too, so the name of "
            + "a document finds the annex that defines it. 'coverage' says when the hits are weak or there are "
            + "none, and 'unmatched' which abbreviations and standards were not found. The hits are not a complete list; for that "
            + "use standardssage_checklist. An excerpt can be shortened: read the requirement with standardssage_lookup, or the "
            + "table or definition with standardssage_resolve, before you quote it. 'previous' and 'next' are the requirements beside it in "
            + "the same clause: read them too when it does not make sense alone. 'withoutTables' counts the searched standards whose "
            + "tables and definitions are not known here.")]
        public string Search(
            [Description("The words to look for, such as: verification by test of flight equipment.")] string text,
            [Description("Only this standard, such as ECSS-E-ST-10-02.")] string? standard = null,
            [Description("Only this branch, such as E.")] string? branch = null,
            [Description("Only this discipline, such as E-10.")] string? discipline = null,
            [Description("Only this kind.")] RequirementKind? kind = null,
            [Description("The standards to search: the active ones (when left out), the superseded ones, or any. Not together with 'standard'.")] SearchStatus? status = null,
            [Description("How many hits to give, from 1 to 50.")] int limit = 10,
            [Description(Describe.Edition)] string? edition = null) =>
            Answer.Of(() => this.query.Search(
                text,
                new SearchFilter { Standard = standard, Branch = branch, Discipline = discipline, Kind = kind, Status = status },
                limit,
                edition));

        /// <summary>Finds the standards that deal with a topic.</summary>
        /// <param name="topic">The words.</param>
        /// <param name="branch">Only this branch.</param>
        /// <param name="discipline">Only this discipline.</param>
        /// <param name="limit">How many standards.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The standards, as JSON.</returns>
        [McpServerTool(Name = "standardssage_find", Title = "Find standards", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Finds the standards in force that deal with a topic, best first, each with the clauses that write most about it. Use it to "
            + "answer which standards deal with something, or to choose what to review against. A standard that is listed treats the topic; "
            + "that does not make it applicable to a project, which the project decides. It matches words, not meaning: use the terms a "
            + "standard would use, and try synonyms too. The last ones can mention the topic only in passing: 'matched' has the words that "
            + "were found, and the titles tell what a clause is about. It gives no text of requirements: find those with "
            + "standardssage_search and 'standard'.")]
        public string Find(
            [Description("The words to look for, such as: fracture control. A few words work best.")] string topic,
            [Description("Only this branch, such as E.")] string? branch = null,
            [Description("Only this discipline, such as E-10.")] string? discipline = null,
            [Description("How many standards to give, from 1 to 50.")] int limit = 10,
            [Description(Describe.Edition)] string? edition = null) =>
            Answer.Of(() => this.query.FindStandards(topic, branch, discipline, limit, edition));

        /// <summary>Compares two revisions of a standard, one revision in two editions, or two editions.</summary>
        /// <param name="from">The older revision; <c>null</c> to compare two editions as a whole.</param>
        /// <param name="to">The newer revision.</param>
        /// <param name="cursor">Where the page starts.</param>
        /// <param name="limit">How many differences it has.</param>
        /// <param name="edition">The edition; of two, the newer one.</param>
        /// <param name="fromEdition">The older edition.</param>
        /// <returns>What differs, as JSON.</returns>
        [McpServerTool(Name = "standardssage_compare", Title = "Compare revisions or editions", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Gives what changed between two revisions of a standard: the counts, and in pages each requirement that differs, with both texts. "
            + "'differences' says what: added, removed, renumbered, text, notes, kind, or marked-only when the source calls it a "
            + "normative change or deleted and nothing differs here. 'change' is what the source itself says of the newer revision; where the two disagree, give both. "
            + "The text of a deleted placeholder can say where a requirement went. With 'pairedBy' wording, that both are the same "
            + "requirement is an inference. For all changes ask for 'nextCursor' until it is null; for a summary the counts and the "
            + "warnings can do. Tables, figures and definitions are not compared. "
            + "With 'fromEdition' it compares two installed editions. With 'from' too: the published text of the revision it names. Without an "
            + "issue it is the one in force in each edition, and those can be two revisions: see 'from' and 'to' of the answer. "
            + "Without 'from': which standards were added, removed or superseded, or have requirements that differ, with counts and no text.")]
        public string Compare(
            [Description("The older revision, such as ECSS-E-ST-10-02C. Leave it out only to compare two editions as a whole.")] string? from = null,
            [Description(
                "The newer revision, such as \"ECSS-E-ST-10-02C Rev.1\". When left out: the one in force, and with 'fromEdition' what 'from' names in the newer edition.")] string? to = null,
            [Description("The 'nextCursor' of the page before. Leave it out for the first page.")] string? cursor = null,
            [Description("How many differences a page has, from 1 to 200. Without 'from' there are no pages, and it does nothing.")] int limit = 25,
            [Description("The installed edition to answer from, such as ecss-2026-02-03; of two editions the newer one. The default one when left out.")] string? edition = null,
            [Description("The older edition, such as ecss-2025-11-01, to compare it with 'edition'.")] string? fromEdition = null) =>
            string.IsNullOrWhiteSpace(from)
                ? Answer.Of(() => this.query.CompareEditions(OlderEdition(to, cursor, fromEdition), edition))
                : Answer.Of(() => this.query.Compare(from, to, cursor, limit, edition, fromEdition));

        /// <summary>Gives what an address names.</summary>
        /// <param name="address">The address.</param>
        /// <param name="row">The first row of a large table.</param>
        /// <returns>What it names, as JSON.</returns>
        [McpServerTool(Name = "standardssage_resolve", Title = "Read an address", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Gives what a standardssage:// address names: a standard, a requirement, a clause, a definition, or a table or figure. Use it to "
            + "read a table or definition that a search found, or the rest of a large table: ask for 'nextRow' until it is null.")]
        public string Resolve(
            [Description("The address, as another answer gives it, such as standardssage://ecss-2026-02-03/ECSS-E-ST-10-02C-Rev.1/table/5-1.")] string address,
            [Description("For a large table: the first row to give, from 1. Take 'nextRow' of the part before.")] int row = 1) =>
            Answer.Of(() => this.query.Resolve(address, row));

        /// <summary>Checks the arguments of a comparison without a standard.</summary>
        /// <param name="to">The newer revision, which must not be there.</param>
        /// <param name="cursor">Where the page starts, which must not be there.</param>
        /// <param name="fromEdition">The older edition.</param>
        /// <returns>The older edition.</returns>
        /// <exception cref="McpException">It is not clear what to compare.</exception>
        private static string OlderEdition(string? to, string? cursor, string? fromEdition)
        {
            if (!string.IsNullOrWhiteSpace(to) || !string.IsNullOrWhiteSpace(cursor))
            {
                throw new McpException("Give the older revision as 'from'. Without it two editions are compared as a whole, which has no 'to' and no pages.");
            }

            return string.IsNullOrWhiteSpace(fromEdition)
                ? throw new McpException(
                    "Give 'from', the older revision of a standard, or 'fromEdition', the older of two editions to compare as a whole.")
                : fromEdition;
        }
    }
}
