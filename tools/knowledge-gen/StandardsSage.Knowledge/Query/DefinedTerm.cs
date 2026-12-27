// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;

    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Search;

    /// <summary>
    /// Tells whether a term that is asked for is one that a standard defines. The standards print a term with its abbreviation
    /// or symbol, and put a word that can be left out in brackets.
    /// </summary>
    internal static partial class DefinedTerm
    {
        /// <summary>
        /// Finds the terms that are asked for: those with the same name, or else those that differ only in a plural, in the
        /// spelling of a word, or in how words are joined. Two words with the same stem are not the same term.
        /// </summary>
        /// <typeparam name="T">What has a term.</typeparam>
        /// <param name="all">What to look in.</param>
        /// <param name="termOf">Gives the term as it is printed.</param>
        /// <param name="asked">The term that is asked for.</param>
        /// <returns>Those that have it, in the same order.</returns>
        public static IReadOnlyList<T> Find<T>(IReadOnlyCollection<T> all, Func<T, string> termOf, string asked)
        {
            var key = Key(asked);
            var found = all.Where(each => NamesOf(termOf(each)).Contains(key)).ToList();

            if (found.Count > 0)
            {
                return found;
            }

            var forms = NamesOf(asked).Select(FormOf).ToHashSet(StringComparer.Ordinal);

            return [.. all.Where(each => NamesOf(termOf(each)).Select(FormOf).Any(forms.Contains))];
        }

        /// <summary>Gives a term as it is compared: without capitals, hyphens, raised characters and the marks around it.</summary>
        /// <param name="term">The term.</param>
        /// <returns>The key.</returns>
        public static string Key(string term)
        {
            var plain = PluralOfAbbreviation().Replace(TextForm.Comparison(term), string.Empty).Normalize(NormalizationForm.FormKC).ToLowerInvariant();

            return Gap().Replace(Noise().Replace(plain, string.Empty).Replace('-', ' '), " ").Trim(' ', ':', ';', ',', '.');
        }

        /// <summary>Gives the words of a term in the form in which a search compares them.</summary>
        /// <param name="term">The term.</param>
        /// <returns>The words, with a space between them.</returns>
        public static string WordsOf(string term) => string.Join(' ', Tokenizer.Terms(term).Select(word => word.Value));

        /// <summary>Gives the names that people use for a term.</summary>
        /// <param name="term">The term as it is printed, such as <c>single event upset (SEU)</c> or <c>stress ratio, R</c>.</param>
        /// <returns>The keys of the whole, of the name alone and of the abbreviation or symbol.</returns>
        private static HashSet<string> NamesOf(string term)
        {
            var name = Bracketed().Replace(term, " ");
            var names = new List<string> { term, name, term.Replace("(", string.Empty, StringComparison.Ordinal).Replace(")", string.Empty, StringComparison.Ordinal) };

            // "SEU" in brackets is another name; "software" is what the term is about, and has a meaning of its own.
            if (LastBracketed().Match(term) is { Success: true } bracketed && !OrdinaryWords().IsMatch(bracketed.Groups["inner"].Value))
            {
                names.Add(bracketed.Groups["inner"].Value);
            }

            if (Symbol().Match(name) is { Success: true } symbol)
            {
                names.Add(symbol.Groups["name"].Value);

                // "contaminate, to" is a verb and has no symbol.
                if (symbol.Groups["symbol"].Value != "to")
                {
                    names.Add(symbol.Groups["symbol"].Value);
                }
            }

            if (Abbreviated().Match(name) is { Success: true } abbreviated
                && Initials(abbreviated.Groups["name"].Value) == abbreviated.Groups["abbreviation"].Value)
            {
                names.Add(abbreviated.Groups["name"].Value);
                names.Add(abbreviated.Groups["abbreviation"].Value);
            }

            return [.. names.Select(Key).Where(key => key.Length > 0)];
        }

        /// <summary>Gives one form for the ways in which a name is written.</summary>
        /// <param name="key">The key of the name.</param>
        /// <returns>The form of each word, joined.</returns>
        private static string FormOf(string key) => string.Concat(key.Split(' ').Select(Tokenizer.FormOf));

        /// <summary>Gives the first letters of the words of a name.</summary>
        /// <param name="name">The name.</param>
        /// <returns>The letters, as capitals.</returns>
        private static string Initials(string name) =>
            string.Concat(name.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries).Select(word => char.ToUpperInvariant(word[0])));

        /// <summary>What says nothing when terms are compared.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex("[\"'_^]", RegexOptions.CultureInvariant)]
        private static partial Regex Noise();

        /// <summary>The plural of an abbreviation, such as in <c>SEUs</c>.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"(?<=[A-Z]{2})s\b", RegexOptions.CultureInvariant)]
        private static partial Regex PluralOfAbbreviation();

        /// <summary>White space.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
        private static partial Regex Gap();

        /// <summary>What is in brackets.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\([^()]*\)", RegexOptions.CultureInvariant)]
        private static partial Regex Bracketed();

        /// <summary>
        /// Words, rather than an abbreviation or a symbol: small letters after the first one, and more than two of them in all.
        /// </summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A\s*(?=\S.{2})[A-Za-z][a-z]*(?:\s+[a-z]+)*\s*\z", RegexOptions.CultureInvariant)]
        private static partial Regex OrdinaryWords();

        /// <summary>What is in brackets at the end.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\((?<inner>[^()]+)\)[\s:;,]*\z", RegexOptions.CultureInvariant)]
        private static partial Regex LastBracketed();

        /// <summary>A symbol or abbreviation after a comma at the end, or the "to" of a verb.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A(?<name>.+),\s*(?<symbol>\S{1,6})\s*\z", RegexOptions.CultureInvariant)]
        private static partial Regex Symbol();

        /// <summary>A word in capitals at the end.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A(?<name>.+?)\s+(?<abbreviation>[A-Z]{2,6})\s*\z", RegexOptions.CultureInvariant)]
        private static partial Regex Abbreviated();
    }
}
