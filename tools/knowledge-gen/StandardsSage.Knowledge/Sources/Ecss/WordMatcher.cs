// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Finds the requirements of the EARM in the Word file of their standard. Both have them in the same order, and
    /// newer files print the identifier too. The number is of no use: Word counts it while it shows the document.
    /// </summary>
    public static class WordMatcher
    {
        /// <summary>The style of the first paragraph of a requirement.</summary>
        public const string RequirementStyle = "requirelevel1";

        /// <summary>The style of an identifier, which stands before its requirement.</summary>
        public const string IdentifierStyle = "ecssiepuid";

        /// <summary>From how much two texts are alike they can be the same requirement, where 1 is equal.</summary>
        private const double Alike = 0.6;

        /// <summary>Finds the requirements.</summary>
        /// <param name="requirements">The requirements of the standard, in the order of the EARM.</param>
        /// <param name="paragraphs">The paragraphs of its Word file.</param>
        /// <returns>The requirements that were found, in the order of the EARM.</returns>
        public static IReadOnlyList<WordMatch> Match(
            IReadOnlyList<RequirementRecord> requirements, IReadOnlyList<WordParagraph> paragraphs)
        {
            ArgumentNullException.ThrowIfNull(requirements);
            ArgumentNullException.ThrowIfNull(paragraphs);

            var wanted = requirements.Select(requirement => new Wording(requirement.Text)).ToList();
            var there = paragraphs.Select(paragraph => new Wording(paragraph.Text)).ToList();
            var styled = Enumerable.Range(0, paragraphs.Count).Where(index => IsRequirement(paragraphs[index])).ToList();
            var others = Enumerable.Range(0, paragraphs.Count)
                .Where(index => !IsRequirement(paragraphs[index]) && !paragraphs[index].IsInTable).ToList();

            var found = ByIdentifier(requirements, paragraphs, styled, wanted, there);

            Fill(found, wanted, there, styled, WordMatchKind.Text, (one, other) => one.IsSame(other) ? 1 : 0);

            // What is left can be in another place than the EARM has it. Only a text that is the same is enough for that.
            Between(
                found, wanted, there, (0, wanted.Count), styled, WordMatchKind.Text, (one, other) => one.IsSame(other) ? 1 : 0);
            Fill(found, wanted, there, styled, WordMatchKind.SimilarText, (one, other) => one.Likeness(other) is >= Alike and var likeness ? likeness : 0);

            // A few requirements have the style of an ordinary paragraph or a list.
            Fill(found, wanted, there, others, WordMatchKind.Text, (one, other) => one.IsSame(other) ? 1 : 0);

            return [.. found.OrderBy(pair => pair.Key).Select(pair => new WordMatch(requirements[pair.Key], pair.Value.Place, pair.Value.Kind))];
        }

        /// <summary>Whether a paragraph is the first of a requirement.</summary>
        /// <param name="paragraph">The paragraph.</param>
        /// <returns><c>true</c> when it is.</returns>
        public static bool IsRequirement(WordParagraph paragraph)
        {
            ArgumentNullException.ThrowIfNull(paragraph);

            return paragraph.Style == RequirementStyle;
        }

        /// <summary>
        /// Finds the requirements that have their identifier printed. A file can print the identifier of one requirement
        /// with the text of another, and then the text is right: that is what the EARM has too.
        /// </summary>
        /// <param name="requirements">The requirements.</param>
        /// <param name="paragraphs">The paragraphs.</param>
        /// <param name="styled">The places of the paragraphs that are a requirement.</param>
        /// <param name="wanted">The wording of each requirement.</param>
        /// <param name="there">The wording of each paragraph.</param>
        /// <returns>For the place of each requirement found, the place of its paragraph.</returns>
        private static Dictionary<int, (int Place, WordMatchKind Kind)> ByIdentifier(
            IReadOnlyList<RequirementRecord> requirements,
            IReadOnlyList<WordParagraph> paragraphs,
            List<int> styled,
            List<Wording> wanted,
            List<Wording> there)
        {
            var places = new Dictionary<string, int>(StringComparer.Ordinal);

            for (var index = 0; index < requirements.Count; index++)
            {
                places.TryAdd(requirements[index].SourceId, index);
            }

            var found = new Dictionary<int, (int, WordMatchKind)>();

            foreach (var place in styled)
            {
                var before = place - 1;

                if (before >= 0 && paragraphs[before].Style == IdentifierStyle && places.TryGetValue(paragraphs[before].Text, out var index)
                    && (wanted[index].Likeness(there[place]) >= Alike || !wanted.Exists(there[place].IsSame)))
                {
                    found.TryAdd(index, (place, WordMatchKind.Identifier));
                }
            }

            return found;
        }

        /// <summary>
        /// Finds more requirements, between those that are found already. That keeps the order, so of two
        /// requirements with the same text each gets its own paragraph.
        /// </summary>
        /// <param name="found">What is found, which is added to.</param>
        /// <param name="wanted">The wording of each requirement.</param>
        /// <param name="there">The wording of each paragraph.</param>
        /// <param name="candidates">The places of the paragraphs to look at.</param>
        /// <param name="kind">What tells that two belong together.</param>
        /// <param name="likeness">How much two are alike; 0 when they cannot belong together.</param>
        private static void Fill(
            Dictionary<int, (int Place, WordMatchKind Kind)> found,
            List<Wording> wanted,
            List<Wording> there,
            List<int> candidates,
            WordMatchKind kind,
            Func<Wording, Wording, double> likeness)
        {
            var from = (Wanted: 0, There: 0);

            foreach (var (index, place) in InOrder([.. found.OrderBy(pair => pair.Key).Select(pair => (pair.Key, pair.Value.Place))])
                .Append((wanted.Count, there.Count)))
            {
                var (start, end) = from;

                Between(
                    found,
                    wanted,
                    there,
                    (start, index),
                    candidates.FindAll(candidate => candidate >= end && candidate < place),
                    kind,
                    likeness);

                from = (index + 1, place + 1);
            }
        }

        /// <summary>
        /// Finds requirements among a few paragraphs. What is found already stays as it is, and its paragraph is not
        /// given to another requirement.
        /// </summary>
        /// <param name="found">What is found, which is added to.</param>
        /// <param name="wanted">The wording of each requirement.</param>
        /// <param name="there">The wording of each paragraph.</param>
        /// <param name="range">The place of the first requirement to look for, and the place after the last.</param>
        /// <param name="candidates">The places of the paragraphs to look at.</param>
        /// <param name="kind">What tells that two belong together.</param>
        /// <param name="likeness">How much two are alike; 0 when they cannot belong together.</param>
        private static void Between(
            Dictionary<int, (int Place, WordMatchKind Kind)> found,
            List<Wording> wanted,
            List<Wording> there,
            (int From, int To) range,
            List<int> candidates,
            WordMatchKind kind,
            Func<Wording, Wording, double> likeness)
        {
            var open = Enumerable.Range(range.From, range.To - range.From).Where(index => !found.ContainsKey(index)).ToList();

            if (open.Count == 0)
            {
                return;
            }

            var taken = found.Values.Select(each => each.Place).ToHashSet();
            var free = candidates.FindAll(candidate => !taken.Contains(candidate));

            foreach (var (one, other) in Align(open.Count, free.Count, (row, column) => likeness(wanted[open[row]], there[free[column]])))
            {
                found[open[one]] = (free[other], kind);
            }
        }

        /// <summary>
        /// Leaves out the matches that are elsewhere in the file than their neighbours, since those say nothing about
        /// what is between them.
        /// </summary>
        /// <param name="matches">The place of each requirement and of its paragraph, by requirement.</param>
        /// <returns>As many matches as there can be with the paragraphs in the order of the requirements.</returns>
        private static List<(int Index, int Place)> InOrder(List<(int Index, int Place)> matches)
        {
            var lengths = new int[matches.Count];
            var next = new int[matches.Count];
            var first = -1;

            for (var one = matches.Count - 1; one >= 0; one--)
            {
                (lengths[one], next[one]) = (1, -1);

                for (var other = one + 1; other < matches.Count; other++)
                {
                    if (matches[other].Place > matches[one].Place && lengths[other] + 1 > lengths[one])
                    {
                        (lengths[one], next[one]) = (lengths[other] + 1, other);
                    }
                }

                if (first < 0 || lengths[one] >= lengths[first])
                {
                    first = one;
                }
            }

            var kept = new List<(int, int)>();

            for (var one = first; one >= 0; one = next[one])
            {
                kept.Add(matches[one]);
            }

            return kept;
        }

        /// <summary>Pairs two lists in order, so that the pairs are together as much alike as they can be.</summary>
        /// <param name="height">How long the one list is.</param>
        /// <param name="width">How long the other list is.</param>
        /// <param name="likeness">How much two are alike; 0 when they cannot be a pair.</param>
        /// <returns>The places of each pair.</returns>
        private static List<(int One, int Other)> Align(int height, int width, Func<int, int, double> likeness)
        {
            if (height <= 0 || width <= 0)
            {
                return [];
            }

            var best = new double[height + 1, width + 1];
            var alike = new double[height, width];

            for (var row = height - 1; row >= 0; row--)
            {
                for (var column = width - 1; column >= 0; column--)
                {
                    alike[row, column] = likeness(row, column);
                    best[row, column] = Math.Max(
                        Math.Max(best[row + 1, column], best[row, column + 1]),
                        alike[row, column] > 0 ? alike[row, column] + best[row + 1, column + 1] : 0);
                }
            }

            var pairs = new List<(int, int)>();
            var (one, other) = (0, 0);

            while (one < height && other < width)
            {
                var (withoutOne, withoutOther) = (best[one + 1, other], best[one, other + 1]);

                if (alike[one, other] > 0 && alike[one, other] + best[one + 1, other + 1] >= Math.Max(withoutOne, withoutOther))
                {
                    pairs.Add((one++, other++));
                }
                else if (withoutOne >= withoutOther)
                {
                    one++;
                }
                else
                {
                    other++;
                }
            }

            return pairs;
        }

        /// <summary>The first line of a text, as it is compared.</summary>
        private sealed class Wording
        {
            /// <summary>From how many characters one text can be the start of another.</summary>
            private const int LongEnough = 40;

            /// <summary>The letters and digits, in lower case.</summary>
            private readonly string characters;

            /// <summary>The words.</summary>
            private readonly HashSet<string> words;

            /// <summary>Initializes a new instance of the <see cref="Wording"/> class.</summary>
            /// <param name="text">The text.</param>
            public Wording(string text)
            {
                var line = text.Split('\n', 2)[0].ToLowerInvariant();

                this.characters = string.Concat(line.Where(char.IsLetterOrDigit));
                this.words =
                [
                    .. string.Concat(line.Select(character => char.IsLetterOrDigit(character) ? character : ' '))
                        .Split(' ', StringSplitOptions.RemoveEmptyEntries),
                ];
            }

            /// <summary>Whether two are the same, or one goes on where a long one ends.</summary>
            /// <param name="other">The other.</param>
            /// <returns><c>true</c> when they are the same; two empty ones are not.</returns>
            public bool IsSame(Wording other)
            {
                var (shorter, longer) = this.characters.Length <= other.characters.Length
                    ? (this.characters, other.characters)
                    : (other.characters, this.characters);

                return shorter.Length == longer.Length
                    ? shorter.Length > 0 && string.Equals(shorter, longer, StringComparison.Ordinal)
                    : shorter.Length >= LongEnough && longer.StartsWith(shorter, StringComparison.Ordinal);
            }

            /// <summary>Tells how much two are alike.</summary>
            /// <param name="other">The other.</param>
            /// <returns>The part of the words that they share, from 0 to 1.</returns>
            public double Likeness(Wording other) =>
                this.words.Count + other.words.Count is not 0 and var total
                    ? 2.0 * this.words.Count(other.words.Contains) / total
                    : 0;
        }
    }
}
