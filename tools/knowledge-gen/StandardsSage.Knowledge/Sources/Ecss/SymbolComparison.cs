// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Frozen;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Finds the symbols that the EARM lost, by comparing it with the Word file. The EARM keeps no fonts, so what was written
    /// in the font Symbol is there as the character with the same code: an ohm is a W, and "at most" is a pound sign.
    /// </summary>
    public static partial class SymbolComparison
    {
        /// <summary>How many tokens are shown on each side of a difference.</summary>
        private const int Around = 4;

        /// <summary>What two tokens that are the same count for. More than a lost symbol, so that those are only found where nothing fits better.</summary>
        private const int Same = 4;

        /// <summary>What a token counts for that is the same but for its font.</summary>
        private const int Lost = 3;

        /// <summary>What each character is in the font Symbol, where that is something else.</summary>
        private static readonly FrozenDictionary<char, char> Symbols = Enumerable.Range('!', 0xFF - '!')
            .Select(code => (Code: (char)code, Symbol: SymbolFont.Of((char)code, SymbolFont.Usual)))
            .Where(each => each.Symbol != SymbolFont.Unknown && Plain(each.Symbol[0]) != Plain(each.Code))
            .ToFrozenDictionary(each => each.Code, each => Plain(each.Symbol[0]));

        /// <summary>Finds the symbols that differ.</summary>
        /// <param name="source">The text of the EARM.</param>
        /// <param name="word">The text of the Word file. It can have more than the EARM.</param>
        /// <returns>
        /// The differences, in the order of the text. Another difference in the text is none of them, nor is a symbol that the
        /// Word file lacks, or one with the same meaning, such as another kind of dash or multiplication sign. A minus or a
        /// multiplication sign that is missing altogether is one.
        /// </returns>
        public static IReadOnlyList<SymbolDifference> Of(string source, string word)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(word);

            // Most texts have no symbol at all.
            if (word.All(char.IsAscii))
            {
                return [];
            }

            var (one, other) = (Tokens(source), Tokens(word));
            var places = new List<Place>();
            var before = (One: -1, Other: -1);

            foreach (var pair in Align(one, other).Append((One: one.Count, Other: other.Count)))
            {
                if (IsLeftOut(one[(before.One + 1)..pair.One], other[(before.Other + 1)..pair.Other]))
                {
                    places.Add(new Place(before.One + 1, pair.One, before.Other + 1, pair.Other));
                }

                if (pair.One < one.Count && pair.Other < other.Count && one[pair.One].Text != other[pair.Other].Text)
                {
                    places.Add(new Place(pair.One, pair.One + 1, pair.Other, pair.Other + 1));
                }

                before = pair;
            }

            return [.. Joined(places).Select(place => new SymbolDifference(
                Excerpt(source, one, place.From, place.To), Excerpt(word, other, place.WordFrom, place.WordTo)))];
        }

        /// <summary>
        /// Whether the only thing that the Word file has between two tokens is a symbol that the EARM left out, or has as
        /// something else. It can be more than one symbol in a row.
        /// </summary>
        /// <param name="one">What the EARM has there.</param>
        /// <param name="other">What the Word file has there.</param>
        /// <returns><c>true</c> when it is.</returns>
        private static bool IsLeftOut(List<Token> one, List<Token> other) =>
            one.Count <= 1
            && other.Count > 0
            && other.TrueForAll(token => (token.Text.Length == 1 || other.Count == 1)
                && ((one.Count == 0 && token.IsOperator) || token.Text.Any(character => IsSymbol(character) && !one.Exists(there => there.Text.Contains(character)))));

        /// <summary>Joins the places whose excerpts would overlap or touch.</summary>
        /// <param name="places">The places, in order.</param>
        /// <returns>The places.</returns>
        private static List<Place> Joined(List<Place> places)
        {
            var joined = new List<Place>();

            foreach (var place in places)
            {
                if (joined.Count > 0 && joined[^1] is var last && place.From - Around <= last.To + Around)
                {
                    joined[^1] = last with { To = place.To, WordTo = place.WordTo };
                }
                else
                {
                    joined.Add(place);
                }
            }

            return joined;
        }

        /// <summary>Gives a part of a text with a few tokens around it.</summary>
        /// <param name="text">The text.</param>
        /// <param name="tokens">Its tokens.</param>
        /// <param name="from">The first token of the part.</param>
        /// <param name="to">The token after its last.</param>
        /// <returns>The part as it is in the text, with one space for any white space, and with whole words.</returns>
        private static string Excerpt(string text, List<Token> tokens, int from, int to)
        {
            var (first, last) = (Math.Max(0, from - Around), Math.Min(tokens.Count, to + Around) - 1);

            if (last < first)
            {
                return string.Empty;
            }

            var (start, end) = (tokens[first].Start, tokens[last].Start + tokens[last].Text.Length);

            while (start > 0 && !char.IsWhiteSpace(text[start - 1]))
            {
                start--;
            }

            while (end < text.Length && !char.IsWhiteSpace(text[end]))
            {
                end++;
            }

            return WhiteSpace().Replace(text[start..end], " ");
        }

        /// <summary>Pairs the tokens of two texts, in order, so that as much as can be is the same.</summary>
        /// <param name="one">The tokens of the EARM.</param>
        /// <param name="other">The tokens of the Word file.</param>
        /// <returns>The places of each pair.</returns>
        private static List<(int One, int Other)> Align(List<Token> one, List<Token> other)
        {
            var shortest = Math.Min(one.Count, other.Count);
            var start = 0;
            var end = 0;

            while (start < shortest && one[start].Text == other[start].Text)
            {
                start++;
            }

            while (end < shortest - start && one[^(end + 1)].Text == other[^(end + 1)].Text)
            {
                end++;
            }

            var pairs = Enumerable.Range(0, start).Select(index => (index, index)).ToList();

            pairs.AddRange(Between(one[start..^end], other[start..^end]).Select(pair => (pair.One + start, pair.Other + start)));
            pairs.AddRange(Enumerable.Range(1, end).Reverse().Select(back => (one.Count - back, other.Count - back)));

            return pairs;
        }

        /// <summary>Pairs the tokens of what is left between the same start and the same end.</summary>
        /// <param name="one">The tokens of the EARM.</param>
        /// <param name="other">The tokens of the Word file.</param>
        /// <returns>The places of each pair.</returns>
        private static List<(int One, int Other)> Between(List<Token> one, List<Token> other)
        {
            var best = new int[one.Count + 1, other.Count + 1];

            for (var row = one.Count - 1; row >= 0; row--)
            {
                for (var column = other.Count - 1; column >= 0; column--)
                {
                    var likeness = Likeness(one[row].Text, other[column].Text);
                    var apart = Math.Max(best[row + 1, column], best[row, column + 1]);

                    best[row, column] = likeness > 0 ? Math.Max(apart, likeness + best[row + 1, column + 1]) : apart;
                }
            }

            var pairs = new List<(int, int)>();
            var (left, right) = (0, 0);

            while (left < one.Count && right < other.Count)
            {
                var likeness = Likeness(one[left].Text, other[right].Text);

                if (likeness > 0 && best[left, right] == likeness + best[left + 1, right + 1])
                {
                    pairs.Add((left++, right++));
                }
                else if (best[left + 1, right] >= best[left, right + 1])
                {
                    left++;
                }
                else
                {
                    right++;
                }
            }

            return pairs;
        }

        /// <summary>Tells how well two tokens fit.</summary>
        /// <param name="one">The token of the EARM.</param>
        /// <param name="other">The token of the Word file.</param>
        /// <returns><see cref="Same"/>, <see cref="Lost"/>, or 0 when they do not fit.</returns>
        private static int Likeness(string one, string other)
        {
            if (string.Equals(one, other, StringComparison.Ordinal))
            {
                return Same;
            }

            return one.Length == other.Length
                && one.Zip(other).All(pair => pair.First == pair.Second || (Symbols.TryGetValue(pair.First, out var symbol) && symbol == pair.Second))
                ? Lost
                : 0;
        }

        /// <summary>Splits a text into numbers, words, and single other characters.</summary>
        /// <param name="text">The text.</param>
        /// <returns>The tokens, each as <see cref="Plain"/> writes it.</returns>
        private static List<Token> Tokens(string text) =>
            [.. TokenPattern().Matches(string.Concat(text.Select(Plain))).Select(match => new Token(match.Value, match.Index, IsOperator(text, match.Index)))];

        /// <summary>Whether a character multiplies, or is the minus sign of a number.</summary>
        /// <param name="text">The text.</param>
        /// <param name="place">The place of the character.</param>
        /// <returns><c>true</c> when it is; <c>false</c> for a hyphen or a dash, which is mostly between words.</returns>
        private static bool IsOperator(string text, int place) => text[place] switch
        {
            '×' or '⋅' => true,
            '−' => place + 1 < text.Length && char.IsAsciiDigit(text[place + 1]) && (place == 0 || !char.IsLetterOrDigit(text[place - 1])),
            _ => false,
        };

        /// <summary>Whether a character is a sign of a formula, a Greek letter or the sign for degrees.</summary>
        /// <param name="character">The character, as <see cref="Plain"/> writes it.</param>
        /// <returns><c>true</c> when it is; <c>false</c> for a sign that every keyboard has.</returns>
        private static bool IsSymbol(char character) => character switch
        {
            '°' or '‰' or 'ƒ' => true,
            >= '\u0370' and <= '\u03FF' => char.IsLetter(character),
            _ => !char.IsAscii(character) && char.GetUnicodeCategory(character) == UnicodeCategory.MathSymbol,
        };

        /// <summary>Writes characters with the same meaning as one of them.</summary>
        /// <param name="character">The character.</param>
        /// <returns>The character to compare.</returns>
        private static char Plain(char character) => character switch
        {
            '\u2126' => 'Ω',
            '\u00B5' => 'μ',
            '\u2206' => 'Δ',
            'ϕ' => 'φ',
            'ϑ' => 'θ',
            'º' or '˚' => '°',
            '∼' => '~',
            '∗' => '*',

            // A dot or a cross between two units multiplies them.
            '×' or '⋅' or '∙' or '•' => '·',
            '\u00AD' or (>= '\u2010' and <= '\u2015') or '−' => '-',
            (>= '\u2018' and <= '\u201B') or '′' => '\'',
            (>= '\u201C' and <= '\u201F') or '″' => '"',
            '\u200E' or '\u200F' => ' ',
            _ => character,
        };

        /// <summary>
        /// A number, a word, or another character. The letters with an accent (U+00C0 to U+00FF) stand alone, since they are
        /// also the codes of signs, which are no part of the word after them.
        /// </summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"[0-9]+|[\p{L}-[\u00C0-\u00FF]]+|\S", RegexOptions.CultureInvariant)]
        private static partial Regex TokenPattern();

        /// <summary>White space.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
        private static partial Regex WhiteSpace();

        /// <summary>A part of a text that is compared as a whole.</summary>
        /// <param name="Text">The part, as it is compared.</param>
        /// <param name="Start">Where it starts in the text.</param>
        /// <param name="IsOperator">Whether it multiplies, or is the minus sign of a number.</param>
        private readonly record struct Token(string Text, int Start, bool IsOperator);

        /// <summary>Where the texts differ, in tokens.</summary>
        /// <param name="From">The first token of the EARM.</param>
        /// <param name="To">The token after its last.</param>
        /// <param name="WordFrom">The first token of the Word file.</param>
        /// <param name="WordTo">The token after its last.</param>
        private readonly record struct Place(int From, int To, int WordFrom, int WordTo);
    }
}
