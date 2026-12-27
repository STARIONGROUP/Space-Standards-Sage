// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Finds the tables and figures that a requirement refers to by their number.
    /// </summary>
    internal static partial class TableReferenceFinder
    {
        /// <summary>The most numbers that a range is taken apart into. A longer one is no range of tables.</summary>
        private const int LongestRange = 30;

        /// <summary>What stands between two numbers of a list.</summary>
        private const string Separator = @"\s*(?:,|;|/|&|\band/or\b|\band\b|\bor\b|\bto\b|\bthrough\b|\u2013)\s*(?:(?:and|or)\s+)?";

        /// <summary>What ends a number: it can have a letter for a part of the table.</summary>
        private const string End = @"[a-z]?(?![\p{L}\p{N}]|[-.\u2010-\u2013][0-9])";

        /// <summary>The name of a document.</summary>
        private const string Document =
            @"(?<document>(?:ECSS[-\u2010-\u2013]|(?:ISO|IEC|EN|IEEE|CCSDS|ASTM|IPC|GEIA|ESCC|ESSB|NASA|MIL)[-\u2010-\u2013 /])[\w.:/\u2010-\u2013-]*[0-9][\w.:/\u2010-\u2013-]*(?:\s+Rev\.?\s*[0-9]+)?)";

        /// <summary>Finds the references of a requirement.</summary>
        /// <param name="requirement">The requirement.</param>
        /// <returns>The references in the order they occur, each once.</returns>
        public static IReadOnlyList<TableReference> Find(RequirementRecord requirement)
        {
            ArgumentNullException.ThrowIfNull(requirement);

            return [.. requirement.Notes.Prepend(requirement.Text).SelectMany(text => Find(requirement, text)).Distinct()];
        }

        /// <summary>Finds the references in one text.</summary>
        /// <param name="requirement">The requirement.</param>
        /// <param name="text">Its text, or a note.</param>
        /// <returns>The references.</returns>
        private static IEnumerable<TableReference> Find(RequirementRecord requirement, string text)
        {
            foreach (Match match in References().Matches(text))
            {
                var kind = match.Groups["kind"].Value.StartsWith("t", StringComparison.OrdinalIgnoreCase) ? TableKind.Table : TableKind.Figure;
                var document = DocumentOf(requirement, text, match);

                foreach (var number in Numbers(text, match.Groups["number"].Captures))
                {
                    yield return new TableReference(requirement.SourceId, kind, number, document);
                }
            }
        }

        /// <summary>Gives the numbers of a list, with those in between for a range.</summary>
        /// <param name="text">The text.</param>
        /// <param name="captures">The numbers in it.</param>
        /// <returns>The numbers.</returns>
        private static IEnumerable<string> Numbers(string text, CaptureCollection captures)
        {
            string? before = null;

            foreach (var (number, isEnd) in Parts(text, captures))
            {
                // "Table 5-1; 3" ends with the number of the next item of a list.
                if (before is not null && Hyphens(number) != Hyphens(before))
                {
                    yield break;
                }

                if (before is not null && isEnd)
                {
                    var (chapter, from) = TableNumber.Split(before);
                    var (same, to) = TableNumber.Split(number);

                    for (var between = from + 1; chapter == same && to - from <= LongestRange && between < to; between++)
                    {
                        yield return string.Create(CultureInfo.InvariantCulture, $"{chapter}{between}");
                    }
                }

                yield return number;
                before = number;
            }
        }

        /// <summary>Gives the numbers as they are printed, each with whether it is the end of a range.</summary>
        /// <param name="text">The text.</param>
        /// <param name="captures">The numbers in it.</param>
        /// <returns>The numbers.</returns>
        private static IEnumerable<(string Number, bool IsEnd)> Parts(string text, CaptureCollection captures)
        {
            for (var index = 0; index < captures.Count; index++)
            {
                var value = captures[index].Value;
                var isEnd = index > 0 && Range().IsMatch(text[(captures[index - 1].Index + captures[index - 1].Length)..captures[index].Index]);

                // A dash without space around it looks like a part of the number.
                if (Joined().Match(value) is { Success: true } range
                    && Hyphens(TableNumber.Of(range.Groups["from"].Value)) == Hyphens(TableNumber.Of(range.Groups["to"].Value)))
                {
                    yield return (TableNumber.Of(range.Groups["from"].Value), isEnd);
                    yield return (TableNumber.Of(range.Groups["to"].Value), true);
                }
                else
                {
                    yield return (TableNumber.Of(value), isEnd);
                }
            }
        }

        /// <summary>Counts the hyphens of a number, which tell its form.</summary>
        /// <param name="number">The number.</param>
        /// <returns>How many it has.</returns>
        private static int Hyphens(string number) => number.Count(character => character == '-');

        /// <summary>Finds the document that a table is in, when the text names one right before or after it.</summary>
        /// <param name="requirement">The requirement.</param>
        /// <param name="text">The text.</param>
        /// <param name="match">The reference.</param>
        /// <returns>The document as printed; <c>null</c> for the standard itself.</returns>
        private static string? DocumentOf(RequirementRecord requirement, string text, Match match)
        {
            var after = After().Match(text, match.Index + match.Length);
            var found = after.Success ? after : Before().Match(text[..match.Index]);
            var name = found.Success ? TextForm.Comparison(found.Groups["document"].Value).TrimEnd('.', ',', ')') : null;

            return name is null || IsOf(requirement.Standard, name) ? null : name;
        }

        /// <summary>
        /// Whether a name is that of a standard, with or without its issue. The name of another one can start the same, as
        /// ECSS-E-ST-10 and ECSS-E-ST-10-02 do.
        /// </summary>
        /// <param name="standard">The standard.</param>
        /// <param name="name">The name.</param>
        /// <returns><c>true</c> when it is.</returns>
        private static bool IsOf(string standard, string name) =>
            name.StartsWith(standard, StringComparison.Ordinal) && !Longer().IsMatch(name[standard.Length..]);

        /// <summary>A table or figure with its number, or a list of them.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(
            @"\b(?<kind>table|figure|fig\.)s?\s+(?<number>" + TableNumber.Pattern + ")" + End
            + "(?:" + Separator + "(?<number>" + TableNumber.Pattern + ")" + End + @"(?!\.\t))*",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
        private static partial Regex References();

        /// <summary>What stands between the first and the last number of a range.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A\s*(?:to|through|\u2013)\s*\z", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
        private static partial Regex Range();

        /// <summary>The document a table is in, after it.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\G\s*(?:of|in|from)\s+(?:the\s+)?(?:standard\s+)?" + Document, RegexOptions.CultureInvariant)]
        private static partial Regex After();

        /// <summary>A range whose dash has no space around it.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A(?<from>[^\u2013]*[-.\u2010-\u2012][^\u2013]*)\u2013(?<to>[^\u2013]+)\z", RegexOptions.CultureInvariant)]
        private static partial Regex Joined();

        /// <summary>What makes a name that of another standard: its number goes on.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A[-\u2010-\u2013]?[0-9]", RegexOptions.CultureInvariant)]
        private static partial Regex Longer();

        /// <summary>The document a table is in, before it. It is not the last word of another sentence.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(Document + @"(?<!\.)[\s,:(]*\z", RegexOptions.CultureInvariant)]
        private static partial Regex Before();
    }
}
