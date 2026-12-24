// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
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

        /// <summary>
        /// The clause at the start of a number. What follows is the letter of the requirement, the clause of
        /// the document an annex describes, or an item. A few numbers have a stray dot there.
        /// </summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A(?:[A-Z]|[0-9]+)(?:\.[0-9]+)*(?![A-Z0-9])", RegexOptions.CultureInvariant)]
        private static partial Regex ClausePart();
    }
}
