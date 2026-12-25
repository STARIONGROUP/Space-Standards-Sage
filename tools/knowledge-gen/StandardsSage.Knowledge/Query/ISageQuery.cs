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
        /// <summary>Lists the standards of an edition.</summary>
        /// <param name="edition">The edition; <c>null</c> for the default one.</param>
        /// <returns>Every revision of every standard, by standard and then from old to new.</returns>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        QueryResult<IReadOnlyList<StandardRecord>> Standards(string? edition = null);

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

        /// <summary>Gives what a <c>standardssage://</c> address names.</summary>
        /// <param name="address">The address.</param>
        /// <returns>What it names. A definition or a table is unavailable: nothing generates those yet.</returns>
        /// <exception cref="ArgumentException"><paramref name="address"/> is blank.</exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        QueryResult<ResolvedAddress> Resolve(string address);
    }
}
