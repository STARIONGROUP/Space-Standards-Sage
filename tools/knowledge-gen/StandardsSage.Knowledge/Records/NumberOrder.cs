// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// The order of clause and requirement numbers in a standard: by value rather than by character, the
    /// requirements of a clause before its subclauses, and the annexes last.
    /// </summary>
    internal sealed partial class NumberOrder : IComparer<string>
    {
        /// <summary>The one instance.</summary>
        public static readonly NumberOrder Instance = new();

        /// <summary>Initializes a new instance of the <see cref="NumberOrder"/> class.</summary>
        private NumberOrder()
        {
        }

        /// <summary>Compares two numbers.</summary>
        /// <param name="x">The one.</param>
        /// <param name="y">The other.</param>
        /// <returns>
        /// Less than zero when <paramref name="x"/> comes first, more than zero when <paramref name="y"/> does, and zero when
        /// they are the same.
        /// </returns>
        public int Compare(string? x, string? y)
        {
            var parts = Parts(x).Zip(Parts(y), ComparePart).FirstOrDefault(result => result != 0);

            // The shorter of two numbers that start the same comes first; a last look at the characters keeps
            // two different numbers from being equal.
            return parts != 0 ? parts
                : Parts(x).Count.CompareTo(Parts(y).Count) is not 0 and var length ? length
                : string.CompareOrdinal(x, y);
        }

        /// <summary>The parts of a number that order it.</summary>
        /// <param name="number">The number.</param>
        /// <returns>The runs of digits and of letters.</returns>
        private static List<string> Parts(string? number) =>
            [.. Part().Matches(number ?? string.Empty).Select(match => match.Value)];

        /// <summary>Compares two parts.</summary>
        /// <param name="one">The one.</param>
        /// <param name="other">The other.</param>
        /// <returns>Less than zero when <paramref name="one"/> comes first.</returns>
        private static int ComparePart(string one, string other)
        {
            static int Rank(string part) => char.IsAsciiLetterLower(part[0]) ? 0 : char.IsAsciiDigit(part[0]) ? 1 : 2;

            var (left, right) = char.IsAsciiDigit(one[0]) && char.IsAsciiDigit(other[0])
                ? (one.TrimStart('0'), other.TrimStart('0'))
                : (one, other);

            // The longer of two values is the larger one, and after "z" comes "aa".
            return Rank(one).CompareTo(Rank(other)) is not 0 and var rank ? rank
                : left.Length.CompareTo(right.Length) is not 0 and var length ? length
                : string.CompareOrdinal(left, right);
        }

        /// <summary>A run of digits, of small letters or of capitals.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex("[0-9]+|[a-z]+|[A-Z]+", RegexOptions.CultureInvariant)]
        private static partial Regex Part();
    }
}
