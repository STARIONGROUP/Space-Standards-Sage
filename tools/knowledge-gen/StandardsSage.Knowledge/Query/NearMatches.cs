// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Finds what comes near to a name or number that is not there.
    /// </summary>
    internal static partial class NearMatches
    {
        /// <summary>How many standards are suggested.</summary>
        private const int MaximumStandards = 5;

        /// <summary>How many numbers or terms are suggested.</summary>
        private const int MaximumNumbers = 10;

        /// <summary>How many characters a suggested standard can differ in.</summary>
        private const int MaximumDistance = 3;

        /// <summary>The standards whose name looks like the one asked for.</summary>
        /// <param name="standards">The standards, without their issue.</param>
        /// <param name="asked">What was asked for, in capitals; it can have an issue and revision.</param>
        /// <returns>The names, nearest first.</returns>
        public static IReadOnlyList<string> Standards(IEnumerable<string> standards, string asked)
        {
            var name = IssuePart().Replace(asked, string.Empty);

            return
            [
                .. standards
                    .Distinct(StringComparer.Ordinal)
                    .Select(standard => (
                        Name: standard,
                        Distance: name.Length > MaximumDistance && standard.Contains(name, StringComparison.Ordinal)
                            ? 0
                            : Distance(standard, name)))
                    .Where(candidate => candidate.Distance <= MaximumDistance)
                    .OrderBy(candidate => candidate.Distance)
                    .ThenBy(candidate => candidate.Name, StringComparer.Ordinal)
                    .Select(candidate => candidate.Name)
                    .Take(MaximumStandards),
            ];
        }

        /// <summary>
        /// The requirement numbers that differ from the one asked for only in how they are written, or else
        /// the nearest in the same clause, or in the clause above it when there is no such clause.
        /// </summary>
        /// <param name="numbers">The numbers that exist.</param>
        /// <param name="asked">The number asked for.</param>
        /// <returns>The numbers, in the order of the standard.</returns>
        public static IReadOnlyList<string> Numbers(IReadOnlyCollection<string> numbers, string asked)
        {
            var key = Key(asked);
            var same = numbers.Where(number => Key(number) == key).Order(NumberOrder.Instance).ToList();

            return same.Count > 0
                ? same
                : Nearest(numbers, asked, RequirementNumber.ClauseOf, RequirementNumber.ClauseOf(asked));
        }

        /// <summary>The nearest clauses under the same main clause.</summary>
        /// <param name="clauses">The clauses that exist.</param>
        /// <param name="asked">The clause asked for.</param>
        /// <returns>The clauses, in the order of the standard.</returns>
        public static IReadOnlyList<string> Clauses(IReadOnlyCollection<string> clauses, string asked) =>
            Nearest(clauses, asked, clause => clause, RequirementNumber.ParentOf(asked));

        /// <summary>
        /// The terms that come near: those with all the words asked for, those that are spelled nearly the same, and then those
        /// with any of the words.
        /// </summary>
        /// <param name="terms">The terms that are defined.</param>
        /// <param name="asked">The term asked for.</param>
        /// <returns>The terms, nearest first.</returns>
        public static IReadOnlyList<string> Terms(IEnumerable<string> terms, string asked)
        {
            const int AllWords = 0;
            const int Spelling = 1;
            const int AnyWord = 2;

            var key = DefinedTerm.Key(asked);
            var words = DefinedTerm.WordsOf(asked).Split(' ', StringSplitOptions.RemoveEmptyEntries);

            return
            [
                .. terms
                    .DistinctBy(DefinedTerm.Key)
                    .Select(term => (Term: term, Nearness: NearnessOf(term)))
                    .Where(candidate => candidate.Nearness is not null)
                    .OrderBy(candidate => candidate.Nearness)
                    .ThenBy(candidate => candidate.Term.Length)
                    .ThenBy(candidate => candidate.Term, StringComparer.Ordinal)
                    .Select(candidate => candidate.Term)
                    .Take(MaximumNumbers),
            ];

            int? NearnessOf(string term)
            {
                var held = DefinedTerm.WordsOf(term).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var shared = words.Count(held.Contains);

                if (shared > 0 && shared == words.Length)
                {
                    return AllWords;
                }

                // A short term is near to too many others.
                if (Distance(DefinedTerm.Key(term), key) <= Math.Min(MaximumDistance, key.Length / MaximumDistance))
                {
                    return Spelling;
                }

                return shared > 0 ? AnyWord : null;
            }
        }

        /// <summary>The nearest numbers in the smallest clause that has any.</summary>
        /// <param name="numbers">The numbers that exist.</param>
        /// <param name="asked">The number asked for.</param>
        /// <param name="clauseOf">Gives the clause of a number.</param>
        /// <param name="clause">The clause to start in.</param>
        /// <returns>The numbers, in the order of the standard.</returns>
        private static IReadOnlyList<string> Nearest(
            IReadOnlyCollection<string> numbers, string asked, Func<string, string?> clauseOf, string? clause)
        {
            for (; clause is not null; clause = RequirementNumber.ParentOf(clause))
            {
                var within = numbers
                    .Where(number => RequirementNumber.IsWithin(clauseOf(number), clause))
                    .Order(NumberOrder.Instance)
                    .ToList();

                if (within.Count > 0)
                {
                    var before = within.Count(number => NumberOrder.Instance.Compare(number, asked) < 0);
                    var first = Math.Clamp(before - (MaximumNumbers / 2), 0, Math.Max(0, within.Count - MaximumNumbers));

                    return within.GetRange(first, Math.Min(MaximumNumbers, within.Count));
                }
            }

            return [];
        }

        /// <summary>
        /// A number without what people leave out or add: spaces, brackets, the dot before the letter, the
        /// clause an annex number holds in angle brackets, and capitals.
        /// </summary>
        /// <param name="number">The number.</param>
        /// <returns>The key.</returns>
        private static string Key(string number) => Noise().Replace(number.ToLowerInvariant(), string.Empty);

        /// <summary>How many characters must be added, removed or replaced to turn one text into another.</summary>
        /// <param name="one">The one.</param>
        /// <param name="other">The other.</param>
        /// <returns>The Levenshtein distance.</returns>
        private static int Distance(string one, string other)
        {
            var row = Enumerable.Range(0, other.Length + 1).ToArray();

            for (var left = 1; left <= one.Length; left++)
            {
                var diagonal = row[0];
                row[0] = left;

                for (var right = 1; right <= other.Length; right++)
                {
                    var replaced = diagonal + (one[left - 1] == other[right - 1] ? 0 : 1);
                    diagonal = row[right];
                    row[right] = Math.Min(replaced, Math.Min(row[right], row[right - 1]) + 1);
                }
            }

            return row[^1];
        }

        /// <summary>The issue, revision and corrigendum at the end of a standard.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"(?<=[0-9])[A-Z]?(?:-Rev\..*|-Corr\..*)?\z", RegexOptions.CultureInvariant)]
        private static partial Regex IssuePart();

        /// <summary>What <see cref="Key"/> leaves out.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"<[^>]*>|[\s()]|\.(?=\s*[a-z])", RegexOptions.CultureInvariant)]
        private static partial Regex Noise();
    }
}
