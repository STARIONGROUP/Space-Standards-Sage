// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Answers questions from the installed editions.
    /// </summary>
    /// <remarks>
    /// <para>
    /// What is not found gives a <see cref="Miss"/> and no value. An answer never comes from another revision
    /// than the one asked for: a revision that is not there is a miss that names the ones that are.
    /// </para>
    /// <para>
    /// A <c>standard</c> argument is a standard without its issue (<c>ECSS-E-ST-10-02</c>), or with it
    /// (<c>ECSS-E-ST-10-02C Rev.1</c>), and then it means exactly that revision: <c>ECSS-E-ST-10-02C</c> is
    /// issue C before its first revision. When something is left open, the newest active revision that fits
    /// answers, or the newest superseded one when none is active; the answer says which it is.
    /// </para>
    /// </remarks>
    public interface ISageQuery
    {
        /// <summary>Tells which editions are installed, and what was generated for each.</summary>
        /// <returns>The editions.</returns>
        /// <exception cref="KnowledgeUnreadableException">The record of what is installed cannot be read.</exception>
        StatusAnswer Status();

        /// <summary>Lists the standards of an edition.</summary>
        /// <param name="branch">Only this branch, such as <c>E</c>; <c>null</c> for every one.</param>
        /// <param name="discipline">Only this discipline, such as <c>E-10</c>; <c>null</c> for every one.</param>
        /// <param name="status">Only this status; <c>null</c> for the active standards, as in a search.</param>
        /// <param name="edition">The edition; <c>null</c> for the default one.</param>
        /// <returns>
        /// The revisions, by standard and then from old to new. It is a miss when none is of the branch or
        /// discipline.
        /// </returns>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        QueryResult<IReadOnlyList<StandardRecord>> Standards(
            string? branch = null, string? discipline = null, SearchStatus? status = null, string? edition = null);

        /// <summary>Gives a standard with its outline.</summary>
        /// <param name="standard">The standard, with or without its issue and revision.</param>
        /// <param name="issue">The issue, such as <c>C</c>; <c>null</c> to leave it open.</param>
        /// <param name="revision">The revision, 0 for none; <c>null</c> to leave it open.</param>
        /// <param name="edition">The edition; <c>null</c> for the default one of the body.</param>
        /// <returns>The standard.</returns>
        /// <exception cref="ArgumentException"><paramref name="standard"/> is blank.</exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        QueryResult<StandardAnswer> Standard(
            string standard, string? issue = null, int? revision = null, string? edition = null);

        /// <summary>Gives one requirement.</summary>
        /// <param name="standard">The standard, with or without its issue and revision.</param>
        /// <param name="number">
        /// The number, such as <c>5.2.1a</c>, or the source's own identifier. When a deleted placeholder has the
        /// same number as a requirement, the requirement answers and a warning mentions the placeholder.
        /// </param>
        /// <param name="issue">The issue, such as <c>C</c>; <c>null</c> to leave it open.</param>
        /// <param name="revision">The revision, 0 for none; <c>null</c> to leave it open.</param>
        /// <param name="edition">The edition; <c>null</c> for the default one of the body.</param>
        /// <returns>The requirement.</returns>
        /// <exception cref="ArgumentException"><paramref name="standard"/> or <paramref name="number"/> is blank.</exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        QueryResult<RequirementAnswer> Requirement(
            string standard, string number, string? issue = null, int? revision = null, string? edition = null);

        /// <summary>Gives what the standards mean by a term.</summary>
        /// <param name="term">
        /// The term, or its abbreviation. A term with the same name answers, or else one that differs only in the form of its words.
        /// </param>
        /// <param name="standard">
        /// The standard whose meaning counts, with or without its issue and revision; <c>null</c> for every active standard.
        /// When it does not define the term itself, the standards answer whose terms it says apply to it.
        /// </param>
        /// <param name="issue">The issue, such as <c>C</c>; <c>null</c> to leave it open.</param>
        /// <param name="revision">The revision, 0 for none; <c>null</c> to leave it open.</param>
        /// <param name="edition">The edition; <c>null</c> for the default one.</param>
        /// <returns>
        /// The definitions. It is unavailable when no Word file was read that can have it, and a miss when the term is not
        /// defined.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="term"/> is blank.</exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        QueryResult<DefinitionsAnswer> Definition(
            string term, string? standard = null, string? issue = null, int? revision = null, string? edition = null);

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
        QueryResult<SearchAnswer> Search(string question, SearchFilter? filter = null, int limit = 10, string? edition = null);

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
        QueryResult<TopicAnswer> FindStandards(
            string topic, string? branch = null, string? discipline = null, int limit = 10, string? edition = null);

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
        QueryResult<ChecklistAnswer> Checklist(ReviewScope scope, string? cursor = null, int limit = 50);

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
        QueryResult<ReviewCheck> VerifyReview(ReviewScope scope, IReadOnlyList<ReviewItem> items);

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
        QueryResult<ComparisonAnswer> Compare(
            string from, string? to = null, string? cursor = null, int limit = 25, string? edition = null, string? fromEdition = null);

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
        QueryResult<EditionComparison> CompareEditions(string fromEdition, string? edition = null);

        /// <summary>Gives what a <c>standardssage://</c> address names.</summary>
        /// <param name="address">The address.</param>
        /// <param name="row">For a large table: the first row to give, counted from 1 after the headings.</param>
        /// <returns>
        /// What it names. A table or a definition is unavailable when no Word file of the standard was read.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="address"/> is blank, or <paramref name="row"/> is less than 1.
        /// </exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        QueryResult<ResolvedAddress> Resolve(string address, int row = 1);
    }
}
