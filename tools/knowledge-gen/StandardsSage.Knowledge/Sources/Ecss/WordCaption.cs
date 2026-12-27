// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Text.RegularExpressions;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// The caption of a table or a figure.
    /// </summary>
    /// <param name="Kind">What it is the caption of.</param>
    /// <param name="Number">The number that is printed; <c>null</c> when there is none.</param>
    /// <param name="Text">The rest; empty when there is nothing.</param>
    /// <param name="IsCounted">Whether Word makes the number, as it does in the annexes.</param>
    internal sealed partial record WordCaption(TableKind Kind, string? Number, string Text, bool IsCounted)
    {
        /// <summary>Gets a value indicating whether it says that it goes on with an earlier one.</summary>
        public bool IsContinued => Continued().IsMatch(this.Text);

        /// <summary>Reads a caption.</summary>
        /// <param name="paragraph">The paragraph.</param>
        /// <returns>The caption, or <c>null</c> when it is another paragraph.</returns>
        public static WordCaption? Of(WordParagraph paragraph)
        {
            ArgumentNullException.ThrowIfNull(paragraph);

            if (!paragraph.Style.StartsWith("caption", StringComparison.Ordinal))
            {
                return null;
            }

            if (Printed().Match(paragraph.Text) is { Success: true } match)
            {
                return new WordCaption(
                    match.Groups["kind"].Value.StartsWith("t", StringComparison.OrdinalIgnoreCase) ? TableKind.Table : TableKind.Figure,
                    TableNumber.Of(match.Groups["number"].Value),
                    Clean(match.Groups["text"].Value),
                    false);
            }

            return new WordCaption(
                paragraph.Style.Contains("figure", StringComparison.Ordinal) ? TableKind.Figure : TableKind.Table,
                null,
                Clean(paragraph.Text),
                paragraph.Style.Contains("annex", StringComparison.Ordinal));
        }

        /// <summary>Puts a text on one line, without what stands between the number and it.</summary>
        /// <param name="text">The text.</param>
        /// <returns>The line.</returns>
        private static string Clean(string text) => Space().Replace(text, " ").Trim().TrimStart(':', '.', '-', '\u2013', '\u2014', ' ');

        /// <summary>A caption with its number.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(
            @"\A\s*(?<kind>table|figure)\s+(?<number>" + TableNumber.Pattern + @")(?![\p{L}\p{N}])(?<text>.*)\z",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline)]
        private static partial Regex Printed();

        /// <summary>What says that a table goes on, or is one of its parts.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\bcont(?:inued|inuation|['\u2019.]?d|\.)|\(cont\)|\(part\s+[0-9]+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
        private static partial Regex Continued();

        /// <summary>The space between two words, or a new line.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
        private static partial Regex Space();
    }
}
