// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System;
    using System.Globalization;
    using System.Text.RegularExpressions;

    /// <summary>
    /// The number of a table or a figure, such as <c>5-1</c> or <c>A-2</c>.
    /// </summary>
    public static partial class TableNumber
    {
        /// <summary>A number, in the ways the standards print it.</summary>
        internal const string Pattern = @"(?:[A-Z][-.\u2010-\u2013])?[0-9]+(?:[-.\u2010-\u2013][0-9]+)*";

        /// <summary>Writes a number in one way: with ordinary hyphens, and no dots.</summary>
        /// <param name="text">The number as printed.</param>
        /// <returns>The number.</returns>
        public static string Of(string text) => Separator().Replace(text, "-").ToUpperInvariant();

        /// <summary>Splits off the last part of a number.</summary>
        /// <param name="number">The number, as <see cref="Of"/> gives it.</param>
        /// <returns>What comes before the last part, and that part.</returns>
        internal static (string Chapter, int Last) Split(string number)
        {
            var last = number.LastIndexOf('-') + 1;

            return (number[..last], int.TryParse(number.AsSpan(last), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : 0);
        }

        /// <summary>What stands between the parts.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"[-.\u2010-\u2013]", RegexOptions.CultureInvariant)]
        private static partial Regex Separator();
    }
}
