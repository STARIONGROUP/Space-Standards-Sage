// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Search
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Collects the abbreviations of an edition from its own texts: where a text has a long form with the
    /// abbreviation in brackets behind it, as in "work breakdown structure (WBS)".
    /// </summary>
    internal sealed partial class Abbreviations
    {
        /// <summary>How much text before the brackets is looked at. A long form is shorter.</summary>
        private const int Before = 150;

        /// <summary>For each abbreviation how often it has each long form, both as terms.</summary>
        private readonly SortedDictionary<string, Dictionary<string, int>> found = new(StringComparer.Ordinal);

        /// <summary>Collects the abbreviations a text explains.</summary>
        /// <param name="text">The text.</param>
        public void Add(string text)
        {
            foreach (Match match in InBrackets().Matches(text))
            {
                var name = match.Groups["name"].Value;
                var words = LastWords().Match(text[Math.Max(0, match.Index - Before)..match.Index]).Groups["word"].Captures
                    .Select(capture => capture.Value)
                    .TakeLast(name.Length)
                    .ToList();

                if (words.Count < name.Length || words.Where((word, index) => char.ToUpperInvariant(word[0]) != name[index]).Any())
                {
                    continue;
                }

                var longForm = Tokenizer.Terms(string.Join(' ', words)).Select(term => term.Value).ToList();

                if (longForm.Count > 1 && Tokenizer.Terms(name).SingleOrDefault() is { } term)
                {
                    if (!this.found.TryGetValue(term.Value, out var forms))
                    {
                        this.found[term.Value] = forms = new Dictionary<string, int>(StringComparer.Ordinal);
                    }

                    var form = string.Join(' ', longForm);
                    forms[form] = forms.GetValueOrDefault(form) + 1;
                }
            }
        }

        /// <summary>Gives what was collected.</summary>
        /// <returns>For each abbreviation its long forms, the most frequent first.</returns>
        public SortedDictionary<string, IReadOnlyList<string>> ToDictionary() => new(
            this.found.ToDictionary(
                entry => entry.Key,
                IReadOnlyList<string> (entry) =>
                [
                    .. entry.Value.OrderByDescending(form => form.Value).ThenBy(form => form.Key, StringComparer.Ordinal).Select(form => form.Key),
                ]),
            StringComparer.Ordinal);

        /// <summary>An abbreviation in brackets, or its plural.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\((?<name>[A-Z]{2,6})s?\)", RegexOptions.CultureInvariant)]
        private static partial Regex InBrackets();

        /// <summary>The words at the end of a text, with nothing but a space or a hyphen between them.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"(?:(?<word>[A-Za-z]+)[ \-\u2010\u2011])+$", RegexOptions.CultureInvariant)]
        private static partial Regex LastWords();
    }
}
