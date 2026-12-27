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
    /// Reads the titles of a standard and its clauses from its Word file. The file holds no clause numbers, since Word
    /// counts them while it shows the document. They are counted here in the same way, and checked with the numbers of
    /// the requirements below each heading. A title whose number stays uncertain is left out.
    /// </summary>
    public static partial class WordTitles
    {
        /// <summary>The style of the title of a standard.</summary>
        private const string TitleStyle = "subtitle";

        /// <summary>How many headings with requirements decide whether a number is corrected.</summary>
        private const int Lookahead = 5;

        /// <summary>Reads the title of the standard.</summary>
        /// <param name="paragraphs">The paragraphs of its Word file.</param>
        /// <returns>The title; <c>null</c> when it has none.</returns>
        public static string? OfStandard(IReadOnlyList<WordParagraph> paragraphs)
        {
            ArgumentNullException.ThrowIfNull(paragraphs);

            return paragraphs.Where(paragraph => paragraph.Style == TitleStyle).Select(paragraph => Clean(paragraph.Text)).FirstOrDefault();
        }

        /// <summary>Reads the titles of the clauses and annexes that hold requirements, and of those above them.</summary>
        /// <param name="requirements">The requirements of the standard.</param>
        /// <param name="paragraphs">The paragraphs of its Word file.</param>
        /// <param name="matches">Where the requirements are in it.</param>
        /// <returns>The titles that are certain, by number.</returns>
        public static IReadOnlyList<ClauseTitle> OfClauses(
            IReadOnlyList<RequirementRecord> requirements, IReadOnlyList<WordParagraph> paragraphs, IReadOnlyList<WordMatch> matches)
        {
            ArgumentNullException.ThrowIfNull(requirements);
            ArgumentNullException.ThrowIfNull(paragraphs);
            ArgumentNullException.ThrowIfNull(matches);

            var headings = Headings(paragraphs, matches);
            Count(headings);

            var titles = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var heading in headings.Where(heading => heading.Number is not null).OrderByDescending(heading => heading.IsConfirmed))
            {
                if (Clean(heading.Text) is { } title)
                {
                    titles.TryAdd(Written(heading.Kind.IsAnnex, heading.Number!), title);
                }
            }

            return
            [
                .. RequirementNumber.ClausesOf(requirements)
                    .Where(titles.ContainsKey)
                    .Select(number => new ClauseTitle(number, titles[number])),
            ];
        }

        /// <summary>Numbers the headings of a file, whether or not requirements are below them.</summary>
        /// <param name="paragraphs">The paragraphs of the file.</param>
        /// <param name="matches">Where requirements are in it.</param>
        /// <returns>The headings, in the order of the file.</returns>
        public static IReadOnlyList<WordClause> Clauses(IReadOnlyList<WordParagraph> paragraphs, IReadOnlyList<WordMatch> matches)
        {
            ArgumentNullException.ThrowIfNull(paragraphs);
            ArgumentNullException.ThrowIfNull(matches);

            var headings = Headings(paragraphs, matches);
            Count(headings);

            return
            [
                .. headings.Select(heading => new WordClause(
                    heading.Place, heading.Number is { } number ? Written(heading.Kind.IsAnnex, number) : null, heading.IsConfirmed)),
            ];
        }

        /// <summary>Finds the headings, with the clause that the requirements below each are in.</summary>
        /// <param name="paragraphs">The paragraphs.</param>
        /// <param name="matches">Where the requirements are.</param>
        /// <returns>The headings, in the order of the document.</returns>
        private static List<Heading> Headings(IReadOnlyList<WordParagraph> paragraphs, IReadOnlyList<WordMatch> matches)
        {
            // What is left of a deleted requirement says little about where it was.
            var clauses = matches
                .Where(match => match.Requirement is { Kind: not RequirementKind.Deleted, Clause: not null }
                    && WordHeading.Of(paragraphs[match.Paragraph].Style) is null)
                .ToDictionary(match => match.Paragraph, match => match.Requirement.Clause!);
            var headings = new List<Heading>();
            var below = new List<string>();

            for (var index = 0; index < paragraphs.Count; index++)
            {
                if (WordHeading.Of(paragraphs[index].Style) is { } kind)
                {
                    below = [];
                    headings.Add(new Heading(kind, index, paragraphs[index].Text, below));
                }
                else if (clauses.TryGetValue(index, out var clause))
                {
                    below.Add(clause);
                }
            }

            return headings;
        }

        /// <summary>Numbers the headings.</summary>
        /// <param name="headings">The headings.</param>
        private static void Count(List<Heading> headings)
        {
            var counters = new Counters([], []);
            var confirmed = -1;

            for (var index = 0; index < headings.Count; index++)
            {
                var heading = headings[index];
                counters = counters.Next(heading.Kind);
                heading.Number = counters.Of(heading.Kind);

                if (heading.Expected is not { } expected)
                {
                    continue;
                }

                if (heading.IsAt(heading.Number))
                {
                    Confirm(headings, index);
                    confirmed = index;

                    continue;
                }

                var counted = heading.Number;
                var corrected = counters.With(heading.Kind, expected);

                // The heading itself agrees with the correction, so that has one more to begin with.
                if (Agreeing(headings, index + 1, counters) > Agreeing(headings, index + 1, corrected))
                {
                    continue;
                }

                counters = corrected;
                heading.Number = corrected.Of(heading.Kind);

                // When the number changes, a heading was missed somewhere after the last one that is certain. So those in
                // between are not certain.
                for (var between = confirmed + 1; between < index && !counted.AsSpan().SequenceEqual(heading.Number); between++)
                {
                    headings[between].Number = headings[between].IsConfirmed ? headings[between].Number : null;
                }

                Confirm(headings, index);
                confirmed = index;
            }
        }

        /// <summary>Counts how many of the next headings have the number their requirements give.</summary>
        /// <param name="headings">The headings.</param>
        /// <param name="start">The first to look at.</param>
        /// <param name="counters">The numbers up to it.</param>
        /// <returns>The count, from the next few headings with requirements.</returns>
        private static int Agreeing(List<Heading> headings, int start, Counters counters)
        {
            var (seen, agreeing) = (0, 0);

            for (var index = start; index < headings.Count && seen < Lookahead; index++)
            {
                counters = counters.Next(headings[index].Kind);

                if (headings[index].Expected is not null)
                {
                    seen++;
                    agreeing += headings[index].IsAt(counters.Of(headings[index].Kind)) ? 1 : 0;
                }
            }

            return agreeing;
        }

        /// <summary>
        /// Confirms the number of a heading, and with it those of the headings it is under. A heading that requirements
        /// already gave another number is not one of those: the one in between was missed.
        /// </summary>
        /// <param name="headings">The headings.</param>
        /// <param name="index">The place of the heading.</param>
        private static void Confirm(List<Heading> headings, int index)
        {
            var (kind, number) = (headings[index].Kind, headings[index].Number!);
            headings[index].IsConfirmed = true;

            for (var above = index - 1; above >= 0 && kind.Level > 1; above--)
            {
                var heading = headings[above];

                if (heading.Kind.IsAnnex != kind.IsAnnex || heading.Kind.Level >= kind.Level)
                {
                    continue;
                }

                kind = heading.Kind;

                if (heading.IsConfirmed && !heading.Number.AsSpan().SequenceEqual(number.AsSpan(0, kind.Level)))
                {
                    return;
                }

                heading.Number = number[..kind.Level];
                heading.IsConfirmed = true;
            }
        }

        /// <summary>Writes a number as the EARM does.</summary>
        /// <param name="isAnnex">Whether the first part is a letter.</param>
        /// <param name="number">The parts.</param>
        /// <returns>The number, such as <c>5.2.1</c> or <c>A.2.1</c>.</returns>
        private static string Written(bool isAnnex, int[] number) => string.Join('.', number.Select((part, index) =>
            isAnnex && index == 0 ? ((char)('A' + part - 1)).ToString() : part.ToString(CultureInfo.InvariantCulture)));

        /// <summary>Makes a title of the text of a heading.</summary>
        /// <param name="text">The text.</param>
        /// <returns>
        /// The title on one line, without the words that say whether an annex is normative; <c>null</c> when nothing is
        /// left, or only the placeholder of a deleted clause.
        /// </returns>
        private static string? Clean(string text)
        {
            var title = Space().Replace(Nature().Replace(text, string.Empty), " ").Trim();

            return title.Length == 0 || EarmNormalizer.IsPlaceholder(title) ? null : title;
        }

        /// <summary>What says whether an annex is normative.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A\s*\((?:normative|informative)\)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
        private static partial Regex Nature();

        /// <summary>The space between two words, or a new line.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
        private static partial Regex Space();

        /// <summary>A heading of a Word file.</summary>
        private sealed class Heading
        {
            /// <summary>The numbers of the clauses that the requirements below it are in, that of most of them first.</summary>
            private readonly Lazy<List<int[]>> clauses;

            /// <summary>Initializes a new instance of the <see cref="Heading"/> class.</summary>
            /// <param name="kind">What it is.</param>
            /// <param name="place">The place of its paragraph.</param>
            /// <param name="text">Its text.</param>
            /// <param name="below">The clauses of the requirements up to the next heading, which are added later.</param>
            public Heading(WordHeading kind, int place, string text, List<string> below)
            {
                this.Kind = kind;
                this.Place = place;
                this.Text = text;
                this.clauses = new Lazy<List<int[]>>(() => NumbersOf(kind, below));
            }

            /// <summary>Gets what it is.</summary>
            public WordHeading Kind { get; }

            /// <summary>Gets the place of its paragraph.</summary>
            public int Place { get; }

            /// <summary>Gets its text.</summary>
            public string Text { get; }

            /// <summary>Gets the number of the clause most of its requirements are in; <c>null</c> when it has none.</summary>
            public int[]? Expected => this.clauses.Value.FirstOrDefault();

            /// <summary>Gets or sets its number; <c>null</c> when that is uncertain.</summary>
            public int[]? Number { get; set; }

            /// <summary>Gets or sets a value indicating whether requirements confirm its number.</summary>
            public bool IsConfirmed { get; set; }

            /// <summary>
            /// Whether a requirement below the heading confirms a number for it. One is enough: when the next heading was
            /// missed, there can be more from the clause of that.
            /// </summary>
            /// <param name="number">The number.</param>
            /// <returns>
            /// <c>true</c> when one is in that clause, or in the clause above it, for a part that the EARM gives no number.
            /// </returns>
            public bool IsAt(int[] number) => this.clauses.Value.Exists(clause => number.AsSpan().StartsWith(clause));

            /// <summary>Finds the clauses that requirements are in.</summary>
            /// <param name="kind">The heading they are below.</param>
            /// <param name="clauses">The clause of each.</param>
            /// <returns>The numbers of those of the same kind, that of most requirements first.</returns>
            private static List<int[]> NumbersOf(WordHeading kind, List<string> clauses) =>
            [
                .. clauses
                    .Where(clause => char.IsAsciiLetterUpper(clause[0]) == kind.IsAnnex)
                    .GroupBy(clause => clause)
                    .OrderByDescending(group => group.Count())
                    .Select(group => group.Key.Split('.')
                        .Select(part => char.IsAsciiLetterUpper(part[0]) ? part[0] - 'A' + 1 : int.Parse(part, CultureInfo.InvariantCulture))
                        .ToArray()),
            ];
        }

        /// <summary>How far the numbers have got.</summary>
        /// <param name="Body">The parts of the last number in the body.</param>
        /// <param name="Annex">The parts of the last number in the annexes.</param>
        private sealed record Counters(int[] Body, int[] Annex)
        {
            /// <summary>Gives the number of the last heading.</summary>
            /// <param name="kind">The heading.</param>
            /// <returns>Its number, with as many parts as its level.</returns>
            public int[] Of(WordHeading kind) => Sized(kind.IsAnnex ? this.Annex : this.Body, kind.Level);

            /// <summary>Counts a heading.</summary>
            /// <param name="kind">The heading.</param>
            /// <returns>The numbers after it.</returns>
            public Counters Next(WordHeading kind)
            {
                var number = this.Of(kind);
                number[^1]++;

                return this.With(kind, number);
            }

            /// <summary>Changes the number of the last heading.</summary>
            /// <param name="kind">The heading.</param>
            /// <param name="number">
            /// The number, or that of a clause above it, after which its own last parts stay.
            /// </param>
            /// <returns>The changed numbers.</returns>
            public Counters With(WordHeading kind, int[] number)
            {
                var changed = number.Length < kind.Level ? [.. number, .. this.Of(kind)[number.Length..]] : number;

                return kind.IsAnnex ? this with { Annex = changed } : this with { Body = changed };
            }

            /// <summary>Gives a number as many parts as a level has.</summary>
            /// <param name="number">The number.</param>
            /// <param name="level">The level.</param>
            /// <returns>A copy, cut off or with zeros.</returns>
            private static int[] Sized(int[] number, int level)
            {
                var sized = new int[level];
                number.AsSpan(0, Math.Min(level, number.Length)).CopyTo(sized);

                return sized;
            }
        }
    }
}
