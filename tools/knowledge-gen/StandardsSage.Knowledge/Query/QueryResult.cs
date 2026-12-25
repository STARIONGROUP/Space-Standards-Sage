// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    /// <summary>
    /// The result of a query. It holds exactly one of <see cref="Value"/>, <see cref="Miss"/> and
    /// <see cref="Unavailable"/>, so a query that misses never comes with a value.
    /// </summary>
    /// <typeparam name="T">What the query returns.</typeparam>
    public sealed record QueryResult<T>
        where T : class
    {
        /// <summary>Initializes a new instance of the <see cref="QueryResult{T}"/> class.</summary>
        /// <param name="value">The answer.</param>
        /// <param name="miss">What was not found.</param>
        /// <param name="unavailable">Why the answer cannot be given.</param>
        /// <param name="grounding">Where the result comes from.</param>
        private QueryResult(T? value, Miss? miss, string? unavailable, Grounding? grounding)
        {
            this.Value = value;
            this.Miss = miss;
            this.Unavailable = unavailable;
            this.Grounding = grounding;
        }

        /// <summary>Gets the answer; <c>null</c> when there is none.</summary>
        public T? Value { get; }

        /// <summary>Gets what was not found; <c>null</c> when it was.</summary>
        public Miss? Miss { get; }

        /// <summary>
        /// Gets why the answer cannot be given although the question is a good one: it would come from a file
        /// that was not generated.
        /// </summary>
        public string? Unavailable { get; }

        /// <summary>
        /// Gets where the result comes from. On a miss it is the file that was searched, or <c>null</c> when
        /// nothing was read.
        /// </summary>
        public Grounding? Grounding { get; }

        /// <summary>Makes the result of a query that found its answer.</summary>
        /// <param name="value">The answer.</param>
        /// <param name="grounding">Where it comes from.</param>
        /// <returns>The result.</returns>
        internal static QueryResult<T> Found(T value, Grounding grounding) => new(value, null, null, grounding);

        /// <summary>Makes the result of a query that did not find what it was asked for.</summary>
        /// <param name="miss">What was not found.</param>
        /// <param name="grounding">The file that was searched, if any was.</param>
        /// <returns>The result.</returns>
        internal static QueryResult<T> Missed(Miss miss, Grounding? grounding) => new(null, miss, null, grounding);

        /// <summary>Makes the result of a query whose answer was not generated.</summary>
        /// <param name="reason">Why, fit to show a user as it is.</param>
        /// <returns>The result.</returns>
        internal static QueryResult<T> NotGenerated(string reason) => new(null, null, reason, null);
    }
}
