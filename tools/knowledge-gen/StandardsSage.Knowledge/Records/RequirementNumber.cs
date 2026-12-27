// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System;
    using System.Collections.Generic;
    using System.Text.RegularExpressions;

    /// <summary>
    /// What the number of a requirement tells.
    /// </summary>
    public static partial class RequirementNumber
    {
        /// <summary>The clause or annex a requirement sits in.</summary>
        /// <param name="number">The number, such as <c>5.2.1a</c> or <c>A.2.1&lt;5.2&gt;a</c>.</param>
        /// <returns>
        /// The clause, such as <c>5.2.1</c> or <c>A.2.1</c>; <c>null</c> when there is no number, or it does
        /// not start with one of a clause.
        /// </returns>
        public static string? ClauseOf(string? number) =>
            ClausePart().Match(number ?? string.Empty) is { Success: true } match ? match.Value : null;

        /// <summary>The clause a clause is a direct part of.</summary>
        /// <param name="clause">The clause, such as <c>5.2.1</c>.</param>
        /// <returns>The clause above it, such as <c>5.2</c>; <c>null</c> for a main clause or an annex.</returns>
        public static string? ParentOf(string clause)
        {
            ArgumentNullException.ThrowIfNull(clause);

            return clause.LastIndexOf('.') is > 0 and var dot ? clause[..dot] : null;
        }

        /// <summary>The clauses and annexes that hold requirements, and those above them.</summary>
        /// <param name="requirements">The requirements of a standard, with the placeholders of deleted ones.</param>
        /// <returns>Their numbers, in the order of the standard.</returns>
        public static IReadOnlyList<string> ClausesOf(IEnumerable<RequirementRecord> requirements)
        {
            ArgumentNullException.ThrowIfNull(requirements);

            var clauses = new SortedSet<string>(NumberOrder.Instance);

            foreach (var own in requirements.Select(requirement => requirement.Clause))
            {
                for (var clause = own; clause is not null && clauses.Add(clause); clause = ParentOf(clause))
                {
                    // Adding it is all there is to do. One that is there already has those above it too.
                }
            }

            return [.. clauses];
        }

        /// <summary>Whether a clause is another one or a part of it. A clause always includes its subclauses.</summary>
        /// <param name="clause">The clause, or <c>null</c> for a requirement that has none.</param>
        /// <param name="other">The clause it can be in.</param>
        /// <returns><c>true</c> when <paramref name="clause"/> is in <paramref name="other"/>.</returns>
        public static bool IsWithin(string? clause, string other)
        {
            ArgumentNullException.ThrowIfNull(other);

            return clause is not null
                && clause.StartsWith(other, StringComparison.Ordinal)
                && (clause.Length == other.Length || clause[other.Length] == '.');
        }

        /// <summary>
        /// The clause at the start of a number. What follows is the letter of the requirement, the clause of
        /// the document an annex describes, or an item. A few numbers have a stray dot there.
        /// </summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A(?:[A-Z]|[0-9]+)(?:\.[0-9]+)*(?![A-Z0-9])", RegexOptions.CultureInvariant)]
        private static partial Regex ClausePart();
    }
}
